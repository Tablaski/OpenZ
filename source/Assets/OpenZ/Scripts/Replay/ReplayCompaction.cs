using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;

namespace OpenZ.Replay
{
    internal enum ReplayChunkCodec : byte { Deflate, Brotli }

    internal readonly struct ReplayCompactChunk
    {
        internal readonly long Offset;
        internal readonly int Length, RawLength, FrameCount;
        internal readonly ReplayChunkCodec Codec;

        internal ReplayCompactChunk(long offset, int length, int rawLength, int frameCount, ReplayChunkCodec codec)
        {
            Offset = offset;
            Length = length;
            RawLength = rawLength;
            FrameCount = frameCount;
            Codec = codec;
        }
    }

    internal sealed class ReplayCompactFrames
    {
        readonly byte[] raw;
        readonly (int Offset, int Length, int RawLength)[] frames;

        internal ReplayCompactFrames(ReplayCompactChunk chunk, byte[] packed, string brotliDirectory)
        {
            raw = new byte[chunk.RawLength];
            if (chunk.Codec == ReplayChunkCodec.Brotli)
            {
                if (!DebugBrotli.TryDecompress(brotliDirectory, packed, raw))
                    ReplayCompaction.DecompressBrotli(packed, raw);
            }
            else ReplayArchive.Inflate(packed, raw);

            using var input = new BinaryReader(new MemoryStream(raw, false));
            frames = new (int, int, int)[chunk.FrameCount];
            for (int i = 0; i < frames.Length; i++)
            {
                int rawLength = (int)ReplayCompactPayload.ReadUnsigned(input, ReplayArchive.MaxPayload);
                int length = (int)ReplayCompactPayload.ReadUnsigned(input, (ulong)raw.Length);
                int offset = (int)input.BaseStream.Position;
                if (length <= 0 || length > raw.Length - offset)
                    throw new InvalidDataException("Invalid replay chunk frame.");
                frames[i] = (offset, length, rawLength);
                input.BaseStream.Position += length;
            }
            if (input.BaseStream.Position != raw.Length)
                throw new InvalidDataException("Trailing replay chunk data.");
        }

        internal byte[] Read(int index)
        {
            var frame = frames[index];
            return ReplayCompactPayload.Decode(raw, frame.Offset, frame.Length, frame.RawLength);
        }
    }

    internal static class ReplayCompaction
    {
        // Bound synchronous decoding on seeks while sharing more history across frames.
        const int TargetChunkBytes = 2 * 1024 * 1024;
        const int MaxChunkBytes = ReplayArchive.MaxPayload + 1024 * 1024;
        const int MaxChunkPacked = MaxChunkBytes + 64 * 1024;
        const int MaxChunkFrames = 4096;

        // The v2 index is interleaved with independent compressed chunks. Opening a replay only scans
        // frame kinds and ticks, and seeking decompresses only chunks containing the requested frames.
        internal static (long LastTick, ReplayOutcome Outcome) ReadIndex(BinaryReader reader, List<ReplayBlock> blocks,
            List<ReplayCompactChunk> chunks)
        {
            var stream = reader.BaseStream;
            long last = 0;
            while (true)
            {
                int count = reader.ReadInt32();
                if (count == 0)
                {
                    long end = reader.ReadInt64();
                    var outcome = (ReplayOutcome)reader.ReadByte();
                    if (blocks.Count == 0 || end < last || outcome > ReplayOutcome.Draw || stream.Position != stream.Length)
                        throw new InvalidDataException("Invalid compact replay ending.");
                    return (end, outcome);
                }
                int length = reader.ReadInt32(), rawLength = reader.ReadInt32();
                var codec = (ReplayChunkCodec)reader.ReadByte();
                if (count < 0 || count > MaxChunkFrames || count > ReplayArchive.MaxBlocks - blocks.Count ||
                    length <= 0 || length > MaxChunkPacked || rawLength <= 0 || rawLength > MaxChunkBytes ||
                    codec > ReplayChunkCodec.Brotli ||
                    stream.Length - stream.Position < 2L * count + ReplayArchive.HashLength + length)
                    throw new InvalidDataException("Invalid replay chunk.");
                for (int i = 0; i < count; i++)
                {
                    var kind = (ReplayBlockKind)reader.ReadByte();
                    last += (long)ReplayCompactPayload.ReadUnsigned(reader, (ulong)(long.MaxValue - last));
                    if (kind < ReplayBlockKind.Start || kind > ReplayBlockKind.Delta ||
                        (blocks.Count == 0 && kind != ReplayBlockKind.Start))
                        throw new InvalidDataException("Invalid compact replay timeline.");
                    blocks.Add(new ReplayBlock(last, kind, 0, 0, 0, chunks.Count, i));
                }
                if (stream.Length - stream.Position < ReplayArchive.HashLength + (long)length)
                    throw new InvalidDataException("Truncated replay chunk.");
                chunks.Add(new ReplayCompactChunk(stream.Position, length, rawLength, count, codec));
                stream.Position += ReplayArchive.HashLength + length;
            }
        }

        internal static bool TryCompact(string path, string brotliDirectory)
        {
            string staging = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            bool created = false;
            try
            {
                using var source = new ReplayArchive(path, false, brotliDirectory);
                long originalSize = new FileInfo(path).Length;
                using (var file = new FileStream(staging, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    created = true;
                    using var writer = new BinaryWriter(file);
                    Write(source, writer, brotliDirectory);
                    if (file.Length >= originalSize) return false;
                    file.Flush(true);
                }
                using (var candidate = new ReplayArchive(staging, false, brotliDirectory))
                    Verify(source, candidate);
                File.Replace(staging, path, null);
                return true;
            }
            catch (Exception ex) when (ex is IOException || ex is InvalidDataException ||
                ex is UnauthorizedAccessException || ex is NotSupportedException)
            {
                // The finished legacy file remains available when compaction cannot complete.
                return false;
            }
            finally
            {
                if (created)
                {
                    try { File.Delete(staging); }
                    catch (IOException) { }
                    catch (UnauthorizedAccessException) { }
                }
            }
        }

        static void Write(ReplayArchive source, BinaryWriter writer, string brotliDirectory)
        {
            ReplayArchive.WriteHeader(writer, source.Header, ReplayArchive.CompactVersion);
            using var chunk = new MemoryStream();
            using var frame = new MemoryStream();
            using var chunkWriter = new BinaryWriter(chunk);
            using var frameWriter = new BinaryWriter(frame);
            using var sha = SHA256.Create();
            bool nativeBrotli = !string.IsNullOrEmpty(brotliDirectory) &&
                File.Exists(Path.Combine(brotliDirectory, DebugBrotli.DecoderName));
            bool managedBrotli = true;
            int first = 0, inputSize = 0;
            long last = 0;
            for (int index = 0; index < source.Blocks.Count; index++)
            {
                byte[] payload = source.ReadPayload(index);
                frame.SetLength(0);
                ReplayCompactPayload.Encode(payload, frameWriter);
                if (frame.Length + 8 > MaxChunkBytes)
                    throw new InvalidDataException("Replay frame is too large to compact.");
                if (index != first && (inputSize >= TargetChunkBytes || index - first == MaxChunkFrames ||
                    chunk.Length + frame.Length + 8 > MaxChunkBytes))
                    Flush(index);
                ReplayCompactPayload.WriteUnsigned(chunkWriter, (ulong)payload.Length);
                ReplayCompactPayload.WriteUnsigned(chunkWriter, (ulong)frame.Length);
                frame.WriteTo(chunk);
                inputSize += payload.Length + 13;
            }
            Flush(source.Blocks.Count);
            writer.Write(0);
            writer.Write(source.LastTick);
            writer.Write((byte)source.Outcome);

            void Flush(int end)
            {
                var codec = ReplayChunkCodec.Brotli;
                int size = (int)chunk.Length;
                byte[] raw = chunk.GetBuffer();
                if (!nativeBrotli || !DebugBrotli.TryCompress(brotliDirectory, raw, size, out var packed))
                {
                    nativeBrotli = false;
                    if (!managedBrotli || !TryCompressBrotli(raw, size, out packed))
                    {
                        managedBrotli = false;
                        codec = ReplayChunkCodec.Deflate;
                        using var compressed = new MemoryStream();
                        using (var deflate = new DeflateStream(compressed, CompressionLevel.Optimal, true))
                            chunk.WriteTo(deflate);
                        packed = new ArraySegment<byte>(compressed.GetBuffer(), 0, (int)compressed.Length);
                    }
                }
                if (packed.Count > MaxChunkPacked || writer.BaseStream.Position + packed.Count > ReplayArchive.MaxArchiveSize)
                    throw new InvalidDataException("Compact replay exceeds the storage limit.");
                writer.Write(end - first);
                writer.Write(packed.Count);
                writer.Write(size);
                writer.Write((byte)codec);
                for (int index = first; index < end; index++)
                {
                    var block = source.Blocks[index];
                    writer.Write((byte)block.Kind);
                    ReplayCompactPayload.WriteUnsigned(writer, (ulong)(block.Tick - last));
                    last = block.Tick;
                }
                writer.Write(sha.ComputeHash(packed.Array, packed.Offset, packed.Count));
                writer.Write(packed.Array, packed.Offset, packed.Count);
                chunk.SetLength(0);
                inputSize = 0;
                first = end;
            }
        }

        static void Verify(ReplayArchive source, ReplayArchive candidate)
        {
            if (candidate.Blocks.Count != source.Blocks.Count || candidate.LastTick != source.LastTick ||
                candidate.Outcome != source.Outcome || candidate.Header.MatchId != source.Header.MatchId)
                throw new InvalidDataException("Compact replay metadata mismatch.");
            for (int index = 0; index < source.Blocks.Count; index++)
            {
                if (source.Blocks[index].Tick != candidate.Blocks[index].Tick ||
                    source.Blocks[index].Kind != candidate.Blocks[index].Kind ||
                    !source.ReadPayload(index).AsSpan().SequenceEqual(candidate.ReadPayload(index)))
                    throw new InvalidDataException("Compact replay frame mismatch.");
            }
        }

        static bool TryCompressBrotli(byte[] raw, int length, out ArraySegment<byte> packed)
        {
            packed = default;
            try
            {
                var output = new byte[BrotliEncoder.GetMaxCompressedLength(length)];
                if (!BrotliEncoder.TryCompress(raw.AsSpan(0, length), output, out int written, 6, 22)) return false;
                packed = new ArraySegment<byte>(output, 0, written);
                return true;
            }
            catch (Exception ex) when (BrotliUnavailable(ex)) { return false; }
        }

        internal static void DecompressBrotli(byte[] packed, byte[] raw)
        {
            try
            {
                if (!BrotliDecoder.TryDecompress(packed, raw, out int written) || written != raw.Length)
                    throw new InvalidDataException("Invalid replay Brotli payload.");
            }
            catch (Exception ex) when (BrotliUnavailable(ex))
            {
                throw new NotSupportedException("This build cannot read Brotli replays.", ex);
            }
        }

        static bool BrotliUnavailable(Exception ex) => ex is PlatformNotSupportedException || ex is DllNotFoundException ||
            ex is EntryPointNotFoundException || ex is TypeInitializationException;
    }
}

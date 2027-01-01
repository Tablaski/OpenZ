using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;

namespace OpenZ.Replay
{
    internal enum ReplayMode : byte { Solo, Multiplayer, Skirmish }
    internal enum ReplayOutcome : byte { Unknown, Won, Lost, Surrendered, Exit, Draw }
    internal enum ReplayBlockKind : byte { Start = 1, Checkpoint, Delta, End }

    internal sealed class ReplayHeader
    {
        public Guid MatchId { get; }
        public DateTime CreatedUtc { get; }
        public string MapId { get; }
        public string MapName { get; }
        public string MapHash { get; }
        public string StateSchema { get; }
        public string Build { get; }
        public ReplayMode Mode { get; }
        public byte Seat { get; }
        public bool DisableFortMegaMortar { get; }
        public bool ManualOpening { get; }
        public bool NoFortMissiles { get; }
        public bool FortMissileNerf1996 { get; }
        public bool ReplaceFortTurrets { get; }
        public bool? OpenZFortDefense { get; }
        public byte RecordingFps { get; }

        public ReplayHeader(Guid matchId, DateTime createdUtc, string mapId, string mapName, string mapHash,
            string stateSchema, string build, ReplayMode mode, byte seat, bool disableFortMegaMortar = false, bool replaceFortTurrets = false,
            bool? openZFortDefense = null, byte recordingFps = 30, bool noFortMissiles = false, bool manualOpening = false, bool fortMissileNerf1996 = false)
        {
            MatchId = matchId;
            CreatedUtc = createdUtc;
            MapId = mapId;
            MapName = mapName;
            MapHash = mapHash;
            StateSchema = stateSchema;
            Build = build;
            Mode = mode;
            Seat = seat;
            DisableFortMegaMortar = disableFortMegaMortar;
            ReplaceFortTurrets = replaceFortTurrets;
            NoFortMissiles = noFortMissiles;
            FortMissileNerf1996 = fortMissileNerf1996;
            ManualOpening = manualOpening;
            OpenZFortDefense = openZFortDefense;
            if (recordingFps != 24 && recordingFps != 30 && recordingFps != 60)
                throw new InvalidDataException("Invalid replay recording rate.");
            RecordingFps = recordingFps;
        }
    }

    internal readonly struct ReplayBlock
    {
        public readonly long Tick;
        public readonly ReplayBlockKind Kind;
        internal readonly long Offset;
        internal readonly int Length, RawLength;
        internal readonly int Chunk, ChunkFrame;

        internal ReplayBlock(long tick, ReplayBlockKind kind, long offset, int length, int rawLength,
            int chunk = -1, int chunkFrame = 0)
        {
            Tick = tick;
            Kind = kind;
            Offset = offset;
            Length = length;
            RawLength = rawLength;
            Chunk = chunk;
            ChunkFrame = chunkFrame;
        }
    }

    internal sealed class ReplayArchive : IDisposable
    {
        internal const int MaxPayload = 8 * 1024 * 1024;
        internal const int PresentationSignature = 0x32565A4F; // OZV2
        internal const int HashLength = 32;
        internal const long MaxArchiveSize = 1024L * 1024 * 1024;
        internal const int MaxBlocks = 500000;
        const int Magic = 0x50525A4F; // OZRP
        const ushort LegacyVersion = 1;
        internal const ushort CompactVersion = 2;
        const int MaxHeader = 4096;
        const int BlockHeaderSize = 1 + sizeof(long) + 2 * sizeof(int);

        readonly BinaryReader reader;
        readonly List<ReplayBlock> blocks = new List<ReplayBlock>();
        readonly List<ReplayCompactChunk> chunks;
        readonly string brotliDirectory;
        ReplayCompactFrames cachedFrames;
        int cachedChunk = -1;
        public ReplayHeader Header { get; }
        public IReadOnlyList<ReplayBlock> Blocks => blocks;
        public ReplayOutcome Outcome { get; }
        public bool Complete { get; }
        public long LastTick { get; }

        public ReplayArchive(string path, bool allowPartial = false)
            : this(path, allowPartial, null) { }

        internal ReplayArchive(string path, bool allowPartial, string brotliDirectory)
        {
            this.brotliDirectory = brotliDirectory;
            reader = new BinaryReader(OpenRead(path, allowPartial));
            try
            {
                if (reader.BaseStream.Length > MaxArchiveSize) throw new InvalidDataException("Replay is too large.");
                Header = ReadHeader(reader, out ushort version);
                if (version == CompactVersion)
                {
                    chunks = new List<ReplayCompactChunk>();
                    (LastTick, Outcome) = ReplayCompaction.ReadIndex(reader, blocks, chunks);
                    Complete = true;
                    return;
                }
                bool segment = false;
                long last = -1;
                while (reader.BaseStream.Position < reader.BaseStream.Length)
                {
                    long remaining = reader.BaseStream.Length - reader.BaseStream.Position;
                    if (remaining < BlockHeaderSize && allowPartial) break;
                    var kind = (ReplayBlockKind)reader.ReadByte();
                    long tick = reader.ReadInt64();
                    int length = reader.ReadInt32(), rawLength = reader.ReadInt32();
                    if (tick < 0 || tick < last || kind < ReplayBlockKind.Start || kind > ReplayBlockKind.End)
                        throw new InvalidDataException("Invalid replay timeline.");
                    if (kind == ReplayBlockKind.End)
                    {
                        if (remaining < BlockHeaderSize + HashLength + 1 && allowPartial) break;
                        if (!segment || length != 1 || rawLength != 1 || remaining != BlockHeaderSize + HashLength + 1)
                            throw new InvalidDataException("Invalid replay ending.");
                        var ending = new ReplayBlock(tick, kind, reader.BaseStream.Position, length, rawLength);
                        byte[] value = ReadStored(ending.Offset, ending.Length);
                        if (value[0] > (byte)ReplayOutcome.Draw) throw new InvalidDataException("Invalid match result.");
                        Outcome = (ReplayOutcome)value[0];
                        Complete = true;
                        last = tick;
                        break;
                    }
                    if ((kind != ReplayBlockKind.Start && !segment) || length <= 0 || length > MaxPayload ||
                        rawLength <= 0 || rawLength > MaxPayload || blocks.Count == MaxBlocks)
                        throw new InvalidDataException("Invalid replay block.");
                    if (remaining < BlockHeaderSize + HashLength + (long)length)
                    {
                        if (allowPartial) break;
                        throw new InvalidDataException("Truncated replay block.");
                    }
                    blocks.Add(new ReplayBlock(tick, kind, reader.BaseStream.Position, length, rawLength));
                    reader.BaseStream.Position += HashLength + length;
                    segment = true;
                    last = tick;
                }
                if (blocks.Count == 0 || (!Complete && !allowPartial))
                    throw new InvalidDataException("No complete replay recording.");
                LastTick = last;
            }
            catch
            {
                reader.Dispose();
                throw;
            }
        }

        public byte[] ReadPayload(int index)
        {
            ReplayBlock block = blocks[index];
            if (block.Chunk >= 0)
            {
                if (cachedChunk != block.Chunk)
                {
                    var chunk = chunks[block.Chunk];
                    byte[] data = ReadStored(chunk.Offset, chunk.Length);
                    cachedFrames = new ReplayCompactFrames(chunk, data, brotliDirectory);
                    cachedChunk = block.Chunk;
                }
                return cachedFrames.Read(block.ChunkFrame);
            }
            byte[] packed = ReadStored(block.Offset, block.Length);
            var decoded = new byte[block.RawLength];
            Inflate(packed, decoded);
            return decoded;
        }

        internal static void Inflate(byte[] packed, byte[] decoded)
        {
            using var data = new MemoryStream(packed, false);
            using var decompressor = new DeflateStream(data, CompressionMode.Decompress);
            int offset = 0;
            while (offset < decoded.Length)
            {
                int count = decompressor.Read(decoded, offset, decoded.Length - offset);
                if (count == 0) throw new InvalidDataException("Truncated replay payload.");
                offset += count;
            }
            if (decompressor.ReadByte() != -1) throw new InvalidDataException("Replay payload exceeds its declared length.");
        }

        byte[] ReadStored(long offset, int length)
        {
            reader.BaseStream.Position = offset;
            byte[] hash = reader.ReadBytes(HashLength);
            byte[] packed = reader.ReadBytes(length);
            using var sha = SHA256.Create();
            if (packed.Length != length || !sha.ComputeHash(packed).AsSpan().SequenceEqual(hash))
                throw new InvalidDataException("Replay block checksum mismatch.");
            return packed;
        }

        // Returns the stored frame at or before the requested tick and its nearest checkpoint.
        // A target strictly between adjacent segments has no stored frame.
        public bool Locate(long tick, out int checkpoint, out int target)
        {
            checkpoint = target = -1;
            int low = 0, high = blocks.Count;
            while (low < high)
            {
                int mid = low + (high - low) / 2;
                if (blocks[mid].Tick <= tick) low = mid + 1;
                else high = mid;
            }
            if (low == 0 || (low == blocks.Count && tick > blocks[low - 1].Tick) ||
                (low < blocks.Count && tick != blocks[low - 1].Tick && blocks[low].Kind == ReplayBlockKind.Start))
                return false;
            target = low - 1;
            checkpoint = target;
            while (blocks[checkpoint].Kind == ReplayBlockKind.Delta) checkpoint--;
            return true;
        }

        internal static void WriteHeader(BinaryWriter writer, ReplayHeader header, ushort version = LegacyVersion)
        {
            using var bytes = new MemoryStream();
            using (var fields = new BinaryWriter(bytes, Encoding.UTF8, true))
            {
                fields.Write(header.MatchId.ToByteArray());
                fields.Write(header.CreatedUtc.Ticks);
                fields.Write(header.MapId);
                fields.Write(header.MapName);
                fields.Write(header.MapHash);
                fields.Write(header.StateSchema);
                fields.Write(header.Build);
                fields.Write((byte)header.Mode);
                fields.Write(header.Seat);
                if (header.DisableFortMegaMortar || header.ReplaceFortTurrets || header.OpenZFortDefense.HasValue)
                    fields.Write(header.DisableFortMegaMortar);
                if (header.ReplaceFortTurrets || header.OpenZFortDefense.HasValue) fields.Write(header.ReplaceFortTurrets);
                if (header.OpenZFortDefense.HasValue) fields.Write(header.OpenZFortDefense.Value);
                // Keep the original header byte-for-byte at the historical 30 FPS rate.
                if (header.RecordingFps != 30 || header.NoFortMissiles || header.ManualOpening || header.FortMissileNerf1996)
                {
                    if (!header.OpenZFortDefense.HasValue) throw new InvalidDataException("Incomplete replay settings.");
                    fields.Write(header.RecordingFps);
                    if (header.NoFortMissiles || header.ManualOpening || header.FortMissileNerf1996) fields.Write(header.NoFortMissiles);
                    if (header.ManualOpening || header.FortMissileNerf1996) fields.Write(header.ManualOpening);
                    if (header.FortMissileNerf1996) fields.Write(true);
                }
            }
            if (bytes.Length > MaxHeader) throw new InvalidDataException("Replay metadata is too large.");
            writer.Write(Magic);
            writer.Write(version);
            writer.Write((int)bytes.Length);
            writer.Write(bytes.GetBuffer(), 0, (int)bytes.Length);
        }

        static ReplayHeader ReadHeader(BinaryReader reader, out ushort version)
        {
            if (reader.ReadInt32() != Magic)
                throw new InvalidDataException("Unsupported replay format.");
            version = reader.ReadUInt16();
            if (version != LegacyVersion && version != CompactVersion)
                throw new InvalidDataException("Unsupported replay format.");
            int size = reader.ReadInt32();
            if (size <= 0 || size > MaxHeader) throw new InvalidDataException("Invalid replay header size.");
            using var fields = new BinaryReader(new MemoryStream(reader.ReadBytes(size), false));
            var id = new Guid(fields.ReadBytes(16));
            long ticks = fields.ReadInt64();
            if (ticks < 0 || ticks > DateTime.MaxValue.Ticks) throw new InvalidDataException("Invalid replay date.");
            var header = new ReplayHeader(id, new DateTime(ticks, DateTimeKind.Utc), fields.ReadString(), fields.ReadString(),
                fields.ReadString(), fields.ReadString(), fields.ReadString(), (ReplayMode)fields.ReadByte(), fields.ReadByte(),
                fields.BaseStream.Position < size && fields.ReadBoolean(),
                fields.BaseStream.Position < size && fields.ReadBoolean(),
                fields.BaseStream.Position < size ? fields.ReadBoolean() : (bool?)null,
                fields.BaseStream.Position < size ? fields.ReadByte() : (byte)30,
                fields.BaseStream.Position < size && fields.ReadBoolean(),
                fields.BaseStream.Position < size && fields.ReadBoolean(),
                fields.BaseStream.Position < size && fields.ReadBoolean());
            if (id == Guid.Empty || header.MapId.Length == 0 || header.Mode > ReplayMode.Skirmish ||
                header.Seat > 8 || fields.BaseStream.Position != size)
                throw new InvalidDataException("Invalid replay metadata.");
            return header;
        }

        internal static FileStream OpenRead(string path, bool allowPartial = false) =>
            new FileStream(path, FileMode.Open, FileAccess.Read,
                FileShare.Read | FileShare.Delete | (allowPartial ? FileShare.Write : 0));

        public void Dispose() => reader.Dispose();
    }

    internal sealed class ReplayWriter
    {
        // At worst the queue retains this many bounded frame payloads while I/O is stalled.
        internal const int QueueCapacity = 8;
        readonly BlockingCollection<(long tick, ReplayBlockKind kind, Func<byte[]> encode)> pending =
            new BlockingCollection<(long, ReplayBlockKind, Func<byte[]>)>(QueueCapacity);
        readonly string path;
        readonly ReplayHeader header;
        readonly CompressionLevel compression;
        readonly bool compact;
        readonly string brotliDirectory;
        ReplayOutcome result;
        long resultTick;

        public Task Completion { get; }
        public bool CanAccept => !Completion.IsCompleted && pending.Count < QueueCapacity;

        public ReplayWriter(string path, ReplayHeader header, CompressionLevel compression = CompressionLevel.Fastest,
            bool compact = false, string brotliDirectory = null)
        {
            this.path = path;
            this.header = header;
            this.compression = compression;
            this.compact = compact;
            this.brotliDirectory = brotliDirectory;
            Completion = Task.Run(WriteArchive);
        }

        public bool TryAppend(long tick, ReplayBlockKind kind, Func<byte[]> encode) =>
            !Completion.IsCompleted && pending.TryAdd((tick, kind, encode));

        // The producer is the game thread. Ending a match does not wait on the file worker.
        public void Finish(long tick, ReplayOutcome outcome)
        {
            if (pending.IsAddingCompleted) return;
            result = outcome;
            resultTick = tick;
            pending.CompleteAdding();
        }

        void WriteArchive()
        {
            string partial = path + ".partial";
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            int count = 0;
            long last = -1;
            using (var writer = new BinaryWriter(new FileStream(partial, FileMode.CreateNew, FileAccess.Write, FileShare.Read)))
            using (var sha = SHA256.Create())
            {
                ReplayArchive.WriteHeader(writer, header);
                using var compressed = new MemoryStream();
                foreach (var frame in pending.GetConsumingEnumerable())
                {
                    if (frame.tick < 0 || frame.tick < last || frame.kind < ReplayBlockKind.Start ||
                        frame.kind > ReplayBlockKind.Delta || (count == 0 && frame.kind != ReplayBlockKind.Start))
                        throw new InvalidDataException("Invalid recording timeline.");
                    byte[] raw = frame.encode();
                    if (raw.Length == 0 || raw.Length > ReplayArchive.MaxPayload)
                        throw new InvalidDataException("Replay frame is too large.");
                    compressed.SetLength(0);
                    using (var codec = new DeflateStream(compressed, compression, true))
                        codec.Write(raw, 0, raw.Length);
                    if (compressed.Length > ReplayArchive.MaxPayload || count == ReplayArchive.MaxBlocks ||
                        writer.BaseStream.Position + compressed.Length + 128 > ReplayArchive.MaxArchiveSize)
                        throw new InvalidDataException("Replay storage limit reached.");
                    WriteBlock(writer, sha, frame.kind, frame.tick, raw.Length, compressed.GetBuffer(), (int)compressed.Length);
                    count++;
                    last = frame.tick;
                }
                if (count != 0)
                    WriteBlock(writer, sha, ReplayBlockKind.End, Math.Max(last, resultTick), 1, new[] { (byte)result }, 1);
            }
            if (count == 0) File.Delete(partial);
            else
            {
                File.Move(partial, path);
                if (compact) ReplayCompaction.TryCompact(path, brotliDirectory);
            }
        }

        static void WriteBlock(BinaryWriter writer, SHA256 sha, ReplayBlockKind kind, long tick, int rawLength, byte[] packed, int length)
        {
            writer.Write((byte)kind);
            writer.Write(tick);
            writer.Write(length);
            writer.Write(rawLength);
            writer.Write(sha.ComputeHash(packed, 0, length));
            writer.Write(packed, 0, length);
        }
    }
}

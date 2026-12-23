using System;
using System.Collections.Generic;
using System.IO;
using OpenZ.Multiplayer;
using OpenZ.Sim;

namespace OpenZ.Replay
{
    internal sealed class ReplayTimeline : IDisposable
    {
        internal readonly ReplayArchive Archive;
        readonly bool legacy;
        internal readonly List<(int First, int Last)> Segments = new List<(int, int)>();
        internal long FirstTick => Archive.Blocks[0].Tick;
        internal long LastTick => Archive.Blocks[Archive.Blocks.Count - 1].Tick;
        internal long EndTick => Archive.LastTick;

        internal ReplayTimeline(string path, bool partial = false)
            : this(path, partial, null) { }

        internal ReplayTimeline(string path, bool partial, string brotliDirectory)
        {
            Archive = new ReplayArchive(path, partial, brotliDirectory);
            legacy = DuelReplica.LegacyReplay.Matches(Archive.Header.StateSchema, Archive.Header.MapId);
            int start = 0;
            for (int i = 1; i < Archive.Blocks.Count; i++)
            {
                if (Archive.Blocks[i].Kind != ReplayBlockKind.Start) continue;
                Segments.Add((start, i - 1));
                start = i;
            }
            Segments.Add((start, Archive.Blocks.Count - 1));
        }

        internal (DuelDelta Delta, ZEvent[] Events, string Perspective, ArraySegment<byte> Presentation, byte Seats) Read(int index)
        {
            byte[] data = Archive.ReadPayload(index);
            using var stream = new MemoryStream(data, false);
            using var reader = new BinaryReader(stream);
            int length = reader.ReadInt32();
            if (length < 25 || length > data.Length - sizeof(int) - sizeof(ushort))
                throw new InvalidDataException("Invalid replay state length.");
            var delta = DuelDeltaCodec.Decode(data, sizeof(int), length, ReplayArchive.MaxPayload,
                ReplayArchive.MaxPayload / (2 * sizeof(int)));
            var block = Archive.Blocks[index];
            if (delta.Full != (block.Kind != ReplayBlockKind.Delta) || delta.Sequence != index + 1L ||
                delta.Baseline != index)
                throw new InvalidDataException("Invalid replay state sequence.");
            // A menu pause can advance presentation time without changing the simulation clock.
            if ((delta.Changed.TryGetValue(0, out var clock) ? clock.Length < 25 : delta.Full) ||
                delta.Removed.Contains(0))
                throw new InvalidDataException("Invalid replay clock record.");
            stream.Position += length;
            int eventStart = (int)stream.Position;
            int eventLength = sizeof(ushort) + reader.ReadUInt16() * DuelEventCodec.RecordBytes;
            if (eventLength > data.Length - eventStart) throw new InvalidDataException("Truncated replay events.");
            using var eventReader = new BinaryReader(new MemoryStream(data, eventStart, eventLength, false));
            var events = DuelEventCodec.Read(eventReader);
            stream.Position = eventStart + eventLength;
            var (ghost, presentation, seats) = ReadTail(reader, data);
            return (legacy ? DuelReplica.LegacyReplay.Translate(delta) : delta, events, ghost, presentation, seats);
        }

        internal ArraySegment<byte> ReadPresentation(int index)
        {
            byte[] data = Archive.ReadPayload(index);
            using var stream = new MemoryStream(data, false);
            using var reader = new BinaryReader(stream);
            int length = reader.ReadInt32();
            if (length < 25 || length > data.Length - sizeof(int) - sizeof(ushort))
                throw new InvalidDataException("Invalid replay state length.");
            stream.Position += length;
            int events = reader.ReadUInt16();
            stream.Position += events * DuelEventCodec.RecordBytes;
            if (events > DuelEventCodec.MaxEvents || stream.Position > stream.Length) throw new InvalidDataException("Invalid replay events.");
            return ReadTail(reader, data).Presentation;
        }

        static (string Perspective, ArraySegment<byte> Presentation, byte Seats) ReadTail(BinaryReader reader, byte[] data)
        {
            var stream = reader.BaseStream;
            long start = stream.Position;
            string ghost = stream.Position == stream.Length ? null : reader.ReadString();
            if (ghost != null && stream.Position - start > 40 * 1024 + 5)
                throw new InvalidDataException("Invalid replay perspective.");
            if (stream.Position == stream.Length) return (ghost, default, 0);
            int presentation = (int)stream.Position;
            if (stream.Length - presentation < 13 || reader.ReadInt32() != ReplayArchive.PresentationSignature)
                throw new InvalidDataException("Invalid replay presentation.");
            byte seats = reader.ReadByte();
            return (string.IsNullOrEmpty(ghost) ? null : ghost,
                new ArraySegment<byte>(data, presentation, data.Length - presentation), seats);
        }

        internal void Validate()
        {
            for (int i = 0; i < Archive.Blocks.Count; i++) Read(i);
        }

        internal int NextSegment(long tick) =>
            Segments.FindIndex(segment => Archive.Blocks[segment.First].Tick > tick);

        public void Dispose() => Archive.Dispose();
    }
}

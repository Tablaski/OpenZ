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
        internal readonly List<(int First, int Last)> Segments = new List<(int, int)>();
        internal long FirstTick => Archive.Blocks[0].Tick;
        internal long LastTick => Archive.Blocks[Archive.Blocks.Count - 1].Tick;
        internal long EndTick => Archive.LastTick;

        internal ReplayTimeline(string path, bool partial = false)
            : this(path, partial, null) { }

        internal ReplayTimeline(string path, bool partial, string brotliDirectory)
        {
            Archive = new ReplayArchive(path, partial, brotliDirectory);
            int start = 0;
            for (int i = 1; i < Archive.Blocks.Count; i++)
            {
                if (Archive.Blocks[i].Kind != ReplayBlockKind.Start) continue;
                Segments.Add((start, i - 1));
                start = i;
            }
            Segments.Add((start, Archive.Blocks.Count - 1));
        }

        internal (DuelDelta Delta, ZEvent[] Events, string Perspective) Read(int index)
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
                delta.Baseline != index || !delta.Changed.TryGetValue(0, out var clock) || clock.Length < 25)
                throw new InvalidDataException("Invalid replay state sequence.");
            stream.Position += length;
            int eventStart = (int)stream.Position;
            int eventLength = sizeof(ushort) + reader.ReadUInt16() * DuelEventCodec.RecordBytes;
            if (eventLength > data.Length - eventStart) throw new InvalidDataException("Truncated replay events.");
            using var eventReader = new BinaryReader(new MemoryStream(data, eventStart, eventLength, false));
            var events = DuelEventCodec.Read(eventReader);
            stream.Position = eventStart + eventLength;
            if (stream.Length - stream.Position > 40 * 1024 + 5) throw new InvalidDataException("Invalid replay perspective.");
            string ghost = stream.Position == stream.Length ? null : reader.ReadString();
            if (stream.Position != stream.Length) throw new InvalidDataException("Trailing replay data.");
            return (delta, events, ghost);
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

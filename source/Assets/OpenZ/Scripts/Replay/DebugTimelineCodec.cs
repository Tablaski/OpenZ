using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace OpenZ.Replay
{
    internal sealed class DebugTimelineCodec
    {
        const uint AllFields = (1u << 18) - 1;
        readonly BinaryWriter writer;
        readonly Dictionary<string, int> texts = new(StringComparer.Ordinal);
        readonly Dictionary<int[], int> routes = new(new RouteComparer());

        DebugTimelineCodec(Stream stream) => writer = new BinaryWriter(stream, Encoding.UTF8, true);

        internal static void Write(Stream stream, DebugFrame[] frames)
        {
            var codec = new DebugTimelineCodec(stream);
            using (codec.writer) codec.WriteFrames(frames);
        }

        void WriteFrames(DebugFrame[] frames)
        {
            writer.Write(0x54445A4Fu); // OZDT
            writer.Write((byte)3);
            WriteUnsigned((uint)frames.Length);
            var previous = new Dictionary<int, DebugUnit>();
            var current = new Dictionary<int, DebugUnit>();
            var deltas = new List<(DebugUnit Current, DebugUnit Previous, uint Mask)>();
            var removed = new List<int>();
            long lastTick = 0;
            int[] territories = null;
            for (int i = 0; i < frames.Length; i++)
            {
                var frame = frames[i];
                WriteUnsigned((ulong)(frame.tick - lastTick));
                lastTick = frame.tick;
                writer.Write(frame.gameTime);

                current.Clear();
                deltas.Clear();
                foreach (var unit in frame.objects)
                {
                    current.Add(unit.id, unit);
                    previous.TryGetValue(unit.id, out var baseline);
                    if (ReferenceEquals(unit, baseline)) continue;
                    uint mask = baseline == null ? AllFields : Changes(unit, baseline);
                    if (mask != 0) deltas.Add((unit, baseline, mask));
                }

                removed.Clear();
                foreach (int id in previous.Keys)
                    if (!current.ContainsKey(id)) removed.Add(id);
                WriteUnsigned((uint)removed.Count);
                foreach (int id in removed) WriteSigned(id);
                WriteUnsigned((uint)deltas.Count);
                int lastId = 0;
                foreach (var delta in deltas)
                {
                    WriteSigned((long)delta.Current.id - lastId);
                    lastId = delta.Current.id;
                    WriteUnsigned(delta.Mask);
                    WriteUnit(delta.Current, delta.Previous, delta.Mask);
                }
                bool changed = territories == null || !ReferenceEquals(territories, frame.territoryOwners) &&
                    !territories.AsSpan().SequenceEqual(frame.territoryOwners);
                writer.Write(changed);
                if (changed)
                {
                    territories = frame.territoryOwners;
                    WriteUnsigned((uint)territories.Length);
                    foreach (int owner in territories) WriteSigned(owner);
                }
                (previous, current) = (current, previous);
            }
        }

        static uint Changes(DebugUnit value, DebugUnit prior)
        {
            uint result = 0;
            Set(0, value.x != prior.x);
            Set(1, value.y != prior.y);
            Set(2, value.owner != prior.owner);
            Set(3, value.hp != prior.hp);
            Set(4, value.maxHp != prior.maxHp);
            Set(5, value.target != prior.target);
            Set(6, value.goalX != prior.goalX);
            Set(7, value.goalY != prior.goalY);
            Set(8, value.heldBy != prior.heldBy);
            Set(9, value.replans != prior.replans);
            Set(10, BitConverter.SingleToInt32Bits(value.heading) != BitConverter.SingleToInt32Bits(prior.heading));
            Set(11, value.type != prior.type);
            Set(12, value.order != prior.order);
            Set(13, value.wait != prior.wait);
            Set(14, value.reason != prior.reason);
            Set(15, value.mobile != prior.mobile);
            Set(16, value.destroyed != prior.destroyed);
            Set(17, !RouteComparer.Equal(value.route, prior.route));
            return result;

            void Set(int bit, bool changed) { if (changed) result |= 1u << bit; }
        }

        void WriteUnit(DebugUnit unit, DebugUnit prior, uint mask)
        {
            if (Has(0)) WriteSigned((long)unit.x - (prior?.x ?? 0));
            if (Has(1)) WriteSigned((long)unit.y - (prior?.y ?? 0));
            if (Has(2)) WriteSigned(unit.owner);
            if (Has(3)) WriteSigned(unit.hp);
            if (Has(4)) WriteSigned(unit.maxHp);
            if (Has(5)) WriteSigned(unit.target);
            if (Has(6)) WriteSigned((long)unit.goalX - (prior?.goalX ?? 0));
            if (Has(7)) WriteSigned((long)unit.goalY - (prior?.goalY ?? 0));
            if (Has(8)) WriteSigned(unit.heldBy);
            if (Has(9)) WriteSigned(unit.replans);
            if (Has(10)) writer.Write(unit.heading);
            if (Has(11)) WriteText(unit.type);
            if (Has(12)) WriteText(unit.order);
            if (Has(13)) WriteText(unit.wait);
            if (Has(14)) WriteText(unit.reason);
            if (Has(15)) writer.Write(unit.mobile);
            if (Has(16)) writer.Write(unit.destroyed);
            if (Has(17)) WriteRoute(unit.route);

            bool Has(int bit) => (mask & 1u << bit) != 0;
        }

        void WriteText(string value)
        {
            if (value == null) { WriteUnsigned(0); return; }
            if (texts.TryGetValue(value, out int id)) { WriteUnsigned((uint)id); return; }
            id = texts.Count + 1;
            texts.Add(value, id);
            WriteUnsigned((uint)id);
            writer.Write(value);
        }

        void WriteRoute(int[] route)
        {
            if (route == null) { WriteUnsigned(0); return; }
            if (route.Length == 0) { WriteUnsigned(1); return; }
            if (routes.TryGetValue(route, out int id)) { WriteUnsigned((uint)id); return; }
            id = routes.Count + 2;
            routes.Add(route, id);
            WriteUnsigned((uint)id);
            WriteUnsigned((uint)route.Length);
            for (int i = 0; i < route.Length; i++)
                WriteSigned((long)route[i] - (i < 2 ? 0 : route[i - 2]));
        }

        void WriteSigned(long value) => WriteUnsigned((ulong)((value << 1) ^ (value >> 63)));

        void WriteUnsigned(ulong value)
        {
            while (value >= 128)
            {
                writer.Write((byte)((value & 127) | 128));
                value >>= 7;
            }
            writer.Write((byte)value);
        }

        sealed class RouteComparer : IEqualityComparer<int[]>
        {
            internal static bool Equal(int[] a, int[] b) =>
                ReferenceEquals(a, b) || a != null && b != null && a.AsSpan().SequenceEqual(b);

            public bool Equals(int[] a, int[] b) => Equal(a, b);

            public int GetHashCode(int[] route)
            {
                unchecked
                {
                    int hash = route.Length;
                    foreach (int point in route) hash = hash * 31 + point;
                    return hash;
                }
            }
        }
    }
}

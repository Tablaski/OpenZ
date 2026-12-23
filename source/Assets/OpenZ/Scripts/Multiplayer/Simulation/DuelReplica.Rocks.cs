using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using OpenZ.Multiplayer;

namespace OpenZ.Sim
{
    public static partial class DuelReplica
    {
        internal const int RockStateVersion = 1;
        const int RockBaselineRecord = Stride - 1;
        const int RockRemovedField = Stride - 3;
        static readonly byte[] RockBaselineMarker = { RockStateVersion };

        internal static int MapStateVersion(string map) => map == "L10" ? WinterStateVersion :
            map == "SMP08M01" ? RockStateVersion : 0;

        internal static string ReplaySchema(string map) => ReplaySchema(map, SchemaHash);

        static string ReplaySchema(string map, string schema)
        {
            int version = MapStateVersion(map);
            if (version == 0) return schema;
            using var hash = SHA256.Create();
            return BitConverter.ToString(hash.ComputeHash(Encoding.UTF8.GetBytes(schema + "\n" + map + ":" + version))).Replace("-", "");
        }

        internal static Dictionary<int, byte[][]> MapRockBaseline(ZWorld world)
        {
            if (!world.ColdWaterMap && world.Map.file != "p08_bb_p08m01.map") return null;
            var rocks = new Dictionary<int, byte[][]>();
            using var stream = new MemoryStream(128);
            using var writer = new BinaryWriter(stream);
            foreach (var rock in world.Objects)
            {
                if (rock.Kind != ZKind.MapItem || rock.Type != "rock" || rock.Source == null) continue;
                var records = new byte[MapSlots.Length + 1][];
                stream.SetLength(0);
                writer.Write(rock.Type); writer.Write((int)rock.Kind); writer.Write(true);
                records[0] = stream.ToArray();
                for (int i = 0; i < MapSlots.Length; i++)
                {
                    stream.SetLength(0);
                    Slots[MapSlots[i]].Writer(writer, rock);
                    records[i + 1] = stream.ToArray();
                }
                rocks.Add(rock.Id, records);
            }
            return rocks.Count == 0 ? null : rocks;
        }

        internal static void CompactRockDelta(ZWorld world, DuelDelta delta)
        {
            var rocks = world.DuelRockBaseline;
            if (rocks == null) return;
            if (delta.Full) { CompactRockCheckpoint(world, delta.Changed); return; }
            foreach (int record in delta.Removed)
                if (record >= Stride && record % Stride == 0 && rocks.ContainsKey(record / Stride))
                    delta.Changed.Add(record + RockRemovedField, Array.Empty<byte>());
        }

        internal static void CompactRockCheckpoint(ZWorld world, Dictionary<int, byte[]> records)
        {
            var rocks = world.DuelRockBaseline;
            if (rocks == null) return;
            records.Add(RockBaselineRecord, RockBaselineMarker);
            foreach (var entry in rocks)
            {
                int key = checked(entry.Key * Stride);
                if (!records.TryGetValue(key, out var descriptor))
                {
                    records.Add(key + RockRemovedField, Array.Empty<byte>());
                    continue;
                }
                if (descriptor.AsSpan().SequenceEqual(entry.Value[0])) records.Remove(key);
                for (int i = 0; i < MapSlots.Length; i++)
                {
                    int slot = key + MapSlots[i] + 1;
                    if (records.TryGetValue(slot, out var value) && value.AsSpan().SequenceEqual(entry.Value[i + 1]))
                        records.Remove(slot);
                }
            }
        }

        static IDictionary<int, byte[]> ExpandRockCheckpoint(ZWorld world, IDictionary<int, byte[]> records, byte[] marker)
        {
            var rocks = world.DuelRockBaseline;
            if (rocks == null || !marker.AsSpan().SequenceEqual(RockBaselineMarker))
                throw new InvalidDataException("Invalid rock baseline.");
            var expanded = new Dictionary<int, byte[]>(records);
            foreach (var entry in rocks)
            {
                int key = checked(entry.Key * Stride);
                if (expanded.TryGetValue(key + RockRemovedField, out var removed))
                {
                    if (removed.Length != 0 || expanded.ContainsKey(key)) throw new InvalidDataException("Invalid removed rock.");
                    continue;
                }
                expanded.TryAdd(key, entry.Value[0]);
                for (int i = 0; i < MapSlots.Length; i++)
                    expanded.TryAdd(key + MapSlots[i] + 1, entry.Value[i + 1]);
            }
            return expanded;
        }
    }

    public sealed partial class ZWorld
    {
        // The layout is verified during map negotiation and replay resolution.
        internal Dictionary<int, byte[][]> DuelRockBaseline;
    }
}

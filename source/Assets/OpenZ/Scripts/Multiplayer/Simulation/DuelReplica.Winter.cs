using System;
using System.Collections.Generic;
using System.IO;

namespace OpenZ.Sim
{
    public static partial class DuelReplica
    {
        internal const int WinterStateVersion = 1;
        const int WinterHeader = 2;
        const int WinterSlabStart = WinterHeader + 1;
        const int WinterUnitField = Stride - 2;

        static bool IsWinterSlabRecord(int key) => key >= WinterSlabStart && key < RockBaselineRecord;

        public sealed partial class CaptureBuffer
        {
            void CaptureWinter(ZWorld world)
            {
                if (world.IceSlabs.Count > RockBaselineRecord - WinterSlabStart)
                    throw new InvalidDataException("Too many ice slabs for replication.");
                Begin();
                writer.Write((byte)WinterStateVersion);
                writer.Write((ushort)world.IceSlabs.Count);
                writer.Write(world.ColdSwimLive);
                End(WinterHeader);
                foreach (var slab in world.IceSlabs)
                {
                    if (slab.Strength == ZWorld.IceFull && slab.Stage == 0 && !slab.Broken && slab.PathState == 1) continue;
                    Begin();
                    writer.Write((ushort)slab.Strength);
                    writer.Write((byte)((slab.Stage << 2) | slab.PathState | (slab.BrokenByBizon ? 32 : 0)));
                    // The deadline is stable across captures while the ice is broken.
                    writer.Write(slab.Broken ? world.TickIndex + slab.RefreezeTicks : 0L);
                    writer.Write(slab.Hits);
                    writer.Write(slab.LastHitObj);
                    writer.Write(slab.LastHitLoad);
                    End(WinterSlabStart + slab.Index);
                }
            }
        }

        static void ApplyWinter(ZWorld world, IDictionary<int, byte[]> records, bool partial)
        {
            if (records.TryGetValue(WinterHeader, out var header))
            {
                if (!world.ColdWaterMap || header.Length != 4 || header[0] != WinterStateVersion || header[3] > 1)
                    throw new InvalidDataException("Invalid winter state header.");
                int count = header[1] | header[2] << 8;
                if (count > RockBaselineRecord - WinterSlabStart) throw new InvalidDataException("Invalid ice slab count.");
                world.DuelPrepareWinter(count, header[3] != 0);
            }
            else if (!partial && world.ColdWaterMap && world.IceLive)
                throw new InvalidDataException("Missing ice baseline.");

            if (!world.ColdWaterMap) return;
            for (int i = 0; i < world.IceSlabs.Count; i++)
            {
                if (records.TryGetValue(WinterSlabStart + i, out var record))
                {
                    using var reader = Reader(record);
                    world.DuelReadIceSlab(i, reader);
                }
                else if (!partial) world.DuelResetIceSlab(i);
            }
        }

        static void ReadWinterUnit(ZObject unit, byte[] data)
        {
            if (data == null) { unit.ColdTicks = 0; unit.ColdFrozen = unit.IceSunk = false; return; }
            if (!unit.World.ColdWaterMap || !unit.IsUnit || data.Length != 6 || data[4] > 1 || data[5] > 1)
                throw new InvalidDataException("Invalid winter unit state.");
            using var reader = Reader(data);
            int cold = reader.ReadInt32();
            if (cold < 0) throw new InvalidDataException("Invalid cold exposure.");
            unit.ColdTicks = cold;
            unit.ColdFrozen = reader.ReadBoolean();
            unit.IceSunk = reader.ReadBoolean();
        }
    }

    public sealed partial class ZWorld
    {
        bool replicaColdWater;
        readonly Dictionary<int, long> replicaIceDeadlines = new Dictionary<int, long>();

        internal void DuelPrepareWinter(int count, bool cold)
        {
            if (!IceLive && count != 0) IceInit(true);
            if (iceSlabs.Count != count) throw new InvalidDataException("Different ice layout.");
            replicaColdWater = cold;
        }

        internal void DuelReadIceSlab(int index, BinaryReader reader)
        {
            if (index >= iceSlabs.Count || reader.BaseStream.Length != 23)
                throw new InvalidDataException("Unknown ice slab.");
            int strength = reader.ReadUInt16(), flags = reader.ReadByte();
            long deadline = reader.ReadInt64();
            int hits = reader.ReadInt32(), lastHit = reader.ReadInt32(), load = reader.ReadInt32();
            int path = flags & 3, stage = (flags >> 2) & 7;
            bool bizon = (flags & 32) != 0;
            if (strength > IceFull || (flags & 192) != 0 || path == 0 || stage > 4 || deadline < 0 ||
                (deadline == 0) != (stage != 4) || (bizon && deadline == 0) || hits < 0 || lastHit < -1 || load < 0)
                throw new InvalidDataException("Invalid ice slab state.");
            var slab = iceSlabs[index];
            slab.Strength = strength; slab.Stage = stage; slab.PathState = path;
            slab.Hits = hits; slab.LastHitObj = lastHit; slab.LastHitLoad = load; slab.BrokenByBizon = bizon;
            if (deadline != 0)
            {
                replicaIceDeadlines[index] = deadline;
                slab.RefreezeTicks = (int)Math.Clamp(deadline - TickIndex, 1, IceRefreezeTicks);
            }
            else { replicaIceDeadlines.Remove(index); slab.RefreezeTicks = 0; }
        }

        internal void DuelResetIceSlab(int index)
        {
            if (index >= iceSlabs.Count) throw new InvalidDataException("Unknown ice slab.");
            var slab = iceSlabs[index];
            slab.Strength = IceFull; slab.Stage = 0; slab.PathState = 1; slab.RefreezeTicks = 0;
            slab.Hits = 0; slab.LastHitObj = -1; slab.LastHitLoad = 0; slab.BrokenByBizon = false;
            replicaIceDeadlines.Remove(index);
        }

        internal void DuelAdvanceIceClock(long tick)
        {
            foreach (var slab in replicaIceDeadlines)
                iceSlabs[slab.Key].RefreezeTicks = (int)Math.Clamp(slab.Value - tick, 1, IceRefreezeTicks);
        }
    }
}

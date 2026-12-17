using System;
using System.Collections.Generic;
using System.IO;

namespace OpenZ.Sim
{
    /// <summary>
    /// Presentation-only bridge from simulation events to the original music activity table.
    /// Does not consume gameplay RNG, change objects, or add fields to the object wire schema.
    /// </summary>
    internal sealed class AdaptiveMusicSimulation
    {
        readonly Dictionary<ZObject, int> groups = new Dictionary<ZObject, int>();
        readonly HashSet<ZObject> removed = new HashSet<ZObject>();
        readonly AdaptiveMusicActivity activity = new AdaptiveMusicActivity();
        readonly AdaptiveMusicForts forts = new AdaptiveMusicForts();
        readonly AdaptiveMusicPolicy[] policies = new AdaptiveMusicPolicy[9];
        readonly AdaptiveMusicTrack[] requested = new AdaptiveMusicTrack[9];
        readonly Func<int>[] random = new Func<int>[9];
        long evaluatedTicks;
        int nextGroup;
        double nextTick;
        internal int RecentGroups => activity.Count;
        internal long ReferenceTicks { get; private set; }

        internal AdaptiveMusicSimulation()
        {
            for (int team = 0; team < policies.Length; team++)
            {
                policies[team] = new AdaptiveMusicPolicy();
                uint seed = 0x6d2b79f5u + (uint)team * 7919u;
                random[team] = () => { seed ^= seed << 13; seed ^= seed >> 17; seed ^= seed << 5; return (int)(seed & 0x7fffffff); };
            }
        }

        internal AdaptiveMusicTrack Requested(Team team) => requested[(uint)team < 9 ? (int)team : 0];

        internal void EndTick(ZWorld world)
        {
            if (world.DuelIsReplica || evaluatedTicks == ReferenceTicks) return;
            forts.Prepare(world);
            bool campaign = !world.HasDuelRules && !(world.Map?.skirmish ?? false);
            while (evaluatedTicks < ReferenceTicks)
            {
                for (int team = 1; team < (campaign ? 2 : policies.Length); team++)
                {
                    var request = policies[team].Evaluate(RecentGroups, forts.Read(world, (Team)team), random[team]);
                    if (request.HasValue) requested[team] = request.Value.Track;
                }
                if (campaign)
                    for (int team = 2; team < requested.Length; team++) requested[team] = requested[1];
                evaluatedTicks++;
            }
        }

        internal void WritePresentation(BinaryWriter writer)
        {
            writer.Write((byte)1);
            uint packed = 0;
            for (int team = 1; team < requested.Length; team++) packed |= (uint)requested[team] << ((team - 1) * 3);
            writer.Write(packed);
        }

        internal void ReadPresentation(BinaryReader reader)
        {
            if (reader.ReadByte() != 1) throw new InvalidDataException("Unknown adaptive music presentation version.");
            uint packed = reader.ReadUInt32();
            if ((packed & 0xff000000u) != 0) throw new InvalidDataException("Invalid adaptive music track bits.");
            for (int team = 1; team < requested.Length; team++)
                requested[team] = (AdaptiveMusicTrack)((packed >> ((team - 1) * 3)) & 7);
        }

        int Group(ZObject unit)
        {
            if (unit == null || !unit.IsUnit) return -1;
            var leader = unit.Leader ?? unit;
            if (!groups.TryGetValue(leader, out int key)) groups[leader] = key = nextGroup++;
            return key;
        }

        internal void Acquire(ZObject attacker, ZObject target)
        {
            activity.Refresh(Group(attacker));
            activity.Refresh(Group(target));
        }

        internal void Damage(ZObject victim) => activity.Refresh(Group(victim));

        internal void Revive(ZObject unit) => removed.Remove(unit);

        /// <summary>Called before death processing or group membership mutation.</summary>
        internal void Remove(ZObject unit)
        {
            if (unit == null || !unit.IsUnit || !removed.Add(unit)) return;
            int key = Group(unit);
            var leader = unit.Leader ?? unit;
            int survivors = leader != unit && !leader.Destroyed ? 1 : 0;
            foreach (var member in leader.Minions)
            {
                if (member == unit || member.Destroyed) continue;
                survivors++;
                // A promoted leader must inherit the same activity/suppression record.
                groups[member] = key;
            }
            activity.MemberRemoved(key, unit.Leader != null, survivors);
        }

        internal void Forget(ZObject unit)
        {
            groups.Remove(unit);
            removed.Remove(unit);
            // The activity record deliberately survives deletion until its timer expires.
        }

        /// <summary>Called before simulation events; advances in simulation time, including game speed.</summary>
        internal void BeginTick(double simulationTime)
        {
            if (simulationTime < 0 || double.IsNaN(simulationTime)) return;
            while (simulationTime + 1e-9 >= nextTick)
            {
                activity.BeginReferenceTick();
                ReferenceTicks++;
                nextTick = ReferenceTicks * AdaptiveMusicActivity.ReferenceTickSeconds;
            }
        }
    }
}

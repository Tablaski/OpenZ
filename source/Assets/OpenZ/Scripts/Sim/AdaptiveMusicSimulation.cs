using System.IO;

namespace OpenZ.Sim
{
    /// <summary>Authoritative presentation only. Replicas receive the same eight track IDs as before.</summary>
    internal sealed class AdaptiveMusicSimulation
    {
        const double SampleSeconds = .25;
        readonly AdaptiveMusicActivity activity = new AdaptiveMusicActivity();
        readonly AdaptiveMusicTrack[] requested = new AdaptiveMusicTrack[9];
        double nextSample;
        internal long ReferenceTicks { get; private set; }

        internal AdaptiveMusicTrack Requested(Team team) => requested[(uint)team < 9 ? (int)team : 0];

        internal void Contact(ZWorld world, ZObject attacker, int attackerId, Team attackerTeam, ZObject target, bool damage = false)
        {
            if (!world.DuelIsReplica)
                activity.Record(world, attacker, attackerId, attackerTeam, target, damage);
        }

        internal void EndTick(ZWorld world)
        {
            if (world.DuelIsReplica || world.Time < nextSample) return;
            nextSample = world.Time + SampleSeconds;
            ReferenceTicks++;
            activity.Expire(world.Time);
            int seats = 0;
            foreach (var unit in world.UnitObjects)
                if (AdaptiveMusicActivity.ActiveUnit(unit)) seats |= 1 << (int)unit.Owner;
            foreach (var obj in world.Objects)
                if (obj.IsFort && !obj.Destroyed) seats |= 1 << (int)obj.Owner;
            for (int team = 1; team < requested.Length; team++)
                requested[team] = (seats & (1 << team)) != 0
                    ? activity.Read(world, (Team)team) : AdaptiveMusicTrack.Mobilization;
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
    }
}

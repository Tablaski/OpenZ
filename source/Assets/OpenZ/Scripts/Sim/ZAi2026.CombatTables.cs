using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;

namespace OpenZ.Sim
{
    public sealed partial class ZWorld
    {
        public bool UseAi2026CombatTables { get; set; } = true;
    }

    internal static partial class ZAi2026CombatTables
    {
        internal const int MobileRoster = 19, GroupRoster = MobileRoster + 4;
        internal const int Missing = 255;
        const int SoloRoster = GroupRoster + 10;
        const int PairCount = GroupRoster * (GroupRoster + 1) / 2;
        const int SoloAgainstPairCount = GroupRoster * PairCount;
        const int GroupMatchCount = SoloAgainstPairCount + PairCount * (PairCount + 1) / 2;
        const int EscapeOffset = 3 * 2 * SoloRoster * SoloRoster;
        const int GroupOffset = EscapeOffset + 2 * 3 * 3 * GroupRoster * GroupRoster;
        static readonly Lazy<byte[]> data = new(Decode);
        static readonly Lazy<byte[]> hitAndRunLosses = new(() => Convert.FromBase64String(HitAndRunLosses));

        internal static void Warm() => _ = data.Value;

        static byte[] Decode()
        {
            using var input = new MemoryStream(Convert.FromBase64String(Payload));
            using var stream = new DeflateStream(input, CompressionMode.Decompress);
            var bytes = new byte[GroupOffset + 3 * GroupMatchCount * 6];
            int offset = 0;
            while (offset < bytes.Length)
            {
                int read = stream.Read(bytes, offset, bytes.Length - offset);
                if (read == 0) throw new InvalidDataException("Incomplete AI 2026 combat tables.");
                offset += read;
            }
            if (stream.ReadByte() != -1) throw new InvalidDataException("Unexpected AI 2026 combat table data.");
            return bytes;
        }

        internal static int Solo(int terrain, int own, int enemy, bool hitAndRun) =>
            data.Value[((terrain * 2 + (hitAndRun ? 1 : 0)) * SoloRoster + own) * SoloRoster + enemy];

        internal static bool HitAndRunWinsLess(int terrain, int own, int enemy)
        {
            int index = (terrain * SoloRoster + own) * SoloRoster + enemy;
            var measured = hitAndRunLosses.Value;
            return (index >> 3) < measured.Length && (measured[index >> 3] & (1 << (index & 7))) != 0;
        }

        internal static int Escape(int terrain, int health, bool crippled, int own, int enemy) =>
            data.Value[EscapeOffset + ((((crippled ? 1 : 0) * 3 + terrain) * 3 + health) * GroupRoster + own) * GroupRoster + enemy];

        internal static int Group(int terrain, int reference, int opponent, bool solo, int placement)
        {
            int matchup = solo ? reference * PairCount + opponent : SoloAgainstPairCount + PairIndex(reference, opponent, PairCount);
            return data.Value[GroupOffset + (terrain * GroupMatchCount + matchup) * 6 + placement];
        }

        internal static int PairIndex(int first, int second, int count)
        {
            int low = Math.Min(first, second), high = Math.Max(first, second);
            return low * (2 * count - low + 1) / 2 + high - low;
        }
    }

    internal sealed partial class ZAi2026
    {
        readonly Dictionary<int, (int Threat, double Until, int Band)> escapeDecisions = new();
        readonly List<int> expiredEscapeDecisions = new();

        bool CanUseCombatTables => world.UseAi2026CombatTables && world.CustomStatsInUse == null;
        int CombatReferenceBand => level == ZBotDifficulty.Noob ? 9 : level == ZBotDifficulty.Alright ? 8 : 7;

        static int NativeReferenceUnit(ZObject unit) => unit.Behavior is ZBehaviorValues behavior &&
            (behavior.On(ZBehaviorKey.Physical) || behavior.On(ZBehaviorKey.Impact)) ? -1 : DuelUnitIndex(unit);

        bool MatchesFreshReference(ZObject unit)
        {
            if (NativeReferenceUnit(unit) < 0 || unit.CripplingActive || unit.Health < unit.MaxHealth * .85 ||
                unit.Grenades > 0) return false;
            if (!unit.IsRobot || unit.IsHero) return !unit.IsHero;
            int expected = world.S.Unit(unit.Type)?.group_amount ?? 1;
            if (unit.Minions.Count + 1 != expected) return false;
            foreach (var member in unit.Minions)
                if (!Alive(member) || member.Stunned || member.Grenades > 0 || member.Health < member.MaxHealth * .85) return false;
            return true;
        }

        int ReferenceTerrain(ZObject first, ZObject second, int x, int y)
        {
            var map = world.Map;
            int terrain = (int)map.ClassAt(first.CenterX >> 4, first.CenterY >> 4);
            if (terrain > (int)ZClass.Water || (int)map.ClassAt(second.CenterX >> 4, second.CenterY >> 4) != terrain ||
                (int)map.ClassAt(x >> 4, y >> 4) != terrain ||
                (int)map.ClassAt((first.CenterX + x) >> 5, (first.CenterY + y) >> 5) != terrain ||
                (int)map.ClassAt((first.CenterX + second.CenterX) >> 5, (first.CenterY + second.CenterY) >> 5) != terrain)
                return -1;
            return terrain;
        }

        double CalibrateEngagement(double exchange, int result, bool inverted, bool group)
        {
            if (result == ZAi2026CombatTables.Missing) return exchange;
            int own = inverted ? result >> 4 : result & 15, hostile = inverted ? result & 15 : result >> 4;
            if (own < CombatReferenceBand && hostile < CombatReferenceBand) return exchange;
            double adjustment = group ? .16 : .22;
            return exchange * (own >= CombatReferenceBand ? 1 + adjustment : 1 - adjustment);
        }

        double CalibrateForecast(ZObject unit, ZObject target, double balance, ZObject expectedPartner = null,
            bool isolated = false)
        {
            if (!CanUseCombatTables || !MatchesFreshReference(unit) || !MatchesFreshReference(target) ||
                DuelAlreadyInProgress(unit, target)) return balance;
            var (x, y) = FiringApproach(unit, target);
            int terrain = ReferenceTerrain(unit, target, x, y);
            if (terrain < 0 || !ReferenceSides(unit, target, x, y, 0, !isolated, out var ally, out var enemy) ||
                expectedPartner != null && ally != expectedPartner) return balance;
            if (ally != null || enemy != null) return JudgeReferenceGroup(unit, target, ally, enemy, x, y, balance);
            if (!KnowsDuel(unit, target)) return balance;
            return CalibrateEngagement(balance, ZAi2026CombatTables.Solo(terrain,
                DuelUnitIndex(unit), DuelUnitIndex(target), false), inverted: false, group: false);
        }

        double JudgeReferenceGroup(ZObject own, ZObject enemy, ZObject ally, ZObject hostile, int firingX, int firingY, double exchange)
        {
            int result = GroupReference(own, enemy, ally, hostile, firingX, firingY, out bool inverted);
            return CalibrateEngagement(exchange, result, inverted, group: true);
        }

        int GroupReference(ZObject own, ZObject enemy, ZObject ally, ZObject hostile, int firingX, int firingY, out bool inverted)
        {
            inverted = false;
            if (world.SkirmishFriendlyFire || !MatchesFreshReference(own) || !MatchesFreshReference(enemy) ||
                ally != null && !MatchesFreshReference(ally) || hostile != null && !MatchesFreshReference(hostile))
                return ZAi2026CombatTables.Missing;
            int terrain = ReferenceTerrain(own, enemy, firingX, firingY);
            if (terrain < 0 || ally != null && ReferenceTerrain(ally, enemy, firingX, firingY) != terrain ||
                hostile != null && ReferenceTerrain(hostile, own, firingX, firingY) != terrain) return ZAi2026CombatTables.Missing;
            int a = DuelUnitIndex(own), b = DuelUnitIndex(enemy);
            int c = ally == null ? -1 : DuelUnitIndex(ally), d = hostile == null ? -1 : DuelUnitIndex(hostile);
            if (Math.Max(Math.Max(a, b), Math.Max(c, d)) >= ZAi2026CombatTables.GroupRoster) return ZAi2026CombatTables.Missing;

            ZObject variableFirst, variableSecond, opposite;
            int reference, opponent;
            if (ally == null || hostile == null)
            {
                inverted = ally != null;
                reference = inverted ? b : a;
                opponent = ZAi2026CombatTables.PairIndex(inverted ? a : b, inverted ? c : d, ZAi2026CombatTables.GroupRoster);
                variableFirst = inverted ? own : enemy;
                variableSecond = inverted ? ally : hostile;
                opposite = inverted ? enemy : own;
            }
            else
            {
                int allied = ZAi2026CombatTables.PairIndex(a, c, ZAi2026CombatTables.GroupRoster);
                int opposing = ZAi2026CombatTables.PairIndex(b, d, ZAi2026CombatTables.GroupRoster);
                if (allied == opposing) return ZAi2026CombatTables.Missing;
                inverted = allied > opposing;
                reference = Math.Min(allied, opposing);
                opponent = Math.Max(allied, opposing);
                variableFirst = inverted ? own : enemy;
                variableSecond = inverted ? ally : hostile;
                opposite = inverted ? enemy : own;
                var fixedSupport = inverted ? hostile : ally;
                long fixedSpacing = ZAiGeometry.DistanceSquared(opposite, fixedSupport.CenterX, fixedSupport.CenterY);
                int fixedPlacement = FormationPlacement(opposite, fixedSupport, variableFirst);
                if (fixedSpacing < 32 * 32 || fixedSpacing > 64 * 64 || fixedPlacement is not (0 or 2))
                    return ZAi2026CombatTables.Missing;
            }
            int placement = FormationPlacement(variableFirst, variableSecond, opposite);
            return placement < 0 ? ZAi2026CombatTables.Missing :
                ZAi2026CombatTables.Group(terrain, reference, opponent, ally == null || hostile == null, placement);
        }

        static int FormationPlacement(ZObject first, ZObject second, ZObject opposite) =>
            FormationPlacement(first.CenterX, first.CenterY, second.CenterX, second.CenterY, opposite.CenterX, opposite.CenterY);

        static int FormationPlacement(int firstX, int firstY, int secondX, int secondY, int oppositeX, int oppositeY)
        {
            double x = secondX - firstX, y = secondY - firstY;
            double spacing = x * x + y * y;
            double dx = oppositeX - (firstX + secondX) * .5;
            double dy = oppositeY - (firstY + secondY) * .5;
            double axis = dx * dx + dy * dy, projection = x * dx + y * dy;
            if (spacing < 20 * 20 || spacing > 132 * 132 || axis < 1 || projection * projection > .75 * spacing * axis) return -1;
            int separation = spacing < 48 * 48 ? 0 : spacing < 88 * 88 ? 2 : 4;
            return separation + (projection * projection >= .15 * spacing * axis ? 1 : 0);
        }

        int EscapeReference(ZObject unit, ZObject threat)
        {
            if (!CanUseCombatTables || AlreadyRetreating(unit, threat)) return ZAi2026CombatTables.Missing;
            if (escapeDecisions.TryGetValue(unit.Id, out var saved) && saved.Threat == threat.Id && world.Time < saved.Until)
                return saved.Band;
            if (escapeDecisions.Count > 64)
            {
                expiredEscapeDecisions.Clear();
                foreach (var item in escapeDecisions)
                    if (world.Time >= item.Value.Until) expiredEscapeDecisions.Add(item.Key);
                foreach (int id in expiredEscapeDecisions) escapeDecisions.Remove(id);
            }
            int probability = ReadEscapeReference(unit, threat);
            escapeDecisions[unit.Id] = (threat.Id, world.Time + 8, probability);
            return probability;
        }

        int ReadEscapeReference(ZObject unit, ZObject threat)
        {
            int own = NativeReferenceUnit(unit), enemy = NativeReferenceUnit(threat);
            double dx = unit.CenterX - threat.CenterX, dy = unit.CenterY - threat.CenterY;
            double length = Math.Sqrt(dx * dx + dy * dy);
            if (own < 0 || own >= ZAi2026CombatTables.MobileRoster || enemy < 0 || enemy >= ZAi2026CombatTables.GroupRoster || unit.IsMinion ||
                threat.IsMinion || !MatchesFreshReference(threat) || !MatchesEscapeLoadout(unit) ||
                !MatchesEscapeLoadout(threat) || !threat.CanAttackObject(unit) ||
                length <= threat.RangeTo(unit) || length > threat.RangeTo(unit) + 32)
                return ZAi2026CombatTables.Missing;
            int x = unit.CenterX + (int)(dx * 92 / length), y = unit.CenterY + (int)(dy * 92 / length);
            int terrain = ReferenceTerrain(unit, threat, x, y);
            if (terrain < 0 || world.EngageBarrierBetween(unit.CenterX, unit.CenterY, x, y)) return ZAi2026CombatTables.Missing;
            foreach (var contact in enemies)
                if ((contact.Leader ?? contact) != threat && CanInterveneInDuel(contact, unit, x, y, 3, 0))
                    return ZAi2026CombatTables.Missing;
            bool crippled = unit.CripplingActive;
            if (crippled && (unit.Behavior[ZBehaviorKey.GreenSpeed] != 100 || unit.Behavior[ZBehaviorKey.GreenAcceleration] != 0 ||
                unit.Behavior[ZBehaviorKey.YellowSpeed] != 90 || unit.Behavior[ZBehaviorKey.YellowAcceleration] != .35 ||
                unit.Behavior[ZBehaviorKey.RedSpeed] != 80 || unit.Behavior[ZBehaviorKey.RedAcceleration] != .8))
                return ZAi2026CombatTables.Missing;
            int band = (int)unit.HealthBand;
            // Samples start at the healthiest state in each band. Avoid optimistic results below that sample.
            long sampledPercent = band == 0 ? 85 : band == 1 ? 45 : 23;
            if ((long)unit.Health * 100 < unit.MaxHealth * sampledPercent) return ZAi2026CombatTables.Missing;
            return ZAi2026CombatTables.Escape(terrain, band, crippled || unit.IsRobot, own, enemy);
        }

        static bool MatchesEscapeLoadout(ZObject unit) => unit.U is ZUnitSettings stats &&
            unit.MoveSpeed == stats.move_speed && unit.AttackRadius == stats.attack_radius && unit.Damage == stats.Damage &&
            Math.Abs(unit.AttackSpeed - stats.attack_speed) < .001;
    }
}

using System;

namespace OpenZ.Sim
{
    internal sealed partial class ZAi2026
    {
        // CombatLab OpenZ profile (48455086), 50 trials per pairing and condition.
        // Full squads and full-health units start outside weapon range. Hit and Run applies to the row unit.
        const sbyte NoDuelReference = -128;
        static readonly sbyte[,] duelResults = {
            { -128, -71, -72, -72, -72, -72, -72, -52, -72, -72, -72, -72, -72, -72, -72, -72, -72, -70, -72, -72, -72, -72, -72, -72, -72, -72, -72, -72, -71, 72, -67 }, // grunt
            { 71, -128, -58, -68, -70, -70, 38, 68, -70, -72, -70, -71, -72, -72, -72, -72, -71, 60, -71, -72, -72, -58, -70, -61, -71, -63, -71, -71, 65, 72, 66 }, // psycho
            { 72, 58, -128, -63, -67, -66, 54, 72, 0, -27, 7, 40, -72, -72, -72, -63, 16, 72, 72, -58, -68, -54, -67, -56, -67, -60, -68, -71, 66, 72, 72 }, // sniper
            { 72, 68, 63, -128, -45, 20, 59, 70, -44, -61, -62, -64, -68, -72, -72, -69, -54, 68, -21, -60, -72, 52, -64, 59, -63, 58, -59, -72, 70, 72, 71 }, // tough
            { 72, 70, 67, 45, -128, 60, 66, 72, 22, -59, -47, 53, -69, -72, -72, -70, -22, 70, 12, -52, -72, 66, 15, 67, -54, 65, -57, -57, 71, 72, 72 }, // pyro
            { 72, 70, 66, -20, -60, -128, 66, 72, -7, -28, -1, 55, -47, -72, -72, -64, 11, 72, 72, -55, -72, 60, -61, 63, -61, 60, -63, -68, 70, 72, 72 }, // laser
            { 72, -38, -54, -59, -66, -66, -128, 72, 72, 72, 72, 72, -67, -66, -66, -68, 72, 72, 72, -61, -59, -56, 72, 72, 72, -57, 72, -67, 67, 72, 72 }, // electrobot
            { 52, -68, -72, -70, -72, -72, -72, -128, -48, -59, -40, -72, -72, -72, -72, -72, -72, -50, -72, -71, -72, -72, -72, -70, -72, -71, -72, -72, -70, 72, -54 }, // jeep
            { 72, 70, 0, 44, -22, 7, -72, 48, -128, -50, -56, -61, -60, -70, -72, -65, -51, 45, 15, 11, -70, -72, -62, 52, -62, 45, -57, -63, 34, 72, 70 }, // light
            { 72, 72, 27, 61, 59, 28, -72, 59, 50, -128, -17, -54, -42, -54, -52, -43, -3, 72, 55, 58, -56, -72, -3, 62, -54, 60, -29, -60, 62, 72, 71 }, // medium
            { 72, 70, -7, 62, 47, 1, -72, 40, 56, 17, -128, -51, -32, -61, -60, -49, -29, 36, 58, 24, -67, -72, -29, 62, -57, 60, -44, -58, 60, 72, 71 }, // mtank
            { 72, 71, -40, 64, -53, -55, -72, 72, 61, 54, 51, -128, -49, -56, -56, -51, -48, 67, 65, 42, -63, -72, 19, 66, -53, 63, 16, -49, 57, 72, 72 }, // flame_tank
            { 72, 72, 72, 68, 69, 47, 67, 72, 60, 42, 32, 49, -128, -25, -49, 7, 48, 72, 71, 55, 17, 62, 38, 65, -36, 65, 29, -54, 64, 72, 72 }, // heavy
            { 72, 72, 72, 72, 72, 72, 66, 72, 70, 54, 61, 56, 25, -128, -14, 43, 67, 72, 72, 49, 72, 62, 43, 67, 6, 66, 16, -48, 72, 72, 72 }, // missile_launcher
            { 72, 72, 72, 72, 72, 72, 66, 72, 72, 52, 60, 56, 49, 14, -128, 57, 67, 72, 72, 49, 72, 59, 40, 67, 9, 64, 15, -47, 72, 72, 72 }, // mslr_1996
            { 72, 72, 63, 69, 70, 64, 68, 72, 65, 43, 49, 51, -7, -43, -57, -128, 4, 72, 72, 60, 48, 64, 48, 67, -22, 66, 35, -54, 66, 72, 72 }, // mammoth
            { 72, 71, -16, 54, 22, -11, -72, 72, 51, 3, 29, 48, -48, -67, -67, -4, -128, 70, 58, 32, -71, -72, -26, 65, -60, 62, -18, -63, 61, 72, 72 }, // bizon
            { 70, -60, -72, -68, -70, -72, -72, 50, -45, -72, -36, -67, -72, -72, -72, -72, -70, -128, -128, -128, -128, -72, -72, -68, -71, -72, -71, -72, -72, -128, -128 }, // gatling
            { 72, 71, -72, 21, -12, -72, -72, 72, -15, -55, -58, -65, -71, -72, -72, -72, -58, -128, -128, -128, -128, -72, -72, 33, -64, -72, -55, -60, -72, -128, -128 }, // gun
            { 72, 72, 58, 60, 52, 55, 61, 71, -11, -58, -24, -42, -55, -49, -49, -60, -32, -128, -128, -128, -128, 8, -56, -3, -58, 1, -58, -72, 46, -128, -128 }, // howitzer
            { 72, 72, 68, 72, 72, 72, 59, 72, 70, 56, 67, 63, -17, -72, -72, -48, 71, -128, -128, -128, -128, 59, 52, 70, 60, 65, 55, 7, 36, -128, -128 }, // missile_cannon
            { 72, 58, 54, -52, -66, -60, 56, 72, 72, 72, 72, 72, -62, -62, -59, -64, 72, 72, 72, -8, -59, -128, 72, 72, 72, -12, 72, -62, 56, 72, 72 }, // apc:electrobot
            { 72, 70, 67, 64, -15, 61, -72, 72, 62, 3, 29, -19, -38, -43, -40, -48, 26, 72, 72, 56, -52, -72, -128, 64, -54, 62, -18, -52, 59, 72, 72 }, // apc:laser
            { 72, 61, 56, -59, -67, -63, -72, 70, -52, -62, -62, -66, -65, -67, -67, -67, -65, 68, -33, 3, -70, -72, -64, -128, -68, 0, -64, -65, 44, 72, 69 }, // apc:psycho
            { 72, 71, 67, 63, 54, 61, -72, 72, 62, 54, 57, 53, 36, -6, -9, 22, 60, 71, 64, 58, -60, -72, 54, 68, -128, 65, 41, 50, 65, 72, 72 }, // apc:pyro
            { 72, 63, 60, -58, -65, -60, 57, 71, -45, -60, -60, -63, -65, -66, -64, -66, -62, 72, 72, -1, -65, 12, -62, 0, -65, -128, -62, -66, 38, 72, 72 }, // apc:sniper
            { 72, 71, 68, 59, 57, 63, -72, 72, 57, 29, 44, -16, -29, -16, -15, -35, 18, 71, 55, 58, -55, -72, 18, 64, -41, 62, -128, -49, 62, 72, 72 }, // apc:tough
            { 72, 71, 71, 72, 57, 68, 67, 72, 63, 60, 58, 49, 54, 48, 47, 54, 63, 72, 60, 72, -7, 62, 52, 65, -50, 66, 49, -128, 72, 72, 72 }, // evilzod
            { 71, -65, -66, -70, -71, -70, -67, 70, -34, -62, -60, -57, -64, -72, -72, -66, -61, 72, 72, -46, -36, -56, -59, -44, -65, -38, -62, -72, -128, 72, 47 }, // heroes
            { -72, -72, -72, -72, -72, -72, -72, -72, -72, -72, -72, -72, -72, -72, -72, -72, -72, -128, -128, -128, -128, -72, -72, -72, -72, -72, -72, -72, -72, -128, -128 }, // shuttle
            { 67, -66, -72, -71, -72, -72, -72, 54, -70, -71, -71, -72, -72, -72, -72, -72, -72, -128, -128, -128, -128, -72, -72, -69, -72, -72, -72, -72, -47, -128, -128 }, // crane
        };

        // High byte is the row unit's win percentage. Low byte is its average HP loss percentage.
        // Native tracked Hit and Run: 1789620e4250.
        static readonly ushort[,] hitAndRunMatchups = {
            { 25652, 100, 100, 100, 100, 100, 100, 1124, 100, 100, 100, 100, 100, 100, 100, 100, 100, 78, 100, 100, 100, 100, 100, 100, 100, 100, 100, 100, 100, 25600, 100 }, // grunt
            { 25604, 25649, 100, 6745, 4700, 100, 100, 25625, 100, 100, 100, 100, 100, 100, 100, 100, 100, 75, 83, 100, 100, 100, 100, 100, 100, 100, 100, 100, 12889, 25600, 25623 }, // psycho
            { 25601, 25600, 25629, 25600, 25105, 15955, 25600, 25600, 25098, 16971, 25600, 25600, 100, 100, 100, 100, 25600, 25600, 25600, 3164, 23047, 15951, 24135, 25607, 25641, 100, 15442, 100, 25620, 25600, 25600 }, // sniper
            { 25601, 25607, 24120, 15951, 19516, 100, 23099, 25608, 2147, 100, 100, 100, 100, 100, 100, 100, 100, 25621, 100, 100, 100, 12900, 100, 25150, 100, 100, 100, 100, 25619, 25600, 25606 }, // tough
            { 25601, 25609, 19511, 25147, 21543, 21564, 25625, 25605, 100, 100, 612, 100, 100, 100, 100, 100, 611, 25615, 593, 97, 100, 25630, 611, 25629, 100, 12374, 100, 100, 25611, 25600, 25603 }, // pyro
            { 25600, 25606, 25625, 25600, 25600, 24632, 25625, 25600, 25123, 20032, 25624, 25613, 612, 100, 100, 100, 25600, 25600, 25600, 2143, 100, 21069, 100, 25625, 25626, 1124, 22073, 100, 25610, 25600, 25600 }, // laser
            { 25601, 25627, 3172, 100, 100, 100, 12899, 25600, 25600, 25600, 25600, 25600, 100, 100, 100, 100, 25600, 25600, 25600, 5215, 12850, 100, 25600, 25600, 25600, 25644, 25600, 100, 25622, 25600, 25600 }, // electrobot
            { 19492, 100, 100, 100, 100, 100, 100, 610, 100, 100, 1123, 100, 100, 100, 100, 100, 100, 100, 100, 100, 100, 100, 100, 100, 100, 100, 100, 100, 100, 25600, 100 }, // jeep
            { 25600, 25602, 17982, 25619, 25608, 5727, 100, 17443, 6242, 100, 100, 100, 100, 100, 100, 100, 100, 18983, 100, 1635, 100, 100, 100, 25628, 612, 100, 100, 100, 6753, 25600, 25609 }, // light
            { 25600, 25600, 24590, 25600, 25600, 25094, 100, 24580, 25600, 8287, 25600, 25600, 612, 100, 100, 612, 25600, 25603, 25600, 7777, 100, 100, 2147, 25603, 22036, 25665, 25108, 100, 24610, 25600, 25605 }, // medium
            { 25600, 25602, 14904, 25632, 25612, 12366, 100, 21522, 25659, 13405, 6243, 100, 100, 100, 100, 100, 20567, 14895, 24145, 15449, 100, 100, 100, 25638, 100, 25677, 3681, 100, 19530, 25600, 25605 }, // mtank
            { 25600, 25603, 2141, 25632, 9820, 1122, 100, 25601, 25640, 25667, 25679, 25697, 100, 100, 100, 100, 25679, 25094, 25629, 19520, 100, 100, 21587, 25624, 100, 25636, 16990, 100, 20539, 25600, 25600 }, // flame_tank
            { 25600, 25600, 25092, 25600, 25600, 25600, 25600, 25600, 25600, 25606, 25600, 25600, 2659, 100, 100, 8799, 25600, 25600, 25600, 21565, 20520, 25640, 15438, 25610, 20020, 25634, 25632, 100, 25602, 25600, 25602 }, // heavy
            { 25600, 25600, 25600, 25600, 25600, 25600, 25600, 25600, 25602, 25607, 25600, 25600, 25608, 6753, 100, 25631, 25600, 25600, 25600, 25165, 25600, 25645, 25662, 25603, 25617, 25628, 25626, 100, 25601, 25600, 25600 }, // missile_launcher
            { 25600, 25600, 25600, 25600, 25600, 25600, 25600, 25600, 25600, 25600, 25600, 25600, 25600, 13918, 100, 25650, 25600, 25600, 25600, 25165, 25600, 25637, 25655, 25601, 25604, 25627, 25615, 100, 25600, 25600, 25600 }, // mslr_1996
            { 25600, 25600, 25600, 25600, 25600, 25600, 25600, 25600, 25600, 25617, 25600, 25600, 25600, 100, 100, 10846, 25600, 25600, 25600, 22068, 25600, 25628, 19519, 25611, 13880, 25630, 25644, 100, 25601, 25600, 25602 }, // mammoth
            { 25600, 25603, 20011, 25639, 25611, 18501, 100, 25603, 25157, 5731, 1636, 100, 100, 100, 100, 100, 9314, 25610, 24143, 5730, 100, 100, 100, 25645, 100, 20058, 100, 100, 25645, 25600, 25602 }, // bizon
            { 25611, 100, 100, 100, 100, 100, 100, 23086, 2657, 100, 3680, 1123, 100, 100, 100, 100, 100, 0, 0, 0, 0, 100, 100, 100, 100, 100, 100, 100, 100, 0, 0 }, // gatling
            { 25600, 25606, 100, 13397, 7765, 100, 100, 25603, 100, 100, 100, 100, 100, 100, 100, 100, 100, 0, 0, 0, 0, 100, 100, 19030, 100, 100, 100, 100, 100, 0, 0 }, // gun
            { 25600, 25601, 24071, 24100, 21022, 19992, 25643, 25609, 10310, 100, 6239, 100, 100, 2140, 2140, 100, 4193, 0, 0, 0, 0, 15459, 100, 11863, 100, 11870, 100, 100, 19524, 0, 0 }, // howitzer
            { 25600, 25600, 24581, 25600, 25600, 25601, 25649, 25600, 25609, 25662, 25620, 25634, 3172, 100, 100, 2148, 25608, 0, 0, 0, 0, 25649, 23614, 25608, 25646, 25629, 25662, 3682, 18986, 0, 0 }, // missile_cannon
            { 25600, 25600, 25611, 25600, 25600, 25600, 25662, 25600, 25600, 25600, 25600, 25600, 100, 100, 100, 100, 25600, 25600, 25600, 13876, 1633, 12899, 25600, 25600, 25600, 25624, 25600, 100, 25621, 25600, 25600 }, // apc:electrobot
            { 25600, 25600, 25637, 25600, 25600, 25617, 100, 25600, 25600, 25600, 25600, 25600, 5730, 100, 100, 1124, 25600, 25600, 25600, 11304, 100, 100, 11868, 25600, 25600, 24649, 25600, 21088, 24114, 25600, 25600 }, // apc:laser
            { 25602, 25629, 7267, 100, 100, 100, 100, 25609, 100, 100, 100, 100, 100, 100, 100, 100, 100, 25633, 98, 100, 100, 100, 100, 1124, 100, 100, 100, 100, 15447, 25600, 25613 }, // apc:psycho
            { 25601, 25607, 25632, 25635, 25658, 22090, 100, 25602, 25640, 24132, 23623, 100, 9312, 100, 100, 7265, 24647, 25608, 25663, 25144, 100, 100, 5730, 25623, 5218, 25643, 16469, 25670, 23096, 25600, 25602 }, // apc:pyro
            { 25600, 25600, 25635, 25600, 25604, 25129, 25600, 25600, 25600, 25600, 25600, 25600, 100, 100, 100, 100, 25600, 25600, 25600, 1597, 15395, 24113, 25600, 25600, 25600, 11361, 25600, 100, 24639, 25600, 25600 }, // apc:sniper
            { 25600, 25601, 25621, 25612, 25600, 25640, 100, 25604, 25647, 15954, 22607, 25669, 3171, 100, 100, 8288, 25665, 25606, 25665, 21568, 100, 100, 612, 25613, 9301, 25662, 11867, 21088, 24619, 25600, 25603 }, // apc:tough
            { 25600, 25607, 25607, 25600, 25656, 25617, 25620, 25601, 25635, 25644, 25652, 25686, 25667, 25175, 25694, 25667, 25635, 25601, 25645, 25600, 100, 25639, 25156, 25625, 100, 25623, 25172, 12877, 25601, 25600, 25602 }, // evilzod
            { 25600, 20551, 25128, 100, 100, 100, 25650, 25654, 22064, 100, 610, 610, 93, 100, 100, 88, 0, 25600, 25600, 574, 7755, 8789, 100, 100, 100, 100, 100, 100, 45, 25600, 16908 }, // heroes
            { 100, 100, 100, 100, 100, 100, 100, 100, 100, 100, 100, 100, 100, 100, 100, 100, 100, 0, 0, 0, 0, 100, 100, 100, 100, 100, 100, 100, 100, 0, 0 }, // shuttle
            { 25619, 100, 100, 100, 100, 100, 100, 25666, 100, 100, 100, 100, 100, 100, 100, 100, 100, 0, 0, 0, 0, 100, 100, 100, 100, 100, 100, 100, 95, 0, 0 }, // crane
        };

        static int DuelTypeIndex(string type) => type switch
        {
            "grunt" => 0,
            "psycho" => 1,
            "sniper" => 2,
            "tough" => 3,
            "pyro" => 4,
            "laser" => 5,
            "electrobot" => 6,
            "jeep" => 7,
            "light" => 8,
            "medium" => 9,
            "mtank" => 10,
            "flame_tank" => 11,
            "heavy" => 12,
            "missile_launcher" => 13,
            "mslr_1996" => 14,
            "mammoth" => 15,
            "bizon" => 16,
            "gatling" => 17,
            "gun" => 18,
            "howitzer" => 19,
            "missile_cannon" => 20,
            "apc:electrobot" => 21,
            "apc:laser" => 22,
            "apc:psycho" => 23,
            "apc:pyro" => 24,
            "apc:sniper" => 25,
            "apc:tough" => 26,
            "evilzod" => 27,
            "heroes" => 28,
            "shuttle" => 29,
            "crane" => 30,
            _ => -1
        };

        static int DuelUnitIndex(ZObject unit)
        {
            if (unit.UsesHeavy1996 || unit.Stunned || unit.Behavior?.On(ZBehaviorKey.Enabled) == true) return -1;
            if (unit.IsHero) return unit.Hero.Id == ZHeroSquads.AlanBrad ? DuelTypeIndex("heroes") : -1;
            if (unit.Type == "apc" && unit.Passengers.Count > 0) return DuelTypeIndex("apc:" + unit.PassengerType);
            if (unit.UsesClassicMissileLauncher) return DuelTypeIndex("mslr_1996");
            return DuelTypeIndex(unit.Type);
        }

        static int HitAndRunMatchup(int own, ZObject target)
        {
            int enemy = DuelUnitIndex(target);
            return enemy < 0 ? 0 : hitAndRunMatchups[own, enemy];
        }

        static bool FightingElsewhere(ZObject unit, ZObject opponent)
        {
            var target = unit.AttackObject;
            return target != null && target != opponent && target.Leader != opponent && opponent.Leader != target &&
                (target.Leader == null || target.Leader != opponent.Leader) && unit.WithinAttackRadius(target);
        }

        bool DuelAlreadyInProgress(ZObject unit, ZObject target)
        {
            if (world.Time - unit.LastEnemyHit < 2) return true;
            if (unit.AttackObject is { IsUnit: true } engaged && Alive(engaged) &&
                unit.WithinAttackRadius(engaged)) return true;
            if (target != null && FiringAtGroup(target, unit) && target.WithinAttackRadius(unit)) return true;
            foreach (var member in unit.Minions)
                if (Alive(member) && (world.Time - member.LastEnemyHit < 2 ||
                    member.AttackObject is { IsUnit: true } contact && Alive(contact) &&
                    member.WithinAttackRadius(contact))) return true;
            return false;
        }

        double JudgeDuel(ZObject unit, ZObject target, double exchange, bool openingAttack)
        {
            if (unit.IsMinion || !target.IsUnit || target.IsMinion || !target.CanAttack() ||
                DuelAlreadyInProgress(unit, target) ||
                tuning.DuelJudgmentChance < 1 &&
                Occasion(unit.Id, target.Id, (int)Tactic.DuelJudgment) >= tuning.DuelJudgmentChance)
                return exchange;
            var (x, y) = FiringApproach(unit, target);
            if (!openingAttack || !CanUseCombatTables || !MatchesFreshReference(unit) || !MatchesFreshReference(target))
                return IsIsolatedDuel(unit, target, x, y, clearance: 0) ? AdjustForDuelReference(unit, target, exchange) : exchange;
            if (!ReferenceSides(unit, target, x, y, 0, true, out var ally, out var hostile)) return exchange;
            if (ally != null || hostile != null) return JudgeReferenceGroup(unit, target, ally, hostile, x, y, exchange);
            int terrain = ReferenceTerrain(unit, target, x, y);
            double previous = AdjustForDuelReference(unit, target, exchange);
            if (terrain < 0) return previous;
            int measured = ZAi2026CombatTables.Solo(terrain, DuelUnitIndex(unit), DuelUnitIndex(target), false);
            // The existing ground correction already uses the matched native duel data. Keep its health-adjusted scale.
            return terrain == 0 && previous != exchange ? previous :
                CalibrateEngagement(previous, measured, inverted: false, group: false);
        }

        bool IsIsolatedDuel(ZObject unit, ZObject target, int firingX, int firingY, int clearance) =>
            ReferenceSides(unit, target, firingX, firingY, clearance, false, out _, out _);

        bool ReferenceSides(ZObject unit, ZObject target, int firingX, int firingY, int clearance, bool allowPair,
            out ZObject friendly, out ZObject hostile)
        {
            friendly = hostile = null;
            // A stock squad is a single roster entry. Its individual members cannot stand in for the whole squad.
            if (unit.IsMinion || target.IsMinion || !unit.CanAttackObject(target) || !target.CanAttackObject(unit) ||
                FightingElsewhere(unit, target) || FightingElsewhere(target, unit)) return false;

            double approach = SalvageTravel(unit, firingX, firingY);
            if (!double.IsFinite(approach)) return false;
            double joinWindow = 2.5 + Math.Min(3, approach);
            foreach (var ally in allies)
                if ((ally.Leader ?? ally) != unit &&
                    CanInterveneInDuel(ally, target, target.CenterX, target.CenterY, joinWindow, clearance))
                {
                    var group = ally.Leader ?? ally;
                    if (!allowPair || friendly != null && friendly != group) return false;
                    friendly = group;
                }
            foreach (var enemy in enemies)
                if ((enemy.Leader ?? enemy) != target &&
                    (CanInterveneInDuel(enemy, unit, firingX, firingY, joinWindow, clearance) ||
                     (firingX != unit.CenterX || firingY != unit.CenterY) &&
                     CanInterveneInDuel(enemy, unit, unit.CenterX, unit.CenterY, joinWindow, clearance)))
                {
                    var group = enemy.Leader ?? enemy;
                    if (!allowPair || hostile != null && hostile != group) return false;
                    hostile = group;
                }
            if (world.FortGunEnabled)
                foreach (var fort in forts)
                    if (FortIntervenesInDuel(fort, target.CenterX, target.CenterY)) return false;
            return true;
        }

        bool CanInterveneInDuel(ZObject other, ZObject target, int x, int y, double window, int clearance)
        {
            if (other.IsFort) return FortIntervenesInDuel(other, x, y);
            if (!other.IsUnit || !Alive(other) || other.Stunned) return false;
            double reach = other.RangeTo(target) + clearance;
            if (other.CanMove) reach += Math.Min(96, other.MoveSpeed * window);
            return reach > 0 && ZAiGeometry.DistanceSquared(other, x, y) <= reach * reach &&
                other.CanAttackObject(target) && !world.EngageBarrierBetween(other.CenterX, other.CenterY, x, y) &&
                (!other.LosActive || world.Sight.Clear(other.CenterX, other.CenterY, world.Sight.ExemptOf(other), x, y, 0));
        }

        bool FortIntervenesInDuel(ZObject fort, int x, int y)
        {
            if (!world.FortGunEnabled || fort.FortGunDestroyed || !Alive(fort)) return false;
            var gun = world.S.Unit("howitzer");
            if (gun == null || gun.Damage <= 0) return false;
            long range = ZObject.FortGunRange(gun);
            return ZAiGeometry.DistanceSquared(fort, x, y) <= range * range && fort.FortGunCanReach(x, y);
        }

        static double AdjustForDuelReference(ZObject unit, ZObject target, double exchange)
        {
            int own = DuelUnitIndex(unit), enemy = DuelUnitIndex(target);
            if (own < 0 || enemy < 0) return exchange;
            int edge = duelResults[own, enemy];
            if (edge == NoDuelReference) return exchange;

            // Adjust the bias of the base weapon estimate at full health. Keep the actual HP,
            // avoidance, support and weapon conditions from the live estimate.
            double reference = (110.0 + edge) / (110.0 - edge);
            double stock = ZAiCombat.Exchange(unit, target, false) *
                (unit.MaxHealth / (double)Math.Max(1, unit.Health)) *
                (target.Health / (double)Math.Max(1, target.MaxHealth));
            double correction = Math.Clamp(Math.Sqrt(reference / Math.Max(.05, stock)), .62, 1.60);
            if (FightingElsewhere(unit, target) || FightingElsewhere(target, unit))
                correction = 1 + .25 * (correction - 1);
            return exchange * correction;
        }
    }
}

using System;

namespace OpenZ.Sim
{
    internal sealed partial class ZAi2026
    {
        // Full squads and full-health vehicles start outside weapon range.
        // CombatLab OpenZ profile (364b35a2), 50 trials per directed matchup. Entries combine wins and remaining health.
        const sbyte NoDuelReference = -128;
        static readonly sbyte[,] duelResults = {
            { -128, -71, -72, -72, -72, -72, -72, -52, -72, -72, -72, -72, -72, -72, -72, -72, -72, -70, -72, -72, -72 }, // grunt
            { 71, -128, -58, -68, -70, -70, 38, 68, -70, -72, -70, -72, -72, -72, -72, -72, -71, 60, -71, -72, -72 }, // psycho
            { 72, 58, -128, -63, -67, -66, 54, 72, 0, -27, 7, 11, -72, -72, -72, -63, 16, 72, 72, -58, -68 }, // sniper
            { 72, 68, 63, -128, -45, 20, 59, 70, -44, -61, -62, -72, -68, -72, -72, -69, -54, 68, -21, -60, -72 }, // tough
            { 72, 70, 67, 45, -128, 60, 66, 72, 22, -59, -47, -72, -69, -72, -72, -70, -22, 70, 12, -52, -72 }, // pyro
            { 72, 70, 66, -20, -60, -128, 66, 72, -7, -28, -1, -55, -47, -72, -72, -64, 11, 72, 72, -55, -72 }, // laser
            { 72, -38, -54, -59, -66, -66, -128, 72, 72, 72, 72, 66, -67, -66, -66, -68, 72, 72, 72, -61, -59 }, // electrobot
            { 52, -68, -72, -70, -72, -72, -72, -128, -48, -59, -40, -72, -72, -72, -72, -72, -72, -50, -72, -71, -72 }, // jeep
            { 72, 70, 0, 44, -22, 7, -72, 48, -128, -50, -56, -66, -60, -70, -72, -65, -51, 45, 15, 11, -70 }, // light
            { 72, 72, 27, 61, 59, 28, -72, 59, 50, -128, -17, -49, -42, -54, -52, -43, -3, 72, 55, 58, -56 }, // medium
            { 72, 70, -7, 62, 47, 1, -72, 40, 56, 17, -128, -59, -32, -61, -60, -49, -29, 36, 58, 24, -67 }, // mtank
            { 72, 72, -11, 72, 72, 55, -66, 72, 66, 49, 59, -128, -47, -45, -68, -53, 52, 72, 72, 29, -31 }, // flame_tank
            { 72, 72, 72, 68, 69, 47, 67, 72, 60, 42, 32, 47, -128, -25, -49, 7, 48, 72, 71, 55, 17 }, // heavy
            { 72, 72, 72, 72, 72, 72, 66, 72, 70, 54, 61, 45, 25, -128, -14, 43, 67, 72, 72, 49, 72 }, // missile_launcher
            { 72, 72, 72, 72, 72, 72, 66, 72, 72, 52, 60, 68, 49, 14, -128, 57, 67, 72, 72, 49, 72 }, // mslr_1996
            { 72, 72, 63, 69, 70, 64, 68, 72, 65, 43, 49, 53, -7, -43, -57, -128, 4, 72, 72, 60, 48 }, // mammoth
            { 72, 71, -16, 54, 22, -11, -72, 72, 51, 3, 29, -52, -48, -67, -67, -4, -128, 70, 58, 32, -71 }, // bizon
            { 70, -60, -72, -68, -70, -72, -72, 50, -45, -72, -36, -72, -72, -72, -72, -72, -70, -128, 72, -72, -72 }, // gatling
            { 72, 71, -72, 21, -12, -72, -72, 72, -15, -55, -58, -72, -71, -72, -72, -72, -58, -72, -128, -72, -72 }, // gun
            { 72, 72, 58, 60, 52, 55, 61, 71, -11, -58, -24, -29, -55, -49, -49, -60, -32, 72, 72, -128, 72 }, // howitzer
            { 72, 72, 68, 72, 72, 72, 59, 72, 70, 56, 67, 31, -17, -72, -72, -48, 71, 72, 72, -72, -128 }, // missile_cannon
        };

        static int DuelUnitIndex(ZObject unit)
        {
            if (unit.IsHero || unit.UsesHeavy1996 || unit.Stunned || unit.Behavior?.On(ZBehaviorKey.Enabled) == true) return -1;
            if (unit.UsesClassicMissileLauncher) return 14;
            return DuelTypeIndex(unit.Type);
        }

        static int DuelTypeIndex(string type)
        {
            return type switch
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
                "mammoth" => 15,
                "bizon" => 16,
                "gatling" => 17,
                "gun" => 18,
                "howitzer" => 19,
                "missile_cannon" => 20,
                _ => -1
            };
        }

        static bool FightingElsewhere(ZObject unit, ZObject opponent)
        {
            var target = unit.AttackObject;
            return target != null && target != opponent && target.Leader != opponent && opponent.Leader != target &&
                (target.Leader == null || target.Leader != opponent.Leader) && unit.WithinAttackRadius(target);
        }

        static double AdjustForDuelReference(ZObject unit, ZObject target, double exchange)
        {
            if (!target.IsUnit || !target.CanAttack()) return exchange;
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

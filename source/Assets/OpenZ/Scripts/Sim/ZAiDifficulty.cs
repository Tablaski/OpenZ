using System;

namespace OpenZ.Sim
{
    internal static class ZAiDifficulty
    {
        internal static bool IsValid(ZBotDifficulty level) => level >= ZBotDifficulty.Normal && level <= ZBotDifficulty.Zod;
        internal static bool IsModern(ZBotDifficulty level) => level >= ZBotDifficulty.Noob && level <= ZBotDifficulty.Zod;
        internal static ZBotDifficulty InGeneration(ZBotDifficulty level, bool modern) =>
            IsModern(level) == modern ? level : modern ? ZBotDifficulty.Skilled : ZBotDifficulty.Normal;
        internal static readonly ZBotDifficulty[] Modern = { ZBotDifficulty.Noob, ZBotDifficulty.Alright, ZBotDifficulty.Skilled, ZBotDifficulty.Zod };

        internal static string Label(ZBotDifficulty level) => level == ZBotDifficulty.Normal ? "Medium" : level.ToString();

        internal static string Hint(ZBotDifficulty level) => level switch
        {
            ZBotDifficulty.Noob => "Reacts slowly and makes frequent judgment mistakes.",
            ZBotDifficulty.Alright => "Uses flanking and ambushes, with slower reactions than Skilled.",
            ZBotDifficulty.Skilled => "Uses range, reinforcements and coordinated attacks.",
            ZBotDifficulty.Zod => "Micromanages fronts and looks for openings at forts.",
            ZBotDifficulty.Easy => "The classic opponent with a slower start and smaller attacks.",
            ZBotDifficulty.Hard => "The classic opponent with more aggressive attacks.",
            _ => "The classic OpenZ opponent."
        };
    }

    internal sealed class ZAiTuning
    {
        internal readonly double OrderCooldown, FortReaction, FortRankingError, FortHorizon, FortBuildDelay;
        internal readonly double Opening, Tactics, Strategy, Memory, Attention, Help, AllForOne;
        internal readonly double MissProduction, MissVehicle, MissGrenades, IdleChance, BadFight, SalvageChance;
        internal readonly double RushCancelChance;
        internal readonly double EngageRatio, HoldRatio, ReengageRatio, WithdrawalChance, DefenseCheckChance, FlagCheckChance, ApproachSupportWeight;
        internal readonly double RetreatSafetyChance;
        internal readonly double DuelJudgmentChance;
        internal readonly double AdvancedTacticChance, EarlyAssaultChance, EarlyAssaultStart, CraneAssaultChance;
        internal readonly int CaptureHorizon, FightHorizon, RunnerAlternatives, FrontCapacity;
        internal static ZAiTuning For(ZBotDifficulty level) => profiles[(int)level - (int)ZBotDifficulty.Noob];

        static readonly ZAiTuning[] profiles = {
            new ZAiTuning(1.6, 1.9, .65, 20, 22, 5, .95, 8, 5, 8, .25, .45, .12, .12, .35, .18, .35, 0, 0,
                engageRatio: .78, holdRatio: .78, reengageRatio: 1, withdrawalChance: 0, defenseCheckChance: .72, flagCheckChance: .60, approachSupportWeight: .32, retreatSafetyChance: 0,
                advancedTacticChance: 0, earlyAssaultChance: 0, earlyAssaultStart: 300, craneAssaultChance: 0,
                duelJudgmentChance: .45, captureHorizon: 4, fightHorizon: 2, runnerAlternatives: 1, frontCapacity: 1),
            new ZAiTuning(1.35, 1.2, .22, 28, 14, 1.1, .65, 5.5, 16, 3, .72, .90, .03, .07, .10, .06, .08, .55, .75,
                engageRatio: .86, holdRatio: .82, reengageRatio: 1.1, withdrawalChance: 1, defenseCheckChance: 1, flagCheckChance: .75, approachSupportWeight: .75, retreatSafetyChance: .75,
                advancedTacticChance: .75, earlyAssaultChance: .12, earlyAssaultStart: 180, craneAssaultChance: .45,
                duelJudgmentChance: .72, captureHorizon: 5, fightHorizon: 2, runnerAlternatives: 1, frontCapacity: 1),
            new ZAiTuning(1, .65, .10, 32, 10, .30, .45, 5, 24, 1.5, .95, 1, 0, 0, 0, 0, 0, .85, 1,
                engageRatio: .96, holdRatio: .90, reengageRatio: 1.2, withdrawalChance: 1, defenseCheckChance: 1, flagCheckChance: 1, approachSupportWeight: 1, retreatSafetyChance: .90,
                advancedTacticChance: 1, earlyAssaultChance: .22, earlyAssaultStart: 150, craneAssaultChance: .75,
                duelJudgmentChance: 1, captureHorizon: 7, fightHorizon: 3, runnerAlternatives: 2, frontCapacity: 1),
            new ZAiTuning(.75, .25, 0, 40, 8, .12, .25, 2, 35, .5, 1, 1, 0, 0, 0, 0, 0, 1, 1,
                engageRatio: .96, holdRatio: .90, reengageRatio: 1.2, withdrawalChance: 1, defenseCheckChance: 1, flagCheckChance: 1, approachSupportWeight: 1, retreatSafetyChance: 1,
                advancedTacticChance: 1, earlyAssaultChance: 1, earlyAssaultStart: 0, craneAssaultChance: 1,
                duelJudgmentChance: 1, captureHorizon: 8, fightHorizon: 3, runnerAlternatives: 3, frontCapacity: 2)
        };

        ZAiTuning(double orderCooldown, double fortReaction, double fortRankingError, double fortHorizon, double fortBuildDelay, double opening, double tactics, double strategy, double memory,
            double attention, double help, double allForOne, double missProduction, double missVehicle,
            double missGrenades, double idleChance, double badFight, double rushCancelChance, double salvageChance,
            double engageRatio, double holdRatio, double reengageRatio, double withdrawalChance, double defenseCheckChance,
            double flagCheckChance, double approachSupportWeight, double retreatSafetyChance,
            double advancedTacticChance, double earlyAssaultChance, double earlyAssaultStart, double craneAssaultChance,
            double duelJudgmentChance, int captureHorizon, int fightHorizon, int runnerAlternatives, int frontCapacity)
        {
            OrderCooldown = orderCooldown; FortReaction = fortReaction; FortRankingError = fortRankingError;
            FortHorizon = fortHorizon;
            FortBuildDelay = fortBuildDelay;
            Opening = opening; Tactics = tactics; Strategy = strategy; Memory = memory; Attention = attention;
            Help = help; AllForOne = allForOne;
            MissProduction = missProduction; MissVehicle = missVehicle; MissGrenades = missGrenades;
            IdleChance = idleChance; BadFight = badFight; RushCancelChance = rushCancelChance; SalvageChance = salvageChance;
            EngageRatio = engageRatio; HoldRatio = holdRatio; ReengageRatio = reengageRatio; WithdrawalChance = withdrawalChance;
            DefenseCheckChance = defenseCheckChance; FlagCheckChance = flagCheckChance; ApproachSupportWeight = approachSupportWeight;
            RetreatSafetyChance = retreatSafetyChance;
            DuelJudgmentChance = duelJudgmentChance;
            AdvancedTacticChance = advancedTacticChance; EarlyAssaultChance = earlyAssaultChance; EarlyAssaultStart = earlyAssaultStart;
            CraneAssaultChance = craneAssaultChance;
            CaptureHorizon = captureHorizon; FightHorizon = fightHorizon;
            RunnerAlternatives = runnerAlternatives; FrontCapacity = frontCapacity;
        }
    }

    internal static class ZAiGeometry
    {
        internal static double Distance(ZObject a, ZObject b) => Math.Sqrt(DistanceSquared(a, b.CenterX, b.CenterY));
        internal static long DistanceSquared(ZObject a, int x, int y)
        {
            long dx = a.CenterX - x, dy = a.CenterY - y;
            return dx * dx + dy * dy;
        }
    }
}

#if !OPENZ_HARNESS
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using OpenZ.Sim;
using UnityEditor;
using UnityEngine;

namespace OpenZ.EditorTools
{
    /// <summary>
    /// 1.6 kit ai16_2026 (DV214), the classic fingerprints. The kit's proof that EASY, MEDIUM, HARD and MAYHEM play tick for tick as before:
    /// classic computer against classic computer on every level (L02, L07, L10, L16, L17, L18), seeds 1 to 3, 600 s, with the game's switches;
    /// plus one run per level with an Easy blue side. Every 100 ticks one line: the tick and a hash of every object's id, type, owner,
    /// position, health, first waypoint mode and target, and every zone's owner. Written to
    ///
    /// This file uses only code that exists before the kit (apply.py apply --print-only puts in this file alone), so the "before" print is
    /// made on the project as it was; after the whole kit the "after" print must match it line for line (menu: Compare).
    /// Menus: OpenZ/2026 AI/Fingerprints BEFORE (full), AFTER (full), QUICK before / after (seed 1, 120 s), Compare.
    /// </summary>
    public static class OzAi16Print
    {
        public static readonly string[] Levels = { "L02", "L07", "L10", "L16", "L17", "L18" };
        public static string OutDir => Path.GetFullPath(Path.Combine(Application.dataPath, "../../../../work/records/ai16"));
        public const int EveryTicks = 100;

        // ------------------------------------------------------------------ the game's switches (View/ZGame.cs Awake, default settings, computers only)
        /// <summary>Rules the game turns on at every start with the default settings ('Zod exact' off).</summary>
        public static readonly string[] PlayOn =
        {
            "SnipeDeviation", "FortGunDeviation", "ApcCrewDeviation", "DuelDeviation", "VeteranDeviation", "ToughPrepareDeviation", "FormationDeviation",
            "ClearanceDeviation", "LosDeviation", "LowPitsDeviation", "FortMortarDeviation", "BuildingReachDeviation", "ExposedDriverDeviation", "ApproachDeviation",
            "BridgeHealthDeviation", "BridgeDeckAimDeviation", "BigTankUpDeviation", "SmallArmsDeviation", "NoTankDuelVsJeep", "HeavyPairDeviation", "CraneGunDeviation",
            "CraneSnipeDeviation", "CraneLandEndDeviation", "ApcSnipeDeviation", "HarbourWrecksDeviation", "L16PyramidsDeviation", "L16ShuttleDeviation",
            "ShuttlePlayableDeviation", "ShuttleBigCrashDeviation", "L18ShuttleDeviation", "L17ShuttlesDeviation", "CpuShuttleDeviation", "SideShuttlesDeviation",
            "ShuttleNearestLandingDeviation", "PyroForceBurnDeviation", "DetailPropsDeviation", "TrafficLightsKerbDeviation", "FortRushDeviation", "BoardNearestDeviation",
            "ParkedPathDeviation", "CarParkBotDeviation", "GrabPolicyDeviation", "GrenadeRuleDeviation", "GrenadeBoostDeviation", "FortDefenderDeviation", "PathV3Deviation",
            "ElectrobotDeviation", "ElectrobotBotDeviation", "ElectrobotEscortDeviation", "KnockHoldDeviation", "RunOverDeviation", "JeepChargeDeviation",
            "RocketSpeedDeviation", "HelpDeviation", "CaptureRunDeviation", "CloseGrabDeviation", "BotCommitDeviation", "BotLaserDeviation", "BotHeavyDeviation",
            "MTankDeviation", "MTankAimDeviation", "MTankHurryDeviation", "TowerDrawnReachDeviation", "FortGunAnswerDeviation", "TowerAnswerDeviation", "MechHpDeviation",
            "MechMixDeviation", "CpuRepairDeviation", "CpuGunManDeviation", "CpuDefendDeviation", "BotFinishDeviation", "RepairInPlaceDeviation", "CraneFixDeviation",
            "CraneAnyRuinDeviation", "RepairBayFireDeviation", "UnmannedStopDeviation", "DriverFireDeviation", "MechHandGunDeviation", "MechGunLossDeviation",
            "EvilZodDeviation", "MammothDeviation", "BizonDeviation", "MammothRamDeviation", "BizonCrushDeviation", "RamDuelDeviation", "CrushRollOffDeviation",
            "RamDebrisDeviation", "RamPolishDeviation", "BigTankRamFirstDeviation", "HeroSquadDeviation", "HeroBoostDeviation", "HeroPlusDeviation", "GrabCertainDeviation",
            "MarchGrabDeviation", "ElectroSteadyDeviation", "SnipeSafeSpotDeviation", "RiflePairDeviation", "FireOnMoveDeviation", "EjectLockDeviation",
            "VehicleExitDeviation", "DriverThrownDeviation", "PremiumDodgeDeviation", "EmptiedTargetsDeviation", "SprintOrderDeviation", "EnterFallbackDeviation",
            "ExitLanesDeviation", "StrikeGroupDeviation", "CalmMoveDeviation", "FortRunDeviation", "RockRoundDeviation", "FortAutoRushDeviation", "CalmFollowDeviation",
            "SniperHeadshotDeviation", "SniperSteadyDeviation", "ToughSteadyDeviation", "NoAutoFlagUnderFireDeviation", "HeavyFallDeviation", "GroundFireDeviation",
            "HighGroundDeviation", "IceDeviation", "LavaDeviation", "HeavyRockDeviation", "DragonDeviation", "SniperBalanceDeviation", "ShiftAppendDeviation",
            "RepeatQueueDeviation", "GatlingBuffDeviation", "FortTurretRofDeviation", "FlagStepOffDeviation", "MissileTurretBuildTimeDeviation", "RamFightDeviation",
            "RamChainDeviation", "L18StumpsDeviation", "L18BigTanksDeviation", "BotBigTanksDeviation", "BigTankDriveDeviation", "L18ContainersDeviation",
            "BizonAmphibDeviation", "BigTankWreckDeviation", "OrderMoveFallbackDeviation", "AheadWalkDeviation", "ProneTargetDeviation", "VeteranHealDeviation",
            "FortSniperDeviation",
        };
        /// <summary>Rules the game leaves off in a match of computers (default settings).</summary>
        public static readonly string[] PlayOff =
        {
            "ArmourChipDeviation", "L17CrewsDeviation", "FortDoorGunDeviation", "OvertakeDeviation", "HeroSquadsOffAsBlue", "SmallArmsZ95Deviation",
            "ShuttleBigCrashProofNext", "ShuttleOn", "L17StartShuttle", "L18StartShuttle", "ElectrobotAllLevels", "CustomStatsDeviation", "FriendsOverlap",
        };

        /// <summary>The game's switches for a match of computers; Dispose puts every static switch back.</summary>
        public static IDisposable PlaySwitches()
        {
            var s = OzV11Kit.GameSwitches();
            foreach (var n in PlayOn) OzV11Kit.TrySet(typeof(ZWorld), n, true);
            foreach (var n in PlayOff) OzV11Kit.TrySet(typeof(ZWorld), n, false);
            OzV11Kit.TrySet(typeof(ZPathing), "VehicleFirst", true);
            ZWorld.SetCrocodileRules(true, true, true, true, true);
            return s;
        }

        // ------------------------------------------------------------------ the hash
        static ulong M(ulong h, long v) { unchecked { h ^= (ulong)v; h *= 1099511628211UL; h ^= h >> 29; } return h; }
        static long Str(string s) { unchecked { long h = 17; if (s != null) foreach (char c in s) h = h * 31 + c; return h; } }

        /// <summary>The state hash: every object (id, type, owner, position, health, first waypoint mode and target) and every zone's owner.</summary>
        public static ulong StateHash(ZWorld w)
        {
            ulong h = 1469598103934665603UL;
            foreach (var o in w.Objects)
            {
                h = M(h, o.Id); h = M(h, Str(o.Type)); h = M(h, (int)o.Owner); h = M(h, o.LocX); h = M(h, o.LocY); h = M(h, o.Health);
                if (o.Waypoints.Count > 0) { h = M(h, (int)o.Waypoints[0].mode + 7); h = M(h, o.Waypoints[0].refId); } else h = M(h, -9);
            }
            foreach (var z in w.Zones) h = M(h, (int)z.Owner);
            return h;
        }

        public static ZWorld World(string lv, int seed) =>
            ZWorld.Create(OzV11Kit.SettingsText, OzV11Kit.MapText(lv), seed, ZGame.ParkedStartOn(lv));

        /// <summary>One classic run: blue added first, as ZGame does; lines "tick hash" every 100 ticks.</summary>
        public static void RunClassic(string lv, int seed, double seconds, bool blueEasy, StringBuilder sb)
        {
            sb.Append($"# {lv} seed {seed} red Normal blue {(blueEasy ? "Easy" : "Normal")} {seconds:0} s\n");
            try
            {
                var w = World(lv, seed);
                w.Bots.Add(new ZBot(w, Team.Blue, ZBot.SeedFor(Team.Blue, seed)) { Difficulty = blueEasy ? ZBotDifficulty.Easy : ZBotDifficulty.Normal });
                w.Bots.Add(new ZBot(w, Team.Red, ZBot.SeedFor(Team.Red, seed)));
                long tick = 0;
                while (w.Time < seconds && !w.GameOver)
                {
                    w.Tick(ZConst.TICK); w.Events.Clear(); tick++;
                    if (tick % EveryTicks == 0) sb.Append(tick).Append(' ').Append(StateHash(w).ToString("x16")).Append('\n');
                }
                sb.Append($"= end {tick} ticks, game over {w.GameOver}, winner {w.Winner}, hash {StateHash(w):x16}\n");
            }
            catch (Exception ex) { sb.Append("EXCEPTION " + ex.GetType().Name + ": " + ex.Message + "\n"); }
        }

        public static string Print(string label, int seeds, double seconds)
        {
            Directory.CreateDirectory(OutDir);
            var sb = new StringBuilder();
            sb.Append($"# OpenZ 1.6 kit ai16_2026 classic fingerprints, label {label}, seeds 1..{seeds}, {seconds:0} s, every {EveryTicks} ticks\n");
            int n = 0, total = Levels.Length * (seeds + 1);
            using (PlaySwitches())
            {
                foreach (var lv in Levels)
                {
                    if (Resources.Load<TextAsset>("OpenZ/Maps/" + lv + "_grid") == null) { sb.Append($"# {lv}: map not installed\n"); continue; }
                    for (int s = 1; s <= seeds; s++)
                    {
                        EditorUtility.DisplayProgressBar("OpenZ 2026 AI fingerprints", $"{label}: {lv} seed {s}", (float)n++ / total);
                        RunClassic(lv, s, seconds, false, sb);
                    }
                    EditorUtility.DisplayProgressBar("OpenZ 2026 AI fingerprints", $"{label}: {lv} Easy", (float)n++ / total);
                    RunClassic(lv, 1, seconds, true, sb);
                }
            }
            EditorUtility.ClearProgressBar();
            string path = Path.Combine(OutDir, "print_" + label + ".txt");
            File.WriteAllText(path, sb.ToString());
            Debug.Log($"[OpenZ 2026 AI] classic fingerprints written: {path}");
            return path;
        }

        /// <summary>The two prints line by line: the first line that differs, or "identical".</summary>
        public static string Compare(string a, string b)
        {
            string pa = Path.Combine(OutDir, "print_" + a + ".txt"), pb = Path.Combine(OutDir, "print_" + b + ".txt");
            if (!File.Exists(pa) || !File.Exists(pb)) return $"missing: {(File.Exists(pa) ? "" : pa + " ")}{(File.Exists(pb) ? "" : pb)}";
            var la = File.ReadAllLines(pa); var lb = File.ReadAllLines(pb);
            int n = Math.Min(la.Length, lb.Length), diff = 0, first = -1;
            for (int i = 1; i < n; i++) if (la[i] != lb[i]) { diff++; if (first < 0) first = i; }   // line 0 is the header with the label
            if (la.Length != lb.Length) diff += Math.Abs(la.Length - lb.Length);
            string r = diff == 0 ? $"PASS  identical: {n} lines ({a} vs {b})" : $"FAIL  {diff} lines differ; first at line {first + 1}: \"{(first >= 0 ? la[first] : "")}\" vs \"{(first >= 0 ? lb[first] : "")}\"";
            File.WriteAllText(Path.Combine(OutDir, "compare_" + a + "_" + b + ".txt"), r + "\n");
            return r;
        }

        static bool NotInPlay() { if (Application.isPlaying) { Debug.LogWarning("[OpenZ 2026 AI] leave Play mode first (the prints set the simulation's static switches)."); return false; } return true; }

        [MenuItem("OpenZ/2026 AI/Fingerprints BEFORE (full, 6 levels x 3 seeds + Easy, 600 s)")]
        public static void MenuBefore() { if (NotInPlay()) Print("before", 3, 600); }
        [MenuItem("OpenZ/2026 AI/Fingerprints AFTER (full)")]
        public static void MenuAfter() { if (NotInPlay()) Print("after", 3, 600); }
        [MenuItem("OpenZ/2026 AI/Fingerprints QUICK before (seed 1, 120 s)")]
        public static void MenuQuickBefore() { if (NotInPlay()) Print("quick_before", 1, 120); }
        [MenuItem("OpenZ/2026 AI/Fingerprints QUICK after (seed 1, 120 s)")]
        public static void MenuQuickAfter() { if (NotInPlay()) Print("quick_after", 1, 120); }
        [MenuItem("OpenZ/2026 AI/Fingerprints Compare (before vs after, quick too)")]
        public static void MenuCompare() => Debug.Log("[OpenZ 2026 AI] full: " + Compare("before", "after") + "\nquick: " + Compare("quick_before", "quick_after"));

        /// <summary>Batch (-executeMethod OpenZ.EditorTools.OzAi16Print.BatchBefore / BatchAfter / BatchCompare).</summary>
        public static void BatchBefore() => Print("before", 3, 600);
        public static void BatchAfter() => Print("after", 3, 600);
        public static void BatchCompare() => Debug.Log("[OpenZ 2026 AI] " + Compare("before", "after"));
    }
}
#endif

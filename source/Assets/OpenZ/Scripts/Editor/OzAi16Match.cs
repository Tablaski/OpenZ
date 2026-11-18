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
    /// 1.6 kit ai16_2026 (DV214), the 2026 AI's bot matches: headless, the game's switches (OzAi16Print.PlaySwitches), on every level
    /// (L02, L07, L10, L16, L17, L18), the 2026 AI on one side and the classic computer (Normal, what MEDIUM plays) on the other, both sides
    /// and a summary (summary_matches.md): winner and time, captures, actions a minute, orders by mode, rejected orders, units built by type,
    /// big tanks owned, guns placed, salvage races, retreats, assaults, gate rushes, ice (our vehicles sunk), robots seen in lava, exceptions,
    /// and the state hash at the end (the same hash as the fingerprint tool's).
    /// Target (DESIGN risk 1): the 2026 AI wins 7 or more of 10 per level against the classic computer, in more than 4 minutes.
    /// </summary>
    public static class OzAi16Match
    {
        public sealed class Result
        {
            public string level, red, blue, file; public int seed; public Team winner = Team.Neutral; public double end = -1; public string exception;
            public ulong hash; public int captures;
            /// <summary>The 2026 side's unit kinds: built (UnitBuilt events) and used (distinct units seen with orders or a target).</summary>
            public SortedDictionary<string, int> built26 = new SortedDictionary<string, int>(), used26 = new SortedDictionary<string, int>();
        }

        static string Side(ZBotDifficulty d) => d == ZBotDifficulty.Bot2026 ? "2026" : d == ZBotDifficulty.Easy ? "easy" : "classic";

        public static Result Run(string lv, int seed, ZBotDifficulty red, ZBotDifficulty blue, double seconds, bool write = true)
        {
            var r = new Result { level = lv, seed = seed, red = Side(red), blue = Side(blue) };
            var sb = new StringBuilder();
            sb.Append($"# 2026 AI bot match {lv} seed {seed}: red {r.red}, blue {r.blue}, up to {seconds:0} s\n\n");
            var built = new Dictionary<Team, SortedDictionary<string, int>> { { Team.Red, new SortedDictionary<string, int>() }, { Team.Blue, new SortedDictionary<string, int>() } };
            var usedIds = new Dictionary<Team, HashSet<int>> { { Team.Red, new HashSet<int>() }, { Team.Blue, new HashSet<int>() } };
            var used = new Dictionary<Team, SortedDictionary<string, int>> { { Team.Red, new SortedDictionary<string, int>() }, { Team.Blue, new SortedDictionary<string, int>() } };
            int[] sunk = new int[3], lavaSeen = new int[3], bigMax = new int[3];
            ZWorld w = null; ZBot bRed = null, bBlue = null;
            try
            {
                w = OzAi16Print.World(lv, seed);
                bBlue = new ZBot(w, Team.Blue, ZBot.SeedFor(Team.Blue, seed)) { Difficulty = blue };
                bRed = new ZBot(w, Team.Red, ZBot.SeedFor(Team.Red, seed)) { Difficulty = red };
                w.Bots.Add(bBlue); w.Bots.Add(bRed);
                long tick = 0;
                while (w.Time < seconds && !w.GameOver)
                {
                    w.Tick(ZConst.TICK); tick++;
                    foreach (var e in w.Events)
                    {
                        if (e.type == ZEventType.FlagCaptured) r.captures++;
                        else if (e.type == ZEventType.UnitBuilt) { var u = w.GetAny(e.objId); if (u != null && built.TryGetValue(u.Owner, out var d)) d[u.Type] = d.TryGetValue(u.Type, out int n) ? n + 1 : 1; }
                        else if (e.type == ZEventType.IceSink) { var u = w.GetAny(e.objId); if (u != null) sunk[(int)u.Owner]++; }
                    }
                    w.Events.Clear();
                    if (tick % 100 == 0)
                    {
                        int[] big = new int[3];
                        foreach (var o in w.Objects)
                        {
                            if (o.Destroyed || o.KillAt >= 0) continue;
                            if (o.Kind == ZKind.Robot && w.Map.LavaAt(o.CenterX >> 4, o.CenterY >> 4)) lavaSeen[(int)o.Owner]++;
                            if (o.Kind == ZKind.Vehicle && ZBigTanks.Is(o.Type)) big[(int)o.Owner]++;
                            if ((o.Kind == ZKind.Robot || o.Kind == ZKind.Vehicle || o.Kind == ZKind.Cannon) && usedIds.TryGetValue(o.Owner, out var ids)
                                && (o.Waypoints.Count > 0 || o.AttackObject != null) && ids.Add(o.Id))
                            { var ud = used[o.Owner]; ud[o.Type] = ud.TryGetValue(o.Type, out int un) ? un + 1 : 1; }
                        }
                        for (int i = 0; i < 3; i++) bigMax[i] = Math.Max(bigMax[i], big[i]);
                    }
                }
                r.winner = w.GameOver ? w.Winner : Team.Neutral; r.end = w.GameOver ? w.Time : -1; r.hash = OzAi16Print.StateHash(w);
            }
            catch (Exception ex) { r.exception = ex.GetType().Name + ": " + ex.Message + "\n" + ex.StackTrace; }
            sb.Append($"winner **{r.winner}**{(r.end >= 0 ? $" at {Clock(r.end)}" : " (no end in time)")}; captures {r.captures}; end hash {r.hash:x16}\n\n");
            if (r.exception != null) sb.Append("EXCEPTION " + r.exception + "\n\n");
            if (w != null)
            {
                double min = Math.Max(1.0 / 60, w.Time / 60);
                foreach (var b in new[] { bRed, bBlue })
                {
                    if (b == null) continue;
                    sb.Append($"## {b.Team} ({Side(b.Difficulty)})\n");
                    sb.Append($"- units built: {Join(built[b.Team])}\n");
                    sb.Append($"- units used (distinct units seen with orders or a target): {Join(used[b.Team])}\n");
                    if (b.Difficulty == ZBotDifficulty.Bot2026) { r.built26 = built[b.Team]; r.used26 = used[b.Team]; }
                    sb.Append($"- big tanks owned at most: {bigMax[(int)b.Team]}; our vehicles sunk through the ice: {sunk[(int)b.Team]}; robots seen standing in lava (samples a second): {lavaSeen[(int)b.Team]}\n");
                    var br = b.Brain26;
                    if (br != null)
                    {
                        sb.Append($"- actions {br.Actions} ({br.Actions / min:0.0} a minute; refused for the budget {br.ActionsRefused}); orders {b.B26Orders}, rejected {b.B26Rejected}, stops {b.B26Stops}, builds {b.B26Builds}, cancels {b.B26Cancels}, guns placed {b.B26Placed} (towers {br.TowerGunsPlaced}), ejects {b.B26Ejects}\n");
                        sb.Append($"- orders by mode: {Modes(b)}\n");
                        sb.Append($"- retreats {br.Retreats}, kites {br.Kites}, crossfires {br.Crossfires}, driver crossfires {br.DriverCrossfires}, defends {br.Defends}, finishes {br.Finishes}\n");
                        sb.Append($"- assaults {br.Assaults} ({br.AssaultOrders} orders), decoys {br.Decoys}, gate rushes {br.GateRushes}\n");
                        sb.Append($"- salvage races won {br.SalvageWon}, judged lost {br.SalvageLost}, denies {br.Denies}, guards {br.Guards}\n");
                        sb.Append($"- bridge shots {br.BridgeShots} (pre-shots {br.BridgePreShots}); ice holds {br.IceHolds}, resends {br.IceResends}, Bizon orders held {br.BizonIceHeld}\n");
                        sb.Append($"- objectives {br.ObjectiveOrders} (group orders {br.GroupOrders}), repairs {br.RepairOrders}, crane jobs {br.CraneOrders}, APC boards {br.ApcBoards}, APC exits {br.ApcEjects}, capture cancels {br.CaptureCancels}, guns built {br.GunsBuilt}; strategic ratio at the end {br.StrategicRatio}, desperate {br.Desperate}\n");
                    }
                    else sb.Append($"- classic orders {b.Orders}, rejected {b.RejectedOrders}, build changes {b.BuildChanges}\n");
                    sb.Append('\n');
                }
            }
            if (write)
            {
                Directory.CreateDirectory(OzAi16Print.OutDir);
                r.file = Path.Combine(OzAi16Print.OutDir, $"match_{lv}_s{seed}_{r.red}_{r.blue}.md");
                File.WriteAllText(r.file, sb.ToString());
            }
            return r;
        }

        static string Modes(ZBot b)
        {
            var sb = new StringBuilder();
            for (int i = 0; i < b.B26ByMode.Length; i++)
            {
                if (b.B26ByMode[i] == 0) continue;
                if (sb.Length > 0) sb.Append(", ");
                sb.Append((WpMode)(i - 1)).Append(' ').Append(b.B26ByMode[i]);
            }
            return sb.Length == 0 ? "none" : sb.ToString();
        }

        static string Join(SortedDictionary<string, int> d)
        {
            var sb = new StringBuilder();
            foreach (var kv in d) { if (sb.Length > 0) sb.Append(", "); sb.Append(kv.Key).Append(' ').Append(kv.Value); }
            return sb.Length == 0 ? "none" : sb.ToString();
        }

        static string Clock(double t) => $"{(int)(t / 60)}:{(int)(t % 60):D2}";

        /// <summary>Every level, both sides, seeds 1..n: the summary table (2026 AI wins and their times per level).</summary>
        public static string RunAll(int seeds, double seconds)
        {
            var sum = new StringBuilder();
            sum.Append($"# 2026 AI against the classic computer: every level, both sides, seeds 1..{seeds}, {seconds:0} s\n\n| level | seed | red | blue | winner | time | captures | 2026 won |\n|---|---|---|---|---|---|---|---|\n");
            int total = OzAi16Print.Levels.Length * seeds * 2, n = 0;
            var per = new StringBuilder();
            per.Append("\n## Per level (the 2026 side)\n\n| level | 2026 won | wins over 4:00 | average length (all ended) | average win length | no end in time | kinds built (units) | kinds used (distinct units) |\n|---|---|---|---|---|---|---|---|\n");
            using (OzAi16Print.PlaySwitches())
            {
                foreach (var lv in OzAi16Print.Levels)
                {
                    if (Resources.Load<TextAsset>("OpenZ/Maps/" + lv + "_grid") == null) { sum.Append($"| {lv} | - | - | - | map not installed | | | |\n"); continue; }
                    int wins = 0, games = 0, longWins = 0, ended = 0, noEnd = 0; double endSum = 0, winSum = 0;
                    var kb = new SortedDictionary<string, int>(); var ku = new SortedDictionary<string, int>();
                    for (int s = 1; s <= seeds; s++)
                        for (int side = 0; side < 2; side++)
                        {
                            EditorUtility.DisplayProgressBar("OpenZ 2026 AI matches", $"{lv} seed {s} side {side}", (float)n++ / total);
                            var red = side == 0 ? ZBotDifficulty.Bot2026 : ZBotDifficulty.Normal;
                            var blue = side == 0 ? ZBotDifficulty.Normal : ZBotDifficulty.Bot2026;
                            var r = Run(lv, s, red, blue, seconds);
                            bool won = r.winner == (side == 0 ? Team.Red : Team.Blue);
                            games++; if (won) { wins++; winSum += r.end; if (r.end > 240) longWins++; }
                            if (r.end >= 0) { ended++; endSum += r.end; } else noEnd++;
                            foreach (var kv in r.built26) kb[kv.Key] = (kb.TryGetValue(kv.Key, out int a) ? a : 0) + kv.Value;
                            foreach (var kv in r.used26) ku[kv.Key] = (ku.TryGetValue(kv.Key, out int c) ? c : 0) + kv.Value;
                            sum.Append($"| {lv} | {s} | {r.red} | {r.blue} | {r.winner}{(r.exception != null ? " EXCEPTION" : "")} | {(r.end >= 0 ? Clock(r.end) : "-")} | {r.captures} | {(won ? "yes" : "no")} |\n");
                        }
                    sum.Append($"| **{lv}** | | | | **2026 AI won {wins} of {games}** | | | |\n");
                    per.Append($"| {lv} | {wins} of {games} | {longWins} | {(ended > 0 ? Clock(endSum / ended) : "-")} | {(wins > 0 ? Clock(winSum / wins) : "-")} | {noEnd} | {Join(kb)} | {Join(ku)} |\n");
                }
            }
            sum.Append(per);
            EditorUtility.ClearProgressBar();
            Directory.CreateDirectory(OzAi16Print.OutDir);
            string path = Path.Combine(OzAi16Print.OutDir, "summary_matches.md");
            File.WriteAllText(path, sum.ToString());
            return path;
        }

        static bool NotInPlay() { if (Application.isPlaying) { Debug.LogWarning("[OpenZ 2026 AI] leave Play mode first (the matches set the simulation's static switches)."); return false; } return true; }

        [MenuItem("OpenZ/2026 AI/Bot matches: every level, both sides, seeds 1-5 (600 s)")]
        public static void MenuAll() { if (NotInPlay()) Debug.Log("[OpenZ 2026 AI] matches written: " + RunAll(5, 600)); }
        [MenuItem("OpenZ/2026 AI/Bot matches: QUICK (seed 1, 300 s)")]
        public static void MenuQuick() { if (NotInPlay()) Debug.Log("[OpenZ 2026 AI] matches written: " + RunAll(1, 300)); }
        [MenuItem("OpenZ/2026 AI/Bot match: L10 2026 vs classic (seed 1, 600 s)")]
        public static void MenuL10()
        {
            if (!NotInPlay()) return;
            Result r; using (OzAi16Print.PlaySwitches()) r = Run("L10", 1, ZBotDifficulty.Bot2026, ZBotDifficulty.Normal, 600);
            Debug.Log($"[OpenZ 2026 AI] L10: winner {r.winner}, {(r.exception ?? "no exception")}; {r.file}");
        }

        /// <summary>Batch (-executeMethod OpenZ.EditorTools.OzAi16Match.BatchAll).</summary>
        public static void BatchAll() => Debug.Log("[OpenZ 2026 AI] " + RunAll(5, 600));
    }
}
#endif

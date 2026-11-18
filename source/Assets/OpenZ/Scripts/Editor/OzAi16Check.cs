#if !OPENZ_HARNESS
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using OpenZ.Sim;
using UnityEditor;
using UnityEngine;

namespace OpenZ.EditorTools
{
    /// <summary>
    /// 1.6 kit ai16_2026 (DV214), the counted check (menu OpenZ/2026 AI/Count check; headless, nothing saved, the player's settings put back):
    ///  A1 the difficulty list: EASY, MEDIUM, 2026 AI, HARD, MAYHEM (the C key's steps, the labels, the stored numbers, the rules and computer of
    ///     2026 AI = MEDIUM's rules with the new computer player);
    ///  A2 every place that lists them: the battlefield screen's five buttons, the OPTIONS row, the HIGH SCORES tabs, the head starts line,
    ///     the hints and the DIFFICULTY tooltip;
    ///  A3 the new table: "2026 AI", head start 1:30 (between MEDIUM 1:00 and HARD 2:00);
    ///  A4 the saved choice (oz_difficulty stays 2, oz_ai2026 1 marks 2026 AI; any other choice clears it);
    ///  A5 the widths of the five words, measured with the game's own text (never under 11, 2 u or more each side of a word);
    ///  A6 the brain's unit coverage: every unit kind of the settings, the heroes and the shuttle has a kind and a rule;
    ///  A7 a classic computer never makes a brain (EASY to MAYHEM play as before);
    ///  A8 a short self-match (2026 AI against the classic computer, L02 and L10, 90 s) run twice: the same hash at every 100 ticks.
    /// </summary>
    public static class OzAi16Check
    {
        static int pass, fail;
        static StringBuilder log;
        static void Row(string id, bool ok, string text) { if (ok) pass++; else fail++; log.Append($"{(ok ? "PASS" : "FAIL")}  {id} {text}\n"); }

        [MenuItem("OpenZ/2026 AI/Count check")]
        public static void Menu()
        {
            if (Application.isPlaying) { Debug.LogWarning("[OpenZ 2026 AI] leave Play mode first (the check sets the simulation's static switches)."); return; }
            string r = Run(true);
            Directory.CreateDirectory(OzAi16Print.OutDir);
            File.WriteAllText(Path.Combine(OzAi16Print.OutDir, "count_check.txt"), r);
            Debug.Log("[OpenZ 2026 AI] count check\n" + r);
        }

        /// <summary>The check's report (PASS / FAIL lines). withMatch = false skips A8 (the parity row's short form).</summary>
        public static string Run(bool withMatch)
        {
            pass = fail = 0; log = new StringBuilder();
            var E = GameDifficulty.Easy; var M = GameDifficulty.Medium; var A = GameDifficulty.Ai2026; var H = GameDifficulty.Hard; var X = GameDifficulty.Mayhem;
            var all = new[] { E, M, A, H, X };
            try
            {
                if (!OzAi2026.Offered) Hidden(); else {   // 1.6 kit l10_owner28b 5c: 2026 AI hidden = A1..A5 (the lists, the saved choice, the widths) become H1; A6..A8 (the brain) run as before
                // ---- A1 the list
                string labels = string.Join(" / ", all.Select(OpenZDifficulty.Label));
                var steps = new List<GameDifficulty> { E }; for (int i = 0; i < 5; i++) steps.Add(OpenZDifficulty.Next(steps[steps.Count - 1]));
                Row("A1a", labels == "EASY / MEDIUM / 2026 AI / HARD / MAYHEM" && Enum.GetValues(typeof(GameDifficulty)).Length == 5 && (int)A == 4 && (int)H == 0 && (int)E == 1 && (int)M == 2 && (int)X == 3,
                    $"five difficulties {labels}; stored numbers as before, 2026 AI = 4 (never stored in oz_difficulty)");
                Row("A1b", steps.SequenceEqual(new[] { E, M, A, H, X, E }), "the C key's steps: " + string.Join(", ", steps.Select(OpenZDifficulty.Label)));
                Row("A1c", OpenZDifficulty.Rules(A) == M && OpenZDifficulty.Bot(A) == ZBotDifficulty.Bot2026 && OpenZDifficulty.TechBonus(A) == OpenZDifficulty.TechBonus(M)
                           && OpenZDifficulty.Bot(M) == ZBotDifficulty.Normal && OpenZDifficulty.Bot(H) == ZBotDifficulty.Normal && OpenZDifficulty.Bot(X) == ZBotDifficulty.Normal && OpenZDifficulty.Bot(E) == ZBotDifficulty.Easy,
                    $"2026 AI plays MEDIUM's rules (tech bonus +{OpenZDifficulty.TechBonus(A)}) with the computer {OpenZDifficulty.Bot(A)}; EASY {OpenZDifficulty.Bot(E)}, MEDIUM / HARD / MAYHEM {OpenZDifficulty.Bot(M)}");

                // ---- A2 every list
                var tabs = typeof(OpenZMainMenu).GetField("HsTabs", BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static)?.GetValue(null) as GameDifficulty[];
                Row("A2a", OzDeployBar.CpuWords.SequenceEqual(all.Select(OpenZDifficulty.Label)) && OzDeployBar.CpuWordW.Length == 5,
                    "the battlefield screen's buttons: " + string.Join(" | ", OzDeployBar.CpuWords));
                Row("A2b", tabs != null && tabs.SequenceEqual(all), "HIGH SCORES tabs: " + (tabs != null ? string.Join(" / ", tabs.Select(OpenZDifficulty.Label)) : "not found"));
                string line = OzHighScores.HeadStartLine();
                Row("A2c", line == "EASY 0:00 · MEDIUM 1:00 · 2026 AI 1:30 · HARD 2:00 · MAYHEM 3:00" || !OzHighScores.HeadStartOn, "the head starts line: " + line);
                Row("A2d", OzDeployBar.CpuHint(A) == OzDeployBar.CpuAi2026 && OpenZDifficulty.Hint(A).Contains("PICKS ITS FIGHTS") && OzSettingTips.Difficulty.Contains("2026 AI:")
                           && OzSettingTips.Difficulty.Contains("ground you have not explored. On MAYHEM the enemy also builds 10 % faster.|"),
                    $"the hints: bar \"{OzDeployBar.CpuHint(A)}\", OPTIONS \"{OpenZDifficulty.Hint(A)}\"; the DIFFICULTY tooltip names 2026 AI and keeps MAYHEM's words");
                Row("A2e", OzDeployBar.CpuHint(E) == OzDeployBar.CpuEasy && OzDeployBar.CpuHint(M) == OzDeployBar.CpuMedium && OzDeployBar.CpuHint(H) == OzDeployBar.CpuHard && OzDeployBar.CpuHint(X) == OzDeployBar.CpuMayhem
                           && OpenZDifficulty.Hint(M) == "FACTORIES 2 TECH LEVELS UP · ZOD CPU" && OpenZDifficulty.Hint(H) == "Z'S BUILD LISTS · FORT MISSILE CANNONS",
                    "the other four difficulties' words unchanged");

                // ---- A3 the new table
                bool hsOn = OzHighScores.HeadStartOn;
                Row("A3a", !hsOn || (OzHighScores.HeadStart(A) == 90 && OzHighScores.HeadStart(M) == 60 && OzHighScores.HeadStart(H) == 120 && OzHighScores.HeadStart(X) == 180 && OzHighScores.HeadStart(E) == 0),
                    $"head starts {OzHighScores.HeadStart(E)} / {OzHighScores.HeadStart(M)} / {OzHighScores.HeadStart(A)} / {OzHighScores.HeadStart(H)} / {OzHighScores.HeadStart(X)} s");
                Row("A3b", OzHighScores.TableTitle("L02", A) == "TOP " + OzHighScores.TableSize + " · L02 · 2026 AI" && OzHighScores.DifficultyOf("2026 AI") == A && OzHighScores.DifficultyOf("MEDIUM") == M,
                    $"its own table \"{OzHighScores.TableTitle("L02", A)}\", found again by its name");
                Row("A3c", !hsOn || OzHighScores.SpeedRule(A).Contains("after the first 1:30 on 2026 AI"), "the end screen's speed line: " + OzHighScores.SpeedRule(A));

                // ---- A4 the saved choice
                SavedChoice();

                // ---- A5 the widths
                Widths();

                }
                // ---- A6 coverage
                Coverage();

                // ---- A7 + A8 the sim
                using (OzAi16Print.PlaySwitches())
                {
                    ClassicNoBrain();
                    if (withMatch) { SelfMatch("L02", 9000); if (Resources.Load<TextAsset>("OpenZ/Maps/L10_grid") != null) SelfMatch("L10", 9000); }
                }
            }
            catch (Exception ex) { Row("X", false, "the check threw " + ex.GetType().Name + ": " + ex.Message + "\n" + ex.StackTrace); }
            log.Append($"[OpenZ 2026 AI count check] {pass}/{pass + fail} checks {(fail == 0 ? "PASS" : "FAIL")}\n");
            return log.ToString();
        }

        /// <summary>1.6 kit l10_owner28b 5c: OzAi2026.Offered false: the player sees the four difficulties of 1.5 everywhere and a saved 2026 AI plays MEDIUM.</summary>
        static void Hidden()
        {
            var E = GameDifficulty.Easy; var M = GameDifficulty.Medium; var H = GameDifficulty.Hard; var X = GameDifficulty.Mayhem; var four = new[] { E, M, H, X };
            var steps = new List<GameDifficulty> { E }; for (int i = 0; i < 4; i++) steps.Add(OpenZDifficulty.Next(steps[steps.Count - 1]));
            var tabs = typeof(OpenZMainMenu).GetField("HsTabs", BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static)?.GetValue(null) as GameDifficulty[];
            Row("H1a", steps.SequenceEqual(new[] { E, M, H, X, E }) && OzDeployBar.CpuWords.SequenceEqual(four.Select(OpenZDifficulty.Label)) && OzDeployBar.CpuWordW.Length == 4
                       && tabs != null && tabs.SequenceEqual(four) && OpenZMainMenu.HsTabW == 120f,
                "2026 AI hidden: the C key " + string.Join(", ", steps.Select(OpenZDifficulty.Label)) + "; the bar " + string.Join(" | ", OzDeployBar.CpuWords) + "; HIGH SCORES tabs " + (tabs != null ? string.Join(" / ", tabs.Select(OpenZDifficulty.Label)) : "not found") + " of " + OpenZMainMenu.HsTabW + " u");
            Row("H1b", !OzSettingTips.Difficulty.Contains("2026") && !OzShuttleStart.LockedHint.Contains("2026") && !OzShuttleStart.TipBody.Contains("2026"),
                $"no 2026 AI in the DIFFICULTY tip, the SHUTTLE hint \"{OzShuttleStart.LockedHint}\" or its tooltip");
            string[] keys = { OpenZDifficulty.Key, OpenZDifficulty.MayhemKey, OpenZDifficulty.Ai2026Key };
            var had = keys.Select(k => PlayerPrefs.HasKey(k)).ToArray(); var was = keys.Select(k => PlayerPrefs.GetInt(k, 0)).ToArray();
            try
            {
                PlayerPrefs.SetInt(OpenZDifficulty.Key, 2); PlayerPrefs.SetInt(OpenZDifficulty.MayhemKey, 0); PlayerPrefs.SetInt(OpenZDifficulty.Ai2026Key, 1);
                bool saved = OpenZDifficulty.Choice == M && !OpenZDifficulty.Ai2026Chosen;
                OpenZDifficulty.Choice = GameDifficulty.Ai2026; bool set = OpenZDifficulty.Choice == M && PlayerPrefs.GetInt(OpenZDifficulty.Ai2026Key, -1) == 0 && PlayerPrefs.GetInt(OpenZDifficulty.Key, -1) == 2;
                Row("H1c", saved && set, $"a saved oz_ai2026 1 reads {(saved ? "MEDIUM" : "WRONG")}; Choice = 2026 AI stores MEDIUM {set}");
            }
            finally
            {
                for (int i = 0; i < keys.Length; i++) { if (had[i]) PlayerPrefs.SetInt(keys[i], was[i]); else PlayerPrefs.DeleteKey(keys[i]); }
                PlayerPrefs.Save();
            }
        }

        static void SavedChoice()
        {
            string[] keys = { OpenZDifficulty.Key, OpenZDifficulty.MayhemKey, OpenZDifficulty.Ai2026Key };
            var had = keys.Select(k => PlayerPrefs.HasKey(k)).ToArray(); var was = keys.Select(k => PlayerPrefs.GetInt(k, 0)).ToArray();
            try
            {
                var sb = new StringBuilder(); bool ok = true;
                void Expect(string what, GameDifficulty choice, GameDifficulty level, int ai, int may)
                {
                    bool good = OpenZDifficulty.Choice == choice && OpenZDifficulty.Level == level && PlayerPrefs.GetInt(OpenZDifficulty.Ai2026Key, -1) == ai && PlayerPrefs.GetInt(OpenZDifficulty.MayhemKey, -1) == may;
                    ok &= good; sb.Append($"{what}: {OpenZDifficulty.Label(OpenZDifficulty.Choice)} / rules {OpenZDifficulty.Label(OpenZDifficulty.Level)} / oz_ai2026 {PlayerPrefs.GetInt(OpenZDifficulty.Ai2026Key, -1)} / oz_mayhem {PlayerPrefs.GetInt(OpenZDifficulty.MayhemKey, -1)}{(good ? "" : " WRONG")}; ");
                }
                OpenZDifficulty.Choice = GameDifficulty.Ai2026; Expect("2026 AI", GameDifficulty.Ai2026, GameDifficulty.Medium, 1, 0);
                bool stored2 = PlayerPrefs.GetInt(OpenZDifficulty.Key, -1) == 2; ok &= stored2;
                OpenZDifficulty.Choice = GameDifficulty.Mayhem; Expect("MAYHEM", GameDifficulty.Mayhem, GameDifficulty.Hard, 0, 1);
                OpenZDifficulty.Level = GameDifficulty.Ai2026; Expect("Level = 2026 AI", GameDifficulty.Ai2026, GameDifficulty.Medium, 1, 0);
                OpenZDifficulty.Choice = GameDifficulty.Medium; Expect("MEDIUM", GameDifficulty.Medium, GameDifficulty.Medium, 0, 0);
                OpenZDifficulty.Choice = GameDifficulty.Ai2026; OpenZDifficulty.Level = GameDifficulty.Hard; Expect("Level = HARD", GameDifficulty.Hard, GameDifficulty.Hard, 0, 0);
                Row("A4", ok, $"oz_difficulty 2 for 2026 AI {stored2}; " + sb);
            }
            finally
            {
                for (int i = 0; i < keys.Length; i++) { if (had[i]) PlayerPrefs.SetInt(keys[i], was[i]); else PlayerPrefs.DeleteKey(keys[i]); }
                PlayerPrefs.Save();
            }
        }

        static void Widths()
        {
            var root = new GameObject("OZ_Ai2026Count_Text", typeof(RectTransform)) { hideFlags = HideFlags.HideAndDontSave };
            try
            {
                float W(string s, float size, float tr) { var t = OzText.Make(root.transform, "W", s, size, Color.white, tr); return t.preferredWidth; }
                var words = OzDeployBar.CpuWords.Select(w => W(w, OzDeployBar.CpuText, OzDeployBar.CpuTrack)).ToArray();
                bool ok = OzDeployBar.CpuText >= 11f; var sb = new StringBuilder();
                for (int i = 0; i < words.Length; i++) ok &= words[i] <= OzDeployBar.CpuWordW[i] + 0.5f;
                sb.Append(string.Join(", ", OzDeployBar.CpuWords.Select((w, i) => $"{w} {words[i]:0.0} u (kit {OzDeployBar.CpuWordW[i]:0.0})")));
                foreach (float bw in new[] { OzDeployBar.BlockWide, OzDeployBar.BlockNarrow, OzDeployBar.BlockCompact })
                {
                    float cw = OzDeployBar.CpuBlockW(bw), total = OzDeployBar.CpuCellX(cw, 4) + OzDeployBar.CpuCellW(cw, 4), room = float.MaxValue;
                    for (int i = 0; i < 5; i++) room = Mathf.Min(room, (OzDeployBar.CpuCellW(cw, i) - words[i]) * 0.5f);
                    bool k = Mathf.Abs(total - cw) < 0.01f && room >= OzDeployBar.CpuRoomMin - 0.01f; ok &= k;
                    sb.Append($"; block {bw} u: the DIFFICULTY block {cw:0.0} u (+{cw - bw:0.0} to the left), the least room beside a word {room:0.0} u{(k ? "" : " WRONG")}");
                }
                float optW = 600f - 2f * OzLayout.OptX, ob = (optW - 16f) / 5f, ow = OzDeployBar.CpuWords.Max(w => W(w, OzLayout.OptRowText, 0.14f));
                bool opt = ow + 6f <= ob; ok &= opt;
                float tabsEnd = OpenZMainMenu.HsTabX + 4f * (OpenZMainMenu.HsTabW + OpenZMainMenu.HsTabGap) + OpenZMainMenu.HsTabW;
                float note = W("THE " + OzHighScores.TableSize + " BEST VICTORIES OF EACH LEVEL", 9f, 0.2f), noteLeft = OpenZMainMenu.HsW - OpenZMainMenu.HsPad - note;
                float tabWord = OzDeployBar.CpuWords.Max(w => W(w, 11f, 0.14f));
                bool hs = noteLeft - tabsEnd >= 8f && tabWord + 6f <= OpenZMainMenu.HsTabW; ok &= hs;
                sb.Append($"; OPTIONS: five buttons {ob:0.0} u, the widest word {ow:0.0} u; HIGH SCORES: five tabs end at x {tabsEnd:0}, the note starts at x {noteLeft:0.0}, the widest tab word {tabWord:0.0} u in {OpenZMainMenu.HsTabW} u");
                // review 27 Nov: the SHUTTLE slot's locked hint and its tooltip now name 2026 AI too (UI/OzShuttleStart.cs, as the deploy bar draws them)
                float lockHint = W2(OzShuttleStart.LockedHint, 9f, 0.16f), tipLine = OzShuttleStart.TipBody.Split('\n').Max(l => W2(l, 11f, 0f));
                bool shuttle = lockHint <= OzDeployBar.BlockCompact - 4f && tipLine <= 304f; ok &= shuttle;
                sb.Append($"; SHUTTLE: the locked hint \"{OzShuttleStart.LockedHint}\" {lockHint:0.0} u in {OzDeployBar.BlockCompact} u, the tooltip's longest line {tipLine:0.0} u in 304 u{(shuttle ? "" : " WRONG")}");
                float W2(string s, float size, float tr) { var t = OzText.Make(root.transform, "W", s, size, Color.white, tr, OzStyle.Plain); return t.preferredWidth; }
                Row("A5", ok, "the words at the game's own text: " + sb);
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }

        static void Coverage()
        {
            var w = OzAi16Print.World("L02", 1);
            var names = new List<string>(w.S.Units.Keys); names.Sort(StringComparer.Ordinal);
            if (!names.Contains(ZBigTanks.Mammoth)) names.Add(ZBigTanks.Mammoth);
            if (!names.Contains(ZBigTanks.Bizon)) names.Add(ZBigTanks.Bizon);
            if (!names.Contains(ZWorld.ShuttleType)) names.Add(ZWorld.ShuttleType);
            if (!names.Contains(ZEvilZod.Type)) names.Add(ZEvilZod.Type);
            var missing = new List<string>(); var sb = new StringBuilder();
            foreach (var n in names)
            {
                var k = ZBot26.KindOf(n);
                if (k == K26.None || ZBot26.RuleOf(k) == null) missing.Add(n);
                else sb.Append(n).Append(ZBot26.Builds(k) ? " (built)" : " (used)").Append(", ");
            }
            var kinds = Enum.GetValues(typeof(K26)).Cast<K26>().Where(k => k != K26.None).ToList();
            var noRule = kinds.Where(k => ZBot26.RuleOf(k) == null).ToList();
            bool heroes = ZBot26.RuleOf(K26.Hero) != null;
            Row("A6", missing.Count == 0 && noRule.Count == 0 && heroes,
                $"{names.Count} unit types of the settings and 1.6 ({sb.ToString().TrimEnd(',', ' ')}), {kinds.Count} kinds with a rule; missing {(missing.Count == 0 ? "none" : string.Join(", ", missing))}; kinds without a rule {(noRule.Count == 0 ? "none" : string.Join(", ", noRule))}");
        }

        static void ClassicNoBrain()
        {
            var w = OzAi16Print.World("L02", 1);
            var b = new ZBot(w, Team.Blue, ZBot.SeedFor(Team.Blue, 1)); var r = new ZBot(w, Team.Red, ZBot.SeedFor(Team.Red, 1)) { Difficulty = ZBotDifficulty.Easy };
            w.Bots.Add(b); w.Bots.Add(r);
            for (int i = 0; i < 3000 && !w.GameOver; i++) { w.Tick(ZConst.TICK); w.Events.Clear(); }
            Row("A7", b.Brain26 == null && r.Brain26 == null && b.B26Orders == 0 && r.B26Orders == 0 && b.Orders + r.Orders > 0,
                $"classic Normal and Easy for 30 s on L02: no brain made, no 2026 order (classic orders {b.Orders + r.Orders})");
        }

        static List<ulong> SelfRun(string lv, int ticks, out ZBot brainBot)
        {
            var w = OzAi16Print.World(lv, 1);
            var blue = new ZBot(w, Team.Blue, ZBot.SeedFor(Team.Blue, 1)) { Difficulty = ZBotDifficulty.Normal };
            var red = new ZBot(w, Team.Red, ZBot.SeedFor(Team.Red, 1)) { Difficulty = ZBotDifficulty.Bot2026 };
            w.Bots.Add(blue); w.Bots.Add(red);
            var hs = new List<ulong>();
            for (int i = 1; i <= ticks && !w.GameOver; i++) { w.Tick(ZConst.TICK); w.Events.Clear(); if (i % 100 == 0) hs.Add(OzAi16Print.StateHash(w)); }
            brainBot = red;
            return hs;
        }

        static void SelfMatch(string lv, int ticks)
        {
            var a = SelfRun(lv, ticks, out var ba); var b = SelfRun(lv, ticks, out var bb);
            int first = -1; for (int i = 0; i < Math.Min(a.Count, b.Count); i++) if (a[i] != b[i]) { first = i; break; }
            bool same = a.Count == b.Count && first < 0;
            var br = ba.Brain26;
            bool acts = br != null && br.Actions > 0 && ba.B26Orders > 0 && ba.B26Builds > 0;
            Row("A8 " + lv, same && acts,
                $"2026 AI (red) against the classic computer, {ticks / 100} s, twice: {a.Count} hashes, {(same ? "identical" : "first difference at " + (first + 1) * 100 + " ticks")}; the brain: {(br != null ? $"{br.Actions} actions, {ba.B26Orders} orders, {ba.B26Builds} builds, {br.Retreats} retreats, {br.ObjectiveOrders} objectives" : "none")}");
        }
    }
}
#endif

#if !OPENZ_HARNESS
// OpenZ (GPL-3.0) - version 1.6, kit ui16_grouped_range: the counted check of OPTIONS > GAME > GROUPED RANGE.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;
using Debug = UnityEngine.Debug;
using Spec = OpenZ.AttackRangeRings.ProofRingSpec;

namespace OpenZ.EditorTools
{
    /// <summary>
    /// 1.6 kit ui16_grouped_range: the counted check of OPTIONS GROUPED RANGE (UI/OzGroupedRangeOption.cs, View/AttackRangeRings.GroupedRange.cs,
    /// View/OzRingUnion.cs). Menu OpenZ/V1.6/Range Rings: Grouped Range Count. Runs in the editor without Play, or in Play with a level (then on
    /// the level's own rings object; the selection's rings are put back untouched). Hand-set rings are asked dot by dot what Draw and Build
    /// ask (AttackRangeRings.ProofDots); the old rule is counted here on its own (a dot is hidden when it lies inside another ring of the same
    /// type and team, Covered's float sum):
    ///  G1 nothing saved: ON.
    ///  G2 ON, 7 units of one team, 4 types close together: one outline: fewer dots than the old rule, every drawn dot outside every other
    ///     ring, every hidden dot inside one (within 2.1 cm of a ring's edge not judged).
    ///  G3 OFF, the same 7: exactly the old rule's dots, ring by ring.
    ///  G4 one unit alone: every dot drawn, ON and OFF the same.
    ///  G5 a gun with units round it: the gun's ring keeps the old rule (ON = OFF, never hidden whole) and cuts no unit ring; two guns of one
    ///     type still join each other; Draw draws the blind sectors before it skips a hidden ring.
    ///  G6 two teams: a blue ring among red ones is drawn whole; the red ones are not cut by it.
    ///  G7 60 rings of 5 types and 100 rings spread: one outline (no dot inside, none hidden outside), and the time of one ProofDots.
    ///  G8 the row: GAME tab, directly under RANGE RINGS ON SELECTED UNITS, its tooltip, both menus build it.
    ///  G9 no rule change: no Sim file reads the option or the outline.
    /// It puts the saved option back. One line "[OpenZ V1.6 grouped range] PASS n/n", also written to
    /// </summary>
    public static class OzV16GroupedRangeCheck
    {
        const string Tag = "[OpenZ V1.6 grouped range]";
        static readonly string Dir = Path.Combine(OpenZPaths.RepoRoot, "work", "staging", "v1_6", "kits", "ui16_grouped_range", "proof");   // repo-relative (public source: no machine paths)
        public static string Report = "not run";
        const float Edge = 0.021f;                                                                            // a dot this close to a ring's edge is not judged (float sums)

        static int ok, bad; static readonly StringBuilder notes = new StringBuilder();
        static void Check(bool pass, string what) { if (pass) ok++; else bad++; notes.Append(pass ? "\n  [ok]   " : "\n  [FAIL] ").Append(what); }
        static void Info(string what) => notes.Append("\n  [info] ").Append(what);
        static string Src(string rel) { var p = Path.Combine(Application.dataPath, "OpenZ/Scripts", rel); return File.Exists(p) ? File.ReadAllText(p) : ""; }
        static int Count(string t, string w) { int n = 0; for (int i = t.IndexOf(w, StringComparison.Ordinal); i >= 0; i = t.IndexOf(w, i + w.Length, StringComparison.Ordinal)) n++; return n; }

        static float R(Spec s) => (s.radiusPx + 3) / 8f;                                                      // AttackRangeRings.Begin

        /// <summary>One run of the hand-set rings with the option set to on.</summary>
        sealed class Run
        {
            public int shown, oldShown, insideKept, outsideHidden, edge, hiddenWhole; public int[] per, dots, oldPer; public bool[] whole;
        }

        static readonly List<bool> drawn = new List<bool>();
        static Run Ask(Spec[] set, bool on)
        {
            OzGroupedRangeOption.On = on;
            var u = new Run { per = new int[set.Length], dots = new int[set.Length], oldPer = new int[set.Length], whole = new bool[set.Length] };
            drawn.Clear();
            u.shown = AttackRangeRings.ProofDots(set, u.per, u.dots, u.whole, drawn);
            int at = 0;
            for (int i = 0; i < set.Length; i++)
            {
                if (u.whole[i]) u.hiddenWhole++;
                int n = u.dots[i]; float step = 2f * Mathf.PI / Mathf.Max(1, n), ri = R(set[i]);
                var c = new Vector3(set[i].x, 0f, set[i].z);
                for (int d = 0; d < n; d++, at++)
                {
                    float ang = d * step;
                    var p = c + new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang)) * ri;                       // Build's float sum
                    bool oldHid = false;                                                                        // the old rule: Covered
                    for (int j = 0; j < set.Length; j++)
                    {
                        if (j == i || set[j].type != set[i].type || set[j].team != set[i].team) continue;
                        float dx = p.x - set[j].x, dz = p.z - set[j].z, rj = R(set[j]);
                        if (dx * dx + dz * dz < rj * rj) { oldHid = true; break; }
                    }
                    if (!oldHid) u.oldPer[i]++;
                    // the outline's truth for this ring's group (ON: every unit ring of its team; a gun: the guns of its own type and team)
                    double deep = double.NegativeInfinity;
                    for (int j = 0; j < set.Length; j++)
                    {
                        if (j == i || set[j].team != set[i].team) continue;
                        if ((set[i].gun || set[j].gun) && (set[j].type != set[i].type || set[j].gun != set[i].gun)) continue;
                        double dx = p.x - set[j].x, dz = p.z - set[j].z;
                        deep = Math.Max(deep, R(set[j]) - Math.Sqrt(dx * dx + dz * dz));
                    }
                    if (Math.Abs(deep) < Edge) { u.edge++; continue; }
                    bool shown = at < drawn.Count && drawn[at];
                    if (shown && deep > 0) u.insideKept++;
                    if (!shown && deep < 0) u.outsideHidden++;
                }
                u.oldShown += u.oldPer[i];
            }
            return u;
        }

        // ---- scenes (middles in m, ranges in px as ZObject.RingRadius: radius = (px + 3) / 8 m)
        static Spec[] Seven(Team t = Team.Red) => new[]
        {
            new Spec(0f, 0f, 109, "unit_a", t), new Spec(1.3f, 2.1f, 109, "unit_a", t), new Spec(0.7f, 4.8f, 125, "unit_b", t), new Spec(3.1f, 3.4f, 125, "unit_b", t),
            new Spec(6.8f, 2.5f, 149, "unit_c", t), new Spec(7.0f, 5.3f, 149, "unit_c", t), new Spec(3.5f, 6.5f, 93, "unit_d", t),
        };

        static Spec[] Many(int n, int types, float w, float h, int seed)
        {
            var rnd = new System.Random(seed); var s = new Spec[n];
            for (int i = 0; i < n; i++) { int t = rnd.Next(types); s[i] = new Spec((float)(rnd.NextDouble() * w), (float)(rnd.NextDouble() * h), 101 + 24 * t, "unit_" + t, Team.Red); }
            return s;
        }

        [MenuItem("OpenZ/V1.6/Range Rings: Grouped Range Count")]
        public static void RunCheck()
        {
            ok = 0; bad = 0; notes.Length = 0;
            bool hadPref = PlayerPrefs.HasKey(OzGroupedRangeOption.Pref); int prefValue = PlayerPrefs.GetInt(OzGroupedRangeOption.Pref, 1);
            try
            {
                Info(EditorApplication.isPlaying && AttackRangeRings.I ? "on the level's rings object (Play)" : "on a hidden rings object (no Play)");
                // G1 the default
                PlayerPrefs.DeleteKey(OzGroupedRangeOption.Pref); OzGroupedRangeOption.Reload();
                Check(OzGroupedRangeOption.On, "G1 nothing saved: GROUPED RANGE is ON");

                // G2 / G3 seven mixed units of one team
                var seven = Seven();
                var on = Ask(seven, true); var off = Ask(seven, false);
                Check(on.shown < on.oldShown && on.insideKept == 0 && on.outsideHidden == 0,
                      $"G2 ON, 7 units of 4 types: one outline, {on.shown} dots drawn against {on.oldShown} by the old rule; drawn inside another ring {on.insideKept}, hidden outside all others {on.outsideHidden} ({on.edge} at an edge not judged); rings hidden whole {on.hiddenWhole}");
                bool same = true; for (int i = 0; i < seven.Length; i++) same &= off.per[i] == off.oldPer[i];
                Check(same && off.shown == off.oldShown && off.hiddenWhole == 0, $"G3 OFF, the same 7: {off.shown} dots drawn = the old rule's {off.oldShown}, ring by ring {(same ? "the same" : "DIFFERENT")}, none hidden whole");

                // G4 one unit
                var one = new[] { new Spec(0f, 0f, 125, "unit_b", Team.Red) };
                var on1 = Ask(one, true); var off1 = Ask(one, false);
                Check(on1.shown == on1.dots[0] && off1.shown == on1.shown && !on1.whole[0], $"G4 one unit: {on1.shown} of {on1.dots[0]} dots drawn ON, {off1.shown} OFF");

                // G5 a gun among units; two guns of one type
                var mix = new List<Spec>(Seven()) { new Spec(2.5f, 3.0f, 197, "gun_x", Team.Red, true) };
                var gunOn = Ask(mix.ToArray(), true); var gunOff = Ask(mix.ToArray(), false); int g = mix.Count - 1;
                Check(gunOn.per[g] == gunOff.per[g] && gunOn.per[g] == gunOn.oldPer[g] && !gunOn.whole[g],
                      $"G5 a gun among 7 units: its ring keeps the old rule ({gunOn.per[g]} dots ON, {gunOff.per[g]} OFF, old rule {gunOn.oldPer[g]}), not hidden whole");
                bool uncut = true; for (int i = 0; i < seven.Length; i++) uncut &= gunOn.per[i] == on.per[i] && gunOn.whole[i] == on.whole[i];
                Check(uncut, "G5 the gun's ring cuts no unit ring (the units' dots with and without the gun are the same)");
                var twoGuns = new List<Spec>(Seven()) { new Spec(2.5f, 3.0f, 197, "gun_x", Team.Red, true), new Spec(5.0f, 3.5f, 197, "gun_x", Team.Red, true) };
                var tgOn = Ask(twoGuns.ToArray(), true); var tgOff = Ask(twoGuns.ToArray(), false); int g1 = twoGuns.Count - 2, g2 = twoGuns.Count - 1;
                Check(tgOn.per[g1] == tgOff.per[g1] && tgOn.per[g2] == tgOff.per[g2] && tgOn.per[g1] < tgOn.dots[g1] && tgOn.insideKept == 0,
                      $"G5 two guns of one type join each other as before: {tgOn.per[g1]} + {tgOn.per[g2]} dots ON, {tgOff.per[g1]} + {tgOff.per[g2]} OFF");
                string rr = Src("View/AttackRangeRings.cs"); int iBlind = rr.IndexOf("DrawBlind(r, age, zs);", StringComparison.Ordinal), iHide = rr.IndexOf("if (UnionHidden(r)) return;", StringComparison.Ordinal),
                    iGrey = rr.IndexOf("DrawBlindGreyDots(r);", StringComparison.Ordinal);
                Check(iBlind > 0 && iHide > iBlind && iGrey > iHide, "G5 Draw: the blind sectors are drawn before a hidden ring is skipped (a gun's ring is never hidden by units)");

                // G6 two teams
                var teams = new List<Spec>(Seven()) { new Spec(3.0f, 3.0f, 125, "unit_b", Team.Blue) };
                var tOn = Ask(teams.ToArray(), true); int b = teams.Count - 1; bool redSame = true;
                for (int i = 0; i < seven.Length; i++) redSame &= tOn.per[i] == on.per[i];
                Check(tOn.per[b] == tOn.dots[b] && redSame, $"G6 a blue ring among 7 red ones: drawn whole ({tOn.per[b]} of {tOn.dots[b]}), the red outline unchanged");

                // G7 60 rings of 5 types, 100 rings spread
                foreach (var (set, what) in new[] { (Many(60, 5, 60f, 35f, 60), "60 rings of 5 types close together"), (Many(100, 5, 160f, 160f, 100), "100 rings of 5 types over 160 x 160 m") })
                {
                    var m = Ask(set, true); var mo = Ask(set, false);
                    var sw = Stopwatch.StartNew(); OzGroupedRangeOption.On = true; for (int k = 0; k < 10; k++) AttackRangeRings.ProofDots(set, null, null, null, null); sw.Stop();
                    Check(m.insideKept == 0 && m.outsideHidden == 0 && m.shown <= m.oldShown && mo.shown == mo.oldShown,
                          $"G7 {what}: ON {m.shown} dots ({m.hiddenWhole} rings hidden whole), the old rule {m.oldShown}, OFF {mo.shown}; drawn inside {m.insideKept}, hidden outside {m.outsideHidden} ({m.edge} at an edge)");
                    Info($"G7 {what}: one set-up + outline + every dot asked, {sw.Elapsed.TotalMilliseconds / 10.0:0.00} ms (the editor's Mono, not the exe)");
                }

                // G8 the row
                Check(OzGroupedRangeOption.Label == "GROUPED RANGE" && OzSettingTips.TabOf(OzGroupedRangeOption.Label) == OzSettingTips.TabGame, "G8 the row GROUPED RANGE is on the GAME tab");
                Check(OzSettingTips.TabOrder(OzGroupedRangeOption.Label) == OzSettingTips.TabOrder(OzRangeRingsOption.Label) + 1
                      && OzSettingTips.TabOrder(OzTerritoryBorders.Label) == OzSettingTips.TabOrder(OzGroupedRangeOption.Label) + 1,
                      "G8 directly under RANGE RINGS ON SELECTED UNITS, over TERRITORY BORDERS");
                Check(OzSettingTips.For(OzGroupedRangeOption.Label) == OzGroupedRangeOption.Tip, "G8 its tooltip");
                Check(Count(Src("UI/OpenZMainMenu.MenuExe.cs"), "OzGroupedRangeOption.Label") == 1 && Count(Src("UI/OpenZPauseMenu.cs"), "OzGroupedRangeOption.Label") == 1,
                      "G8 both menus build the row (main menu 1, pause menu 1: an ON / OFF switch)");

                // G9 no rule change
                int simReaders = 0;
                foreach (var f in Directory.GetFiles(Path.Combine(Application.dataPath, "OpenZ/Scripts/Sim"), "*.cs", SearchOption.AllDirectories))
                { var s = File.ReadAllText(f); if (s.Contains("OzGroupedRangeOption") || s.Contains(OzGroupedRangeOption.Pref) || s.Contains("OzRingUnion") || s.Contains("ProofDots")) simReaders++; }
                Check(simReaders == 0, $"G9 no rule change: Sim files reading the option or the outline {simReaders}");
            }
            catch (Exception e) { bad++; notes.Append("\n  [FAIL] the check threw: " + e.Message); }
            finally
            {
                if (hadPref) PlayerPrefs.SetInt(OzGroupedRangeOption.Pref, prefValue); else PlayerPrefs.DeleteKey(OzGroupedRangeOption.Pref);
                PlayerPrefs.Save(); OzGroupedRangeOption.Reload();
                Info($"put back: GROUPED RANGE {(OzGroupedRangeOption.On ? "ON" : "OFF")} ({(hadPref ? "saved " + prefValue : "nothing saved")})");
            }
            string level = ZGame.I && ZGame.I.World != null && ZGame.I.World.Map != null ? Path.GetFileNameWithoutExtension(ZGame.I.World.Map.file) : "no level";
            Report = $"{Tag} {level}: {(bad == 0 ? "PASS" : "FAIL")} {ok}/{ok + bad}{notes}";
            if (bad == 0) Debug.Log(Report); else Debug.LogError(Report);
            try { Directory.CreateDirectory(Dir); File.WriteAllText(Path.Combine(Dir, "grouped_range_check.txt"), DateTime.Now.ToString("dd MMM yyyy HH:mm") + "\n" + Report + "\n"); }
            catch (Exception e) { Debug.LogWarning(Tag + " could not write the report: " + e.Message); }
        }
    }
}
#endif

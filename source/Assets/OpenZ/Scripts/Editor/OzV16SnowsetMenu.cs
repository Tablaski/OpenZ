using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace OpenZ
{
    /// <summary>
    /// 1.6 kit ue16_snowset_explosions: the counted self-check and the proof menu of the four winter test explosions exp_v3_snowset_1..4
    /// (editor only). Count = eleven ids / names / tile pictures (the seven + the four), the beats and reach of each type, the seven
    /// untouched, the five flipbooks' files and tables, the shader, every sound event, the switch. In Play with the Unit editor open:
    /// Drop next = the next of the four on the middle of the field; Drop all four = in a row 34 m apart; Report = every count.
    /// </summary>
    public static class OzV16SnowsetMenu
    {
        const string Tag = "[OpenZ Snowset]";
        static int next;
        static readonly string[] Sounds =
        {
            "exp_cannon_death", "shuttle_hull_hit_flame", "l10_pine_snow_puff", "exp_debris_rain", "nuke_rumble_tail", "wpn_pyro_flame_start", "imp_shrapnel_tink", "imp_rocket_armor",
            "exp_medium", "lava_bomb_whoosh", "dst_rock_chunks", "dst_rock_settle", "dst_fire_ignite", "imp_flame_ground", "volcano_rumble", "l10_pine_land", "amb_l10_wind_gust", "lava_burn_tick",
        };

        [MenuItem("OpenZ/V1.6/Unit Editor/Winter explosions: Count")]
        static void CountMenu() => Count();

        /// <summary>Batch entry: -executeMethod OpenZ.OzV16SnowsetMenu.CountBatch (exit 0 = every line passed).</summary>
        public static void CountBatch() { int f = Count(); EditorApplication.Exit(f == 0 ? 0 : 1); }

        static int Count()
        {
            var log = new StringBuilder(); int fails = 0;
            void Line(bool ok, string s) { if (!ok) fails++; log.AppendLine((ok ? "PASS " : "FAIL ") + s); }
            bool was = OzUeSnowset.On; OzUeSnowset.On = true;
            var ids = OzUeBlasts.Ids.Concat(OzUeSnowset.Ids).ToArray();
            Line(OzUeBlasts.Count == 7 && OzUeSnowset.Count == 4 && ids.Length == 11 && new HashSet<string>(ids).Count == 11, $"eleven different ids (the seven + the four): {string.Join(", ", OzUeSnowset.Ids)}");
            var names = ids.Select(OzUeBlasts.Short).ToArray();
            Line(names.All(n => n.Length > 0) && new HashSet<string>(names).Count == 11, $"eleven different short names: {string.Join(", ", names)}");
            Line(ids.All(i => OzUeBlasts.Full(i).Length > 0 && OzUeBlasts.TipTitle(i).Length > 0 && OzUeBlasts.TipLook(i).Length > 0), "eleven full names, tip titles and tip lines");
            int tiles = 0; string badTile = "";
            foreach (var i in ids) { var t = Resources.Load<Texture2D>(OzUeSnowset.TilePathOf(i)); if (t && t.width == 256 && t.height == 256) tiles++; else badTile += " " + i; }
            Line(tiles == 11, $"eleven tile pictures 256 x 256 ({tiles}){(badTile.Length > 0 ? ": missing" + badTile : "")}");
            int[] want = { 3, 7, 11, 2 }; var reach = new List<float>(); string beats = "";
            for (int k = 0; k < 4; k++)
            {
                int t = OzUeSnowset.First + k; var st = OzUeBlasts.StagesOf(t, 0);
                beats += $" {OzUeSnowset.Short(t)} {st.Length} beat(s), main {st[0].damage} on {st[0].radiusPx / 8f:0.#} m, reach {OzUeBlasts.ReachM(t):0.#} m;";
                Line(st.Length == want[k] && st[0].tick == 1 && st.All(s => s.damage >= 300 && s.damage <= 8000 && s.radiusPx >= 18 && s.radiusPx <= 144), $"exp_v3_snowset_{k + 1} {OzUeSnowset.Short(t)}: {st.Length} beat(s), every beat in the seven's range");
                reach.Add(OzUeBlasts.ReachM(t) * 1000f + st[0].damage);
            }
            Line(new HashSet<float>(reach).Count == 4, "the four differ in damage and reach:" + beats);
            int[] seven = { 1, 5, 11, 1, 9, 3, 9 }; bool same = true;
            for (int t = 0; t < 7; t++) same &= OzUeBlasts.StagesOf(t, 0).Length == seven[t];
            Line(same, "the seven's beats are as before (1, 5, 11, 1, 9, 3, 9)");
            Line(OzSnowsetBooks.All.Length == 5, $"five flipbooks (the four bodies + the snow fringe): {string.Join(", ", OzSnowsetBooks.All.Select(b => b.name))}");
            foreach (var b in OzSnowsetBooks.All)
            {
                bool mono = b.times.Length == b.frames && b.frames <= b.cols * b.rows; for (int i = 1; i < b.times.Length; i++) mono &= b.times[i] > b.times[i - 1];
                var A = Resources.Load<Texture2D>(OzSnowsetBody.BookRoot + b.name + "_A"); var Bt = Resources.Load<Texture2D>(OzSnowsetBody.BookRoot + b.name + "_B"); var C = Resources.Load<Texture2D>(OzSnowsetBody.BookRoot + b.name + "_C");
                bool tex = A && Bt && C && A.width == b.cols * b.frameW && A.height == b.rows * b.frameH && Bt.width == A.width && Bt.height == A.height && C.width * 2 == A.width && C.height * 2 == A.height;
                Line(mono && tex, $"{b.name}: {b.frames} frames {b.frameW} x {b.frameH} on {b.cols} x {b.rows}, {b.Life:0.0} s, times rising {mono}, textures A / B {(A ? A.width + " x " + A.height + " " + A.format : "MISSING")}, C {(C ? C.width + " x " + C.height : "MISSING")}");
                if (A) Resources.UnloadAsset(A); if (Bt) Resources.UnloadAsset(Bt); if (C) Resources.UnloadAsset(C);
            }
            var sh = Resources.Load<Shader>(OzSnowsetBody.ShaderPath); var sh2 = Resources.Load<Shader>(OzSnowsetBody.ShadowShaderPath);
            Line(sh && sh.isSupported && sh.passCount == 2 && sh2 && sh2.isSupported, $"the shaders OpenZ/FxBlastV3 ({(sh ? sh.passCount + " passes" : "MISSING")}) and OpenZ/FxBlastV3Shadow");
            var missing = Sounds.Where(s => !AudioDirector.Has(s)).ToArray();
            Line(missing.Length == 0, $"{Sounds.Length} sound events of the game's table{(missing.Length > 0 ? ", MISSING: " + string.Join(", ", missing) : "")}");
            Line(OzUeBlastFx.SnowDefs().Length == 5 && OzUeBlastFx.Defs().Length == 20, "five channels of the set (ues_needle, ues_speck, ues_dome, ues_ray, ues_halo); the seven's twenty as before");
            var labels = OzUeDock.TileLabels();
            Line(labels.Length == 4 && labels[3].Length == OzUePlayground.Special.Length + 7 + 1, $"the dock's SPECIAL tab measures page 1: {labels[3].Length} cells (heroes + seven + the SNOW key); page 2 = four winter tiles + the key");
            OzUeSnowset.On = false;
            Line(OzUeSnowset.TileIds.Length == 0 && OzUeBlasts.TypeOf(OzUeSnowset.Ids[0]) == -1 && OzUeDock.TileLabels()[3].Length == OzUePlayground.Special.Length + 7, "switch off: no winter tile, no SNOW key, no winter id answers (the seven tiles as today)");
            OzUeSnowset.On = was;
            string text = $"{Tag} count: {(fails == 0 ? "ALL PASS" : fails + " FAIL")}\n{log}";
            if (fails == 0) Debug.Log(text); else Debug.LogError(text);
            try { Directory.CreateDirectory("Logs"); File.WriteAllText("Logs/ue_snowset_count.txt", text.Replace("\r\n", "\n")); } catch { }
            return fails;
        }

        static bool Field(out Vector3 mid)
        {
            var ed = OzUnitEditor.I; mid = default;
            if (!Application.isPlaying || !ed || ed.World == null || ed.World.Map == null) { Debug.LogWarning($"{Tag} enter Play and open the Unit editor first"); return false; }
            mid = ZGame.PxToWorld(ed.World.Map.width * 8, ed.World.Map.height * 8);
            return true;
        }

        [MenuItem("OpenZ/V1.6/Unit Editor/Winter explosions: Drop next (Play, the unit editor open)")]
        static void DropNext()
        {
            if (!Field(out var mid)) return;
            int t = OzUeSnowset.First + next % OzUeSnowset.Count; next++;
            Debug.Log($"{Tag} drop {OzUeSnowset.IdOf(t)} (exp_v3_snowset_{t - OzUeSnowset.First + 1}) on the middle of the field: {OzUeBlasts.TestDrop(t, mid.x, mid.z)}");
        }

        [MenuItem("OpenZ/V1.6/Unit Editor/Winter explosions: Drop all four (Play, the unit editor open)")]
        static void DropAll()
        {
            if (!Field(out var mid)) return;
            for (int k = 0; k < OzUeSnowset.Count; k++) OzUeBlasts.TestDrop(OzUeSnowset.First + k, mid.x + (k - 1.5f) * 34f, mid.z);
            Debug.Log($"{Tag} the four dropped in a row 34 m apart. {OzUeSnowset.Report()}");
        }

        [MenuItem("OpenZ/V1.6/Unit Editor/Winter explosions: Report")]
        static void Report() => Debug.Log($"{Tag} {OzUeSnowset.Report()}");
    }
}

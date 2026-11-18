// OpenZ (GPL-3.0) - 1.6 kit audio16_ui_volume (GitHub issue 14): the counted check of the INTERFACE volume row. Editor only, in Play
// (the main menu or a level, once the audio director is live). Nothing saved is changed: the UI bus is set to 0 for a moment and put back
// to the saved value at the end.
// Menu: OpenZ/V1.6/Check Interface Volume (Play), or OpenZ.EditorTools.OzV16UiVolumeCheck.Run(). One log line
// "[OpenZ ui volume] PASS n/n ..." or "... FAIL ..." (Report); every row's own line follows it in the same log entry.
//  U1  the row exists: both menus' sources build INTERFACE (oz_vol_ui) as a slider, and the live menu of this scene has it
//  U2  the saved value is on the UI bus from the start: busDb["UI"] = the table's UI level + 20 log10 v (-80 dB at 0)
//  U3  0 silences a click: UI bus gain under 0.001 and the ui_click voice's volume under 0.001
//  U4  the other buses are unchanged while INTERFACE goes to 0 (Master, Music, SFX/*, Ambience, Voice/*)
//  U5  EFFECTS does not touch the UI bus (the player's reading of 1.5): OzAudio.Set("SFX", v) leaves busDb["UI"] as it was
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace OpenZ.EditorTools
{
    public static class OzV16UiVolumeCheck
    {
        const string Tag = "[OpenZ ui volume]";
        const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;
        public static string Report = "not run";
        static readonly List<string> rows = new List<string>();
        static int pass, total, wait; static float saved; static Dictionary<string, float> before;

        [MenuItem("OpenZ/V1.6/Check Interface Volume (Play)")]
        public static void Run()
        {
            rows.Clear(); pass = total = 0;
            if (!Application.isPlaying || !AudioDirector.I || !AudioDirector.I.Loaded) { Report = Tag + " needs Play with the audio director live (main menu or a level)"; Debug.LogWarning(Report); return; }
            saved = OzUiVolume.Value;

            // U1 the row in both sources + the live menu of this scene
            string scripts = Path.Combine(Application.dataPath, "OpenZ", "Scripts", "UI");
            bool srcMain = Src(Path.Combine(scripts, "OpenZMainMenu.cs"), "AddSlider(mp, 2, 0, OzUiVolume.Label, OzUiVolume.Pref, OzUiVolume.Bus)");
            bool srcPause = Src(Path.Combine(scripts, "OpenZPauseMenu.cs"), "AddSlider(mp, 2, 0, OzUiVolume.Label, OzUiVolume.Pref, OzUiVolume.Bus,");
            string live = "no menu in this scene";
            bool liveOk = true;
            var mm = UnityEngine.Object.FindFirstObjectByType<OpenZMainMenu>();
            if (mm) { liveOk = HasKey(mm); live = "main menu " + (liveOk ? "has it" : "MISSING"); }
            else if (OpenZHud.I && OpenZHud.I.Pause) { liveOk = HasKey(OpenZHud.I.Pause); live = "pause menu " + (liveOk ? "has it" : "MISSING"); }
            Row("U1", OzUiVolume.On && srcMain && srcPause && liveOk, $"INTERFACE slider in OpenZMainMenu.cs {srcMain}, OpenZPauseMenu.cs {srcPause}; live: {live}; switch OzUiVolume.On {OzUiVolume.On}");

            // U2 the saved value on the bus
            var db = Bus(); float baseUi = BaseUi();
            float want = baseUi + (saved <= 0.001f ? -80f : 20f * Mathf.Log10(saved));
            float got = db != null && db.TryGetValue(OzUiVolume.Bus, out var g0) ? g0 : float.NaN;
            Row("U2", db != null && Mathf.Abs(got - want) < 0.01f, $"oz_vol_ui {saved:0.###}{(PlayerPrefs.HasKey(OzUiVolume.Pref) ? "" : " (default)")}: busDb[UI] {got:0.##} dB, wanted {want:0.##} dB (table {baseUi:0.##})");

            // U3 / U4: INTERFACE to 0, a click, wait two frames
            before = db != null ? new Dictionary<string, float>(db) : new Dictionary<string, float>();
            OzAudio.Set(OzUiVolume.Bus, 0f);
            AudioDirector.UI("ui_click");
            wait = 2; EditorApplication.update += Step;
        }

        static void Step()
        {
            if (wait-- > 0) return;
            EditorApplication.update -= Step;
            try
            {
                var dir = AudioDirector.I;
                float gainDb = dir ? (float)typeof(AudioDirector).GetMethod("BusGainDb", Any).Invoke(dir, new object[] { OzUiVolume.Bus }) : 0f;
                float gain = Mathf.Pow(10f, gainDb / 20f);
                float vol = -1f;
                var cv = dir ? typeof(AudioDirector).GetField("clickVoice", Any)?.GetValue(dir) : null;
                if (cv != null && cv.GetType().GetField("src", Any)?.GetValue(cv) is AudioSource s && s) vol = s.volume;
                Row("U3", gain < 0.001f && vol < 0.001f, $"INTERFACE 0: UI bus gain {gain:0.######}, the ui_click voice's volume {(vol < 0f ? "none (no click voice: its clips?)" : vol.ToString("0.######"))}");

                var after = Bus(); var diff = new List<string>();
                if (after != null) foreach (var kv in before) if (kv.Key != OzUiVolume.Bus && (!after.TryGetValue(kv.Key, out var a) || Mathf.Abs(a - kv.Value) > 1e-4f)) diff.Add($"{kv.Key} {kv.Value:0.##} -> {a:0.##}");
                Row("U4", after != null && diff.Count == 0, diff.Count == 0 ? $"{before.Count - 1} other buses unchanged" : "CHANGED: " + string.Join(", ", diff));

                OzAudio.Set(OzUiVolume.Bus, saved);
                float ui0 = Bus() != null && Bus().TryGetValue(OzUiVolume.Bus, out var u) ? u : float.NaN;
                OzAudio.Set("SFX", PlayerPrefs.GetFloat("oz_vol_effects", 1f));
                float ui1 = Bus() != null && Bus().TryGetValue(OzUiVolume.Bus, out var u1) ? u1 : float.NaN;
                Row("U5", Mathf.Abs(ui0 - ui1) < 1e-4f, $"EFFECTS set again: busDb[UI] {ui0:0.##} -> {ui1:0.##} dB (the UI bus is not on EFFECTS)");
            }
            catch (Exception e) { Row("U3", false, "exception " + e.Message); OzAudio.Set(OzUiVolume.Bus, saved); }
            var sb = new StringBuilder();
            Report = $"{Tag} {(pass == total ? "PASS" : "FAIL")} {pass}/{total} (interface volume back to {Mathf.RoundToInt(saved * 100)} %)";
            sb.AppendLine(Report); foreach (var r in rows) sb.AppendLine(r);
            if (pass == total) Debug.Log(sb.ToString()); else Debug.LogError(sb.ToString());
        }

        static void Row(string id, bool ok, string text) { total++; if (ok) pass++; rows.Add($"  {id} {(ok ? "PASS" : "FAIL")}  {text}"); }
        static bool Src(string path, string needle) { try { return File.Exists(path) && File.ReadAllText(path).Contains(needle); } catch { return false; } }
        static Dictionary<string, float> Bus() => AudioDirector.I ? typeof(AudioDirector).GetField("busDb", Any)?.GetValue(AudioDirector.I) as Dictionary<string, float> : null;
        static float BaseUi() => typeof(OzAudio).GetField("baseDb", Any)?.GetValue(null) is Dictionary<string, float> b && b.TryGetValue(OzUiVolume.Bus, out var v) ? v : 0f;
        static bool HasKey(UnityEngine.Object menu)
        {
            if (!(menu.GetType().GetField("sliders", Any)?.GetValue(menu) is IEnumerable list)) return false;
            foreach (var s in list) if (s != null && s.GetType().GetField("key", Any)?.GetValue(s) as string == OzUiVolume.Pref) return true;
            return false;
        }
    }
}

// OpenZ (GPL-3.0) - version 1.6 task 1 (deep optimisation), kit perf16_growth: THE LONG-MATCH PILE-UP.
// A destroyed unit's view is only switched off (UnitView.Hide) and stays in ZGame.Views for the whole match, so every view script that
// walks ZGame.Views walks all the dead entries too, and two wreck scanners asked the engine for every UnitView several times a second.
// View side only, each under a flag:
//   DeadViews  : a view that is GONE (switched off by Hide, its rules object no longer in the world, no thrown turret left, no fire loop)
//                for 30 s is taken out of ZGame.Views and destroyed, at most 4 a frame. It was invisible for those 30 s: nothing on the
//                screen changes. Wrecks, pieces, craters and scorch marks are their own objects and stay.
//   WreckLists : OzBigTankWreckShove and OzWreckTurretRest read ZGame's own table instead of FindObjectsByType<UnitView>; the same
//                members by the same tests (proof counter below, bench runs only).
// Switch: OzGrowth.On (default true; false = every flag off = 1.5's behaviour exactly). Test builds only: -ozgrowth 0|1, -ozperfold = off.
// Nothing here touches the rules: the same match gives the same result with the switch off and on.
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace OpenZ
{
    [DefaultExecutionOrder(960)]
    public sealed class OzGrowth : MonoBehaviour
    {
        public static bool On = true;
        public static bool DeadViews = true, WreckLists = true;
        public static bool DeadViewsOn => On && DeadViews;
        public static bool WreckListsOn => On && WreckLists;

        public const float GoneHoldS = 30f, ScanEveryS = 0.5f;
        public const int PerFrame = 4, TableCap = 4096, ReadyCap = 256;

        /// <summary>Views taken out since the session start; views kept although gone (thrown turret, fire loop) at the last scan.</summary>
        public static int Dropped, KeptBusy, Waiting;
        /// <summary>Bench only (OzBench16 sets ProveLists): the scanners also run the old engine search every few seconds and count
        /// members found by one source and not by the other (must stay 0).</summary>
        public static bool ProveLists;
        public static int ListChecks, ListMismatch;

        /// <summary>Editor only: a one-shot pref read at the next Play (ArmEditor(false) = this Play runs with 1.5's behaviour).</summary>
        public const string EditorPref = "oz_growth_arm";
        public static void ArmEditor(bool on) { PlayerPrefs.SetInt(EditorPref, on ? 1 : 0); PlayerPrefs.Save(); }
        static OzGrowth I;
        readonly Dictionary<int, float> goneSince = new Dictionary<int, float>(256);
        readonly List<int> ready = new List<int>(ReadyCap), stale = new List<int>(64);
        ZGame bound; float nextScan;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetSession() { I = null; On = true; Dropped = KeptBusy = Waiting = ListChecks = ListMismatch = 0; ProveLists = false; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Boot()
        {
            if (!OzRelease.IsRelease)
            {
                try
                {
                    var a = Environment.GetCommandLineArgs();
                    for (int i = 0; i < a.Length; i++)
                    {
                        if (string.Equals(a[i], "-ozgrowth", StringComparison.OrdinalIgnoreCase) && i + 1 < a.Length) On = a[i + 1].Trim() != "0";
                        if (string.Equals(a[i], "-ozperfold", StringComparison.OrdinalIgnoreCase)) { On = false; break; }
                    }
                }
                catch { }
            }
            if (Application.isEditor) { try { if (PlayerPrefs.HasKey(EditorPref)) { On = PlayerPrefs.GetInt(EditorPref, 1) != 0; PlayerPrefs.DeleteKey(EditorPref); PlayerPrefs.Save(); } } catch { } }
            if (I) return;
            var go = new GameObject("OzGrowth"); DontDestroyOnLoad(go); I = go.AddComponent<OzGrowth>();
            Debug.Log($"[OpenZ Perf] growth {(On ? "on" : "OFF (as 1.5)")}: destroyed units' views out after {GoneHoldS:0} s {(DeadViewsOn ? "on" : "off")}, wreck lists {(WreckListsOn ? "on" : "off")}");
        }

        void OnEnable() { SceneManager.sceneLoaded += OnScene; }
        void OnDisable() { SceneManager.sceneLoaded -= OnScene; }
        void OnDestroy() { SceneManager.sceneLoaded -= OnScene; Clear(); if (I == this) I = null; }
        void OnScene(Scene s, LoadSceneMode m) { Clear(); }
        void Clear() { goneSince.Clear(); ready.Clear(); stale.Clear(); bound = null; nextScan = 0f; }

        void LateUpdate()
        {
            if (!DeadViewsOn) { if (goneSince.Count > 0 || ready.Count > 0) Clear(); return; }
            var g = ZGame.I;
            if (!g || g.World == null) { if (bound || goneSince.Count > 0) Clear(); return; }
            if (!ReferenceEquals(g, bound)) { Clear(); bound = g; }
            float now = Time.unscaledTime;
            if (now >= nextScan) { nextScan = now + ScanEveryS; Scan(g, now); }
            int n = 0;
            while (n < PerFrame && ready.Count > 0)
            {
                int id = ready[ready.Count - 1]; ready.RemoveAt(ready.Count - 1);
                if (Drop(g, id)) n++;
            }
        }

        /// <summary>GONE: switched off by Hide (Death.Gone), its rules object destroyed and not in the world any more, nothing of it still
        /// running (UnitView.GrowthMayDrop: no thrown turret, no fire loop). A boarded unit (hidden, object alive) is never gone.</summary>
        static bool Gone(ZGame g, int id, UnitView v, out bool busy)
        {
            busy = false;
            if (ReferenceEquals(v, null) || !v) return false;                       // an entry someone else destroyed: left as it was
            if (v.gameObject.activeSelf) return false;
            var o = v.Obj; if (o != null && !o.Destroyed) return false;
            var wo = g.World.Get(id); if (wo != null && !wo.Destroyed) return false;
            if (!v.GrowthMayDrop) { busy = true; return false; }
            return true;
        }

        void Scan(ZGame g, float now)
        {
            ready.Clear(); stale.Clear();
            int busyN = 0;
            foreach (var kv in g.Views)
            {
                if (!Gone(g, kv.Key, kv.Value, out bool busy)) { if (busy) busyN++; continue; }
                if (!goneSince.TryGetValue(kv.Key, out float t0)) { if (goneSince.Count < TableCap) goneSince[kv.Key] = now; }
                else if (now - t0 >= GoneHoldS && ready.Count < ReadyCap) ready.Add(kv.Key);
            }
            foreach (var kv in goneSince) if (!g.Views.TryGetValue(kv.Key, out var v) || !Gone(g, kv.Key, v, out _)) stale.Add(kv.Key);
            for (int i = 0; i < stale.Count; i++) goneSince.Remove(stale[i]);
            KeptBusy = busyN; Waiting = goneSince.Count;
        }

        bool Drop(ZGame g, int id)
        {
            if (!g.Views.TryGetValue(id, out var v) || !Gone(g, id, v, out _)) { goneSince.Remove(id); return false; }
            g.Views.Remove(id); goneSince.Remove(id);
            Destroy(v.gameObject);
            Dropped++;
            return true;
        }

        /// <summary>Bench proof of WreckLists: the engine search and ZGame's table hold the same views for a scanner's test.</summary>
        public static void CountListCheck(int mismatches) { ListChecks++; ListMismatch += mismatches; }

        public static string Status(ZGame g) => $"growth {(On ? "on" : "OFF")}: views {(g ? g.Views.Count : 0)}, gone waiting {Waiting}, kept busy {KeptBusy}, dropped {Dropped}; list checks {ListChecks}, mismatches {ListMismatch}";
    }
}

using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace OpenZ
{
                 
                                                                                                                                  
                                                                                                                                   
                                                                                            
                                                                                                                                  
                                                                                                                              
                                                                                                                                  
                                                                                                                                 
                                                                          
                                                                                                                                  
                                                                                                                    
                  
    public static class OzLevelStatics
    {
                                                                                                                        
        static readonly string[] ClearOnNewWorld =
        {
            "MechFoley.lastServo", "MechRockets.shotIndex", "UnitAim.StatById", "RobotPopDeath.knocked",
            "OzSoundV3.slew", "OzSoundV3.spins", "OzSoundV3.veh", "OzSoundV3.accentWindow", "OzSoundV3.ventNext", "OzSoundV3.bridgeTick",
            "MissileCannonSalvo.salvo", "NightLights.relit", "GatlingBrass.drums", "EngineRev.last", "CaptureHold.lastShown", "FlagView.cueLast",
            "GrenadeCrateV2.Trace", "OpenZFxPlayer.Exp2Log", "OzShakeGate.Log", "BlastWave.BulletKills", "BlastWave.DrawnKills", "RollingWheel.Log",
            // task_optimization_soak_round: the rest of the sim-id keyed per-match state (fort slew / elevation flags, capture holds that
            // kept the old ZWorld's vehicle alive and blocked IsHeld for a new vehicle with the same id, the Exp2 volley windows)
            "OzSoundV3.forts", "CaptureHold.holds", "OpenZFxPlayer.e2Volleys",
        };
        /// <summary>Keyed by Unity objects of a level: entries whose object is destroyed are removed (scene load + new world).</summary>
        static readonly string[] PruneDead =
        {
            "MechFoley.walks", "MechRockets.podRest", "NightShadows.tierSet", "ApcCraneKit.kitHulls", "TowerMounts.fortTops",
            "HitSurface.cache", "PlayerInput.meshRs",
        };

                                                                                                                                           
                                                                                                                                          
                                                                                                                                                  
        static readonly string[] ClearOnMenu = { "OzKit.spriteCache" };

        public static string Last = "not run";
        static Dictionary<string, Type> types;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        static void OnSceneLoaded(Scene s, LoadSceneMode m)
        {
            Run(false, "scene " + s.name);
            if (s.name != "MainMenu") return;
            int missing = 0, released = 0;                                                                       // soak_hitch_fix
            try { foreach (var n in ClearOnMenu) released += Do(n, true, ref missing); }
            catch (Exception e) { Debug.LogWarning("[OpenZ] level statics (menu): " + e.GetType().Name + ": " + e.Message); }
            Debug.Log($"[OpenZ] level statics: menu: released {released} cached Resources references{(missing > 0 ? $", {missing} field(s) not found" : "")}");
        }

                                                                                   
        public static void NewWorld() { Run(true, "new world"); }

        static void Run(bool clear, string why)
        {
            int cleared = 0, pruned = 0, missing = 0;
            try
            {
                if (clear) foreach (var n in ClearOnNewWorld) cleared += Do(n, true, ref missing);
                foreach (var n in PruneDead) pruned += Do(n, false, ref missing);
            }
            catch (Exception e) { Debug.LogWarning("[OpenZ] level statics: " + e.GetType().Name + ": " + e.Message); }
            Last = $"{why}: cleared {cleared} entries, pruned {pruned} dead-object entries{(missing > 0 ? $", {missing} field(s) not found" : "")}";
            Debug.Log("[OpenZ] level statics: " + Last);
        }

        static int Do(string name, bool clear, ref int missing)
        {
            int dot = name.LastIndexOf('.');
            var t = FindType(name.Substring(0, dot));
            var f = t?.GetField(name.Substring(dot + 1), BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
            if (f == null) { missing++; return 0; }
            var v = f.GetValue(null);
            if (v == null) return 0;
            if (clear)
            {
                int before = v is ICollection c ? c.Count : CountOf(v);
                var cm = v.GetType().GetMethod("Clear", Type.EmptyTypes);
                if (cm == null) { missing++; return 0; }
                cm.Invoke(v, null);
                return before;
            }
            var dead = new List<object>();
            if (v is IDictionary d)
            {
                foreach (DictionaryEntry e in d) if (e.Key is UnityEngine.Object o && o == null) dead.Add(e.Key);
                foreach (var k in dead) d.Remove(k);
                return dead.Count;
            }
            if (v is IList l)
            {
                int n = 0;
                for (int i = l.Count - 1; i >= 0; i--) if (l[i] is UnityEngine.Object o && o == null) { l.RemoveAt(i); n++; }
                return n;
            }
            if (v is IEnumerable en)
            {
                foreach (var x in en) if (x is UnityEngine.Object o && o == null) dead.Add(x);
                var rm = v.GetType().GetMethod("Remove");
                if (rm == null) return 0;
                foreach (var x in dead) rm.Invoke(v, new[] { x });
                return dead.Count;
            }
            return 0;
        }

        static int CountOf(object v) { int n = 0; if (v is IEnumerable en) foreach (var _ in en) n++; return n; }

        static Type FindType(string shortName)
        {
            if (types == null)
            {
                types = new Dictionary<string, Type>();
                foreach (var t in typeof(OzLevelStatics).Assembly.GetTypes())
                    if (t.Namespace == "OpenZ" && !t.IsNested && !types.ContainsKey(t.Name)) types[t.Name] = t;
            }
            return types.TryGetValue(shortName, out var r) ? r : null;
        }
    }
}

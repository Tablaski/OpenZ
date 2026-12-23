                                                                                                                              
using System.Collections.Generic;
using UnityEngine;

namespace OpenZ
{
                 
                                                                                                                                            
                                                                                                                                            
                                                                                                
                           
                                                                                                                                           
                                             
                                                                                                                                         
                                                                                                  
                                                                                                                                            
                                                                                 
                                                          
                  
    public static class OzIceSoundTrace
    {
        public const string Arg = "-oz-icesound", EnvVar = "OZ_ICESOUND";
        /// <summary>True when the game was started with -oz-icesound, or with the environment variable OZ_ICESOUND=1, or after Enable()
        /// (the editor's Play, where no command line argument can be given).</summary>
        public static bool On = HasArg();
        static bool bootSaid;
        /// <summary>The sound table events the chain check reads.</summary>
        public static readonly string[] Ids =
        {
            "l10_ice_creak", "l10_ice_crack", "l10_ice_groan", "l10_ice_bang", "l10_ice_splash", "l10_ice_sink", "l10_ice_bubbles",
            "l10_ice_clink", "l10_ice_ping", "l10_ice_lamp", "l10_ice_far", "l10_ford_run", "l10_ford_strain", "l10_ford_plunge",
            "l10_ford_gurgle", "l10_ford_bizon", AudioDirector.SinkDriverId, AudioDirector.SinkRadioId,
            AudioDirector.LossVehicleId, AudioDirector.LossRobotsId,                                                     // 1.6 voice16_losses: the announcer's loss rows in the chain check
        };
        public static int Lines;

        static bool HasArg()
        {
            try
            {
                foreach (var a in System.Environment.GetCommandLineArgs()) if (a == Arg) return true;
                return System.Environment.GetEnvironmentVariable(EnvVar) == "1";
            }
            catch { }
            return false;
        }

                                                                                                                                         
                                                                                                                                         
        public static string Enable()
        {
            On = true;
            if (!Application.isPlaying) return "[icesound] not in Play: enter Play first, then call OzIceSoundTrace.Enable() again";
            EnsureRunner();
            return $"[icesound] trace on, runner {(OzIceSoundTraceRunner.I ? "running" : "MISSING")}, lines so far {Lines}";
        }

        static void EnsureRunner()
        {
            if (!OzIceSoundTraceRunner.I)
            {
                var go = new GameObject("OzIceSoundTrace");
                Object.DontDestroyOnLoad(go);
                go.hideFlags = HideFlags.HideInHierarchy;
                go.AddComponent<OzIceSoundTraceRunner>();
            }
            if (!bootSaid)
            {
                bootSaid = true;
                Debug.Log("[icesound] trace on (-oz-icesound / OZ_ICESOUND=1 / Enable()): ice / ford / sinking sound decisions, playing sources and the sound chain follow");
            }
        }

        static bool Ours(string key) => key != null && (key.StartsWith("l10_ice") || key.StartsWith("l10_ford") || key.StartsWith("vo_sink"));

        /// <summary>From OzSoundLog.Add (every decision of the director and the voice channels).</summary>
        public static void Note(string src, string key, string clip, string outcome, float vol, Vector3? pos)
        {
            if (!On || !Ours(key)) return;
            string at = pos.HasValue ? $" at {pos.Value.x:F0},{pos.Value.z:F0}" : "";
            Line($"{src} {key} {clip ?? "-"}: {outcome} vol {vol:F2}{at}");
        }

        public static void Line(string s)
        {
            if (!On) return;
            Lines++;
            Debug.Log($"[icesound] t {Time.unscaledTime:F2} {s}");
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (!On) return;
            EnsureRunner();
        }
    }

    /// <summary>-oz-icesound only: watches the playing sources and runs the chain checks of the level 10 ice.</summary>
    public class OzIceSoundTraceRunner : MonoBehaviour
    {
        public static OzIceSoundTraceRunner I { get; private set; }
        void Awake() { I = this; }
        void OnDestroy() { if (I == this) I = null; }

        static readonly string[] ClipHeads = { "sd_l10_ice", "sd_l10_ford", "sd_explosion_water", "alan_v16_sink", "radio_v16", "computer_v16_lost" };   // 1.6 voice16_losses: the announcer's loss clips
        readonly HashSet<int> seen = new HashSet<int>();
        readonly List<int> gone = new List<int>(16);
        readonly HashSet<int> now = new HashSet<int>();
        float nextScan, iceSince = -1f;
        bool chainStart, chainLate;

        void Update()
        {
            float t = Time.unscaledTime;
            bool ice = OzL10IceView.I;
            if (!ice) { iceSince = -1f; chainStart = chainLate = false; }
            else if (iceSince < 0f) iceSince = t;
            var ad = AudioDirector.I;
            if (ice && ad)
            {
                if (!chainStart && t - iceSince > 2f) { chainStart = true; ad.IceSoundChain16("level start"); }
                if (!chainLate && t - iceSince > 25f) { chainLate = true; ad.IceSoundChain16("after the unused-asset sweep"); }
            }
            if (t < nextScan) return;
            nextScan = t + 0.25f;
            Scan();
        }

        void Scan()
        {
            var all = Object.FindObjectsByType<AudioSource>(FindObjectsSortMode.None);   // test argument only (never in a normal game)
            now.Clear();
            int playing = 0;
            var lis = Object.FindAnyObjectByType<AudioListener>();
            Vector3 lp = lis ? lis.transform.position : Vector3.zero;
            foreach (var s in all)
            {
                if (!s || !s.isPlaying) continue;
                playing++;
                var c = s.clip;
                if (!c || !IsOurs(c.name)) continue;
                int key = s.GetInstanceID() * 31 + c.GetInstanceID();
                now.Add(key);
                if (!seen.Add(key)) continue;
                float dist = Vector3.Distance(lp, s.transform.position);
                OzIceSoundTrace.Line($"source {c.name} on {s.gameObject.name}: volume {s.volume:F2}, priority {s.priority}, virtual {(s.isVirtual ? "YES (muted: no real voice)" : "no")}, mute {s.mute}, distance {dist:F0} (max {s.maxDistance:F0}, 3D {s.spatialBlend:F2}), pitch {s.pitch:F2}, sources playing {playing}+, listener volume {AudioListener.volume:F2}, paused {AudioListener.pause}, clip {c.loadState}");
            }
            gone.Clear();
            foreach (var k in seen) if (!now.Contains(k)) gone.Add(k);
            foreach (var k in gone) seen.Remove(k);
        }

        static bool IsOurs(string n)
        {
            foreach (var h in ClipHeads) if (n.StartsWith(h)) return true;
            return false;
        }
    }
}

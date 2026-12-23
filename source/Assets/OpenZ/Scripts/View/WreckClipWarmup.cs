using System.Collections;
using System.Diagnostics;
using UnityEngine;
using UnityEngine.SceneManagement;
using Debug = UnityEngine.Debug;

namespace OpenZ
{
                 
                                                                                                                            
                                                                                                                                       
                                                                                                                                      
                                                                                                                                   
                                                                                                                                  
                                                                      
                  
    public class WreckClipWarmup : MonoBehaviour
    {
        /// <summary>Off = no warm-up (A/B).</summary>
        public static bool On = true;
        public static string Last = "not run";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        static void OnSceneLoaded(Scene s, LoadSceneMode m)
        {
            if (!On || m != LoadSceneMode.Single || s.name == "MainMenu" || s.name == "Intro") return;
            var go = new GameObject("OZ_WreckClipWarmup") { hideFlags = HideFlags.HideAndDontSave };
            go.AddComponent<WreckClipWarmup>();
        }

        IEnumerator Start()
        {
            float until = Time.realtimeSinceStartup + 30f;
            while ((!ZGame.I || ZGame.I.World == null) && Time.realtimeSinceStartup < until) yield return null;
            yield return null;                                                                                  // the views of the first units exist now
            if (ZGame.I && ZGame.I.World != null) Run();
            Destroy(gameObject);
        }

        static void Run()
        {
            var sw = Stopwatch.StartNew();
            int holders = 0, baked = 0, cut = 0;
            foreach (var v in FindObjectsByType<UnitView>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (!v) continue;
                foreach (var t in v.GetComponentsInChildren<Transform>(true))
                {
                    if (t.name != "OZ_WreckFragments") continue;
                    holders++;
                    if (WreckPieces.IsBaked(t)) { baked++; continue; }
                    if (WreckPieces.Prewarm(t)) cut++;
                }
            }
            Last = $"{holders} fragment holder(s) on the map, {baked} baked, {cut} set(s) cut now in {sw.Elapsed.TotalMilliseconds:0.0} ms";
            Debug.Log("[OpenZ Wreck] clip warm-up: " + Last + (cut > 0 ? " (not baked: run OpenZ/Wreck/Rebake clipped fragments)" : ""));
        }
    }
}

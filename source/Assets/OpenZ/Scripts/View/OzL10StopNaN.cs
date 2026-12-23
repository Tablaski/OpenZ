                                                                                                                                         
                                                                                                                                   
                                                                                                                                     
                                                                                                                                      
                                                                                                                                         
                                                                                                                                     
                                                                                                                                           
                                                                                                                                      
                                                                                  
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace OpenZ
{
    public sealed class OzL10StopNaN : MonoBehaviour
    {
        /// <summary>Stop NaN on the level 10 game camera. LIVE (checked once a second).</summary>
        public static bool On = true;
        static OzL10StopNaN I; static bool hooked;
        float next;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (!hooked) { hooked = true; SceneManager.sceneLoaded += (s, m) => { if (s.name == OzWinter.Scene) Ensure(); }; }
            if (SceneManager.GetActiveScene().name == OzWinter.Scene) Ensure();
        }

        static void Ensure() { if (!I) { var go = new GameObject("OZ_L10StopNaN"); I = go.AddComponent<OzL10StopNaN>(); } }

        void Update()
        {
            if (SceneManager.GetActiveScene().name != OzWinter.Scene) { Destroy(gameObject); return; }
            if (Time.unscaledTime < next) return; next = Time.unscaledTime + 1f;
            var cam = Camera.main; if (!cam) return;
            var ud = cam.GetComponent<UniversalAdditionalCameraData>(); if (ud && ud.stopNaN != On) ud.stopNaN = On;
        }

        void OnDestroy() { if (I == this) I = null; }
    }
}

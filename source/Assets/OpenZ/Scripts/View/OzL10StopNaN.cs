// OpenZ (GPL-3.0) - version 1.6, level 10 "The Wall", kit l10_polish_life, FLASH ROUND 2 (2 Dec 2026). Owner on the level 10 card flyby:
// (circled a snow-capped wall block; his "centre map flashing" of 30 Nov).
// MEASURED (editor, the film tool's take 1, his frame 151): a one-frame round white glare with a black dot at its centre = ONE NaN /
// Inf pixel in the HDR picture that the bloom spreads into a glare. Same take, same everything, the game camera's URP "Stop NaN" pass
// off: the glare at 151 (6775 px); on: gone (0 spikes). Stills at the take's exact camera path (200 poses, HDR, post off) never showed a
// hot or NaN pixel, and runs with a per-frame editor hook never flashed: the bad pixel depends on timing, not on the view alone. The
// shader term that makes it was NOT found in the time box (NOT the wall block's smoothness, NOT the blast lights, clouds or ground light).
// SAFETY NET, level 10 only: Stop NaN on the game camera (URP replaces a NaN / Inf pixel by black before the post stack). Every other
// pixel is unchanged; every other level unchanged. Switch On (false = as before).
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

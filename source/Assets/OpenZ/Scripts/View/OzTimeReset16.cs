                                                                                                                       
using UnityEngine;
using UnityEngine.SceneManagement;

namespace OpenZ
{
    /// <summary>
    /// 1.6 bug fix, no switch: every level starts at the normal clock (Time.timeScale 1).
    /// <para>The hole (1.5 and P): Unity keeps Time.timeScale across scene loads. The pause menu stores the time scale it found when it
    /// opened (UI/OpenZPauseMenu.cs Open: prevScale) and writes it back in OnDestroy while it is still open. RESTART LEVEL is clicked in the
    /// open menu: OzScenes.Restart (UI/OzUi.cs) sets 1, then the old scene is torn down and the menu's OnDestroy puts prevScale back. When
    /// the menu was opened while time was eased down (the tactical pause's 0.3 s freeze / unfreeze ease, View/OzTacticalPause.cs, or the
    /// nuke's slow motion, View/FxV2/OpenZNukeStrike.cs, 0.3) that stale value survives into the new level. The game speed only multiplies
    /// the scaled frame time (ZGame.Update / Advance), so 100 % .. 400 % stays slow, and the tactical pause refuses its key while the time
    /// scale is under 0.99. Every later RESTART LEVEL keeps it (the menu captures the slow value again); only the main menu (its Awake) cured it.</para>
    /// <para>The cure, in its own file (OpenZPauseMenu.cs / OzTacticalPause.cs / ZGame.cs are carried by other 1.6 kits): when a scene is
    /// loaded as the only scene, a slowed clock (0 &lt; scale, scale != 1) is put back to 1, once at the load and once more on the new
    /// scene's first frame (in case the old scene's OnDestroy calls run after the load event). A held clock of exactly 0 is left alone
    /// (the pause menu's own OnDestroy already turns a stored 0 into 1; scene tools that freeze time own their 0).</para>
    /// </summary>
    public static class OzTimeReset16
    {
        /// <summary>Counts for the checks: clocks put back, and the last slowed value found.</summary>
        public static int Resets; public static float LastFound = 1f; public static string LastScene = "-";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Resets = 0; LastFound = 1f; LastScene = "-"; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Boot() { SceneManager.sceneLoaded -= OnSceneLoaded; SceneManager.sceneLoaded += OnSceneLoaded; }

        static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (mode != LoadSceneMode.Single) return;                                                     // additive loads (flyby sets, previews) keep the clock they have
            Fix(scene.name, "load");
            new GameObject("OzTimeReset16") { hideFlags = HideFlags.HideInHierarchy }.AddComponent<FirstFrame>().sceneName = scene.name;   // in the new scene: gone with it at the latest
        }

        /// <summary>A slowed clock back to 1 (a held 0 and the normal 1 are left as they are).</summary>
        public static bool Fix(string sceneName, string when)
        {
            float ts = Time.timeScale;
            if (ts <= 0f || Mathf.Abs(ts - 1f) < 0.0001f) return false;
            Time.timeScale = 1f; Resets++; LastFound = ts; LastScene = sceneName;
            Debug.Log($"[OpenZ] time reset: the clock came into {sceneName} at time scale {ts:0.000} (a slow motion or an eased pause left over from the scene before): back to 1 ({when})");
            return true;
        }

        /// <summary>One check on the new scene's first frame (after every Awake and after the old scene's OnDestroy calls), then gone.</summary>
        sealed class FirstFrame : MonoBehaviour
        {
            internal string sceneName = "-";
            void Start() { Fix(sceneName, "first frame"); Destroy(gameObject); }
        }

        /// <summary>One line for the checks.</summary>
        public static string Report() => $"time reset: {Resets} clock(s) put back to 1, last found {LastFound:0.000} in {LastScene}; time scale now {Time.timeScale:0.000}";
    }
}

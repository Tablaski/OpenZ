// OpenZ (GPL-3.0) - version 1.6 task 1 (deep optimisation), kit perf16_exp2_warm: THE FIRST BIG EXPLOSION'S FREEZE.
// OpenZFxPlayer.EnsureExp2 built the big explosion's particle channels and lights in the frame of the first big death of a level (one
// long frame in the middle of the first fight). Now the same channels and lights (emitting nothing, lights off) are made in the level's
// first frames, inside the level start's own wait, before the first picture of the match. Nothing else changes: the same channels, the
// same parent, the same settings; nothing is drawn or heard until a blast.
// Switch: OzExp2Warm.On (false = built at the first big explosion, as 1.5). Test builds only: -ozexp2warm 0|1, -ozperfold = off.
// The line "[OpenZ Perf] exp2 channels ..." says when they were built and what it cost.
using System;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace OpenZ
{
    public sealed class OzExp2Warm : MonoBehaviour
    {
        public static bool On = true;
        /// <summary>Frames after the level's load the warm-up gives up waiting for the effect player (it is there on the first frame).</summary>
        public const int GiveUpFrames = 30;
        /// <summary>Checks: the last build ahead (ms; -1 = none), the level frame it ran on, levels warmed this session.</summary>
        public static double LastMs = -1.0; public static int LastFrame = -1, Warmed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetSession() { On = true; LastMs = -1.0; LastFrame = -1; Warmed = 0; }

        /// <summary>Editor only: a one-shot pref read at the next Play (ArmEditor(false) = this Play runs with 1.5's behaviour).</summary>
        public const string EditorPref = "oz_exp2warm_arm";
        public static void ArmEditor(bool on) { PlayerPrefs.SetInt(EditorPref, on ? 1 : 0); PlayerPrefs.Save(); }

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
                        if (string.Equals(a[i], "-ozperfold", StringComparison.OrdinalIgnoreCase)) On = false;
                        if (string.Equals(a[i], "-ozexp2warm", StringComparison.OrdinalIgnoreCase) && i + 1 < a.Length) On = a[i + 1].Trim() != "0";
                    }
                }
                catch { }
            }
            if (Application.isEditor) { try { if (PlayerPrefs.HasKey(EditorPref)) { On = PlayerPrefs.GetInt(EditorPref, 1) != 0; PlayerPrefs.DeleteKey(EditorPref); PlayerPrefs.Save(); } } catch { } }
            SceneManager.sceneLoaded -= OnScene; SceneManager.sceneLoaded += OnScene;
            Debug.Log("[OpenZ Perf] exp2 warm " + (On ? "on" : "OFF (as 1.5: built at the first big explosion)"));
        }

        /// <summary>The first scene of a session (a level started from its own scene never called the hook above).</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void First() { if (FindFirstObjectByType<OzExp2Warm>() == null) OnScene(SceneManager.GetActiveScene(), LoadSceneMode.Single); }

        static void OnScene(Scene s, LoadSceneMode m)
        {
            if (!On || m != LoadSceneMode.Single) return;
            var go = new GameObject("OZ_Exp2Warm");
            if (s.IsValid() && go.scene != s) SceneManager.MoveGameObjectToScene(go, s);
            go.AddComponent<OzExp2Warm>();
        }

        int frames;
        void Start() { Try(); }
        void Update() { Try(); }

        void Try()
        {
            if (!this) return;
            if (!On || OpenZFxPlayer.Exp2Built) { Destroy(gameObject); return; }
            double ms = OpenZFxPlayer.WarmExp2();
            if (ms >= 0.0)
            {
                LastMs = ms; LastFrame = frames; Warmed++;
                Debug.Log("[OpenZ Perf] exp2 channels built ahead " + ms.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " ms at level frame " + frames + " (" + SceneManager.GetActiveScene().name + ")");
                Destroy(gameObject); return;
            }
            if (++frames > GiveUpFrames) Destroy(gameObject);                                           // no effect player in this scene (the menu): nothing to do
        }
    }
}

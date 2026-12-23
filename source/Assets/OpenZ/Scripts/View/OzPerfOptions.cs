                                                                                                                                         
                                                                                                                                      
                                                                                                                                           
                                                                                                                                        
                                                                                                                                         
                                                                                                                                        
                                                                                                                                       
                                                                                                                                    
                                                                                                                                      
                                                                                                                                              
                                                                                                                                             
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace OpenZ
{
    public static class OzPerfOptions
    {
        /// <summary>The row ANTI-ALIASING. false = no row, the camera is never touched (1.5).</summary>
        public static bool AaRow = true;
        /// <summary>The row MIST DETAIL. false = no row, the mist steps are the preset's (1.5).</summary>
        public static bool MistRow = true;

        static int old = -1;
        /// <summary>-ozperfold (test player only, never in the release exe): the whole kit is off, rows hidden, nothing applied.</summary>
        public static bool Old { get { if (old < 0) old = GameBoot.DevArg("-ozperfold") ? 1 : 0; return old == 1; } }

        public const string AaPref = "oz_anti_aliasing", MistPref = "oz_mist_detail";
        public const string AaLabel = "ANTI-ALIASING", MistLabel = "MIST DETAIL";
        public const string AaTip = AaLabel + "|Smooths the stepped edges of the 3D picture. Full (default): two kinds of smoothing together, the cleanest edges. SMAA only or MSAA only keeps one of them: less work for the graphics card, thin edges a little rougher. Low and some large screens on a Mac already have no MSAA, so MSAA only there leaves the edges unsmoothed.|";
        public const string MistTip = MistLabel + "|Full (default): the drifting mist and light in the air drawn in full detail. Light draws it in fewer steps: less work for the graphics card, the mist looks almost the same. Low already uses the light mist.|";
        public static readonly string[] AaNames = { "FULL", "SMAA ONLY", "MSAA ONLY" };
        public static readonly string[] MistNames = { "FULL", "LIGHT" };
        /// <summary>LIGHT mist: the atmosphere ray-march steps (OzQuality.AtmoSteps of LOW).</summary>
        public static float MistLightSteps = 9f;

        static int aa = -1, mist = -1;
        public static int Aa { get { if (aa < 0) aa = Mathf.Clamp(PlayerPrefs.GetInt(AaPref, 0), 0, 2); return AaShown ? aa : 0; } }
        public static int Mist { get { if (mist < 0) mist = Mathf.Clamp(PlayerPrefs.GetInt(MistPref, 0), 0, 1); return MistShown ? mist : 0; } }
        public static bool AaShown => AaRow && !Old;
        public static bool MistShown => MistRow && !Old;
        public static string AaName => AaNames[Aa];
        public static string MistName => MistNames[Mist];

        public static void StepAa(int d)
        {
            if (!AaShown) return;
            aa = (Aa + (d < 0 ? 2 : 1)) % 3; PlayerPrefs.SetInt(AaPref, aa); PlayerPrefs.Save();
            Changed(); Debug.Log($"[OpenZ Options] anti-aliasing: {AaNames[aa]} ({AaPref} {aa}, saved, live)");
        }

        public static void StepMist(int d)
        {
            if (!MistShown) return;
            mist = Mist == 0 ? 1 : 0; PlayerPrefs.SetInt(MistPref, mist); PlayerPrefs.Save();
            Changed(); Debug.Log($"[OpenZ Options] mist detail: {MistNames[mist]} ({MistPref} {mist}, saved, live; {Steps(mist)} steps on {OzQuality.Name})");
        }

        static float Steps(int m) => m == 1 ? Mathf.Min(MistLightSteps, OzQuality.AtmoSteps[OzQuality.Level]) : OzQuality.AtmoSteps[OzQuality.Level];

        static void Changed() { EnsureHost(); if (host) host.Apply(); }

        // ---------------------------------------------------------------- the applier (one object, made only when a row is not FULL)

        static OzPerfOptionsHost host;
        static void EnsureHost()
        {
            if (host || (Aa == 0 && Mist == 0)) return;
            var go = new GameObject("OzPerfOptions") { hideFlags = HideFlags.HideInHierarchy };
            Object.DontDestroyOnLoad(go); host = go.AddComponent<OzPerfOptionsHost>();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetSession() { aa = mist = old = -1; host = null; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Boot()
        {
            if (Old) Debug.Log("[OpenZ Perf] -ozperfold: the whole kit perf16_options is off (rows hidden, nothing applied)");
            Debug.Log(OzCapsHonest.HeatLine());
            Debug.Log($"[OpenZ Perf] anti-aliasing row (OzPerfOptions.AaRow): {(AaShown ? AaName + " (" + AaPref + " " + Aa + ")" + (Aa == 0 ? ": the camera untouched" : "") : "OFF (" + (Old ? "-ozperfold" : "switch off") + "): the camera untouched")}");
            Debug.Log($"[OpenZ Perf] mist detail row (OzPerfOptions.MistRow): {(MistShown ? MistName + " (" + MistPref + " " + Mist + ")" + (Mist == 0 ? ": the preset's mist steps" : ": at most " + MistLightSteps + " mist steps") : "OFF (" + (Old ? "-ozperfold" : "switch off") + "): the preset's mist steps")}");
            if (Old) return;
            SceneManager.sceneLoaded -= LevelStart; SceneManager.sceneLoaded += LevelStart;              // a named handler: once, also with the editor's domain reload off
            EnsureHost();
        }

        static void LevelStart(Scene s, LoadSceneMode m)
        {
            if (host) Debug.Log($"[OpenZ Perf] level start {s.name}: anti-aliasing {AaName}, mist detail {MistName} ({Steps(Mist)} steps on {OzQuality.Name})");
        }

        internal static readonly int IdSteps = Shader.PropertyToID("_AtmoSteps");
    }

                                                                                                                                     
                                                                       
    public sealed class OzPerfOptionsHost : MonoBehaviour
    {
        // anti-aliasing: the camera it was put on and that camera's own values (given back exactly)
        Camera aaCam; bool aaMsaa0; AntialiasingMode aaMode0; int aaDone;
        // mist: the step count put on the global (-1 = untouched)
        float mistSet = -1f;

        void LateUpdate() { Apply(); }
        void OnApplicationQuit() { GiveBack(); }
        void OnDestroy() { GiveBack(); }

        public void Apply() { ApplyAa(OzPerfOptions.Aa); ApplyMist(OzPerfOptions.Mist); }

        void GiveBack() { ApplyAa(0); ApplyMist(0); }

        void ApplyAa(int want)
        {
            var cam = Camera.main;
            if (cam != aaCam) { RestoreAa(); aaCam = cam; aaDone = 0; }                                  // the old camera gets its own values back (if it still lives)
            if (!cam || aaDone == want) return;
            RestoreAa();
            // the camera's own values are read just before this row writes (not when the camera was first seen), so a preset or level
            // that changed the camera's anti-aliasing in between is given back as it is now, never a stale value
            if (want != 0) { aaMsaa0 = cam.allowMSAA; aaMode0 = cam.TryGetComponent<UniversalAdditionalCameraData>(out var d0) ? d0.antialiasing : AntialiasingMode.None; }
            if (want == 1) cam.allowMSAA = false;                                                       // SMAA ONLY: one sample per pixel, the camera's SMAA stays
            else if (want == 2 && cam.TryGetComponent<UniversalAdditionalCameraData>(out var d)) d.antialiasing = AntialiasingMode.None;   // MSAA ONLY: the asset's MSAA stays
            aaDone = want;
        }

        void RestoreAa()
        {
            if (aaDone == 0 || !aaCam) { aaDone = 0; return; }
            aaCam.allowMSAA = aaMsaa0;
            if (aaCam.TryGetComponent<UniversalAdditionalCameraData>(out var d)) d.antialiasing = aaMode0;
            aaDone = 0;
        }

        void ApplyMist(int want)
        {
            if (want == 1)
            {
                float s = Mathf.Min(OzPerfOptions.MistLightSteps, OzQuality.AtmoSteps[OzQuality.Level]);
                if (Shader.GetGlobalFloat(OzPerfOptions.IdSteps) != s) Shader.SetGlobalFloat(OzPerfOptions.IdSteps, s);   // also after OzQuality.Apply put the preset's back
                mistSet = s;
            }
            else if (mistSet > 0f) { Shader.SetGlobalFloat(OzPerfOptions.IdSteps, OzQuality.AtmoSteps[OzQuality.Level]); mistSet = -1f; }   // exactly what OzQuality.Apply sets
        }
    }
}

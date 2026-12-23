using System.Threading;
using UnityEngine;

namespace OpenZ
{
                 
                                                                                                                          
                                                                                                                    
                                                                                                                     
                                                                   
                  
    public class HeatGuardRuntime : MonoBehaviour
    {
                                                                                                                                      
        public static bool TakeMode;
        static volatile int temp = -1;
        /// <summary>task_performance_pass: the last nvidia-smi reading (C), -1 in the editor / without NVIDIA tools (read by OzPerfProbe).</summary>
        public static int GpuTempC => temp;
        /// <summary>The lower frame cap the guard holds right now (0 = none): the FRAME RATE LIMIT row does not lift it.</summary>
        public static int HeldFps;
        static Thread worker;
        static volatile bool stopping;                                                                                                       
                                                                                                                                                                  
        public static void StopPolling() { stopping = true; }
        int level, lastLogged = -100;   // 0 normal, 1 warm, 2 hot
        float baseScale = 1f;
                                                                                                                                      
                                                                                                                                          
        public static volatile string Source = "";
        static bool windows;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (Application.isEditor || FindFirstObjectByType<HeatGuardRuntime>()) return;
            var go = new GameObject("HeatGuard"); DontDestroyOnLoad(go); go.AddComponent<HeatGuardRuntime>();
            windows = Application.platform == RuntimePlatform.WindowsPlayer;
            worker = new Thread(Poll) { IsBackground = true, Name = "OpenZ heat guard" }; worker.Start();
        }

        static void Poll()
        {
            // v1.3: the same reading (GPU 0, the core sensor, whole degrees) every 2 s, taken from the driver's library inside the game
            // instead of starting nvidia-smi each time; when the library cannot be used, the old way below runs exactly as before
            if (windows && OzNvml.Open())
            {
                Source = "driver";
                while (!stopping && OzNvml.Read(out int t)) { temp = t; Thread.Sleep(2000); }
                OzNvml.Close();
                if (stopping) return;   // 1.5 kit player_reports_1111 P1
            }
            Source = "nvidia-smi";
            while (!stopping)
            {
                try
                {
                    var psi = new System.Diagnostics.ProcessStartInfo("nvidia-smi", "--query-gpu=temperature.gpu --format=csv,noheader")
                    { UseShellExecute = false, RedirectStandardOutput = true, CreateNoWindow = true };
                    using (var p = System.Diagnostics.Process.Start(psi))
                    {
                        string o = p.StandardOutput.ReadToEnd(); p.WaitForExit(3000);
                        if (int.TryParse(o.Trim().Split('\n')[0].Trim(), out var t)) temp = t;
                    }
                }
                catch { return; }                                                                   // no NVIDIA tools: guard off
                Thread.Sleep(2000);
            }
        }

        void Start()
        {
            var urp = UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline as UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset;
            if (urp) baseScale = urp.renderScale;
        }

        void Update()
        {
            int t = temp; if (t < 0) return;
            if (TakeMode)
            {   // log every 5 C step; only a real emergency (88 C) costs frames
                if (t / 5 != lastLogged / 5) { lastLogged = t; Debug.Log($"[OpenZ] heat guard (take, log only): GPU {t} C"); }
                int w2 = t >= 88 ? 1 : t < 84 ? 0 : level;
                if (w2 == level) return;
                level = w2; HeldFps = level == 1 ? 45 : 0; OzFpsCap.ApplyLimit(HeldFps);   // task_endings_record_final: a -cap72 take keeps 72; 1.3 item 5: vsync off while the guard holds, back on with UNLIMITED (VSYNC)
                Debug.Log($"[OpenZ] heat guard (take): GPU {t} C -> {(level == 1 ? "45 fps" : "60 fps")}");
                return;
            }
                                                                                                                                
            // 60 fps cap, the heat is only logged; one emergency cap at 90 C (30 fps, back to 60 below 85 C)
            int want = t >= 90 ? 2 : t < 85 ? 0 : level;
            if (OzCapsHonest.HeatOff) want = 0;                                                  // 1.6 kit perf16_options: OPTIONS > GRAPHICS > HEAT GUARD 30 FPS OFF: no heat hold (View/OzCapsHonest.cs)
            if (want == level) return;
            level = want;
            HeldFps = level == 2 ? 30 : 0;
            OzFpsCap.ApplyLimit(HeldFps);                                                      // 1.3 item 5: the same 30 on UNLIMITED (VSYNC) (vsync off while it holds), the player's own limit (or vsync) back below 85 C
            Debug.Log($"[OpenZ] heat guard: GPU {t} C -> {(level == 2 ? "EMERGENCY 30 fps" : GameBoot.CapFps > 0 ? GameBoot.CapFps + " fps" : OzFpsCap.Vsync ? "UNLIMITED (VSYNC) again" : "no limit")} (render scale stays {baseScale})");
        }

        void OnApplicationQuit()
        {
            stopping = true;   // 1.5 kit player_reports_1111 P1
            TakeFlag.Restore();
            var urp = UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline as UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset;
            if (urp) urp.renderScale = baseScale;
        }
    }

                 
                                                                                                                          
                                                                                                                           
                                                                             
                  
    public static class TakeFlag
    {
        public static bool On { get; private set; }
                                                                                                                                 

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Boot()
        {
            foreach (var a in System.Environment.GetCommandLineArgs()) if (!global::OpenZ.OzRelease.IsRelease && a.Equals("-take", System.StringComparison.OrdinalIgnoreCase)) On = true;   // prebuilt_release_exe_kit
            if (!On) return;
            AudioDirector.SessionMusicOff = true;                                                          // menu_exe_v1: ROOT CAUSE fix (a killed take left oz_music 0 for good)
            OzSettings.TakeSnapshot();                                                                      // the player's own difficulty / head start, put back at quit or at the next start
            PlayerPrefs.SetInt("oz_difficulty", 1); PlayerPrefs.SetInt("oz_headstart", 1);
            PlayerPrefs.SetInt("oz_testmode", 0); PlayerPrefs.SetInt("oz_botmatch", 0); PlayerPrefs.SetInt("oz_gate", 0);
            PlayerPrefs.Save();
            HeatGuardRuntime.TakeMode = true;
            QualitySettings.vSyncCount = 0; Application.targetFrameRate = GameBoot.CapFps;
            Debug.Log("[OpenZ] -take: music off, Easy + L02 head start preselected, 60 fps, heat guard log-only until 88 C");
        }

        public static void Restore()
        {
            if (!On) return;
            OzSettings.TakeRestore("take quit");                                                            // menu_exe_v1
        }
    }
}

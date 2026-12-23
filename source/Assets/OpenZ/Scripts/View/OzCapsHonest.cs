                                                                                                                                            
                                                                                                                                      
                                                                                                                         
                                                                                                                                                
                                                                                                                                  
                                                                                                                                       
                                                                       
                                                                                                                                       
                                                                                                                               
                                                                                                                        
                                                                                                                                 
using System;
using UnityEngine;

namespace OpenZ
{
    public static class OzCapsHonest
    {
        /// <summary>(1) The heat guard obeys the OPTIONS row and shows its hold on screen. false = as 1.5 (always on, silent).</summary>
        public static bool HeatGuardHonest = true;
        /// <summary>(1) The row HEAT GUARD 30 FPS in OPTIONS > GRAPHICS (main menu and pause menu).</summary>
        public static bool HeatRow = true;
        /// <summary>(2) A saved test mode is cleared at a normal player start.</summary>
        public static bool TestPrefClear = true;

        public const string HeatPref = "oz_heat_guard", HeatLabel = "HEAT GUARD 30 FPS";
        public const string HeatTip = HeatLabel + "|On (default): when the graphics card passes 90 C, the game holds 30 frames a second until the card is under 85 C, and says so at the top of the screen. Off: the game never lowers the frame rate for heat; the graphics card's own driver still protects the card.|";

        /// <summary>The row is built (both menus).</summary>
        public static bool HeatShown => HeatGuardHonest && HeatRow && !OzPerfOptions.Old;
        /// <summary>HeatGuardRuntime.Update: the player switched the hold off (the guard does not hold 30 fps).</summary>
        public static bool HeatOff => HeatGuardHonest && !OzPerfOptions.Old && !HeatGuardOn;

        static int heatCache = -1;
        /// <summary>The OPTIONS row (oz_heat_guard, 1 = ON when nothing is saved; saved, live).</summary>
        public static bool HeatGuardOn
        {
            get { if (heatCache < 0) heatCache = PlayerPrefs.GetInt(HeatPref, 1) != 0 ? 1 : 0; return heatCache == 1; }
            set
            {
                heatCache = value ? 1 : 0; PlayerPrefs.SetInt(HeatPref, heatCache); PlayerPrefs.Save();
                Debug.Log($"[OpenZ Options] heat guard 30 fps: {(value ? "ON (30 fps at 90 C until 85 C)" : "OFF (the game never lowers the frame rate for heat)")} ({HeatPref} {heatCache}, saved, live; GPU {HeatGuardRuntime.GpuTempC} C, holding {HeatGuardRuntime.HeldFps})");
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { heatCache = -1; ClearedTestMode = false; }

        /// <summary>The boot line of (1) (OzPerfOptions.Boot writes it).</summary>
        public static string HeatLine() =>
            OzPerfOptions.Old ? "[OpenZ Perf] heat guard row (OzCapsHonest.HeatGuardHonest / HeatRow): OFF by -ozperfold (the 1.5 guard: 30 fps at 90 C until 85 C, silent)"
            : !HeatGuardHonest ? "[OpenZ Perf] heat guard row (OzCapsHonest.HeatGuardHonest): switch off (the 1.5 guard: 30 fps at 90 C until 85 C, silent)"
            : $"[OpenZ Perf] heat guard row (OzCapsHonest.HeatGuardHonest, HeatRow {(HeatRow ? "shown" : "hidden")}): {(HeatGuardOn ? "ON" : "OFF")} ({HeatPref} {(HeatGuardOn ? 1 : 0)}){(HeatGuardOn ? ": 30 fps at 90 C until 85 C, said at the top of the screen while it holds" : ": the game never holds 30 fps for heat")}";

        // ------------------------------------------------------------------ (2) the saved test mode
        /// <summary>The start cleared a saved test mode (checks).</summary>
        public static bool ClearedTestMode;

        /// <summary>Called first in GameBoot.Init (BeforeSceneLoad, before TestMode is read). Player only; the editor keeps its own.</summary>
        public static void ClearStaleTestMode()
        {
            if (!TestPrefClear || OzPerfOptions.Old) { Debug.Log($"[OpenZ Perf] stale test mode clear (OzCapsHonest.TestPrefClear): OFF ({(OzPerfOptions.Old ? "-ozperfold" : "switch off")}), oz_testmode {PlayerPrefs.GetInt("oz_testmode", 0)}"); return; }
            if (Application.isEditor || PlayerPrefs.GetInt("oz_testmode", 0) != 1) { Debug.Log($"[OpenZ Perf] stale test mode clear (OzCapsHonest.TestPrefClear): ON, nothing to clear ({(Application.isEditor ? "editor: never" : "oz_testmode not 1")})"); return; }
            if (!OzRelease.IsRelease)
                foreach (var a in Environment.GetCommandLineArgs())
                    if (a.StartsWith("-oz", StringComparison.OrdinalIgnoreCase) && !a.Equals("-oz-api-restart", StringComparison.OrdinalIgnoreCase))
                    { Debug.Log($"[OpenZ Perf] stale test mode clear (OzCapsHonest.TestPrefClear): ON, a saved oz_testmode 1 kept (test start: {a})"); return; }
            PlayerPrefs.DeleteKey("oz_testmode"); PlayerPrefs.Save(); ClearedTestMode = true;
            Debug.Log("[OpenZ Perf] stale test mode clear (OzCapsHonest.TestPrefClear): ON, a saved oz_testmode 1 (left by a test run) was cleared: this start runs the normal game, not the 30 fps test mode");
        }

        // ------------------------------------------------------------------ (1) the line on screen
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (!HeatGuardHonest || OzPerfOptions.Old || Application.isEditor) return;                    // the heat guard runs in the player only (HeatGuardRuntime.Boot)
            if (UnityEngine.Object.FindFirstObjectByType<OzCapsWatch>()) return;
            var go = new GameObject("OzCapsHonest") { hideFlags = HideFlags.HideInHierarchy };
            UnityEngine.Object.DontDestroyOnLoad(go);
            go.AddComponent<OzCapsWatch>();
            go.AddComponent<OzCapsBanner>().enabled = false;
        }
    }

    /// <summary>1.6 kit perf16_options: once a frame, the screen line switched on only while the heat guard holds a lower frame rate.</summary>
    public sealed class OzCapsWatch : MonoBehaviour
    {
        OzCapsBanner banner;

        void Start() { banner = GetComponent<OzCapsBanner>(); }

        void Update()
        {
            if (!banner) return;
            bool want = OzCapsHonest.HeatGuardHonest && !OzPerfOptions.Old && HeatGuardRuntime.HeldFps > 0 && !HeatGuardRuntime.TakeMode
                        && !OzSettings.TakeArg && !CaptureKit.CineActive && !OpenZ.Intro.OzIntro.Running;
            if (banner.enabled != want) banner.enabled = want;
        }
    }

    /// <summary>1.6 kit perf16_options: the one line at the top of the screen while the heat guard holds (enabled by OzCapsWatch).</summary>
    public sealed class OzCapsBanner : MonoBehaviour
    {
        /// <summary>Where the line sits (share of the screen height from the top): under the top HUD (clock, force bars, flag bar).</summary>
        public const float TopShare = 0.112f;
        GUIStyle style; int styleH; Texture2D plate;
        readonly GUIContent content = new GUIContent();

        void OnDestroy() { if (plate) Destroy(plate); }

        void OnGUI()
        {
            if (Event.current.type != EventType.Repaint) return;
            int h = Screen.height;
            if (style == null || styleH != h)
            {
                if (!plate) { plate = new Texture2D(1, 1, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave }; plate.SetPixel(0, 0, new Color(0.05f, 0.06f, 0.05f, 0.78f)); plate.Apply(); }
                style = new GUIStyle { fontSize = Mathf.Max(11, h / 64), alignment = TextAnchor.MiddleCenter, wordWrap = false };
                if (OzKit.Font) style.font = OzKit.Font;                                                    // the game's own display font
                style.normal.textColor = new Color(1f, 0.74f, 0.32f, 1f);
                style.normal.background = plate;
                style.padding = new RectOffset(16, 16, 5, 5);
                styleH = h;
            }
            int t = HeatGuardRuntime.GpuTempC;
            content.text = "HEAT GUARD \u00B7 HOLDING " + HeatGuardRuntime.HeldFps + " FPS" + (t > 0 ? " \u00B7 GRAPHICS CARD " + t + " C" : "") + " \u00B7 OPTIONS > GRAPHICS";
            Vector2 sz = style.CalcSize(content);
            float w = Mathf.Min(sz.x, Screen.width - 16f);
            GUI.Label(new Rect((Screen.width - w) * 0.5f, h * TopShare, w, sz.y), content, style);
        }
    }
}

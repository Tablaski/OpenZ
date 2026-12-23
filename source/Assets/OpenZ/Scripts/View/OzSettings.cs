using System;
using System.Collections;
using UnityEngine;

namespace OpenZ
{
                 
                                                                                                                                
                                                                                                                            
       
                                                                                                                                 
                                                                                                                                
                                                                                                                              
                                                                                                                             
                                                                                                                                
                                                                                                                            
                                                                                                                              
                                                                                                                               
                                                                                                                               
                                                                                                                            
                                                                        
                  
    public static class OzSettings
    {
        public const string FullscreenPref = "oz_fullscreen", RepairPref = "oz_settings_v2", TakeSavedPref = "oz_take_saved";
        public const string WindowWPref = "oz_window_w", WindowHPref = "oz_window_h";
                                                                                                                                     
                                                                                                                                  
                                                     
        public const string ResLabel = "RESOLUTION", ResPref = "oz_res_h";
        /// <summary>The FULLSCREEN row of OPTIONS (both menus, MAIN tab, directly over RESOLUTION).</summary>
        public const string FullLabel = "FULLSCREEN";
        public const float ResValueW = 240f;

        public static bool TakeArg { get; private set; }
        internal static bool BenchmarkLaunch { get; private set; }
        static bool booted;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Boot()
        {
            if (booted) return;
            booted = true;
            var args = Environment.GetCommandLineArgs();
            // The order of other BeforeSceneLoad callbacks is not guaranteed.
            BenchmarkLaunch = !Application.isEditor && Array.Exists(args, arg => arg.Equals(OzFpsBench.Arg, StringComparison.OrdinalIgnoreCase));
            foreach (var a in args) if (!global::OpenZ.OzRelease.IsRelease && a.Equals("-take", StringComparison.OrdinalIgnoreCase)) TakeArg = true;                                                                  
            if (!BenchmarkLaunch)
            {
                if (!TakeArg) TakeRestore("next start");
                if (!Application.isEditor && !TakeArg) RepairOnce();
                CalmDefaultOnce();
                HudScaleDefaultOnce();                                                                       // item 224: the HUD scale default is 100 %; a scale saved by an older version is dropped once
            }
            if (TakeArg) AudioDirector.SessionMusicOff = true;                                             // also when TakeFlag boots after us
            Debug.Log("[OpenZ Settings] restored: " + Describe() + (TakeArg ? " (-take session: music off for this run only, nothing written)" : ""));
            Debug.Log("[OpenZ Settings] keys: " + OzBindings.Summary());
            if (!Application.isEditor)
            {
                var go = new GameObject("OzDisplay") { hideFlags = HideFlags.HideInHierarchy };
                UnityEngine.Object.DontDestroyOnLoad(go);
                go.AddComponent<OzDisplayHost>();
            }
        }

                                                                                            
        public static string Describe()
        {
            float sc = OzText.SavedScale;
            return $"music {(AudioDirector.MusicEnabled ? "ON" : "OFF")} (oz_music {PlayerPrefs.GetInt(AudioDirector.MusicPref, 1)}), volumes music {Pct("oz_vol_music")} effects {Pct("oz_vol_effects")} voice {Pct("oz_vol_voice")}, " +
                   $"difficulty {OpenZDifficulty.Label(OpenZDifficulty.Choice)}, head start {(OpenZDifficulty.HeadStartToggle ? "ON" : "OFF")}, " +
                   $"HUD scale {Mathf.RoundToInt(sc * 100)} %{(PlayerPrefs.HasKey("oz_ui_scale") ? "" : " (default)")}, edge scroll {On("oz_edge_scroll", 1)}, health bars {On("oz_hp_always", 0)}, " +
                   $"shake {On("oz_shake", 1)}, calm screen {On("oz_reduced_motion", 0)}, weather {On("oz_weather", 1)}, team colour {(PlayerPrefs.GetInt("oz_team_blue", 0) == 1 ? "BLUE" : "RED")}, " +
                   $"fullscreen {(Fullscreen ? "ON" : "OFF")}, resolution {ResolutionWord}, keys changed {OzBindings.ChangedCount}, deformable ground {On(CraterField.Pref, 1)}, mech foot IK {On(MechWalk.Pref, 1)}, {NightShadows.Describe()}, {OzQuality.Describe()}";
        }

        static string Pct(string k) => Mathf.RoundToInt(PlayerPrefs.GetFloat(k, 1f) * 100) + " %";
        static string On(string k, int def) => PlayerPrefs.GetInt(k, def) == 1 ? "on" : "off";

                                                                                                                                      
                                                                                                                                              
        static void CalmDefaultOnce()
        {
            if (PlayerPrefs.GetInt("oz_calm_default_v1", 0) >= 1) return;
            bool was = PlayerPrefs.GetInt("oz_reduced_motion", 0) == 1;
            if (was) OzMotion.Reduced = false;
            PlayerPrefs.SetInt("oz_calm_default_v1", 1); PlayerPrefs.Save();
            Debug.Log("[OpenZ Settings] calm screen default OFF (one-time): " + (was ? "was ON -> OFF" : "already OFF"));
        }

                                                                                                                                           
                                                                                                                                         
                                                                                                                                        
                                                                                                                            
        public const string HudScalePref = "oz_hud_scale_default_v3";
        static void HudScaleDefaultOnce()
        {
            if (PlayerPrefs.GetInt(HudScalePref, 0) >= 1) return;
            string was = "none saved";
            if (PlayerPrefs.HasKey("oz_ui_scale"))
            {
                was = Mathf.RoundToInt(PlayerPrefs.GetFloat("oz_ui_scale", 1f) * 100f) + " % saved by an older version -> dropped (set it again in OPTIONS to keep it)";
                PlayerPrefs.DeleteKey("oz_ui_scale");
            }
            PlayerPrefs.SetInt(HudScalePref, 1); PlayerPrefs.Save();
            Debug.Log("[OpenZ Settings] HUD scale default 100 % (one-time): " + was);
        }

                                                                                                                                        
        static void RepairOnce()
        {
            if (PlayerPrefs.GetInt(RepairPref, 0) >= 1) return;
            var sb = new System.Text.StringBuilder();
            if (PlayerPrefs.GetInt(AudioDirector.MusicPref, 1) == 0) { PlayerPrefs.SetInt(AudioDirector.MusicPref, 1); sb.Append("music back ON (oz_music was left at 0 by a -take run); "); }
            if (OpenZDifficulty.Level != GameDifficulty.Medium) { sb.Append($"difficulty {OpenZDifficulty.Label(OpenZDifficulty.Level)} -> MEDIUM (new default); "); PlayerPrefs.SetInt(OpenZDifficulty.Key, (int)GameDifficulty.Medium); }
            if (PlayerPrefs.GetInt(OpenZDifficulty.HeadStartPref, 0) == 1) { PlayerPrefs.SetInt(OpenZDifficulty.HeadStartPref, 0); sb.Append("head start -> OFF (new default, the toggle adds the vehicles); "); }
            if (PlayerPrefs.HasKey("oz_ui_scale") && Mathf.Abs(PlayerPrefs.GetFloat("oz_ui_scale", 1f) - 1.35f) < 0.001f) { PlayerPrefs.DeleteKey("oz_ui_scale"); sb.Append("HUD scale 135 % (old default) -> the new default; "); }
            PlayerPrefs.SetInt(RepairPref, 1);
            PlayerPrefs.Save();
            Debug.Log("[OpenZ Settings] one-time repair (menu_exe_v1): " + (sb.Length > 0 ? sb.ToString().TrimEnd(' ', ';') : "nothing to change"));
        }

                                                                                                               
                                                                                                                                  
                                                                                                                                  
        public static void TakeSnapshot()
        {
            if (PlayerPrefs.HasKey(TakeSavedPref)) return;
            PlayerPrefs.SetString(TakeSavedPref, (int)OpenZDifficulty.Level + "," + (OpenZDifficulty.HeadStartToggle ? 1 : 0));
            PlayerPrefs.Save();
        }

        /// <summary>Puts the snapshot back (take quit, or the next normal start after a killed take).</summary>
        public static void TakeRestore(string when)
        {
            if (!PlayerPrefs.HasKey(TakeSavedPref)) return;
            var p = PlayerPrefs.GetString(TakeSavedPref, "").Split(',');
            int d, h;
            if (p.Length == 2 && int.TryParse(p[0], out d) && int.TryParse(p[1], out h))
            {
                PlayerPrefs.SetInt(OpenZDifficulty.Key, d); PlayerPrefs.SetInt(OpenZDifficulty.HeadStartPref, h);
                Debug.Log($"[OpenZ Settings] -take preselection undone ({when}): difficulty {OpenZDifficulty.Label(OpenZDifficulty.Choice)}, head start {(h == 1 ? "ON" : "OFF")}");
            }
            PlayerPrefs.DeleteKey(TakeSavedPref);
            PlayerPrefs.Save();
        }

        // ------------------------------------------------------------------ HUD scale steps (both menus)
        /// <summary>Index of the next preset above (dir > 0) or below (dir &lt; 0) `cur`; the saved default (109 % at 2560x1600)
        /// is not a preset, so IndexOf no longer jumps to 90 / 115 %. The steps stop at the ends: the right arrow at the largest preset keeps the
        /// largest one, the left arrow at the smallest preset keeps the smallest (the left arrow steps down: ArrowDir).</summary>
        public static int ScaleStep(float[] presets, float cur, int dir)
        {
            if (presets == null || presets.Length == 0) return 0;
            if (dir > 0) { for (int i = 0; i < presets.Length; i++) if (presets[i] > cur + 0.004f) return i; return presets.Length - 1; }
            if (dir < 0) { for (int i = presets.Length - 1; i >= 0; i--) if (presets[i] < cur - 0.004f) return i; return 0; }
            int best = 0; for (int i = 1; i < presets.Length; i++) if (Mathf.Abs(presets[i] - cur) < Mathf.Abs(presets[best] - cur)) best = i;
            return best;
        }

                                                                                                                                
                                                                                                                              
        public static int ArrowDir(OzText value, Vector2 screenPoint)
        {
            if (value == null || !value.rectTransform) return 1;
            // the text is right-aligned, so its left arrow moves when the width of the value changes: a click on the same row with the
            // pointer not moved repeats the direction of the click before it
            if (value == arrowLastValue && (screenPoint - arrowLastPoint).sqrMagnitude < 4f) return arrowLastDir;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(value.rectTransform, screenPoint, null, out var lp);
            var r = value.rectTransform.rect; float tw = Mathf.Min(value.preferredWidth, r.width);
            int dir = lp.x >= r.xMax - tw - 14f && lp.x < r.xMax - tw * 0.5f ? -1 : 1;
            arrowLastValue = value; arrowLastPoint = screenPoint; arrowLastDir = dir;
            return dir;
        }
        static OzText arrowLastValue; static Vector2 arrowLastPoint; static int arrowLastDir = 1;

        // ------------------------------------------------------------------ HUD scale default (item 10)
                                                                                                                                          
                                                                                                                                     
                                                                                                                                      
                                                                                                                                
        public static float DefaultHudScale(int w, int h)
        {
            return 1f;
        }

        // ------------------------------------------------------------------ display (item 1)
        /// <summary>Fullscreen at the display's native resolution (borderless FullScreenWindow, as PlayerSettings), default ON,
        /// remembered. Setting it saves at once and applies in the player (the editor only saves).</summary>
        public static bool Fullscreen
        {
            get => PlayerPrefs.GetInt(FullscreenPref, 1) == 1;
            set
            {
                PlayerPrefs.SetInt(FullscreenPref, value ? 1 : 0); PlayerPrefs.Save();
                if (OzDisplayHost.I) OzDisplayHost.I.Apply(value ? "options: fullscreen ON" : "options: fullscreen OFF");
                else Debug.Log($"[OpenZ Display] fullscreen {(value ? "ON" : "OFF")} saved (applied in the Windows build)");
            }
        }

        // ------------------------------------------------------------------ resolution (the RESOLUTION row of OPTIONS)
        /// <summary>The standard picture heights the row offers below the display's own, tallest first.</summary>
        static readonly int[] ResHeights = { 2160, 1800, 1600, 1440, 1200, 1080, 900, 720 };

        /// <summary>The row's values on a display nativeH pixels tall: 0 (NATIVE) first, then every standard height below the
        /// display's own. Nothing above the display, nothing below 720.</summary>
        public static int[] ResolutionSteps(int nativeH)
        {
            if (LinuxRule && linuxSteps != null && nativeH == linuxNative.y) return (int[])linuxSteps.Clone();                                                                
            var l = new System.Collections.Generic.List<int> { 0 };
            foreach (int h in ResHeights) if (h < nativeH) l.Add(h);
            return l.ToArray();
        }

        /// <summary>The picture size of a step on a display. NATIVE (0, or a height the display does not offer) is the display's
        /// own size. A lower step has the width of the display's own shape, rounded to an even number, so the picture is never
        /// stretched.</summary>
        public static Vector2Int ResolutionSize(Vector2Int native, int h)
        {
            if (LinuxRule && linuxSizes != null && native == linuxNative) return LinuxSize(h);                   // item 37: Linux, a real mode of this display (LinuxRow)
            if (h <= 0 || h >= native.y || Array.IndexOf(ResHeights, h) < 0) return native;
            return new Vector2Int((int)(((long)native.x * h + native.y) / (2L * native.y)) * 2, h);
        }

        /// <summary>The saved step as a height, 0 = NATIVE. No saved value, or one the display does not offer any more (another
        /// monitor), is NATIVE: a player who never touched the row gets the display's own resolution, as before the row.</summary>
        public static int ResolutionHeight(int nativeH)
        {
            int h = PlayerPrefs.GetInt(ResPref, 0);
            if (LinuxRule && linuxSteps != null && nativeH == linuxNative.y) return h > 0 && Array.IndexOf(linuxSteps, h) > 0 ? h : 0;   // item 37: Linux, a step of the row
            return h > 0 && h < nativeH && Array.IndexOf(ResHeights, h) >= 0 ? h : 0;
        }

        /// <summary>The picture size the saved step asks for on a display (NATIVE: the display's own size).</summary>
        public static Vector2Int ResolutionWanted(Vector2Int native) => ResolutionSize(native, ResolutionHeight(native.y));

                                                                     
        public static string ResolutionWord
        {
            get { var n = NativeResolution(); var s = ResolutionWanted(n); return s.y >= n.y ? "NATIVE" : s.x + "x" + s.y; }
        }

        static string resName; static int resNameW = -1, resNameH = -1, resNameSaved = -1;
                                                                                                                                   
                                              
        public static string ResolutionName
        {
            get
            {
                int saved = PlayerPrefs.GetInt(ResPref, 0);
                if (resName != null && Screen.width == resNameW && Screen.height == resNameH && saved == resNameSaved) return resName;   // made again only after a step or a change of the screen
                resNameW = Screen.width; resNameH = Screen.height; resNameSaved = saved;
                if (CommandLineOwnsWindow) return resName = Screen.width + " x " + Screen.height;
                var n = NativeResolution(); var s = ResolutionWanted(n);
                return resName = s.y >= n.y ? "NATIVE (" + n.x + " x " + n.y + ")" : s.x + " x " + s.y;
            }
        }

        /// <summary>The row's arrows: dir above 0 = the next lower step, dir under 0 = back towards NATIVE; the steps stop at the
        /// ends. Saved at once and applied in the player (the editor only saves). While the command line owns the window nothing
        /// changes.</summary>
        public static void StepResolution(int dir)
        {
            if (CommandLineOwnsWindow) { Debug.Log($"[OpenZ Display] resolution: the command line sets the window (-screen-* / -window-mode): left at {Screen.width}x{Screen.height}"); return; }
            if (LinuxRule && OzDisplayHost.I && OzDisplayHost.I.Switching) { Debug.Log($"[OpenZ Display] resolution: click left out, the screen is still switching to {ResolutionWord} (Linux: one step per click)"); return; }   // item 37
            var n = NativeResolution(); var steps = ResolutionSteps(n.y);
            int cur = Mathf.Max(0, Array.IndexOf(steps, ResolutionHeight(n.y))), to = Mathf.Clamp(cur + (dir < 0 ? -1 : 1), 0, steps.Length - 1);
            if (to == cur) return;
            PlayerPrefs.SetInt(ResPref, steps[to]); PlayerPrefs.Save();
            if (OzDisplayHost.I) OzDisplayHost.I.Apply("options: resolution " + ResolutionWord, true);
            else Debug.Log($"[OpenZ Display] resolution {ResolutionWord} saved (applied in the Windows build)");
        }

                                                                                                                                    
                                                                                                                                
                                                                                                                                      
                                                                                                                                
                                                                                                                                 
                                                                                                                                   
                                                                                                                                   
                                                                                                                             
                                                                                                                                   
                                                                                                                                   
                                                                                                           
        public static void ResolutionClick(int dir)
        {
            if (CommandLineOwnsWindow) { Debug.Log($"[OpenZ Display] resolution: the command line sets the window (-screen-* / -window-mode): left at {Screen.width}x{Screen.height}"); return; }
            if (LinuxRule && OzDisplayHost.I && OzDisplayHost.I.Switching) { Debug.Log($"[OpenZ Display] resolution: click left out, the screen is still switching to {ResolutionWord} (Linux: one step per click)"); return; }
            var n = NativeResolution(); var steps = ResolutionSteps(n.y);
            if (steps.Length < 2) return;
            int cur = Mathf.Max(0, Array.IndexOf(steps, ResolutionHeight(n.y)));
            int to = dir > 0 ? (cur == 0 ? steps.Length - 1 : cur - 1) : (cur + 1) % steps.Length;              // steps: NATIVE first, then smaller and smaller
            PlayerPrefs.SetInt(ResPref, steps[to]); PlayerPrefs.Save();
            string way = dir > 0 ? "one size larger" : "one size smaller";
            if (OzDisplayHost.I) OzDisplayHost.I.Apply($"options: resolution {ResolutionWord} ({way})", true);
            else Debug.Log($"[OpenZ Display] resolution {ResolutionWord} ({way}) saved (applied in the player)");
        }

                                                                                                                                   
                                                                                                                                
                                                                                                                                    
                                                                                                                                    
                                                                                                                                  
                                                                                                                                
                                                                                                                                 
                                                                                                                                  
                                                                                                                                
                                                      
        public static Vector2Int WindowFit(Vector2Int want, Vector2Int display, RectInt work, out string room)
        {
            bool useWork = work.width >= display.x * 0.6f && work.height >= display.y * 0.6f && work.width <= display.x && work.height <= display.y;
            int rw = useWork ? work.width : display.x, rh = useWork ? work.height : display.y - Mathf.Max(40, display.y / 20);
            int maxW = Mathf.Max(320, rw - Mathf.Max(16, rw / 120)), maxH = Mathf.Max(240, rh - Mathf.Max(40, rh / 27));
            room = useWork ? $"the desktop's free area {work.width}x{work.height} (display {display.x}x{display.y})" : $"the display {display.x}x{display.y} (no free area reported: a taskbar's height left out)";
            int w = Mathf.Max(1, want.x), h = Mathf.Max(1, want.y);
            float k = Mathf.Min(1f, Mathf.Min(maxW / (float)w, maxH / (float)h));
            if (k < 1f) { w = Mathf.Max(2, Mathf.FloorToInt(w * k * 0.5f) * 2); h = Mathf.Max(2, Mathf.FloorToInt(h * k * 0.5f) * 2); }
            w = Mathf.Clamp(w, Mathf.Min(960, maxW), maxW); h = Mathf.Clamp(h, Mathf.Min(540, maxH), maxH);
            return new Vector2Int(w, h);
        }

        /// <summary>1.5 issue 8: the display's work area as the engine reports it (empty when it gives none).</summary>
        public static RectInt WorkArea()
        {
            try { return Screen.mainWindowDisplayInfo.workArea; } catch (Exception) { return default; }
        }

        /// <summary>The display's own height while the game fills it with a lower RESOLUTION step, else 0 (OzDisplayHost sets it).
        /// The system draws its pointer in the display's pixels, not in the picture's: with this height the pointer keeps the
        /// size it has at NATIVE (OzKit.HardwareCursorSize).</summary>
        public static int DisplayHeight;

                                                                                                                                   
        public static bool CommandLineOwnsWindow
        {
            get
            {
                foreach (var a in Environment.GetCommandLineArgs())
                {
                    var s = a.ToLowerInvariant();
                    if (s.StartsWith("-screen-") || s == "-window-mode" || s == "-popupwindow" || s == "-monitor") return true;
                }
                return false;
            }
        }

        public static Vector2Int NativeResolution()
        {
            if (LinuxRule) { LinuxRow(); return linuxNative; }                                                                                                                                
            return ReadNative();
        }

        /// <summary>The display's size as the engine reports it now. Windows and Mac: always the display's own size (a lower step
        /// is drawn inside the desktop's mode), so the row reads it at every use, as before item 37 (it follows another monitor).</summary>
        static Vector2Int ReadNative()
        {
            try { var di = Screen.mainWindowDisplayInfo; if (di.width > 0 && di.height > 0) return new Vector2Int(di.width, di.height); } catch (Exception) { }
            var d = Display.main;
            if (d != null && d.systemWidth > 0) return new Vector2Int(d.systemWidth, d.systemHeight);
            var r = Screen.currentResolution; return new Vector2Int(Mathf.Max(640, r.width), Mathf.Max(480, r.height));
        }

                                                                                                                                   
                     
                                                                                                                                  
                                                                                                                                     
                                                                                            
                                                                                                                                   
                                                                                                                                     
                                                                                                                                      
                                                                                                                                     
                                                                                                                                   
                                                                                                                                   
                                                                                                     
                                                                                           
                                                                                                                              
                                                                                                                                    
                                                                                                                                
                                                                                                                                
                                                                                                                                  
                                                                                                                             
                                                          
                                                                                                                     
                                                                                                                 
                                                                                                                                  
                      
        public static bool LinuxRule => LinuxTest != null || Application.platform == RuntimePlatform.LinuxPlayer;
        public const string NativeWPref = "oz_native_w", NativeHPref = "oz_native_h";
        /// <summary>The editor check's stand-in for a Linux display (Editor/OzV13LinuxResolutionCheck.cs); always null in the game.</summary>
        public static LinuxDisplay LinuxTest;
        public sealed class LinuxDisplay { public Vector2Int now; public Vector2Int[] modes = new Vector2Int[0]; }
        static Vector2Int linuxNative; static int[] linuxSteps; static Vector2Int[] linuxSizes;
                                                                                                                                
        public static string LinuxRowText { get; private set; } = "";
                                                                                                        
        public static void LinuxRowForget() { linuxNative = default; linuxSteps = null; linuxSizes = null; LinuxRowText = ""; }

        static void LinuxRow()
        {
            if (linuxSteps != null) return;
            var test = LinuxTest; var now = test != null ? test.now : ReadNative();
            var modes = new System.Collections.Generic.List<Vector2Int>();
            if (test != null) modes.AddRange(test.modes);
            else try { foreach (var r in Screen.resolutions) modes.Add(new Vector2Int(r.width, r.height)); } catch (Exception) { }
            var uniq = new System.Collections.Generic.List<Vector2Int>();
            foreach (var m in modes) if (m.x > 0 && m.y > 0 && !uniq.Contains(m)) uniq.Add(m);                // one size per refresh rate
            var n = now; string from = "the display at the start";
            if (PlayerPrefs.HasKey(ResPref))
            {   // the row was used before: the engine starts on its last size again, and on Linux the screen with it
                var saved = new Vector2Int(PlayerPrefs.GetInt(NativeWPref, 0), PlayerPrefs.GetInt(NativeHPref, 0));
                if (saved.x > 0 && saved.y > 0) { if (PlayerPrefs.GetInt(ResPref, 0) > 0 && uniq.Contains(saved) && Taller(saved, n)) { n = saved; from = "saved at an earlier start"; } }
                else { var top = TallestMode(uniq, now); if (top != now) { n = top; from = "the display's tallest mode (the row was used in 1.2, which can leave the screen on a lower mode)"; } }
            }
            var sizes = new System.Collections.Generic.List<Vector2Int>();
            foreach (var m in uniq) if (m.y >= 720 && m.y < n.y && m.x <= n.x && SameShape(m, n)) sizes.Add(m);
            sizes.Sort((a, b) => a.y != b.y ? b.y.CompareTo(a.y) : b.x.CompareTo(a.x));
            for (int i = sizes.Count - 1; i > 0; i--) if (sizes[i].y == sizes[i - 1].y) sizes.RemoveAt(i);      // one size per height (the widest)
            string kind = "the display's own modes";
            if (sizes.Count == 0) { kind = "the standard steps (no mode list)"; foreach (int h in ResHeights) if (h < n.y) sizes.Add(ResolutionSize(n, h)); }   // linuxSizes is still null here: the standard formula
            linuxNative = n; linuxSizes = sizes.ToArray();
            var steps = new int[linuxSizes.Length + 1]; for (int i = 0; i < linuxSizes.Length; i++) steps[i + 1] = linuxSizes[i].y;
            linuxSteps = steps;
            PlayerPrefs.SetInt(NativeWPref, n.x); PlayerPrefs.SetInt(NativeHPref, n.y); PlayerPrefs.Save();
            var sb = new System.Text.StringBuilder(); foreach (var s in linuxSizes) sb.Append(", ").Append(s.x).Append('x').Append(s.y);
            LinuxRowText = $"NATIVE {n.x}x{n.y} ({from}){sb}; {kind}; the display listed {uniq.Count} sizes in {modes.Count} modes and reported {now.x}x{now.y}";
            Debug.Log("[OpenZ Display] Linux RESOLUTION row, built once for this session: " + LinuxRowText);
        }

        static Vector2Int LinuxSize(int h)
        {
            if (h > 0) foreach (var s in linuxSizes) if (s.y == h) return s;
            return linuxNative;
        }

                                                                                                                                         
                                                                                                                               
                                                                                                                                     
                                                                                              
        static Vector2Int TallestMode(System.Collections.Generic.List<Vector2Int> uniq, Vector2Int now)
        {
            int top = 0; foreach (var m in uniq) if (m.y > top) top = m.y;
            if (now.y >= top) return now;
            Vector2Int best = now; long bestD = long.MaxValue;
            foreach (var m in uniq)
            {
                if (m.y != top) continue;
                long d = SameShape(m, now) ? -1L : Math.Abs(m.x * 9L - m.y * 16L);
                if (d < bestD || (d == bestD && m.x > best.x)) { best = m; bestD = d; }
            }
            return best;
        }

        static bool Taller(Vector2Int a, Vector2Int b) => a.y > b.y || (a.y == b.y && a.x > b.x);
        /// <summary>The same shape within 1 % (1366x768 and 1280x720 are 16:9; 4096x2160 and 1280x1024 are not).</summary>
        static bool SameShape(Vector2Int a, Vector2Int b) => a.y > 0 && b.y > 0 && Math.Abs((long)a.x * b.y - (long)b.x * a.y) * 100L <= (long)b.x * a.y;
    }

    /// <summary>menu_exe_v1: applies the saved display mode one frame after the start (and on the Options switch), and keeps
    /// Unity's own Alt+Enter switch remembered (oz_fullscreen follows it).</summary>
    public sealed class OzDisplayHost : MonoBehaviour
    {
        public static OzDisplayHost I { get; private set; }
        bool lastFull; float ignoreUntil, nextCheck;
        float switchFrom = -1f; int switchW, switchH;
        int askW = -1, askH = -1;                                                                                                                                                                               
                                                                                                                                    
                                                                                                                                       
        public bool Switching => switchFrom >= 0f && Time.unscaledTime < switchFrom + 4f && (Time.unscaledTime < switchFrom + 0.3f || Screen.width != switchW || Screen.height != switchH);

        void Awake() { I = this; lastFull = Screen.fullScreen; Apply("start"); }                     // before the first scene: no windowed flash

        IEnumerator Start()
        {
            yield return null; yield return null;
            if (!OzSettings.CommandLineOwnsWindow && OzSettings.Fullscreen && !Screen.fullScreen) Apply("start (again: the first switch did not take)");
        }

        /// <summary>resize: the RESOLUTION row was stepped (a window then takes the step's size; fullscreen has it in any case).</summary>
        public void Apply(string why, bool resize = false)
        {
            if (OzSettings.CommandLineOwnsWindow)
            {
                Debug.Log($"[OpenZ Display] {why}: the command line sets the window (-screen-* / -window-mode): left at {Screen.width}x{Screen.height} {Screen.fullScreenMode}");
                return;
            }
            var n = OzSettings.NativeResolution(); var want = OzSettings.ResolutionWanted(n);              // NATIVE (the default): the display's own size, as before the RESOLUTION row
            if (OzSettings.Fullscreen)
            {
                if (Screen.fullScreenMode != FullScreenMode.FullScreenWindow || Screen.width != want.x || Screen.height != want.y)
                {
                    Screen.SetResolution(want.x, want.y, FullScreenMode.FullScreenWindow);                 // borderless as before: a lower step is drawn at its own size and fills the screen
                    if (OzSettings.LinuxRule) { switchFrom = Time.unscaledTime; switchW = want.x; switchH = want.y; }   // item 37: one step per click while the screen switches
                }
                OzSettings.DisplayHeight = want.y < n.y && !OzSettings.LinuxRule ? n.y : 0;                // item 37: on Linux the screen itself takes the lower mode, so its pointer is drawn in the step's pixels
            }
            else
            {
                int w = PlayerPrefs.GetInt(OzSettings.WindowWPref, Mathf.RoundToInt(n.x * 0.75f)), h = PlayerPrefs.GetInt(OzSettings.WindowHPref, Mathf.RoundToInt(n.y * 0.75f));
                if (resize) { w = want.x; h = want.y; }                                                     // the row sets the window's size; a window dragged by hand afterwards saves as before (Update)
                var fit = OzSettings.WindowFit(new Vector2Int(w, h), n, OzSettings.WorkArea(), out string room);   // 1.5 issue 8: the window with its frame and title bar fits the desktop's free area (was: at most the whole display)
                if (resize || fit.x != w || fit.y != h) Debug.Log($"[OpenZ Display] {why}: window asked {w}x{h}, {room}: window {fit.x}x{fit.y}{(fit.x < w || fit.y < h ? " (made smaller so it fits with its frame and title bar)" : "")}");
                w = fit.x; h = fit.y; askW = w; askH = h;
                if (Screen.fullScreenMode != FullScreenMode.Windowed || (resize && (Screen.width != w || Screen.height != h))) Screen.SetResolution(w, h, FullScreenMode.Windowed);
                OzSettings.DisplayHeight = 0;
            }
            ignoreUntil = Time.unscaledTime + 1.5f;
            StartCoroutine(Report(why, n));
        }

        IEnumerator Report(string why, Vector2Int n)
        {
            yield return null; yield return null;
            lastFull = Screen.fullScreen;
            Debug.Log($"[OpenZ Display] {why}: {(Screen.fullScreen ? "FULLSCREEN" : "windowed")} {Screen.width}x{Screen.height} {Screen.fullScreenMode} (native {n.x}x{n.y}, resolution {OzSettings.ResolutionWord}, oz_fullscreen {PlayerPrefs.GetInt(OzSettings.FullscreenPref, 1)}, saved)");
            if (!Screen.fullScreen && askW > 0 && (Screen.width != askW || Screen.height != askH))
                Debug.Log($"[OpenZ Display] {why}: the desktop gave the window {Screen.width}x{Screen.height}, not the {askW}x{askH} asked (its window manager or desktop scaling decides)");   // 1.5 issue 8: for a Linux player's log
        }

        int seenW, seenH;
        void Update()
        {
            if (Screen.width != seenW || Screen.height != seenH)
            {   // the screen changed size (RESOLUTION, FULLSCREEN, Alt+Enter, a dragged window): the HUD scale's default follows at once
                seenW = Screen.width; seenH = Screen.height;
                if (OpenZHud.I) OpenZHud.I.FollowScreenSize();
            }
            if (Time.unscaledTime < nextCheck) return;
            nextCheck = Time.unscaledTime + 0.5f;
            bool full = Screen.fullScreen;
            if (!full) OzSettings.DisplayHeight = 0;                                                        // a window: one pixel of the picture is one pixel of the display
            if (OzSettings.BenchmarkLaunch) { lastFull = full; return; }
            if (!full && Time.unscaledTime > ignoreUntil) { PlayerPrefs.SetInt(OzSettings.WindowWPref, Screen.width); PlayerPrefs.SetInt(OzSettings.WindowHPref, Screen.height); }
            if (full == lastFull || Time.unscaledTime < ignoreUntil) { lastFull = full; return; }
            lastFull = full;
            PlayerPrefs.SetInt(OzSettings.FullscreenPref, full ? 1 : 0); PlayerPrefs.Save();
            Debug.Log($"[OpenZ Display] Alt+Enter: {(full ? "FULLSCREEN" : "windowed")} {Screen.width}x{Screen.height}, saved (oz_fullscreen {(full ? 1 : 0)})");
        }
    }
}

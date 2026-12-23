using System;
using System.Collections.Generic;
using System.Reflection;
using OpenZ.Sim;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace OpenZ
{
    /// <summary>
    /// Pause menu, options and controls (guide 9.12, mock-up mock_pause_options): Esc (or the MENU button) pauses the game
    /// like Zod's pause (ZGame.paused: the sim clock stops; Time.timeScale 0 freezes the animations; UI runs on unscaled
    /// time) and dims the world through a post volume (saturation -55, exposure -1.2, vignette 0.4) plus a GM_950 35 %
    /// overlay. Left: the hazard-lidded pause panel with the PAUSED stencil and RESUME / OPTIONS / CONTROLS / RESTART LEVEL /
    /// QUIT TO MAIN MENU. Right: OPTIONS (game speed 25-400 % like gmm_options.cpp, music / effects / voice volumes, edge
    /// scroll, health bars, screen shake, reduced motion, UI scale) or CONTROLS (the key list). Settings persist in
    /// PlayerPrefs (oz_*). Esc does not open the menu while a production window, the rally tool or cannon placement owns
    /// it (those close first), and never over the end screen. Fixes Zod quirk 1: Esc no longer quits.
    /// </summary>
    [DefaultExecutionOrder(-44)]
    public partial class OpenZPauseMenu : MonoBehaviour                                     // 1.4: partial, the camera rows (UI/OpenZPauseMenu.CamControls.cs)
    {
        public bool IsOpen { get; private set; }
        OpenZHud hud; ZGame game; Canvas canvas; RectTransform root, pausePanel, sidePanel, optionsRoot, controlsRoot, optMainPage;
        CanvasGroup rootCg; Image dim; OzPost post; float openAt = -10f, closeAt = -10f; bool closing, wasPaused; float prevScale = 1f;
        OzText sub; HudButton bResume, bOptions, bControls, bRestart, bQuit, bReport;
        bool showControls;
        readonly List<HudButton> speedBtns = new List<HudButton>();
        public static readonly float[] Speeds = { 0.25f, 0.5f, 0.75f, 1f, 1.5f, 2f, 4f };   // rising; also the steps of the + and - keys (OzSpeedKeys)
        static readonly float[] Scales = OzText.ScalePresets;

        sealed class Slider { public RectTransform panel, track; public string title; public Image fill, thumb; public OzText value; public string key, bus; public float v, w; public Action<float> apply; }
        readonly List<Slider> sliders = new List<Slider>(); Slider dragging;
        sealed class Toggle { public HudButton row; public Image knob, track; public OzText state, value; public Func<bool> get; public Action<bool> set; public bool scale, chatter, robots; public string label; public int tab; }
        readonly List<Toggle> toggles = new List<Toggle>();
        int optTab; readonly List<HudButton> optTabBtns = new List<HudButton>();                             // options tabs (OzSettingTips.TabNames)

                                                                                                             
        public HudButton ProofReportButton => bReport;

        public void Build(OpenZHud h)
        {
            hud = h; game = h.game;
            var go = new GameObject("OpenZ_Pause", typeof(RectTransform)) { layer = 5 };
            go.transform.SetParent(h.transform, false);
            canvas = go.AddComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = h.sortingOrder + 5;
            var cs = go.AddComponent<CanvasScaler>(); cs.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            cs.referenceResolution = new Vector2(1920, 1080); cs.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight; cs.matchWidthOrHeight = 1f;
            root = Hud.Node("Root", go.transform); root.Fill();
            rootCg = root.gameObject.AddComponent<CanvasGroup>(); rootCg.blocksRaycasts = false;
            h.AddModalBlocker(root);
            var vig = Hud.Kit(root, "Vignette", "Backdrops/bd_vignette", new OzRect(0, 0, 10, 10), null, Image.Type.Simple); vig.rectTransform.Fill(-100, 0, -100, 0); vig.enabled = OzKit.Available;
            dim = Hud.Img(root, "Dim", OzUi.A(OzUi.GM950, 0.35f)); dim.rectTransform.Fill();
            float cx = OzLayout.RefW * 0.5f;

            // ---- pause panel
            pausePanel = Hud.Node("PausePanel", root).Place(new OzRect(OzAnchor.TC, cx + OzLayout.PauseDX, OzLayout.PauseY, OzLayout.PauseW, OzLayout.PauseH));
            if (OzKit.Available) Hud.Shadow(pausePanel, "Panels/pause_panel_mask");
            var pp = Hud.Kit(pausePanel, "Plate", "Panels/pause_panel", new OzRect(0, 0, OzLayout.PauseW, OzLayout.PauseH), null);
            if (!OzKit.Available) pp.color = HudStyle.Slate;
            var ms = OzKit.GetSprite("Wordmarks/mask_paused");
            if (ms != null)
            {
                float k = OzLayout.PauseWordCap / 118f;                                                      // the stencil mask is cap 118 u at native size
                Hud.Kit(pausePanel, "Paused", "Wordmarks/mask_paused", new OzRect(OzLayout.PauseWordX, OzLayout.PauseWordY, ms.rect.width * 0.5f * k, ms.rect.height * 0.5f * k), OzUi.Ink, Image.Type.Simple);
            }
            else Hud.Label(pausePanel, "Paused", "PAUSED", 77, OzUi.Ink, -0.02f).At(OzLayout.PauseWordX, OzLayout.PauseWordY + 2);
            sub = Hud.Label(pausePanel, "Sub", "", 11, OzUi.Muted, 0.2f, OzStyle.Plain).At(OzLayout.PauseSubX, OzLayout.PauseSubY, OzH.L, false, 400);
            int bi = 0;
            HudButton Big(string label, HudButtonStyle st, Action act)
            {
                var b = HudButton.Make(pausePanel, "Btn" + label, label, new Vector2(OzLayout.PauseBtnW, OzLayout.PauseBtnH), HudButtonKind.Large, 16, 0.14f, st, true, OzH.L);
                b.Rt.Place(new OzRect(OzLayout.PauseBtnX, OzLayout.PauseBtnY0 + OzLayout.PauseBtnStep * bi++, OzLayout.PauseBtnW, OzLayout.PauseBtnH));
                b.Priority = 100; b.OnClick = c => act(); return b;
            }
            bResume = Big("RESUME", HudButtonStyle.Primary, Close);
            Hud.Keycap(bResume.Content, "Esc", "ESC", OzLayout.PauseBtnW - 10, (OzLayout.PauseBtnH - 14) * 0.5f);
            bOptions = Big("OPTIONS", HudButtonStyle.Normal, () => { if (showControls) OzSfx.Ui("ui_tab_switch"); showControls = false; });                   
            bControls = Big("CONTROLS", HudButtonStyle.Normal, () => { if (!showControls) OzSfx.Ui("ui_tab_switch"); showControls = true; });
                                                                                                              
            bRestart = Big("RESTART LEVEL", HudButtonStyle.Normal, () => OzConfirm.Ask("RESTART THE LEVEL?", "THE MATCH STARTS OVER FROM THE BEGINNING.", () => OzScenes.Restart(), id => OzSfx.Ui(id), canvas.sortingOrder + 10));
            bQuit = Big("QUIT TO MAIN MENU", HudButtonStyle.Danger, () => OzConfirm.Ask("QUIT TO THE MAIN MENU?", "THIS MATCH ENDS HERE AND ITS PROGRESS IS LOST.", () => { OzSfx.Ui("ui_back"); OzScenes.MainMenu(); }, id => OzSfx.Ui(id), canvas.sortingOrder + 10));
                                                                                                                                         
            // system browser (OzFeedback, Application.OpenURL); the game stays paused, nothing else changes. The HUD plays ui_click.
            bReport = HudButton.Make(pausePanel, "BtnReportBug", "REPORT A BUG  ↗", new Vector2(OzLayout.PauseBtnW, 36f), HudButtonKind.Small, 11, 0.16f);
            bReport.Rt.Place(new OzRect(OzLayout.PauseBtnX, OzLayout.PauseBtnY0 + OzLayout.PauseBtnStep * bi + 4f, OzLayout.PauseBtnW, 36f));
            bReport.Priority = 100; bReport.OnClick = c => OzFeedback.Open("pause menu");
            Hud.Label(pausePanel, "Foot", "GAME TIME IS FROZEN WHILE PAUSED", 9, OzUi.Dim, 0.2f, OzStyle.Plain).At(OzLayout.PauseBtnX, OzLayout.PauseFootY);

            // ---- side panel: options / controls
            sidePanel = Hud.Node("SidePanel", root).Place(new OzRect(OzAnchor.TC, cx + OzLayout.OptionsDX, OzLayout.PauseY, OzLayout.PauseW, OzLayout.PauseH));
            if (OzKit.Available) Hud.Shadow(sidePanel, "Panels/panel_lg_mask");
            var op = Hud.Kit(sidePanel, "Plate", "Panels/options_panel", new OzRect(0, 0, OzLayout.PauseW, OzLayout.PauseH), null);
            if (!OzKit.Available) op.color = HudStyle.Slate;
            optionsRoot = Hud.Node("Options", sidePanel); optionsRoot.Fill();
            controlsRoot = Hud.Node("Controls", sidePanel); controlsRoot.Fill();
            BuildOptions();
            BuildControls();
            go.SetActive(false);
            ApplySaved();
        }

        // ------------------------------------------------------------------ options (guide 9.12)
        void BuildOptions()
        {
            var p = optionsRoot; float x = OzLayout.OptX, w = OzLayout.PauseW - 2 * OzLayout.OptX;
            Hud.Label(p, "Title", "OPTIONS", 16, OzUi.Ink, 0.16f).At(x, 15);
            var mp = optMainPage = Hud.Node("GameSpeed", p);
            Hud.Label(mp, "SpeedLabel", "GAME SPEED", 10, OzUi.Muted, 0.18f, OzStyle.Plain).At(0, 3);
            float sw = w / Speeds.Length;
            for (int i = 0; i < Speeds.Length; i++)
            {
                float sp = Speeds[i];
                var b = HudButton.Make(mp, "Speed" + i, Mathf.RoundToInt(sp * 100) + "%", new Vector2(sw - 4, OzLayout.OptSpeedH), HudButtonKind.Small, OzLayout.OptRowText, 0.04f);
                b.Rt.Place(new OzRect(i * sw, 22, sw - 4, OzLayout.OptSpeedH));
                b.Priority = 100; b.OnClick = c => { game.gameSpeed = sp; PlayerPrefs.SetFloat("oz_speed", sp); };
                speedBtns.Add(b);
            }
                                                                                                                                               
            AddSlider(p, 0, 0, "MUSIC", "oz_vol_music", "Music", v => OzAudio.Set("Music", v), OzSettingTips.Music);
            AddSlider(p, 0, 1, "EFFECTS · BATTLE", "oz_vol_effects", "SFX", v => OzAudio.Set("SFX", v), OzSettingTips.EffectsTip);   // 1.6 kit audio16_ui_volume: its tip no longer names the interface sounds (they were never on EFFECTS)
            AddSlider(p, 1, 0, "ANNOUNCER", "oz_vol_voice", "Announcer", v => OzAudio.Set("Announcer", v), OzSettingTips.Announcer);
            AddSlider(p, 1, 1, "ROBOT VOICES", "oz_vol_robots", "Robots", v => OzAudio.Set("Robots", v), OzSettingTips.Robots);
            if (OzUiVolume.On) AddSlider(p, 2, 0, OzUiVolume.Label, OzUiVolume.Pref, OzUiVolume.Bus, v => OzAudio.Set(OzUiVolume.Bus, v), OzUiVolume.Tip);   // 1.6 kit audio16_ui_volume (GitHub issue 14): INTERFACE, oz_vol_ui, default 100 %, live
            AddToggle(p, 0, "EDGE SCROLL", () => PlayerPrefs.GetInt("oz_edge_scroll", 1) == 1, v => { PlayerPrefs.SetInt("oz_edge_scroll", v ? 1 : 0); ApplyEdgeScroll(); });
            AddToggle(p, 1, "HEALTH BARS ON EVERY DAMAGED UNIT", () => OpenZUnitOverlay.AlwaysBars, v => OpenZUnitOverlay.AlwaysBars = v);
            AddToggle(p, 2, "CAMERA SHAKE ON EXPLOSIONS", () => PlayerPrefs.GetInt("oz_shake", 1) == 1, v => PlayerPrefs.SetInt("oz_shake", v ? 1 : 0));
            AddToggle(p, 3, OzSettingTips.CalmLabel, () => OzMotion.Reduced, v => OzMotion.Reduced = v);                                             
            AddToggle(p, 4, "HUD SCALE", null, null, true);
            AddToggle(p, 5, "ANNOUNCER CHATTER", null, null, true, true);                                                                     
            AddToggle(p, 6, OzSettingTips.RobotChatterLabel, null, null, true, true, true);           // task_audio_settings_split: robot chatter Full / Less / Minimal (oz_robot_chatter)
            AddToggle(p, 7, OzNightRain.Label, () => OzWeather.Enabled, v => OzWeather.Enabled = v);   // NIGHT & RAIN (oz_weather, default on; off = always day, no rain: OzNightRain.cs)
            AddToggle(p, 8, "HIT FLASH ON DAMAGED UNITS", () => OpenZDamageStates.HitFlash, v => OpenZDamageStates.HitFlash = v);   // bundle_main_G ZF1 (oz_hit_flash, default OFF since task_flyby_fixes)
            AddToggle(p, 9, "MOTION BLUR · FAST DEBRIS AND SHELLS", () => UnitLookMotionGate.MotionBlurOn, v => UnitLookMotionGate.MotionBlurOn = v);   // task_mblur_sniper_rebuild (a): the motion blur option, default ON
            AddToggle(p, 10, OzSettingTips.PathV3Label, () => OzSettingTips.PathV3, v => OzSettingTips.PathV3 = v);   // task_pathing_v3_import: oz_path_v3, EXPERIMENTAL, default OFF (from the next match)
            AddToggle(p, toggles.Count, OzOvertake.Label, () => OzOvertake.On, v => OzOvertake.On = v);     // DV105 FAST UNITS PASS SLOW ONES: oz_overtake, default OFF, from the next match (OzOvertake.cs)
            AddToggle(p, 11, OzSettingTips.MinimalLabel, () => OzSettingTips.MinimalUi, v => OzSettingTips.MinimalUi = v);   // task_minimal_ui: oz_minimal_ui, default OFF, live (the HUD fades)
            CamControlRows(p);                                                                           // 1.4: MIDDLE MOUSE (was FREE CAMERA, its saved switch carries over), SCROLL SPEED, RIGHT-DRAG SCROLL (UI/OpenZPauseMenu.CamControls.cs)
            AddToggle(p, toggles.Count, NightShadows.Label, null, null, true);                       // task_night_light_shadows: OFF / SEARCHLIGHTS / NEARBY LIGHTS (oz_night_shadows, live)
            { var ns = toggles[toggles.Count - 1]; ns.row.OnClick = c => { NightShadows.Step(c.right || c.shift ? -1 : Arrow(ns)); OzSfx.Ui("ui_tab_switch"); }; ns.row.OnRightClick = c => NightShadows.Step(-1); }
            AddToggle(p, toggles.Count, CraterField.Label, () => CraterField.Enabled, v => CraterField.Enabled = v);                                                                                                       
            AddToggle(p, toggles.Count, OzQuality.Label, null, null, true);                          // task_performance_pass: HIGH / MEDIUM / LOW (oz_gfx_quality, live)
            { var gq = toggles[toggles.Count - 1]; gq.row.OnClick = c => { OzQuality.Step(c.right || c.shift ? -1 : Arrow(gq)); OzSfx.Ui("ui_tab_switch"); }; gq.row.OnRightClick = c => OzQuality.Step(-1); }
            AddToggle(p, toggles.Count, OzFpsCap.Label, null, null, true);                                  // FRAME RATE LIMIT: 30 / 40 / 60 / UNLIMITED (VSYNC) (oz_fps_cap, default 60, saved and applied at once; 1.3 item 5)
            { var fc = toggles[toggles.Count - 1]; fc.value.At(OzLayout.PauseW - 2 * OzLayout.OptX - 16, OzLayout.OptToggleH * 0.5f, OzH.R, true, OzSettings.ResValueW); fc.row.OnClick = c => { OzFpsCap.Step(c.right || c.shift ? -1 : Arrow(fc)); OzSfx.Ui("ui_tab_switch"); }; fc.row.OnRightClick = c => OzFpsCap.Step(-1); }   // 1.3 item 5: the wide value box, as RESOLUTION
            AddToggle(p, toggles.Count, OzQuality.FpsLabel, null, null, true);                              // task_performance_pass: oz_fps_counter, default OFF, live; 1.3 item 25: OFF / ON / DETAILED
            { var fp = toggles[toggles.Count - 1]; fp.row.OnClick = c => { OzQuality.FpsStep(c.right || c.shift ? -1 : Arrow(fp)); OzSfx.Ui("ui_tab_switch"); }; fp.row.OnRightClick = c => OzQuality.FpsStep(-1); }
            AddToggle(p, toggles.Count, OzSmoothFrames.Label, () => OzSmoothFrames.On, v => OzSmoothFrames.On = v);   // v1.3 item 25: oz_smooth_frames, default OFF, live (View/OzWeakPcOptions.cs)
            AddToggle(p, toggles.Count, OzSunSteps.Label, null, null, true);                               // v1.3 item 25: SUN SHADOW STEPS 4 (default) / 2 (oz_sun_steps, live)
            { var ss = toggles[toggles.Count - 1]; ss.row.OnClick = c => { OzSunSteps.Step(c.right || c.shift ? -1 : Arrow(ss)); OzSfx.Ui("ui_tab_switch"); }; ss.row.OnRightClick = c => OzSunSteps.Step(-1); }
            AddToggle(p, toggles.Count, OzDesertStyle.Label, null, null, true);
            {
                var art=toggles[toggles.Count-1];
                art.row.OnClick=c=>{ OzDesertStyle.Step(1); OzSfx.Ui("ui_tab_switch"); };
                art.row.OnRightClick=c=>OzDesertStyle.Step(-1);
            }
            AddToggle(p, toggles.Count, OzRobotStyle.Label, null, null, true);
            {
                var art=toggles[toggles.Count-1];
                art.row.OnClick=c=>{ OzRobotStyle.Step(1); OzSfx.Ui("ui_tab_switch"); };
                art.row.OnRightClick=c=>OzRobotStyle.Step(-1);
            }
            AddToggle(p, toggles.Count, OzEndingDebris.Label, null, null, true);                           // v1.3 item 25: ENDING DEBRIS FULL (default) / LIGHT (oz_ending_debris, live)
            { var ed = toggles[toggles.Count - 1]; ed.row.OnClick = c => { OzEndingDebris.Step(c.right || c.shift ? -1 : Arrow(ed)); OzSfx.Ui("ui_tab_switch"); }; ed.row.OnRightClick = c => OzEndingDebris.Step(-1); }
            if (OzCapsHonest.HeatShown) AddToggle(p, toggles.Count, OzCapsHonest.HeatLabel, () => OzCapsHonest.HeatGuardOn, v => OzCapsHonest.HeatGuardOn = v);   // 1.6 kit perf16_options: HEAT GUARD 30 FPS (oz_heat_guard, default ON, saved, live)
            if (OzPerfOptions.AaShown)
            {   // 1.6 kit perf16_options: ANTI-ALIASING FULL (default) / SMAA ONLY / MSAA ONLY (oz_anti_aliasing, live)
                AddToggle(p, toggles.Count, OzPerfOptions.AaLabel, null, null, true);
                var ozAa = toggles[toggles.Count - 1]; ozAa.row.OnClick = c => { OzPerfOptions.StepAa(c.right || c.shift ? -1 : Arrow(ozAa)); OzSfx.Ui("ui_tab_switch"); }; ozAa.row.OnRightClick = c => OzPerfOptions.StepAa(-1);
            }
            if (OzPerfOptions.MistShown)
            {   // 1.6 kit perf16_options: MIST DETAIL FULL (default) / LIGHT (oz_mist_detail, live)
                AddToggle(p, toggles.Count, OzPerfOptions.MistLabel, null, null, true);
                var ozMd = toggles[toggles.Count - 1]; ozMd.row.OnClick = c => { OzPerfOptions.StepMist(c.right || c.shift ? -1 : Arrow(ozMd)); OzSfx.Ui("ui_tab_switch"); }; ozMd.row.OnRightClick = c => OzPerfOptions.StepMist(-1);
            }
            if (OzGfxApi.Available)
            {   // v1.3 item 25: GRAPHICS API DX12 (default) / DX11 (oz_gfx_api, from the next start, Windows only)
                AddToggle(p, toggles.Count, OzGfxApi.Label, null, null, true);
                var ga = toggles[toggles.Count - 1]; ga.row.OnClick = c => { OzGfxApi.Step(c.right || c.shift ? -1 : Arrow(ga)); OzSfx.Ui("ui_tab_switch"); }; ga.row.OnRightClick = c => OzGfxApi.Step(-1);
            }
            AddToggle(p, toggles.Count, OzTouch.Label, null, null, true);                                   // touch and gamepad: AUTO / TOUCH ON / OFF (oz_touch, live; OzTouch.cs)
            { var tg = toggles[toggles.Count - 1]; tg.row.OnClick = c => { OzTouch.StepMode(c.right || c.shift ? -1 : Arrow(tg)); OzSfx.Ui("ui_tab_switch"); }; tg.row.OnRightClick = c => OzTouch.StepMode(-1); }
            AddToggle(p, toggles.Count, OzTrackpadScroll.Label, null, null, true);                          // TRACKPAD SCROLL: ZOOM (default) / MOVE MAP, oz_trackpad_scroll, live (OzTrackpadScroll.cs)
            { var tp = toggles[toggles.Count - 1]; tp.row.OnClick = c => { OzTrackpadScroll.Step(c.right || c.shift ? -1 : Arrow(tp)); OzSfx.Ui("ui_tab_switch"); }; tp.row.OnRightClick = c => OzTrackpadScroll.Step(-1); }
            AddToggle(p, toggles.Count, MechWalk.Label, () => MechWalk.On, v => MechWalk.On = v);           // prebuilt_mech_foot_ik_toggle: oz_mech_foot_ik, default ON, live (the next frame)
            AddToggle(p, toggles.Count, OzOverlapOption.Label, null, null, true);                          // FRIENDLY UNITS OVERLAP: NO (default) / YES, oz_overlap, live (OzOverlapOption.cs); the cycle form of this menu
            { var ov = toggles[toggles.Count - 1]; ov.row.OnClick = c => { OzOverlapOption.Step(c.right || c.shift ? -1 : Arrow(ov)); OzSfx.Ui("ui_tab_switch"); }; ov.row.OnRightClick = c => OzOverlapOption.Step(-1); }
            AddToggle(p, toggles.Count, OzVehicleSizeOption.Label, null, null, true);                      // VEHICLE SIZE: 60 to 100 %, oz_vehicle_size, default 90 %, live (OzVehicleSizeOption.cs)
            { var vs = toggles[toggles.Count - 1]; vs.row.OnClick = c => { OzVehicleSizeOption.Step(c.right || c.shift ? -1 : Arrow(vs)); OzSfx.Ui("ui_tab_switch"); }; vs.row.OnRightClick = c => OzVehicleSizeOption.Step(-1); }
            AddToggle(p, toggles.Count, OzRobotSizeOption.Label, null, null, true);                        // 1.5 R3.25 ROBOT SIZE: 60 to 100 %, oz_robot_size, default 100 %, live (UI/OzRobotSizeOption.cs); GAME, under VEHICLE SIZE (OzSettingTips)
            AddToggle(p, toggles.Count, OzFlagSizeOption.Label, null, null, true);
            { var rz = toggles.Find(t => t.label == OzRobotSizeOption.Label); rz.row.OnClick = c => { OzRobotSizeOption.Step(c.right || c.shift ? -1 : Arrow(rz)); OzSfx.Ui("ui_tab_switch"); }; rz.row.OnRightClick = c => OzRobotSizeOption.Step(-1); }
            { var fz = toggles.Find(t => t.label == OzFlagSizeOption.Label); fz.row.OnClick = c => { OzFlagSizeOption.Step(c.right || c.shift ? -1 : Arrow(fz)); OzSfx.Ui("ui_tab_switch"); }; fz.row.OnRightClick = c => OzFlagSizeOption.Step(-1); }
            AddToggle(p, toggles.Count, OzRangeRingsOption.Label, null, null, true);                       // 1.4 RANGE RINGS ON SELECTED UNITS: FADE (default) / ALWAYS, oz_range_rings, live (UI/OzRangeRingsOption.cs); GAME, under HEALTH BARS (OzSettingTips)
            { var rg = toggles[toggles.Count - 1]; rg.row.OnClick = c => { OzRangeRingsOption.Step(c.right || c.shift ? -1 : Arrow(rg)); OzSfx.Ui("ui_tab_switch"); }; rg.row.OnRightClick = c => OzRangeRingsOption.Step(-1); }
            AddToggle(p, toggles.Count, OzGroupedRangeOption.Label, () => OzGroupedRangeOption.On, v => OzGroupedRangeOption.On = v);   // 1.6 kit ui16_grouped_range: GROUPED RANGE, oz_grouped_range, default ON, live (UI/OzGroupedRangeOption.cs); GAME, under RANGE RINGS (OzSettingTips)
            if (OzTerritoryBorders.RowShown)
            {   // 1.6 kit borders16_territory: TERRITORY BORDERS NONE (default) / DOTTED LINES / STROKE (oz_territory_borders, live; View/OzTerritoryBorders.cs)
                AddToggle(p, toggles.Count, OzTerritoryBorders.Label, null, null, true);
                var ozTb = toggles[toggles.Count - 1]; ozTb.row.OnClick = c => { OzTerritoryBorders.Step(c.right || c.shift ? -1 : Arrow(ozTb)); OzSfx.Ui("ui_tab_switch"); }; ozTb.row.OnRightClick = c => OzTerritoryBorders.Step(-1);
            }
            AddToggle(p, toggles.Count, OzTacticalPause.Label, () => OzTacticalPause.On, v => OzTacticalPause.On = v);   // 1.5 TACTICAL PAUSE: oz_tactical_pause, default OFF, live (View/OzTacticalPause.cs); GAME, last row (OzSettingTips)
            AddToggle(p, toggles.Count, OzHudLayout.Label, null, null, true);                               // ARRANGE INTERFACE: this menu closes, then the panels can be dragged (OpenZHud.Arrange.cs)
            { var ar = toggles[toggles.Count - 1]; ar.row.Tooltip = OzHudLayout.Tip; ar.row.OnClick = c => { Close(); hud.RequestArrange(); }; ar.row.OnRightClick = null; }
            AddToggle(p, toggles.Count, OzSettings.FullLabel, () => OzSettings.Fullscreen, v => OzSettings.Fullscreen = v);   // FULLSCREEN, directly over RESOLUTION as in the main menu (oz_fullscreen, saved and applied at once)
            AddToggle(p, toggles.Count, OzSettings.ResLabel, null, null, true);                             // RESOLUTION: NATIVE (default) and the lower steps of this display (oz_res_h, OzSettings), saved and applied at once
            { var rs = toggles[toggles.Count - 1]; rs.value.At(OzLayout.PauseW - 2 * OzLayout.OptX - 16, OzLayout.OptToggleH * 0.5f, OzH.R, true, OzSettings.ResValueW); rs.row.OnClick = c => { OzSettings.ResolutionClick(c.right || c.shift ? -1 : 1); OzSfx.Ui("ui_tab_switch"); }; rs.row.OnRightClick = c => OzSettings.ResolutionClick(-1); }   // 1.5 issue 8: the mouse button sets the way (left: one size larger; right or Shift: one smaller), never the place of the click
            AddToggle(p, toggles.Count, OzStrikeGroups.Label, () => OzStrikeGroups.On, v => OzStrikeGroups.On = v);   // DV107 enemy strike groups: oz_strike_groups, default ON, live (ADVANCED tab, first row; OzStrikeGroups.cs)
            AddToggle(p, toggles.Count, OzLavaOption.Label, () => OzLavaOption.On, v => OzLavaOption.On = v);   // DV152 level 7 lava: oz_lava_burns, default ON, read at the next level start (OzLavaOption.cs)
            AddToggle(p, toggles.Count, OzHighGroundOption.Label, () => OzHighGroundOption.On, v => OzHighGroundOption.On = v);   // DV162 high ground shoots farther: oz_high_ground, default ON, read at the next level start (OzHighGroundOption.cs)
            if (OzFogOfWarOption.InOptions)                                                                                                                                                                                         
            {
            AddToggle(p, toggles.Count, OzFogOfWarOption.Label, () => OzFogOfWarOption.On, v => OzFogOfWarOption.On = v);   // 1.4 FOG OF WAR: oz_fog_of_war, default OFF, read at the next level start, view only (UI/OzFogOfWarOption.cs, View/OzFogOfWar.cs)
            AddToggle(p, toggles.Count, OzFogLookOption.Label, null, null, true);                          // 1.4 FOG LOOK: oz_fog_look CLOUD SEA (default) / CLOUD BANKS / MIST LAYERS, live (UI/OzFogLookOption.cs)
            { var fl = toggles[toggles.Count - 1]; fl.row.OnClick = c => { OzFogLookOption.Step(c.right || c.shift ? -1 : Arrow(fl)); OzSfx.Ui("ui_tab_switch"); }; fl.row.OnRightClick = c => OzFogLookOption.Step(-1); }
            }
            if (OzShuttleStart.InOptions)                                                                      // K347: the SHUTTLE switch is the battlefield screen's box now (UI/OpenZMainMenu.ShuttleStart.cs): the old OPTIONS row below is not built
            AddToggle(p, toggles.Count, OzShuttleOption.Label, () => OzShuttleOption.On, v => OzShuttleOption.On = v);   // DV118 the level 16 shuttle: oz_shuttle, default ON, read at the next level start (OzShuttleOption.cs)
            AddToggle(p, toggles.Count, OzShuttleOrdersOption.Label, null, null, true);                    // K256g SHUTTLE ORDERS: LANDABLE SPOTS ONLY (default) / ANYWHERE, oz_shuttle_orders, live (OzShuttleOrdersOption.cs); ADVANCED, under SHUTTLE
            { var so = toggles[toggles.Count - 1]; so.value.At(OzLayout.PauseW - 2 * OzLayout.OptX - 16, OzLayout.OptToggleH * 0.5f, OzH.R, true, OzSettings.ResValueW); so.row.OnClick = c => { OzShuttleOrdersOption.Step(c.right || c.shift ? -1 : Arrow(so)); OzSfx.Ui("ui_tab_switch"); }; so.row.OnRightClick = c => OzShuttleOrdersOption.Step(-1); }
            AddToggle(p, toggles.Count, OzLensEdges.Label, () => OzLensEdges.On, v => OzLensEdges.On = v);                                                                                                                                                                    
            AddToggle(p, toggles.Count, OzMassLod.Label, () => OzMassLod.On, v => OzMassLod.On = v);                                                                                                                                        
                                                                                                                                                              
            AddToggle(p, toggles.Count, OzLightRows.LightestLabel, () => OzLightRows.Lightest, v => OzLightRows.Lightest = v);   // a helper: no saved value of its own
            AddToggle(p, toggles.Count, OzLightRows.ShadowsLabel, () => OzLightRows.ShadowsOn, v => OzLightRows.ShadowsOn = v);   // oz_lite_shadows, default ON
            AddToggle(p, toggles.Count, OzLightRows.AoLabel, () => OzLightRows.AoOn, v => OzLightRows.AoOn = v);             // oz_lite_ao, default ON
            AddToggle(p, toggles.Count, OzLightRows.TreesLabel, null, null, true);                                          // oz_lite_trees FULL (default) / LIGHT / LIGHTEST
            { var l40t = toggles[toggles.Count - 1]; l40t.row.OnClick = c => { OzLightRows.TreesStep(c.right || c.shift ? -1 : Arrow(l40t)); OzSfx.Ui("ui_tab_switch"); }; l40t.row.OnRightClick = c => OzLightRows.TreesStep(-1); }
            AddToggle(p, toggles.Count, OzLightRows.WrecksLabel, null, null, true);                                         // oz_lite_wrecks FULL (default) / LIGHT
            { var l40w = toggles[toggles.Count - 1]; l40w.row.OnClick = c => { OzLightRows.WrecksStep(c.right || c.shift ? -1 : Arrow(l40w)); OzSfx.Ui("ui_tab_switch"); }; l40w.row.OnRightClick = c => OzLightRows.WrecksStep(-1); }
            if (OzLowPicture.InOptions)
            {   // 1.5 issue 8: 3D PICTURE SHARP (default) / SOFT / SOFTEST, oz_lite_picture, live, LOW only (View/OzLowPicture.cs); not in the Mac player
                AddToggle(p, toggles.Count, OzLowPicture.Label, null, null, true);
                var l8p = toggles[toggles.Count - 1]; l8p.row.OnClick = c => { OzLowPicture.Step(c.right || c.shift ? -1 : Arrow(l8p)); OzSfx.Ui("ui_tab_switch"); }; l8p.row.OnRightClick = c => OzLowPicture.Step(-1);
            }
                                                                                                                                          
            foreach (var t in toggles) if (string.IsNullOrEmpty(t.row.Tooltip)) t.row.Tooltip = OzSettingTips.For(t.label);
            BuildOptTabs(p);                                                                                 // options tabs: the strip, every tab's rows from the top (no row squeezing any more)
            foreach (var t in toggles) OzSettingTips.CentreRow(t.row);                                                                                                                                                                           
            foreach (var b in speedBtns) b.Tooltip = OzSettingTips.Speed;
        }

        void AddSlider(RectTransform p, int row, int col, string label, string key, string bus, Action<float> apply, string tip = null)
        {
            // task_audio_settings_split: two columns (each half the row, OptSliderGap between them)
            int j = row * 2 + col;
            p=Hud.Node("Volume"+j,p);
            const float x=165, w=FieldW-x-62;
            var s = new Slider { panel=p, title=label, key = key, bus = bus, apply = apply, v = PlayerPrefs.GetFloat(key, 1f), w = w };
            Hud.Img(p, "Slot", OzUi.A(OzUi.GM800,.68f)).rectTransform.Fill();
            Hud.Label(p, "Label" + j, label, 11.5f, OzUi.Ink, 0.08f, OzStyle.Plain).At(14,22,OzH.L,true,x-26);
            s.value=Hud.Label(p,"Value"+j,"",11,OzUi.Amber,.04f,OzStyle.Plain).At(FieldW-12,22,OzH.R,true,41);
            s.track=Hud.Node("Track"+j,p).Place(new OzRect(x,18,w,8));
            var tr = Hud.Kit(s.track, "Bg", "Bars/bar_track", new OzRect(0, 0, w, 8), null); tr.rectTransform.Fill();
            if (!OzKit.Available) tr.color = OzUi.GM950;
            s.fill = OzKit.Available ? OzKit.FillBar(s.track, "Fill", "amber") : Hud.Img(s.track, "Fill", OzUi.Amber);
            s.fill.rectTransform.Fill(1, 1, 1, 1); s.fill.type = Image.Type.Filled; s.fill.fillMethod = Image.FillMethod.Horizontal;
            s.thumb = Hud.Kit(s.track, "Thumb", "Buttons/slider_thumb", new OzRect(0, -6, 14, 20), OzKit.Available ? (Color?)null : OzUi.Ink, Image.Type.Simple);
            var hot = HudButton.Make(p, "SliderHot" + j, null, new Vector2(w + 8, 30), HudButtonKind.Small);
            hot.Rt.Place(new OzRect(x - 4, 7, w + 8, 30)); hot.Bg.enabled = false; hot.Priority = 100; hot.Tooltip = tip;   // bundle_exe2_ui M2
            if (hot.Hatch) { Destroy(hot.Hatch.gameObject); hot.Hatch = null; }
            sliders.Add(s);
            ShowSlider(s);
        }

        void ShowSlider(Slider s)
        {
            float w = s.w > 0f ? s.w : OzLayout.PauseW - 2 * OzLayout.OptX;
            s.fill.fillAmount = s.v;
            s.thumb.rectTransform.anchoredPosition = new Vector2(w * s.v - 7f, 6f);
            s.value.Set(OzText.Tab(Mathf.RoundToInt(s.v * 100) + "%"));
        }

        void AddToggle(RectTransform p, int j, string label, Func<bool> get, Action<bool> set, bool scale = false, bool chatter = false, bool robots = false)
        {
            float x = OzLayout.OptX, w = OzLayout.PauseW - 2 * OzLayout.OptX, y = OzLayout.OptToggleY0 + OzLayout.OptToggleStep * j;
            var t = new Toggle { get = get, set = set, scale = scale, chatter = chatter, robots = robots, label = label, tab = OzSettingTips.TabOf(label) };
            t.row = HudButton.Make(p, "Toggle" + j, null, new Vector2(w, OzLayout.OptToggleH), HudButtonKind.Small);
            t.row.Rt.Place(new OzRect(x, y, w, OzLayout.OptToggleH)); t.row.Priority = 100;
            Hud.Label(t.row.Content, "Label", label, OzLayout.OptRowText, OzUi.Ink, 0.1f, OzStyle.Plain).At(16, OzLayout.OptToggleH * 0.5f, OzH.L, true, scale ? 243 : 284);
            if (scale)
            {
                t.value = Hud.Label(t.row.Content, "Value", "", OzLayout.OptRowText, OzUi.Ink2, 0.06f, OzStyle.Plain).At(w - 16, OzLayout.OptToggleH * 0.5f, OzH.R, true, 132);
                if (chatter && robots)
                {   // task_audio_settings_split: robot chatter Full / Less / Minimal (AudioDirector.RobotChatter, oz_robot_chatter)
                    t.row.Tooltip = OzSettingTips.RobotChatter;
                    t.row.OnClick = c => { AudioDirector.RobotChatter.Level = (AudioDirector.RobotChatter.Level + (c.right || c.shift || Arrow(t) < 0 ? 2 : 1)) % 3; OzSfx.Ui("ui_tab_switch"); };
                    t.row.OnRightClick = c => AudioDirector.RobotChatter.Level = (AudioDirector.RobotChatter.Level + 2) % 3;
                }
                else if (chatter)
                {
                    t.row.Tooltip = "ANNOUNCER CHATTER|Full: every Rachel line (default). Less: only important lines, longer gaps. Minimal: only critical lines (fort under attack, victory, defeat, territory).|";
                    t.row.OnClick = c => { AudioDirector.Chatter.Level = (AudioDirector.Chatter.Level + (c.right || c.shift || Arrow(t) < 0 ? 2 : 1)) % 3; OzSfx.Ui("ui_tab_switch"); };
                    t.row.OnRightClick = c => AudioDirector.Chatter.Level = (AudioDirector.Chatter.Level + 2) % 3;
                }
                else
                {
                t.row.OnClick = c => { StepScale(c.right || c.shift ? -1 : Arrow(t)); OzSfx.Ui("ui_tab_switch"); };                   
                t.row.OnRightClick = c => StepScale(-1);
                }
            }
            else
            {
                t.track = Hud.Kit(t.row.Content, "Track", "Buttons/switch_track", new OzRect(w - 16 - 48, (OzLayout.OptToggleH - 18) * 0.5f, 48, 18), null);
                if (!OzKit.Available) t.track.color = OzUi.GM950;
                t.knob = Hud.Kit(t.row.Content, "Knob", "Buttons/switch_knob", new OzRect(0, (OzLayout.OptToggleH - 14) * 0.5f, 22, 14), OzUi.Amber, Image.Type.Simple);
                t.state = Hud.Label(t.row.Content, "State", "", 9, OzUi.Amber, 0.2f, OzStyle.Plain).At(w - 16 - 48 - 8, OzLayout.OptToggleH * 0.5f, OzH.R, true, 40);
                t.row.OnClick = c => { bool v = !t.get(); t.set(v); PlayerPrefs.Save(); OzSfx.Ui(v ? "ui_toggle_on" : "ui_toggle_off"); };                                                   
            }
            toggles.Add(t);
        }

        // ------------------------------------------------------------------ options tabs (OzSettingTips.TabNames: MAIN / GAME / GRAPHICS / ADVANCED)
        public void ProofOptTab(int tab) { showControls = false; if (optTabBtns.Count > 0) ShowOptTab(Mathf.Clamp(tab, 0, optTabBtns.Count - 1)); }
        /// <summary>Pause the game and show OPTIONS on one tab (the slow-computer plate opens GRAPHICS this way).</summary>
        public void OpenOptions(int tab) { Open(); if (!IsOpen) return; showControls = false; if (optTabBtns.Count > 0) ShowOptTab(Mathf.Clamp(tab, 0, optTabBtns.Count - 1)); }
        public int ProofOptTabOpen => optTab;
        public string ProofOptTabRows
        {
            get
            {
                var sb = new System.Text.StringBuilder();
                foreach (var t in toggles) if (t.row.Rt.gameObject.activeSelf) { if (sb.Length > 0) sb.Append(" | "); sb.Append(t.label); }
                return sb.ToString();
            }
        }

        /// <summary>The step of a click on a value row: -1 on its left arrow, else +1 (OzSettings.ArrowDir).</summary>
        static int Arrow(Toggle t) { var m = Mouse.current; return m == null ? 1 : OzSettings.ArrowDir(t.value, m.position.ReadValue()); }

        void StepScale(int dir)
        {
            int i = OzSettings.ScaleStep(Scales, OzText.UiScale, dir);                                     // menu_exe_v1: the 109 % default is no preset
            OzText.UiScale = Scales[i]; PlayerPrefs.SetFloat("oz_ui_scale", Scales[i]); PlayerPrefs.Save();
            hud.ApplyUiScale();
        }

                                                                                                                          
                                                                                                                                                      
                                                                                                                                                              

        void BuildControls()
        {
            var p = controlsRoot;
            OzControlsTable.BuildCompact(p, OzLayout.PauseW, OzLayout.PauseH);                              // menu_exe_v1: measured key caps, the live bindings (read-only here)
        }

        // ------------------------------------------------------------------ open / close
        public void Open()
        {
            if (IsOpen || hud == null || (hud.EndScreen && hud.EndScreen.IsShown)) return;
            ListenForOptions(Keyboard.current);
            ResetSearch();
            IsOpen = true; closing = false; openAt = OzMotion.Now;
            wasPaused = game.paused; game.paused = true;
            prevScale = Time.timeScale; Time.timeScale = 0f;
            if (hud.Production) hud.Production.Close();
                                                                                                                                        
                                                                                                                                       
                                                                                                                                       
                                                                                                 
            if (!hidHud) { hidHud = hud.hudVisible; if (hidHud) hud.SetVisible(false); }
            post ??= new OzPost("OZ_Pause", -55f, -1.2f, 0.4f, 55);
            canvas.gameObject.SetActive(true);
            optionsRoot.gameObject.SetActiveFast(!showControls); controlsRoot.gameObject.SetActiveFast(showControls);   // bundle_exe2_ui: no 1-frame overlap
            string lvl = OzFrontier.Added(game.level) ? OzFrontier.Tag(game.level) : OzDesert.IsNew(game.level) ? OzDesert.Label(game.level) : game.level == "L01" ? "L01 · VIRGIN SOLDIERS" : game.level == "L20" ? "L20 · Z" : game.level == "L17" ? "L17 · CAR PARK" : OzCity.IsBridgeGame(game.level) ? OzCity.BridgeGameLabel : game.level == "L16" ? "L16 · JUNGLE" : game.level == "L02" ? "L02 · PSYCHOS" : OzVolcanic.Is(game.level) ? OzVolcanic.Label(game.level) : OzWinter.Is(game.level) ? OzWinter.OperationLabel : game.level;
            sub.Set(OzText.Tab($"OPERATION {lvl} · {UnitInfo.Clock(game.World.Time)}"));
            RefreshValues();                                                                             // ui_pause / ui_resume: the audio track follows game.paused
        }

        public void Close()
        {
            if (!IsOpen) return;
            ListenForOptions(null);
            ReleaseVolume();
            IsOpen = false; closing = true; closeAt = OzMotion.Now;
            PlayerPrefs.Save();                                                                              // menu_exe_v1: sliders / speed saved when the menu closes
            game.paused = wasPaused;
            Time.timeScale = prevScale > 0f ? prevScale : 1f;
        }

        void Update()
        {
            if (hud == null || game == null || game.World == null) return;
            var kb = Keyboard.current; var m = Mouse.current;
            bool esc = kb != null && kb.escapeKey.wasPressedThisFrame && !OzConfirm.Blocks && !OzUeHooks.EscTaken;   // bundle_missed_4: ESC answers the confirm first; 1.2 item 6: the Unit editor's own Esc chain (no pause menu there)
            if (OzFpsView.EscTaken) esc = false;
            if(IsOpen)OptionsInput(kb,m,ref esc);                                                     // 1.4 fps_view: Esc leaves the first-person view, never opens this menu (View/OzFpsView.cs)
            if (esc)
            {
                if (IsOpen) Close();
                else if (!(hud.EndScreen && hud.EndScreen.IsShown) && !(hud.Production && hud.Production.IsOpen) && !(hud.Rally && hud.Rally.Armed) && hud.input.Placing == null && !hud.ArrangeOwnsEsc) Open();
            }
            ApplyShake();
            if (Time.unscaledTime < audioRetryUntil && Time.unscaledTime > nextAudioRetry) { nextAudioRetry = Time.unscaledTime + 2f; OzAudio.Apply(); }   // the audio table may load after the HUD
            if (IsOpen)
            {
                float k = OzEase.OutCubic(OzMotion.T(openAt, OzMotion.Dur(OzMotion.Short)));
                rootCg.alpha = k; if (post != null) post.Weight = k;
                pausePanel.localScale = sidePanel.localScale = Vector3.one * Mathf.Lerp(0.96f, 1f, k);
                optionsRoot.gameObject.SetActiveFast(!showControls); controlsRoot.gameObject.SetActiveFast(showControls);
                if (bOptions.Selected != !showControls) { bOptions.Selected = !showControls; bOptions.Refresh(); }
                if (bControls.Selected != showControls) { bControls.Selected = showControls; bControls.Refresh(); }
                if (!OzConfirm.Blocks) DragSliders(m);
                RefreshValues();
            }
            else if (closing)
            {
                float k = OzMotion.T(closeAt, OzMotion.Dur(0.1f, true));
                rootCg.alpha = 1f - k; if (post != null) post.Weight = 1f - k;
                if (k >= 1f) { closing = false; canvas.gameObject.SetActive(false); RestoreHud(); }
            }
        }

        /// <summary>The HUD this menu hid on Open comes back (after the close fade, so it never shows under the fading panel).</summary>
        bool hidHud;
        void RestoreHud() { if (!hidHud) return; hidHud = false; if (hud && !(hud.EndScreen && hud.EndScreen.IsShown)) hud.SetVisible(true); }

        void DragSliders(Mouse m)
        {
            if (m == null) return;
            Vector2 mp = m.position.ReadValue();
            if (m.leftButton.wasPressedThisFrame && !showControls)   // the sliders are on the MAIN tab only, and never under the CONTROLS page
                foreach (var s in sliders)
                {
                    if(!s.panel.gameObject.activeInHierarchy)continue;
                RectTransformUtility.ScreenPointToLocalPointInRectangle(s.track, mp, null, out var lp);
                    var r = s.track.rect;
                    if (lp.x > r.xMin - 10 && lp.x < r.xMax + 10 && lp.y > r.yMin - 12 && lp.y < r.yMax + 12) { dragging = s; break; }
                }
            if (dragging != null)
            {
                if (!m.leftButton.isPressed) { PlayerPrefs.SetFloat(dragging.key, dragging.v); OzSoundV3.SliderPreview(dragging.bus == "Music" ? null : dragging.bus); dragging = null; return; }   // sound_v3
                RectTransformUtility.ScreenPointToLocalPointInRectangle(dragging.track, mp, null, out var lp);
                var r = dragging.track.rect;
                float v = Mathf.Clamp01((lp.x - r.xMin) / Mathf.Max(1f, r.width));
                if (!Mathf.Approximately(v, dragging.v)) { if (Mathf.FloorToInt(v * 10) != Mathf.FloorToInt(dragging.v * 10)) OzSfx.Ui("ui_slider_tick"); dragging.v = v; dragging.apply(v); ShowSlider(dragging); }
            }
        }

        int scaleShown = -1;
        void RefreshValues()
        {
            for (int i = 0; i < speedBtns.Count; i++)
            {
                bool on = Mathf.Abs(game.gameSpeed - Speeds[i]) < 0.01f;
                if (speedBtns[i].Selected != on) { speedBtns[i].Selected = on; speedBtns[i].Refresh(); }
            }
            foreach (var t in toggles)
            {
                if (t.label == OzHudLayout.Label) { t.value.Set("DRAG THE PANELS  ▶"); continue; }
                if (t.label == NightShadows.Label) { t.value.Set(OzText.Tab($"◀  {NightShadows.Name}  ▶")); continue; }   // task_night_light_shadows
                if (t.label == OzTouch.Label) { t.value.Set(OzText.Tab($"◀  {OzTouch.ModeName}  ▶")); continue; }
                if (t.label == OzTrackpadScroll.Label) { t.value.Set(OzText.Tab($"◀  {OzTrackpadScroll.Name}  ▶")); continue; }   // TRACKPAD SCROLL: ZOOM / MOVE MAP
                if (t.label == OzShuttleOrdersOption.Label) { t.value.Set(OzText.Tab($"◀  {OzShuttleOrdersOption.Name}  ▶")); continue; }   // K256g SHUTTLE ORDERS: LANDABLE SPOTS ONLY / ANYWHERE
                if (t.label == OzQuality.Label) { t.value.Set(OzText.Tab($"◀  {OzQuality.Name}  ▶")); continue; }       // task_performance_pass
                if (t.label == OzFogLookOption.Label) { t.value.Set(OzText.Tab($"◀  {OzFogLookOption.Name}  ▶")); continue; }   // 1.4 FOG LOOK
                if (t.label == OzFpsCap.Label) { t.value.Set(OzText.Tab($"◀  {OzFpsCap.Name}  ▶")); continue; }
                if (t.label == OzQuality.FpsLabel) { t.value.Set(OzText.Tab($"◀  {OzQuality.FpsName}  ▶")); continue; }   // 1.3 item 25: OFF / ON / DETAILED
                if (t.label == OzSunSteps.Label) { t.value.Set(OzText.Tab($"◀  {OzSunSteps.Name}  ▶")); continue; }   // v1.3 item 25
                if (t.label == OzDesertStyle.Label) { t.value.Set(OzText.Tab($"◀  {OzDesertStyle.Name}  ▶")); continue; }
                if (t.label == OzRobotStyle.Label) { t.value.Set(OzText.Tab($"◀  {OzRobotStyle.Name}  ▶")); continue; }
                    if (t.label == OzEndingDebris.Label) { t.value.Set(OzText.Tab($"◀  {OzEndingDebris.Name}  ▶")); continue; }
                if (t.label == OzPerfOptions.AaLabel) { t.value.Set(OzText.Tab($"◀  {OzPerfOptions.AaName}  ▶")); continue; }   // 1.6 kit perf16_options
                if (t.label == OzPerfOptions.MistLabel) { t.value.Set(OzText.Tab($"◀  {OzPerfOptions.MistName}  ▶")); continue; }
                if (t.label == OzGfxApi.Label) { t.value.Set(OzText.Tab($"◀  {OzGfxApi.Name}  ▶")); continue; }
                if (t.label == OzLightRows.TreesLabel) { t.value.Set(OzText.Tab($"◀  {OzLightRows.TreesName}  ▶")); continue; }   // 1.3 item 40
                if (t.label == OzLightRows.WrecksLabel) { t.value.Set(OzText.Tab($"◀  {OzLightRows.WrecksName}  ▶")); continue; }
                if (t.label == OzLowPicture.Label) { t.value.Set(OzText.Tab($"◀  {OzLowPicture.Name}  ▶")); continue; }   // 1.5 issue 8: 3D PICTURE
                if (t.label == OzOverlapOption.Label) { t.value.Set(OzText.Tab($"◀  {OzOverlapOption.Name}  ▶")); continue; }   // FRIENDLY UNITS OVERLAP: NO / YES
                if (t.label == OzVehicleSizeOption.Label) { t.value.Set(OzText.Tab($"◀  {OzVehicleSizeOption.Name}  ▶")); continue; }   // VEHICLE SIZE: 60 to 100 %
                if (t.label == OzRobotSizeOption.Label) { t.value.Set(OzText.Tab($"◀  {OzRobotSizeOption.Name}  ▶")); continue; }   // 1.5 R3.25 ROBOT SIZE: 60 to 100 %
                if (t.label == OzFlagSizeOption.Label) { t.value.Set(OzText.Tab($"◀  {OzFlagSizeOption.Name}  ▶")); continue; }
                if (t.label == OzRangeRingsOption.Label) { t.value.Set(OzText.Tab($"◀  {OzRangeRingsOption.Name}  ▶")); continue; }   // 1.4 RANGE RINGS: FADE / ALWAYS
                if (t.label == OzTerritoryBorders.Label) { t.value.Set(OzText.Tab($"◀  {OzTerritoryBorders.Name}  ▶")); continue; }   // 1.6 kit borders16_territory
                if (CamRowValue(t)) continue;                                                              // 1.4: MIDDLE MOUSE and SCROLL SPEED (UI/OpenZPauseMenu.CamControls.cs)
                if (t.label == OzSettings.ResLabel) { t.value.Set(OzText.Tab(OzSettings.ResolutionName)); continue; }   // 1.5 issue 8: the value alone, no arrows (the mouse button sets the way: OzSettings.ResolutionClick)
                if (t.chatter && t.robots) { t.value.Set(OzText.Tab($"◀  {AudioDirector.RobotChatter.Names[AudioDirector.RobotChatter.Level]}  ▶")); continue; }   // task_audio_settings_split
                if (t.chatter) { t.value.Set(OzText.Tab($"◀  {AudioDirector.Chatter.Names[AudioDirector.Chatter.Level]}  ▶")); continue; }
                if (t.scale)
                {
                    int pct = Mathf.RoundToInt(OzText.UiScale * 100);                                        // the string only when the scale changes
                    if (pct != scaleShown) { scaleShown = pct; t.value.Set(OzText.Tab($"◀  {pct}%  ▶")); }
                    continue;
                }
                bool on = t.get();
                t.state.Set(on ? "ON" : "OFF"); t.state.color = on ? (Color)OzUi.Amber : (Color)OzUi.Muted;
                t.knob.color = on ? (Color)OzUi.Amber : (Color)OzUi.GM500;
                t.knob.rectTransform.anchoredPosition = new Vector2(OzLayout.PauseW - 2 * OzLayout.OptX - 16 - 48 + (on ? 24 : 2), t.knob.rectTransform.anchoredPosition.y);
            }
        }

        // ------------------------------------------------------------------ settings applied at start and on change
        void ApplySaved()
        {
            foreach (var s in sliders) if (PlayerPrefs.HasKey(s.key)) s.apply(s.v);
            ApplyEdgeScroll();
            audioRetryUntil = Time.unscaledTime + 12f;
        }
        float audioRetryUntil, nextAudioRetry;

        float edgeDefault = -1f;
        void ApplyEdgeScroll()
        {
            if (!hud.rts) return;
            if (edgeDefault < 0f) edgeDefault = hud.rts.edgePx > 0 ? hud.rts.edgePx : 6f;
            hud.rts.edgePx = PlayerPrefs.GetInt("oz_edge_scroll", 1) == 1 ? edgeDefault : 0f;
        }

        static FieldInfo shakeField; static bool shakeLooked; static readonly object ZeroF = 0f;
                                                                                                                        
                                                        
        void ApplyShake()
        {
            if (PlayerPrefs.GetInt("oz_shake", 1) == 1 && !OzMotion.Reduced || !hud.rts) return;
            if (!shakeLooked) { shakeLooked = true; shakeField = typeof(RtsCamera).GetField("shake", BindingFlags.NonPublic | BindingFlags.Instance); }
            if (shakeField != null && shakeField.FieldType == typeof(float)) shakeField.SetValue(hud.rts, ZeroF);   // cached box: no garbage per frame
        }

        void OnDestroy() { ListenForOptions(null); post?.Destroy(); if (IsOpen) Time.timeScale = prevScale > 0f ? prevScale : 1f; }
    }

                                                                                                                           
                                                                                                                          
    public static class OzAudio
    {
        static FieldInfo busField; static bool looked; static UnityEngine.Object director; static Type dirType;
        static readonly Dictionary<string, float> baseDb = new Dictionary<string, float>();
        static readonly Dictionary<string, float> wanted = new Dictionary<string, float>();

        /// <summary>EFFECTS slider scale: its middle (50 %) plays the designed mix, its top is EffectsTopDb over it.</summary>
        public const float EffectsTopDb = 6.02f;
        /// <summary>Linear gain of an EFFECTS slider position: 0.5 -> 1, 1 -> 2.</summary>
        public static float EffectsLin(float v) => 2f * Mathf.Clamp01(v);

        /// <summary>Once per install: a position saved on the old scale (100 % = the designed mix) is halved, a missing one starts at 50 %.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void EnsureEffectsScale()
        {
            if (PlayerPrefs.GetInt("oz_vol_effects_scale", 1) >= 2) return;
            PlayerPrefs.SetFloat("oz_vol_effects", PlayerPrefs.HasKey("oz_vol_effects") ? 0.5f * PlayerPrefs.GetFloat("oz_vol_effects", 1f) : 0.5f);
            PlayerPrefs.SetInt("oz_vol_effects_scale", 2);
        }

        public static void Set(string bus, float v)
        {
            wanted[bus] = Mathf.Clamp01(v);
            Apply();
        }

        public static void Apply()
        {
            if (!looked)
            {
                looked = true;
                foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
                {
                    var t = asm.GetType("OpenZ.AudioDirector"); if (t == null) continue;
                    busField = t.GetField("busDb", BindingFlags.NonPublic | BindingFlags.Instance);
                    dirType = t;
                    break;
                }
            }
            if (!director && dirType != null) director = UnityEngine.Object.FindFirstObjectByType(dirType);
            if (busField != null && director && busField.GetValue(director) is Dictionary<string, float> db)
            {
                var loaded = director.GetType().GetProperty("Loaded", BindingFlags.Public | BindingFlags.Instance);
                if (loaded != null && !(bool)loaded.GetValue(director)) return;                              // bus table not read yet: retried later
                foreach (var kv in wanted)
                {
                    // task_audio_settings_split: ANNOUNCER = Rachel + Commander Zod, ROBOT VOICES = Alan's bus (both offsets on their sub-bus)
                    foreach (var bus in kv.Key == "SFX" ? new[] { "SFX", "Ambience" } : kv.Key == "Announcer" ? new[] { "Voice/Announcer", "Voice/Commander" } : kv.Key == "Robots" ? new[] { "Voice/Robots" } : new[] { kv.Key })
                    {
                        if (!baseDb.ContainsKey(bus)) baseDb[bus] = db.TryGetValue(bus, out var b0) ? b0 : 0f;
                        db[bus] = baseDb[bus] + (kv.Value <= 0.001f ? -80f : 20f * Mathf.Log10(kv.Value) + (kv.Key == "SFX" ? EffectsTopDb : 0f));
                    }
                }
                return;
            }
            if (CombatAudio.I && wanted.TryGetValue("SFX", out var fx)) CombatAudio.I.volume = 0.8f * EffectsLin(fx) / 0.85f;
        }
    }
}

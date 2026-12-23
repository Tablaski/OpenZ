using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using OpenZ.Sim;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace OpenZ
{
    /// <summary>
    /// The OpenZ front end, built entirely from code with the UI kit (UI_STYLE_GUIDE.md 9.14 main menu, 9.15 level select,
    /// 9.16 loading screen; mock-ups kit_main_menu / kit_level_select). Put this ONE component on an object of the MainMenu
    /// scene (menu OpenZ/Menu/Build Main Menu Scene does it).
    ///
    /// Main menu: the level flybys play behind the menu backdrop (muted VideoPlayer to RenderTexture; the clips alternate
    /// L02 / L17 with a 1 s cross-fade at each loop end; a slow Ken Burns pan over the still when a clip is missing), the
    /// OPENZ logo stamps in, and PLAY / OPTIONS / CONTROLS / CREDITS / QUIT. Options mirror the pause menu's panel (same
    /// PlayerPrefs keys: volumes, edge scroll, health bars, shake, reduced motion, HUD scale) with the CPU difficulty in
    /// place of the in-match game speed. Credits show Resources/OpenZ/Menu/credits (a copy of CREDITS.md).
    ///
    /// Level select: two cards (LEVEL 2 DESERT, LEVEL 17 CAR PARK) whose preview video plays while hovered / focused,
    /// facts and a minimap inset read from the level's own Zod map, and the deploy bar: CPU [NORMAL | EASY]
    /// (OpenZDifficulty, PlayerPrefs oz_difficulty), HEAD START (PlayerPrefs oz_headstart, L02 only, read by ZGame) and
    /// DEPLOY, which shows the loading screen and loads the level scene. Keyboard: arrows / WASD, Enter, Esc, C, H.
    ///
    /// Input is polled like the HUD (new Input System, no EventSystem needed); buttons are the kit's HudButtons. Level scenes
    /// never depend on this component: they still start directly in the editor.
    /// </summary>
    [DefaultExecutionOrder(-40)]
    public partial class OpenZMainMenu : MonoBehaviour                                                     // menu_exe_v1: + OpenZMainMenu.MenuExe.cs
    {
        public const string PrefLevel = "oz_menu_level", PrefOpenSelect = "oz_menu_open_select", PrefHeadStart = "oz_headstart";

        [Tooltip("Main menu background: alternate the approved general films at each loop end (else loop a general film)")]
        public bool alternateFlybys = true;
                                                                                                                                   
        // hard cut (loop end and level select). The cut is taken this long before the clip ends, so the next clip's first frame
        // is decoded and the old clip never stops on screen (the 1 s / 0.6 s cross-fade fields are gone).
        const float LoopCutLead = 0.35f, HardCut = 0.01f;
        /// <summary>task_flyby_fixes: soft cinematic vignette over the flyby videos (UI overlay, not baked into the clips).</summary>
        [Tooltip("Soft vignette over the main-menu flyby videos (0 = off)")] public float flybyVignette = 0.34f;
        RawImage flybyVig; public static int HardCuts { get; private set; }
        [Tooltip("How long a still (no video) holds before the main menu moves on to the other level")] public float stillHold = 18f;
        [Tooltip("Minimum time the loading screen stays up")] public float minLoadingTime = 1.2f;
        public int sortingOrder = 100;

        enum View { Main, Select, Loading, Faction }                                                           // k75a: + Faction, the faction screen between PLAY and the level selection (UI/OpenZMainMenu.Faction.cs)
        enum Side { None, Options, Controls, Credits, Changes, Roadmap, Any = 99 }   // task_menu_changes_updates: + Changes (OpenZMainMenu.Changes.cs)

        // ------------------------------------------------------------------ state
        View view = View.Main; Side side = Side.None, sideClosing = Side.None;
        int focusItem, focusCard;
        float introAt = -10f, viewAt = -10f, sideAt = -10f, selectK, selectFrom, selectTo;
        bool kbMode, openedWithSelect;
        OzLevelDef[] levels; OzLevelInfo[] infos; OzLevelPreview[] previews;
        int bgLevel = -1, bgFrom = -1; float bgFadeAt = -10f, bgFadeDur = 1f, bgShownAt; bool bgWaitFrame;
        readonly float[] liveK = new float[OzLevelDef.All.Length], cardLiveK = new float[OzLevelDef.All.Length], lw = new float[OzLevelDef.All.Length];

        // ------------------------------------------------------------------ UI
        Canvas canvas; CanvasScaler scaler; RectTransform root; float CW = 1920; int builtW, builtH;
        Image blackFade, backdrop, vignette, selectWash; RawImage gradLeft, gradBottom;
        readonly RawImage[] bgPoster = new RawImage[OzLevelDef.All.Length], bgLive = new RawImage[OzLevelDef.All.Length], bgBlur = new RawImage[OzLevelDef.All.Length];
        RectTransform mainRoot, selectRoot, loadingRoot; CanvasGroup mainCg, selectCg, loadingCg;
        Image logo; OzText eyebrow, footer, footer2; Image underline, rail; OzAnniversaryBadge badge30;
        RectTransform caption; CanvasGroup captionCg; OzText captionTitle, captionSub; (Image bg, Image edge, OzText text) captionChip; OzText testChipText;
        OzText versionLabel;   // task_menu_version_feedback
        RectTransform optionsRt, controlsRt, creditsRt; CanvasGroup optionsCg, controlsCg, creditsCg;
        RectTransform creditsContent, creditsView; OzText creditsText; Image creditsThumb; RectTransform creditsTrack; float creditsScroll, creditsScrollTarget;

        sealed class Item { public string label, hint; public Action act; public RectTransform hit; public Image wash; public OzText text, sub; public float k = -1f, wk, width32, shownK = -2f; }
        readonly List<Item> items = new List<Item>();

        sealed class Card { public RectTransform rt; public RawImage live; }
        readonly Card[] cards = new Card[OzLevelDef.All.Length];
        HudButton backBtn, deployBtn, cpuNormal, cpuEasy, cpuMedium, cpuMayhem, optNormal, optEasy, optMedium, optMayhem, cpuAi2026, optAi2026 /* 1.6 kit ai16_2026 */, headRow; Image deployFocus, headKnob; OzText headState, headText, headHint, cpuHint, optCpuHint, objLine, errorLine;                                                                                      
        float errorUntil;

        // options (same keys and look as OpenZPauseMenu)
        sealed class Slider { public RectTransform panel, track; public string title; public Image fill, thumb; public OzText value; public string key, bus; public float v, w; }
        readonly List<Slider> sliders = new List<Slider>(); Slider dragging;
        sealed class Toggle { public HudButton row; public Image knob; public OzText state, value; public Func<bool> get; public Action<bool> set; public bool scale; public string[] names; public string label; public Func<string> cycleName; public int tab; }
        readonly List<Toggle> toggles = new List<Toggle>();
        static readonly float[] Scales = OzText.ScalePresets;

        // loading
        AsyncOperation loadOp; float loadStartAt, loadShown; OzText loadStage, loadPct, loadTip; Image loadFill; int loadLevel;
        float loadHoldAt = -1f, loadReadyAt = -1f, loadLastMoveAt, loadLongestStill; int loadHoldFrames, loadFrames; bool loadLetIn;   // 1.5 loading_bar_real_r8 (TickLoadingHonest)
        readonly System.Collections.Generic.HashSet<int> loadGone = new System.Collections.Generic.HashSet<int>();   // 1.5 loading_bar_real_r8 (r8b): hidden menu flybys released on this loading screen
        System.Action<string> loadSfx;                                                                   // 1.5 loading_bar_real_r8: the loading sounds through LoadSfx (recorded for the check)
        static readonly string[] LevelStages = { "LOADING TERRAIN", "DEPLOYING FORCES", "BRIEFING COMMANDERS" };                  // the bar's step words (as before)

        // ------------------------------------------------------------------ input (polled like OpenZHud)
        sealed class Hot { public RectTransform rt; public View view; public Side side = Side.Any; public HudButton btn; public Action click; public Action<bool> hover; public string sfx = "ui_click"; public Action rclick; }   // rclick: 1.5 issue 8, a right click on the row (RESOLUTION)
        readonly List<Hot> hots = new List<Hot>(); Hot hotOver, hotDown; Vector2 lastMouse; float lastCardClickAt = -10f; int lastCardClick = -1;

        // ================================================================== lifecycle
        void Awake()
        {
            Time.timeScale = 1f;                                                                            // the pause menu may have left it at 0
            OzPlayBlue.Disarm("the main menu");                                                            // 1.2 item 11: back on the menu no level is played as blue (the box stays as it is)
            OzLevelStats.Disarm("the main menu");                                                          // 1.2 item 60: back on the menu no level plays Custom stats, every rule value a Custom level set is back (the choice stays as it is)
            levels = OzLevelDef.All;
            string last = PlayerPrefs.GetString(PrefLevel, "L01");
#if UNITY_EDITOR
            if (OzPlayBlue.PreviewSide.HasValue) { focusCard=ResumeIndex(levels,PreviewSavedId);openedWithSelect=false;return; }
#endif
            openedWithSelect = !OzSettings.BenchmarkLaunch && PlayerPrefs.GetInt(PrefOpenSelect, 0) == 1;
            focusCard = ResumeIndex(levels,last);   // PrefOpenSelect controls the starting panel, never the saved planet.
            if (openedWithSelect) { PlayerPrefs.DeleteKey(PrefOpenSelect); PlayerPrefs.Save(); }
        }

        void Start()
        {
            Cursor.visible = true; Cursor.lockState = CursorLockMode.None;
            OzKit.SetCursor("arrow");
            float t0 = Time.realtimeSinceStartup;
            infos = new OzLevelInfo[levels.Length]; previews = new OzLevelPreview[levels.Length];
            for (int i = 0; i < levels.Length; i++) { infos[i] = OzLevelInfo.Load(levels[i].Id); previews[i] = OzLevelPreview.Create(transform, levels[i].Id); }
            var cgo = new GameObject("OpenZ_MainMenu_UI", typeof(RectTransform)) { layer = 5 };
            cgo.transform.SetParent(transform, false);
            canvas = cgo.AddComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = sortingOrder; canvas.pixelPerfect = true;
            scaler = cgo.AddComponent<CanvasScaler>(); scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(OzLayout.RefW, OzLayout.RefH); scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 1f; scaler.referencePixelsPerUnit = 100f;                                                                                                            
            if (openedWithSelect) { view = View.Select; selectK = 1f; selectFrom = selectTo = 1f; }             // back from the last level's CONTINUE
            Build();
            introAt = viewAt = OzMotion.Now;
            if (Mouse.current != null) lastMouse = Mouse.current.position.ReadValue();
            StartMusicFallback();
            Debug.Log($"[OpenZ Menu] built in {(Time.realtimeSinceStartup - t0) * 1000f:0} ms: kit {(OzKit.Available ? "OK" : "MISSING (flat fallback)")}, text {(OzText.UsesTmp ? "TextMeshPro" : "legacy")}, "
                      + $"{MapsLog()}, audio {(DirectorLive ? "AudioDirector" : "fallback clips")}");
        }

        void OnDestroy()
        {
            deck?.Release();
            if (previews != null) foreach (var p in previews) p?.Release();
            if (infos != null) foreach (var i in infos) if (i != null && i.Mini) Destroy(i.Mini);
            PlayerPrefs.Save();
        }

#if UNITY_EDITOR
        public static float PreviewAspect;
        public static string PreviewSavedId;
#endif
        float CanvasWidth => Screen.height > 0 ? Screen.width * OzLayout.RefH / Screen.height : OzLayout.RefW;
        /// <summary>x of a guide number measured from the right edge of the 1920 u canvas, on the current canvas.</summary>
        float XR(float x1920) => x1920 - OzLayout.RefW + CW;

        // ================================================================== build
        void Build()
        {
            deck?.Release();
            CW = CanvasWidth; builtW = Screen.width; builtH = Screen.height;
#if UNITY_EDITOR
            if (OzPlayBlue.PreviewSide.HasValue && PreviewAspect>0) CW = OzLayout.RefH*PreviewAspect;
#endif
            shownDeployCard = -1; // Refresh against the newly built button, including resolution changes.
            EndVolumeDrag();
            hots.Clear(); items.Clear(); sliders.Clear(); toggles.Clear(); optTips.Clear(); hotOver = hotDown = null; dragging = null;
            if (root) Destroy(root.gameObject);
            root = Hud.Node("Root", canvas.transform); root.Fill();
            BuildBackground();
            mainRoot = Hud.Node("Main", root); mainRoot.Fill(); mainCg = mainRoot.gameObject.AddComponent<CanvasGroup>();
            selectRoot = Hud.Node("Select", root); selectRoot.Fill(); selectCg = selectRoot.gameObject.AddComponent<CanvasGroup>();
            BuildMain();
            BuildSelect();
            BuildFaction();                                                                                    // k75a: the faction screen (UI/OpenZMainMenu.Faction.cs)
            blackFade = Hud.Img(root, "FadeFromBlack", OzUi.GM950); blackFade.rectTransform.Fill();
            ApplyView();
        }

        // ---------------------------------------------------------------- background: flybys (sharp for the menu, blurred for the select)
        RectTransform lobbyPictures;
        float nextPlayerRest;
        void BuildBackground()
        {
            var bed = Hud.Img(root, "Bed", OzUi.GM950); bed.rectTransform.Fill();
            lobbyPictures=Hud.Node("LobbyPictures",root);
            lobbyPictures.Fill();nextPlayerRest=0;
            for (int i = 0; i < levels.Length; i++)
            {
                bgPoster[i] = Raw(lobbyPictures, "BgStill_" + levels[i].Id);
                bgLive[i] = Raw(lobbyPictures, "BgVideo_" + levels[i].Id);
                bgBlur[i] = Raw(lobbyPictures, "BgBlur_" + levels[i].Id);
            }
            gradLeft = Raw(lobbyPictures, "ScrimLeft"); gradLeft.texture = Gradient(true); gradLeft.color = OzUi.A(new Color32(10, 13, 11, 255), 0f);
            gradBottom = Raw(lobbyPictures, "ScrimBottom"); gradBottom.texture = Gradient(false); gradBottom.color = OzUi.A(new Color32(10, 13, 11, 255), 0f);
            flybyVig = Raw(lobbyPictures, "FlybyVignette"); flybyVig.texture = SoftVignette(); flybyVig.color = new Color(0f, 0f, 0f, 0f);   // task_flyby_fixes
            selectWash = Hud.Img(lobbyPictures, "SelectWash", OzUi.A(OzUi.GM950, 0f)); selectWash.rectTransform.Fill();
            backdrop = Hud.Kit(lobbyPictures, "MenuBackdrop", "Menu/menu_backdrop", new OzRect(0, 0, 10, 10), null, Image.Type.Simple); backdrop.rectTransform.Fill();
            if (OzKit.GetSprite("Menu/menu_backdrop") == null) { backdrop.enabled = false; gradLeft.color = OzUi.A(new Color32(10, 13, 11, 255), 0.92f); }
            vignette = Hud.Kit(lobbyPictures, "Vignette", "Backdrops/bd_vignette", new OzRect(0, 0, 10, 10), null, Image.Type.Simple); vignette.rectTransform.Fill();
            vignette.enabled = OzKit.GetSprite("Backdrops/bd_vignette") != null;
        }

        static RawImage Raw(RectTransform parent, string name)
        {
            var rt = Hud.Node(name, parent); rt.Fill();
            var r = rt.gameObject.AddComponent<RawImage>(); r.raycastTarget = false; r.color = new Color(1, 1, 1, 0); return r;
        }

        static Texture2D gradH, gradV;
        static Texture2D foundryScrim;
        static Texture2D FoundryScrim()
        {
            if (foundryScrim) return foundryScrim;
            const int w=16, h=256;
            var t=new Texture2D(w,h,TextureFormat.RGBA32,false)
            {
                name="OZ_FoundryLoad", wrapMode=TextureWrapMode.Clamp,
                filterMode=FilterMode.Bilinear
            };
            var px=new Color32[w*h];
            for (int y=0;y<h;y++)
            {
                float a=1f-y/255f;
                a=a*a*(3f-2f*a);
                byte baseAlpha=(byte)(a*255f);
                for (int x=0;x<w;x++)
                {
                    float lift=Mathf.SmoothStep(1f,.52f,x/(w-1f));
                    px[y*w+x]=new Color32(255,255,255,(byte)Mathf.RoundToInt(baseAlpha*lift));
                }
            }
            t.SetPixels32(px);
            t.Apply(false,true);
            foundryScrim=t;
            return t;
        }
        /// <summary>Soft scrims for the loading screen / missing kit: alpha 1 -> 0 along x (left) or y (bottom), smoothstep.</summary>
        /// <summary>task_flyby_fixes: a smooth radial darkening (no ring): alpha 0 inside ~35 % of the half-diagonal, easing to 1 at the corners.</summary>
        static Texture2D SoftVignette()
        {
            const int w = 256, h = 160;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, name = "OpenZ_FlybyVignette" };
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float dx = (x + 0.5f) / w * 2f - 1f, dy = (y + 0.5f) / h * 2f - 1f;
                    float r = Mathf.Sqrt(dx * dx * 0.9f + dy * dy * 1.1f) / 1.4142f;
                    float a = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.35f, 1.0f, r));
                    px[y * w + x] = new Color32(0, 0, 0, (byte)Mathf.RoundToInt(Mathf.Clamp01(a) * 255f));
                }
            tex.SetPixels32(px); tex.Apply(false, true); return tex;
        }

        static Texture2D Gradient(bool horizontal)
        {
            var cached = horizontal ? gradH : gradV;
            if (cached) return cached;
            var t = new Texture2D(horizontal ? 256 : 1, horizontal ? 1 : 256, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, name = "OZ_Scrim" };
            var px = new Color32[256];
            for (int i = 0; i < 256; i++) { float a = 1f - i / 255f; a = a * a * (3f - 2f * a); px[i] = new Color32(255, 255, 255, (byte)(a * 255)); }
            t.SetPixels32(px); t.Apply(false, true);
            if (horizontal) gradH = t; else gradV = t;
            return t;
        }

        // ---------------------------------------------------------------- main menu (guide 9.14)
        void BuildMain()
        {
            var p = mainRoot; float lx = OzMenuLayout.MenuX;
            eyebrow = Hud.Label(p, "Eyebrow", "A 3D REMAKE OF THE 1996 BITMAP BROTHERS CLASSIC", OzMenuLayout.EyebrowSize, OzUi.Amber, 0.26f).At(OzMenuLayout.EyebrowX, OzMenuLayout.EyebrowY, OzH.L, false, 700);
            float lh = OzMenuLayout.LogoH - 2 * OzMenuLayout.LogoPad;
            if (OzKit.GetSprite("Wordmarks/wm_openz") != null)
            {
                logo = Hud.Kit(p, "Logo", "Wordmarks/wm_openz", new OzRect(lx - OzMenuLayout.LogoPad, OzMenuLayout.LogoY - OzMenuLayout.LogoPad, OzMenuLayout.LogoW, OzMenuLayout.LogoH), null, Image.Type.Simple);
                logo.rectTransform.pivot = new Vector2(0.5f, 0.5f);
                logo.rectTransform.anchoredPosition += new Vector2(OzMenuLayout.LogoW * 0.5f, -OzMenuLayout.LogoH * 0.5f);
            }
            else
            {
                logo = Hud.Img(p, "LogoAnchor", Color.clear); logo.enabled = false;                             // transform only: keeps the stamp animation path
                logo.rectTransform.Place(new OzRect(lx, OzMenuLayout.LogoY, OzMenuLayout.LogoW - 2 * OzMenuLayout.LogoPad, lh));
                logo.rectTransform.pivot = new Vector2(0.5f, 0.5f);
                logo.rectTransform.anchoredPosition += new Vector2((OzMenuLayout.LogoW - 2 * OzMenuLayout.LogoPad) * 0.5f, -lh * 0.5f);
                Hud.Label(logo.transform, "LogoText", "OPENZ", 143, OzUi.Amber, -0.02f).At(0, 0, OzH.L, false, 600);
            }
            underline = Hud.Kit(p, "Underline", "Menu/logo_underline", new OzRect(lx, OzMenuLayout.LogoY + lh + OzMenuLayout.UnderlineGap, 80, 3), OzKit.GetSprite("Menu/logo_underline") != null ? (Color?)null : OzUi.Amber, Image.Type.Simple);
                                                                           
            badge30 = OzAnniversaryBadge.Build(p, lx, OzMenuLayout.LogoY + lh + OzMenuLayout.UnderlineGap + 16, 12f);

            AddItem("PLAY", "SELECT FACTION", () => GoFaction());                                              // k75a: the faction screen first (GENERAL ZOD or GENERAL EVILZOD), then the level selection
            AddItem("UNIT EDITOR", "PLAYGROUND · ALL UNITS · STATS", () => GoUnitEditor());              // 1.2 item 6: the unit editor's playground (UI/OpenZMainMenu.UnitEditor.cs, View/OzUnitEditor.cs)
            AddItem("OPTIONS", "AUDIO · SCROLL · HUD", () => ToggleSide(Side.Options));
            AddItem("CONTROLS", "THE ZOD KEY MAP", () => ToggleSide(Side.Controls));
            AddItem("CHANGES & UPDATES", "WHAT'S NEW SINCE 1996", () => ToggleSide(Side.Changes));    // task_menu_changes_updates
            AddItem("ROADMAP", "WHERE OPENZ IS HEADED", () => ToggleSide(Side.Roadmap));                                                      
            AddItem("CREDITS", "TRIBUTE · ORIGINAL CONTENT", () => ToggleSide(Side.Credits));
            AddItem(OzFeedback.Button, "IDEAS · BUGS · FEATURES  ↗", () => OzFeedback.Open("main menu"));                                                                              
            AddItem("QUIT", "BACK TO THE DESKTOP", () => OzConfirm.Ask("QUIT OPENZ?", "BACK TO THE DESKTOP.", Quit, Sfx, canvas.sortingOrder + 50));   // bundle_missed_4 ZF27
            rail = Hud.Img(p, "RailMarker", OzUi.Amber);
            rail.rectTransform.Place(new OzRect(OzMenuLayout.RailX * CW / OzLayout.RefW, OzMenuLayout.ItemY0 + OzMenuLayout.RailDY, OzMenuLayout.RailW, OzMenuLayout.RailH));

                                                                                                                        
            footer2 = Hud.Label(p, "Footer2", "A FAITHFUL FAN TRIBUTE REMAKE OF Z BY THE BITMAP BROTHERS (1996), CELEBRATING ITS 30TH ANNIVERSARY", OzMenuLayout.FooterSize, OzUi.Muted, 0.16f, OzStyle.Plain)
                .At(lx, OzMenuLayout.FooterY - 16, OzH.L, false, 1100);
            footer = Hud.Label(p, "Footer", "OPENZ " + OzVersion.Number + " · OPEN SOURCE GPL-3.0 · FREE, NOT FOR SALE · RULES PORTED FROM THE ZOD ENGINE (GPLv3)", OzMenuLayout.FooterSize, OzUi.Muted, 0.16f, OzStyle.Plain)
                .At(lx, OzMenuLayout.FooterY, OzH.L, false, 1100);                                                                              
                                                                                                                                    
                                                                                                    
            versionLabel = Hud.Label(p, "Version", OzVersion.Label, OzMenuLayout.FooterSize, OzUi.Dim, 0.16f, OzStyle.Plain)
                .At(CW - OzMenuLayout.VersionRX, OzMenuLayout.VersionY, OzH.R, false, 220);

            // preview caption plate (bottom-right)
            var cr = OzMenuLayout.Caption;
            caption = Hud.Node("Caption", p).Place(cr);
            Hud.Plate(caption, "md", 0f, OzUi.Amber);
            captionCg = caption.gameObject.AddComponent<CanvasGroup>();
            captionChip = Hud.Chip(caption, "Chip", OzMenuLayout.CaptionChip, "LIVE", OzUi.Alert, OzUi.Ink, 9, 0.2f);
            captionTitle = Hud.Label(caption, "Title", "", 13, OzUi.Ink, 0.14f).At(OzMenuLayout.CaptionTitleX, OzMenuLayout.CaptionTitleY, OzH.L, false, 290);
            captionSub = Hud.Label(caption, "Sub", "", 9, OzUi.Muted, 0.16f, OzStyle.Plain).At(OzMenuLayout.CaptionSubX, OzMenuLayout.CaptionSubY, OzH.L, false, 330);

                                                                                                         
            var warn = new List<string>();
            if (GameBoot.TestMode) warn.Add("TEST MODE ON");
            if (PlayerPrefs.GetInt("oz_hud", 1) == 0) warn.Add("HUD OFF");
            if (warn.Count > 0)
            {
                var tc = OzMenuLayout.TestChip;
                var chip = Hud.Chip(p, "TestChip", new OzRect(OzAnchor.TR, tc.x, tc.y, tc.w, tc.h), string.Join(" · ", warn), OzUi.HazardInk, OzUi.Signal, 9, 0.2f, OzUi.Signal);
                testChipText = chip.text;
            }

            BuildOptions();
            BuildControls();
            BuildCredits();
            BuildChanges();                                                                                   // task_menu_changes_updates
            BuildRoadmap();                                                                                   // task_menu_roadmap
        }

        void AddItem(string label, string hint, Action act)
        {
            int i = items.Count; float lx = OzMenuLayout.MenuX, y = OzMenuLayout.ItemY0 + OzMenuLayout.ItemStep * i;
            var it = new Item { label = label, hint = hint, act = act };
            it.hit = Hud.Node("Item_" + label, mainRoot).Place(new OzRect(lx + OzMenuLayout.ItemHitDX, y + OzMenuLayout.ItemHitDY, OzMenuLayout.ItemHitW, OzMenuLayout.ItemHitH));
            it.wash = Hud.Kit(it.hit, "Wash", "Buttons/menu_item_hover", new OzRect(0, 0, OzMenuLayout.ItemHitW, OzMenuLayout.ItemHitH), OzKit.GetSprite("Buttons/menu_item_hover") != null ? (Color?)null : OzUi.A(OzUi.Amber, 0.16f));
            it.text = Hud.Label(mainRoot, "Label_" + label, label, OzMenuLayout.ItemHoverSize, OzUi.Ink2, 0.06f);
            it.width32 = it.text.preferredWidth;
            it.text.FontSize = OzMenuLayout.ItemSize;
            float hw = Mathf.Max(OzMenuLayout.ItemHitW, it.width32 + 52f);                                // task_menu_version_feedback: a long label keeps its whole width clickable
            if (hw > OzMenuLayout.ItemHitW)
            {
                it.hit.Place(new OzRect(lx + OzMenuLayout.ItemHitDX, y + OzMenuLayout.ItemHitDY, hw, OzMenuLayout.ItemHitH));
                it.wash.rectTransform.Place(new OzRect(0, 0, hw, OzMenuLayout.ItemHitH));
            }
            it.sub = Hud.Label(mainRoot, "Hint_" + label, hint, OzMenuLayout.HintSize, OzUi.Amber, 0.24f);
            it.sub.At(lx + 12 + it.width32 + OzMenuLayout.HintGap, y + OzMenuLayout.HintDY, OzH.L, false, 360);
            items.Add(it);
            int idx = i;
            AddHot(it.hit, View.Main, () => { focusItem = idx; it.act(); }, h => { if (h && MouseMoved) { focusItem = idx; kbMode = false; } }, null, label == "PLAY" ? "ui_level_select" : "ui_click");
        }

        // ---------------------------------------------------------------- options (mirrors OpenZPauseMenu.BuildOptions: same plate, rows and PlayerPrefs)
        void BuildOptions()
        {
            optionsRt = SidePanel("Options", "Panels/options_panel", out optionsCg);
            var p = optionsRt; float x = OzLayout.OptX, w = OptW - 2 * OzLayout.OptX;
            Hud.Label(p, "Title", "OPTIONS", 16, OzUi.Ink, 0.16f).At(x, 15);
            optSaved = Hud.Label(p, "Saved", "SAVED FOR EVERY MATCH", 9, OzUi.Muted, 0.14f, OzStyle.Plain).At(OptW - x, 596, OzH.R, true, 216);
            var mp = OptMainPage(p);
            Hud.Label(mp, "CpuLabel", "DIFFICULTY", 10, OzUi.Muted, 0.22f, OzStyle.Plain).At(x, OzMenuLayout.CpuRowLabelY);
            int nAi26 = OzAi2026.Offered ? 5 : 4, kAi26 = nAi26 - 4; float bw = (w - 4 * (nAi26 - 1)) / (float)nAi26;                                                                                                                                                                                                                                                                               
            optEasy = SmallButton(mp, "OptEasy", "EASY", new OzRect(x, OzMenuLayout.CpuRowY, bw, OzMenuLayout.CpuRowH), View.Main, Side.Options, () => SetDifficulty(GameDifficulty.Easy), OzLayout.OptRowText);
            optMedium = SmallButton(mp, "OptMedium", "MEDIUM", new OzRect(x + bw + 4, OzMenuLayout.CpuRowY, bw, OzMenuLayout.CpuRowH), View.Main, Side.Options, () => SetDifficulty(GameDifficulty.Medium), OzLayout.OptRowText);
            if (kAi26 == 1) optAi2026 = SmallButton(mp, "OptAi2026", "2026 AI", new OzRect(x + 2 * (bw + 4), OzMenuLayout.CpuRowY, bw, OzMenuLayout.CpuRowH), View.Main, Side.Options, () => SetDifficulty(GameDifficulty.Ai2026), OzLayout.OptRowText);   // 1.6 kit ai16_2026 (DV214): before HARD
            optNormal = SmallButton(mp, "OptHard", "HARD", new OzRect(x + (2 + kAi26) * (bw + 4), OzMenuLayout.CpuRowY, bw, OzMenuLayout.CpuRowH), View.Main, Side.Options, () => SetDifficulty(GameDifficulty.Hard), OzLayout.OptRowText);
            optMayhem = SmallButton(mp, "OptMayhem", "MAYHEM", new OzRect(x + (3 + kAi26) * (bw + 4), OzMenuLayout.CpuRowY, bw, OzMenuLayout.CpuRowH), View.Main, Side.Options, () => SetDifficulty(GameDifficulty.Mayhem), OzLayout.OptRowText);                                       
            optCpuHint = Hud.Label(mp, "CpuHint", "", 9, OzUi.Muted, 0.16f, OzStyle.Plain).At(x, OzMenuLayout.CpuRowHintY, OzH.L, false, w);
                                                                                      
            AddSlider(mp, 0, 0, "MUSIC", "oz_vol_music", "Music");
            AddSlider(mp, 0, 1, "EFFECTS · BATTLE", "oz_vol_effects", "SFX");
            AddSlider(mp, 1, 0, "ANNOUNCER", "oz_vol_voice", "Announcer");
            AddSlider(mp, 1, 1, "ROBOT VOICES", "oz_vol_robots", "Robots");
            if (OzUiVolume.On) AddSlider(mp, 2, 0, OzUiVolume.Label, OzUiVolume.Pref, OzUiVolume.Bus);     // 1.6 kit audio16_ui_volume (GitHub issue 14): INTERFACE, oz_vol_ui, default 100 %, live (DragSliders: OzAudio.Set(bus))
            AddToggle(p, 0, "EDGE SCROLL", () => PlayerPrefs.GetInt("oz_edge_scroll", 1) == 1, v => PlayerPrefs.SetInt("oz_edge_scroll", v ? 1 : 0));
            AddToggle(p, 1, "HEALTH BARS ON EVERY DAMAGED UNIT", () => OpenZUnitOverlay.AlwaysBars, v => OpenZUnitOverlay.AlwaysBars = v);
            AddToggle(p, 2, "CAMERA SHAKE ON EXPLOSIONS", () => PlayerPrefs.GetInt("oz_shake", 1) == 1, v => PlayerPrefs.SetInt("oz_shake", v ? 1 : 0));
            AddToggle(p, 3, OzSettingTips.CalmLabel, () => OzMotion.Reduced, v => OzMotion.Reduced = v);                                             
            AddToggle(p, 4, "HUD SCALE", null, null, true);
            AddToggle(p, 5, OzNightRain.Label, () => OzWeather.Enabled, v => OzWeather.Enabled = v);   // NIGHT & RAIN (oz_weather, default on; off = always day, no rain: OzNightRain.cs)
            AddToggle(p, 6, "YOUR TEAM COLOUR · VISUAL ONLY", () => TeamColors.Swap, v => { TeamColors.Swap = v; if (objLine != null && levels != null) objLine.Set(TeamColors.Words(levels[focusCard].Objective)); Debug.Log($"[OpenZ Menu] team colour: {(v ? "BLUE" : "RED")} (view only, next level)"); });   // task_team_color_setting (oz_team_blue)
            toggles[toggles.Count - 1].names = new[] { "RED", "BLUE" };
            AddToggle(p, 7, "HIT FLASH ON DAMAGED UNITS", () => OpenZDamageStates.HitFlash, v => OpenZDamageStates.HitFlash = v);   // bundle_main_G ZF1 (oz_hit_flash, default OFF since task_flyby_fixes)
            AddToggle(p, 8, "MOTION BLUR · FAST DEBRIS AND SHELLS", () => UnitLookMotionGate.MotionBlurOn, v => UnitLookMotionGate.MotionBlurOn = v);   // task_mblur_sniper_rebuild (a): the motion blur option, default ON
            AddToggle(p, 9, OzSettingTips.PathV3Label, () => OzSettingTips.PathV3, v => OzSettingTips.PathV3 = v);   // task_pathing_v3_owner_ab: oz_path_v3, default ON, the rollback switch
            AddToggle(p, 10, OzSettingTips.MinimalLabel, () => OzSettingTips.MinimalUi, v => OzSettingTips.MinimalUi = v);   // task_minimal_ui: oz_minimal_ui, default OFF
            AddCycle(p, toggles.Count, NightShadows.Label, () => NightShadows.Name, NightShadows.Step);   // task_night_light_shadows: oz_night_shadows, default NEARBY LIGHTS
            AddToggle(p, toggles.Count, CraterField.Label, () => CraterField.Enabled, v => CraterField.Enabled = v);                                                                                                 
            AddCycle(p, toggles.Count, OzQuality.Label, () => OzQuality.Name, OzQuality.Step);              // task_performance_pass: oz_gfx_quality HIGH / MEDIUM / LOW, default HIGH, live
            AddCycle(p, toggles.Count, OzFpsCap.Label, () => OzFpsCap.Name, OzFpsCap.Step);                 // FRAME RATE LIMIT: 30 / 40 / 60 / UNLIMITED (VSYNC) (oz_fps_cap, default 60, saved and applied at once; 1.3 item 5)
            toggles[toggles.Count - 1].value.At(OptW - 2 * OzLayout.OptX - 16, OzLayout.OptToggleH * 0.5f, OzH.R, true, OzSettings.ResValueW);                                                                            
            AddCycle(p, toggles.Count, OzQuality.FpsLabel, () => OzQuality.FpsName, OzQuality.FpsStep);     // task_performance_pass: oz_fps_counter, default OFF; 1.3 item 25: OFF / ON / DETAILED
            AddToggle(p, toggles.Count, OzSmoothFrames.Label, () => OzSmoothFrames.On, v => OzSmoothFrames.On = v);   // v1.3 item 25: oz_smooth_frames, default OFF, live (View/OzWeakPcOptions.cs)
            AddCycle(p, toggles.Count, OzSunSteps.Label, () => OzSunSteps.Name, OzSunSteps.Step);         // v1.3 item 25: oz_sun_steps 4 (default) / 2, live
            AddCycle(p, toggles.Count, OzDesertStyle.Label, () => OzDesertStyle.Name, OzDesertStyle.Step);
            AddCycle(p, toggles.Count, OzRobotStyle.Label, () => OzRobotStyle.Name, OzRobotStyle.Step);
            AddCycle(p, toggles.Count, OzEndingDebris.Label, () => OzEndingDebris.Name, OzEndingDebris.Step);   // v1.3 item 25: oz_ending_debris FULL (default) / LIGHT, live
            if (OzCapsHonest.HeatShown) AddToggle(p, toggles.Count, OzCapsHonest.HeatLabel, () => OzCapsHonest.HeatGuardOn, v => OzCapsHonest.HeatGuardOn = v);   // 1.6 kit perf16_options: HEAT GUARD 30 FPS (oz_heat_guard, default ON, saved, live; View/OzCapsHonest.cs)
            if (OzPerfOptions.AaShown) AddCycle(p, toggles.Count, OzPerfOptions.AaLabel, () => OzPerfOptions.AaName, OzPerfOptions.StepAa);       // 1.6 kit perf16_options: ANTI-ALIASING FULL (default) / SMAA ONLY / MSAA ONLY (oz_anti_aliasing, live; View/OzPerfOptions.cs)
            if (OzPerfOptions.MistShown) AddCycle(p, toggles.Count, OzPerfOptions.MistLabel, () => OzPerfOptions.MistName, OzPerfOptions.StepMist);   // 1.6 kit perf16_options: MIST DETAIL FULL (default) / LIGHT (oz_mist_detail, live)
            if (OzGfxApi.Available) AddCycle(p, toggles.Count, OzGfxApi.Label, () => OzGfxApi.Name, OzGfxApi.Step);   // v1.3 item 25: oz_gfx_api DX12 (default) / DX11, from the next start, Windows only
            AddToggle(p, toggles.Count, MechWalk.Label, () => MechWalk.On, v => MechWalk.On = v);                                                                                                           
            AddCycle(p, toggles.Count, OzTouch.Label, () => OzTouch.ModeName, OzTouch.StepMode);            // touch and gamepad: AUTO / TOUCH ON / OFF (oz_touch, live; OzTouch.cs)
            AddToggle(p, toggles.Count, OzStrikeGroups.Label, () => OzStrikeGroups.On, v => OzStrikeGroups.On = v);   // DV107 enemy strike groups: oz_strike_groups, default ON (ADVANCED tab, first row; OzStrikeGroups.cs)
            AddToggle(p, toggles.Count, OzLavaOption.Label, () => OzLavaOption.On, v => OzLavaOption.On = v);   // DV152 level 7 lava: oz_lava_burns, default ON, read at the next level start (OzLavaOption.cs)
            AddToggle(p, toggles.Count, OzHighGroundOption.Label, () => OzHighGroundOption.On, v => OzHighGroundOption.On = v);   // DV162 high ground shoots farther: oz_high_ground, default ON, read at the next level start (OzHighGroundOption.cs)
            if (OzFogOfWarOption.InOptions)                                                                                                                                                                                         
            {
            AddToggle(p, toggles.Count, OzFogOfWarOption.Label, () => OzFogOfWarOption.On, v => OzFogOfWarOption.On = v);   // 1.4 FOG OF WAR: oz_fog_of_war, default OFF, read at the next level start, view only (UI/OzFogOfWarOption.cs, View/OzFogOfWar.cs)
            AddCycle(p, toggles.Count, OzFogLookOption.Label, () => OzFogLookOption.Name, OzFogLookOption.Step);   // 1.4 FOG LOOK: oz_fog_look CLOUD SEA (default) / CLOUD BANKS / MIST LAYERS, live (UI/OzFogLookOption.cs)
            }
            if (OzShuttleStart.InOptions)                                                                      // K347: the SHUTTLE switch is the battlefield screen's box now (UI/OpenZMainMenu.ShuttleStart.cs): the old OPTIONS row below is not built
            AddToggle(p, toggles.Count, OzShuttleOption.Label, () => OzShuttleOption.On, v => OzShuttleOption.On = v);   // DV118 the level 16 shuttle: oz_shuttle, default ON, read at the next level start (OzShuttleOption.cs)
            AddCycle(p, toggles.Count, OzShuttleOrdersOption.Label, () => OzShuttleOrdersOption.Name, OzShuttleOrdersOption.Step);   // K256g SHUTTLE ORDERS: LANDABLE SPOTS ONLY (default) / ANYWHERE, oz_shuttle_orders, live (OzShuttleOrdersOption.cs); ADVANCED, under SHUTTLE
            toggles[toggles.Count - 1].value.At(OptW - 2 * OzLayout.OptX - 16, OzLayout.OptToggleH * 0.5f, OzH.R, true, OzSettings.ResValueW);   // its longest value is wider than the 170 u of a cycle row
            ExeOptions(p);                                                                                   // menu_exe_v1: MUSIC + FULLSCREEN rows, the centred modal
            foreach (var b in new[] { optEasy, optMedium, optAi2026, optNormal, optMayhem }) if (b != null) optTips[b.Rt] = OzSettingTips.Difficulty;   // bundle_exe2_ui M2
            BuildOptTip();
        }

        RectTransform SidePanel(string name, string sprite, out CanvasGroup cg)
        {
            var rt = Hud.Node(name, mainRoot).Place(new OzRect(OzMenuLayout.SideX, OzMenuLayout.SideY, OzLayout.PauseW, OzLayout.PauseH));
            if (OzKit.Available) { Hud.Shadow(rt, "Panels/panel_lg_mask"); Hud.Kit(rt, "Plate", sprite, new OzRect(0, 0, OzLayout.PauseW, OzLayout.PauseH), null); }
            else Hud.Plate(rt, "lg", 44f, OzUi.Amber);
            rt.pivot = new Vector2(0f, 0.5f); rt.anchoredPosition += new Vector2(0, -OzLayout.PauseH * 0.5f);   // scale-in from the list side
            cg = rt.gameObject.AddComponent<CanvasGroup>();
            rt.gameObject.SetActive(false);
            return rt;
        }

        HudButton SmallButton(RectTransform p, string name, string label, OzRect r, View v, Side s, Action act, float fs = 11, float track = 0.14f)
        {
            var b = HudButton.Make(p, name, label, new Vector2(r.w, r.h), HudButtonKind.Small, fs, track);
            b.Rt.Place(r);
            AddHot(b.Rt, v, act, null, b, "ui_click", s);
            return b;
        }

        void AddSlider(RectTransform p, int row, int col, string label, string key, string bus)
        {
            float x = 7f, y = 3f, w = RowW - 2 * x;
            // A separate row lets this bus move between its audio group and global matches.
            int j = row * 2 + col;
            p = Hud.Node("Volume" + j, optionsRt);
            var s = new Slider { panel = p, title = label, key = key, bus = bus, v = PlayerPrefs.GetFloat(key, 1f), w = w };                // 100 % = the audio track's own mix (EFFECTS: 50 % is the mix, 100 % is 6 dB over it, OzAudio.EffectsLin)
            Hud.Label(p, "Label" + j, label, 10, OzUi.Muted, 0.22f, OzStyle.Plain).At(x, y);
            s.value = Hud.Label(p, "Value" + j, "", 11, OzUi.Ink, 0f, OzStyle.Plain).At(x + w, y, OzH.R, false, 60);
            s.track = Hud.Node("Track" + j, p).Place(new OzRect(x, y + 20, w, 8));
            var tr = Hud.Kit(s.track, "Bg", "Bars/bar_track", new OzRect(0, 0, w, 8), null); tr.rectTransform.Fill();
            if (!OzKit.Available) tr.color = OzUi.GM950;
            s.fill = OzKit.Available ? OzKit.FillBar(s.track, "Fill", "amber") : Hud.Img(s.track, "Fill", OzUi.Amber);
            s.fill.rectTransform.Fill(1, 1, 1, 1); s.fill.type = Image.Type.Filled; s.fill.fillMethod = Image.FillMethod.Horizontal;
            s.thumb = Hud.Kit(s.track, "Thumb", "Buttons/slider_thumb", new OzRect(0, -6, 14, 20), OzKit.Available ? (Color?)null : OzUi.Ink, Image.Type.Simple);
            var hot = Hud.Node("SliderHot" + j, p).Place(new OzRect(x - 4, y + 10, w + 8, 30));
            AddHot(hot, View.Main, null, null, null, null, Side.Options);
            optTips[hot] = bus == "Music" ? OzSettingTips.Music : bus == "SFX" ? OzSettingTips.EffectsTip : bus == "Robots" ? OzSettingTips.Robots : bus == OzUiVolume.Bus ? OzUiVolume.Tip : OzSettingTips.Announcer;                                                                                                       
            sliders.Add(s);
            ShowSlider(s);
        }

        void ShowSlider(Slider s)
        {
            float w = s.w > 0f ? s.w : OptW - 2 * OzLayout.OptX;
            s.fill.fillAmount = s.v;
            s.thumb.rectTransform.anchoredPosition = new Vector2(w * s.v - 7f, 6f);
            s.value.Set(OzText.Tab(Mathf.RoundToInt(s.v * 100) + "%"));
        }

        void AddToggle(RectTransform p, int j, string label, Func<bool> get, Action<bool> set, bool scale = false)
        {
            float x = OzLayout.OptX, w = OptW - 2 * OzLayout.OptX, y = OzLayout.OptToggleY0 + OzLayout.OptToggleStep * j;
            var t = new Toggle { get = get, set = set, scale = scale, label = label, tab = OzSettingTips.TabOf(label) };
            t.row = HudButton.Make(p, "Toggle" + j, null, new Vector2(w, OzLayout.OptToggleH), HudButtonKind.Small);
            t.row.Rt.Place(new OzRect(x, y, w, OzLayout.OptToggleH));
            Hud.Label(t.row.Content, "Label", label, OzLayout.OptRowText, OzUi.Ink, 0.1f, OzStyle.Plain).At(16, OzLayout.OptToggleH * 0.5f, OzH.L, true, 300);
            var tip = OzSettingTips.For(label); if (tip != null) optTips[t.row.Rt] = tip;                   // bundle_exe2_ui M2
            if (scale)
            {
                t.value = Hud.Label(t.row.Content, "Value", "", OzLayout.OptRowText, OzUi.Ink2, 0.06f, OzStyle.Plain).At(w - 16, OzLayout.OptToggleH * 0.5f, OzH.R, true, 120);
                AddHot(t.row.Rt, View.Main, () => StepScale(Shift ? -1 : OzSettings.ArrowDir(t.value, lastMouse)), null, t.row, "ui_tab_switch", Side.Options);
            }
            else
            {
                var track = Hud.Kit(t.row.Content, "Track", "Buttons/switch_track", new OzRect(w - 16 - 48, (OzLayout.OptToggleH - 18) * 0.5f, 48, 18), null);
                if (!OzKit.Available) track.color = OzUi.GM950;
                t.knob = Hud.Kit(t.row.Content, "Knob", "Buttons/switch_knob", new OzRect(0, (OzLayout.OptToggleH - 14) * 0.5f, 22, 14), OzUi.Amber, Image.Type.Simple);
                t.state = Hud.Label(t.row.Content, "State", "", 9, OzUi.Amber, 0.2f, OzStyle.Plain).At(w - 16 - 48 - 8, OzLayout.OptToggleH * 0.5f, OzH.R, true, 40);
                AddHot(t.row.Rt, View.Main, () => { bool v = !t.get(); t.set(v); PlayerPrefs.Save(); Sfx(v ? "ui_toggle_on" : "ui_toggle_off"); }, null, t.row, null, Side.Options);   // menu_exe_v1: saved at once
            }
            toggles.Add(t);
        }

        /// <summary>task_night_light_shadows: a 3-way value row (left arrow: previous, right arrow or the rest of the row: next), drawn like HUD SCALE.</summary>
        void AddCycle(RectTransform p, int j, string label, Func<string> name, Action<int> step)
        {
            float x = OzLayout.OptX, w = OptW - 2 * OzLayout.OptX, y = OzLayout.OptToggleY0 + OzLayout.OptToggleStep * j;
            var t = new Toggle { label = label, cycleName = name, tab = OzSettingTips.TabOf(label) };
            t.row = HudButton.Make(p, "Toggle" + j, null, new Vector2(w, OzLayout.OptToggleH), HudButtonKind.Small);
            t.row.Rt.Place(new OzRect(x, y, w, OzLayout.OptToggleH));
            Hud.Label(t.row.Content, "Label", label, OzLayout.OptRowText, OzUi.Ink, 0.1f, OzStyle.Plain).At(16, OzLayout.OptToggleH * 0.5f, OzH.L, true, 300);
            var tip = OzSettingTips.For(label); if (tip != null) optTips[t.row.Rt] = tip;
            t.value = Hud.Label(t.row.Content, "Value", "", OzLayout.OptRowText, OzUi.Ink2, 0.06f, OzStyle.Plain).At(w - 16, OzLayout.OptToggleH * 0.5f, OzH.R, true, 170);
            AddHot(t.row.Rt, View.Main, () => step(Shift ? -1 : OzSettings.ArrowDir(t.value, lastMouse)), null, t.row, "ui_tab_switch", Side.Options);
            toggles.Add(t);
        }

        void StepScale(int dir)
        {
            float cur = OzText.SavedScale;
            int i = OzSettings.ScaleStep(Scales, cur, dir);                                                  // menu_exe_v1: the 109 % default is no preset
            PlayerPrefs.SetFloat("oz_ui_scale", Scales[i]); PlayerPrefs.Save();                                                  // OpenZHud applies it when the level starts
        }

        void RefreshOptions()
        {
            var d = OpenZDifficulty.Choice;                                                                                                                             
            SetSelected(optNormal, d == GameDifficulty.Hard); SetSelected(optEasy, d == GameDifficulty.Easy); SetSelected(optMedium, d == GameDifficulty.Medium); SetSelected(optMayhem, d == GameDifficulty.Mayhem); SetSelected(optAi2026, d == GameDifficulty.Ai2026);   // 1.6 kit ai16_2026 (DV214)
            optCpuHint.Set(OpenZDifficulty.Hint(d));
            foreach (var t in toggles)
            {
                if (t.label == OzSettings.ResLabel) { t.value.Set(OzText.Tab(OzSettings.ResolutionName)); continue; }   // 1.5 issue 8: the value alone, no arrows (the mouse button sets the way: OzSettings.ResolutionClick)
                if (t.cycleName != null) { t.value.Set(OzText.Tab($"◀  {t.cycleName()}  ▶")); continue; }   // task_night_light_shadows
                if (t.scale) { int pct = Mathf.RoundToInt(OzText.SavedScale * 100); t.value.Set(OzText.Tab($"◀  {pct}%  ▶")); continue; }
                bool on = t.get();
                t.state.Set(t.names != null ? t.names[on ? 1 : 0] : on ? "ON" : "OFF"); t.state.color = t.names != null ? (Color)(on ? OzUi.BlueText : OzUi.RedText) : on ? (Color)OzUi.Amber : (Color)OzUi.Muted;
                t.knob.color = t.names != null ? (Color)(on ? OzUi.BlueHi : OzUi.RedHi) : on ? (Color)OzUi.Amber : (Color)OzUi.GM500;
                t.knob.rectTransform.anchoredPosition = new Vector2(OptW - 2 * OzLayout.OptX - 16 - 48 + (on ? 24 : 2), t.knob.rectTransform.anchoredPosition.y);
            }
        }

        static void SetSelected(HudButton b, bool on) { if (b != null && b.Selected != on) { b.Selected = on; b.Refresh(); } }

        void SetDifficulty(GameDifficulty d)
        {
            if (OpenZDifficulty.Choice == d) return;                                                                      
            OpenZDifficulty.Choice = d;                                                                    // saves PlayerPrefs oz_difficulty; ZGame reads it at level start
            Debug.Log($"[OpenZ Menu] difficulty: {OpenZDifficulty.Label(d)}");
        }

        void DragSliders()
        {
            var m = Mouse.current; if (m == null) return;
            Vector2 mp = m.position.ReadValue();
            if (side == Side.Options && m.leftButton.wasPressedThisFrame)
                foreach (var s in sliders)
                {
                    if (!s.panel.gameObject.activeInHierarchy) continue;
                    RectTransformUtility.ScreenPointToLocalPointInRectangle(s.track, mp, null, out var lp);
                    var r = s.track.rect;
                    if (lp.x > r.xMin - 10 && lp.x < r.xMax + 10 && lp.y > r.yMin - 12 && lp.y < r.yMax + 12) { dragging = s; break; }
                }
            if (dragging == null) return;
            if (!m.leftButton.isPressed) { PlayerPrefs.SetFloat(dragging.key, dragging.v); PlayerPrefs.Save(); OzSoundV3.SliderPreview(dragging.bus); dragging = null; return; }   // sound_v3
            RectTransformUtility.ScreenPointToLocalPointInRectangle(dragging.track, mp, null, out var lp2);
            var rr = dragging.track.rect;
            float v = Mathf.Clamp01((lp2.x - rr.xMin) / Mathf.Max(1f, rr.width));
            if (!Mathf.Approximately(v, dragging.v))
            {
                if (Mathf.FloorToInt(v * 10) != Mathf.FloorToInt(dragging.v * 10)) Sfx("ui_slider_tick");
                dragging.v = v; OzAudio.Set(dragging.bus, v); ShowSlider(dragging);
                if (musicSrc && dragging.bus == "Music") musicSrc.volume = MusicFallbackVolume;
            }
        }

        // ---------------------------------------------------------------- controls (the pause menu's key table)
        void BuildControls()
        {
            BuildControlsExe();                                                                              // menu_exe_v1: centred two-column table + key rebinding (OpenZMainMenu.MenuExe.cs)
        }

        /// <summary>OpenZPauseMenu's key table (read by reflection so both lists stay one list); a short copy if it moved.</summary>
        static (string key, string what)[] ControlKeys()
        {
            try
            {
                var f = typeof(OpenZPauseMenu).GetField("Keys", BindingFlags.NonPublic | BindingFlags.Static);
                if (f?.GetValue(null) is ValueTuple<string, string>[] k && k.Length > 0) return k;
            }
            catch (Exception) { }
            return new[]
            {
                ("LEFT CLICK", "Select a unit · drag: box select"), ("RIGHT CLICK", "Order: move, attack, capture, enter, repair"),
                ("CTRL+1 .. 0", "Store the selection as a group"), ("1 .. 0", "Recall a group (again: fly there)"),
                ("WASD / ARROWS", "Scroll · edge scroll · middle drag flies"), ("WHEEL", "Zoom in and out"), ("F10 · ESC", "Hide the HUD · pause menu"),
            };
        }

                                                                                                                                                
                                                                                                                                          
                                                                                                                                            
        // services or personal names (owner 27 Sep 23:52). LICENSES.txt still ships with the game; the screen no longer links it.
        const string CreditsHead =
            "<align=center><size=66><b><cspace=0.06em><color=#F4F2EA>OPENZ</color></cspace></b></size>\n" +
            "<size=12>\n</size><size=22><color=#F4F2EA>A faithful fan tribute remake of <b>Z</b> by The Bitmap Brothers (1996)</color></size>\n" +
            "<size=8>\n</size><size=13><cspace=0.24em><color=#F2B84B>30TH ANNIVERSARY  ·  1996 – 2026</color></cspace></size></align>";
        const string CreditsOrigIntro =
            "<align=center><size=13><cspace=0.24em><color=#F2B84B>ORIGINAL CONTENT</color></cspace></size>\n<size=8>\n</size>" +
            "<size=17><color=#C8CABF>OpenZ is an independent, non-commercial fan tribute. Alongside a faithful recreation of the classic rules, " +
            "it contains substantial original content created specifically for this project, including:</color></size></align>";
        static readonly string[] CreditsOrigA =
        {
            "<b>The Electrobot</b>, a new robot type with a stunning tesla gun",
            "<b>Tech level VII</b>, built only at forts",
            "<b>The Mechanoid</b>, an original walking unit with rocket arms and a hand machine gun",
            "<b>The Medium Tank</b>, between the light and heavy tanks",            // the new tank of 1.2 (Sim/ZMTank.cs); Sticky fire moves to the right column: 7 + 7 items
            "<b>The fort main defence cannon</b>",
            "<b>The fort roof defender</b>",
            "<b>The nuke finale</b>",
        };
        static readonly string[] CreditsOrigB =
        {
            "<b>Sticky fire</b>: burning ground, units and wrecks",
            "<b>Knockdowns</b> from heavy blasts",
            "<b>Dynamic day and night</b> with searchlights and street lamps",
            "<b>Night rain and thunderstorms</b> on the city map",
            "<b>An original soundtrack</b> with dramatic fort-attack music",
            "<b>Personality voice lines</b> for every unit type",
            "<b>Desert wildlife</b> and a sandworm",
        };
        const string CreditsImprovedIntro = "<align=center><size=13><cspace=0.24em><color=#F2B84B>IMPROVED CLASSIC UNITS</color></cspace></size></align>";
        static readonly string[] CreditsImprovedA =
        {
            "<b>The APC</b>: a squad boards, fires from inside and exits",
            "<b>The crane driver</b> defends himself",
            "<b>Tank commanders</b> fire their own weapons from the hatch",
        };
        static readonly string[] CreditsImprovedB =
        {
            "<b>Manned tower guns</b> with visible gunners",
            "<b>Vehicles and cannons</b> break apart into physical parts",
            "<b>Robots</b> fall with physical ragdoll deaths",
        };
        const string CreditsFoot =
            "<align=center><size=13><cspace=0.24em><color=#F2B84B>BUILT ON OPEN SOURCE</color></cspace></size>\n<size=8>\n</size>" +
            "<size=19><color=#F4F2EA><b>Zod Engine</b></color><color=#8D9286>  ·  GPL-3.0  ·  zod.sourceforge.net</color>\n" +
            "<color=#F4F2EA><b>Inter Tight</b></color><color=#8D9286>  ·  SIL Open Font License 1.1  ·  github.com/rsms/inter</color></size>\n" +
            "<size=30>\n</size><size=16><color=#C8CABF>No copyrighted material is used: every asset was made from scratch.\n" +
            "Free and open source (GPL-3.0), for non-commercial purposes only.</color></size>\n" +
            "<size=16>\n</size><size=15><color=#C8CABF><color=#F4F2EA><b>Z © Rebellion.</b></color> Originally created by The Bitmap Brothers (1996).\n" +
            "OpenZ is an unofficial, free, non-commercial fan remake, not affiliated with or endorsed by Rebellion.</color></size></align>";                                               

        static string CreditsBullets(string[] items)
        {
            var sb = new StringBuilder();
            foreach (var it in items)
                sb.Append("<size=16><color=#F2B84B>•</color><indent=1.1em><color=#C8CABF>").Append(it.Replace("<b>", "<color=#F4F2EA>").Replace("</b>", "</color>")).Append("</color></indent></size>\n");
            return sb.ToString().TrimEnd('\n');
        }

        /// <summary>One credits block (TMP rich text wrapped at w), top at y in the scroll content; returns its height.</summary>
        float CreditsBlock(string rich, float y, float x, float w, string name)
        {
            var t = Hud.Label(creditsContent, name, rich, OzMenuLayout.CreditsBody, OzUi.Ink2, 0.01f, OzStyle.Plain).Body(x, y, w);
            float h = Mathf.Max(10f, t.preferredHeight + 4f);
            t.rectTransform.sizeDelta = new Vector2(w, h);
            if (creditsText == null) creditsText = t;
            return h;
        }

        /// <summary>Two balanced bullet columns centred in the content width; returns the taller column's height.</summary>
        float CreditsColumns(string[] a, string[] b, float y, float cw, string name)
        {
            float colW = Mathf.Min(420f, (cw - 60f) * 0.5f), gap = 40f, x0 = (cw - (2f * colW + gap)) * 0.5f;
            float ha = CreditsBlock(CreditsBullets(a), y, x0, colW, name + "A");
            float hb = CreditsBlock(CreditsBullets(b), y, x0 + colW + gap, colW, name + "B");
            return Mathf.Max(ha, hb);
        }

        void CreditsRule(float y, float cw)
        {
            var r = Hud.Img(creditsContent, "Rule", OzUi.A(OzUi.Amber, 0.55f)).rectTransform;
            r.anchorMin = r.anchorMax = new Vector2(0, 1); r.pivot = new Vector2(0.5f, 1);
            r.anchoredPosition = new Vector2(cw * 0.5f, -y); r.sizeDelta = new Vector2(96f, 2f);
        }

        void BuildCredits()
        {
            float W = Mathf.Min(OzMenuLayout.CreditsW, CW - OzMenuLayout.CreditsX - 60f), H = OzMenuLayout.CreditsH, pad = OzMenuLayout.CreditsPad, head = OzMenuLayout.CreditsHeader;
            creditsRt = Hud.Node("Credits", mainRoot).Place(new OzRect(OzMenuLayout.CreditsX, OzMenuLayout.CreditsY, W, H));
            Hud.Plate(creditsRt, "lg", head, OzUi.Amber, null, true);
            Hud.Label(creditsRt, "Title", "CREDITS", 16, OzUi.Ink, 0.16f).At(pad, 15);
            Hud.Label(creditsRt, "Sub", "30TH ANNIVERSARY FAN TRIBUTE", 9, OzUi.Muted, 0.2f, OzStyle.Plain).At(W - pad, 18, OzH.R, false, 420);
            creditsView = Hud.Node("View", creditsRt).Place(new OzRect(pad, head + 16, W - 2 * pad - 14, H - head - 16 - 40));
            creditsView.gameObject.AddComponent<RectMask2D>();
            creditsContent = Hud.Node("Content", creditsView);
            creditsContent.anchorMin = new Vector2(0, 1); creditsContent.anchorMax = new Vector2(1, 1); creditsContent.pivot = new Vector2(0.5f, 1);
            creditsContent.offsetMin = new Vector2(0, -10); creditsContent.offsetMax = Vector2.zero;
            float cw = W - 2 * pad - 14, y = 22f;
            creditsText = null;
            y += CreditsBlock(CreditsHead, y, 0, cw, "Head") + 26f;
            CreditsRule(y, cw); y += 2f + 26f;
            y += CreditsBlock(CreditsOrigIntro, y, 60f, cw - 120f, "OrigIntro") + 16f;
            y += CreditsColumns(CreditsOrigA, CreditsOrigB, y, cw, "Orig") + 30f;
            y += CreditsBlock(CreditsImprovedIntro, y, 0, cw, "ImpIntro") + 12f;
            y += CreditsColumns(CreditsImprovedA, CreditsImprovedB, y, cw, "Imp") + 28f;
            CreditsRule(y, cw); y += 2f + 26f;
            y += CreditsCommunity(y, cw) + 22f;                                                                                                                      
            CreditsRule(y, cw); y += 2f + 26f;
            y += CreditsBlock(CreditsFoot, y, 0, cw, "FootBlock") + 24f;
            creditsContent.sizeDelta = new Vector2(0, y);
            creditsTrack = Hud.Node("Track", creditsRt).Place(new OzRect(W - pad + 6, head + 16, 4, H - head - 16 - 40));
            Hud.Img(creditsTrack, "Bg", OzUi.A(OzUi.GM950, 0.9f)).rectTransform.Fill();
            creditsThumb = Hud.Img(creditsTrack, "Thumb", OzUi.Amber);
            creditsThumb.rectTransform.anchorMin = new Vector2(0, 1); creditsThumb.rectTransform.anchorMax = new Vector2(1, 1); creditsThumb.rectTransform.pivot = new Vector2(0.5f, 1);
            Hud.Label(creditsRt, "Foot", "WHEEL / ↑ ↓ SCROLL · ESC CLOSE", 9, OzUi.Dim, 0.2f, OzStyle.Plain).At(pad, H - 24);
            creditsRt.pivot = new Vector2(0f, 0.5f); creditsRt.anchoredPosition += new Vector2(0, -H * 0.5f);
            creditsCg = creditsRt.gameObject.AddComponent<CanvasGroup>();
            creditsRt.gameObject.SetActive(false);
            creditsScroll = creditsScrollTarget = 0f;
            Debug.Log($"[OpenZ] Credits built: content {y:0} u, view {H - head - 16 - 40:0} u, {CreditsOrigA.Length + CreditsOrigB.Length} original + {CreditsImprovedA.Length + CreditsImprovedB.Length} improved items, {creditLinks.Count} community links, no licence link");
        }

        /// <summary>CREDITS.md to TMP rich text: ## headings = amber eyebrows, bullets with a hanging indent, **bold** = INK,
        /// `code` = khaki; the # title is the panel header.</summary>
        public static string MarkdownToTmp(string md)
        {
            var sb = new StringBuilder(md.Length * 2);
            var para = new StringBuilder(); bool bullet = false;
            void Flush()
            {
                if (para.Length == 0) return;
                string t = Inline(para.ToString().Trim());
                sb.Append(bullet ? "<color=#F2B84B>•</color><indent=1.1em>" + t + "</indent>\n" : t + "\n");
                para.Clear(); bullet = false;
            }
            foreach (var raw in md.Replace("\r", "").Split('\n'))
            {
                var line = raw.TrimEnd();
                if (line.StartsWith("# ")) { Flush(); continue; }
                if (line.StartsWith("## ")) { Flush(); sb.Append("\n<size=80%><cspace=0.2em><color=#F2B84B>").Append(Esc(line.Substring(3).Trim().ToUpperInvariant())).Append("</color></cspace></size>\n"); continue; }
                if (line.Trim().Length == 0) { Flush(); continue; }
                var tl = line.TrimStart();
                if (tl.StartsWith("- ")) { Flush(); bullet = true; para.Append(tl.Substring(2)); continue; }
                if (para.Length > 0) para.Append(' ');
                para.Append(tl);
            }
            Flush();
            return sb.ToString().Trim('\n');
        }

        static string Esc(string s) => s.Replace("<", "<noparse><</noparse>");
        static string Inline(string s)
        {
            s = Esc(s);
            var sb = new StringBuilder(s.Length + 32); bool bold = false, code = false;
            for (int i = 0; i < s.Length; i++)
            {
                if (s[i] == '*' && i + 1 < s.Length && s[i + 1] == '*') { sb.Append(bold ? "</color>" : "<color=#F4F2EA>"); bold = !bold; i++; continue; }
                if (s[i] == '`') { sb.Append(code ? "</color>" : "<color=#D6CFAE>"); code = !code; continue; }
                sb.Append(s[i]);
            }
            if (bold) sb.Append("</color>"); if (code) sb.Append("</color>");
            return sb.ToString();
        }

        void ScrollCredits(float dy)
        {
            float max = Mathf.Max(0f, creditsContent.sizeDelta.y - creditsView.rect.height);
            creditsScrollTarget = Mathf.Clamp(creditsScrollTarget + dy, 0f, max);
        }

        void TickCredits(float dt)
        {
            if (!creditsRt || !creditsRt.gameObject.activeSelf) return;
            float max = Mathf.Max(0f, creditsContent.sizeDelta.y - creditsView.rect.height);
            creditsScrollTarget = Mathf.Clamp(creditsScrollTarget, 0f, max);
            creditsScroll = OzMotion.Reduced ? creditsScrollTarget : Mathf.Lerp(creditsScroll, creditsScrollTarget, 1f - Mathf.Exp(-dt * 14f));
            creditsContent.anchoredPosition = new Vector2(0, creditsScroll);
            float th = creditsTrack.rect.height, vis = max <= 0 ? 1f : creditsView.rect.height / creditsContent.sizeDelta.y;
            creditsThumb.rectTransform.sizeDelta = new Vector2(0, Mathf.Max(24f, th * vis));
            creditsThumb.rectTransform.anchoredPosition = new Vector2(0, max <= 0 ? 0 : -(th - creditsThumb.rectTransform.sizeDelta.y) * creditsScroll / max);
            creditsTrack.gameObject.SetActiveFast(max > 0);
            TickCreditLinks();                                                                              // task_minimal_ui EXTRA
        }

        // ---------------------------------------------------------------- level select (guide 9.15)
        // Campaign boards and navigation live in the Campaign, Chart and Operations partials.
        bool previewAny(int i) => previews[i] != null && (previews[i].VideoOk || previews[i].Poster != null);

        string MapsLog()
        {
            var sb = new StringBuilder();
            for (int i = 0; i < levels.Length; i++) { if (i > 0) sb.Append(", "); sb.Append(levels[i].Id).Append(infos[i].Ok ? " map OK" : " fallback facts"); }
            return sb.ToString();
        }

        /// <summary>The next level (in menu order, wrapping) that has a preview to show; `from` itself when no other has one.</summary>
        int NextFlyby(int from)
        {
            for (int k = 1; k < levels.Length; k++) { int i = (from + k) % levels.Length; if (previewAny(i) && InMenuFlybys(i)) return i; }   // only the main menu's flyby list (OpenZMainMenu.FlybyList.cs)
            return from;
        }

                                                                                                                                                
                                                                                                                                                          
        void BuildDeployBar(RectTransform p) => BuildDeployConsole(p);

        void RefreshDeployBar()
        {
            var d = OpenZDifficulty.Level; var pick = OpenZDifficulty.Choice;                                                                                                                                                                 
            SetSelected(cpuNormal, pick == GameDifficulty.Hard); SetSelected(cpuEasy, pick == GameDifficulty.Easy); SetSelected(cpuMedium, pick == GameDifficulty.Medium); SetSelected(cpuMayhem, pick == GameDifficulty.Mayhem); SetSelected(cpuAi2026, pick == GameDifficulty.Ai2026);   // 1.6 kit ai16_2026 (DV214)
            cpuHint.Set(OzDeployBar.CpuHint(pick));                                                              // K347: the bar's own short hint (OpenZDifficulty.Hint stays the OPTIONS row's)
            RefreshHeadStart(d);                                                                             // menu_exe_v1: its own switch on every difficulty, both maps
            RefreshDeployConsole(d);                                                                         // K347: the deploy bar: the card, the SHUTTLE slot (level 16; locked on HARD), the slide, the tooltips
            if (shownDeployCard != focusCard) { shownDeployCard = focusCard; FitDeployLabel("DEPLOY · " + levels[focusCard].Name); objLine.Set(TeamColors.Words(levels[focusCard].Objective)); }
            if (deployFocus.enabled) deployFocus.color = OzUi.A(Color.white, kbMode && view == View.Select ? 0.55f + 0.45f * Mathf.Sin(OzMotion.Now * 4f) * (OzMotion.Reduced ? 0f : 1f) : 0f);
            if (errorUntil > 0 && OzMotion.Now > errorUntil) { errorLine.Set(""); errorUntil = 0; }
        }

        // Measure once when focus changes. Keep the nominal size and tighten tracking first.
        // The text box stays centred, with equal physical space to both bevels at every width.
        void FitDeployLabel(string caption)
        {
            var label = deployBtn.Label;
            if (label == null) return;
            Vector2 size = deployBtn.Rt.rect.size;
            float room = size.x - 2f * Mathf.Max(18f, size.y * 0.34f);
            label.Tracking = 0.14f;
            float natural = label.WidthAt(caption);
            if (natural > room)
            {
                label.Tracking = 0.04f;
                float tight = label.WidthAt(caption);
                if (tight < room && natural > tight)
                    label.Tracking = Mathf.Lerp(0.04f, 0.14f, (room - tight) / (natural - tight));
            }
            label.Set(caption);
            label.At(size.x * 0.5f, size.y * 0.5f, OzH.C, true, room);
            if (label.graphic is TMPro.TextMeshProUGUI face)
            {
                face.ForceMeshUpdate(true);
                // Optical centring uses the visible glyph edges, excluding the final advance.
                var info = face.textInfo;
                if (info.characterCount > 0)
                {
                    float left = info.characterInfo[0].bottomLeft.x;
                    float right = info.characterInfo[info.characterCount - 1].topRight.x;
                    if (right > left)
                        label.rectTransform.anchoredPosition += Vector2.right * ((room - left - right) * 0.5f);
                }
            }
        }

        int shownDeployCard = -1;
        void ToggleHeadStart()
        {
            if (OpenZDifficulty.Choice == GameDifficulty.Mayhem) { Sfx("ui_disabled"); return; }                                                                                                                        
            bool on = !OpenZDifficulty.HeadStartToggle;                                                      // menu_exe_v1: its own switch (every difficulty, both maps)
            OpenZDifficulty.HeadStartToggle = on;                                                            // saved at once
            Sfx(on ? "ui_toggle_on" : "ui_toggle_off");
            Debug.Log($"[OpenZ Menu] head start: {(on ? "ON" : "OFF")} ({levels[focusCard].Id}: {(on ? OpenZDifficulty.HeadStartHint(levels[focusCard].Id) : "the standard map start")})");
        }

        // ================================================================== views
        void GoSelect()
        {
            if (view != View.Main && view != View.Faction) return;                                             // k75a: from the faction screen (a pick); the tools and proofs still open it from the main menu
            CloseSide();
            view = View.Select; viewAt = OzMotion.Now; selectFrom = selectK; selectTo = 1f;
            selectRoot.gameObject.SetActive(true);
            FocusCard(ReturnToStop(), true);
            ArmWelcome();
        }

        void GoMain()
        {
            if (view != View.Select && view != View.Faction) return;                                           // k75a: BACK on the faction screen; the level selection's own BACK goes to the faction screen (BackFromSelect), the tools and proofs still come here
            view = View.Main; viewAt = OzMotion.Now; selectFrom = selectK; selectTo = 0f;
            mainRoot.gameObject.SetActive(true);
            Sfx("ui_menu_back");
            LeaveMissionPreview(!CanAlternate);
            bgShownAt = OzMotion.Now;
        }

                                                                                                                  
        // Never hold the outgoing card over the home menu while its new reel prepares.
        // On back-to-back Esc, stop both the current and previous selection decoder.
        void LeaveMissionPreview(bool loop)
        {
            if (bgFrom >= 0 && !previews[bgFrom].OnGeneral)
            {
                previews[bgFrom].Pause();
                bgFrom = -1;
                bgRotateFrom = false;
            }
            if (bgLevel >= 0 && !previews[bgLevel].OnGeneral)
            {
                int next = MenuFlybyOr(NextFlyby(bgLevel));
                previews[bgLevel].Pause();
                bgLevel = -1;
                SwitchBg(next, 0, loop, HardCut);
            }
            foreach (var reel in previews) reel?.SilentCards(false);
            if (bgLevel >= 0 && previews[bgLevel].VideoOk) previews[bgLevel].Player.isLooping = loop;
        }

        void ApplyView()
        {
            mainRoot.gameObject.SetActive(view == View.Main); selectRoot.gameObject.SetActive(view == View.Select);
            mainCg.alpha = view == View.Main ? 1f : 0f; selectCg.alpha = view == View.Select ? 1f : 0f;
            if (view == View.Select) FocusCard(focusCard, true);
            ApplyFactionView();                                                                                // k75a: the faction screen (UI/OpenZMainMenu.Faction.cs)
            if (side != Side.None) { var s = side; side = Side.None; OpenSide(s, true); }
        }

        void ToggleSide(Side s) { if (side == s) CloseSide(); else OpenSide(s); }

        void OpenSide(Side s, bool instant = false)
        {
            if (side == s) return;
            if (side != Side.None) sideClosing = side;
            side = s; sideAt = instant ? -10f : OzMotion.Now;
            var rt = SideRt(s); if (rt) { rt.gameObject.SetActive(true); rt.SetAsLastSibling(); }
            if (s == Side.Options)
            {
                if (!instant) ResetOptionSearch();
                ListenOptions(Keyboard.current);
            }
            if (s == Side.Credits) { creditsScroll = creditsScrollTarget = 0f; }
            if (s == Side.Changes) { cuScroll = cuTarget = 0f; cuDrag = 0; }                                 // task_menu_changes_updates
            if (s == Side.Roadmap) { rmScroll = rmTarget = 0f; }                                             // task_menu_roadmap
            if (!instant) Sfx("ui_panel_open");
            PlayerPrefs.Save();
        }

        void CloseSide()
        {
            if (side == Side.None) return;
            if (side == Side.Options) { EndVolumeDrag(); ListenOptions(null); }
            sideClosing = side; side = Side.None; sideAt = OzMotion.Now; dragging = null;
            Sfx("ui_panel_close");
            PlayerPrefs.Save();
        }

        RectTransform SideRt(Side s) => s == Side.Options ? optionsRt : s == Side.Controls ? controlsRt : s == Side.Credits ? creditsRt : s == Side.Changes ? changesRt : s == Side.Roadmap ? roadmapRt : null;
        CanvasGroup SideCg(Side s) => s == Side.Options ? optionsCg : s == Side.Controls ? controlsCg : s == Side.Credits ? creditsCg : s == Side.Changes ? changesCg : s == Side.Roadmap ? roadmapCg : null;

        void FocusCard(int i, bool force, bool silent = false)
        {
            i = Mathf.Clamp(i, 0, levels.Length - 1);
            if (view == View.Select && deck != null) i=deck.Reveal(i,force);
            if (i == focusCard && !force) return;
            bool changed = i != focusCard; focusCard = i;
            if (changed && !silent) Sfx("ui_hover");                                                                                                                                         
            int reel = i;
            if (view == View.Select && (bgLevel != reel || force)) SwitchBg(reel, OzLevelPreview.PosterTime, true, HardCut, bgLevel == reel);   // task_flyby_fixes: hard cut
        }

        void ClickCard(int i)
        {
            bool dbl = lastCardClick == i && OzMotion.Now - lastCardClickAt < 0.35f;
            lastCardClick = i; lastCardClickAt = OzMotion.Now;
            FocusCard(i, false, true);
            if (!dbl) Sfx("ui_level_select");                                                       // sound_v3; bundle_exe2_ui M3: every select click answers
            if (dbl) DeployByPlayer();                                                               // 1.2 item 11: the player's own DEPLOY (only it can arm PLAY AS BLUE; UI/OpenZMainMenu.PlayBlue.cs)
        }

        // ================================================================== background flybys
        bool CanAlternate { get { if (!alternateFlybys) return false; int have = 0; for (int i = 0; i < previews.Length; i++) if (previewAny(i) && InMenuFlybys(i)) have++; return have > 1; } }
        /// <summary>The level whose flyby opens the main menu: the desert (L02) while both levels alternate, else the last played level.</summary>
        int FirstFlyby { get { int d = Array.FindIndex(levels, l => l.Id == "L02"); return WinterFirst(InMenuFlybys(d) && CanAlternate ? d : MenuFlybyOr(focusCard)); } }                                                                                                                              
        bool bgRotateFrom;                                                                                 // the running cross-fade is a loop-end alternation

        /// <summary>Show level `to` in the background: start its clip at `t` and cross-fade from the current one.</summary>
        void SwitchBg(int to, double t, bool loop, float fade, bool keepPlaying = false)
        {
            bool selecting=view==View.Select;
            if(!selecting && !InMenuFlybys(to))to=MenuFlybyOr(to);
            foreach (var reel in previews) reel?.SilentCards(selecting);
            // These cuts lead with a dash, convoy or approach. Keep the
            // opening action, even when arriving via a saved mission.
            if (previews[to].ChooseOrder(selecting,OzPlayBlue.BoxOn)) t=0;
            if (to == bgLevel && keepPlaying && previews[to].Holds(selecting)) { if (previews[to].VideoOk) previews[to].Player.isLooping = loop; return; }
            if (to != bgLevel) { if (bgFrom >= 0 && bgFrom != to) { if (bgRotateFrom) previews[bgFrom].NextClip(); else previews[bgFrom].Pause(); } bgFrom = bgLevel; bgLevel = to; }   // 1.4: a cut still pending (a second switch within its wait for the first frame): the level it was leaving stops now, as that cut would have (TickBackground), never left decoding unseen
            bgRotateFrom = false;
            bgFadeDur = Mathf.Max(0.01f, OzMotion.Dur(fade, true));
            var p = previews[to];
            p.ForCard(view == View.Select, t);   // kit menu16_winter_flybys: the card's own clip on the level select, never in the main menu (UI/OzLevelPreview.CardOnly.cs)
            if (p.VideoOk) { p.PlayFrom(t, loop); bgWaitFrame = true; }
            else bgWaitFrame = false;
            bgFadeAt = OzMotion.Now; bgShownAt = OzMotion.Now;
        }

        void TickBackground(float dt)
        {
            if (bgLevel < 0) { SwitchBg(view == View.Select ? focusCard : TakeFirstFlyby(), view == View.Select ? OzLevelPreview.PosterTime : 0, view == View.Select || !CanAlternate, 0.01f); bgFrom = -1; }
            var cur = previews[bgLevel];
            if (view != View.Loading) cur.StallGuard();                                                       // 1.4: the flyby on screen (menu background, selected card, its blurred backdrop): a decoder stuck on one frame starts again (UI/OzLevelPreview.cs)
            if (bgWaitFrame)                                                                                  // hold the cross-fade until the new clip shows a frame (or 0.8 s)
            {
                if (cur.ShowingVideo || !cur.VideoOk || OzMotion.Now - bgFadeAt > 0.8f) { bgWaitFrame = false; bgFadeAt = OzMotion.Now; bgShownAt = OzMotion.Now; }
            }
            if (cur.VideoOk && cur.Prepared && !cur.Player.isPlaying && view != View.Loading) cur.PlayFrom(-1, view == View.Select || !CanAlternate);
            float fk = bgWaitFrame ? 0f : Mathf.Clamp01((OzMotion.Now - bgFadeAt) / bgFadeDur);
            if (fk >= 1f && bgFrom >= 0)
            {
                HardCuts++; Debug.Log($"[OpenZ Menu] flyby hard cut -> {levels[bgLevel].Id} #{previews[bgLevel].ClipIndex + 1} (fade {bgFadeDur * 1000f:0} ms)");   // task_flyby_fixes
                if (bgRotateFrom) previews[bgFrom].NextClip(); else previews[bgFrom].Pause();          // bundle_final_flybys: the level that just left loads its next flyby
                bgFrom = -1; bgRotateFrom = false;
            }

            if (view == View.Main) MenuClipsBack();   // kit menu16_winter_flybys: a hidden level still holding its card-only clip takes its menu flyby back
            // main menu: at the loop end, cross-fade to the other level (the new clip starts at 0: seamless, no jump)
            if (view == View.Main && CanAlternate && bgFrom < 0 && !bgWaitFrame)
            {
                double left = cur.ShowingVideo ? cur.TimeLeft : stillHold - (OzMotion.Now - bgShownAt);
                if (left <= LoopCutLead) { SwitchBg(NextFlyby(bgLevel), 0, false, HardCut); bgRotateFrom = true; }   // task_flyby_fixes: hard cut at the loop end
            }

            // Exact cross-fades with plain alpha blending (no dark dip): each level stacks still > video > blurred copy, level 0
            // under level 1. Wanted coverage per layer c_k (sum = level weight w); drawn bottom-up with alpha a_k, a layer ends
            // up with a_k x prod(1 - a_j above it), so a_k is solved from the top down. The lower level keeps full cover while
            // the upper one fades over it.
            // The campaign draws its own opaque panel, full-size Red player or Blue
            // cards. Keep that decoder running. Retire only the hidden menu composite
            // and its per-frame downsample chain after the transition has completed.
            // Both deployment and the unit editor have a full, opaque Bed.
            // Keep the backdrop during the entire fade, including wide screens.
            bool underLoad=view==View.Loading && loadingCg && loadingCg.isActiveAndEnabled &&
                loadingCg.alpha>=1f;
            bool covered=underLoad || (deck!=null && view==View.Select && selectK>=1f &&
                selectCg && selectCg.alpha>=1f && selectRoot.gameObject.activeInHierarchy);
            if(lobbyPictures.gameObject.activeSelf==covered)lobbyPictures.gameObject.SetActive(!covered);
            if(covered)
            {
                if(underLoad || Time.unscaledTime>=nextPlayerRest)
                {
                    if(!underLoad) nextPlayerRest=Time.unscaledTime+.2f;
                    for(int i=0;i<previews.Length;i++)
                        if(i!=bgLevel && i!=bgFrom)previews[i].RestOffscreen();
                }
                return;
            }
            bool lobby=view==View.Main || view==View.Faction;
            float sk = OzEase.InOutSine(selectK), aspect = (float)Screen.width / Mathf.Max(1, Screen.height);
            float wIn = bgWaitFrame ? 0f : OzEase.InOutSine(fk);
            int nl = levels.Length;
            for (int i = 0; i < nl; i++) lw[i] = i == bgLevel ? (bgFrom >= 0 ? wIn : 1f) : i == bgFrom ? 1f - wIn : 0f;
            float free = 1f;                                                                                  // share of the picture the stacks drawn above this one leave open
            for (int i = nl - 1; i >= 0; i--)
            {
                if (free < 0.999f && free > 0.001f && lw[i] > 0f) lw[i] = Mathf.Clamp01(lw[i] / free);
                free *= 1f - Mathf.Clamp01(lw[i]);
            }
            for (int i = 0; i < nl; i++)
            {
                var p = previews[i];
                if(i!=bgLevel && i!=bgFrom)p.RestOffscreen();
                bool showing=p.ShowingVideo;
                liveK[i] = showing ? 1f : lobby ? 0f : Mathf.MoveTowards(liveK[i], 0f, dt / 0.3f);
                Texture still = lobby ? p.GeneralStill : lw[i]<=.001f ? null :
                    deck!=null && deck.Blue ? p.BluePoster : p.LandingPoster;
                Texture video = p.VideoOk && (!lobby || lw[i]>0 && p.OnGeneral) ? p.Frame : null;
                if(lobby && video==null && still==null)still=Texture2D.blackTexture;
                float L = video != null ? liveK[i] : 0f, w = lw[i];
                float c0 = w * (1f - sk) * (1f - L), c1 = w * (1f - sk) * L, c2 = w * sk;
                var blur = c2 > 0.001f ? (lobby && (!showing || video==null) ? still : p.BlurFrom(still)) : null;
                if (blur == null) { c0 += c2; c2 = 0f; }
                float a2 = c2, rem = 1f - a2;
                float a1 = rem > 1e-4f ? c1 / rem : 0f; rem *= 1f - a1;
                float a0 = rem > 1e-4f ? c0 / rem : 0f;
                SetRaw(bgPoster[i], still, Mathf.Clamp01(a0), aspect, true, i, 1f);
                SetRaw(bgLive[i], video, Mathf.Clamp01(a1), aspect, false, i, 1f);
                SetRaw(bgBlur[i], blur, Mathf.Clamp01(a2), aspect, !p.ShowingVideo, i, 0.42f);                  // level select: 40 % brightness
            }
            // scrims: kit backdrop in the menu, vignette + wash on the select
            if (backdrop.enabled) backdrop.color = OzUi.A(Color.white, 1f - sk);
            else { gradLeft.color = OzUi.A(new Color32(10, 13, 11, 255), 0.92f * (1f - sk)); gradLeft.rectTransform.anchorMax = new Vector2(Mathf.Min(1f, 1100f / CW), 1f); }
            if (vignette.enabled) vignette.color = OzUi.A(Color.white, 0.8f * sk);
            if (flybyVig) { var vc = new Color(0f, 0f, 0f, Mathf.Clamp01(flybyVignette) * (1f - sk)); if (flybyVig.color != vc) flybyVig.color = vc; }   // task_flyby_fixes
            selectWash.color = OzUi.A(OzUi.GM950, 0.18f * sk);
        }

        void SetRaw(RawImage r, Texture t, float a, float aspect, bool kenBurns, int seed, float bright)
        {
            if (t == null || a <= 0.001f) { if (r.enabled) r.enabled = false; return; }
            if (!r.enabled) r.enabled = true;
            if (r.texture != t) r.texture = t;
            var cover = OzLevelPreview.Cover((float)t.width / Mathf.Max(1, t.height), aspect);
            if (!kenBurns && view == View.Select && seed >= 0 && seed < previews.Length)
                cover = previews[seed].FilmCrop(cover);
            r.uvRect = kenBurns ? OzLevelPreview.KenBurns(cover, OzMotion.Now, seed * 2.3f) : cover;
            var c = new Color(bright, bright, bright * 0.97f, a); if (r.color != c) r.color = c;
        }

        // ================================================================== per frame
        void Update()
        {
            if (!canvas) return;
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f);
            if ((Screen.width != builtW || Screen.height != builtH) && view != View.Loading) Build();
            if (view == View.Loading) { TickLoading(dt); TickBackground(dt); return; }
#if UNITY_EDITOR
            if (!OzPlayBlue.PreviewSide.HasValue)
#endif
            {
                ListenOptions(view == View.Main && side == Side.Options ? Keyboard.current : null);
                if (!OzConfirm.Blocks) { Poll(); Keys(); DragSliders(); }                                       // bundle_missed_4 ZF27: the confirm owns the input
            }
            TickBackground(dt);
            TickIntro();
            TickViews(dt);
            if (view == View.Main) { TickItems(dt); TickCaption(); TickSide(); TickCredits(dt); TickChanges(dt); TickRoadmap(dt); TickFeedback(); if (side == Side.Options) RefreshOptions(); TickExe(dt); }
            else if (view == View.Select) { TickCards(dt); RefreshDeployBar(); TickHeadTip(); TickHighScores(dt); }   // menu_exe_v1: head start tooltip
            else if (view == View.Faction) TickFaction(dt);                                                    // k75a: the faction screen (posters, mood, tips, the pick)
            TickOptTip();                                                                                   // bundle_exe2_ui M2
            if (view == View.Select && side != Side.None) side = Side.None;
        }

        bool MouseMoved { get; set; }
        static bool Shift => Keyboard.current != null && Keyboard.current.shiftKey.isPressed;

        void Poll()
        {
            var m = Mouse.current; if (m == null) return;
            Vector2 mp = m.position.ReadValue();
            MouseMoved = (mp - lastMouse).sqrMagnitude > 0.25f; lastMouse = mp;
            if (MouseMoved) kbMode = false;
            Hot over = null;
            for (int i = hots.Count - 1; i >= 0; i--)
            {
                var h = hots[i];
                if (h.view != view || (h.side != Side.Any && h.side != side) || !h.rt || !h.rt.gameObject.activeInHierarchy) continue;
                if (h.btn != null && !h.btn.Interactable) continue;
                if (RectTransformUtility.RectangleContainsScreenPoint(h.rt, mp, null)) { over = h; break; }
            }
            if (over != hotOver)
            {
                if (hotOver != null) { if (hotOver.btn != null) { hotOver.btn.Hovered = false; hotOver.btn.Refresh(); } hotOver.hover?.Invoke(false); }
                hotOver = over;
                if (over != null)
                {
                    if (over.btn != null) { over.btn.Hovered = true; over.btn.Refresh(); }
                    over.hover?.Invoke(true);
                    if (MouseMoved && over.click != null && over.sfx != "") Sfx("ui_hover");   // menu_exe_v1: the modal scrim is silent
                }
            }
            if (m.leftButton.wasPressedThisFrame)
            {
                hotDown = over;
                if (hotDown?.btn != null) { hotDown.btn.Pressed = true; hotDown.btn.Refresh(); }
            }
            if (m.leftButton.wasReleasedThisFrame && hotDown != null)
            {
                var h = hotDown; hotDown = null;
                if (h.btn != null) { h.btn.Pressed = false; h.btn.Refresh(); }
                if (h == over && h.click != null)
                {
                    if (!string.IsNullOrEmpty(h.sfx)) Sfx(h.sfx);
                    h.click();
                }
            }
            if (m.rightButton.wasPressedThisFrame && over != null && over.rclick != null) { if (!string.IsNullOrEmpty(over.sfx)) Sfx(over.sfx); over.rclick(); }   // 1.5 issue 8: a right click on a row that has one (RESOLUTION: one size smaller)
            float wheel = m.scroll.ReadValue().y;
            if (side == Side.Options) OptionsMouse(m,mp,wheel);
            if (Mathf.Abs(wheel) > 0.01f && side == Side.Credits && view == View.Main) ScrollCredits(-Mathf.Sign(wheel) * 56f);
            if (Mathf.Abs(wheel) > 0.01f && side == Side.Roadmap && view == View.Main) ScrollRoadmap(-Mathf.Sign(wheel) * 56f);   // task_menu_roadmap
            if (Mathf.Abs(wheel) > 0.01f && view == View.Select) deck.Wheel(wheel,mp);                 // 1.3 item 30: the wheel over the level row steps the carousel
        }

        void AddHot(RectTransform rt, View v, Action click, Action<bool> hover, HudButton btn, string sfx, Side s = Side.Any)
            => hots.Add(new Hot { rt = rt, view = v, click = click, hover = hover, btn = btn, sfx = sfx, side = s });

        void Keys()
        {
            var kb = Keyboard.current; if (kb == null || OzControlsTable.Capturing) return;   // menu_exe_v1: a key being bound is no menu key
            bool up = kb.upArrowKey.wasPressedThisFrame || kb.wKey.wasPressedThisFrame, down = kb.downArrowKey.wasPressedThisFrame || kb.sKey.wasPressedThisFrame;
            bool left = kb.leftArrowKey.wasPressedThisFrame || kb.aKey.wasPressedThisFrame, right = kb.rightArrowKey.wasPressedThisFrame || kb.dKey.wasPressedThisFrame;
            bool enter = kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame;
            bool esc = kb.escapeKey.wasPressedThisFrame || kb.backspaceKey.wasPressedThisFrame;
            if (up || down || left || right || enter) kbMode = true;
            if (OzMotion.Now - introAt < 0.25f) return;
            if (view == View.Main)
            {
                if (side == Side.Options) { OptionKeys(kb); return; }
                if (side == Side.Controls || side == Side.Changes) { if (esc) CloseSide(); return; }
                if (side == Side.Credits && (up || down)) { ScrollCredits(up ? -56f : 56f); return; }
                if (side == Side.Credits && (kb.pageUpKey.wasPressedThisFrame || kb.pageDownKey.wasPressedThisFrame)) { ScrollCredits(kb.pageUpKey.wasPressedThisFrame ? -400f : 400f); return; }
                if (side == Side.Roadmap && (up || down)) { ScrollRoadmap(up ? -56f : 56f); return; }                                     // task_menu_roadmap
                if (side == Side.Roadmap && (kb.pageUpKey.wasPressedThisFrame || kb.pageDownKey.wasPressedThisFrame)) { ScrollRoadmap(kb.pageUpKey.wasPressedThisFrame ? -400f : 400f); return; }
                if (up) { focusItem = (focusItem + items.Count - 1) % items.Count; Sfx("ui_hover"); }
                if (down) { focusItem = (focusItem + 1) % items.Count; Sfx("ui_hover"); }
                if (enter) { Sfx(focusItem == 0 ? "ui_level_select" : "ui_click"); items[focusItem].act(); }
                if (esc && side != Side.None) CloseSide();
            }
            else if (view == View.Select)
            {
                if (HighScoresKeys(kb, left, right, up, down, esc)) return;                              // the HIGH SCORES popup: its key opens it; open, it owns the keyboard (OpenZMainMenu.HighScores.cs)
                deck.Keys(kb,left,right,up,down);
                if (enter) DeployByPlayer();                                                       // 1.2 item 11: the player's own DEPLOY (only it can arm PLAY AS BLUE; UI/OpenZMainMenu.PlayBlue.cs)
                if (esc) BackFromSelect();                                                         // k75a: back to the faction screen (UI/OpenZMainMenu.Faction.cs)
                if (kb.cKey.wasPressedThisFrame) DifficultyKey();                                                                                                                     
                if (kb.hKey.wasPressedThisFrame) ToggleHeadStart();
                if (kb[ShuttleKey].wasPressedThisFrame && !kb.ctrlKey.isPressed && !kb.altKey.isPressed) ToggleShuttleStart(true);   // K347: the SHUTTLE box's key (ui_disabled where it is not offered)
                if (kb[UnitStatsKey].wasPressedThisFrame && !kb.ctrlKey.isPressed && !kb.altKey.isPressed) SetUnitStats(!OzLevelStats.Box, true);   // 1.2 item 60: the UNIT STATS selector's key (ui_disabled where it is not shown; UI/OpenZMainMenu.UnitStats.cs)
            }
            else if (view == View.Faction) FactionKeys(left, right, enter, esc);                               // k75a: LEFT / RIGHT focus, ENTER picks, ESC back (the gamepad's D-pad / A / B through OzTouch)
        }

        // ---------------------------------------------------------------- animation
        void TickIntro()
        {
            blackFade.color = OzUi.A(OzUi.GM950, 1f - OzEase.OutQuad(OzMotion.T(introAt, OzMotion.Dur(0.4f, true))));
            if (blackFade.color.a <= 0.001f && blackFade.enabled) blackFade.enabled = false;
            // logo stamp (guide 7.1 stamp: 220 ms easeOutBack 1.4) after the 400 ms fade
            float ks = OzMotion.T(introAt, OzMotion.Dur(OzMotion.Stamp), OzMotion.Reduced ? 0f : 0.4f);
            if (logo) { logo.rectTransform.localScale = Vector3.one * Mathf.LerpUnclamped(1.6f, 1f, OzEase.OutBack(ks)); SetAlpha(logo, ks); }
            if (ks > 0.02f && ks < 0.9f && OzSoundV3.Once("menu_logo", introAt)) Sfx("ui_stamp");   // sound_v3
            float ke = OzMotion.T(introAt, OzMotion.Dur(0.28f, true), OzMotion.Reduced ? 0f : 0.45f);
            eyebrow.Alpha = ke; SetAlpha(underline, ke); if (badge30) badge30.Alpha = ke;
            float kf = OzMotion.T(introAt, OzMotion.Dur(0.4f, true), OzMotion.Reduced ? 0f : 0.9f);
            footer.Alpha = kf; if (footer2 != null) footer2.Alpha = kf;
            captionCg.alpha = kf;
        }

        static void SetAlpha(Graphic g, float a) { if (!g) return; var c = g.color; if (Mathf.Abs(c.a - a) > 0.002f) { c.a = a; g.color = c; } }

        void TickViews(float dt)
        {
            float t = OzMotion.T(viewAt, OzMotion.Dur(selectTo > selectFrom ? OzMotion.Long : 0.4f, true));
            selectK = Mathf.Lerp(selectFrom, selectTo, t);
            float kIn = OzEase.OutCubic(OzMotion.T(viewAt, OzMotion.Dur(OzMotion.Medium, true), OzMotion.Reduced ? 0f : 0.08f));
            float kOut = 1f - OzEase.OutCubic(OzMotion.T(viewAt, OzMotion.Dur(OzMotion.Short, true)));
            if (view == View.Select)
            {
                selectCg.alpha = kIn; mainCg.alpha = kOut;
                if (kOut <= 0f && mainRoot.gameObject.activeSelf) mainRoot.gameObject.SetActive(false);
            }
            else if (view == View.Main)
            {
                mainCg.alpha = kIn; selectCg.alpha = kOut;
                if (kOut <= 0f && selectRoot.gameObject.activeSelf) selectRoot.gameObject.SetActive(false);
            }
            TickFactionView(kIn, kOut);                                                                        // k75a: the faction screen fades in / out (and its posters close once it is out)
        }

        void TickItems(float dt)
        {
            float now = OzMotion.Now, lx = OzMenuLayout.MenuX;
            for (int i = 0; i < items.Count; i++)
            {
                var it = items[i];
                bool on = i == focusItem;
                float target = on ? 1f : 0f;
                it.k = it.k < 0 ? target : Mathf.MoveTowards(it.k, target, dt / Mathf.Max(0.001f, OzMotion.Dur(OzMotion.Short)));
                it.wk = Mathf.MoveTowards(it.wk, target, dt / Mathf.Max(0.001f, OzMotion.Dur(OzMotion.Medium)));
                float e = OzEase.OutCubic(it.k);
                // entrance: items slide in from -20 u, 50 ms stagger, after the logo stamp
                float ki = OzEase.OutCubic(OzMotion.T(introAt, OzMotion.Dur(OzMotion.Medium, true), OzMotion.Reduced ? 0f : 0.62f + 0.05f * i));
                float slide = (1f - ki) * -20f;
                // task_menu_version_feedback: a hint that would run under an open side panel stays hidden (it showed through the
                // translucent ROADMAP plate as a ghost line, first seen with the long BUG REPORTS & SUGGESTIONS label)
                bool hideHint = side != Side.None && lx + 12 + it.width32 + OzMenuLayout.HintGap + it.sub.preferredWidth > OzMenuLayout.SideX - 12f;
                float key = e + ki * 10f + it.wk * 100f + (hideHint ? 1000f : 0f);
                if (Mathf.Abs(key - it.shownK) > 0.0005f)
                {
                    it.shownK = key;
                    float y = OzMenuLayout.ItemY0 + OzMenuLayout.ItemStep * i;
                    it.text.FontSize = Mathf.Lerp(OzMenuLayout.ItemSize, OzMenuLayout.ItemHoverSize, e);
                    it.text.Tracking = Mathf.Lerp(0.06f, 0.04f, e);
                    it.text.At(lx + OzMenuLayout.ItemShift * e + slide, y + OzMenuLayout.ItemCapDY, OzH.L, false, 460);
                    it.text.color = OzUi.A(Color.Lerp(OzUi.Ink2, OzUi.Ink, e), ki);
                    it.sub.Alpha = hideHint ? 0f : e * ki;
                    it.sub.rectTransform.anchoredPosition = new Vector2(lx + 12 + it.width32 + OzMenuLayout.HintGap - 8f * (1f - e) + slide, it.sub.rectTransform.anchoredPosition.y);
                    float wk = OzEase.OutCubic(it.wk) * ki;
                    SetAlpha(it.wash, wk);
                    it.wash.rectTransform.anchoredPosition = new Vector2(-24f * (1f - wk), 0f);
                }
            }
            // amber rail marker follows the focused item (x 61 on the stretched backdrop rail)
            var rr = rail.rectTransform;
            float ty = -(OzMenuLayout.ItemY0 + OzMenuLayout.ItemStep * focusItem + OzMenuLayout.RailDY);
            float ny = OzMotion.Reduced ? ty : Mathf.Lerp(rr.anchoredPosition.y, ty, 1f - Mathf.Exp(-dt * 18f));
            rr.anchoredPosition = new Vector2(rr.anchoredPosition.x, ny);
            SetAlpha(rail, OzMotion.T(introAt, OzMotion.Dur(OzMotion.Medium, true), OzMotion.Reduced ? 0f : 0.62f));
        }

        static readonly StringBuilder capSb = new StringBuilder(64);
        int capLevel = -1, capSecs = -1; bool capLive; int stillLogged = -1;
        void TickCaption()
        {
            if (bgLevel < 0) return;
            var p = previews[bgLevel]; bool live = p.ShowingVideo;
            int secs = -1;
            if (CanAlternate && bgFrom < 0)
            {
                double left = live ? p.TimeLeft : stillHold - (OzMotion.Now - bgShownAt);
                secs = Mathf.Max(0, Mathf.CeilToInt((float)left - LoopCutLead));
            }
            if (bgLevel == capLevel && secs == capSecs && live == capLive) return;
            capLevel = bgLevel; capSecs = secs; capLive = live;
            var d = levels[bgLevel];
            captionTitle.Set((live ? "FLYBY · " : "PREVIEW · ") + Theater(d));
            captionChip.text.Set(live ? "LIVE" : "STILL");
            if (!live && stillLogged != bgLevel && OzMotion.Now - bgShownAt > 1.5f) { stillLogged = bgLevel; Debug.LogWarning($"[OpenZ Menu] STILL shown for {d.Id} #{p.ClipIndex + 1}/{p.ClipCount}: {p.StillReason()}"); }   // bundle_exe2_flybys
            if (live) stillLogged = -1;
            captionChip.bg.color = live ? (Color)OzUi.Alert : (Color)OzUi.GM500;
            capSb.Clear();
            if (secs >= 0) { var o = levels[NextFlyby(bgLevel)]; capSb.Append("NEXT · ").Append(Theater(o)).Append(" IN ").Append(UnitInfo.Mmss(secs)); captionSub.Set(OzText.Tab(capSb.ToString())); }
            else captionSub.Set(live ? "PLANET FEED · LOOPING" : "PLANET FEED");
        }

        static readonly Side[] SidePanels = { Side.Options, Side.Controls, Side.Credits, Side.Changes, Side.Roadmap };
        void TickSide()
        {
            float k = OzEase.OutCubic(OzMotion.T(sideAt, OzMotion.Dur(OzMotion.Short, true)));
            foreach (Side s in SidePanels)
            {
                var rt = SideRt(s); var cg = SideCg(s); if (!rt || !cg) continue;
                if (s == side) { cg.alpha = k; rt.localScale = Vector3.one * (Mathf.Lerp(0.96f, 1f, k) * SideScale(s));   /* menu_exe_v1: the options modal at 1.2x */ }
                else if (rt.gameObject.activeSelf)
                {
                    float kc = OzMotion.T(sideAt, OzMotion.Dur(0.1f, true));
                    cg.alpha = Mathf.Min(cg.alpha, 1f - kc);
                    if (kc >= 1f || s != sideClosing) rt.gameObject.SetActive(false);
                }
            }
        }

        void TickCards(float dt) => deck.Tick(dt);

        // ================================================================== deploy + loading (guide 9.16)
        void Deploy()
        {
            if (view != View.Select || hsOpen) return;
            if (!deck.Can(focusCard)) { Sfx("ui_disabled"); return; }
            var d = levels[focusCard];
            if (!Application.CanStreamedLevelBeLoaded(d.Scene))
            {
                Sfx("ui_error");
                errorLine.Set($"{d.Scene.ToUpperInvariant()} IS NOT IN THE BUILD SETTINGS · MENU OPENZ / MENU / SET BUILD ORDER");
                errorUntil = OzMotion.Now + 5f;
                Debug.LogError($"[OpenZ Menu] scene {d.Scene} is not in the build settings (menu OpenZ/Menu/Set Build Order)");
                return;
            }
            if (PlayerPrefs.GetInt("oz_botmatch", 0) == 1) { PlayerPrefs.SetInt("oz_botmatch", 0); Debug.Log("[OpenZ Menu] oz_botmatch was left on by a test: cleared, DEPLOY starts a human vs CPU match"); }
            RecordLaunch(d.Id);
            Sfx("ui_level_start");
            PlayerPrefs.SetInt(OpenZDifficulty.Key, (int)OpenZDifficulty.Level);                              // menu_exe_v1: ZGame reads the key only when it exists (MEDIUM is a default now)
            OzPlayBlue.Arm(d.Id, pbByPlayer);                                                                 // 1.2 item 11: the PLAY AS BLUE box decides the side of this level (before the loading screen's words); only the player's own DEPLOY arms it
            OzLevelStats.Arm(d.Id, pbByPlayer);                                                               // 1.2 item 60: UNIT STATS CUSTOM plays this level with the Unit editor's Custom stats (the text kept as it is now); only the player's own DEPLOY arms it (View/OzLevelStats.cs)
            Debug.Log($"[OpenZ Menu] DEPLOY {d.Id} ({d.Scene}): difficulty {OpenZDifficulty.Label(OpenZDifficulty.Choice)}, head start {(OpenZDifficulty.HeadStartFor(OpenZDifficulty.Choice) ? "ON (+" + OpenZDifficulty.HeadStartCount(d.Id) + " vehicles)" : OpenZDifficulty.HeadStartToggle ? "none on MAYHEM (the saved ON kept)" : "off")}");
            view = View.Loading; loadLevel = focusCard; viewAt = OzMotion.Now;
            if (hotOver?.btn != null) { hotOver.btn.Hovered = false; hotOver.btn.Refresh(); }
            OzGameRecorder.LevelLoading();
            BuildLoading(d);
            for (int i = 0; i < previews.Length; i++) if (i != focusCard) previews[i].Pause();
            loadStartAt = OzMotion.Now; loadShown = 0f; BeginLoadBar(d.Id);                                // 1.5 loading_bar_real_r8
            OzLevelWarm.Prepare(d.Id);                                                                                                                                                                                                      
            loadOp = SceneManager.LoadSceneAsync(d.Scene, LoadSceneMode.Single);
            if (loadOp != null) loadOp.allowSceneActivation = false;
            else { Debug.LogWarning("[OpenZ Menu] async load refused: loading " + d.Scene + " directly"); SceneManager.LoadScene(d.Scene); }
        }

                                                                                           
                                                                                            
        static Texture LoadingStill(string id)
        {
                                                                              
                                                                                    
            if(id=="L01" || id=="L02" || id=="L03" || id=="L04")
            {
                var hero=Resources.Load<Texture2D>($"OpenZ/Loading/{id}_loading_1");
                if(hero)return hero;
            }
            const int Slots = 9;
            string key = "oz_loading_last_" + id;
            int last = PlayerPrefs.GetInt(key, 0);
            var order = new List<int>(Slots);
            for (int k = 1; k <= Slots; k++) if (k != last) order.Add(k);
            for (int i = order.Count - 1; i > 0; i--) { int j = UnityEngine.Random.Range(0, i + 1); int s = order[i]; order[i] = order[j]; order[j] = s; }
            if (last >= 1 && last <= Slots) order.Add(last);                                               // the last one only if nothing else exists
            foreach (int k in order)
            {
                var t = Resources.Load<Texture2D>($"OpenZ/Loading/{id}_loading_{k}");
                if (t == null) continue;
                PlayerPrefs.SetInt(key, k);
                Debug.Log($"[OpenZ Menu] loading still {id}_loading_{k} ({t.width}x{t.height}, last time {(last > 0 ? last.ToString() : "none")})");
                return t;
            }
            return null;
        }

        static readonly string[] Tips = { "WASD / ARROWS SCROLL · WHEEL ZOOMS", "CTRL+1..0 STORES A GROUP · 1..0 RECALLS", "RIGHT-CLICK ORDERS · SHIFT QUEUES" };

        void BuildLoading(OzLevelDef d)
        {
            loadingRoot = Hud.Node("Loading", root); loadingRoot.Fill();
            loadingCg = loadingRoot.gameObject.AddComponent<CanvasGroup>(); loadingCg.alpha = 0f;
            var bed = Hud.Img(loadingRoot, "Bed", OzUi.GM950); bed.rectTransform.Fill();
            var p = previews[focusCard];
            var img = Raw(loadingRoot, "Poster");
            // Every mission has a Blue image. The older randomized loading
            // pool is Red artwork, including on the four desert missions.
            bool blueLoad=OzPlayBlue.Active && OzPlayBlue.ActiveLevel==d.Id;
#if UNITY_EDITOR
            if(OzPlayBlue.PreviewSide.HasValue)blueLoad=OzPlayBlue.PreviewSide.Value;
#endif
            Texture tex = blueLoad ? p.BluePoster :
                p.HasMissionStill || d.Id=="L04" || d.Id=="L16" || d.Id=="L17" ||
                d.Id=="L18" || d.Id=="L20" ? p.LandingPoster : LoadingStill(d.Id);
            Debug.Log($"[OpenZ Menu] loading picture {d.Id} {(blueLoad ? "Blue" : "Red")} {tex?.name} {tex?.width}x{tex?.height}");
            // The dark bed and briefing stay visible if Blue artwork is unavailable.
            if (tex == null && !blueLoad) tex = p.Poster != null ? p.Poster : p.VideoOk ? p.Frame : null;
            // Keep the sun and the crew's feet in frame even on super-wide displays.
            bool temple = blueLoad && p.HasMissionStill && (d.Id == "L13" || d.Id == "L14");
            float inset = d.Id == "L02" || (d.Id == "L01" && blueLoad) || temple
                ? Mathf.Max(0f, (CW - 2.36f * OzLayout.RefH) * .5f) : 0f;
            if (tex != null)
            {
                img.texture = tex;
                img.rectTransform.offsetMin = new Vector2(inset, 0);
                img.rectTransform.offsetMax = new Vector2(-inset, 0);
                img.uvRect = p.LoadingCrop(OzLevelPreview.Cover((float)tex.width / Mathf.Max(1, tex.height), (CW - 2 * inset) / OzLayout.RefH),blueLoad);
                img.color = Color.white;
            }
            var gl = Raw(loadingRoot, "ScrimLeft"); gl.texture = Gradient(true); gl.color = OzUi.A(new Color32(10, 13, 11, 255), (d.Id == "L06" || OzFrontier.Enabled(d.Id) && (OzFrontier.Polar(d.Id) || d.Id=="L10")) ? .69f : .5f);
            gl.rectTransform.anchorMin = new Vector2(inset / CW, 0);
            gl.rectTransform.anchorMax = new Vector2(Mathf.Min(1f, (1100f + inset) / CW), 1f);
            var gb = Raw(loadingRoot, "ScrimBottom"); gb.texture = Gradient(false); gb.color = OzUi.A(new Color32(10, 13, 11, 255), 0.9f);
            gb.rectTransform.anchorMax = new Vector2(1f, 0.54f);
            if (blueLoad && d.Id=="L08" && p.HasMissionStill && CW>2520f)
            {
                // Preserve the full backing under the text through x1024. The
                // squad sits on the lower edge when the window is very wide.
                float u=Mathf.InverseLerp(2520f,3400f,CW)/320f;
                gb.texture=FoundryScrim();
                gb.uvRect=new Rect(-1024f*u,0f,CW*u,1f);
            }
            var vg = Hud.Kit(loadingRoot, "Vignette", "Backdrops/bd_vignette", new OzRect(0, 0, 10, 10), null, Image.Type.Simple); vg.rectTransform.Fill();
            vg.enabled = OzKit.GetSprite("Backdrops/bd_vignette") != null;
            float x = OzMenuLayout.LoadX + inset, w = OzMenuLayout.LoadW;
            var stamp = OzAnniversaryBadge.Build(loadingRoot, x, OzMenuLayout.LoadTop - 46, 11f);
            if (d.Id == "L06" || OzFrontier.Enabled(d.Id))
            {
                // A dark inset between the two brass rules keeps the line legible on sunlit chalk.
                var backing = Hud.Img(stamp.transform, "BadgeInlay", new Color32(15, 17, 15, 160));
                backing.raycastTarget = false;
                backing.rectTransform.Fill();
                backing.rectTransform.offsetMin = new Vector2(41, 1);
                backing.rectTransform.offsetMax = new Vector2(0, -1);
                backing.transform.SetAsFirstSibling();
            }                         // Z turns 30
            Hud.Label(loadingRoot, "Eyebrow", "PREPARING OPERATION L" + d.Number, 12, OzUi.Amber, 0.24f).At(x, OzMenuLayout.LoadTop);
            var ms = OzKit.GetSprite(d.Wordmark);
            if (ms != null)
            {
                float k = OzMenuLayout.LoadCap / 118f;                                                           // stencil masks are cap 118 u at native size
                Hud.Kit(loadingRoot, "Wordmark", d.Wordmark, new OzRect(x, OzMenuLayout.LoadWordY, ms.rect.width * 0.5f * k, ms.rect.height * 0.5f * k), OzUi.Ink, Image.Type.Simple);
            }
            else
            {
                int size = p.HasMissionStill ? (d.Id == "L08" ? 77 : OzFrontier.Enabled(d.Id) ? Mathf.Clamp(882 / Mathf.Max(d.Name.Length,1),66,98) : 96) : d.Id == "L01" || OzDesert.IsNew(d.Id) ? 92 : 132;
                if (d.Id == "L02") size = Mathf.RoundToInt(size * Mathf.Clamp(CW / 1460f, .8f, 1f));
                float commanderOffset=0;
                if (d.Id == "L01" && blueLoad)
                {
                    size = Mathf.RoundToInt(Mathf.Lerp(72f, 82f, Mathf.InverseLerp(1440f,1920f,CW)));
                    commanderOffset = 32f*Mathf.InverseLerp(1680f,2000f,CW);
                }
                float bridgeTitle = d.Id=="L06" && blueLoad ? Mathf.InverseLerp(1690f,1440f,CW) : 0f;
                size -= Mathf.RoundToInt(7 * bridgeTitle);
                // Full-size type exposes adjacent cells when TMP offsets a softened
                // underlay beyond this font's SDF padding. Offset the glyphs in canvas
                // space so each sample stays inside its own atlas cell.
                float titleY = OzMenuLayout.LoadWordY + bridgeTitle * 20f + commanderOffset;
                float shade = size * .036f;
                Hud.Label(loadingRoot, "WordmarkShadow", d.Name, size, new Color(0,0,0,.49f), -.02f, OzStyle.Plain).At(x+shade, titleY+shade);
                Hud.Label(loadingRoot, "Wordmark", d.Name, size, OzUi.Ink, -.02f, OzStyle.Plain).At(x, titleY);
            }
            Hud.Label(loadingRoot, "Goal", blueLoad ? OzSides.FlipColourWords(d.Goal) : TeamColors.Words(d.Goal), 16, OzUi.Ink2, 0.02f).At(x, OzMenuLayout.LoadGoalY, OzH.L, false, 700);
            loadStage = Hud.Label(loadingRoot, "Stage", "LOADING TERRAIN", 14, OzUi.Ink2, 0.12f).At(x, OzMenuLayout.LoadMeterY, OzH.L, false, w);
            loadPct = Hud.Label(loadingRoot, "Pct", "0%", 14, OzUi.Amber, 0.04f).At(x + w, OzMenuLayout.LoadMeterY, OzH.R, false, 120);
            var track = Hud.Node("Bar", loadingRoot).Place(new OzRect(x, OzMenuLayout.LoadBarY, w, OzMenuLayout.LoadBarH));
            var tb = Hud.Kit(track, "Track", "Bars/bar_track", new OzRect(0, 0, w, OzMenuLayout.LoadBarH), null); tb.rectTransform.Fill();
            if (!OzKit.Available) tb.color = OzUi.GM950;
            loadFill = OzKit.Available ? OzKit.FillBar(track, "Fill", "amber") : Hud.Img(track, "Fill", OzUi.Amber);
            loadFill.rectTransform.Fill(); loadFill.type = Image.Type.Filled; loadFill.fillMethod = Image.FillMethod.Horizontal; loadFill.fillAmount = 0f;
            loadTip = Hud.Label(loadingRoot, "Tip", Tips[0], 14, OzUi.Muted, 0.12f).At(x, OzMenuLayout.LoadTipY, OzH.L, false, 900);
            loadingRoot.SetAsLastSibling();
        }

        void TickLoading(float dt)
        {
            float k = OzEase.OutCubic(OzMotion.T(viewAt, OzMotion.Dur(0.3f, true)));
            loadingCg.alpha = k; if (mainCg) mainCg.alpha = Mathf.Min(mainCg.alpha, 1f - k); if (selectCg) selectCg.alpha = Mathf.Min(selectCg.alpha, 1f - k);
            if (musicSrc) musicSrc.volume = MusicFallbackVolume * (1f - k);
            if (k >= 1f) foreach (var p in previews) p?.Pause();                                              // the loading screen shows the still: stop decoding
            float warm = ueLoading ? 1f : OzLevelWarm.Step(levels[loadLevel].Id);                                 // 1.4: the level's own shader list warms on this screen (View/OzLevelWarm.cs); the Unit editor's loading as before
            LoadBarWarm = warm;                                                                              // 1.5 loading_bar_real_r8: the per-frame log's warm column
            if (LoadBarHonest) { TickLoadingHonest(dt, warm); return; }                                      // 1.5 loading_bar_real_r8: the bar below is the one before (LoadBarHonest off)
            float target = Mathf.Min(loadOp == null ? 1f : Mathf.Clamp01(loadOp.progress / 0.9f), warm);
            float minT = Mathf.Clamp01((OzMotion.Now - loadStartAt) / Mathf.Max(0.1f, minLoadingTime));
            loadShown = Mathf.MoveTowards(loadShown, Mathf.Min(target, 0.25f + 0.75f * minT), dt * 1.6f);
            loadFill.fillAmount = loadShown;
            int pct = Mathf.RoundToInt(loadShown * 100f);
            loadPct.Set(OzText.Tab(pct + "%"));
            loadStage.Set(loadShown < 0.48f ? "LOADING TERRAIN" : loadShown < 0.85f ? "DEPLOYING FORCES" : "BRIEFING COMMANDERS");
            OzSoundV3.LoadingStage(loadShown < 0.48f ? 0 : loadShown < 0.85f ? 1 : 2, loadShown, loadSfx ??= LoadSfx);   // sound_v3 (1.5 loading_bar_real_r8: the same sounds, recorded)
            loadTip.Set(Tips[loadShown < 0.48f ? 0 : loadShown < 0.85f ? 1 : 2]);
            LoadBarShown = loadShown; LoadBarLabel = ueLoading ? UeStages[LoadStepOf(loadShown)] : LevelStages[LoadStepOf(loadShown)];                                  
            if (loadOp != null && loadShown >= 0.999f && loadOp.progress >= 0.9f && warm >= 1f && !loadOp.allowSceneActivation)   // 1.4: and the level's warm list done (or capped)
            {
                foreach (var p in previews) p?.Pause();
                LoadBarLetIn = true; LoadBarLetInFrame = Time.frameCount; OzStartSplit.Begin(LoadBarLevel);   // 1.5 loading_bar_real_r8: the long first frame's split (one log line)
                loadOp.allowSceneActivation = true;                                                           // ZGame.Awake reads oz_difficulty and oz_headstart
            }
        }

                                                                                                                                              
                                                                                                                                             
                                                                                                                                             
                                                                                                                                                 
                                                                                                                                           
                                                                                                                                              
                                                                                                                             
                                                                                                                                               
                                                                                                                                               
                                                                                                                                           
                                                                                                                                             
                                                                                                                                           
                                                                                                                                                 
                                                                                                                                             
                                                                                                                                                
                                                                                                                                                
                                                                                                                                      
                                                                                                                            
        public static bool LoadBarHonest = true;
        /// <summary>The bar's value while the level is let in (its long first frame is drawn over this picture); used within 0.5..0.8.</summary>
        public static float LoadBarHold = 0.78f;
        /// <summary>The bar's shares of the scene read and of the level's warm list (together under LoadBarHold).</summary>
        public static float LoadBarShareScene = 0.45f, LoadBarShareWarm = 0.27f;
        /// <summary>The hold's picture is on screen this long (s, and at least two frames) before the level is let in.</summary>
        public static float LoadBarSettleS = 0.25f;
        /// <summary>The bar's fastest rise (share of the bar per second; before 1.6).</summary>
        public static float LoadBarSpeed = 0.9f;
        /// <summary>Once the scene and the warm list are ready and minLoadingTime passed: the rise to the hold, per real second (frames up to 0.25 s,
        /// not the menu's 0.1 s cap), the old bar's speed, so a slow loading screen adds no wait of its own.</summary>
        public static float LoadBarSpeedReady = 1.6f;
                                                                                                                                                                    
        public static float LoadBarReadyCapS = 4f;
        /// <summary>The loading screens started (DEPLOY, UNIT EDITOR) and the bar on the newest one: the Play check and the per-frame log.</summary>
        public static int LoadBarRun { get; private set; }
        public static float LoadBarShown { get; private set; }
        public static string LoadBarLabel { get; private set; } = "";
        public static string LoadBarLevel { get; private set; } = "";
        public static bool LoadBarLetIn { get; private set; }
        public static float LoadBarStartAt { get; private set; } = -1f;
        /// <summary>The level's warm list on the newest loading screen, 0..1 (1 = done, none, capped, or the Unit editor): the log's warm column.</summary>
        public static float LoadBarWarm { get; private set; } = 1f;
        /// <summary>Time.frameCount of the newest loading step tick, of the newest done sound, and of the let-in (-1 = none on this screen).</summary>
        public static int LoadBarTickFrame { get; private set; } = -1;
        public static int LoadBarDoneFrame { get; private set; } = -1;
        public static int LoadBarLetInFrame { get; private set; } = -1;
                                                                                                                                                  
                                                                                                                                           
        public const string LoadHoldTip = "BUILDING THE BATTLEFIELD · A FEW SECONDS", LoadHoldTipUe = "BUILDING THE PLAYGROUND · A FEW SECONDS";
        /// <summary>The tip on the newest loading screen's picture (the per-frame log's HOLD rule).</summary>
        public static string LoadBarTip { get; private set; } = "";
                                                                                                                                                  
                                                                                                                                                    
                                                                                                                
        public static bool LoadBarReleaseHidden = true;
        /// <summary>Hidden flybys released on the newest loading screen before its let-in.</summary>
        public static int LoadBarPreviewsReleased { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetLoadBar()
        {
            LoadBarHonest = true; LoadBarHold = 0.78f; LoadBarShareScene = 0.45f; LoadBarShareWarm = 0.27f; LoadBarSettleS = 0.25f; LoadBarSpeed = 0.9f; LoadBarSpeedReady = 1.6f; LoadBarReadyCapS = 4f;
            LoadBarRun = 0; LoadBarShown = 0f; LoadBarLabel = LoadBarLevel = ""; LoadBarLetIn = false; LoadBarStartAt = -1f;
            LoadBarWarm = 1f; LoadBarTickFrame = LoadBarDoneFrame = LoadBarLetInFrame = -1;
            LoadBarTip = ""; LoadBarReleaseHidden = true; LoadBarPreviewsReleased = 0;
        }

        /// <summary>The loading screen's sounds (OzSoundV3.LoadingStage calls it): the menu's own Sfx, with the frame recorded for the check.</summary>
        void LoadSfx(string id)
        {
            if (id == "ui_confirm") LoadBarDoneFrame = Time.frameCount; else if (id == "ui_count_tick") LoadBarTickFrame = Time.frameCount;
            Sfx(id);
        }

        /// <summary>The step (0 terrain, 1 forces, 2 commanders) whose words, tip and step sound a bar value shows.</summary>
        static int LoadStepOf(float shown) => !LoadBarHonest ? (shown < 0.48f ? 0 : shown < 0.85f ? 1 : 2)
            : shown < 0.40f ? 0 : shown < Mathf.Clamp(LoadBarHold, 0.5f, 0.8f) - 0.0005f ? 1 : 2;

        /// <summary>DEPLOY / UNIT EDITOR, before the scene load: a new loading screen's bar.</summary>
        void BeginLoadBar(string id)
        {
            loadHoldAt = loadReadyAt = -1f; loadLastMoveAt = OzMotion.Now; loadLongestStill = 0f; loadHoldFrames = loadFrames = 0; loadLetIn = false;
            LoadBarRun++; LoadBarShown = 0f; LoadBarLabel = ""; LoadBarLevel = id ?? ""; LoadBarLetIn = false; LoadBarStartAt = Time.realtimeSinceStartup;
            LoadBarWarm = 1f; LoadBarTickFrame = LoadBarDoneFrame = LoadBarLetInFrame = -1;
            LoadBarTip = ""; LoadBarPreviewsReleased = 0; loadGone.Clear();
        }

        /// <summary>r8b: one hidden menu flyby released this frame (see LoadBarReleaseHidden). Never the focus card's (the loading picture may be its
        /// frame), never the menu background's or the one fading out (TickBackground still reads them); only once the loading picture is fully up.</summary>
        void ReleaseHiddenPreview()
        {
            if (!LoadBarReleaseHidden || loadLetIn || previews == null || loadingCg == null || loadingCg.alpha < 0.999f) return;
            for (int i = 0; i < previews.Length; i++)
            {
                var p = previews[i];
                if (p == null || i == focusCard || i == loadLevel || i == bgLevel || i == bgFrom || !loadGone.Add(i)) continue;
                LoadBarPreviewsReleased++;
                try { p.Release(); }                                                                          // the menu's OnDestroy calls it again: a no-op then
                catch (System.Exception e) { Debug.LogWarning("[OpenZ LoadBar] hidden flyby " + i + " not released early (the menu's teardown releases it): " + e.Message); }
                return;                                                                                       // one a frame: every loading frame stays short
            }
        }

        void TickLoadingHonest(float dt, float warm)
        {
            loadFrames++;
            ReleaseHiddenPreview();                                                                         // r8b: the menu's teardown out of the level's first frame
            float hold = Mathf.Clamp(LoadBarHold, 0.5f, 0.8f);
            bool ready = (loadOp == null || loadOp.progress >= 0.9f) && warm >= 1f;                          // as before: the scene read and the warm list (capped) done
            float minT = Mathf.Clamp01((OzMotion.Now - loadStartAt) / Mathf.Max(0.1f, minLoadingTime));
            if (ready && minT >= 1f && loadReadyAt < 0f) loadReadyAt = OzMotion.Now;                         // the ready cap counts from the minimum time too (a check may hold the screen longer)
            float sceneK = loadOp == null ? 1f : Mathf.Clamp01(loadOp.progress / 0.9f);
            float real = Mathf.Min(LoadBarShareScene * sceneK + LoadBarShareWarm * Mathf.Clamp01(warm), hold - 0.02f);
            float to = Mathf.Min(ready ? hold : real, hold * (0.3f + 0.7f * minT));                            // the minimum time as before: no hold before minLoadingTime
            float rise = ready && minT >= 1f ? Mathf.Min(Time.unscaledDeltaTime, 0.25f) * Mathf.Max(LoadBarSpeed, LoadBarSpeedReady)   // ready: the last stretch by real time (a slow PC adds no wait)
                                             : dt * LoadBarSpeed;
            float was = loadShown;
            if (!loadLetIn) loadShown = Mathf.Max(loadShown, Mathf.MoveTowards(loadShown, to, rise));        // never back
            if (loadShown > was + 0.00001f) loadLastMoveAt = OzMotion.Now;
            else loadLongestStill = Mathf.Max(loadLongestStill, OzMotion.Now - loadLastMoveAt);
            bool atHold = ready && loadShown >= hold - 0.0005f;
            if (atHold) { if (loadHoldAt < 0f) loadHoldAt = OzMotion.Now; loadHoldFrames++; }
            int step = LoadStepOf(loadShown);
            loadFill.fillAmount = loadShown;
            loadPct.Set(OzText.Tab(Mathf.RoundToInt(loadShown * 100f) + "%"));
            loadStage.Set(LevelStages[step]);
            bool waitWords = loadHoldAt >= 0f;                                                                                                                                          
            loadTip.Set(waitWords ? LoadHoldTip : Tips[step]);
            LoadBarShown = loadShown; LoadBarLabel = ueLoading ? UeStages[step] : LevelStages[step];
            LoadBarTip = ueLoading ? (waitWords ? LoadHoldTipUe : UeTips[step]) : (waitWords ? LoadHoldTip : Tips[step]);
            bool held = loadOp != null && !loadOp.allowSceneActivation;
            bool settled = held && atHold && loadHoldFrames >= 2 && OzMotion.Now - loadHoldAt >= LoadBarSettleS;
            bool capped = held && loadReadyAt >= 0f && OzMotion.Now - loadReadyAt >= LoadBarReadyCapS;                                                                   
            bool letNow = !loadLetIn && (settled || capped);
            OzSoundV3.LoadingStage(step, (letNow || loadLetIn) ? 1f : loadShown, loadSfx ??= LoadSfx);       // sound_v3: each step's tick with its words; the done sound on the let-in frame only (as before)
            if (!letNow) return;
            if (previews != null) foreach (var p in previews) p?.Pause();
            loadLetIn = true; LoadBarLetIn = true; LoadBarLetInFrame = Time.frameCount;
            Debug.Log(FormattableString.Invariant($"[OpenZ LoadBar] {LoadBarLevel}: the level is let in at {Mathf.RoundToInt(loadShown * 100f)} % ({LoadBarLabel}) {Time.realtimeSinceStartup - LoadBarStartAt:0.00} s after the click, ")
                      + FormattableString.Invariant($"{loadFrames} loading frames, the bar's longest still stretch {loadLongestStill:0.00} s{(settled ? "" : ", by the ready cap")}; its first frame is drawn over this picture; ")
                      + FormattableString.Invariant($"hidden menu flybys released before the let-in {LoadBarPreviewsReleased}"));   // dots on every PC (the reader's format)
            OzStartSplit.Begin(LoadBarLevel);                                                                 // 1.5 loading_bar_real_r8: the long first frame's split (one log line)
            loadOp.allowSceneActivation = true;                                                               // ZGame.Awake reads oz_difficulty and oz_headstart
        }

        // ================================================================== quit
        void Quit()
        {
            PlayerPrefs.Save();
            Debug.Log("[OpenZ Menu] QUIT");
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            OzQuit.Request("main menu QUIT");                                                                                                                                                                 
#endif
        }

        // ================================================================== sound (AudioDirector when imported, else plain clips)
        static PropertyInfo directorI; static bool dirLooked;
        static bool DirectorLive
        {
            get
            {
                if (!dirLooked)
                {
                    dirLooked = true;
                    foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
                    {
                        var t = asm.GetType("OpenZ.AudioDirector"); if (t == null) continue;
                        directorI = t.GetProperty("I", BindingFlags.Public | BindingFlags.Static); break;
                    }
                }
                return directorI != null && directorI.GetValue(null) is UnityEngine.Object o && o;
            }
        }

        AudioSource sfxSrc, musicSrc;
        readonly Dictionary<string, AudioClip> clipCache = new Dictionary<string, AudioClip>();
        float lastSfxAt; string lastSfx;

        void Sfx(string id)
        {
            if (id == lastSfx && OzMotion.Now - lastSfxAt < 0.04f) return;                                  // one event per frame burst
            lastSfx = id; lastSfxAt = OzMotion.Now;
            if (DirectorLive) { OzSfx.Ui(id); return; }
            string[] paths; float vol;
            switch (id)
            {
                case "ui_hover": case "ui_slider_tick": paths = new[] { "OpenZ/Audio/Sfx/sd_ui_hover" }; vol = 0.25f; break;
                case "ui_level_start": paths = new[] { "OpenZ/Audio/Sfx/sd_ui_menu_start", "OpenZ/Sfx/enter" }; vol = 0.4f; break;
                case "ui_panel_open": paths = new[] { "OpenZ/Audio/Sfx/sd_ui_panel_open", "OpenZ/Sfx/enter" }; vol = 0.22f; break;
                case "ui_panel_close": case "ui_menu_back": paths = new[] { "OpenZ/Audio/Sfx/sd_ui_panel_close", "OpenZ/Sfx/enter" }; vol = 0.18f; break;
                default: paths = new[] { "OpenZ/Sfx/enter" }; vol = 0.22f; break;
            }
            AudioClip clip = null;
            foreach (var p in paths)
            {
                if (!clipCache.TryGetValue(p, out clip)) { clip = Resources.Load<AudioClip>(p); clipCache[p] = clip; }
                if (clip != null) break;
            }
            if (clip == null) return;
            if (!sfxSrc) { sfxSrc = gameObject.AddComponent<AudioSource>(); sfxSrc.playOnAwake = false; sfxSrc.spatialBlend = 0f; sfxSrc.ignoreListenerPause = true; }
            sfxSrc.PlayOneShot(clip, vol * OzUiVolume.MenuFallbackGain(OzAudio.EffectsLin(PlayerPrefs.GetFloat("oz_vol_effects", 1f))));   // 1.6 kit audio16_ui_volume: no director: INTERFACE (oz_vol_ui), was EFFECTS
        }

        float MusicFallbackVolume => 0.35f * PlayerPrefs.GetFloat("oz_vol_music", 1f);

        /// <summary>Menu music without the audio director: the M1 menu track from Resources when it is there.</summary>
        void StartMusicFallback()
        {
            if (DirectorType) return;
            if (PlayerPrefs.GetInt("oz_music", 1) == 0) return;                                           // music toggle off (-take)
            AudioClip clip = null;
            foreach (var n in new[] { "OpenZ/Audio/Music/M1_menu_Brass_Tactics", "OpenZ/Audio/Music/M1_menu_Servo_Sergeant" }) { clip = Resources.Load<AudioClip>(n); if (clip) break; }
            if (!clip) return;
            musicSrc = gameObject.AddComponent<AudioSource>();
            musicSrc.clip = clip; musicSrc.loop = true; musicSrc.spatialBlend = 0f; musicSrc.volume = MusicFallbackVolume; musicSrc.Play();
        }

        static bool DirectorType { get { var _ = DirectorLive; return directorI != null; } }
    }
}

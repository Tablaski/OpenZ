using System;
using OpenZ.Sim;
using OpenZ.Multiplayer;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace OpenZ
{
    /// <summary>OpenZ kit profile picker for standalone tools; multiplayer profiles remain lobby-owned.</summary>
    public sealed class OzBehaviorOptions : MonoBehaviour
    {
        static OzBehaviorOptions instance;
        static int closedFrame = -1;
        bool choosingCustom;
        public static bool CapturesInput => instance || closedFrame == Time.frameCount;
        public static void Show(ZBehaviorFamily family, Action changed = null)
            => ShowGaming();

        internal static void ShowGaming() => Open(options => options.BuildGaming());

        static void Open(Action<OzBehaviorOptions> build)
        {
            if (Multiplayer.DuelRuntime.Active) return;
            Dismiss();
            var go = new GameObject("OpenZ-VK profile picker", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster)) { layer = 5 };
            instance = go.AddComponent<OzBehaviorOptions>();
            DontDestroyOnLoad(go);
            build(instance);
            OzSfx.Ui("ui_panel_open");
        }
        public static void Dismiss()
        {
            if (!instance) return;
            closedFrame = Time.frameCount;
            instance.gameObject.SetActive(false);
            Destroy(instance.gameObject);
            instance = null;
        }
        void Update()
        {
            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
            { OzSfx.Ui("ui_cancel"); Close(); }
        }
        void Close() { if (choosingCustom) { choosingCustom = false; BuildGamingTab(); } else Dismiss(); }
        void OnDestroy() { if (instance == this) instance = null; }
        RectTransform Sheet()
        {
            var canvas = GetComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 1150;
            var scaler = GetComponent<CanvasScaler>(); scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080); scaler.matchWidthOrHeight = 1;
            if (!EventSystem.current)
            {
                var events = new GameObject("Profile picker input", typeof(EventSystem), typeof(InputSystemUIInputModule));
                events.transform.SetParent(transform, false); events.GetComponent<InputSystemUIInputModule>().AssignDefaultActions();
            }
            var scrim = Hud.Img(transform, "Scrim", OzUi.A(OzUi.GM950, .9f)); scrim.rectTransform.Fill(); scrim.raycastTarget = true;
            var panel = Hud.Node("Profile panel", transform); panel.TL(410, 218, 1100, 611);
            var back = Hud.Img(panel, "Background", OzUi.GM950); back.rectTransform.Fill(); back.raycastTarget = true;
            Hud.Plate(panel, "md", 0, OzForkOptions.Brand);
            var logo = Resources.Load<Sprite>("OpenZ/Kit/Wordmarks/wm_openz_vk_menu");
            if (logo) { var image = Hud.Img(panel, "OpenZ-VK logo", Color.white); image.sprite = logo; image.preserveAspect = true; image.rectTransform.TL(26, 18, 220, 72); image.raycastTarget = false; }
            return panel;
        }

        enum GamingTab { Combat, Radar, MatchStart, Ai, Debug }

        GamingTab tab;
        RectTransform panel, content;

        void BuildGaming()
        {
            panel = Sheet();
            Hud.Label(panel, "Title", "GAMING OPTIONS · SOLO", 30, OzForkOptions.Accent).At(275, 35, OzH.L, false, 785);
            BuildGamingTab();
        }

        void BuildGamingTab()
        {
            if (content)
            {
                content.gameObject.SetActive(false);
                Destroy(content.gameObject);
            }
            content = Hud.Node("Gaming options", panel);
            content.Fill();
            bool combat = tab == GamingTab.Combat;
            panel.TL(410, combat ? 170 : 218, 1100, combat ? 713 : 611);
            Tab(GamingTab.Combat, "COMBAT");
            Tab(GamingTab.Radar, "RADAR");
            Tab(GamingTab.MatchStart, "MATCH START");
            Tab(GamingTab.Ai, "AI 2026");
            Tab(GamingTab.Debug, "DEBUG");
            MakeButton(content, "CLOSE", "CLOSE", 28, combat ? 644 : 542, 1044, 46, Dismiss);

            switch (tab)
            {
                case GamingTab.Combat: BuildCombat(); break;
                case GamingTab.Radar: BuildRadar(); break;
                case GamingTab.MatchStart: BuildMatchStart(); break;
                case GamingTab.Ai: BuildAi(); break;
                case GamingTab.Debug: BuildDebug(); break;
            }

            void Tab(GamingTab value, string label)
            {
                MakeButton(content, label, label, 28 + (int)value * 210, 105, 204, 42, () =>
                {
                    if (tab == value && !choosingCustom) return;
                    tab = value;
                    choosingCustom = false;
                    BuildGamingTab();
                }, selected: tab == value);
            }
        }

        void BuildCombat()
        {
            const int width = 297, helpX = 355;
            string tanks = OzBehaviorLibrary.SelectedId(ZBehaviorFamily.Tanks);
            string robots = OzBehaviorLibrary.SelectedId(ZBehaviorFamily.Robots);
            var customs = OzBehaviorLibrary.AvailableCustomProfiles();
            var activeCustom = customs.Find(profile => profile.Matches(tanks, robots));
            bool legacy = (tanks != "native" || robots != "native") &&
                (tanks != ZBehaviorProfile.ExperimentalDodgeId || robots != "native");
            ProfileButton("OPENZ", "native", 198, "Use standard OpenZ combat behavior.", false);
            ProfileButton("OPENZ-VK", ZBehaviorProfile.ExperimentalDodgeId, 254, OzBehaviorLibrary.SmartDodgingHelp, true);
            MakeButton(content, "Custom profiles", "CUSTOM" +
                (activeCustom == null ? "" : " · " + activeCustom.Name) + (customs.Count > 0 ? "  v" : ""),
                28, 310, width, 45, () => { choosingCustom = !choosingCustom; BuildGamingTab(); },
                selected: activeCustom != null, enabled: customs.Count > 0);
            string help = customs.Count == 0 ? "Save a profile in Unit Editor > Dynamics to use it here." :
                "Choose a saved combat profile.";
            Hud.Label(content, "Custom help", help, 18, OzUi.Ink).At(helpX, 326, OzH.L, false, 717);
            if (legacy && activeCustom == null)
                Hud.Label(content, "Legacy selection", "Your earlier combat settings remain active.", 15, OzUi.Muted)
                    .At(helpX, 350, OzH.L, false, 717);

            Divider(378);
            Hud.Label(content, "1996 move setting", OzBattleOptions.MoveSpeed1996Label, 18, OzForkOptions.Accent)
                .At(28, 415, OzH.L, false, 304);
            Toggle("1996 move", "OFF", "ON", 403, !OzBattleOptions.MoveSpeed1996, off => OzBattleOptions.MoveSpeed1996 = !off);
            Hud.Label(content, "1996 move help", OzBattleOptions.MoveSpeed1996Help, 17, OzUi.Ink).Body(533, 404, 539);

            Hud.Label(content, "Fort defense setting", DuelRules.FortDefenseLabel, 18, OzForkOptions.Accent)
                .At(28, 484, OzH.L, false, 304);
            Toggle("Fort defense", DuelRules.FortDefenseName(false), DuelRules.FortDefenseName(true),
                472, !OzBattleOptions.SoloOpenZFortDefense, classic => OzBattleOptions.SoloOpenZFortDefense = !classic);
            Hud.Label(content, "Fort defense help", OzBattleOptions.FortDefenseHelp, 17, OzUi.Ink).Body(533, 473, 539);

            Hud.Label(content, "Fort turret replacement setting", OzBattleOptions.ReplaceFortTurretsLabel, 18, OzForkOptions.Accent)
                .At(28, 538, OzH.L, false, 304);
            Toggle("Fort turret replacement", "OFF", "ON", 526, !OzBattleOptions.SoloReplaceFortTurrets,
                off => OzBattleOptions.SoloReplaceFortTurrets = !off);
            Hud.Label(content, "Fort turret replacement help", OzBattleOptions.ReplaceFortTurretsHelp, 17, OzUi.Ink).Body(533, 527, 539);

            Hud.Label(content, "Howitzer unprecision setting", DuelRules.HowitzerUnprecisionLabel, 18, OzForkOptions.Accent)
                .At(28, 594, OzH.L, false, 304);
            var spread = OzBattleOptions.ReadHowitzerUnprecision(OzBattleOptions.SoloHowitzerKey);
            for (int i = 0; i < OzBattleOptions.HowitzerLevels.Length; i++)
            {
                var value = OzBattleOptions.HowitzerLevels[i];
                MakeButton(content, "Howitzer unprecision " + value, DuelRules.HowitzerSpreadName(value).ToUpperInvariant(),
                    347 + 98 * i, 582, 92, 40, () =>
                    {
                        OzBattleOptions.SaveHowitzerUnprecision(OzBattleOptions.SoloHowitzerKey, value);
                        PlayerPrefs.Save();
                        BuildGamingTab();
                    }, selected: value == spread, fontSize: 16);
            }
            Hud.Label(content, "Howitzer unprecision help", OzBattleOptions.HowitzerUnprecisionHelp, 17, OzUi.Ink)
                .Body(753, 583, 319);

            if (choosingCustom && customs.Count > 0)
            {
                var viewport = Hud.Node("Saved combat profiles", content);
                viewport.TL(28, 357, width + 8, Mathf.Min(181, customs.Count * 52 + 8));
                viewport.gameObject.AddComponent<RectMask2D>();
                viewport.gameObject.AddComponent<Image>().color = OzUi.GM950;
                var rows = Hud.Node("Profiles", viewport);
                rows.TL(0, 0, width + 8, customs.Count * 52 + 8);
                var scroll = viewport.gameObject.AddComponent<ScrollRect>();
                scroll.viewport = viewport;
                scroll.content = rows;
                scroll.horizontal = false;
                scroll.movementType = ScrollRect.MovementType.Clamped;
                for (int i = 0; i < customs.Count; i++)
                {
                    var profile = customs[i];
                    MakeButton(rows, "Profile " + i, profile.Name, 4, 4 + i * 52, width, 46,
                        () => Select(profile), selected: profile == activeCustom);
                }
            }

            void Select(OzBehaviorLibrary.CombatProfile profile)
            {
                OzBehaviorLibrary.SelectCombat(profile);
                choosingCustom = false;
                BuildGamingTab();
            }

            void ProfileButton(string label, string id, int y, string description, bool experimental)
            {
                bool selected = tanks == id && robots == "native";
                var button = MakeButton(content, label, label, 28, y, width, 45,
                    () => Select(OzBehaviorLibrary.Standard(experimental)), selected: selected);
                if (experimental)
                {
                    OzBehaviorLibrary.ExperimentalIcon(button.Rt, 38, 12, selected ? OzUi.GM950 : OzUi.Ink);
                    Hud.Label(content, label + " help", description, 18, OzUi.Ink).Body(helpX, y + 3, 717);
                }
                else Hud.Label(content, label + " help", description, 18, OzUi.Ink).At(helpX, y + 16, OzH.L, false, 717);
            }
        }

        void BuildAi()
        {
            Hud.Label(content, "Zod initial rush setting", OzBattleOptions.AiInitialRushLabel, 17, OzForkOptions.Accent)
                .At(28, 225, OzH.L, false, 304);
            Toggle("Zod initial rush", "ON", "OFF", 213, OzBattleOptions.AiInitialRush, value => OzBattleOptions.AiInitialRush = value);
            Hud.Label(content, "Zod initial rush help", "For two minutes, Zod reads enemy routes to secure neutral flags and equipment.", 17, OzUi.Ink)
                .Body(533, 213, 539);
            Hud.Label(content, "AI 2026 mission continuity setting", OzBattleOptions.AiMissionContinuityLabel, 17, OzForkOptions.Accent)
                .At(28, 283, OzH.L, false, 304);
            Toggle("AI 2026 mission continuity", "ON", "OFF", 271, OzBattleOptions.AiMissionContinuity,
                value => OzBattleOptions.AiMissionContinuity = value);
            Hud.Label(content, "AI 2026 mission continuity help",
                "Keep viable missions for at least 20 seconds and review idle units and unneeded guards every five seconds.", 17, OzUi.Ink)
                .Body(533, 271, 539);
        }

        void BuildRadar()
        {
            Hud.Label(content, "Radar", "WHEN YOU HAVE NO WORKING RADAR", 22, OzForkOptions.Accent).At(28, 197, OzH.L, false, 1044);
            for (int i = 0; i <= (int)RadarLossRule.FogAndZoom; i++)
            {
                var rule = (RadarLossRule)i;
                int y = 232 + i * 63;
                MakeButton(content, "Radar " + rule, OzBattleOptions.RadarName(rule), 28, y, 297, 47,
                    () => { OzBattleOptions.SoloRadar = rule; BuildGamingTab(); }, selected: OzBattleOptions.SoloRadar == rule);
                Hud.Label(content, "Radar help " + rule, OzBattleOptions.RadarTip(rule), 18, OzUi.Ink)
                    .At(355, y + 16, OzH.L, false, 717);
            }
        }

        void BuildMatchStart()
        {
            Hud.Label(content, "Opening orders", OzBattleOptions.OpeningOrdersLabel, 22, OzForkOptions.Accent).At(28, 200, OzH.L, false, 310);
            Hud.Label(content, "Opening orders help",
                "Give orders before the battle begins. Units stay still and the match clock waits until the countdown ends.",
                18, OzUi.Ink).Body(355, 196, 717);
            var opening = Hud.Node("Opening orders slider", content);
            opening.TL(355, 245, 717, 100);
            DuelMenus.LobbySlider(opening, "Opening orders seconds", 0, 38, 717, 0, DuelRules.MaxPlanningSeconds,
                OzBattleOptions.SoloOpeningOrders, "Off · 0 s", DuelRules.MaxPlanningSeconds + " s",
                value => value == 0 ? "OFF" : value + " s", 625, true, value => OzBattleOptions.SoloOpeningOrders = value);

            Divider(369);
            Hud.Label(content, "Player balancing setting", OzBattleOptions.PlayerBalancingLabel, 18, OzForkOptions.Accent)
                .At(28, 408, OzH.L, false, 304);
            Toggle("Player balancing", "OFF", "ON", 396, !OzBattleOptions.SoloPlayerBalancing,
                off => OzBattleOptions.SoloPlayerBalancing = !off);
            Hud.Label(content, "Player balancing help",
                "Balance access to neutral equipment and limit larger AI 2026 armies while keeping their guns. Default ON for AI 2026, OFF for AI 1996.", 17, OzUi.Ink).Body(533, 398, 539);
        }

        void BuildDebug()
        {
            Hud.Label(content, "Debug automatic start", OzBattleOptions.AutoDebugLabel, 18, OzForkOptions.Accent)
                .At(28, 225, OzH.L, false, 304);
            Toggle("Auto debug", "YES", "NO", 213, OzBattleOptions.AutoDebug, value => OzBattleOptions.AutoDebug = value);
            Hud.Label(content, "Debug automatic start help", OzBattleOptions.AutoDebugHelp, 17, OzUi.Ink).Body(533, 215, 539);
            Hud.Label(content, "Debug replay recording", OzBattleOptions.DebugReplayLabel, 18, OzForkOptions.Accent)
                .At(28, 300, OzH.L, false, 304);
            Toggle("Debug replay", "ON", "OFF", 288, OzBattleOptions.DebugReplayRecording, value => OzBattleOptions.DebugReplayRecording = value);
            Hud.Label(content, "Debug replay recording help", OzBattleOptions.DebugReplayHelp, 17, OzUi.Ink).Body(533, 290, 539);
        }

        void Divider(int y)
        {
            var line = Hud.Img(content, "Divider", OzUi.A(OzUi.Ink, .18f));
            line.rectTransform.TL(28, y, 1044, 1);
            line.raycastTarget = false;
        }

        void Toggle(string name, string left, string right, int y, bool leftSelected, Action<bool> save)
        {
            MakeButton(content, name + " " + left, left, 355, y, 76, 40, () => Change(true), selected: leftSelected);
            MakeButton(content, name + " " + right, right, 441, y, 76, 40, () => Change(false), selected: !leftSelected);

            void Change(bool selectLeft)
            {
                if (selectLeft == leftSelected) return;
                save(selectLeft);
                BuildGamingTab();
            }
        }

        static HudButton MakeButton(Transform parent, string name, string label, float x, float y, float width, float height, Action action,
            bool selected = false, bool enabled = true, float fontSize = 19)
        {
            var kit = HudButton.Make(parent, name, label, new Vector2(width, height), HudButtonKind.Large, fontSize, .05f,
                selected ? HudButtonStyle.Primary : HudButtonStyle.Normal);
            kit.Rt.TL(x, y, width, height); kit.Bg.raycastTarget = true;
            var button = kit.Rt.gameObject.AddComponent<Button>();
            button.targetGraphic = kit.Bg;
            button.transition = Selectable.Transition.None;
            button.interactable = kit.Interactable = enabled;
            kit.Refresh();
            button.onClick.AddListener(() => action());
            return kit;
        }
    }
}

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

        enum GamingTab { Combat, Profiles, Radar, MatchStart }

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
            int closeY = tab == GamingTab.Combat ? 894 : 542;
            int height = closeY + 69;
            panel.TL(410, (1080 - height) / 2, 1100, height);
            Tab(GamingTab.Combat, "COMBAT");
            Tab(GamingTab.Profiles, "DODGING");
            Tab(GamingTab.Radar, "RADAR");
            Tab(GamingTab.MatchStart, "MATCH START");
            MakeButton(content, "CLOSE", "CLOSE", 28, closeY, 1044, 46, Dismiss);

            switch (tab)
            {
                case GamingTab.Combat: BuildCombat(); break;
                case GamingTab.Profiles: BuildProfiles(); break;
                case GamingTab.Radar: BuildRadar(); break;
                case GamingTab.MatchStart: BuildMatchStart(); break;
            }

            void Tab(GamingTab value, string label)
            {
                MakeButton(content, label, label, 28 + (int)value * 262, 105, 258, 42, () =>
                {
                    if (tab == value && !choosingCustom) return;
                    tab = value;
                    choosingCustom = false;
                    BuildGamingTab();
                }, selected: tab == value, fontSize: 17);
            }
        }

        int RuleRow(int index, string name, string label, string help)
        {
            int y = 175 + index * 105;
            if (index > 0) Divider(y - 14);
            Hud.Label(content, name, label, 18, OzForkOptions.Accent, style: OzStyle.Plain)
                .At(28, y + 20, OzH.L, true, 630);
            Hud.Label(content, name + " help", help, 17, OzUi.Ink).Body(28, y + 48, 1044);
            return y;
        }

        void BuildCombat()
        {
            int y = RuleRow(0, "1996 move setting", OzBattleOptions.MoveSpeed1996Label, OzBattleOptions.MoveSpeed1996Help);
            Toggle("1996 move", "OFF", "ON", y, !OzBattleOptions.MoveSpeed1996, off => OzBattleOptions.MoveSpeed1996 = !off);

            y = RuleRow(1, "Fort defense setting", DuelRules.FortDefenseLabel, OzBattleOptions.FortDefenseHelp);
            Toggle("Fort defense", DuelRules.FortDefenseName(false), DuelRules.FortDefenseName(true),
                y, !OzBattleOptions.SoloOpenZFortDefense, classic => OzBattleOptions.SoloOpenZFortDefense = !classic);

            y = RuleRow(2, "Fort turret replacement setting", OzBattleOptions.ReplaceFortTurretsLabel, OzBattleOptions.ReplaceFortTurretsHelp);
            Toggle("Fort turret replacement", "OFF", "ON", y, !OzBattleOptions.SoloReplaceFortTurrets,
                off => OzBattleOptions.SoloReplaceFortTurrets = !off);

            y = RuleRow(3, "Fort missile restriction", OzBattleOptions.NoFortMissilesLabel, OzBattleOptions.NoFortMissilesHelp);
            Toggle("Fort missile restriction", "OFF", "ON", y, !OzBattleOptions.SoloNoFortMissiles,
                off => OzBattleOptions.SoloNoFortMissiles = !off);

            y = RuleRow(4, "Fort missile reload setting", OzBattleOptions.FortMissileNerf1996Label, OzBattleOptions.FortMissileNerf1996Help);
            Toggle("Fort missile reload", "OFF", "ON", y, !OzBattleOptions.FortMissileNerf1996(OzBattleOptions.SoloFortMissileNerf1996Key),
                off => OzBattleOptions.SaveFortMissileNerf1996(OzBattleOptions.SoloFortMissileNerf1996Key, !off));

            y = RuleRow(5, "Howitzer unprecision setting", DuelRules.HowitzerUnprecisionLabel, OzBattleOptions.HowitzerUnprecisionHelp);
            int ghillieY = RuleRow(6, "Ghillie setting", DuelRules.SniperGhillieLabel, OzForkOptions.GhillieSummary);
            Toggle(DuelRules.SniperGhillieLabel, "OFF", "ON", ghillieY, PlayerPrefs.GetInt("oz_vk_ghillie", 0) == 0,
                off => { PlayerPrefs.SetInt("oz_vk_ghillie", off ? 0 : 1); PlayerPrefs.Save(); });
            var spread = OzBattleOptions.ReadHowitzerUnprecision(OzBattleOptions.SoloHowitzerKey);
            for (int i = 0; i < OzBattleOptions.HowitzerLevels.Length; i++)
            {
                var value = OzBattleOptions.HowitzerLevels[i];
                MakeButton(content, "Howitzer unprecision " + value, DuelRules.HowitzerSpreadName(value).ToUpperInvariant(),
                    686 + 98 * i, y, 92, 40, () =>
                    {
                        OzBattleOptions.SaveHowitzerUnprecision(OzBattleOptions.SoloHowitzerKey, value);
                        PlayerPrefs.Save();
                        BuildGamingTab();
                    }, selected: value == spread, fontSize: 16);
            }
        }

        void BuildProfiles()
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

            if (choosingCustom && customs.Count > 0)
            {
                var viewport = Hud.Node("Saved combat profiles", content);
                viewport.TL(28, 357, width + 8, Mathf.Min(165, customs.Count * 52 + 8));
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
                    button.Label.FillParent(OzH.C, 74f, 4f, 74f, 4f, width);
                    OzBehaviorLibrary.ExperimentalIcon(button.Rt, 38, 12, selected ? OzUi.GM950 : OzUi.Ink);
                    Hud.Label(content, label + " help", description, 18, OzUi.Ink).Body(helpX, y + 3, 717);
                }
                else Hud.Label(content, label + " help", description, 18, OzUi.Ink).At(helpX, y + 22.5f, OzH.L, true, 717);
            }
        }

        void BuildRadar()
        {
            Hud.Label(content, "Radar", "WHEN YOU HAVE NO WORKING RADAR", 22, OzForkOptions.Accent).At(28, 197, OzH.L, false, 1044);
            for (int i = 0; i <= (int)RadarLossRule.FogAndZoom; i++)
            {
                var rule = (RadarLossRule)i;
                bool selected = OzBattleOptions.SoloRadar == rule;
                var card = MakeButton(content, "Radar " + rule, "", 28 + 528 * (i % 2), 226 + 156 * (i / 2), 516, 144,
                    () => { OzBattleOptions.SoloRadar = rule; BuildGamingTab(); }, selected: selected);
                DuelMenus.DrawRadarExample(card.Rt, rule, 516, 144, selected ? OzForkOptions.Accent : OzUi.Ink);
            }
        }

        internal static void ShowAiHelp() => Open(options =>
        {
            options.panel = options.Sheet();
            options.panel.TL(410, 214, 1100, 652);
            Hud.Label(options.panel, "Title", "AI HELP · SOLO", 30, OzForkOptions.Accent).At(275, 35, OzH.L, false, 785);
            options.BuildAiHelp();
        });

        void BuildAiHelp()
        {
            if (content)
            {
                content.gameObject.SetActive(false);
                Destroy(content.gameObject);
            }
            content = Hud.Node("Solo AI help", panel);
            content.Fill();
            Hud.Label(content, "Idle units", "IDLE UNITS", 20, OzUi.Amber).At(28, 113);
            Hud.Label(content, "Idle instructions",
                "OFF leaves units under your control. Choose 15 or 30 seconds to let the AI give idle units orders. A warning appears 5 seconds beforehand. Give your own order to take over.",
                18, OzUi.Ink).Body(28, 151, 1044);
            Divider(278);
            Hud.Label(content, "Capture", "BEFORE AN ENEMY CAPTURES A FACTORY", 20, OzUi.Amber).At(28, 300);
            Hud.Label(content, "Capture instructions",
                "OFF leaves production unchanged. REPLACE WEAK BUILD swaps grunts, jeeps or gatlings for a stronger unit and clears the queue. CANCEL PRODUCTION stops the build and clears the queue.",
                18, OzUi.Ink).Body(28, 338, 1044);
            var tip = Hud.Label(content, "AI help tooltip", "", 18, OzUi.Ink).Body(28, 497, 1044);
            string[] labels = { "OFF", "REPLACE WEAK BUILD", "CANCEL PRODUCTION" };
            for (int i = 0; i < 3; i++)
            {
                int idle = i * 15;
                Option(OzBattleOptions.SoloIdleKey, idle, idle == 0 ? "OFF" : $"AFTER {idle} s",
                    i, 212, OzBattleOptions.SoloIdle == idle, DuelMenus.IdleTip(idle));
                Option(OzBattleOptions.SoloCaptureKey, i, labels[i], i, 414,
                    OzBattleOptions.SoloCapture == i, DuelMenus.CaptureTip(i));
            }
            MakeButton(content, "Close AI Help", "CLOSE", 28, 580, 1044, 46, Dismiss);
            void Option(string key, int value, string label, int column, int y, bool active, string help)
            {
                var button = MakeButton(content, key + value, label, 28 + column * 352, y, 340, 50, () =>
                {
                    if (active) return;
                    PlayerPrefs.SetInt(key, value);
                    PlayerPrefs.Save();
                    BuildAiHelp();
                }, selected: active, fontSize: 17);
                button.Rt.gameObject.AddComponent<DuelLobbyTooltip>().Configure(tip, help);
            }
        }

        void BuildMatchStart()
        {
            Hud.Label(content, "Opening orders", OzBattleOptions.OpeningOrdersLabel, 22, OzForkOptions.Accent).At(28, 200, OzH.L, false, 310);
            Hud.Label(content, "Opening orders help",
                "This countdown runs only at match start. Queue orders while units and the match clock are paused.",
                18, OzUi.Ink).Body(355, 196, 717);
            var opening = Hud.Node("Opening orders slider", content);
            opening.TL(355, 245, 717, 100);
            DuelMenus.LobbySlider(opening, "Opening orders seconds", 0, 38, 717, 0, DuelRules.MaxPlanningSeconds,
                OzBattleOptions.SoloOpeningOrders, "Off · 0 s", DuelRules.MaxPlanningSeconds + " s",
                value => value == 0 ? "OFF" : value + " s", 625, true, value => OzBattleOptions.SoloOpeningOrders = value);

            Divider(369);
            SettingLabel("Map balancing setting", OzBattleOptions.MapBalancingLabel, 396);
            Toggle("Map balancing", "ON", "OFF", 396, OzBattleOptions.SoloPlayerBalancing,
                enabled => OzBattleOptions.SoloPlayerBalancing = enabled);
            Hud.Label(content, "Map balancing help",
                OzBattleOptions.MapBalancingHelp, 17, OzUi.Ink).Body(533, 398, 539);
        }

        void SettingLabel(string name, string label, int y) =>
            Hud.Label(content, name, label, 18, OzForkOptions.Accent, style: OzStyle.Plain)
                .At(28, y + 20, OzH.L, true, 304);

        void Divider(int y)
        {
            var line = Hud.Img(content, "Divider", OzUi.A(OzUi.Ink, .18f));
            line.rectTransform.TL(28, y, 1044, 1);
            line.raycastTarget = false;
        }

        void Toggle(string name, string left, string right, int y, bool leftSelected, Action<bool> save)
        {
            int x = tab == GamingTab.MatchStart ? 355 : 910;
            var off = MakeButton(content, name + " " + left, left, x, y, 76, 40, () => Change(true), selected: leftSelected);
            var on = MakeButton(content, name + " " + right, right, x + 86, y, 76, 40, () => Change(false), selected: !leftSelected);
            if (name == OzForkOptions.GhillieLabel)
                OzForkOptions.AddGhillieHelp(content, 28, y, x - 36, off.Rt, on.Rt);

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
            kit.Label.FillParent(OzH.C, 8f, 4f, 8f, 4f, width);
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

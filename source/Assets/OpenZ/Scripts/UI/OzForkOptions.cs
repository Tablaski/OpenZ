using UnityEngine;
using UnityEngine.InputSystem;

namespace OpenZ
{
    /// <summary>Shared presentation of OpenZ-VK additions in every options menu.</summary>
    public static class OzForkOptions
    {
        public static readonly Color Accent = new Color32(213, 112, 255, 255);
        public static readonly Color Brand = new Color32(200, 90, 32, 255);
        public const string ColdLabel = "COLD WATER FREEZES ROBOTS";
        public const string IceLabel = "HEAVY VEHICULES CAN CROSS ICE ONCE";
        internal const string ColdKey = "oz_vk_cold_water_freezes_robots";
        internal const string IceKey = "oz_vk_tanks_cross_thin_ice";
        internal static bool ColdWater
        {
            get => PlayerPrefs.GetInt(ColdKey, 0) != 0;
            set => PlayerPrefs.SetInt(ColdKey, value ? 1 : 0);
        }
        internal static bool ThinIce
        {
            get => PlayerPrefs.GetInt(IceKey, 0) != 0;
            set => PlayerPrefs.SetInt(IceKey, value ? 1 : 0);
        }
        public const string ChatLabel = "CHAT SHORTCUT";
        internal const string AiGenerationLabel = "AI GENERATION";
        internal const string AiHelpLabel = "AI HELP";
        internal const string ProjectileAvoidanceLabel = "Measure projectile avoidance";
        internal const string GhillieLabel = OpenZ.Multiplayer.DuelRules.SniperGhillieLabel;
        internal const string ToggleGhillieLabel = "Toggle sniper camouflage";
        internal static string GhillieSummary => $"Stop beside cover. Press {OzBindings.Cap(OzAction.ToggleGhillie)} to hide or stand up.";
        internal static string GhillieHelp =>
            $"Stop beside cover. Press {OzBindings.Cap(OzAction.ToggleGhillie)} to hide in 3 s. Press it again to stand up.\n" +
            "Snipers automatically fire at drivers, gun crews and enemy runners boarding vehicles or guns. Two can cover the third during capture.\n" +
            "Right-click to attack other robots. Snipers focus only on that target until you cancel, it becomes invalid or it moves beyond twice their range.\n" +
            "Repeated fire and head-on approaches raise detection risk. Sniper drivers spot better. Hover over hidden Snipers for 1.5 s to reveal them.\n" +
            "Friendly Sniper squads within 48 px are revealed together. They can move at once but cannot fire for at least 2.25 s.\n" +
            "Each squad must wait 2 min to hide again after its first discovery, 3 min after its second, then 1 min more each time. Moving away does not reset the timer.";

        internal static void AddGhillieHelp(Transform panel, float x, float y, float width, RectTransform off, RectTransform on)
        {
            var row = Hud.Img(panel, "Ghillie help area", Color.clear);
            row.rectTransform.TL(x, y, width, 43);
            row.raycastTarget = true;
            var popup = Hud.Node("Ghillie rules", panel);
            popup.gameObject.AddComponent<CanvasGroup>().blocksRaycasts = false;
            var text = Hud.Label(popup, "Rules", GhillieHelp, 16, OzUi.Ink).Body(16, 12, 740);
            text.graphic.raycastTarget = false;
            float height = Mathf.Ceil(text.preferredHeight) + 26;
            text.rectTransform.sizeDelta = new Vector2(740, height - 24);
            popup.TL(x, y - height - 8, 772, height);
            var plate = Hud.Plate(popup, "lg", 0, Accent);
            plate.raycastTarget = false;
            popup.gameObject.SetActive(false);
            foreach (var target in new[] { row.rectTransform, off, on })
                target.gameObject.AddComponent<OpenZ.Multiplayer.DuelLobbyTooltip>().Configure(text, GhillieHelp, popup.gameObject);
        }
        internal const string InfiniteCombatTestingLabel = "VK Infinite Combat Testing Mode";
        public const string RestartProductionLabel = "Stop + produce hovered unit";
        public const string DuelDiagnosticsLabel = "Diagnostics";
        public const string DuelSnapshotRateLabel = "Snapshot target";
        public const string DuelReceiveBudgetLabel = "Receive budget";
        public const string DuelInterpolationLabel = "Guest interpolation";
        public const string DuelInterpolationDelayLabel = "Interpolation delay";
        public const string DuelBinaryEventsLabel = "Binary events";
        public const string DuelCompressionLabel = "State compression";
        internal const string DebugTabWarning = "Double-tapping Tab opens a bug report when Debug is active.";
        public static bool BindingChat { get; private set; }
        static int bindingFrame = -1, closedFrame = -1;
        public static Key ChatKey => (Key)PlayerPrefs.GetInt("oz_duel_chat_key", (int)Key.Enter);
        public static string ChatName => BindingChat ? "PRESS A KEY · ESC CANCELS" : ChatKey.ToString().ToUpperInvariant();
        public static void BindChat(int unused = 0) { BindingChat = true; bindingFrame = Time.frameCount; }
        public static bool CaptureChatBinding()
        {
            if (closedFrame == Time.frameCount) return true;
            if (!BindingChat) return false;
            if (bindingFrame == Time.frameCount || Keyboard.current == null) return true;
            foreach (var key in Keyboard.current.allKeys)
                if (key.wasPressedThisFrame)
                {
                    var selected = key.keyCode;
                    void Save() { PlayerPrefs.SetInt("oz_duel_chat_key", (int)selected); PlayerPrefs.Save(); }
                    if (selected == Key.Tab && selected != ChatKey)
                        OzConfirm.Ask("ASSIGN TAB TO CHAT?", DebugTabWarning, Save, id => OzSfx.Ui(id));
                    else if (selected != Key.Escape) Save();
                    BindingChat = false; closedFrame = Time.frameCount; break;
                }
            return true;
        }
        static bool IsDynamics(string label)
        {
            if (label == "CRIPPLING") return true;
            foreach (var def in Sim.ZBehaviorSchema.All) if (def.Label == label) return true;
            return false;
        }
        public static bool IsFork(string label) => label == ColdLabel || label == IceLabel || IsDynamics(label) ||
            label == OzMapReadabilityOptions.TeamRingsLabel || label == OzMapReadabilityOptions.RadarSweepLabel || label == OzTerritoryBorders.Label || label == OzTerritoryBorders.SizeLabel ||
            label == OzMapReadabilityOptions.RoutePreviewLabel || label == OzMapReadabilityOptions.GroupRouteLabel || label == OzNightUnitGamma.Label ||
            label == OzBehaviorLibrary.TanksLabel || label == OzBehaviorLibrary.RobotsLabel || label == OzForceBarOption.Label ||
            label == OzLoadingMusic.Label || label == OzMusicMode.Label || label == ChatLabel || label == AiGenerationLabel || label == OzHoverSounds.Label ||
            label == OzSoloAllowedUnits.Label || label == OzSoloMapTech.Label || label == AiHelpLabel || label == RestartProductionLabel || label == OzBuildKeys.Label ||
            label == OzBattleOptions.SoloLabel || label == OzBattleOptions.ClassicMissileLabel ||
            label == OzBattleOptions.RadarLabel || label == OzBattleOptions.AiCombatTablesLabel ||
            label == OzBattleOptions.AiIsolationLabel || label == OzBattleOptions.AiInitialRushLabel ||
            label == OzBattleOptions.AiMissionContinuityLabel ||
            label == OzBattleOptions.AnalysisTab || label == OzBattleOptions.ReplayFpsLabel ||
            label == OzBattleOptions.AutoDebugLabel || label == OzBattleOptions.AnalysisLabel ||
            label == OzBattleOptions.MapBalancingLabel ||
            label == OpenZ.Multiplayer.DuelRules.HowitzerUnprecisionLabel || label == OpenZ.Multiplayer.DuelRules.FortDefenseLabel || label == OzBattleOptions.NoFortMissilesLabel || label == OzBattleOptions.FortMissileNerf1996Label || label == OzBattleOptions.ReplaceFortTurretsLabel ||
            label == OzBattleOptions.MoveSpeed1996Label || label == OzBattleOptions.OpeningOrdersLabel ||
            label == ToggleGhillieLabel || label == GhillieLabel || label == ProjectileAvoidanceLabel || label == InfiniteCombatTestingLabel ||
            label == DuelDiagnosticsLabel || label == DuelSnapshotRateLabel || label == DuelReceiveBudgetLabel ||
            label == DuelInterpolationLabel || label == DuelInterpolationDelayLabel ||
            label == DuelBinaryEventsLabel || label == DuelCompressionLabel || label == HeatGuardRuntime.LimitLabel ||
            OzSettingTips.IsCustomGraphics(label);
        public static int Compare(string a, string b)
        {
            int group = IsFork(a).CompareTo(IsFork(b));
            return group != 0 ? group : OzSettingTips.TabOrder(a).CompareTo(OzSettingTips.TabOrder(b));
        }
        public static void Highlight(HudButton row, string label)
        {
            if (!IsFork(label)) return;
            if (row.Label != null)
            {
                row.LabelColor = row.SelectedLabelColor = row.SelectedColor = Accent;
                row.Refresh();
            }
            var stripe = Hud.Img(row.Rt, "OpenZ-VK", Accent); stripe.rectTransform.Fill(0, 3, 0, 3);
            stripe.rectTransform.anchorMax = new Vector2(0, 1); stripe.rectTransform.sizeDelta = new Vector2(3, -6);
            stripe.raycastTarget = false;
            var text = row.Content.Find("Label")?.GetComponent<UnityEngine.UI.Graphic>(); if (text) text.color = Accent;
        }
    }

    sealed class OzHoverSounds
    {
        internal const string Label = "HOVER SOUNDS";
        internal const string Preference = "oz_vk_hover_sounds";
        const string Tip = "HOVER SOUNDS|Play sounds when the pointer moves over the battlefield or in-game controls.|";
        static bool? enabled;
        internal static bool Enabled => enabled ??= PlayerPrefs.GetInt(Preference, 1) != 0;

        readonly HudButton on, off;
        internal HudButton Row { get; }

        internal OzHoverSounds(RectTransform panel, float width, System.Action<HudButton, System.Action> bind, System.Action<string> play)
        {
            Row = HudButton.Make(panel, "HoverSounds", null, new Vector2(width, OzLayout.OptToggleH), HudButtonKind.Small);
            Row.Tooltip = Tip;
            Row.Priority = 100;
            Hud.Label(Row.Content, "Label", Label, OzLayout.OptRowText, OzUi.Ink, 0.1f, OzStyle.Plain)
                .At(16, OzLayout.OptToggleH * 0.5f, OzH.L, true, width - 162f);
            OzForkOptions.Highlight(Row, Label);
            on = BuildButton("ON", width - 136f, true);
            off = BuildButton("OFF", width - 74f, false);
            Refresh();

            HudButton BuildButton(string label, float x, bool value)
            {
                var button = HudButton.Make(Row.Rt, label, label, new Vector2(62f, 22f), HudButtonKind.Small, 11f, 0.06f);
                button.Rt.anchorMin = Vector2.zero;
                button.Rt.anchorMax = Vector2.up;
                button.Rt.offsetMin = new Vector2(x, 5f);
                button.Rt.offsetMax = new Vector2(x + 62f, -5f);
                button.Priority = 101;
                button.SelectedColor = OzForkOptions.Accent;
                button.SelectedLabelColor = OzForkOptions.Accent;
                button.Tooltip = Tip;
                bind(button, () =>
                {
                    if (value == Enabled) return;
                    enabled = value;
                    PlayerPrefs.SetInt(Preference, value ? 1 : 0);
                    PlayerPrefs.Save();
                    Refresh();
                    play(value ? "ui_toggle_on" : "ui_toggle_off");
                });
                return button;
            }
        }

        internal void Refresh()
        {
            bool value = Enabled;
            Show(on, value);
            Show(off, !value);

            static void Show(HudButton button, bool selected)
            {
                button.Selected = selected;
                button.Refresh();
            }
        }
    }
}

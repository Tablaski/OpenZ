using System;
using UnityEngine;

namespace OpenZ
{
    public partial class OpenZMainMenu
    {
        Action refreshBorders;
        void AddBehaviorOptions(RectTransform p)
        {
            AddCycle(p, toggles.Count, OzForkOptions.ChatLabel, () => OzForkOptions.ChatName, OzForkOptions.BindChat);
            refreshBorders = null;
            foreach (bool size in new[] { false, true })
            {
                int labelHotIndex = hots.Count;
                if (!OzTerritoryBorders.RowShown) break;
                var row = OzTerritoryBorderButtons.Build(p, OptW - 2 * OzLayout.OptX, size, () => refreshBorders(), out var refresh, (button, select) =>
                {
                    AddHot(button.Rt, View.Main, select, null, button, "ui_tab_switch", Side.Options);
                    optTips[button.Rt] = button.Tooltip;
                });
                refreshBorders += refresh;
                toggles.Add(new Toggle { row = row, label = size ? OzTerritoryBorders.SizeLabel : OzTerritoryBorders.Label, tab = OzSettingTips.TabGame });
                hots.Insert(labelHotIndex, new Hot { rt = row.Rt, view = View.Main, side = Side.Options, sfx = "" });
                optTips[row.Rt] = row.Tooltip;
            }
            int ringsLabelIndex = hots.Count;
            var rings = OzTeamRingButtons.Build(p, OptW - 2 * OzLayout.OptX, out var refreshRings, (button, select) =>
            {
                AddHot(button.Rt, View.Main, select, null, button, "ui_tab_switch", Side.Options);
                optTips[button.Rt] = button.Tooltip;
            });
            refreshBorders += refreshRings;
            toggles.Add(new Toggle { row = rings, label = OzMapReadabilityOptions.TeamRingsLabel, tab = OzSettingTips.TabGame });
            hots.Insert(ringsLabelIndex, new Hot { rt = rings.Rt, view = View.Main, side = Side.Options, sfx = "" });
            optTips[rings.Rt] = rings.Tooltip;
            AddToggle(p, toggles.Count, OzMapReadabilityOptions.RoutePreviewLabel, () => OzMapReadabilityOptions.RoutePreview, v => OzMapReadabilityOptions.RoutePreview = v);
            AddToggle(p, toggles.Count, OzMapReadabilityOptions.GroupRouteLabel, () => OzMapReadabilityOptions.GroupRoutes, v => OzMapReadabilityOptions.GroupRoutes = v);
            AddCycle(p, toggles.Count, OzMapReadabilityOptions.RadarSweepLabel, () => OzMapReadabilityOptions.RadarSweepName, OzMapReadabilityOptions.StepRadarSweep);
        }
    }
    public partial class OpenZPauseMenu
    {
        Action refreshBorders;
        void AddBehaviorOptions(RectTransform p)
        {
            if (Multiplayer.DuelRuntime.Active)
            {
                AddToggle(p, toggles.Count, OzForkOptions.ChatLabel, null, null, true);
                var chatKey = toggles[toggles.Count - 1];
                chatKey.row.OnClick = c => OzForkOptions.BindChat();
                chatKey.row.OnRightClick = c => OzForkOptions.BindChat();
            }
            refreshBorders = null;
            foreach (bool size in new[] { false, true })
            {
                if (!OzTerritoryBorders.RowShown) break;
                var row = OzTerritoryBorderButtons.Build(p, OzLayout.PauseW - 2 * OzLayout.OptX, size, () => refreshBorders(), out var refresh,
                    (button, select) => button.OnClick = _ => { select(); OzSfx.Ui("ui_tab_switch"); });
                refreshBorders += refresh;
                toggles.Add(new Toggle { row = row, label = size ? OzTerritoryBorders.SizeLabel : OzTerritoryBorders.Label, tab = OzSettingTips.TabGame });
            }
            var rings = OzTeamRingButtons.Build(p, OzLayout.PauseW - 2 * OzLayout.OptX, out var refreshRings,
                (button, select) => button.OnClick = _ => { select(); OzSfx.Ui("ui_tab_switch"); });
            refreshBorders += refreshRings;
            toggles.Add(new Toggle { row = rings, label = OzMapReadabilityOptions.TeamRingsLabel, tab = OzSettingTips.TabGame });
            AddToggle(p, toggles.Count, OzMapReadabilityOptions.RoutePreviewLabel, () => OzMapReadabilityOptions.RoutePreview, v => OzMapReadabilityOptions.RoutePreview = v);
            AddToggle(p, toggles.Count, OzMapReadabilityOptions.GroupRouteLabel, () => OzMapReadabilityOptions.GroupRoutes, v => OzMapReadabilityOptions.GroupRoutes = v);
            AddGraphicsCycle(p, OzMapReadabilityOptions.RadarSweepLabel, () => OzMapReadabilityOptions.RadarSweepName, OzMapReadabilityOptions.StepRadarSweep);
        }
    }

    static class OzTeamRingButtons
    {
        static readonly (string label, OzMapReadabilityOptions.TeamRingMode mode, float width)[] Choices =
        {
            ("OFF", OzMapReadabilityOptions.TeamRingMode.Off, 46f),
            ("NIGHT ONLY", OzMapReadabilityOptions.TeamRingMode.NightOnly, 90f),
            ("ALWAYS", OzMapReadabilityOptions.TeamRingMode.Always, 68f),
        };

        internal static HudButton Build(RectTransform panel, float width, out Action refresh, Action<HudButton, Action> bind)
        {
            const float padding = 12f, gap = 4f, inset = 2f;
            float start = width - padding + gap;
            foreach (var choice in Choices) start -= choice.width + gap;

            var row = HudButton.Make(panel, "TeamRings", null, new Vector2(width, OzLayout.OptToggleH), HudButtonKind.Small);
            row.Tooltip = OzMapReadabilityOptions.TeamRingsTip;
            row.Priority = 100;
            Hud.Label(row.Content, "Label", OzMapReadabilityOptions.TeamRingsLabel, OzLayout.OptRowText, OzUi.Ink, 0.1f, OzStyle.Plain)
                .FillParent(OzH.L, 16f, 0f, width - start + 8f, 0f, width);
            OzForkOptions.Highlight(row, OzMapReadabilityOptions.TeamRingsLabel);

            var buttons = new HudButton[Choices.Length];
            float x = start;
            for (int i = 0; i < buttons.Length; i++)
            {
                var (label, mode, buttonWidth) = Choices[i];
                var button = HudButton.Make(row.Rt, label, label, new Vector2(buttonWidth, 22f), HudButtonKind.Small, 11f, 0.04f, flat: true);
                button.Label.FillParent(OzH.C, 2f, 0f, 2f, 0f, buttonWidth);
                button.Rt.anchorMin = Vector2.zero;
                button.Rt.anchorMax = Vector2.up;
                button.Rt.offsetMin = new Vector2(x, inset);
                button.Rt.offsetMax = new Vector2(x + buttonWidth, -inset);
                button.Priority = 101;
                button.LabelColor = button.SelectedColor = button.SelectedLabelColor = OzForkOptions.Accent;
                button.Tooltip = row.Tooltip;
                buttons[i] = button;
                bind(button, () =>
                {
                    if (button.Selected) return;
                    OzMapReadabilityOptions.TeamRings = mode;
                    PlayerPrefs.Save();
                    Refresh();
                });
                x += buttonWidth + gap;
            }
            refresh = Refresh;
            Refresh();
            return row;

            void Refresh()
            {
                var mode = OzMapReadabilityOptions.TeamRings;
                for (int i = 0; i < buttons.Length; i++)
                {
                    buttons[i].Selected = Choices[i].mode == mode;
                    buttons[i].Refresh();
                }
            }
        }
    }

    static class OzTerritoryBorderButtons
    {
        static readonly (int mode, float width)[] Modes =
        {
            (OzTerritoryBorders.None, 34f),
            (OzTerritoryBorders.Dotted, 80f),
            (OzTerritoryBorders.VkDots, 61f),
            (OzTerritoryBorders.Stroke, 57f),
        };
        static readonly (int mode, float width)[] Sizes = { (0, 38f), (1, 49f), (2, 49f), (3, 49f), (4, 38f) };
        static readonly string[] ScaleNames = { "1x", "1.25x", "1.50x", "1.75x", "2x" };

        internal static HudButton Build(RectTransform panel, float width, bool size, Action refreshBoth, out Action refresh, Action<HudButton, Action> bind)
        {
            var choices = size ? Sizes : Modes;
            string title = size ? OzTerritoryBorders.SizeLabel : OzTerritoryBorders.Label;
            const float gap = 3f, rightPadding = 6f, verticalInset = 2f;
            float start = width - rightPadding + gap;
            foreach (var choice in choices) start -= choice.width + gap;

            var row = HudButton.Make(panel, size ? "BorderSize" : "TerritoryBorders", null, new Vector2(width, OzLayout.OptToggleH), HudButtonKind.Small);
            row.Tooltip = size ? OzTerritoryBorders.SizeTip : OzTerritoryBorders.Tip;
            row.Priority = 100;
            Hud.Label(row.Content, "Label", title, 11f, OzUi.Ink, 0.03f, OzStyle.Plain)
                .FillParent(OzH.L, 8f, 0f, width - start + 3f, 0f, width);
            OzForkOptions.Highlight(row, title);

            var buttons = new HudButton[choices.Length];
            refresh = Refresh;
            float x = start;
            for (int i = 0; i < choices.Length; i++)
            {
                var (mode, buttonWidth) = choices[i];
                string label = size ? ScaleNames[mode] : OzTerritoryBorders.NameOf(mode);
                var button = HudButton.Make(row.Rt, (size ? "DotSize" : "TerritoryBorder") + mode, label,
                    new Vector2(buttonWidth, OzLayout.OptToggleH - 2f * verticalInset),
                    HudButtonKind.Small, 11f, 0.01f, flat: true);
                button.Label.FillParent(OzH.C, 2f, 0f, 2f, 0f, buttonWidth);
                button.Rt.anchorMin = Vector2.zero;
                button.Rt.anchorMax = Vector2.up;
                button.Rt.offsetMin = new Vector2(x, verticalInset);
                button.Rt.offsetMax = new Vector2(x + buttonWidth, -verticalInset);
                button.Priority = 101;
                button.SelectedColor = OzForkOptions.Accent;
                button.SelectedLabelColor = OzForkOptions.Accent;
                button.Tooltip = row.Tooltip;
                buttons[i] = button;
                bind(button, () =>
                {
                    if (!button.Interactable || button.Selected) return;
                    if (size) OzTerritoryBorders.SizeIndex = mode;
                    else OzTerritoryBorders.Saved = mode;
                    refreshBoth();
                });
                x += buttonWidth + gap;
            }
            Refresh();
            return row;

            void Refresh()
            {
                int saved = size ? OzTerritoryBorders.SizeIndex : OzTerritoryBorders.Saved;
                for (int i = 0; i < choices.Length; i++)
                {
                    buttons[i].Interactable = !size || OzTerritoryBorders.UsesDots;
                    buttons[i].Selected = choices[i].mode == saved;
                    buttons[i].Refresh();
                }
            }
        }
    }
}

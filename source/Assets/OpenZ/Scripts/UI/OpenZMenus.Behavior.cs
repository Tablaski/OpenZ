using System;
using UnityEngine;

namespace OpenZ
{
    public partial class OpenZMainMenu
    {
        void AddBehaviorOptions(RectTransform p)
        {
            AddCycle(p, toggles.Count, OzForkOptions.ChatLabel, () => OzForkOptions.ChatName, OzForkOptions.BindChat);
            AddCycle(p, toggles.Count, OzMapReadabilityOptions.FlagLabel, () => OzMapReadabilityOptions.FlagName, OzMapReadabilityOptions.StepFlag);
            if (OzTerritoryBorders.RowShown)
            {
                int labelHotIndex = hots.Count;
                var row = OzTerritoryBorderButtons.Build(p, OptW - 2 * OzLayout.OptX, (button, select) =>
                {
                    AddHot(button.Rt, View.Main, select, null, button, "ui_tab_switch", Side.Options);
                    optTips[button.Rt] = button.Tooltip;
                });
                toggles.Add(new Toggle { row = row, label = OzTerritoryBorders.Label, tab = OzSettingTips.TabGame });
                hots.Insert(labelHotIndex, new Hot { rt = row.Rt, view = View.Main, side = Side.Options, sfx = "" });
                optTips[row.Rt] = row.Tooltip;
            }
            AddToggle(p, toggles.Count, OzMapReadabilityOptions.TeamRingsLabel, () => OzMapReadabilityOptions.TeamRings, v => OzMapReadabilityOptions.TeamRings = v);
            AddToggle(p, toggles.Count, OzMapReadabilityOptions.RoutePreviewLabel, () => OzMapReadabilityOptions.RoutePreview, v => OzMapReadabilityOptions.RoutePreview = v);
            AddToggle(p, toggles.Count, OzMapReadabilityOptions.GroupRouteLabel, () => OzMapReadabilityOptions.GroupRoutes, v => OzMapReadabilityOptions.GroupRoutes = v);
            AddCycle(p, toggles.Count, OzMapReadabilityOptions.RadarSweepLabel, () => OzMapReadabilityOptions.RadarSweepName, OzMapReadabilityOptions.StepRadarSweep);
        }
    }
    public partial class OpenZPauseMenu
    {
        void AddBehaviorOptions(RectTransform p)
        {
            if (Multiplayer.DuelRuntime.Active)
            {
                AddToggle(p, toggles.Count, OzForkOptions.ChatLabel, null, null, true);
                var chatKey = toggles[toggles.Count - 1];
                chatKey.row.OnClick = c => OzForkOptions.BindChat();
                chatKey.row.OnRightClick = c => OzForkOptions.BindChat();
            }
            AddGraphicsCycle(p, OzMapReadabilityOptions.FlagLabel, () => OzMapReadabilityOptions.FlagName, OzMapReadabilityOptions.StepFlag);
            if (OzTerritoryBorders.RowShown)
            {
                var row = OzTerritoryBorderButtons.Build(p, OzLayout.PauseW - 2 * OzLayout.OptX,
                    (button, select) => button.OnClick = _ => { select(); OzSfx.Ui("ui_tab_switch"); });
                toggles.Add(new Toggle { row = row, label = OzTerritoryBorders.Label, tab = OzSettingTips.TabGame });
            }
            AddToggle(p, toggles.Count, OzMapReadabilityOptions.TeamRingsLabel, () => OzMapReadabilityOptions.TeamRings, v => OzMapReadabilityOptions.TeamRings = v);
            AddToggle(p, toggles.Count, OzMapReadabilityOptions.RoutePreviewLabel, () => OzMapReadabilityOptions.RoutePreview, v => OzMapReadabilityOptions.RoutePreview = v);
            AddToggle(p, toggles.Count, OzMapReadabilityOptions.GroupRouteLabel, () => OzMapReadabilityOptions.GroupRoutes, v => OzMapReadabilityOptions.GroupRoutes = v);
            AddGraphicsCycle(p, OzMapReadabilityOptions.RadarSweepLabel, () => OzMapReadabilityOptions.RadarSweepName, OzMapReadabilityOptions.StepRadarSweep);
        }
    }

    static class OzTerritoryBorderButtons
    {
        static readonly (int mode, float width)[] Choices =
        {
            (OzTerritoryBorders.None, 36f),
            (OzTerritoryBorders.Dotted, 83f),
            (OzTerritoryBorders.VkDots, 66f),
            (OzTerritoryBorders.Stroke, 60f),
        };

        internal static HudButton Build(RectTransform panel, float width, Action<HudButton, Action> bind)
        {
            const float gap = 5f, rightPadding = 12f, verticalInset = 2f;
            float start = width - rightPadding + gap;
            foreach (var choice in Choices) start -= choice.width + gap;

            var row = HudButton.Make(panel, "TerritoryBorders", null, new Vector2(width, OzLayout.OptToggleH), HudButtonKind.Small);
            row.Tooltip = OzTerritoryBorders.Tip;
            row.Priority = 100;
            Hud.Label(row.Content, "Label", OzTerritoryBorders.Label, OzLayout.OptRowText, OzUi.Ink, 0.03f, OzStyle.Plain)
                .FillParent(OzH.L, 16f, 0f, width - start + 8f, 0f, width);
            OzForkOptions.Highlight(row, OzTerritoryBorders.Label);

            var buttons = new HudButton[Choices.Length];
            float x = start;
            for (int i = 0; i < Choices.Length; i++)
            {
                var (mode, buttonWidth) = Choices[i];
                string label = OzTerritoryBorders.NameOf(mode);
                var button = HudButton.Make(row.Rt, "TerritoryBorder" + mode, label,
                    new Vector2(buttonWidth, OzLayout.OptToggleH - 2f * verticalInset),
                    HudButtonKind.Small, 11f, 0.04f, flat: true);
                button.Label.FillParent(OzH.C, 5f, 0f, 5f, 0f, buttonWidth);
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
                    if (mode == OzTerritoryBorders.Saved) return;
                    OzTerritoryBorders.Saved = mode;
                    Refresh();
                });
                x += buttonWidth + gap;
            }
            Refresh();
            return row;

            void Refresh()
            {
                int saved = OzTerritoryBorders.Saved;
                for (int i = 0; i < Choices.Length; i++)
                {
                    buttons[i].Selected = Choices[i].mode == saved;
                    buttons[i].Refresh();
                }
            }
        }
    }
}

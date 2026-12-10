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
                AddCycle(p, toggles.Count, OzTerritoryBorders.Label, () => OzTerritoryBorders.Name, OzTerritoryBorders.Step);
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
                AddGraphicsCycle(p, OzTerritoryBorders.Label, () => OzTerritoryBorders.Name, OzTerritoryBorders.Step);
            AddToggle(p, toggles.Count, OzMapReadabilityOptions.TeamRingsLabel, () => OzMapReadabilityOptions.TeamRings, v => OzMapReadabilityOptions.TeamRings = v);
            AddToggle(p, toggles.Count, OzMapReadabilityOptions.RoutePreviewLabel, () => OzMapReadabilityOptions.RoutePreview, v => OzMapReadabilityOptions.RoutePreview = v);
            AddToggle(p, toggles.Count, OzMapReadabilityOptions.GroupRouteLabel, () => OzMapReadabilityOptions.GroupRoutes, v => OzMapReadabilityOptions.GroupRoutes = v);
            AddGraphicsCycle(p, OzMapReadabilityOptions.RadarSweepLabel, () => OzMapReadabilityOptions.RadarSweepName, OzMapReadabilityOptions.StepRadarSweep);
        }
    }
}

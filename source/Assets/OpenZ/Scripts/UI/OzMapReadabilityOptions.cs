using System;
using System.Globalization;
using UnityEngine;

namespace OpenZ
{
    /// <summary>Local presentation preferences, applied live in solo, the laboratory and multiplayer.</summary>
    public static class OzMapReadabilityOptions
    {
        public const string FlagLabel = "FLAG SIZE";
        public const string TeamRingsLabel = "TEAM RINGS", TeamRingsPref = "oz_vk_team_rings";
        public const string TeamRingsTip = TeamRingsLabel + "|Show a ring in the owner's colour under each visible robot, vehicle and cannon. Default: OFF.|";
        public const string RoutePreviewLabel = "MOVE ROUTE PREVIEW", RoutePreviewPref = "oz_vk_move_route_preview";
        public const string GroupRouteLabel = "SHARED GROUP ROUTES", GroupRoutePref = "oz_vk_shared_group_routes";
        public const string RadarPref = "oz_vk_minimap_radars";
        public const string RadarSweepLabel = "MINIMAP RADARS SWEEP", RadarSweepPref = "oz_vk_minimap_radar_interval", LegacyRadarSweepPref = "oz_vk_radar_sweep_seconds";
        public const string RadarSweepTip = RadarSweepLabel + "|Choose OFF, 1.5 s, 3 s or 5 s between sweeps from your active radars. OFF hides radar highlights and sweeps. Reduced motion keeps the radar outlines.|";
        public const string FlagPref = "oz_vk_flag_scale", LegacyFlagPref = "oz_flag_size";
        public const string FlagTip = "FLAG SIZE|Choose 1x (original), 1.5x, 2x, 2.5x or 3x for flags and poles. Applies immediately to territory and fort flags, including flags added in the Unit Editor. Capture distance, territory ownership and gameplay are unchanged.|";
        internal static readonly float[] RadarSweepIntervals = { 0f, 1.5f, 3f, 5f };
        internal static readonly float[] FlagSizes = { 1f, 1.5f, 2f, 2.5f, 3f };
        static float flagSize, radarSweepSeconds = -1f;
        static int teamRings = -1, routePreview = -1, groupRoutes = -1;
        public static bool RoutePreview
        {
            get => (routePreview < 0 ? routePreview = PlayerPrefs.GetInt(RoutePreviewPref, 1) : routePreview) != 0;
            set => PlayerPrefs.SetInt(RoutePreviewPref, routePreview = value ? 1 : 0);
        }
        public static bool GroupRoutes
        {
            get => (groupRoutes < 0 ? groupRoutes = PlayerPrefs.GetInt(GroupRoutePref, 1) : groupRoutes) != 0;
            set => PlayerPrefs.SetInt(GroupRoutePref, groupRoutes = value ? 1 : 0);
        }
        public static bool TeamRings
        {
            get
            {
                if (teamRings < 0) teamRings = PlayerPrefs.GetInt(TeamRingsPref, 0) == 1 ? 1 : 0;
                return teamRings == 1;
            }
            set
            {
                teamRings = value ? 1 : 0;
                PlayerPrefs.SetInt(TeamRingsPref, teamRings);
            }
        }
        public static bool Radars
        {
            get => RadarSweepSeconds > 0f;
            set => RadarSweepSeconds = value ? (RadarSweepSeconds > 0f ? RadarSweepSeconds : 3f) : 0f;
        }
        public static float RadarSweepSeconds
        {
            get
            {
                if (radarSweepSeconds < 0f)
                {
                    float saved = PlayerPrefs.GetFloat(RadarSweepPref, PlayerPrefs.GetInt(LegacyRadarSweepPref, 3));
                    radarSweepSeconds = PlayerPrefs.GetInt(RadarPref, 1) == 0 ? 0f : saved == 10f ? 5f :
                        Array.IndexOf(RadarSweepIntervals, saved) >= 0 ? saved : 3f;
                }
                return radarSweepSeconds;
            }
            set
            {
                if (Array.IndexOf(RadarSweepIntervals, value) < 0) return;
                radarSweepSeconds = value;
                PlayerPrefs.SetFloat(RadarSweepPref, value);
                PlayerPrefs.SetInt(RadarPref, value > 0f ? 1 : 0);
                PlayerPrefs.Save();
            }
        }
        public static float FlagSize
        {
            get
            {
                if (flagSize == 0f)
                {
                    int previous = PlayerPrefs.GetInt(LegacyFlagPref, 1);
                    float saved = PlayerPrefs.GetFloat(FlagPref, previous == 4 ? 3f : previous);
                    flagSize = Array.IndexOf(FlagSizes, saved) >= 0 ? saved : 1f;
                }
                return flagSize;
            }
            set
            {
                if (Array.IndexOf(FlagSizes, value) < 0) return;
                flagSize = value;
                PlayerPrefs.SetFloat(FlagPref, value);
                PlayerPrefs.Save();
            }
        }
        internal static string FormatChoice(float value) => value.ToString("0.#", CultureInfo.InvariantCulture);
        public static string FlagName => FormatChoice(FlagSize) + "x";
        public static string RadarSweepName => RadarSweepSeconds == 0f ? "OFF" : FormatChoice(RadarSweepSeconds) + " s";
        public static void StepFlag(int direction)
        {
            int index = Array.IndexOf(FlagSizes, FlagSize);
            FlagSize = FlagSizes[(index + (direction < 0 ? FlagSizes.Length - 1 : 1)) % FlagSizes.Length];
        }
        public static void StepRadarSweep(int direction)
        {
            int index = Array.IndexOf(RadarSweepIntervals, RadarSweepSeconds);
            RadarSweepSeconds = RadarSweepIntervals[(index + (direction < 0 ? RadarSweepIntervals.Length - 1 : 1)) % RadarSweepIntervals.Length];
        }
        public static void Reload() { flagSize = 0f; radarSweepSeconds = -1f; teamRings = routePreview = groupRoutes = -1; }
    }
}

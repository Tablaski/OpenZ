using OpenZ.Multiplayer;
using OpenZ.Sim;
using UnityEngine;

namespace OpenZ
{
    internal static class OzBattleOptions
    {
        internal const string SoloLabel = "GAMING OPTIONS", OpeningOrdersLabel = "OPENING ORDERS", RadarLabel = "RADAR LOSS", SoloRadarKey = "oz_vk_solo_radar_loss";
        internal const string ClassicMissileLabel = "MISSILE LAUNCHER", ClassicMissileKey = "oz_vk_solo_classic_missile_launcher";
        internal const string AiCombatTablesLabel = "AI 2026 COMBAT REFERENCES", AiCombatTablesKey = "oz_vk_ai2026_combat_tables";
        internal const string AiIsolationLabel = "AI 2026 ISOLATION MANEUVERS", AiIsolationKey = "oz_vk_ai2026_isolation_maneuvers";
        internal const string AiInitialRushLabel = "ZOD INITIAL RUSH", AiInitialRushKey = "oz_vk_ai2026_initial_rush";
        internal const string AiMissionContinuityLabel = "AI 2026 MISSION CONTINUITY", AiMissionContinuityKey = "oz_vk_ai2026_mission_continuity";
        internal const string AutoDebugLabel = "DEBUG", AutoDebugKey = "oz_vk_debug_auto_arm";
        internal const string DebugReplayKey = "oz_vk_debug_record_replay";
        internal const string AnalysisTab = "REPLAYS", ReplayFpsLabel = "REPLAY RECORDING FPS";
        internal const string ReplayFpsKey = "oz_vk_replay_recording_fps";
        internal static int ReplayFps
        {
            get => PlayerPrefs.GetInt(ReplayFpsKey, 30) switch { 24 => 24, 60 => 60, _ => 30 };
            set { PlayerPrefs.SetInt(ReplayFpsKey, value); PlayerPrefs.Save(); }
        }
        internal const string PlayerBalancingLabel = "INDIVIDUAL ADJUSTMENTS", SoloPlayerBalancingKey = "oz_vk_solo_player_balancing";
        internal const string SkirmishPlayerBalancingKey = "oz_vk_skirmish_player_balancing", HostedPlayerBalancingKey = "oz_vk_hosted_player_balancing";
        internal static bool SkirmishPlayerBalancing => PlayerPrefs.GetInt(SkirmishPlayerBalancingKey, 1) != 0;
        internal const string MapBalancingLabel = "MAP BALANCING";
        internal const string MapBalancingHelpFirst = "Uses manual 1v1 layouts when available,";
        internal const string MapBalancingHelpLast = "otherwise an approved automatic opening.";
        internal const string MapBalancingHelp = MapBalancingHelpFirst + " " + MapBalancingHelpLast;
        internal const string SoloIdleKey = "oz_vk_solo_idle_help", SoloCaptureKey = "oz_vk_solo_factory_help";
        internal static int SoloIdle => PlayerPrefs.GetInt(SoloIdleKey, 0) switch { 15 => 15, 30 => 30, _ => 0 };
        internal static int SoloCapture => PlayerPrefs.GetInt(SoloCaptureKey, 0) switch { 1 => 1, 2 => 2, _ => 0 };

        internal static bool SoloPlayerBalancing
        {
            get => PlayerPrefs.GetInt(SoloPlayerBalancingKey, 1) != 0;
            set { PlayerPrefs.SetInt(SoloPlayerBalancingKey, value ? 1 : 0); PlayerPrefs.Save(); }
        }
        internal const string MoveSpeed1996Label = DuelRules.MoveSpeed1996Label;
        internal const string MoveSpeed1996Key = "oz_vk_move_speed_1996", SoloOpeningOrdersKey = "oz_vk_solo_opening_orders";
        internal const string SkirmishMoveSpeed1996Key = "oz_vk_skirmish_move_speed_1996";
        internal const string HostedMoveSpeed1996Key = "oz_vk_hosted_move_speed_1996";
        internal const string MoveSpeed1996Help = "A new move, attack-move, or fort entry order after enemy fire briefly boosts speed. A robot leaving its squad also speeds up toward the nearby flag or empty gun.";
        internal const string AnalysisLabel = "RECORD GAME ANALYSIS", AnalysisKey = "oz_vk_record_game_analysis";
        const int AutoDebugDefault = 1;
        internal static bool RecordAnalysis
        {
            get => PlayerPrefs.GetInt(AnalysisKey, 1) != 0;
            set { PlayerPrefs.SetInt(AnalysisKey, value ? 1 : 0); PlayerPrefs.Save(); }
        }

        // Preserve explicit choices on both release channels.
        internal static int AnalysisMode
        {
            get => (AutoDebug ? 2 : 0) | (RecordAnalysis ? 1 : 0);
            set
            {
                PlayerPrefs.SetInt(AutoDebugKey, (value >> 1) & 1);
                PlayerPrefs.SetInt(AnalysisKey, value & 1);
                PlayerPrefs.Save();
            }
        }

        internal const string SoloHowitzerKey = "oz_vk_solo_howitzer_unprecision";
        internal const string SkirmishHowitzerKey = "oz_vk_skirmish_howitzer_unprecision";
        internal const string HostedHowitzerKey = "oz_vk_hosted_howitzer_unprecision";
        internal const string HowitzerUnprecisionHelp = "Vary Howitzer impacts around the aim point. Higher settings make exact hits rarer.";

        internal static readonly HowitzerSpread[] HowitzerLevels =
            { HowitzerSpread.Off, HowitzerSpread.Medium, HowitzerSpread.High, HowitzerSpread.VeryHigh };

        internal static HowitzerSpread ReadHowitzerUnprecision(string key) =>
            DuelRules.RestoreHowitzerSpread(PlayerPrefs.GetInt(key));
        internal static void SaveHowitzerUnprecision(string key, HowitzerSpread value) =>
            PlayerPrefs.SetInt(key, (int)value);

        internal const string FortDefenseHelp = "1996: fort and turrets only. OpenZ: Mega Howitzer, roof sniper and campaign reinforcements.";
        internal const string SoloOpenZFortDefenseKey = "oz_vk_solo_fort_mega_mortar";
        internal const string SkirmishOpenZFortDefenseKey = "oz_vk_skirmish_fort_mega_mortar";
        internal const string HostedOpenZFortDefenseKey = "oz_vk_hosted_fort_mega_mortar";
        internal const string NoFortMissilesLabel = "NO MISSILE TURRETS ON FORT TERRITORY";
        internal const string NoFortMissilesHelp = "No production or placement there. Starting Missile Turrets become Howitzers if allowed.";
        internal const string SoloNoFortMissilesKey = "oz_vk_solo_no_fort_missiles";
        internal const string SkirmishNoFortMissilesKey = "oz_vk_skirmish_no_fort_missiles";
        internal const string HostedNoFortMissilesKey = "oz_vk_hosted_no_fort_missiles";
        internal const string FortMissileNerf1996Label = DuelRules.FortMissileNerf1996Label;
        internal const string FortMissileNerf1996Help = "Fort-mounted Missile Turrets reload in 4 seconds, as in Z DOS (1996).";
        internal const string SoloFortMissileNerf1996Key = "oz_vk_solo_fort_missile_nerf_1996";
        internal const string SkirmishFortMissileNerf1996Key = "oz_vk_skirmish_fort_missile_nerf_1996";
        internal const string HostedFortMissileNerf1996Key = "oz_vk_hosted_fort_missile_nerf_1996";
        internal static bool FortMissileNerf1996(string key) => PlayerPrefs.GetInt(key, 0) != 0;
        internal static void SaveFortMissileNerf1996(string key, bool enabled)
        {
            PlayerPrefs.SetInt(key, enabled ? 1 : 0);
            PlayerPrefs.Save();
        }

        internal static bool SoloNoFortMissiles
        {
            get => PlayerPrefs.GetInt(SoloNoFortMissilesKey, 0) != 0;
            set { PlayerPrefs.SetInt(SoloNoFortMissilesKey, value ? 1 : 0); PlayerPrefs.Save(); }
        }

        internal const string ReplaceFortTurretsLabel = "FORT TURRET REPLACEMENT";
        internal const string ReplaceFortTurretsHelp = "The old turret moves to the nearest free mount or is lost if the fort is full.";
        internal const string SoloReplaceFortTurretsKey = "oz_vk_solo_replace_fort_turrets";
        internal const string SkirmishReplaceFortTurretsKey = "oz_vk_skirmish_replace_fort_turrets";
        internal const string HostedReplaceFortTurretsKey = "oz_vk_hosted_replace_fort_turrets";

        internal static bool SoloReplaceFortTurrets
        {
            get => PlayerPrefs.GetInt(SoloReplaceFortTurretsKey, 1) != 0;
            set { PlayerPrefs.SetInt(SoloReplaceFortTurretsKey, value ? 1 : 0); PlayerPrefs.Save(); }
        }

        internal static bool SoloOpenZFortDefense
        {
            get => ReadFortDefense(SoloOpenZFortDefenseKey);
            set { PlayerPrefs.SetInt(SoloOpenZFortDefenseKey, value ? 1 : 0); PlayerPrefs.Save(); }
        }

        // Keep the existing preference IDs and explicit choices. An unset preference uses 1996.
        internal static bool ReadFortDefense(string key) => PlayerPrefs.GetInt(key, 0) != 0;

        internal static bool MoveSpeed1996
        {
            get => PlayerPrefs.GetInt(MoveSpeed1996Key, 1) != 0;
            set { PlayerPrefs.SetInt(MoveSpeed1996Key, value ? 1 : 0); PlayerPrefs.Save(); }
        }

        internal const string SkirmishOpeningOrdersKey = "oz_vk_skirmish_opening_orders", HostedOpeningOrdersKey = "oz_vk_hosted_opening_orders";

        internal static int ReadOpeningOrders(string key) =>
            Mathf.Clamp(PlayerPrefs.GetInt(key, DuelRules.MaxPlanningSeconds), 0, DuelRules.MaxPlanningSeconds);

        internal static int SoloOpeningOrders
        {
            get => ReadOpeningOrders(SoloOpeningOrdersKey);
            set { PlayerPrefs.SetInt(SoloOpeningOrdersKey, Mathf.Clamp(value, 0, DuelRules.MaxPlanningSeconds)); PlayerPrefs.Save(); }
        }

        internal static bool AutoDebug
        {
            get => PlayerPrefs.GetInt(AutoDebugKey, AutoDebugDefault) != 0;
            set { PlayerPrefs.SetInt(AutoDebugKey, value ? 1 : 0); PlayerPrefs.Save(); }
        }

        internal static bool AiIsolationManeuvers
        {
            get => PlayerPrefs.GetInt(AiIsolationKey, 1) != 0;
            set { PlayerPrefs.SetInt(AiIsolationKey, value ? 1 : 0); PlayerPrefs.Save(); }
        }
        internal static bool AiCombatTables
        {
            get => PlayerPrefs.GetInt(AiCombatTablesKey, 1) != 0;
            set { PlayerPrefs.SetInt(AiCombatTablesKey, value ? 1 : 0); PlayerPrefs.Save(); }
        }
        internal static bool AiInitialRush
        {
            get => PlayerPrefs.GetInt(AiInitialRushKey, 1) != 0;
            set { PlayerPrefs.SetInt(AiInitialRushKey, value ? 1 : 0); PlayerPrefs.Save(); }
        }
        internal static bool AiMissionContinuity
        {
            get => PlayerPrefs.GetInt(AiMissionContinuityKey, 1) != 0;
            set { PlayerPrefs.SetInt(AiMissionContinuityKey, value ? 1 : 0); PlayerPrefs.Save(); }
        }
        internal static bool ClassicMissileLauncher
        {
            get => PlayerPrefs.GetInt(ClassicMissileKey, 0) == 1;
            set { PlayerPrefs.SetInt(ClassicMissileKey, value ? 1 : 0); PlayerPrefs.Save(); }
        }

        internal static RadarLossRule SoloRadar
        {
            get
            {
                int value = PlayerPrefs.GetInt(SoloRadarKey, 0);
                return value >= 0 && value <= (int)RadarLossRule.FogAndZoom ? (RadarLossRule)value : RadarLossRule.Off;
            }
            set { PlayerPrefs.SetInt(SoloRadarKey, (int)value); PlayerPrefs.Save(); }
        }
        internal static string RadarTip(RadarLossRule rule) => rule switch
        {
            RadarLossRule.Fog => "Hide enemy movement beyond your territory and units' sight.",
            RadarLossRule.Zoom => "Lock the camera at a fixed zoom level.",
            RadarLossRule.FogAndZoom => "Hide unseen enemies and lock the camera at a fixed zoom level.",
            _ => "Keep the standard OpenZ radar behavior."
        };
        internal static string RadarName(RadarLossRule rule) => rule switch
        {
            RadarLossRule.Fog => "FOG OF WAR",
            RadarLossRule.Zoom => "ZOOM LOCK",
            RadarLossRule.FogAndZoom => "FOG + ZOOM",
            _ => "OFF"
        };
    }
}

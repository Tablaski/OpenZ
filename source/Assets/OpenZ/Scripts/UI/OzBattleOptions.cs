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
        internal const string DebugReplayLabel = "DEBUG REPLAY RECORDING", DebugReplayKey = "oz_vk_debug_record_replay";
        internal const string DebugReplayHelp = "While Debug is armed, keep a rolling replay of the last 30 seconds. Turn this off to keep reporting bugs from the incident view without rewind.";
        internal const string PlayerBalancingLabel = "PLAYER BALANCING", SoloPlayerBalancingKey = "oz_vk_solo_player_balancing";
        internal const string SkirmishPlayerBalancingKey = "oz_vk_skirmish_player_balancing", HostedPlayerBalancingKey = "oz_vk_hosted_player_balancing";
        internal const string PlayerBalancingHelp = "Balance neutral equipment, fill gaps in starting forces and apply available player adjustments.";
        internal static bool SoloPlayerBalancing
        {
            get => PlayerPrefs.GetInt(SoloPlayerBalancingKey, ZAiDifficulty.IsModern(OzAiSoloChoice.Level) ? 1 : 0) != 0;
            set { PlayerPrefs.SetInt(SoloPlayerBalancingKey, value ? 1 : 0); PlayerPrefs.Save(); }
        }
        internal const string MoveSpeed1996Label = DuelRules.MoveSpeed1996Label;
        internal const string MoveSpeed1996Key = "oz_vk_move_speed_1996", SoloOpeningOrdersKey = "oz_vk_solo_opening_orders";
        internal const string SkirmishMoveSpeed1996Key = "oz_vk_skirmish_move_speed_1996";
        internal const string HostedMoveSpeed1996Key = "oz_vk_hosted_move_speed_1996";
        internal const string MoveSpeed1996Help = "A new move, attack-move, or fort entry order after enemy fire briefly boosts speed. A robot leaving its squad also speeds up toward the nearby flag or empty gun.";
        internal const string AnalysisLabel = "RECORD GAME ANALYSIS", AnalysisKey = "oz_vk_record_game_analysis";
#if OPENZ_DEV_PREVIEW || UNITY_EDITOR
        const int AnalysisDefault = 1;
#else
        const int AnalysisDefault = 0;
#endif
        internal static bool RecordAnalysis
        {
            get => PlayerPrefs.GetInt(AnalysisKey, AnalysisDefault) != 0;
            set { PlayerPrefs.SetInt(AnalysisKey, value ? 1 : 0); PlayerPrefs.Save(); }
        }

        internal static string SharingHelp(bool debug, bool analysis) => debug
            ? analysis ? "Every match goes to ValKognito." : "Only reported matches go to ValKognito."
            : analysis ? "Saved privately on this device." : "Game analysis is off.";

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
            get => PlayerPrefs.GetInt(AutoDebugKey, AnalysisDefault) != 0;
            set { PlayerPrefs.SetInt(AutoDebugKey, value ? 1 : 0); PlayerPrefs.Save(); }
        }

        internal static bool DebugReplayRecording
        {
            get => PlayerPrefs.GetInt(DebugReplayKey, 1) != 0;
            set { PlayerPrefs.SetInt(DebugReplayKey, value ? 1 : 0); PlayerPrefs.Save(); }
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
        internal const string DamageLabel = "DAMAGED TANKS OIL TRAILS & SHAKE", TankDamageKey = "oz_vk_tank_damage_effects";
        internal const string DamageTip = "Tanks at 30% health or less shake and leave oil trails while moving. Leaks intensify as health drops. Reduced motion suppresses the shake.";
        internal const string TankShakeKey = "oz_vk_tank_damage_shake";
        internal static bool SoloDamage
        {
            get => PlayerPrefs.GetInt(TankDamageKey, 0) != 0 || PlayerPrefs.GetInt(TankShakeKey, 0) != 0;
            set
            {
                PlayerPrefs.SetInt(TankDamageKey, value ? 1 : 0);
                PlayerPrefs.SetInt(TankShakeKey, value ? 1 : 0);
                PlayerPrefs.Save();
            }
        }
        internal static bool Damage(ZWorld world) => SoloDamage;
        internal static bool Shake(ZWorld world) => SoloDamage;
        internal static string RadarName(RadarLossRule rule) => rule switch
        {
            RadarLossRule.Fog => "FOG OF WAR",
            RadarLossRule.Zoom => "ZOOM LOCK",
            RadarLossRule.FogAndZoom => "FOG + ZOOM",
            _ => "OFF"
        };
    }
}

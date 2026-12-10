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
        internal const string AiGroupsLabel = "AI 2026 TACTICAL GROUPS", AiGroupsKey = "oz_vk_ai2026_tactical_groups";
        internal const string AiGrenadeTacticsLabel = "AI 2026 GRENADE CRATES", AiGrenadeTacticsKey = "oz_vk_ai2026_grenade_crates";
        internal const string AiObservedApproachesLabel = "AI 2026 THREAT ANTICIPATION", AiObservedApproachesKey = "oz_vk_ai2026_observed_approaches";
        internal const string AiInitialRushLabel = "ZOD INITIAL RUSH", AiInitialRushKey = "oz_vk_ai2026_initial_rush";
        internal const string AutoDebugLabel = "DEBUG MODE AT MATCH START", AutoDebugKey = "oz_vk_debug_auto_arm";
        internal const string MoveSpeed1996Label = DuelRules.MoveSpeed1996Label;
        internal const string MoveSpeed1996Key = "oz_vk_move_speed_1996", SoloOpeningOrdersKey = "oz_vk_solo_opening_orders";
        internal const string SkirmishMoveSpeed1996Key = "oz_vk_skirmish_move_speed_1996";
        internal const string HostedMoveSpeed1996Key = "oz_vk_hosted_move_speed_1996";
        internal const string MoveSpeed1996Help = "After an enemy shot targets a unit, even if it misses, a new move order boosts speed and pauses automatic fire. Both effects end when the boost expires or enough time passes without another enemy shot.";
        internal const string AutoDebugHelp = "Begin recording gameplay as soon as the match starts and capture the opening for Debug reports.";

        internal const string FortMegaMortarLabel = "MEGA HOWITZER";
        internal const string FortMegaMortarHelp = "Give each fort a central mega howitzer. Side turrets use their own rules.";
        internal const string SoloFortMegaMortarKey = "oz_vk_solo_fort_mega_mortar";
        internal const string SkirmishFortMegaMortarKey = "oz_vk_skirmish_fort_mega_mortar";
        internal const string HostedFortMegaMortarKey = "oz_vk_hosted_fort_mega_mortar";
        internal const string ReplaceFortTurretsLabel = "FORT TURRET REPLACEMENT";
        internal const string ReplaceFortTurretsHelp = "The old turret moves to the nearest free mount or is lost if the fort is full.";
        internal const string SoloReplaceFortTurretsKey = "oz_vk_solo_replace_fort_turrets";
        internal const string SkirmishReplaceFortTurretsKey = "oz_vk_skirmish_replace_fort_turrets";
        internal const string HostedReplaceFortTurretsKey = "oz_vk_hosted_replace_fort_turrets";

        internal static bool SoloReplaceFortTurrets
        {
            get => PlayerPrefs.GetInt(SoloReplaceFortTurretsKey, 0) != 0;
            set { PlayerPrefs.SetInt(SoloReplaceFortTurretsKey, value ? 1 : 0); PlayerPrefs.Save(); }
        }

        internal static bool SoloFortMegaMortar
        {
            get => PlayerPrefs.GetInt(SoloFortMegaMortarKey, 1) != 0;
            set { PlayerPrefs.SetInt(SoloFortMegaMortarKey, value ? 1 : 0); PlayerPrefs.Save(); }
        }

        internal static bool MoveSpeed1996
        {
            get => PlayerPrefs.GetInt(MoveSpeed1996Key, 1) != 0;
            set { PlayerPrefs.SetInt(MoveSpeed1996Key, value ? 1 : 0); PlayerPrefs.Save(); }
        }

        internal static int SoloOpeningOrders
        {
            get => Mathf.Clamp(PlayerPrefs.GetInt(SoloOpeningOrdersKey), 0, DuelRules.MaxPlanningSeconds);
            set { PlayerPrefs.SetInt(SoloOpeningOrdersKey, Mathf.Clamp(value, 0, DuelRules.MaxPlanningSeconds)); PlayerPrefs.Save(); }
        }

        internal static bool AutoDebug
        {
            get => PlayerPrefs.GetInt(AutoDebugKey, 1) != 0;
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
        internal static bool AiTacticalGroups
        {
            get => PlayerPrefs.GetInt(AiGroupsKey, 0) != 0;
            set { PlayerPrefs.SetInt(AiGroupsKey, value ? 1 : 0); PlayerPrefs.Save(); }
        }
        internal static bool AiGrenadeTactics
        {
            get => PlayerPrefs.GetInt(AiGrenadeTacticsKey, 0) != 0;
            set { PlayerPrefs.SetInt(AiGrenadeTacticsKey, value ? 1 : 0); PlayerPrefs.Save(); }
        }
        internal static bool AiObservedApproaches
        {
            get => PlayerPrefs.GetInt(AiObservedApproachesKey, 0) != 0;
            set { PlayerPrefs.SetInt(AiObservedApproachesKey, value ? 1 : 0); PlayerPrefs.Save(); }
        }
        internal static bool AiInitialRush
        {
            get => PlayerPrefs.GetInt(AiInitialRushKey, 1) != 0;
            set { PlayerPrefs.SetInt(AiInitialRushKey, value ? 1 : 0); PlayerPrefs.Save(); }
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

using System;
using System.IO;
using System.Collections.Generic;
using UnityEngine;

namespace OpenZ
{
    /// <summary>Versioned local history of presentation/game preferences. Never changes upstream storage identity or resets existing keys.</summary>
    public sealed class OzForkPreferences : MonoBehaviour
    {
        public const int Schema = 74;
        // This preference can contain a personal or network path. Keep it local and outside preference snapshots.
        internal const string DebugReportFolderKey = "oz_vk_debug_report_folder";
        internal static string MapEditorTutorialKey => "oz_vk_map_editor_tutorial_seen_" + DebugInstallId;
        internal static string AnalysisTutorialKey => "oz_vk_analysis_tutorial_seen_" + DebugInstallId;
        internal static string DebugIntroductionSeenKey => "oz_vk_debug_introduction_seen_" + DebugInstallId;
        internal static string DebugReportGuideSeenKey => "oz_vk_debug_report_guide_seen_" + DebugInstallId;
        static string DebugInstallId => debugInstallId ??= Replay.DebugClip.Hash(Path.DirectorySeparatorChar == '\\'
                ? Application.dataPath.ToUpperInvariant() : Application.dataPath);
        static string debugInstallId;
        [Serializable] public sealed class Entry { public string key, kind, value; }
        [Serializable] public sealed class Snapshot { public int schema = Schema; public string fork = OzForkVersion.Number; public List<Entry> preferences = new List<Entry>(); }
        string lastJson;
        float nextSave;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Install()
        {
            var go = new GameObject("OpenZ-VK preference history"); DontDestroyOnLoad(go); go.AddComponent<OzForkPreferences>();
        }
        void Start() { SaveSnapshot(); }
        void Update() { if (Time.realtimeSinceStartup >= nextSave) { nextSave = Time.realtimeSinceStartup + 30; SaveSnapshot(); } }
        void OnApplicationFocus(bool focused) { if (!focused) SaveSnapshot(); }
        void OnApplicationQuit() { SaveSnapshot(); }
        // Shared by local history and Debug. No writes or migration during report capture.
        static void EnumeratePreferences(Action<string, string> Add)
        {
            Add("oz_vk_review_subscription", "Int");
            Add("oz_vk_review_model", "String");
            Add("oz_vk_review_effort", "String");
            Add("oz_announcer", "Int");
            Add("oz_apc_crew", "Int");
            Add("oz_armour_chip", "Int");
            Add("oz_attack_approach", "Int");
            Add("oz_autogate", "Int");
            Add("oz_behavior_draft_", "String");
            Add("oz_behavior_draft_0", "String");
            Add("oz_behavior_draft_1", "String");
            Add("oz_behavior_library_v1", "String");
            Add("oz_behavior_selected_0", "String");
            Add("oz_behavior_selected_1", "String");
            Add("oz_bfort_auto", "String");
            Add("oz_board_nearest", "Int");
            Add("oz_bot_commit", "Int");
            Add("oz_bot_finish", "Int");
            Add("oz_botmatch", "Int");
            Add("oz_building_reach", "Int");
            Add("oz_calm_default_v1", "Int");
            Add("oz_capture_after_board", "Int");
            Add("oz_capture_run", "Int");
            Add("oz_carpark_bot", "Int");
            Add("oz_cfeel_auto", "String");
            Add("oz_cheateb_auto", "String");
            Add("oz_clearance_sim", "Int");
            Add("oz_vk_travel_time_routes", "Int");
            Add(OzNightUnitGamma.LegacyPreference, "Int");
            Add(OzNightUnitGamma.Preference, "Float");
            Add("oz_close_grab", "Int");
            Add("oz_crane_fix", "Int");
            Add("oz_crane_gun", "Int");
            Add("oz_croc_flee", "Int");
            Add("oz_croc_hurry", "Int");
            Add("oz_croc_water_cost", "Int");
            Add("oz_crocodiles", "Int");
            Add("oz_cursor_hw", "Int");
            Add("oz_demo_speed", "Float");
            Add("oz_dev", "Int");
            Add(Replay.DebugSession.ShowIntentsKey, "Int");
            Add(DebugIntroductionSeenKey, "Int");
            Add(DebugReportGuideSeenKey, "Int");
            Add("oz_duel_chat_key", "Int");
            Add("oz_duel_follow_host", "Int");
            Add(Multiplayer.DuelMenus.FindPlayersEnabledPreference, "Int");
            Add(Multiplayer.DuelMenus.FindPlayersModePreference, "Int");
            Add(Multiplayer.DuelMenus.FindPlayersAlertsPreference, "Int");
            Add(Multiplayer.DuelMenus.FindPlayersGhostsPreference, "Int");
            Add(OzForceBarOption.Pref, "Int");
            Add(OzForceBarOption.DuelPref, "Int");
            Add(Multiplayer.DuelRuntime.LastHostedRulesPreference, "String");
            foreach (string unit in OzBuildKeys.Units) Add(OzBuildKeys.Preference(unit), "Int");
            Add(OzBuildKeys.Preference(OzBuildKeys.Stop), "Int");
            Add(OzBuildKeys.Preference(OzBuildKeys.Clear), "Int");
                // Keep retired visual settings in preference history for older builds.
            Add("oz_vk_tank_damage_effects", "Int");
            Add("oz_vk_tank_damage_shake", "Int");
            Add(OzBattleOptions.SoloRadarKey, "Int");
            Add(OzBattleOptions.AiCombatTablesKey, "Int");
            Add(OzBattleOptions.AiIsolationKey, "Int");
            Add(OzBattleOptions.AiInitialRushKey, "Int");
            Add(OzBattleOptions.AiMissionContinuityKey, "Int");
            Add(OzBattleOptions.AutoDebugKey, "Int");
            Add(OzBattleOptions.AnalysisKey, "Int");
            Add(MapEditorTutorialKey, "Int");
            Add(AnalysisTutorialKey, "Int");
            Add(OzBattleOptions.DebugReplayKey, "Int");
            Add(OzBattleOptions.ReplayFpsKey, "Int");
            Add(OzBattleOptions.MoveSpeed1996Key, "Int");
            Add(OzBattleOptions.SoloHowitzerKey, "Int");
            Add(OzBattleOptions.SkirmishHowitzerKey, "Int");
            Add(OzBattleOptions.HostedHowitzerKey, "Int");
            Add(OzBattleOptions.SoloOpenZFortDefenseKey, "Int");
            Add(OzBattleOptions.SkirmishOpenZFortDefenseKey, "Int");
            Add(OzBattleOptions.HostedOpenZFortDefenseKey, "Int");
            Add(OzBattleOptions.SoloReplaceFortTurretsKey, "Int");
            Add(OzBattleOptions.SoloNoFortMissilesKey, "Int");
            Add(OzBattleOptions.SoloFortMissileNerf1996Key, "Int");
            Add(OzBattleOptions.SkirmishReplaceFortTurretsKey, "Int");
            Add(OzBattleOptions.SkirmishNoFortMissilesKey, "Int");
            Add(OzBattleOptions.SkirmishFortMissileNerf1996Key, "Int");
            Add(OzBattleOptions.HostedReplaceFortTurretsKey, "Int");
            Add(OzBattleOptions.HostedNoFortMissilesKey, "Int");
            Add(OzBattleOptions.HostedFortMissileNerf1996Key, "Int");
            Add(OzBattleOptions.SkirmishMoveSpeed1996Key, "Int");
            Add(OzBattleOptions.HostedMoveSpeed1996Key, "Int");
            Add(OzBattleOptions.SoloOpeningOrdersKey, "Int");
            Add(OzBattleOptions.SkirmishOpeningOrdersKey, "Int");
            Add(OzBattleOptions.HostedOpeningOrdersKey, "Int");
            Add(OzBattleOptions.SoloPlayerBalancingKey, "Int");
            Add(OzBattleOptions.SoloIdleKey, "Int");
            Add(OzBattleOptions.SoloCaptureKey, "Int");
            Add(OzBattleOptions.SkirmishPlayerBalancingKey, "Int");
            Add(OzBattleOptions.HostedPlayerBalancingKey, "Int");
            Add(OzBattleOptions.ClassicMissileKey, "Int");
            Add(OzAiSoloChoice.Key, "Int");
            Add(OzAiSoloChoice.LastModernKey, "Int");
            Add(OzMapReadabilityOptions.TeamRingsPref, "Int");
            Add(OzMapReadabilityOptions.RoutePreviewPref, "Int");
            Add(OzMapReadabilityOptions.GroupRoutePref, "Int");
            Add(OzMapReadabilityOptions.RadarPref, "Int");
            Add(OzMapReadabilityOptions.LegacyRadarSweepPref, "Int");
            Add(OzMapReadabilityOptions.RadarSweepPref, "Float");
            Add(OzTacticalPause.PrefKey, "Int");
            foreach (var binding in OzBindings.Defs) Add(binding.pref, "Int");
            Add(OzRobotSizeOption.Pref, "Int");
            Add(OzLowPicture.Pref, "Int");
            Add(OzWaterPlayCalm.ReflectionPref, "Int");
            Add(HeatGuardRuntime.LimitPref, "Int");
            Add(OzQuality.LighterFogPref, "Int");
            Add(OzQuality.DisableFogPref, "Int");
            Add(OzQuality.LegacyReduceMsaaPref, "Int");
            Add(OzQuality.MsaaPref, "Int");
            Add(OzQuality.AntiAliasingPref, "Int");
            Add(OzQuality.CustomPref, "Int");
            Add(OzQuality.HardwareAaPref, "Int");
            Add(OzQuality.PostAaPref, "Int");
            Add(OzQuality.FogPref, "Int");
            Add(Multiplayer.DuelMenus.ArmyPresetsPreference, "String");
            Add("oz_duel_sim", "Int");
            Add("oz_dusttrails", "Int");
            Add("oz_ebproof_auto", "String");
            Add("oz_edge_scroll", "Int");
            Add(OzSoloAllowedUnits.Preference, "String");
            Add(OzSoloMapTech.Preference, "String");
            Add("oz_eject_lock", "Int");
            Add(OzForkOptions.ColdKey, "Int");
            Add(OzForkOptions.IceKey, "Int");
            Add("oz_vk_ghillie", "Int");
            Add("oz_vk_ghillie_skirmish", "Int");
            Add("oz_vk_ghillie_hosted", "Int");
            Add("oz_electrobot", "Int");
            Add("oz_electrobot_cpu", "Int");
            Add("oz_elloud_auto", "String");
            Add("oz_enter_fallback", "Int");
            Add("oz_exit_lanes", "Int");
            Add("oz_exposed_drivers", "Int");
            Add("oz_fgtilt_auto", "String");
            Add("oz_fire_on_move", "Int");
            Add(OzFlagSizeOption.Pref, "Int");
            Add("oz_desert_style", "Int");
            Add("oz_robot_style", "Int");
            Add("oz_campaign_red_wins", "Int");
            Add("oz_campaign_blue_wins", "Int");
            Add("oz_conquest_welcomed", "Int");
            Add("oz_l01_tips_dismissed_v1", "Int");
            Add("oz_vk_flag_scale", "Float");
            Add("oz_flagview", "Int");
            Add("oz_fort_defender", "Int");
            Add("oz_fort_mortar", "Int");
            Add("oz_fort_rush", "Int");
            Add("oz_fortgun", "Int");
            Add("oz_fortgun_sim", "Int");
            Add("oz_gate_only", "String");
            Add("oz_gp3_auto", "String");
            Add("oz_gp53_auto", "String");
            Add("oz_grab_policy", "Int");
            Add("oz_grenade_boost", "Int");
            Add("oz_grenade_rule", "Int");
            Add("oz_gun_nose", "Int");
            Add("oz_heavy_pair", "Int");
            Add("oz_hp_always", "Int");
            Add("oz_htproof_auto", "String");
            Add("oz_hud", "Int");
            Add(OzHoverSounds.Preference, "Int");
            Add(OzAdaptiveMusic.Preference, "Int");
            Add("oz_hud_intro", "Int");
            Add("oz_khaki", "Int");
            Add("oz_kit_cursor", "Int");
            Add("oz_knock_hold", "Int");
            Add("oz_l17_crews", "Int");
            Add("oz_l17_wrecks", "Int");
            Add("oz_loopaudit", "Int");
            Add("oz_los_sim", "Int");
            Add("oz_ltail_auto", "String");
            Add("oz_menu_take", "Int");
            Add("oz_music", "Int");
            Add(OzLoadingMusic.Preference, "Int");
            Add("oz_music_drama_bag", "String");
            Add("oz_music_drama_last", "String");
            Add("oz_music_first_", "String");
            Add("oz_mv3fix_auto", "String");
            Add("oz_mv3proof_auto", "String");
            Add("oz_mv3proof_prevbrief", "Int");
            Add("oz_parked_paths", "Int");
            Add("oz_r3d_auto", "String");
            Add("oz_radar_dots", "Int");
            Add("oz_reduced_motion", "Int");
            Add("oz_repair_pad", "Int");
            Add("oz_robot_chatter", "Int");
            Add("oz_rocket_speed", "Int");
            Add("oz_run_over", "Int");
            Add("oz_shake", "Int");
            Add("oz_sheen", "Int");
            Add("oz_shore_beach", "Int");
            Add("oz_sndb_auto", "String");
            Add("oz_soft_cursor", "Int");
            Add("oz_squad_help", "Int");
            Add("oz_sv3_auto", "String");
            Add("oz_tank_duel_jeep", "Int");
            Add("oz_team_blue", "Int");
            Add(OzTerritoryBorders.LegacyPref, "Int");
            Add(OzTerritoryBorders.Pref, "Int");
            Add(OzTerritoryBorders.SizePref, "Int");
            Add(OpenZ.Multiplayer.DuelMenus.PortfolioObserverFlagPref, "Float");
            Add(OpenZ.Multiplayer.DuelMenus.PortfolioObserverCameraPref, "String");
            Add("oz_testmode", "Int");
            Add("oz_tough_prepare", "Int");
            Add("oz_tower_diag", "Int");
            Add("oz_tower_perch", "Int");
            Add("oz_tower_seat", "Int");
            Add("oz_toy_barrels", "Int");
            Add("oz_tracks", "Int");
            Add("oz_ui_scale", "Float");
            Add("oz_veterans", "Int");
            Add("oz_vformation_sim", "Int");
            Add("oz_vol_effects", "Float");
            Add("oz_vol_effects_scale", "Int");
            Add("oz_vol_music", "Float");
            Add("oz_vol_robots", "Float");
            Add(OzUiVolume.Pref, "Float");
            Add(OzGroupedRangeOption.Pref, "Int");
            Add("oz_vol_voice", "Float");
            Add("oz_zod_briefing", "Int");
            Add("oz_zod_exact", "Int");
            Add("oz_difficulty", "Int");
            Add("oz_mayhem", "Int");
            Add("oz_headstart", "Int");
            Add("oz_l10_ice", "Int");
            Add("oz_repair_apron", "Int");
            Add("oz_menu_open_select", "Int");
            Add("oz_l17_parked", "Int");
            Add("oz_overlap", "Int");
            Add("oz_overtake", "Int");
            Add("oz_path_v3", "Int");
            Add("oz_strike_groups", "Int");
            Add("oz_high_ground", "Int");
            Add("oz_lava_burns", "Int");
            Add("oz_shuttle_orders", "Int");
            Add("oz_shuttle", "Int");
            Add("oz_start_shuttle", "Int");
            Add("oz_play_blue", "Int");
            Add("oz_cpu_man_guns", "Int");
            Add("oz_foot_lock_v2", "Int");
            Add("oz_hero_legs", "Int");
            Add("oz_vehicle_size", "Int");
            Add("oz_unit_stats", "Int");
            Add("oz_fog_of_war", "Int");
            Add("oz_fog_look", "Int");
            Add("oz_weather", "Int");
            Add("oz_weather_salt", "Int");
            Add("oz_weather_match", "Int");
            Add("oz_night_shadows", "Int");
            Add("oz_sun_steps", "Int");
            Add("oz_cloud_shadows", "Int");
            Add("oz_chroma", "Int");
            Add("oz_deformable_ground", "Int");
            Add("oz_ending_debris", "Int");
            Add("oz_mech_foot_ik", "Int");
            Add("oz_mass_lod", "Int");
            Add("oz_smooth_frames", "Int");
            Add("oz_motion_blur", "Int");
            Add("oz_hit_flash", "Int");
            Add("oz_mist_detail", "Int");
            Add("oz_lite_ao", "Int");
            Add("oz_lite_shadows", "Int");
            Add("oz_lite_trees", "Int");
            Add("oz_lite_wrecks", "Int");
            Add("oz_anti_aliasing", "Int");
            Add("oz_gfx_api", "Int");
            Add("oz_gfx_quality", "Int");
            Add("oz_fps_cap", "Int");
            Add("oz_fps_counter", "Int");
            Add("oz_heat_guard", "Int");
            Add("oz_fullscreen", "Int");
            Add("oz_res_h", "Int");
            Add("oz_window_w", "Int");
            Add("oz_window_h", "Int");
            Add("oz_native_w", "Int");
            Add("oz_native_h", "Int");
            Add("oz_scroll_speed", "Int");
            Add("oz_middle_alt", "Int");
            Add("oz_right_drag_scroll", "Int");
            Add("oz_trackpad_scroll", "Int");
            Add("oz_touch", "Int");
            Add("oz_touch_help", "Int");
            Add("oz_free_camera", "Int");
            Add("oz_range_rings", "Int");
            Add("oz_minimal_ui", "Int");
            Add("oz_intro", "Int");
            Add("oz_menu_video", "Int");
            Add("oz_menu_video_auto", "Int");
            Add("oz_l10_brief", "Int");
            Add("oz_l10_brief_redo", "Int");
            Add("oz_l10_blue_screen", "Int");
            Add("oz_l10_jingle_tag", "Int");
            Add("oz_zod_cameo", "Int");
            Add("oz_zod_idle", "Int");
            Add("oz_zod_model", "Int");
            Add("oz_ue_set", "Int");
            Add("oz_ue_custom_base", "Int");
            Add("oz_ue_profile_base", "Int");
            Add("oz_ue_profile_changed", "Int");
            Add("oz_ue_arctic_lines", "Int");
            Add("oz_ue_arctic_caps", "Int");
            Add("oz_ue_arctic_cover", "Int");
            Add("oz_ue_arctic_snowfall", "Int");
            Add("oz_ue_labels", "Int");
            Add("oz_ue_lines", "Int");
            Add("oz_ue_motion", "Int");
            Add("oz_ue_pin", "Int");
            Add("oz_ue_sound", "Int");
            Add("oz_ue_bstat", "Int");
            Add("oz_ue_backdrop", "Int");
            Add("oz_ue_team", "Int");
            Add("oz_far_arm", "Int");
            Add("oz_speed", "Float");
            Add("oz_menu_level", "String");
            Add("oz_ue_profile", "String");
            Add("oz_ue_custom", "String");
            Add("oz_ue_dtab", "String");
            foreach (OzPanel panel in Enum.GetValues(typeof(OzPanel))) Add(OzHudLayout.PrefPrefix + panel, "String");
        }

        internal static Snapshot CaptureDebugPreferences()
        {
            var result = new Snapshot();
            void Read(string key, string kind)
            {
                // Installation-specific suffixes must never identify the installation in a shared report.
                string label = key == DebugIntroductionSeenKey ? "debugIntroductionSeen" :
                    key == DebugReportGuideSeenKey ? "debugReportGuideSeen" :
                    key == MapEditorTutorialKey ? "mapEditorTutorialSeen" :
                    key == AnalysisTutorialKey ? "analysisTutorialSeen" : key;
                var entry = new Entry { key = label, kind = kind };
                result.preferences.Add(entry);
                if (!PlayerPrefs.HasKey(key)) { entry.value = "<unset>"; return; }
                var invariant = System.Globalization.CultureInfo.InvariantCulture;
                if (kind == "Int") entry.value = PlayerPrefs.GetInt(key).ToString(invariant);
                else if (kind == "Float") entry.value = PlayerPrefs.GetFloat(key).ToString("R", invariant);
                else if (key == Multiplayer.DuelRuntime.LastHostedRulesPreference)
                {
                    // Retain only game rules. Never forward a raw lobby, names or proposal payloads.
                    try { entry.value = JsonUtility.ToJson(JsonUtility.FromJson<Multiplayer.DuelLobbyData>(PlayerPrefs.GetString(key)).ReadRules()); }
                    catch (Exception) { entry.value = "<invalid>"; }
                }
                else if (key == OzSoloAllowedUnits.Preference || key == OzSoloMapTech.Preference ||

                    key == Multiplayer.DuelMenus.PortfolioObserverCameraPref ||
                    key.StartsWith(OzHudLayout.PrefPrefix, StringComparison.Ordinal) ||
                    key == "oz_ue_profile" || key == "oz_ue_custom" || key == "oz_ue_dtab" ||
                    key == "oz_menu_level" || key == "oz_vk_review_model" || key == "oz_vk_review_effort")
                    entry.value = PlayerPrefs.GetString(key);
                else entry.value = "<local-only>";
            }
            EnumeratePreferences(Read);
            return result;
        }

        void SaveSnapshot()
        {
            try
            {
                PlayerPrefs.SetInt("oz_vk_settings_schema", Math.Max(Schema, PlayerPrefs.GetInt("oz_vk_settings_schema", 0))); PlayerPrefs.Save();
                var data = new Snapshot();
                void Add(string key, string kind)
                {
                    if (!PlayerPrefs.HasKey(key)) return;
                    string value = kind == "Int" ? PlayerPrefs.GetInt(key).ToString(System.Globalization.CultureInfo.InvariantCulture)
                        : kind == "Float" ? PlayerPrefs.GetFloat(key).ToString("R", System.Globalization.CultureInfo.InvariantCulture) : PlayerPrefs.GetString(key);
                    data.preferences.Add(new Entry { key = key, kind = kind, value = value });
                }
                EnumeratePreferences(Add);
                string json = JsonUtility.ToJson(data, true);
                if (json == lastJson) return;
                string folder = Path.Combine(Application.persistentDataPath, "OpenZ-VK", "preferences", "schema-" + Schema);
                Directory.CreateDirectory(folder);
                string current = Path.Combine(folder, "current.json");
                if (File.Exists(current) && File.ReadAllText(current) == json) { lastJson = json; return; }
                File.WriteAllText(Path.Combine(folder, DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fffffff") + ".json"), json);
                File.WriteAllText(current, json); lastJson = json;
            }
            catch (Exception error) { Debug.LogWarning("[OpenZ-VK] Could not back up preferences: " + error.Message); }
        }
    }
}

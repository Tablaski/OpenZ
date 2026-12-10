#if UNITY_EDITOR
// OpenZ (GPL-3.0) - version 1.6, level 10: the rows of the two frame-locked briefing recorders for level 10 (editor only; kit l10_briefings).
// OzBriefingRecTimes.Blue / Red ask here for every level that is not level 18. Picture times are seconds on each briefing's voice clip
// (l10_cues.json); takes and frames go into new folders (nothing older is touched).
using System.IO;
using UnityEngine;

namespace OpenZ
{
    public static class OzL10BriefingRec
    {
        static string JobRoot => Path.GetFullPath(Path.Combine(Application.dataPath, "../../../..")).Replace('\\', '/');

        /// <summary>The blue row of level 10 (null for any other level: the caller's own answer).</summary>
        public static OzBriefingRecTimes Blue(string level)
        {
            if (!OzWinter.Is(level)) return null;
            if (OzL10BlueNuke.On)
                return new OzBriefingRecTimes
                {   // 1.6 kit l10_brief_blue: the corner window from -5.03 s, clip scene_L10_blue_nuke 15.72 s, hand-back ~16.0 s
                    Level = level, Side = "blue", ClipName = "L10_briefing_blue_take",
                    ClipDir = JobRoot + "/work/staging/v1_6/kits/l10_brief_blue/_work/takes",
                    FramesRoot = JobRoot + "/work/tmp/l10_brief_rec",
                    WatchSeconds = 28f, TailSeconds = 2.5f,
                    Shots = new (float, string)[]
                    {
                        (-4.60f, "window_tree_sign"), (-2.75f, "bauble"), (-0.60f, "slam"), (-0.30f, "storm"), (0.60f, "what"), (1.30f, "what_two_shot"), (2.30f, "is_that_my_nuke"), (2.90f, "nuke_word"),
                        (4.50f, "cheer"), (6.70f, "fear"), (9.70f, "get_back"), (11.70f, "forts"), (12.60f, "film_0m18_before_the_cut"), (13.00f, "yard_from_above"), (13.40f, "pull"),
                        (14.00f, "leave_the_nuke"), (15.10f, "now_go"), (15.80f, "sidekick_leaves"), (16.20f, "hand_back")
                    }
                };
            if (OzL10Briefing.Polish28Blue)
                return new OzBriefingRecTimes
                {
                    Level = level, Side = "blue", ClipName = "L10_briefing_blue_take",
                    ClipDir = JobRoot + "/work/staging/v1_6/kits/l10_briefings/_work/takes",
                    FramesRoot = JobRoot + "/work/tmp/l10_brief_rec",
                    WatchSeconds = 30f, TailSeconds = 2.5f,
                    Shots = new (float, string)[]
                    {
                        (-4.60f, "window_tree"), (-2.75f, "bauble"), (-0.60f, "slam"), (-0.30f, "storm"), (0.60f, "what"), (3.00f, "cheer"), (5.40f, "fear"),
                        (8.40f, "get_back"), (10.40f, "forts"), (12.30f, "pull"), (13.40f, "leave_the_bomb"), (15.10f, "i_like_it"), (16.60f, "now_go"), (18.40f, "hand_back")
                    }
                };
            return new OzBriefingRecTimes
            {
                Level = level, Side = "blue", ClipName = "L10_briefing_blue_take",
                ClipDir = JobRoot + "/work/staging/v1_6/kits/l10_briefings/_work/takes",
                FramesRoot = JobRoot + "/work/tmp/l10_brief_rec",
                // round 4: clip scene_L10_blue 19.62 s (0.80 s gap at 13.6), fly-by from -10.8, the HQ full screen -4.78 .. 20.20, hand-back 22.32 s
                WatchSeconds = 40f, TailSeconds = 2.5f,
                Shots = new (float, string)[]
                {
                    (-9.90f, "fly_1"), (-7.90f, "fly_2"), (-5.90f, "fly_3"), (-4.00f, "tree"), (-2.75f, "bauble"), (-0.60f, "slam"), (-0.30f, "storm"), (1.30f, "what"), (3.70f, "cheer"),
                    (6.30f, "fear"), (9.20f, "get_back"), (11.30f, "forts"), (13.30f, "pull_a"), (14.70f, "pull_b"), (15.70f, "leave_the_bomb"), (17.60f, "i_like_it"),
                    (18.90f, "now_go"), (20.60f, "back_to_game"), (22.20f, "hand_back")
                }
            };
        }

        /// <summary>The red row of level 10 (null for any other level).</summary>
        public static OzBriefingRecTimes Red(string level)
        {
            if (!OzWinter.Is(level)) return null;
            if (OzL10Redo.On)   // 1.6 kit l10_brief_redo: the redone film's pictures (the seconds are the baked events)
                return new OzBriefingRecTimes
                {
                    Level = level, Side = "red", ClipName = "L10_briefing_red_take",
                    ClipDir = JobRoot + "/work/staging/v1_6/kits/l10_brief_redo/_work/takes",
                    FramesRoot = JobRoot + "/work/tmp/l10_brief_rec",
                    WatchSeconds = 30f, TailSeconds = 2.5f,
                    Shots = new (float, string)[]
                    {
                        (0.00f, "open_front_quarter"), (OzL10RedoData.Gust1, "gust1"), (2.60f, "gust1_sink"), (3.45f, "cans_past_lens"), (OzL10RedoData.Gust2, "control_gust"), (5.40f, "control_roll"),
                        (5.95f, "intercept_dive"), (6.60f, "pull_up_1"), (OzL10Redo.PullUp2, "pull_up_2_yank"), (OzL10RedoData.Crest + 0.02f, "crest"), (OzL10RedoData.Pass - 1.0f, "penguins_setup"),
                        (OzL10RedoData.Pass - 0.3f, "penguins_in"), (OzL10RedoData.Pass, "penguins_pass"), (OzL10RedoData.Pass + 0.45f, "penguins_after"), (OzL10RedoData.Pass + 1.1f, "penguins_held"),
                        (OzL10RedoData.Rock - 1.6f, "rock_setup"), (OzL10RedoData.Rock - 0.3f, "rock_in"), (OzL10RedoData.Rock + 0.03f, "rock_hit"), (OzL10RedoData.Touch + 0.02f, "first_leg"),
                        (OzL10RedoData.Belly + 0.03f, "slam"), (OzL10RedoData.Touch2 + 0.03f, "second_slam"), (OzL10RedoData.Stop - 0.15f, "skid_end"), (13.70f, "orbit_start"), (15.00f, "orbit_a"),
                        (17.80f, "orbit_b"), (19.70f, "ice_ramp"), (20.41f, "voice_end"), (21.80f, "hand_back")
                    }
                };
            return new OzBriefingRecTimes
            {
                Level = level, Side = "red", ClipName = "L10_briefing_red_take",
                ClipDir = JobRoot + "/work/staging/v1_6/kits/l10_briefings/_work/takes",
                FramesRoot = JobRoot + "/work/tmp/l10_brief_rec",
                // line zod_brief_L10 20.41 s, window open at -0.90, hand-back 21.71 s: the watch ends 6 s after the last word at the latest
                WatchSeconds = 30f, TailSeconds = 2.5f,
                Shots = new (float, string)[]
                {
                    (0.00f, "cam_slow_down"), (1.90f, "jolt1"), (2.87f, "relax"), (3.45f, "cans_past_lens"), (4.89f, "control_jolt"), (5.95f, "intercept"), (6.53f, "pull_up"),
                    (8.30f, "wall_crest"), (9.30f, "penguins_a"), (9.90f, "penguins_b"), (10.60f, "penguins_c"), (11.65f, "smash_in"), (11.85f, "smash"), (12.35f, "touchdown"),
                    (13.60f, "stop"), (15.00f, "orbit_a"), (17.80f, "orbit_b"), (19.70f, "ice_ramp"), (20.41f, "voice_end"), (21.80f, "hand_back")
                }
            };
        }
    }
}
#endif

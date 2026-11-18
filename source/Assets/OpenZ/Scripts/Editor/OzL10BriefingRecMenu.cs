// OpenZ (GPL-3.0) - version 1.6, level 10: the menu of the frame-locked briefing recorders for level 10 (editor only; kit l10_briefings).
// The level 18 recorders, pointed at level 10 (their rows: View/OzL10BriefingRecTimes.cs). Enter Play on the MainMenu scene first.
//  1 Record Blue = OzBlueCutsceneProof (job RecordBriefing) with Level "L10", plus the per-frame log and the sound log beside the take.
//  2 Record Red  = OzRedBriefingRecorder: the red briefing with the level-start flyover under it.
//  3 Switches    = the two level 10 switches into the log (oz_l10_brief, oz_l10_jingle_tag), 4 Status = the stage, the flight, the hand-back.
using UnityEditor;
using UnityEngine;

namespace OpenZ.EditorTools
{
    public static class OzL10BriefingRecMenu
    {
        const string M = "OpenZ/V1.6/L10 Briefings/";

        [MenuItem(M + "1 Record Blue (MainMenu, Play)", false, 7701)]
        static void RecBlue()
        {
            if (!Playing()) return;
            OzBlueCutsceneProof.Level = OzWinter.Level;
            OzBriefingFrameLog.Begin();
            OzBlueCutsceneProof.Start(OzBlueCutsceneProof.Job.RecordBriefing);
        }

        [MenuItem(M + "2 Record Red (MainMenu, Play)", false, 7702)]
        static void RecRed() { if (Playing()) OzRedBriefingRecorder.Start(OzWinter.Level); }

        [MenuItem(M + "3 Switches into the log", false, 7703)]
        static void Switches()
        {
            Debug.Log($"[OzL10BriefingRecMenu] {OzL10Briefing.PrefOn} = {PlayerPrefs.GetInt(OzL10Briefing.PrefOn, 1)} (briefings {(OzL10Briefing.On ? "ON" : "OFF")}), "
                      + $"{OzL10Briefing.PrefTag} = {PlayerPrefs.GetInt(OzL10Briefing.PrefTag, 1)} (jingle tag {(OzL10Briefing.TagOn ? "ON" : "OFF")}), {ZodBriefing.PrefBriefing} = {PlayerPrefs.GetInt(ZodBriefing.PrefBriefing, 1)}");
        }

        [MenuItem(M + "4 Status (Play)", false, 7710)]
        static void Status()
        {
            Debug.Log("[OzL10BriefingRecMenu] " + ZodFlyover.Status() + "\n" + OzL10BriefingStage.Status() + "\nL10 frames flown " + ZodFlyover.L10Frames + ", shuttle lines " + ZodBriefing.ShuttleHostLines
                      + "\n" + OzRedBriefingRecorder.HandBackState("now"));
        }

        static bool Playing()
        {
            if (!Application.isPlaying) { Debug.LogWarning("[OzL10BriefingRecMenu] enter Play on the MainMenu scene first"); return false; }
            return true;
        }
    }
}

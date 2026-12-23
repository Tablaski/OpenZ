                                                                                                                         
using UnityEngine;

namespace OpenZ
{
                 
                                                                                                                                    
                                                                                                                              
                                                                      
                                                                                                                                          
                                                                                                                                      
                                                                                                                                        
                                                                                                                                       
                                                                                                                                       
                                                                                                                                        
                                                                                           
                                                                                                                                       
                  
    public sealed partial class ZodBriefing
    {
        bool blueCardOpen, blueHidden;
        /// <summary>Checks (1.2 item 65): the times the box hid the comms window, the windows it folded itself (none expected: a faded
        /// line's window folds by itself), and whether any comms window is on the screen now (opening, open or folding).</summary>
        public static int BlueHides { get; private set; }
        public static int BlueWindowsFolded { get; private set; }
        public static bool CommsVisible => I && I.comms != null && I.comms.Visible;
        /// <summary>Checks: the blue card's openings and closings, and the commander's lines it faded out, since the game started.</summary>
        public static int BlueCardOpens { get; private set; }
        public static int BlueCardCloses { get; private set; }
        public static int BlueQuipsFaded { get; private set; }
        /// <summary>Checks: the blue channel's card is on the screen (opening or open).</summary>
        public static bool BlueCardShown => I && I.blueCardOpen && I.comms != null && I.comms.BlueCard;
        /// <summary>Checks: the comms window is up, its speaker and eyebrow labels, and whether its well shows the commander's feed.</summary>
        public static bool CommsOpen => I && I.comms != null && I.comms.IsOpen;
        public static string CommsSpeaker => I && I.comms != null ? I.comms.SpeakerText : "";
        public static string CommsEyebrow => I && I.comms != null ? I.comms.EyebrowText : "";
        public static bool CommsFeedShown => I && I.comms != null && I.comms.FeedShown;

        /// <summary>MenuRules, before the commander's own rules. True = the blue card owns the window this frame (his rules wait).</summary>
        bool BlueCommsRules(string view, float now)
        {
            bool want = view == "Select" && menu && menu.CampaignRadio && OzPlayBlue.BoxOn && !GameBoot.TestMode && !Automated;
            if (want)
            {
                if (perf != null)
                {   // he was on the air when the box was ticked: his line fades out now, the card follows when his window has folded
                    if (perf.fadeSpeed <= 0f) { perf.Abort(0.3f); BlueQuipsFaded++; Debug.Log("[ZodCameo] PLAY AS BLUE ticked: " + perf.id + " fades out (no commander on the blue side)"); }
                    return true;
                }
                if (comms != null && !comms.Closed && !evilCardOn)
                {   // 1.2 item 65: no comms window of any kind while the box is ticked; one still up without a line of his folds now (item 75: except the blue side's own card)
                    if (comms.IsOpen) { comms.Close(); BlueWindowsFolded++; Debug.Log("[ZodCameo] PLAY AS BLUE ticked: the comms window folds away (no comms window on the blue side)"); }
                    return true;
                }
                if (!blueHidden)
                {
                    blueHidden = true; BlueHides++;
                    Debug.Log("[ZodCameo] PLAY AS BLUE ticked: no comms window on the battlefield screen (no commander, no channel card; the blue side's own characters come later)");
                }
                EvilCardTick(now);                                                                     // 1.2 item 75: the blue side's own channel card, EvilZod's feed (ZodBriefing.EvilCard.cs)
                return true;
            }
            if (blueHidden)
            {
                EvilCardClose(view == "Select" ? "the side changed" : "the battlefield screen left");   // 1.2 item 75 (ZodBriefing.EvilCard.cs)
                blueHidden = false;
                Debug.Log("[ZodCameo] the comms window may show again (" + (view == "Select" ? "the box unticked" : "the battlefield screen left") + "): the commander's rules again");
            }
            if (blueCardOpen)
            {
                blueCardOpen = false; BlueCardCloses++;
                if (comms != null) comms.Close();
                if (view != "Loading") PlayCardStatic("comms_static_close");
                Debug.Log("[ZodCameo] the blue channel's card folds away (" + (view == "Select" ? "the box unticked" : "the battlefield screen left") + "): the commander's rules again");
            }
            return false;
        }

        /// <summary>The window's plain static clip on the window's own source and level (as PlayStatic, without the radio calls' draw).</summary>
        void PlayCardStatic(string clip)
        {
            if (!staticEdge || clip != "comms_static_close") return;
            if (!statics.TryGetValue(clip, out var c)) statics[clip] = c = Resources.Load<AudioClip>("OpenZ/Zod/Sfx/" + clip);
            if (!c) return;
            staticEdge.Stop(); staticEdge.clip = c; staticEdge.pitch = Random.Range(0.93f, 1.07f);
            staticEdge.volume = Mathf.Clamp01(VoiceGain() * Mathf.Pow(10f, staticEdgeDb / 20f)); staticEdge.Play();
            OzSoundLog.Add("ZodCameo", "comms_blue_close", c.name, "PLAY", staticEdge.volume);
        }

#if UNITY_EDITOR
                                                                                                                           
        public static void ProofForgetQuips() => quipped.Clear();

                                                                                                                                              
                                                               
        public static bool ProofSkipBriefing()
        {
            if (SkipHoliday()) return true;
            if (!I || I.mode != Mode.Level || I.phase != Phase.Briefing || I.perf == null || I.perf.done || I.skipped) return false;
            I.skipped = true; I.perf.Abort(0.22f); AudioDirector.UI("ui_cancel");
            Debug.Log($"[ZodCameo] briefing skipped at {I.perf.t:F1} s (a Play proof, as the SPACE key)");
            return true;
        }
#endif
    }
}

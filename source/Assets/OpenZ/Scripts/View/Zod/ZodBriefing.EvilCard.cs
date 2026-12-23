                                                                                                                  
using UnityEngine;

namespace OpenZ
{
                 
                                                                                                                                         
                                                                                                                                          
                                                                                                                                           
                                                                                                                                                            
                                                                                                                                           
                  
    public sealed partial class ZodBriefing
    {
        OzEvilStage evilStage; bool evilCardOn;
        public static int EvilCardOpens { get; private set; }
        public static bool EvilCardShown => I && I.evilCardOn && I.comms != null && I.comms.IsOpen;

        /// <summary>BlueCommsRules, the strip is the blue side's: the card with EvilZod's feed (opened once; kept while it is up).</summary>
        void EvilCardTick(float now)
        {
            if (evilCardOn) { if (comms != null && comms.Closed) evilCardOn = false; else { if (evilStage) evilStage.VoiceGain = VoiceGain(); EvilLinesTick(now); return; } }   // 1.2 items 98c / 99: his lines (ZodBriefing.EvilLines.cs)
            if (comms == null) EnsureComms(1f);
            if (!comms.Closed) return;                                                                 // the commander's window still folding: next frame
            if (!evilStage) { evilStage = OzEvilStage.Create(transform, "L02"); evilStage.SetLive(false); }
            if (!evilStage.HasEvilZod) { if (menu) menu.EndWelcome(); if (!evilCardWarned) { evilCardWarned = true; Debug.LogWarning("[ZodCameo] blue channel card: EvilZod's model is missing (Resources/OpenZ/Blue/Characters): the strip stays empty"); } return; }
            var lay = ZodLayout.Receiver(true, menu && menu.FirstConquest); lay.eyebrow = "COMMS · EVIL HQ"; lay.channel = "CH 02";
            var px = comms.WellPixels(lay);
            evilStage.EnsureFeed(px.x, px.y);
            evilStage.SetLive(true, false);
            evilStage.BeginScene(null, false);
            evilStage.VoiceGain = VoiceGain();
            string hostBefore = ZodComms.Host; ZodComms.Host = OzBlueScenes.EvilZodName;
            comms.Open(lay, evilStage.Feed);
            ZodComms.Host = hostBefore; comms.LetterboxSpeaker(null);
            if (comms.NameLabel != null) comms.NameLabel.Set(OzBlueScenes.EvilZodName);
            comms.ApplyRank();
            SetEvilSpeaker();
            comms.SetCue(lay.conquest ? "" : OzBlueScenes.Company);
            if (staticEdge && staticEdge.isPlaying) staticEdge.Stop();
            evilCardOn = true; EvilCardOpens++; BlueCardOpens++;
            Debug.Log("[ZodCameo] blue channel card: EvilZod's feed on the battlefield screen (HQ requested)");
        }
        bool evilCardWarned;
        void SetEvilSpeaker() { string h = ZodComms.Host; ZodComms.Host = OzBlueScenes.EvilZodLabel; comms.ApplyRank(); ZodComms.Host = h; }

        /// <summary>The side changed or the screen was left: the card folds, the stage goes dark.</summary>
        void EvilCardClose(string why)
        {
            if (!evilCardOn) return;
            evilCardOn = false; BlueCardCloses++;
            if (comms != null) comms.Close();
            if (evilStage) evilStage.SetLive(false);
            if (MenuView() != "Loading") PlayCardStatic("comms_static_close");
            Debug.Log("[ZodCameo] blue channel card folds away (" + why + ")");
        }
    }
}

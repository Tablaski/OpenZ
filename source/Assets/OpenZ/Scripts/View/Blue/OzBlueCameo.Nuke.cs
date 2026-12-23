                                                                                                                           
                                                                                                                                       
                                                                                                                                      
                                                                                                                                         
                                                                                                                                       
                                                                                                                                        
                                                                                                     
using System;
using UnityEngine;

namespace OpenZ
{
    public sealed partial class OzBlueCameo
    {
        /// <summary>OpenZVoiceV3.PlanNuke: the blue nuke scene can play now (a blue level in play, no other scene up, the data there).</summary>
        public static bool CanPlayNuke => I && OzPlayBlue.Active && I.phase == Phase.Play && ZodBriefing.Enabled && !I.Bots && !GameBoot.TestMode && !I.Automated
                                          && I.show == null && (I.comms == null || I.comms.Closed) && OzBlueScenes.Shared.Ready(OzBlueScenes.WinNuke, out _);
        /// <summary>Seconds from PlayNuke to the fist on the cap at most (the window's preroll + the press beat + the fist's travel).</summary>
        public static float NukeLeadSeconds
        {
            get
            {
                if (CanPlayNuke)
                {
                    var p = I.PlanVictory();
                    if (p.intro != null) return p.intro.scene.preroll + p.Press + .10f;
                }
                var s = OzBlueScenes.Shared.Scene(OzBlueScenes.WinNuke);
                float press = -1f;
                if (s?.beats != null) foreach (var b in s.beats) if (b.who == "ez" && b.beat == "press") press = b.t;
                return (s != null ? Mathf.Max(0.45f, s.preroll) : 0.45f) + (press >= 0f ? press + OzEvilStage.PressHit : s != null ? s.length : 10f) + 0.1f;
            }
        }
        /// <summary>The longest the nuke intro waits for the press (the whole scene with its tail).</summary>
        public static float NukeMaxSeconds { get { if (NukeShowing && I.show.desert != null) return I.show.preroll + I.show.end + 1.5f; var s = OzBlueScenes.Shared.Scene(OzBlueScenes.WinNuke); return s != null ? s.preroll + s.length + s.tail + 1.5f : 13f; } }
        /// <summary>True while the blue nuke scene is up (the intro's wait uses the blue limit then).</summary>
        public static bool NukeShowing => I && I.show != null && I.show.kind == "nuke" && !I.show.done;
        public static int NukePresses { get; private set; }

        /// <summary>Opens the nuke scene; onPress runs when the fist meets the cap. False = the scene cannot play now.</summary>
        public static bool PlayNuke(Action onPress)
        {
            if (!CanPlayNuke) return false;
            var z = I;
            z.EnsureStage(); z.EnsureComms();
            var lay = NukeLayout();
            return z.StartLaunchReport(lay, onPress, false);
        }

        /// <summary>The in-game window, a little bigger than the commander's (the reveal needs the room), at the same place.</summary>
        public static ZodLayout NukeLayout()
        {
            var l = ZodLayout.InGame();
            l.wellW = 400f; l.wellH = 300f; l.eyebrow = "COMMS · EVIL HQ"; l.channel = "CH 02"; l.scale = WindowScale;
                                                                                                                                            
            // (top-left, clear of the HUD's centred top bar), not the commander's in-game place 212 u down
            var br = ZodLayout.Briefing(); l.anchor = br.anchor; l.x = br.x; l.y = br.y;
            return l;
        }

        /// <summary>Play check: the nuke scene now (the press only logs; no strike is launched).</summary>
        public static string DebugNuke()
        {
            if (!I) return "no OzBlueCameo in this scene";
            if (I.show != null) return "busy: " + I.show.kind;
            if (!OzBlueScenes.Shared.Ready(OzBlueScenes.WinNuke, out var why)) return why;
            I.EnsureStage(); I.EnsureComms();
            if (I.victoryPlan?.played == true) { I.victoryPlan.Release(); I.victoryPlan = null; }
            bool ok = I.StartLaunchReport(NukeLayout(), null, true);
            return ok ? "playing the blue nuke scene" : "failed";
        }

        /// <summary>Play check: one ending scene now, on the screen, without a fort down (the pictures only).</summary>
        public static string DebugEnding(bool won)
        {
            if (!I) return "no OzBlueCameo in this scene";
            if (I.show != null) return "busy: " + I.show.kind;
            I.StartCoroutine(I.EndingRoutine(won, null));
            return "playing the blue " + (won ? "win" : "lose") + " ending";
        }
    }
}

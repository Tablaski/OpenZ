                                                                                                                             
                                                                                                                                    
                                                                                                                                           
                                                                                                                                           
                                                                                                                                          
                                                                                                             
                                                                                              
                                                                                                                             
                                                                                                                              
using System.Collections.Generic;
using UnityEngine;

namespace OpenZ
{
    public sealed partial class ZodBriefing
    {
        public const string BoysHostName = "ALAN + BRAD";
                                                                                                                     
        public static int BoysHostLines { get; private set; }

        static bool IsBradCue(ZodCue c) => c != null && c.text != null && c.text.StartsWith("Brad:");

                                                                                                                                                     
        bool BoysHost(Kind kind, ZodLine line)
        {
            ZodComms.Host = null;                                                                       // every line starts with the commander's plate; BoysHostBegin sets the other name
            if (kind != Kind.Briefing || mode != Mode.Level || line == null || line.host != "boys" || !game) return false;
            var tub = OzL07HotTubSet.For(game.level);                                                   // level 7: the hot tub holds the line the same way
            if (tub) return tub.Ready;
            var set = OzL16LoungerSet.For(game.level);
            return set && set.Ready;
        }

        /// <summary>StartPerf, in place of StartBoys + AddAlanCueFx. False = the set could not start (the caller opens as on every level).</summary>
        bool BoysHostBegin(Perf p)
        {
            var tub = OzL07HotTubSet.For(game.level);
            var set = OzL16LoungerSet.For(game.level);
            if ((!set && !tub) || p?.line == null) return false;
            var a = new List<Vector2>(); var b = new List<Vector2>();
            if (p.line.cues != null)
                foreach (var c in p.line.cues)
                {
                    if (IsAlanCue(c)) a.Add(new Vector2(c.start, c.end));
                    else if (IsBradCue(c)) b.Add(new Vector2(c.start, c.end));
                }
            // the line's clock: seconds on the voice clip (negative before it); +infinity while the window closes; NaN when the line is gone
            System.Func<float> lineClock = () => perf == p ? (p.done ? float.PositiveInfinity : p.t) : float.NaN;
            if (tub ? !tub.BriefBegin(stage, voice, a, b, lineClock, VoiceGain()) : !set.BriefBegin(stage, voice, a, b, lineClock, VoiceGain())) return false;
            ZodComms.Host = BoysHostName; comms?.ApplyRank();
            stage.GazeBoys = false;
            BoysHostLines++;
            Debug.Log($"[ZodCameo] {p.id}: held by the two robots on their loungers ({a.Count} cues of the smaller one, {b.Count} of the bigger one), plate {BoysHostName}");
            return true;
        }

        /// <summary>The lounger set: its briefing is over, the plate is the commander's again.</summary>
        internal static void BoysHostEnd()
        {
            ZodComms.Host = null;
            if (I && I.comms != null) I.comms.ApplyRank();
        }

        /// <summary>The window's signal meter also follows the two robots' jaws on their loungers.</summary>
        static float LoungerMouth01 => OzL16LoungerSet.I ? OzL16LoungerSet.I.Mouth01 : OzL07HotTubSet.I ? OzL07HotTubSet.I.Mouth01 : 0f;
    }
}

                                                                                                                                                     
                                                                                                                                               
                                                                                                                                     
                                                                                                                                      
                                                                                                                                       
                                                                                                                                      
                                             
                                                                                                   
                                                                                                                                
                                                                                                                              
using System.Collections.Generic;
using UnityEngine;

namespace OpenZ
{
    public sealed partial class ZodBriefing
    {
        public const string TrioHost = "trio";
                                                                                                                                                  
                                                                                                                                                   
                                                                                                                                                            
        public static readonly float[] L18RedCuts = { 5.87f, 0.8f, 11.72f, 0.78f };
        public static float LineWarp(string id, float clipT)
        {
            if (id != "zod_brief_L18") return clipT;
            float t = clipT;
            for (int i = 0; i + 1 < L18RedCuts.Length; i += 2) if (clipT >= L18RedCuts[i]) t += L18RedCuts[i + 1];
            return t;
        }
                                                                                                             
        public static int TrioHostLines { get; private set; }

                                                                                                                                          
                                                                                                                         
        bool TrioHostBegin(Kind kind, Perf p)
        {
            if (kind != Kind.Briefing || mode != Mode.Level || p?.line == null || p.line.host != TrioHost || !game) return false;
            var set = OzL18WatchSet.For(game.level);
            if (!set || !set.Ready) return false;
            var a = new List<Vector2>(); var b = new List<Vector2>(); var z = new List<Vector2>();
            if (p.line.cues != null)
                foreach (var c in p.line.cues)
                {
                    if (c == null) continue;
                    if (IsAlanCue(c)) a.Add(new Vector2(c.start, c.end));
                    else if (IsBradCue(c)) b.Add(new Vector2(c.start, c.end));
                    else z.Add(new Vector2(c.start, c.end));
                }
            // the line's clock: seconds on the voice clip (negative before it); +infinity while the window closes; NaN when the line is gone
            System.Func<float> lineClock = () => perf == p ? (p.done ? float.PositiveInfinity : p.t) : float.NaN;
            if (!set.BriefBegin(stage, voice, a, b, z, lineClock, VoiceGain())) return false;
            ZodComms.Host = null; comms?.ApplyRank();                                                   // the commander's own plate
            stage.GazeBoys = false;
            TrioHostLines++;
            Debug.Log($"[ZodCameo] {p.id}: held by Zod, Alan and Brad on their fort's parapet ({z.Count} cues of the commander, {a.Count} of the smaller robot, {b.Count} of the bigger one)");
            return true;
        }

        /// <summary>The window's signal meter also follows the three on the parapet.</summary>
        static float WatchMouth01 => OzL18WatchSet.I && OzL18WatchSet.I.BriefingOn ? OzL18WatchSet.I.Mouth01 : 0f;
    }
}

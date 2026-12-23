using System;
using System.Collections.Generic;
using OpenZ.Sim;

namespace OpenZ
{
                 
                                                                                                                             
                                                                                                                               
                                                                                                                     
                            
                                                                                                             
                                                                                         
                                                                                                                                    
                                                                                  
               
                                                                                                                              
                                                                  
                  
    public sealed class OzStrikeWarningRule
    {
        public const double GapSec = 300.0, LateSec = 6.0;
        readonly int count;
        readonly Random rng;
        readonly List<int> bag = new List<int>();
        int last = -1;
        double pendingSince = -1, lastSaid = double.NegativeInfinity;

        /// <summary>Marches started (requests), lines said, dropped: no radar, inside the 5-minute gap, too late (a voice was busy).</summary>
        public int Requests, Said, NoRadar, InGap, TooLate;
        /// <summary>The last line said (index) and when (game time).</summary>
        public int LastLine => last;
        public double LastSaidAt => lastSaid;
        public bool Waiting => pendingSince >= 0;

        public OzStrikeWarningRule(int lines, int seed) { count = Math.Max(1, lines); rng = new Random(seed); }

        /// <summary>The computer's record: true only for the moment a strike group starts to march.</summary>
        public static bool MarchStart(ZBot.StrikeEventKind kind) => kind == ZBot.StrikeEventKind.Formed;

        /// <summary>One event of an enemy computer's strike group record (game time, real time, does the human player own a radar now).</summary>
        public void Note(ZBot.StrikeEventKind kind, double gameTime, double realTime, bool radar)
        {
            if (!MarchStart(kind)) return;
            Requests++;
            if (!radar) { NoRadar++; return; }
            if (gameTime - lastSaid < GapSec) { InGap++; return; }
            if (pendingSince < 0) pendingSince = realTime;
        }

                                                                                              
        public int Tick(double gameTime, double realTime, bool radar, bool voiceBusy)
        {
            if (pendingSince < 0) return -1;
            if (!radar) { pendingSince = -1; NoRadar++; return -1; }                       // the radar was lost while it waited
            if (realTime - pendingSince > LateSec) { pendingSince = -1; TooLate++; return -1; }
            if (voiceBusy) return -1;
            pendingSince = -1; lastSaid = gameTime; Said++;
            if (bag.Count == 0) Refill();
            last = bag[0]; bag.RemoveAt(0);
            return last;
        }

        void Refill()
        {
            for (int i = 0; i < count; i++) bag.Add(i);
            for (int i = count - 1; i > 0; i--) { int j = rng.Next(i + 1); (bag[i], bag[j]) = (bag[j], bag[i]); }
            if (count > 1 && bag[0] == last) { int j = 1 + rng.Next(count - 1); (bag[0], bag[j]) = (bag[j], bag[0]); }   // never the same line twice in a row
        }
    }
}

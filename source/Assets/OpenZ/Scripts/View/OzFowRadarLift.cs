// OpenZ (GPL-3.0) - version 1.5 kit r14_r16: MAYHEM's line-of-sight fog lifted over the whole map while a radar of ours stands. Plain C#, no Unity,
// never read by the rules (view only).
using System;

namespace OpenZ
{
                 
                                                                                                                                                        
                                                                                                                                                       
                                                                                                                                                       
                                                                                                                                                           
                                                                                                                                                          
                                                                                                                                                        
                                                                                                                                                       
                                                           
                  
    public sealed class OzFowRadarLift
    {
        /// <summary>Seconds the lift takes, out and back.</summary>
        public const float Seconds = 1.0f;
        /// <summary>0 .. 1, linear in time (see the class notes).</summary>
        public float Value { get; private set; }
        /// <summary>A standing radar of ours as the last step saw it.</summary>
        public bool Radar { get; private set; }
        /// <summary>Checks: radars gained (none -> some) and lost (some -> none) since the start.</summary>
        public int Gains, Losses;

        /// <summary>The match start: at once, no fade on the first frame.</summary>
        public void Start(bool radar) { Radar = radar; Value = radar ? 1f : 0f; Gains = Losses = 0; }

        /// <summary>A frame of dt seconds; radar = the player's side owns a standing radar now. Returns 1 when one was gained in this step, -1 when the last
        /// was lost, 0 otherwise.</summary>
        public int Step(float dt, bool radar)
        {
            int turn = 0;
            if (radar != Radar) { Radar = radar; if (radar) { Gains++; turn = 1; } else { Losses++; turn = -1; } }
            float goal = radar ? 1f : 0f;
            if (Value != goal && dt > 0f)
            {
                float d = dt / Seconds;
                Value = goal > Value ? Math.Min(goal, Value + d) : Math.Max(goal, Value - d);
            }
            return turn;
        }

                                                                                                                                                       
        public float Eased { get { float x = Value; return x <= 0f ? 0f : x >= 1f ? 1f : x * x * x * (x * (x * 6f - 15f) + 10f); } }
        /// <summary>The seen value (0 .. 255) every explored cell has at least now, for the units' hiding.</summary>
        public byte Floor => (byte)Math.Min(255, (int)(Value * 255f + 0.5f));
                                                                                                    
        public byte Lift(byte v) { byte f = Floor; return v > f ? v : f; }
        /// <summary>Fully lifted: the line-of-sight fog's pass block can be skipped.</summary>
        public bool Full => Value >= 1f;
    }
}

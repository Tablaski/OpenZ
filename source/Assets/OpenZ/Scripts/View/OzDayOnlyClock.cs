using System;

namespace OpenZ
{
                 
                                                                                                                                   
                                                                                                                                  
                                                                                                                              
                        
                            
                                                                                                                         
                                                                            
                                                                                                                                    
                                                                                                                                   
               
                                                                                                                                 
                                    
                  
    public sealed partial class OzDayOnlyClock
    {
        /// <summary>The time of day the level keeps: the day look of every day picture (high sun, no lamps).</summary>
        public float Hold = 0.08f;
        /// <summary>The last time of day that still counts as day (the last day key before the golden dusk).</summary>
        public float Latest = 0.22f;
        /// <summary>From here (dawn, the night shade gone) up to Hold the clock runs on: the level-start sunrise lies in it.</summary>
        public float DawnFrom = 0.92f;
        /// <summary>Game seconds of the travel back to day.</summary>
        public float EaseSeconds = 4f;

        /// <summary>A travel back to day is under way.</summary>
        public bool Easing { get; private set; }
        /// <summary>Travels started since this object was made.</summary>
        public int Eases { get; private set; }
        /// <summary>The clock the last travel started from, and its length (day fractions; below 0 = backwards through the afternoon).</summary>
        public float EaseFrom => e0;
        public float EaseTravel => eDist;
        float e0, eDist, eT;

        public static float Rep(float x) => x - (float)Math.Floor(x);
        static float Smooth(float x) { x = Math.Min(1f, Math.Max(0f, x)); return x * x * (3f - 2f * x); }
        /// <summary>t on the arc that runs forward from a to b (a on it, b not).</summary>
        static bool OnArc(float t, float a, float b) => Rep(t - a) < Rep(b - a);

        /// <summary>The morning: from dawn up to (not including) Hold.</summary>
        public bool InMorning(float t) => OnArc(Rep(t), DawnFrom, Hold);
        /// <summary>The day: from Hold up to and including Latest.</summary>
        public bool InDay(float t) => Rep(Rep(t) - Hold) <= Rep(Latest - Hold);

        /// <summary>One frame. before = the clock at the start of the frame, after = the clock after DayNight's own advance,
        /// dt = game seconds of this frame (0 while paused), active = the option is off and the match clock may be held.
        /// Returns the clock to show this frame.</summary>
        public float Step(float before, float after, float dt, bool active)
        {
            if (!active) { Easing = false; return after; }
            if (!Easing)
            {
                float b = Rep(before);
                if (InMorning(b))
                {
                    float a = Rep(after), travel = Rep(a - b), left = Rep(Hold - b);
                    return travel < 0.5f && travel >= left ? Hold : a;                             // runs on, stops exactly at Hold
                }
                if (InDay(b)) return b;                                                             // stands
                float fwd = Rep(Hold - b), back = Rep(b - Hold);                                    // dusk, night or dawn: back to day
                e0 = b; eDist = fwd <= back ? fwd : -back; eT = 0f; Easing = true; Eases++;
                BuildLookPath();                                                                    // the travel eased by the look (OzDayOnlyClock.Look.cs)
            }
            eT += Math.Max(0f, dt);
            if (eT >= EaseSeconds) { Easing = false; return Hold; }
            return Rep(e0 + eDist * AlongLook(Smooth(eT / Math.Max(0.01f, EaseSeconds))));
        }
    }
}

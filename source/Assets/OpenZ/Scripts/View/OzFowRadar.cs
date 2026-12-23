// OpenZ (GPL-3.0) - version 1.4, FOG OF WAR: the radar circle's growth. Plain C#, no Unity, never read by the rules (view only).
using System;
using System.Collections.Generic;

namespace OpenZ
{
                 
                                                                                                                                            
                                                                                                                                                
                                                                                                          
                            
                                                                                                                               
                                                                                                                              
                                                                                                                                          
                                                                                                                                       
                                                                                                                                             
                                                                                                                                         
                                        
                                                                                                                                         
                                                                                                                                        
                                                                                                                                            
                                                                                          
                                                                                                                           
                                                                                                                                            
               
                  
    public sealed class OzFowRadar
    {
        /// <summary>The radar circle: 384 Zod px = 48 m (8 px = 1 m), to the outer end of the soft edge as every sight circle.</summary>
        public const int CirclePx = 384;
        /// <summary>The opening's length (s, real time).</summary>
        public const float GrowSeconds = 2.5f;
        /// <summary>The most one frame moves the growth (s): a hitch slows it down, it never jumps.</summary>
        public const float MaxStepSeconds = 0.1f;

                                                                                  
        public enum Step { Idle, Started, Growing, Opened, OpenedAtOnce, AlreadyOpen }

        sealed class Growth { public float From, Edge, Age, Radius; public bool Done; public int Round; }
        readonly Dictionary<int, Growth> growths = new Dictionary<int, Growth>();
        readonly List<int> gone = new List<int>();
        int round; float dt;

        /// <summary>Radars whose circle is still growing after the last round.</summary>
        public int Growing { get; private set; }
        /// <summary>Checks: openings started (animated), circles opened at once (the match start), radars whose circle was all open already
        /// (nothing to animate), growths forgotten (lost, a ruin).</summary>
        public int Started, AtOnce, AlreadyOpen, Forgotten;

        /// <summary>Smootherstep, 6t^5 - 15t^4 + 10t^3 (0 at 0, 1 at 1, its first and second derivatives 0 at both ends).</summary>
        public static double Ease(double t)
        {
            if (t <= 0.0) return 0.0;
            if (t >= 1.0) return 1.0;
            return t * t * t * (t * (t * 6.0 - 15.0) + 10.0);
        }

                                                                                                                                                  
        public static float RadiusAt(float fromPx, float age) =>
            age >= GrowSeconds ? CirclePx : (float)(fromPx + (CirclePx - fromPx) * Ease(age / GrowSeconds));

                                                                                                                                                            
        public static float StartPx(int sightPx, float openEdgePx) => Math.Min(Math.Max(sightPx, openEdgePx), CirclePx);

                                                                                                                           
                                                                                                                                           
                                                                                                                        
        public static float OpenEdgePx(OzFowMask m, int cx, int cy, int maxPx)
        {
            double fx = cx / (double)OzFowMask.CellPx, fy = cy / (double)OzFowMask.CellPx, best = maxPx / (double)OzFowMask.CellPx;
            int x0 = Math.Max(0, (int)Math.Floor(fx - best)), x1 = Math.Min(m.W - 1, (int)Math.Floor(fx + best));
            int y0 = Math.Max(0, (int)Math.Floor(fy - best)), y1 = Math.Min(m.H - 1, (int)Math.Floor(fy + best));
            var t = m.Target;
            for (int y = y0; y <= y1; y++)
            {
                double dy = y + 0.5 - fy; if (Math.Abs(dy) >= best) continue;
                int row = y * m.W;
                for (int x = x0; x <= x1; x++)
                {
                    byte v = t[row + x]; if (v == 255) continue;
                    double dx = x + 0.5 - fx, e = Math.Sqrt(dx * dx + dy * dy) + OzFowMask.RampCells * v / 255.0;
                    if (e < best) best = e;
                }
            }
            return (float)(best * OzFowMask.CellPx);
        }

                                                                                                                      
        public void Begin(float frameSeconds)
        {
            round++; Growing = 0;
            dt = frameSeconds > 0f ? Math.Min(frameSeconds, MaxStepSeconds) : 0f;
        }

                                                                                                                                               
                                                                
        public Step See(OzFowMask m, int id, int cx, int cy, int sightPx, bool instant)
        {
            Step s = Step.Idle;
            if (!growths.TryGetValue(id, out var g))
            {
                g = new Growth();
                growths[id] = g;
                if (instant) { g.Edge = g.From = CirclePx; g.Age = GrowSeconds; g.Radius = CirclePx; g.Done = true; AtOnce++; m.StampFractional(cx, cy, CirclePx); s = Step.OpenedAtOnce; }
                else
                {
                    g.Edge = OpenEdgePx(m, cx, cy, CirclePx);
                    g.From = StartPx(sightPx, g.Edge);
                    if (g.From >= CirclePx - 1f) { g.Age = GrowSeconds; g.Radius = CirclePx; g.Done = true; AlreadyOpen++; s = Step.AlreadyOpen; }   // all open (within a px: the soft edge's byte rounding): nothing to grow
                    else { g.Radius = g.From; m.StampFractional(cx, cy, g.Radius); Growing++; Started++; s = Step.Started; }
                }
            }
            else if (!g.Done)
            {
                g.Age += dt;
                g.Radius = RadiusAt(g.From, g.Age);
                m.StampFractional(cx, cy, g.Radius);
                if (g.Age >= GrowSeconds) { g.Done = true; s = Step.Opened; }
                else { Growing++; s = Step.Growing; }
            }
            g.Round = round;
            return s;
        }

        /// <summary>Ends a round: radars not seen in it (lost, a ruin) forget their growth.</summary>
        public void End()
        {
            if (growths.Count == 0) return;
            gone.Clear();
            foreach (var kv in growths) if (kv.Value.Round != round) gone.Add(kv.Key);
            for (int i = 0; i < gone.Count; i++) growths.Remove(gone[i]);
            Forgotten += gone.Count;
        }

        /// <summary>Every growth forgotten: the radars still ours open their circle again, animated (the testing panel's COVER AGAIN).</summary>
        public void Reset() { growths.Clear(); Growing = 0; }

        /// <summary>Checks: the circle radius of a radar now (Zod px), -1 when it has none (not ours, a ruin).</summary>
        public float RadiusOf(int id) => growths.TryGetValue(id, out var g) ? g.Radius : -1f;
        /// <summary>Checks: the seconds a radar's circle has grown, -1 when it has none.</summary>
        public float AgeOf(int id) => growths.TryGetValue(id, out var g) ? g.Age : -1f;
        /// <summary>Checks: the radius the growth began from (Zod px), -1 when none.</summary>
        public float FromOf(int id) => growths.TryGetValue(id, out var g) ? g.From : -1f;
                                                                                                                                              
        public float EdgeOf(int id) => growths.TryGetValue(id, out var g) ? g.Edge : -1f;
        /// <summary>Checks: radars with a circle (growing or open).</summary>
        public int Count => growths.Count;
    }
}

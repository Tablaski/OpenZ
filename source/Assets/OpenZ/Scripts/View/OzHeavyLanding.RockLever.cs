// OpenZ (GPL-3.0) - 1.3, open_fixes_2nov wreck_toss_landing update 1: a landed turret rocks only as far as its length allows, so it never hops out of the ground.
using UnityEngine;

namespace OpenZ
{
                 
                                                                                                                                             
                                                                                                                                               
                                                                                                                                         
                                                                                                                                            
                                                                                                                                            
                                                                                                                                             
                                                                                                                                         
                                                                                                                              
                                                                                        
                  
    public partial class OzHeavyLanding
    {
        public static bool RockByLever = true;
        /// <summary>The most the rock may move the pivot up or down (m), and the band over the lowest point whose points can touch while it rocks (m).</summary>
        public static float RockLift = 0.05f, RockBand = 0.5f;
        /// <summary>The rock's first peak as a share of its amplitude: max of exp(-t / 0.16) x sin(2 pi t / 0.34).</summary>
        const float RockPeak = 0.622f;
        /// <summary>Play check: turret rocks capped by their lever, the last lever (m) and the rock it got (deg).</summary>
        public static int RocksCapped; public static float LastRockLever, LastRockDeg = -1f;

        /// <summary>Begin (a turret, after the fit in its landing pose): the rock it may take, at most `deg`.</summary>
        float TurretRockDeg(float deg)
        {
            if (!RockByLever || !fits || deg <= 0f) return deg;
            int n = Fill(out float minY, out _, out _, out _, out _);
            if (n == 0) return deg;
            var piv = transform.position; float lever = 0f;
            for (int i = 0; i < n; i++)
            {
                var q = wp[i]; if (q.y > minY + RockBand) continue;
                float d = Mathf.Abs((q.x - piv.x) * skidDir.x + (q.z - piv.z) * skidDir.z);
                if (d > lever) lever = d;
            }
            LastRockLever = lever;
            if (lever <= 1e-3f) { LastRockDeg = deg; return deg; }
            float most = Mathf.Asin(Mathf.Clamp01(RockLift / lever)) * Mathf.Rad2Deg / RockPeak;
            if (most < deg) { RocksCapped++; deg = most; }
            LastRockDeg = deg;
            return deg;
        }
    }
}

using UnityEngine;

namespace OpenZ
{
                 
                                                                                                                                         
                                                                                                                                          
                                                                                                                                        
                                                                                                                                              
                                                                                                                             
                            
                                                                                                                                        
                                                                                                                                        
                                               
                                                                                                                                          
                                                                                                                                            
                                                                                                                                           
                                                                                    
                                                                                                                                         
               
                                                                                               
                  
    public static class ShotClearance
    {
        public static bool Enabled = true;
        /// <summary>Air between a drawn shot and the obstacle (m).</summary>
        public const float Margin = 0.4f;
        /// <summary>Highest lift over the straight line (m): a shot never climbs higher than this to clear a bank.</summary>
        public const float MaxLift = 9f;
        const int N = 14;
                                                                                                 
        public static int ArcsRaised, RoundsBent, FlamesArced;
        static readonly float[] gaps = new float[N + 1];

        /// <summary>World height a drawn shot from `muzzle` must clear at p (ground or fort body).</summary>
        public static float Obstacle(Vector3 p, Vector3 muzzle)
        {
            var g = ZGame.I;
            float y = g ? g.GroundY(p.x, p.z) : 0f;
            float f = FortGunView.FortTopAt(p, muzzle);
            return f > y ? f : y;
        }

        /// <summary>Fills gaps[1..N-1] (how far the straight line from -> to runs under the obstacle + margin at s = i / N); returns the
        /// largest gap and its index (0 = clear).</summary>
        static float Gaps(Vector3 from, Vector3 to, float margin, out int worst)
        {
            worst = 0; float best = 0f;
            var d = to - from; float h = Mathf.Sqrt(d.x * d.x + d.z * d.z);
            for (int i = 1; i < N; i++)
            {
                gaps[i] = 0f;
                float s = i / (float)N, along = s * h;
                if (along < 0.5f || h - along < 1.0f) continue;
                var c = from + d * s;
                float gap = Obstacle(c, from) + margin - c.y;
                if (gap <= 0f) continue;
                gaps[i] = gap;
                if (gap > best) { best = gap; worst = i; }
            }
            return best;
        }

        /// <summary>The visual gravity (>= g) of the arc from -> to over T s that clears the ground and the forts; the apex over the straight
        /// line stays under MaxLift. The arc's height over the chord at s is g T^2 s (1 - s) / 2.</summary>
        public static float LiftGravity(Vector3 from, Vector3 to, float T, float g, float margin = Margin)
        {
            if (!Enabled || T <= 0.02f || !ZGame.I) return g;
            var d = to - from; if (d.x * d.x + d.z * d.z < 2.25f) return g;
            if (Gaps(from, to, margin, out _) <= 0.02f) return g;
            float need = g;
            for (int i = 1; i < N; i++)
            {
                if (gaps[i] <= 0f) continue;
                float s = i / (float)N;
                float gs = 2f * gaps[i] / (T * T * s * (1f - s));
                if (gs > need) need = gs;
            }
            float cap = 8f * MaxLift / (T * T);
            if (need <= g + 0.01f) return g;
            ArcsRaised++;
            return Mathf.Min(need, Mathf.Max(g, cap));
        }

        /// <summary>The flame stream's parabola height h (the stream at s rises 4 h s (1 - s) over the straight line) that clears the bank;
        /// 0 = the straight stream is clear.</summary>
        public static float ArcHeight(Vector3 from, Vector3 to, float margin = 0.55f)
        {
            if (!Enabled || !ZGame.I) return 0f;
            var d = to - from; if (d.x * d.x + d.z * d.z < 2.25f) return 0f;
            if (Gaps(from, to, margin, out _) <= 0.02f) return 0f;
            float h = 0f;
            for (int i = 1; i < N; i++)
            {
                if (gaps[i] <= 0f) continue;
                float s = i / (float)N;
                h = Mathf.Max(h, gaps[i] / (4f * s * (1f - s)));
            }
            if (h > 0f) FlamesArced++;
            return Mathf.Min(h, MaxLift * 0.6f);
        }
    }
}

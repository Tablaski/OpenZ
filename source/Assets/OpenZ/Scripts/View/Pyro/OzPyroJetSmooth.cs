using UnityEngine;

namespace OpenZ
{
                 
                                                                                                                                
                                                                                                                                          
                                                                                                                                           
                                                                                                                                   
                              
                            
                                                                                                                                      
                                                                                                                                            
                                                                                                                                                                             
                                                                                                                                            
                                                                                                                                        
                                                                                     
                                                                                                                       
                                                                                                                                            
                                                    
                                                                                                             
                                                                                                                                     
                                                                                                                                              
                                                                                                                                              
                                                                                                                                  
                                                                                                        
               
                                                                                                                                             
                                                                                                                         
                  
    public static class OzPyroJetSmooth
    {
        /// <summary>The switch (default on). False = today's jet, at once.</summary>
        public static bool On = true;
                                                                                                                                                        
                                                                                                                                                   
                                                                                                                                                   
                                      
        public static bool FollowOption = true;
        /// <summary>True when jet sprites are drawn as streaks this frame (On, and the MOTION BLUR option unless FollowOption is false).</summary>
        public static bool StreakNow => On && (!FollowOption || OzFxSmooth.On);

        // ---- the streak (motion blur)
        /// <summary>Shutter = ShutterFrames x the frame time, kept between MinShutter and MaxShutter (s): at 60 fps 1/48 s (0.78 m at the jet's
        /// 37.5 m/s, more than its 0.62 m a frame), at 30 fps 1/36 s (1.04 m of its 1.25 m a frame; the next sprites, 0.13 m apart at birth,
        /// close the rest).</summary>
        public static float ShutterFrames = 1f, MinShutter = 1f / 48f, MaxShutter = 1f / 36f;
        /// <summary>Longest streak in sprite sizes and in metres.</summary>
        public static float StretchMaxSizes = 4f, StretchMaxM = 2f;
                                                                                                                                                  
                                                                                                                                                  
                                                                                                                                                    
                                                           
        public static float TapSpacing = 0.4f;
        public static int MaxTaps = 11;
        /// <summary>Shader: the erosion noise pulled toward its middle by NoiseCalm x (1 - life) (0 = today's ragged edges everywhere), and the
        /// erosion band (today 0.46 wide) widened by EdgeSoft round the same middle: softer edges near the muzzle, ragged billows at the tip.</summary>
        public static float NoiseCalm = 0.35f, EdgeSoft = 0.25f;

        // ---- emission
        /// <summary>Share of today's jet sprites emitted (today 400 a second per jet at 1x). Their light is raised by 1 / JetRate.</summary>
        public static float JetRate = 0.7f;
        /// <summary>The first sprite's start ahead of the muzzle (m, today's 0.05).</summary>
        public static float MuzzleStart = 0.05f;
        /// <summary>Longest gap (s) between two emissions that still counts as one continuous stream (sub-frame placement between them).</summary>
        public static float ContinueGap = 0.1f;

                                                            
                                                                                                                                               
                                                                                                                                           
                                               
        public static int Emitted, JetsLast, StreakedLast, PoolAlive;
        public static float LongestStreakLast, PerJetLast, PeakPerJet;
        static int jetsThis, jetsStepped, streakedThis; static float longestThis;

        static readonly int SmoothId = Shader.PropertyToID("_OzJetSmooth");

                                                                                                                                      
                                                                                                                                 
        public static float Shutter
        {
            get
            {
                float lo = Mathf.Max(0.001f, MinShutter), hi = Mathf.Max(lo, MaxShutter);
                float ft = OzFxSmooth.FrameTimeOverride > 0f ? OzFxSmooth.FrameTimeOverride : Mathf.Clamp(Time.unscaledDeltaTime, 1f / 120f, 1f / 30f);
                return Mathf.Clamp(ShutterFrames * ft, lo, hi);
            }
        }

        /// <summary>The streak length (m) of a jet sprite of this size, velocity and age: the way it flew during the shutter, never more than
        /// it has flown since its birth (the streak TRAILS the sprite: the shader draws it from the sprite back along its travel, so nothing is
        /// drawn behind the muzzle).</summary>
        public static float Streak(Vector3 v, float size, float shutter, float age)
        {
            float l = Mathf.Min(Mathf.Min(v.magnitude * Mathf.Clamp(age, 0f, shutter), Mathf.Max(0f, StretchMaxSizes) * size), Mathf.Max(0f, StretchMaxM));
            streakedThis++; if (l > longestThis) longestThis = l;
            return l;
        }

        /// <summary>OpenZPyroFire.EmitSmooth: one jet emitted n sprites this frame.</summary>
        public static void NoteJet(int n) { jetsThis++; Emitted += n; }

        /// <summary>OpenZPyroFlamePool.Step, first thing: publishes the last frame's counters and hands the shader its numbers.</summary>
        public static void BeginFrame(int alive)
        {
            // the streaks counted by the previous Step belong to the jets that emitted before it (jetsStepped)
            JetsLast = jetsStepped; StreakedLast = streakedThis; LongestStreakLast = longestThis; PoolAlive = alive;
            PerJetLast = jetsStepped > 0 ? streakedThis / (float)jetsStepped : 0f;
            if (PerJetLast > PeakPerJet) PeakPerJet = PerJetLast;
            jetsStepped = jetsThis; jetsThis = 0; streakedThis = 0; longestThis = 0f;
            if (alive > 0) Shader.SetGlobalVector(SmoothId, new Vector4(Mathf.Clamp01(NoiseCalm), Mathf.Max(0f, EdgeSoft), Mathf.Max(0.1f, TapSpacing), Mathf.Clamp(MaxTaps, 1, 16)));
        }
    }
}

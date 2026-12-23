using UnityEngine;

namespace OpenZ
{
                 
                                                                                                                                     
                                                                                                                                         
                                                                                                                                   
                                                                                        
                                                                                                                                      
                                                                                                                                         
                                                                                                               
                  
    public sealed partial class OzShuttleShadow
    {
                                                                                                                             
        public static float JitterHitchK = 1.6f, JitterHitchMinSec = 0.03f;
        float jitterAvgDt = -1f;

        /// <summary>The longest frame (s) that still makes a pair, learnt from `dt` (the frame being counted).</summary>
        float JitterHitchSec(float dt)
        {
            if (!(dt > 0f)) return JitterHitchMinSec;
            if (jitterAvgDt < 0f) jitterAvgDt = Mathf.Min(dt, 1f / 30f);
            float lim = Mathf.Max(JitterHitchMinSec, JitterHitchK * jitterAvgDt);
            jitterAvgDt = Mathf.Lerp(jitterAvgDt, Mathf.Min(dt, 0.25f), dt <= lim ? 0.05f : 0.02f);
            return lim;
        }

        /// <summary>The drawn frame in whole 60 fps frames (s): 1/60 at 60 fps, 2/60 at the 30 fps cap.</summary>
        float JitterFrameSec() => Mathf.Max(1f, Mathf.Round(Mathf.Max(jitterAvgDt, 0f) * 60f)) / 60f;
    }
}

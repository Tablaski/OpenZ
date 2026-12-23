using UnityEngine;

namespace OpenZ
{
                 
                                                                                                                                       
                                                                                                                                      
                                                                                                                                      
                                                                                                                                        
                                                                                                                                        
                                                                                                                           
                  
    public static class OzJetLightSteady
    {
        /// <summary>On: the gentle light while the dust is up. Off: the flame flicker at every height (as before).</summary>
        public static bool On = true;
        /// <summary>While the dust is up: the noise's rate (1/s), the light's base and depth (x its intensity).</summary>
        public static float NearRate = 2.2f, NearBase = 0.95f, NearDepth = 0.10f;
                                                                             
        public static int EasedFrames;

        /// <summary>Light i's flicker factor at the jets' age (s) for a ship whose root is feetM over the ground.</summary>
        public static float Flicker(float age, int i, bool calm, float feetM)
        {
            if (calm) return 1f;
            float live = 0.85f + 0.3f * Mathf.PerlinNoise(age * 7f + i * 3.1f, 0.37f);
            if (!On) return live;
            float k = OzShuttleDownwash.K(feetM);
            if (k <= 0.001f) return live;
            EasedFrames++;
            float near = NearBase + NearDepth * Mathf.PerlinNoise(age * NearRate + i * 3.1f, 0.37f);
            return Mathf.Lerp(live, near, k);
        }
    }
}

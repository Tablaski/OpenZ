using UnityEngine;

namespace OpenZ
{
                 
                                                                                                                                     
                                                                                                                                          
                                                                                                                                          
                                                                                                                                           
                                                                                                                                            
                                      
                                                                                                                                      
                                                                                                                                    
                                                                                                                                                                                                     
                                                                           
                  
    public sealed partial class OzShuttleShadow
    {
        /// <summary>The dark mark's tint x(1 - DarkNightDim x night): 1 = black at full night (the mark is then purely the share of the
        /// ground's light it takes away).</summary>
        public static float DarkNightDim = 1f;

                                                                                                                                                            
        public static Color NightTint(float rk, float night)
        {
            float kd = 1f - Mathf.Clamp01(DarkNightDim) * night, kr = 1f - NightDim * night;
            var d = new Color(Dark.r * kd, Dark.g * kd, Dark.b * kd, 1f); var r = new Color(Red.r * kr, Red.g * kr, Red.b * kr, 1f);
            return Color.Lerp(d, r, rk);
        }
    }
}

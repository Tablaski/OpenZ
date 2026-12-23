using UnityEngine;

namespace OpenZ
{
                 
                                                                                                                                           
                                                                                                                                        
                                                                                                                                     
                                                                                                                                       
                                                                                                                                      
                                                                                                                                    
                                                                                     
                                                                                                                                          
                                                                                                                                        
                                                                                                                   
                  
    public sealed partial class OzShuttleShadow
    {
        /// <summary>The water pass's strength x this at full night (1 = as the ground pass), its most.</summary>
        public static float WaterNightK = 2.2f, WaterNightMax = 0.85f;
                                                                                                                            
        public static float WaterStrengthNow;
        public static int WaterNightFrames;

        /// <summary>The decal's water pass at night (after the renderer's block): the two passes' own blocks, the water's strength raised.</summary>
        void NightWaterPass(float strength)
        {
            float n = Mathf.Clamp01(NightGrade.NightK);
            float sw = Mathf.Max(strength, Mathf.Min(WaterNightMax, strength * (1f + (WaterNightK - 1f) * n)));
            WaterStrengthNow = sw;
            dr.SetPropertyBlock(dmpb, 0);                                                                       // the drawn surface pass: as the renderer's block
            dmpb.SetFloat(StrengthId, sw); dr.SetPropertyBlock(dmpb, 1);                                       // the water pass
            dmpb.SetFloat(StrengthId, strength);
            if (n > 0.01f) WaterNightFrames++;
        }
    }
}

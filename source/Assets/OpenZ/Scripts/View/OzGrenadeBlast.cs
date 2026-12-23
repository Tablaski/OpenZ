using UnityEngine;

namespace OpenZ
{
                 
                                                                                                                            
                                                                                                                             
                                                                                                                           
                                                                                                                       
                                                                                                                                    
                                                                                                                               
                                                                                                                          
                                                                                                                            
                                                                                              
                                                                                                                             
                                                                                                                           
                                                                                                                            
                                                                                                                           
                                                                                                                           
                                                                                                                              
                                                                                                                     
                                                                                                              
                  
    public static class OzGrenadeBlast
    {
        /// <summary>The drawn strength of a grenade whose blast reaches Zod's 30 px. The one number to turn if the blast reads too
        /// big or too small beside a Tough rocket and a light tank shell. At 0.86 the fire of a 36 px grenade is drawn to the
        /// same share of its real radius as before this file (51 %), under it to a SMALLER share (0.83, where it is drawn exactly
        /// as a Tough rocket: 2.24 m of 4.5 m = 50 %): bigger than it was, but no nearer its real size. So with DV104 on there is
        /// no value that is both nearer and no larger than a Tough rocket; going under 0.87 is a choice to make with the
        /// pictures.</summary>
        public const float DrawScaleAt30 = 0.95f;
        public const int ZodRadiusPx = 30;
        /// <summary>The glow layers' radius never reaches OpenZFxCatalog.LegLargeRadius (3.8 m): a grenade stays a small blast.</summary>
        public const float GlowRadiusCap = 3.7f;

        /// <summary>For the checks: grenade blasts drawn by their radius since the start, and the numbers of the last one.</summary>
        public static int Drawn, LastRadiusPx;
        public static float LastStrength, LastGlowRadius;

                                                                                                                                       
                                                                                                                               
                                                                                                                                      
                                                                                                                                  
                                                                                                                                     
                                                                                                                                       
                                                                                                                                 
                                                                                                                            
                                                                                                                                  
                                                                                                                                                
        public static bool Bigger = true;
        /// <summary>1.3 item 32: how much bigger (2.43 m -> 3.16 m). 1 = as 1.2.</summary>
        public const float BiggerK = 1.30f;
        /// <summary>For the checks: the size factor of the last grenade blast drawn by its radius.</summary>
        public static float LastDrawK = 1f;

        public static float StrengthOf(int radiusPx) => DrawScaleAt30 * (radiusPx > 0 ? radiusPx : ZodRadiusPx) / ZodRadiusPx;
        public static float GlowRadiusOf(float strength) => Mathf.Min(4f * strength, GlowRadiusCap);

        /// <summary>The blast table row of a thrown grenade whose blast reaches radiusPx.</summary>
        public static LegacyMatch.BlastSpec For(int radiusPx)
        {
            if (radiusPx < ZodRadiusPx) return LegacyMatch.Grenade;                     // smaller than Zod's grenade (a test tool's 8 px blast): the table row, as before
            var d = LegacyMatch.Grenade;                                                // label, kind, sound bank, gain and pitch stay the grenade's
            d.s = StrengthOf(radiusPx); d.legRadius = GlowRadiusOf(d.s);
            d.drawK = Bigger ? BiggerK : 1f;                                            // 1.3 item 32: the whole blast x 1.30 around its point (view only)
            Drawn++; LastRadiusPx = radiusPx; LastStrength = d.s; LastGlowRadius = d.legRadius; LastDrawK = d.drawK;
            return d;
        }
    }
}

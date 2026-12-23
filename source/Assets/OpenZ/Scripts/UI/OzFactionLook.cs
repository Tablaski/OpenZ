using UnityEngine;

namespace OpenZ
{
                 
                                                                                                                        
                                                                                                                                           
                                                                     
                                                                                                                                            
                                                                                                                                          
                                                                                                                                          
                                                                                                                                       
                                                                                                                                    
                                                                                                                                         
                                                                                                                                        
                                                                                                                                            
                                                                                                                                        
                  
    public static class OzFactionLook
    {
        /// <summary>The poster shader's halo mode (its _Print value).</summary>
        public const float HaloMode = 3f;

        /// <summary>A copy of the poster shader's material set to draw the VS sign's halo (no rim, no effect, no light band).</summary>
        public static void SetHalo(Material m)
        {
            if (!m) return;
            m.SetFloat("_Print", HaloMode);
            m.SetFloat("_RimPx", 0f);
            m.SetFloat("_FxMode", 0f);
            m.SetVector("_Sweep", new Vector4(-1f, 0.1f, 0f, 0f));
        }

        // ---------------------------------------------------------------- the screen's mixes (sRGB colours in and out; a = the halo's alpha)
                                                                                         
        public static Color GammaOver(Color c, float a, Color b) => new Color(b.r + (c.r - b.r) * a, b.g + (c.g - b.g) * a, b.b + (c.b - b.b) * a, 1f);

        /// <summary>As the default UI material drew the halo before (k75a3): blended in linear light.</summary>
        public static Color LinearOver(Color c, float a, Color b)
        {
            Color l = c.linear, k = b.linear;
            return new Color(k.r + (l.r - k.r) * a, k.g + (l.g - k.g) * a, k.b + (l.b - k.b) * a, 1f).gamma;
        }

                                                                                                                                           
                                                                                                                                                            
        public static Color HaloOver(Color c, float a, Color b, Color b0)
        {
            Color m = GammaOver(c, a, b0).linear, k0 = b0.linear, k = b.linear;
            float r = Mathf.Max(0f, m.r - (1f - a) * k0.r) + (1f - a) * k.r;
            float g = Mathf.Max(0f, m.g - (1f - a) * k0.g) + (1f - a) * k.g;
            float bl = Mathf.Max(0f, m.b - (1f - a) * k0.b) + (1f - a) * k.b;
            return new Color(r, g, bl, 1f).gamma;
        }
    }
}

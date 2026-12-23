                                                                                                                                               
                                                                                                                                             
                                                                                                                                              
                                                                                                                                
                                                                                                                                                
                                                                                          
                                                                                                                                         
                                                                                                                                           
                                                                                 
                                                                                                                           
                                                                                                                                         
                                                                                                                                     
                                                                                                     
using UnityEngine;

namespace OpenZ
{
    public static class OzSnowMarks
    {
                                                                                                                                      
                                                                                                                         
                                                                                                                                               
                                                                                                                                                   
        public static bool CrateAmber = true, FlagRingDeep = false, FlagLampLow = false;

        public static readonly Color CrateColor = new Color(1.0f, 0.55f, 0.10f, 1f);
        public const float CrateAlphaLo = 0.45f, CrateAlphaHi = 0.70f;
        public const float RingValueK = 0.8f, RingSatK = 1.3f, RingGainK = 1.0f / 1.2f;
        public static readonly Color NeutralTintSnow = new Color(0.72f, 0.80f, 0.92f, 1f);
        public const float LampGainSnow = 3f;

        static ZGame cachedFor; static bool cachedSnow;
        /// <summary>The running level is of the snow biome (cached per level).</summary>
        public static bool Snow
        {
            get
            {
                var g = ZGame.I; if (!g || g.World == null) return false;
                if (g != cachedFor) { cachedFor = g; cachedSnow = OzFogBiomeLooks.BiomeOf(g.level, g.World.Map != null ? g.World.Map.planet : null) == OzFogBiomeLooks.Arctic; }
                return cachedSnow;
            }
        }

        /// <summary>PickupGlow asks this first: true = draw the snow ring (CrateRing) instead of today's HDR amber.</summary>
        public static bool Crate => CrateAmber && Snow;
        /// <summary>The snow crate ring: no HDR, deeper amber, alpha 45..70 % with the same pulse k (0..1) and the crate's fade.</summary>
        public static Color CrateRing(float k, float fade) => new Color(CrateColor.r, CrateColor.g, CrateColor.b, (CrateAlphaLo + (CrateAlphaHi - CrateAlphaLo) * k) * Mathf.Clamp01(fade));

        /// <summary>FlagView.Looks.RingColor: the enemy day ring's colour, darker and more saturated on snow (switch on), else unchanged.</summary>
        public static Color Ring(Color c)
        {
            if (!FlagRingDeep || !Snow) return c;
            Color.RGBToHSV(c, out float h, out float s, out float v);
            var o = Color.HSVToRGB(h, Mathf.Clamp01(s * RingSatK), v * RingValueK) * RingGainK; o.a = c.a;
            return o;
        }

        /// <summary>OzNeutralFlagWaves: the neutral wave's tint, cool grey-blue on snow (switch on), else unchanged.</summary>
        public static Color NeutralTint(Color c) => FlagRingDeep && Snow ? NeutralTintSnow : c;

        /// <summary>FlagView.Looks: the lamp's HDR gain, 3 on snow (switch on), else unchanged.</summary>
        public static float Lamp(float gain) => FlagLampLow && Snow ? Mathf.Min(gain, LampGainSnow) : gain;
    }
}

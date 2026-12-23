                                                                                                                                         
                                                                                                                                         
                                                                                                                                          
                                                                                                                                            
                                                                                                                            
using UnityEngine;

namespace OpenZ
{
    public static class OzArcticAir
    {
        public static Color HazeDay = new Color(0.84f, 0.90f, 0.98f), HazeGolden = new Color(1.0f, 0.80f, 0.74f), HazeNight = new Color(0.30f, 0.38f, 0.56f), HazeStorm = new Color(0.88f, 0.93f, 0.99f);   // kit l10_u4 round 3: blue-white (was 0.84 0.88 0.91, a grey wash)
        public static float DensityDay = 0.0009f, DensityGolden = 0.0013f, DensityNight = 0.0007f, DensityStorm = 0.0065f;   // kit l10_u4 round 3: storm 0.0065 (was 0.012)
        public static float Falloff = 22f, StormFalloff = 34f, NoiseScale = 0.025f, NoiseAmount = 0.7f;
        public static float SunScatter = 0.9f, SunScatterGolden = 1.9f, SunG = 0.4f, SunGGolden = 0.68f;
        /// <summary>The snow mist on the ground: density by day / in the storm, its depth (m).</summary>
        public static float MistDay = 0.02f, MistStorm = 0.07f /* kit l10_u4 round 3: was 0.09 */, MistHeight = 1.8f;
        public static float LampShare = 0.6f;
                                                                                                                                              
                                                                                                              
        public static float FogDrift = 1.6f;
        /// <summary>In the storm the haze may hide up to 40 % of what is behind it (Atmosphere's readability cap, 22 % otherwise): a robot at
        /// the far side of the screen is still seen (TECHNIQUES 1).</summary>
        public static float MinTStorm = 0.74f;   // kit l10_u4 round 3: hides at most 26 % (was 0.6 = 40 %: the units vanished)

        /// <summary>Level 10 with the switch on: Atmosphere takes this air.</summary>
        public static bool Live => OzL10Weather.On && OzWinter.Here;

        static readonly int IdColor = Shader.PropertyToID("_FogColor"), IdDensity = Shader.PropertyToID("_FogDensity"),
            IdFalloff = Shader.PropertyToID("_FogHeightFalloff"), IdNoiseScale = Shader.PropertyToID("_FogNoiseScale"),
            IdNoiseAmount = Shader.PropertyToID("_FogNoiseAmount"), IdWind = Shader.PropertyToID("_FogWind"),
            IdSun = Shader.PropertyToID("_FogSunScatter"), IdG = Shader.PropertyToID("_FogG"), IdLow = Shader.PropertyToID("_LowFogDensity"),
            IdLowH = Shader.PropertyToID("_LowFogHeight"), IdLowW = Shader.PropertyToID("_LowFogWaterBoost"),
            IdLowMode = Shader.PropertyToID("_LowFogMode"), IdShimmer = Shader.PropertyToID("_ShimmerAmount"), IdShift = Shader.PropertyToID("_OZFogShift"),
            IdMinT = Shader.PropertyToID("_MinTransmittance");

        /// <summary>One frame of the air; returns how much the lamps tint the fog.</summary>
        public static float Apply(float t, float night, float golden, float blue)
        {
                                                                                                                                               
            // gust (OzL10Weather.W: 0.85 -> 1.00 for about 3 s at every gust), so the storm's haze and ground mist pulsed, a white veil that
            // shows only over dark rock (measured on the east basalt: 77 -> 89 at a gust, the snow round it 1 %). WCalm = the storm
            // without the gust (OzL10Weather.CalmLight; off = W as before).
            float w = OzL10Weather.WCalm;
            Color haze = Color.Lerp(Color.Lerp(HazeDay, HazeGolden, Mathf.Max(golden, blue * 0.5f)), HazeNight, night);
            haze = Color.Lerp(haze, HazeStorm * Mathf.Lerp(1f, 0.38f, night), w);
            Shader.SetGlobalColor(IdColor, haze);
            Shader.SetGlobalFloat(IdDensity, Mathf.Lerp(Mathf.Lerp(Mathf.Lerp(DensityDay, DensityGolden, golden), DensityNight, night), DensityStorm, w));
            Shader.SetGlobalFloat(IdFalloff, Mathf.Lerp(Falloff, StormFalloff, w));
            Shader.SetGlobalFloat(IdNoiseScale, NoiseScale); Shader.SetGlobalFloat(IdNoiseAmount, NoiseAmount);
            // The fog pass moves its noise by wind x TIME (Shaders\AtmosphereFullscreen.shader Density: _FogWind.xyz * _Time.y), so a wind
            // that changes speed does not speed the haze up, it THROWS the whole pattern: 1 m/s more, five minutes into a match, is 300 m
            // of jump. The wind speed followed the gust and the storm's rise and fall, so in every storm the haze patches (noise share 0.7)
            // raced and jumped over the map: seen as white flickering where the ground is dark, the centre's rock blocks. CalmLight: ONE
            // steady drift (FogDrift m/s along the wind) at all times; the storm shows in the flakes, the wisps and the haze's thickness.
            Vector2 wd = OzL10Weather.CalmLight ? OzL10Weather.WindDir * FogDrift : OzL10Weather.WindDir * (OzL10Weather.WindSpeed * 0.6f);
            Shader.SetGlobalVector(IdWind, new Vector4(wd.x, 0f, wd.y, 0f));
            Shader.SetGlobalFloat(IdSun, Mathf.Lerp(SunScatter, SunScatterGolden, golden) * (1f - 0.6f * w));
            Shader.SetGlobalFloat(IdG, Mathf.Lerp(SunG, SunGGolden, golden));
            Shader.SetGlobalFloat(IdLow, Mathf.Lerp(MistDay, MistStorm, w) * (1f - 0.5f * night)); Shader.SetGlobalFloat(IdLowH, MistHeight + 1.5f * w);
            Shader.SetGlobalFloat(IdLowW, 1.2f); Shader.SetGlobalFloat(IdLowMode, 0f);
            Shader.SetGlobalFloat(IdShimmer, 0f);
            Shader.SetGlobalVector(IdShift, Vector4.zero);
            if (w > 0f) Shader.SetGlobalFloat(IdMinT, Mathf.Lerp(Shader.GetGlobalFloat(IdMinT), MinTStorm, w));
            return night * LampShare;
        }
    }
}

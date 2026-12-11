// OpenZ (GPL-3.0)
// Job 14), his picture is CLEAR DAYLIGHT. The clear-weather suspects of prep_polish\white_blink\README.md: the grenade crate's HDR glow ring
// (PickupGlow.cs, amber 2.2 / 1.45 / 0.45 burns out to a white pulsing ring on snow), the flag rings (enemy day ring in the team disc colour,
// the neutral flag wave tinted near-white 1 / 0.95 / 0.82) and the flag lamp (HDR gain 7, clips to white in the bloom on snow).
// Three SEPARATE static switches (fixer 29 Nov: CrateAmber now DEFAULT TRUE after the baseline exe's night frames; the other two DEFAULT FALSE,
// staged OFF: one proof exe names the cause with the look file blink_centre.txt and shows
// the cure by flipping one switch; the lead turns on only the one that cured it). Off = today's look exactly (every hook asks its switch
// first and then returns the old value unchanged). Only on levels of the snow biome (OzFogBiomeLooks.BiomeOf(level, planet) == Arctic, the
// test of kit snow16_caps); every other level is untouched with the switches on.
//   CrateAmber    PickupGlow: no HDR, a deeper amber-orange 1.0 / 0.55 / 0.10 at 45 to 70 % (same 2.6 s pulse, same size).
//   FlagRingDeep  FlagView.Looks RingColor: the team disc colour darker (value x 0.8) and more saturated (x 1.3), and x 1.0 / 1.2 so the
//                 ring's shader gain 1.2 acts as 1.0; OzNeutralFlagWaves: the neutral wave tinted cool grey-blue 0.72 / 0.80 / 0.92.
//   FlagLampLow   FlagView.Looks: the flag lamp's HDR gain 7 -> 3 on snow (the halo gain unchanged).
using UnityEngine;

namespace OpenZ
{
    public static class OzSnowMarks
    {
        /// <summary>Kit snow16_marks switches (false = today's look exactly). Live: the crate ring and the lamp every frame, the flag
        /// ring when a ring's colour is next written (a capture or a fade), the neutral wave tint when the level starts.
        /// Fixer 29 Nov: CrateAmber DEFAULT TRUE (the baseline proof exe showed the crate ring at 45,51 burning WHITE and pulsing on the night
        /// snow, period 1.61 s, range 214, unchanged with the flag lamp at 0: batch_1_6\BASELINE_RESULTS.md G9); the other two stay off.</summary>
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
        public static bool Crate => CrateAmber && OzWinter.View(ZGame.I);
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

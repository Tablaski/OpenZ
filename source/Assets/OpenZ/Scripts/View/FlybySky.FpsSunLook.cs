                                                                                                                                               
                                                                                                                                              
                                                                                                                                             
                                                                                                                                             
                                                                                                                                          
                                                                                                                                               
                                                                                                                                             
                                                                                                                                              
                              
using UnityEngine;

namespace OpenZ
{
    public sealed partial class FlybySky
    {
        /// <summary>The view's sun look of a level: dome gain, tight glow gain, wide glow share, disc radius (deg), glow tint (linear).</summary>
        public struct FpsLook { public float sky, glow, wide, discDeg; public Color tint; }
        /// <summary>Every level but those below: fps_view_sky's look unchanged.</summary>
        public static FpsLook FpsPlainLook => new FpsLook { sky = 1f, glow = 1f, wide = 1f, discDeg = DiscRadiusDeg, tint = Color.white };
        /// <summary>L02 (the desert by day: a pale sky).</summary>
        public static FpsLook FpsL02Look = new FpsLook { sky = 0.82f, glow = 0.55f, wide = 0.25f, discDeg = 1.45f, tint = new Color(1f, 0.84f, 0.62f) };

        /// <summary>The look the view uses on a level (L07 and L16 show the desert painting too, but their days were not measured: plain).</summary>
        public static FpsLook FpsLookOf(string level) => OzDesert.Is(level) ? FpsL02Look : FpsPlainLook;

        /// <summary>Drive in FpsMode: the glow colour (x the tight gain and the tint) and the wide glow's share.</summary>
        static Vector4 FpsGlowVector(Color sunLin, string level)
        {
            var k = FpsLookOf(level); float g = GlowGain * k.glow;
            return new Vector4(sunLin.r * g * k.tint.r, sunLin.g * g * k.tint.g, sunLin.b * g * k.tint.b, GlowWide * k.wide);
        }

        /// <summary>Drive in FpsMode: the glow and disc shape (the disc radius of the level's look).</summary>
        static Vector4 FpsShapeVector(string level)
        {
            float d = FpsLookOf(level).discDeg;
            return new Vector4(GlowTightExp, GlowWideExp, Mathf.Cos(d * Mathf.Deg2Rad), Mathf.Cos((d + DiscEdgeDeg) * Mathf.Deg2Rad));
        }

        /// <summary>Drive in FpsMode: the dome's grading gains x the level's sky gain (the shader: pano x lerp(1, gain, _Away); by day _Away is 1).</summary>
        static void FpsSkyGain(Material m, string level)
        {
            float s = FpsLookOf(level).sky; if (Mathf.Abs(s - 1f) < 1e-4f || !m) return;
            var h = m.GetVector(IdGainH); var z = m.GetVector(IdGainZ);
            m.SetVector(IdGainH, new Vector4(h.x * s, h.y * s, h.z * s, h.w)); m.SetVector(IdGainZ, new Vector4(z.x * s, z.y * s, z.z * s, z.w));
            FpsSkyGained++;
        }
        /// <summary>Check: frames the view's dome gain was applied; the disc radius the view draws now (deg).</summary>
        public static int FpsSkyGained { get; private set; }
        public static float FpsDiscDegNow => FpsLookOf(ZGame.I ? ZGame.I.level : null).discDeg;
    }
}

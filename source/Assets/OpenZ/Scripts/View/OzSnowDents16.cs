

// OpenZ (GPL-3.0) - version 1.6, level 10 "The Wall" (winter), kit snow16_plates (30 Nov 2026). View only: no rule reads this file.
// CAUSE (read in the code, see the kit's README): every blast on level 10's snow left TWO perfectly round marks, the same picture each time:
//  1. OzL10Dents (OzL10LifeR3.cs), drawn 55-70 s: an opaque snow-white disc whose normal map is "a bowl with a raised lit rim"; a new disc
//     that overlapped a living one was not drawn, so a volley packed the discs side by side like plates on a table;
//  2. the trail picture's Dent stamp (OzL10Life.DentStamp, OzL10Trails.Dent), for the whole match: a round bowl 0.30 m deep with a thrown
//     rim ring.
// THE CURE (switch Natural; false = both marks exactly as before, so old and new can be compared in one run):
//  1. the trail picture gets one of four stamps made here: a shallow hollow (about 0.10 to 0.16 m) with a wavy, lopsided outline, soft
//     sides, a lumpy floor, no rim ring, a few thrown clods beside it; OzL10Trails.DentNatural turns it, stretches it and sizes it at random
//     per blast, and neighbours merge in the picture (min blend) into one patch of churned snow;
//  2. the 55-70 s mark is no disc any more: a soft, ragged patch that only DARKENS the snow under it a little (multiply blend, shader
//     Hidden/OpenZ/L10SnowMark), like freshly thrown snow in its own shade. It cannot be brighter than the ground, so it has no lit rim by
//     day and no glow at night; marks may overlap and merge (only a blast right on top of a living mark adds none).
using UnityEngine;

namespace OpenZ
{
    public static class OzSnowDents16
    {
        /// <summary>The one switch of kit snow16_plates. true = natural disturbed snow; false = the round bowl with its rim and the lit disc.</summary>
        public static bool Natural = true;
        public const int Variants = 4;
        /// <summary>Knobs (change, then call Rebuild()): the hollow's depth (m; each variant 0.75 to 1.25 of it), the clods' height (m), how
        /// ragged the outline is (0 = round), the dark of the 55-70 s mark (0 = none, 1 = MarkTint at its middle), the share of its reach that is
        /// fully dark (MarkCore) and its colour (multiplies the snow under it). Editor look 30 Nov (noon, HIGH): 0.13 m and tint 0.80 0.85 0.94
        /// were not visible on the bright snow; second look: reach 0.62 with tongues 0.30 read as small blue stars 2 m apart, so MarkReach 0.85 (the patch
        /// as wide as the old disc, neighbours touch and merge), MarkRays 0.12 (short tongues) and a greyer tint.</summary>
        public static float Depth = 0.18f, Clod = 0.035f, Outline = 1f, MarkDark = 1f, MarkCore = 0.45f, MarkReach = 0.85f, MarkRays = 0.12f;
        public static Color MarkTint = new Color(0.70f, 0.76f, 0.85f, 1f);
        /// <summary>Per blast, at random: the size (share either way), the stretch along / across (share either way).</summary>
        public static float SizeJitter = 0.22f, Stretch = 0.20f;
        /// <summary>Two marks nearer than this share of the sum of their radii: the new one is not added (0.95 was the old rule that packed the plates).</summary>
        public static float MergeNear = 0.30f;
        public const string MarkMatRes = "OpenZ/FX/Winter/Trails/M_L10SnowMark";
        public static int StampsBuilt, MarksAdded;

        static readonly Texture2D[] sh = new Texture2D[Variants], sp = new Texture2D[Variants], mk = new Texture2D[Variants];
        static Material markMat; static bool markTried;

        static float Hash(int x, int y, int s)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263) + (uint)s * 1274126177u;
                h = (h ^ (h >> 13)) * 1274126177u; h ^= h >> 16;
                return (h & 0xFFFFFFu) / 16777215f;
            }
        }
        /// <summary>0 below a, 1 above b, eased between (Mathf.SmoothStep is a lerp, not this: the first editor look drew the marks at 5 % for it).</summary>
        static float SS(float a, float b, float x) { float t = Mathf.Clamp01((x - a) / (b - a)); return t * t * (3f - 2f * t); }
        /// <summary>Smooth value noise, 0..1.</summary>
        static float VN(float x, float y, int s)
        {
            int xi = Mathf.FloorToInt(x), yi = Mathf.FloorToInt(y); float fx = x - xi, fy = y - yi;
            fx = fx * fx * (3f - 2f * fx); fy = fy * fy * (3f - 2f * fy);
            return Mathf.Lerp(Mathf.Lerp(Hash(xi, yi, s), Hash(xi + 1, yi, s), fx), Mathf.Lerp(Hash(xi, yi + 1, s), Hash(xi + 1, yi + 1, s), fx), fy);
        }
        /// <summary>The outline: how far the mark reaches toward this heading (three lobes of random phase and a slow noise), about 0.5 to 1.2.</summary>
        static float Reach(float ang, float x, float y, int seed)
        {
            float p2 = Hash(1, 0, seed) * 6.2832f, p3 = Hash(2, 0, seed) * 6.2832f, p5 = Hash(3, 0, seed) * 6.2832f;
            float lobes = 0.17f * Mathf.Sin(2f * ang + p2) + 0.12f * Mathf.Sin(3f * ang + p3) + 0.07f * Mathf.Sin(5f * ang + p5);
            return Mathf.Max(0.3f, 0.80f * (1f + Outline * lobes) + Outline * 0.28f * (VN(x * 1.7f + 3f, y * 1.7f + 8f, seed + 1) - 0.5f));
        }

        /// <summary>The trail picture's stamp of variant v (height: s = 0.5 + h / 0.8, the trail picture's code; packed: 1 = pressed hard).
        /// The stamp spans 1.25 radii each side, like OzL10Life.DentStamp.</summary>
        public static Texture2D Stamp(int v, bool packed)
        {
            v = ((v % Variants) + Variants) % Variants;
            if (!sh[v] || !sp[v]) Build(v);
            return packed ? sp[v] : sh[v];
        }

        static void Build(int v)
        {
            const int N = 128; int seed = 7001 + v * 131;
            var th = new Texture2D(N, N, TextureFormat.RGBA32, false, true) { name = "L10_DentNat" + v + "_h", wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave };
            var tp = new Texture2D(N, N, TextureFormat.RGBA32, false, true) { name = "L10_DentNat" + v + "_packed", wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave };
            var ch = new Color32[N * N]; var cp = new Color32[N * N];
            float depth = Depth * (0.75f + 0.5f * Hash(4, 0, seed));
            int nc = 3 + Mathf.Min(2, (int)(Hash(5, 0, seed) * 3f));                                       // 3 to 5 thrown clods, each a long low lump (no dots, no ring)
            var cx = new float[8]; var cy = new float[8]; var cs = new float[8]; var chh = new float[8]; var cc = new float[8]; var sn = new float[8];
            for (int k = 0; k < nc; k++)
            {
                float a = Hash(10 + k, 1, seed) * 6.2832f, ca = Mathf.Cos(a), sa = Mathf.Sin(a);
                float rr = Mathf.Min(1.05f, (0.72f + 0.42f * Hash(10 + k, 2, seed)) * Reach(a, ca, sa, seed));
                cx[k] = ca * rr; cy[k] = sa * rr; cs[k] = 0.05f + 0.06f * Hash(10 + k, 3, seed); chh[k] = Clod * (0.4f + 0.6f * Hash(10 + k, 4, seed));
                float ct = Hash(10 + k, 5, seed) * 3.1416f; cc[k] = Mathf.Cos(ct); sn[k] = Mathf.Sin(ct);
            }
            for (int j = 0; j < N; j++)
                for (int i = 0; i < N; i++)
                {
                    float x = (i + 0.5f) / N * 2.5f - 1.25f, y = (j + 0.5f) / N * 2.5f - 1.25f;
                    float r0 = Mathf.Sqrt(x * x + y * y), ang = Mathf.Atan2(y, x);
                    float r = r0 / Reach(ang, x, y, seed);
                    float f = Mathf.Clamp01(1f - r), fs = f * f * (3f - 2f * f);                          // soft sides, no flat floor, no wall
                    float lump = 0.75f + 0.5f * VN(x * 3.3f + 11f, y * 3.3f + 5f, seed);
                    float h = -depth * fs * lump;
                    for (int k = 0; k < nc; k++)
                    {
                        float dx = x - cx[k], dy = y - cy[k], da = (dx * cc[k] + dy * sn[k]) / (cs[k] * 1.9f), db = (dy * cc[k] - dx * sn[k]) / (cs[k] * 0.8f);
                        h += chh[k] * Mathf.Exp(-(da * da + db * db));
                    }
                    float edge = Mathf.Clamp01((1.25f - r0) / 0.15f);
                    float s = 0.5f + h * edge / 0.8f;
                    byte b = (byte)Mathf.Clamp(Mathf.RoundToInt(s * 255f), 0, 255);
                    ch[j * N + i] = new Color32(b, b, b, 255);
                    byte pk = (byte)Mathf.Clamp(Mathf.RoundToInt(0.45f * fs * lump * edge * 255f), 0, 255);
                    cp[j * N + i] = new Color32(pk, pk, pk, 255);
                }
            th.SetPixels32(ch); th.Apply(false, false); tp.SetPixels32(cp); tp.Apply(false, false);
            if (sh[v]) Object.Destroy(sh[v]); if (sp[v]) Object.Destroy(sp[v]);
            sh[v] = th; sp[v] = tp; StampsBuilt++;
        }

        /// <summary>The 55-70 s mark of variant v: only its alpha counts (0 = the snow untouched, 1 = the snow x MarkTint). A ragged patch with
        /// a few short tongues of thrown snow, soft everywhere, nothing at the quad's edge.</summary>
        public static Texture2D Mark(int v)
        {
            v = ((v % Variants) + Variants) % Variants;
            if (mk[v]) return mk[v];
            const int N = 128; int seed = 9103 + v * 177;
            var t = new Texture2D(N, N, TextureFormat.RGBA32, true, true) { name = "L10_SnowMark" + v, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, hideFlags = HideFlags.DontSave };
            var px = new Color32[N * N];
            for (int j = 0; j < N; j++)
                for (int i = 0; i < N; i++)
                {
                    float x = (i + 0.5f) / N * 2f - 1f, y = (j + 0.5f) / N * 2f - 1f;
                    float rho = Mathf.Sqrt(x * x + y * y), ang = Mathf.Atan2(y, x);
                    float ray = VN(Mathf.Cos(ang) * 2.3f + 20f, Mathf.Sin(ang) * 2.3f + 20f, seed + 2);  // tongues: a noise read round a circle
                    float reach = Mathf.Min(0.92f, MarkReach * Reach(ang, x * 1.25f, y * 1.25f, seed) + MarkRays * SS(0.5f, 0.9f, ray));
                    float a = 1f - SS(MarkCore * reach, reach, rho);
                    a *= 0.62f + 0.38f * VN(x * 5.1f + 2f, y * 5.1f + 9f, seed + 3);                      // blotchy, not a flat tone
                    a *= 1f - SS(0.86f, 0.98f, rho);
                    byte b = (byte)Mathf.Clamp(Mathf.RoundToInt(a * 255f), 0, 255);
                    px[j * N + i] = new Color32(255, 255, 255, b);
                }
            t.SetPixels32(px); t.Apply(true, false);
            mk[v] = t;
            return t;
        }

        /// <summary>The mark's material (multiply blend; kept in builds by the material file in Resources). null = the shader is missing:
        /// OzL10Dents then draws no 55-70 s mark on the natural path (the hollow in the trail picture stays).</summary>
        public static Material MarkMaterial()
        {
            if (markMat || markTried) return markMat;
            markTried = true;
            var src = Resources.Load<Material>(MarkMatRes);
            var s = src && src.shader ? src.shader : Shader.Find("Hidden/OpenZ/L10SnowMark");
            if (!s) { Debug.LogWarning("[OpenZ] L10 snow marks (kit snow16_plates): shader Hidden/OpenZ/L10SnowMark missing: no 55-70 s mark"); return null; }
            markMat = new Material(s) { hideFlags = HideFlags.DontSave, name = "L10_SnowMark", renderQueue = 2985 };
            return markMat;
        }

        /// <summary>After a knob change in Play: the pictures are made again on their next use; OzL10Trails takes the new stamps at once.</summary>
        public static void Rebuild()
        {
            for (int v = 0; v < Variants; v++)
            {
                if (sh[v]) Object.Destroy(sh[v]); if (sp[v]) Object.Destroy(sp[v]); if (mk[v]) Object.Destroy(mk[v]);
                sh[v] = sp[v] = mk[v] = null;
            }
            if (OzL10Trails.I) OzL10Trails.I.ReloadNaturalDents();
        }

        public static string Status() => $"[snow16_plates] natural {(Natural ? "ON" : "off")}, stamps built {StampsBuilt}, marks added {MarksAdded}, mark shader {(markMat ? "ok" : markTried ? "MISSING" : "not asked yet")}";
    }
}

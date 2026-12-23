                                                                                                                                       
                                                                                                                                 
                                                                                                                                                 
                                                                                                                                                 
                           
                                                                                  
                                                                                                                                         
                                                                                                                                             
                                                                                                 
                                                                                              
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace OpenZ
{
    public sealed partial class OzColdSwimView
    {
        /// <summary>How many different chunks (a frozen squad is not six copies: chunk by the robot's id, plus its own size and turn).</summary>
        public const int BlockVariations = 6;
        const string IceRes = "OpenZ/FX/Winter/Ice/";

        static Mesh[] chunkMeshes, slushMeshes;
        static Mesh bubbleMesh;
        static Shader blockShader;
        static Material blockMat;
        static Texture2D texEdge, texClarity, texCrack, texFrost;
        /// <summary>How many of the four ice pictures were found (4 = all; a missing one reads as its shader default).</summary>
        public static int TexturesFound;
        static bool blockShaderMissingLogged, blockAssetsTried;

        static readonly int FadeId = Shader.PropertyToID("_Fade"), SeedId = Shader.PropertyToID("_Seed"), ModeId = Shader.PropertyToID("_Mode"),
            BubTId = Shader.PropertyToID("_BubT"), BubDepthId = Shader.PropertyToID("_BubDepth"), FogDepthId = Shader.PropertyToID("_FogDepth"),
            AbsorbId = Shader.PropertyToID("_Absorb"), ClearAId = Shader.PropertyToID("_ClearA"), RimFromId = Shader.PropertyToID("_RimFrom"), RimToId = Shader.PropertyToID("_RimTo");

        /// <summary>Fix round after exe 17 (the robot inside read as a white lump): how strongly the ice tints what is seen through it (0..1: the
        /// robot's red dimmed and blue-shifted, the water behind darker), the opacity of the clear ice facing you (was 0.40), where the top's
        /// clear middle ends and where its frosted rim is full (block units: 0.5 = the outline). Set live each draw (the look hook's `set`).</summary>
        public static float IceAbsorb = 0.85f, IceClearA = 0.16f, IceRimFrom = 0.24f, IceRimTo = 0.46f;

        static void EnsureBlockAssets()
        {
            if (chunkMeshes == null || chunkMeshes[0] == null)
            {
                chunkMeshes = new Mesh[BlockVariations];
                for (int i = 0; i < BlockVariations; i++) chunkMeshes[i] = MakeChunk(i);
            }
            if (slushMeshes == null || slushMeshes[0] == null) { slushMeshes = new Mesh[3]; for (int i = 0; i < 3; i++) slushMeshes[i] = MakeSlush(i); }
            if (!bubbleMesh) bubbleMesh = MakeBubbles();
            // check round: the shader and the pictures are looked up ONCE per game run (this runs every frame on level 10: a missing shader or
            // picture was searched by Resources.Load / Shader.Find every frame)
            if (blockAssetsTried) return;
            blockAssetsTried = true;
            if (!blockShader)
            {
                blockShader = Resources.Load<Shader>(IceRes + "OzColdIceBlock"); if (!blockShader) blockShader = Shader.Find("OpenZ/ColdIceBlock");
                if ((!blockShader || !blockShader.isSupported) && !blockShaderMissingLogged)
                { blockShaderMissingLogged = true; Debug.LogWarning("[OpenZ] cold ice block: shader OpenZ/ColdIceBlock missing or not supported, the old block is drawn"); }
                if (blockShader && !blockShader.isSupported) blockShader = null;
            }
            if (!texEdge) texEdge = Resources.Load<Texture2D>(IceRes + "T_Ice_EdgeFace");
            if (!texClarity) texClarity = Resources.Load<Texture2D>(IceRes + "T_Ice_Clarity");
            if (!texCrack) texCrack = Resources.Load<Texture2D>(IceRes + "T_IceCracks_Fine");
            if (!texFrost) texFrost = Resources.Load<Texture2D>(IceRes + "T_Ice_FrostNoise");
            if (!blockMat && blockShader)
            {
                blockMat = new Material(blockShader) { name = "OzColdIceBlock", hideFlags = HideFlags.DontSave };
                TexturesFound = 0;
                if (texEdge) { blockMat.SetTexture("_EdgeTex", texEdge); TexturesFound++; }
                if (texClarity) { blockMat.SetTexture("_ClarityTex", texClarity); TexturesFound++; }
                if (texCrack) { blockMat.SetTexture("_CrackTex", texCrack); TexturesFound++; }
                if (texFrost) { blockMat.SetTexture("_FrostTex", texFrost); TexturesFound++; }
                blockMat.SetFloat(FogDepthId, FogDepth);
            }
        }

        void DrawBlock(Mesh mesh, Matrix4x4 m, float waterY, float fade, uint seed, float mode, float bubT, float bubDepth)
        {
            if (fade <= 0.002f || !mesh) return;
            mpb.Clear();
            mpb.SetFloat(WaterYId, waterY); mpb.SetFloat(FadeId, Mathf.Clamp01(fade)); mpb.SetFloat(SeedId, (seed & 1023u) * 0.00713f);
            mpb.SetFloat(ModeId, mode); mpb.SetFloat(BubTId, bubT); mpb.SetFloat(BubDepthId, bubDepth);
            mpb.SetFloat(AbsorbId, IceAbsorb); mpb.SetFloat(ClearAId, IceClearA); mpb.SetFloat(RimFromId, IceRimFrom); mpb.SetFloat(RimToId, IceRimTo);
            var rp = new RenderParams(blockMat) { matProps = mpb, shadowCastingMode = ShadowCastingMode.Off, receiveShadows = true, layer = 0 };
            Graphics.RenderMesh(rp, mesh, 0, m);
        }

        // ------------------------------------------------------------------------------------------------ mesh building (once)
        sealed class MeshBuild
        {
            public readonly List<Vector3> v = new List<Vector3>(), n = new List<Vector3>();
            public readonly List<Vector2> uv0 = new List<Vector2>(), uv1 = new List<Vector2>();
            public readonly List<int> t = new List<int>();

            /// <summary>One flat-shaded triangle, turned so its face points along `outward`.</summary>
            public void Tri(Vector3 a, Vector3 b, Vector3 c, Vector2 ua, Vector2 ub, Vector2 uc, Vector3 outward, float bevel, float top)
            {
                var nn = Vector3.Cross(b - a, c - a);
                if (nn.sqrMagnitude < 1e-12f) return;
                if (Vector3.Dot(nn, outward) < 0f) { var tv = b; b = c; c = tv; var tu = ub; ub = uc; uc = tu; nn = -nn; }
                nn.Normalize();
                var fl = new Vector2(bevel, top);
                t.Add(v.Count); v.Add(a); n.Add(nn); uv0.Add(ua); uv1.Add(fl);
                t.Add(v.Count); v.Add(b); n.Add(nn); uv0.Add(ub); uv1.Add(fl);
                t.Add(v.Count); v.Add(c); n.Add(nn); uv0.Add(uc); uv1.Add(fl);
            }

            public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector2 ua, Vector2 ub, Vector2 uc, Vector2 ud, Vector3 outward, float bevel, float top)
            {
                Tri(a, b, c, ua, ub, uc, outward, bevel, top);
                Tri(a, c, d, ua, uc, ud, outward, bevel, top);
            }

            public Mesh Done(string name)
            {
                var m = new Mesh { name = name, hideFlags = HideFlags.DontSave };
                m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv0); m.SetUVs(1, uv1); m.SetTriangles(t, 0); m.RecalculateBounds();
                return m;
            }
        }

        /// <summary>A chunk of lake ice, variant `variant`: an irregular outline (7 to 9 corners), its sides bulging a little at mid height, a bevel
        /// round the top, a faceted top, one or two corners broken off (a slanted facet lower down), a tapered bottom.</summary>
        static Mesh MakeChunk(int variant)
        {
            uint h = 0x9E3779B9u ^ ((uint)(variant + 1) * 0x85EBCA6Bu);
            float R() { h ^= h << 13; h ^= h >> 17; h ^= h << 5; return (h & 0xFFFF) / 65535f; }
            for (int i = 0; i < 5; i++) R();
            int n = 7 + variant % 3;
            var ring = new Vector2[n];
            for (int i = 0; i < n; i++)
            {
                float a = (i + (R() - 0.5f) * 0.55f) * Mathf.PI * 2f / n, r = 0.5f * (0.82f + 0.18f * R());
                ring[i] = new Vector2(Mathf.Cos(a) * r, Mathf.Sin(a) * r);
            }
            // the outline fills -0.5..0.5 (the matrix gives it the robot's width and depth)
            float x0 = 9f, x1 = -9f, z0 = 9f, z1 = -9f;
            for (int i = 0; i < n; i++) { x0 = Mathf.Min(x0, ring[i].x); x1 = Mathf.Max(x1, ring[i].x); z0 = Mathf.Min(z0, ring[i].y); z1 = Mathf.Max(z1, ring[i].y); }
            for (int i = 0; i < n; i++) ring[i] = new Vector2((ring[i].x - (x0 + x1) * 0.5f) / (x1 - x0), (ring[i].y - (z0 + z1) * 0.5f) / (z1 - z0));

            int brokenA = (int)(R() * n) % n, brokenB = variant % 2 == 0 ? (brokenA + n / 2) % n : -1;
            var bot = new Vector3[n]; var mid = new Vector3[n]; var up = new Vector3[n]; var cap = new Vector3[n];
            float capTop = 0f;
            for (int i = 0; i < n; i++)
            {
                var p = ring[i];
                bool broken = i == brokenA || i == brokenB;
                float upY = 0.86f + 0.06f * (R() - 0.5f), capY = upY + 0.055f + 0.03f * R();
                if (broken) { float drop = 0.13f + 0.08f * R(); upY -= drop; capY -= drop + 0.03f; }
                bot[i] = new Vector3(p.x * 0.88f, 0.015f * R(), p.y * 0.88f);
                float bulge = 1.0f + 0.05f * (R() - 0.3f);
                mid[i] = new Vector3(p.x * bulge + 0.02f * (R() - 0.5f), 0.42f + 0.1f * (R() - 0.5f), p.y * bulge + 0.02f * (R() - 0.5f));
                up[i] = new Vector3(p.x * 0.99f, upY, p.y * 0.99f);
                float inset = broken ? 0.74f : 0.84f + 0.04f * R();
                cap[i] = new Vector3(p.x * inset, capY, p.y * inset);
                capTop = Mathf.Max(capTop, capY);
            }
            var topC = new Vector3(0.05f * (R() - 0.5f), capTop + 0.025f + 0.02f * R(), 0.05f * (R() - 0.5f));
            var botC = new Vector3(0f, -0.06f, 0f);
            // the way round the outline (m of a unit block), for the side picture
            var cum = new float[n + 1];
            for (int i = 0; i < n; i++) cum[i + 1] = cum[i] + Vector2.Distance(ring[i], ring[(i + 1) % n]);
            float yMin = botC.y, yMax = topC.y, ySpan = yMax - yMin;
            Vector2 U(float u, Vector3 p) => new Vector2(u * 2.2f, (p.y - yMin) / ySpan);

            var mb = new MeshBuild();
            for (int i = 0; i < n; i++)
            {
                int j = (i + 1) % n; float ui = cum[i], uj = cum[i + 1];
                var rad = new Vector3(ring[i].x + ring[j].x, 0f, ring[i].y + ring[j].y);
                mb.Tri(botC, bot[i], bot[j], U((ui + uj) * 0.5f, botC), U(ui, bot[i]), U(uj, bot[j]), Vector3.down, 0f, 0f);
                mb.Quad(bot[i], bot[j], mid[j], mid[i], U(ui, bot[i]), U(uj, bot[j]), U(uj, mid[j]), U(ui, mid[i]), rad, 0f, 0f);
                mb.Quad(mid[i], mid[j], up[j], up[i], U(ui, mid[i]), U(uj, mid[j]), U(uj, up[j]), U(ui, up[i]), rad, 0f, 0f);
                mb.Quad(up[i], up[j], cap[j], cap[i], U(ui, up[i]), U(uj, up[j]), U(uj, cap[j]), U(ui, cap[i]), rad + Vector3.up * 0.8f, 1f, 0f);
                mb.Tri(topC, cap[i], cap[j], U((ui + uj) * 0.5f, topC), U(ui, cap[i]), U(uj, cap[j]), Vector3.up, 0f, 1f);
            }
            // y from 0 (its lowest point) to 1 (its highest)
            for (int i = 0; i < mb.v.Count; i++) { var p = mb.v[i]; mb.v[i] = new Vector3(p.x, (p.y - yMin) / ySpan, p.z); }
            return mb.Done("OzColdIceChunk" + variant);
        }

        /// <summary>Slush chips: small flat floes (5 corners, 2 cm over the water, 2 cm under it) in a loose ring round the block (x / z in block
        /// widths, y in m).</summary>
        static Mesh MakeSlush(int set)
        {
            uint h = 0x27D4EB2Fu ^ ((uint)(set + 3) * 0x165667B1u);
            float R() { h ^= h << 13; h ^= h >> 17; h ^= h << 5; return (h & 0xFFFF) / 65535f; }
            for (int i = 0; i < 4; i++) R();
            int count = 9 + set * 2;
            var mb = new MeshBuild(); var pts = new Vector3[5];
            for (int c = 0; c < count; c++)
            {
                float a = (c + 0.6f * (R() - 0.5f)) * Mathf.PI * 2f / count, rr = 0.56f + 0.4f * R(), sz = 0.05f + 0.06f * R();
                var at = new Vector3(Mathf.Cos(a) * rr, 0f, Mathf.Sin(a) * rr);
                float tilt = (R() - 0.5f) * 0.02f;
                for (int k = 0; k < 5; k++)
                {
                    float b = (k + 0.4f * (R() - 0.5f)) * Mathf.PI * 2f / 5f, r2 = sz * (0.7f + 0.3f * R());
                    pts[k] = at + new Vector3(Mathf.Cos(b) * r2, 0.018f + tilt * Mathf.Cos(b), Mathf.Sin(b) * r2 * (0.7f + 0.3f * R()));
                }
                var ctr = at + new Vector3(0f, 0.02f, 0f);
                for (int k = 0; k < 5; k++)
                {
                    int l = (k + 1) % 5; var lowK = pts[k] + new Vector3(0f, -0.04f, 0f); var lowL = pts[l] + new Vector3(0f, -0.04f, 0f);
                    var uvT = new Vector2(c * 0.37f, 1f);
                    mb.Tri(ctr, pts[k], pts[l], uvT, uvT, uvT, Vector3.up, 0f, 1f);
                    mb.Quad(pts[k], pts[l], lowL, lowK, new Vector2(c * 0.37f + k * 0.05f, 0.97f), new Vector2(c * 0.37f + l * 0.05f, 0.97f), new Vector2(c * 0.37f + l * 0.05f, 0.85f), new Vector2(c * 0.37f + k * 0.05f, 0.85f),
                        (pts[k] + pts[l]) * 0.5f - at, 1f, 0f);
                }
            }
            return mb.Done("OzColdIceSlush" + set);
        }

        /// <summary>Ten bubbles: unit spheres (an octahedron split once) the shader sizes and lifts; uv0 = (size m, speed 0..1), uv2 = (centre x,
        /// centre z in m, phase 0..1). Bounds set by hand: the shader moves them down to 2.4 m under the water.</summary>
        static Mesh MakeBubbles()
        {
            var oct = new[] { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };
            int[] of = { 0, 2, 4, 4, 2, 1, 1, 2, 5, 5, 2, 0, 0, 4, 3, 4, 1, 3, 1, 5, 3, 5, 0, 3 };
            var sv = new List<Vector3>();
            for (int f = 0; f < of.Length; f += 3)
            {
                Vector3 a = oct[of[f]], b = oct[of[f + 1]], c = oct[of[f + 2]];
                Vector3 ab = (a + b).normalized, bc = (b + c).normalized, ca = (c + a).normalized;
                sv.Add(a); sv.Add(ab); sv.Add(ca); sv.Add(ab); sv.Add(b); sv.Add(bc); sv.Add(ca); sv.Add(bc); sv.Add(c); sv.Add(ab); sv.Add(bc); sv.Add(ca);
            }
            uint h = 0x61C88647u;
            float R() { h ^= h << 13; h ^= h >> 17; h ^= h << 5; return (h & 0xFFFF) / 65535f; }
            var v = new List<Vector3>(); var nn = new List<Vector3>(); var u0 = new List<Vector2>(); var u2 = new List<Vector3>(); var t = new List<int>();
            for (int bI = 0; bI < 10; bI++)
            {
                float a = R() * Mathf.PI * 2f, r = 0.45f * Mathf.Sqrt(R());
                var info = new Vector2(0.025f + 0.035f * R(), R()); var cz = new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r, (bI * 0.618034f + 0.13f * R()) % 1f);
                for (int k = 0; k < sv.Count; k += 3)
                {
                    // keep the octahedron's winding outward (front faces out)
                    Vector3 p0 = sv[k], p1 = sv[k + 1], p2 = sv[k + 2];
                    if (Vector3.Dot(Vector3.Cross(p1 - p0, p2 - p0), p0 + p1 + p2) < 0f) { var tp = p1; p1 = p2; p2 = tp; }
                    foreach (var p in new[] { p0, p1, p2 }) { t.Add(v.Count); v.Add(p); nn.Add(p); u0.Add(info); u2.Add(cz); }
                }
            }
            var m = new Mesh { name = "OzColdIceBubbles", hideFlags = HideFlags.DontSave };
            m.SetVertices(v); m.SetNormals(nn); m.SetUVs(0, u0); m.SetUVs(2, u2); m.SetTriangles(t, 0);
            m.bounds = new Bounds(new Vector3(0f, -1.3f, 0f), new Vector3(1.4f, 2.8f, 1.4f));
            return m;
        }
    }
}

// OpenZ (GPL-3.0) - version 1.6, level 10 "The Wall" (winter), kit l10_u3 (Unity step U3): the trails in deep and packed snow, and the
// level's look globals (snow on objects). View only: no rule reads this file.
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace OpenZ
{
    /// <summary>
    /// Level 10's trail picture (effects spec section 8, TECHNIQUES section 4): one picture over the map (180 x 220 m; 3,351 x 4,096 on
    /// HIGH = 5.4 cm a texel, half on MEDIUM, a quarter on LOW). TrackMarks hands over every track segment and footprint it already makes
    /// (<see cref="Strip"/>, <see cref="Foot"/>); once a frame they are drawn as stamps into the picture with two blend passes (min for
    /// the trench, max for packed snow and banks), one small mesh per stamp kind. The snow ground (Shaders/OzL10Snow.shader, map role)
    /// reads the picture: trenches pushed into the dense ground mesh, slope, blue shade in the trench, packed bottoms, banks and clods.
    /// Trails stay for the whole match (no fill: there is no snowfall on the level yet). While on, TrackMarks' dark ribbon prints are
    /// not drawn on level 10 (they are the desert's look; the trench replaces them). Switch <see cref="On"/>; off = level 10 shows the
    /// ribbon prints and flat snow as after step U2.
    /// Also sets the level's look globals: _OzSnowAmount (snow on objects in TeamLit, Shaders/OzSnowCover.hlsl) 0.15 on level 10,
    /// 0 everywhere else (switch <see cref="SnowOnObjects"/>).
    /// </summary>
    [DefaultExecutionOrder(120)]
    public sealed class OzL10Trails : MonoBehaviour
    {
        public static bool On = true, SnowOnObjects = true;
        public const float SnowAmount = 0.15f;
        public static OzL10Trails I { get; private set; }
        public static bool Live => I && I.ok;
        public static bool HideRibbons => Live && !OzUeArctic.TrailsHidden;   // 1.6 kit ue16_arctic_backdrop_fix1: the Unit editor's Arctic floor with SNOW COVER OFF keeps the picture and shows the ribbons (TrailsHidden is false in every level)
        /// <summary>Proof: stamps drawn (strip pieces, feet), frames with stamps.</summary>
        public static int Strips, Feet, Frames;
        public const string Res = "OpenZ/FX/Winter/Trails/";

        // 1.6 kit ue16_arctic_backdrop: the picture's rectangle (m). Level 10's map, the same four numbers as before; they were constants, now the Unit
        // editor's Arctic floor can lay the picture over its own field (Frame, before it adds this component) and gives level 10's
        // rectangle back when it lets the picture go (FrameL10). Level 10 itself always starts on FrameL10 (Attach).
        static float X0 = 0f, Z0 = -220f, W = 180f, D = 220f;
        public static void Frame(float x0, float z0, float w, float d) { X0 = x0; Z0 = z0; W = Mathf.Max(1f, w); D = Mathf.Max(1f, d); }
        public static void FrameL10() { X0 = 0f; Z0 = -220f; W = 180f; D = 220f; }
        /// <summary>The rectangle in use: west x, south z, width, depth (m).</summary>
        public static Vector4 FrameNow => new Vector4(X0, Z0, W, D);
        /// <summary>The trail picture (the Unit editor's Arctic floor binds its globals again every frame).</summary>
        public RenderTexture Picture => rt;
        /// <summary>The picture wiped and every waiting stamp dropped (the Unit editor's CLEAR FIELD). Level 10 never calls it.</summary>
        public void Clear() { if (!ok) return; cleared = false; for (int k = 0; k < (int)K.Count; k++) { vs[k].Clear(); us[k].Clear(); } }
        enum K { Tread, Tyre, FootL, FootR, Mech, Dent, DentA, DentB, DentC, DentD, Count }   // 1.6 kit l10_u7u8: + Dent (blast dents, OzL10Life); kit snow16_plates: + four natural dents (OzSnowDents16)
        static readonly string[] Names = { "TankTread", "Tyre", "RobotFootL", "RobotFootR", "MechFoot", "Dent", "DentA", "DentB", "DentC", "DentD" };
        // stamp cell sizes (m) and the trench / print the cell holds (manifest, spec section 8)
        const float TreadCell = 1.935f, TreadTrench = 0.60f, TreadTile = 6.452f, TyreCell = 1.29f, TyreTrench = 0.36f, TyreTile = 4.301f, FootCell = 1.075f, MechCell = 1.72f;

        static readonly int IdTrail = Shader.PropertyToID("_OzL10Trail"), IdRect = Shader.PropertyToID("_OzL10TrailRect"), IdTx = Shader.PropertyToID("_OzL10TrailTx"),
            IdH = Shader.PropertyToID("_StampH"), IdP = Shader.PropertyToID("_StampP"), IdSnow = Shader.PropertyToID("_OzSnowAmount"), IdEdge = Shader.PropertyToID("_OzSnowEdgeNoise");

        RenderTexture rt; Material mat; CommandBuffer cmd; bool ok, cleared;
        readonly Texture2D[] th = new Texture2D[(int)K.Count], tp = new Texture2D[(int)K.Count];
        readonly Mesh[] meshes = new Mesh[(int)K.Count];
        readonly List<Vector3>[] vs = new List<Vector3>[(int)K.Count];
        readonly List<Vector2>[] us = new List<Vector2>[(int)K.Count];
        readonly List<int> idx = new List<int>();
        MaterialPropertyBlock mpb;
        System.Random rng = new System.Random(1010);

        static bool hooked;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (!hooked) { hooked = true; SceneManager.sceneLoaded += (s, m) => Attach(); }
            Attach();
        }

        static void Attach()
        {
            var game = ZGame.I;
            bool here = OzWinter.View(game);
            Shader.SetGlobalFloat(IdSnow, here && SnowOnObjects ? SnowAmount : 0f);
            if (OzWinter.HasWeather && SnowOnObjects) { var e = Resources.Load<Texture2D>("OpenZ/FX/Winter/Snow/T_SnowCover_EdgeNoise"); if (e) OzL10TexKeeper.Bind(IdEdge, e);   /* 1.6 kit l10_tex_keeper: held (menu start sweep) */ }
            if (!here) { Shader.SetGlobalVector(IdTx, Vector4.zero); Shader.SetGlobalFloat(IdFordOn, 0f); return; }
            if (game.ConvertedArcticIce != null)
            {
                var map = game.World.Map;
                Frame(0, -map.height * 2f, map.width * 2f, map.height * 2f);
                Shader.SetGlobalFloat(IdFordOn, 0f);
            }
            else { BuildFords(); FrameL10(); }
            if (!On || FindFirstObjectByType<OzL10Trails>()) return;
            new GameObject("OzL10Trails").AddComponent<OzL10Trails>();
        }

        // ---- the ice crossings (layout\proposal_areas.json "fords", tile ends): the environment kit lays the map ground at the ice top on
        // these lanes (the rules drive there), which hid the ice. Their water tiles go into a small picture (one texel a tile) that the snow
        // ground reads to sink under the water sheet, so the crossing shows as ice (concept C5). Switch FordIce; off = the ground as in U2.
        public static bool FordIce = true;
        static readonly int IdFords = Shader.PropertyToID("_OzL10Fords"), IdFordOn = Shader.PropertyToID("_OzL10FordOn");
        static readonly int[] Fords = { 36, 10, 36, 17,  36, 26, 35, 33,  35, 38, 36, 48,  63, 31, 63, 47,  43, 60, 41, 74,  38, 76, 32, 80,  42, 90, 47, 90,  52, 79, 57, 79,  14, 81, 13, 90 };   // A1 A2 A3 B C1 C2 D1 D2 E
        static Texture2D fordTex;
        public static int FordTiles;

        static void BuildFords()
        {
            var map = ZGame.I && ZGame.I.World != null ? ZGame.I.World.Map : null;
            if (!FordIce || map == null) { Shader.SetGlobalFloat(IdFordOn, 0f); return; }
            int mw = map.width, mh = map.height;
            if (!fordTex || fordTex.width != mw || fordTex.height != mh)
                fordTex = new Texture2D(mw, mh, TextureFormat.R8, false, true) { name = "OzL10Fords", filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave };
            var px = new byte[mw * mh]; FordTiles = 0;
            for (int ty = 0; ty < mh; ty++)
                for (int tx = 0; tx < mw; tx++)
                {
                    if (map.ClassAt(tx, ty) != OpenZ.Sim.ZClass.Water) continue;
                    var p = new Vector2(tx, ty);
                    for (int f = 0; f < Fords.Length; f += 4)
                    {
                        var a = new Vector2(Fords[f], Fords[f + 1]); var b = new Vector2(Fords[f + 2], Fords[f + 3]);
                        var ab = b - a; float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(ab.sqrMagnitude, 1e-4f));
                        if ((a + ab * t - p).magnitude <= 1.05f) { px[(mh - 1 - ty) * mw + tx] = 255; FordTiles++; break; }
                    }
                }
            fordTex.SetPixelData(px, 0); fordTex.Apply(false, false);
            Shader.SetGlobalTexture(IdFords, fordTex); Shader.SetGlobalFloat(IdFordOn, 1f);
            Debug.Log($"[OpenZ] L10 ice crossings (kit l10_u3): {FordTiles} ford tiles shown as ice (map ground sunk under the water sheet there)");
        }

        void Awake() { I = this; }

        void Start()
        {
            var sh = Shader.Find("Hidden/OpenZ/L10TrailStamp");
            var src = Resources.Load<Material>(Res + "M_L10TrailStamp");                                  // keeps the shader in builds
            if (src && src.shader) sh = src.shader;
            if (!sh) { Debug.LogWarning("[OpenZ] L10 trails: stamp shader missing, trails off"); enabled = false; return; }
            mat = new Material(sh) { hideFlags = HideFlags.DontSave };
            for (int k = 0; k < (int)K.Count; k++)
            {
                // 1.6 kit l10_u7u8: the dent stamp is made in code; kit snow16_plates: so are the four natural ones
                th[k] = k == (int)K.Dent ? OzL10Life.DentStamp(false) : k > (int)K.Dent ? OzSnowDents16.Stamp(k - (int)K.DentA, false) : Resources.Load<Texture2D>(Res + "L10_Trail_" + Names[k] + "_x4_h");
                tp[k] = k == (int)K.Dent ? OzL10Life.DentStamp(true) : k > (int)K.Dent ? OzSnowDents16.Stamp(k - (int)K.DentA, true) : Resources.Load<Texture2D>(Res + "L10_Trail_" + Names[k] + "_x4_packed");
                if (!th[k] || !tp[k]) { Debug.LogWarning("[OpenZ] L10 trails: stamp " + Names[k] + " missing, trails off"); enabled = false; return; }
                vs[k] = new List<Vector3>(256); us[k] = new List<Vector2>(256);
                meshes[k] = new Mesh { name = "L10Trail_" + Names[k], hideFlags = HideFlags.DontSave }; meshes[k].MarkDynamic();
            }
            int q = OzQuality.Level;
            int limit = q == 0 ? 4096 : q == 1 ? 2048 : 1024;
            float scale = limit / Mathf.Max(W, D);
            int w = Mathf.Max(1, Mathf.RoundToInt(W * scale)), h = Mathf.Max(1, Mathf.RoundToInt(D * scale));
            rt = new RenderTexture(w, h, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear)
                { name = "OzL10Trail", filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, useMipMap = false, autoGenerateMips = false, hideFlags = HideFlags.DontSave };
            rt.Create();
            cmd = new CommandBuffer { name = "OzL10Trails" }; mpb = new MaterialPropertyBlock();
            Strips = Feet = Frames = 0;
            ok = true;
            Shader.SetGlobalTexture(IdTrail, rt);
            Shader.SetGlobalVector(IdRect, new Vector4(X0, Z0, 1f / W, 1f / D));
            Shader.SetGlobalVector(IdTx, new Vector4(1f / w, 1f / h, 1f, 0f));
            Debug.Log($"[OpenZ] L10 trails (kit l10_u3): on, picture {w} x {h} ({W / w * 100f:F1} cm a texel), TrackMarks ribbons off on this level");
        }

        void OnDestroy()
        {
            if (I == this) { I = null; Shader.SetGlobalVector(IdTx, Vector4.zero); }
            if (rt) { rt.Release(); Destroy(rt); }
            if (mat) Destroy(mat);
            foreach (var m in meshes) if (m) Destroy(m);
            cmd?.Release();
        }

        float Rj(float a) => ((float)rng.NextDouble() * 2f - 1f) * a;

        void Quad(K k, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector2 ua, Vector2 ub, Vector2 uc, Vector2 ud)
        {
            var v = vs[(int)k]; var u = us[(int)k];
            if (v.Count > 60000) return;
            v.Add(new Vector3(a.x, a.z, 0f)); v.Add(new Vector3(b.x, b.z, 0f)); v.Add(new Vector3(c.x, c.z, 0f)); v.Add(new Vector3(d.x, d.z, 0f));
            u.Add(ua); u.Add(ub); u.Add(uc); u.Add(ud);
        }

        /// <summary>A track piece from the last cross-section (centre c0, travelled along0 m) to this one, for one track of the given
        /// width (m). V = travelled metres / tile length, so treads continue at any frame rate; each track has its own V offset.</summary>
        public void Strip(Vector3 c0, Vector3 c1, Vector3 lat, float width, float along0, float along1, TrackMarks.Kind kind, float seed)
        {
            if (!ok) return;
            bool tyre = kind == TrackMarks.Kind.Tyre;
            float cell = tyre ? TyreCell : TreadCell, trench = tyre ? TyreTrench : TreadTrench, tile = tyre ? TyreTile : TreadTile;
            float hw = 0.5f * cell * Mathf.Max(0.3f, width) / trench;
            lat.y = 0f; lat.Normalize();
            float off = seed * 7.31f;
            float v0 = along0 / tile + off, v1 = along1 / tile + off;
            Quad(tyre ? K.Tyre : K.Tread, c0 - lat * hw, c0 + lat * hw, c1 + lat * hw, c1 - lat * hw,
                 new Vector2(0f, v0), new Vector2(1f, v0), new Vector2(1f, v1), new Vector2(0f, v1));
            Strips++;
        }

        /// <summary>One footprint (heel at -front, toe at +front): the stamp cell at 1 : 1 with a small jitter (+-3.5 cm, +-5 deg, +-5 %).</summary>
        public void Foot(Vector3 centre, Vector3 front, float length, float width, TrackMarks.Kind kind, bool left)
        {
            if (!ok) return;
            bool mech = kind == TrackMarks.Kind.MechFoot;
            float cell = (mech ? MechCell : FootCell) * (1f + Rj(0.05f));
            front.y = 0f; if (front.sqrMagnitude < 1e-6f) return; front.Normalize();
            front = Quaternion.Euler(0f, Rj(5f), 0f) * front;
            var side = new Vector3(front.z, 0f, -front.x);
            var c = centre + new Vector3(Rj(0.035f), 0f, Rj(0.035f));
            float h = cell * 0.5f;
            Quad(mech ? K.Mech : left ? K.FootL : K.FootR, c - front * h - side * h, c - front * h + side * h, c + front * h + side * h, c + front * h - side * h,
                 new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f));
            Feet++;
        }

        /// <summary>1.6 kit l10_u7u8: a blast dent (bowl + thrown rim) of this radius (m), turned at random.</summary>
        public void Dent(Vector3 c, float radius)
        {
            if (!ok) return;
            float h = radius * 1.25f, a = Rj(180f) * Mathf.Deg2Rad;
            var f = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)); var s = new Vector3(f.z, 0f, -f.x);
            Quad(K.Dent, c - f * h - s * h, c - f * h + s * h, c + f * h + s * h, c + f * h - s * h, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f));
        }

        /// <summary>
        /// ragged hollows (OzSnowDents16.Stamp), turned at random, its size and its stretch along / across varied per blast, mirrored
        /// half the time: no two alike, and neighbours merge in the picture. Dent() above stays for the callers that want the round bowl.</summary>
        public void DentNatural(Vector3 c, float radius)
        {
            if (!ok) return;
            int v = rng.Next(OzSnowDents16.Variants);
            float h = radius * 1.25f * (1f + Rj(OzSnowDents16.SizeJitter)), a = Rj(180f) * Mathf.Deg2Rad;
            float hf = h * (1f + Rj(OzSnowDents16.Stretch)), hs = h * (1f + Rj(OzSnowDents16.Stretch));
            var f = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)); var s = new Vector3(f.z, 0f, -f.x);
            float u0 = rng.Next(2) == 0 ? 0f : 1f, u1 = 1f - u0;
            Quad(K.DentA + v, c - f * hf - s * hs, c - f * hf + s * hs, c + f * hf + s * hs, c + f * hf - s * hs, new Vector2(u0, 0f), new Vector2(u1, 0f), new Vector2(u1, 1f), new Vector2(u0, 1f));
        }

        /// <summary>Kit snow16_plates: OzSnowDents16.Rebuild() made new stamp pictures (a knob changed in Play): take them.</summary>
        public void ReloadNaturalDents()
        {
            for (int v = 0; v < OzSnowDents16.Variants; v++) { th[(int)K.DentA + v] = OzSnowDents16.Stamp(v, false); tp[(int)K.DentA + v] = OzSnowDents16.Stamp(v, true); }
        }

        void LateUpdate()
        {
            if (!ok) return;
            if (!rt.IsCreated()) { rt.Create(); cleared = false; }
            bool any = !cleared;
            for (int k = 0; k < (int)K.Count && !any; k++) any = vs[k].Count > 0;
            if (!any) return;
            cmd.Clear();
            cmd.SetRenderTarget(rt);
            if (!cleared) { cmd.ClearRenderTarget(false, true, new Color(0.5f, 0f, 0f, 0f)); cleared = true; }
            // no render-texture flip (U3 Play readback: with true the picture came out mirrored north-south; the ground reads it upright)
            cmd.SetViewProjectionMatrices(Matrix4x4.identity, GL.GetGPUProjectionMatrix(Matrix4x4.Ortho(X0, X0 + W, Z0, Z0 + D, -1f, 1f), false));
            for (int k = 0; k < (int)K.Count; k++)
            {
                var v = vs[k]; if (v.Count == 0) continue;
                var m = meshes[k]; m.Clear();
                m.SetVertices(v); m.SetUVs(0, us[k]);
                idx.Clear(); for (int i = 0; i < v.Count; i += 4) { idx.Add(i); idx.Add(i + 1); idx.Add(i + 2); idx.Add(i); idx.Add(i + 2); idx.Add(i + 3); }
                m.SetIndices(idx, MeshTopology.Triangles, 0, false);
                m.bounds = new Bounds(new Vector3(X0 + W * .5f, Z0 + D * .5f, 0), new Vector3(W + 4f, D + 4f, 10f));
                mpb.Clear(); mpb.SetTexture(IdH, th[k]); mpb.SetTexture(IdP, tp[k]);
                cmd.DrawMesh(m, Matrix4x4.identity, mat, 0, 0, mpb);
                cmd.DrawMesh(m, Matrix4x4.identity, mat, 0, 1, mpb);
                v.Clear(); us[k].Clear();
            }
            Graphics.ExecuteCommandBuffer(cmd);
            Frames++;
        }

        public static string Status() => Live ? $"L10 trails on: {I.rt.width} x {I.rt.height}, strips {Strips}, feet {Feet}, frames {Frames}" : "L10 trails off";
    }
}

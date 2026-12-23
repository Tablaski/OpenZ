using System.Collections.Generic;
using UnityEngine;

namespace OpenZ
{
                 
                                                                                                                                       
                                                                                                                                     
                                                                                              
                            
                                                                                                                                    
                                                                                                                                 
                                                                                                                     
                                                                                                                                         
               
                                                                                                                                     
                                                                                                                                
                                                                                  
                  
    public sealed class OzSnowsetBody : MonoBehaviour
    {
        public struct Book
        {
            public string name; public int cols, rows, frames, frameW, frameH;
            public float r0, r1, u0, u1, pitch, mvMax, gMax, d0, d1, fadeS, fadeBottom, sunGain, skyGain, bounceGain, softFade, ambFloor;
            public Color albedo; public bool ground;
            public float[] times, fire, cover, capU;          // frame times (s); fire share, coverage and the fire's height on the picture (m), 33 even steps over the life
            public float Life => times[times.Length - 1];
            public float Curve(float[] c, float t) { float x = Mathf.Clamp01(t / Life) * (c.Length - 1); int i = Mathf.Min((int)x, c.Length - 2); return Mathf.Lerp(c[i], c[i + 1], x - i); }
        }

        public const string ShaderPath = "OpenZ/FX/OzUeBlastFxV3", ShadowShaderPath = "OpenZ/FX/OzUeBlastFxV3Shadow", BookRoot = "OpenZ/FX/Snowset/";
        public const int Fringe = 4;                          // books 0..3 = exp_v3_snowset_1..4, 4 = the snow fringe
        public const float BakePitch = 55f;
        /// <summary>Checks.</summary>
        public static int Live, BooksLoaded, Spawned; public static float LoadedMB;
                                                                                                                                         
                                                                                                                                              
                                                                                                                                                    
        public static float Hdr = 1.5f, FireLightGain = 0.07f, EdgeLo = 0.40f, EdgeHi = 0.75f, KeyUp = 2.0f, KeySide = -1.6f, PointGain = 4f, ShadowDark = 0.5f, ShadowWhite = 0.75f, EdgeEndLo = 0.55f, EdgeEndHi = 0.9f, FireLightNight = 0.5f;
                                                                                                                                                                              
        public static Vector3 NightAmb = new Vector3(0.5f, 0.54f, 0.72f);
                                                                                                                                                                
                                                                                                                                                                             
        public static float EndCut = 0.35f, EndDark = 0.3f, EndOver = 1.3f;
        /// <summary>The body dissolves from its BASE UPWARD over its last EndFade s (a soft band that climbs: EndBottom = how much later the top goes than the foot);
        /// the top keeps its dense lobes until the band reaches it. Night: the light floor is lifted for dark bodies (NightLift / the body's own albedo, 0.3 to 4 x)
        /// and white bodies take NightWhite x their sun and sky light, so powder and thrown snow sit at the night floor's value, not above it.</summary>
        public static float EndFade = 1.3f, EndBottom = 1.8f, NightLift = 0.2f, NightWhite = 0.4f;
        static Shader shader, shadowShader; static bool warned;
        static readonly Texture2D[][] tex = new Texture2D[5][];
        static readonly int pBookA = Shader.PropertyToID("_BookA"), pBookB = Shader.PropertyToID("_BookB"), pBookC = Shader.PropertyToID("_BookC"), pGrid = Shader.PropertyToID("_Grid"),
            pFrame = Shader.PropertyToID("_Frame"), pLife = Shader.PropertyToID("_Life"), pStretch = Shader.PropertyToID("_Stretch"), pWinInv = Shader.PropertyToID("_WinInv"),
            pMvMax = Shader.PropertyToID("_MvMax"), pGMax = Shader.PropertyToID("_GMax"), pDepthM = Shader.PropertyToID("_DepthM"), pAlbedo = Shader.PropertyToID("_Albedo"),
            pSunGain = Shader.PropertyToID("_SunGain"), pSkyGain = Shader.PropertyToID("_SkyGain"), pBounceGain = Shader.PropertyToID("_BounceGain"), pBounceColor = Shader.PropertyToID("_BounceColor"), pSoftFade = Shader.PropertyToID("_SoftFade"),
            pShadow = Shader.PropertyToID("_Shadow"), pHdr = Shader.PropertyToID("_Hdr"), pFireLightGain = Shader.PropertyToID("_FireLightGain"), pEdge = Shader.PropertyToID("_Edge"),
            pKeyUp = Shader.PropertyToID("_KeyUp"), pKeySide = Shader.PropertyToID("_KeySide"), pPointGain = Shader.PropertyToID("_PointGain"), pAmbFloor = Shader.PropertyToID("_AmbFloor"), pNightAmb = Shader.PropertyToID("_NightAmb");

        /// <summary>Loads flipbook `book` (and the shaders) if they are not in memory. False when a file is missing (said once).</summary>
        public static bool Warm(int book)
        {
            if (book < 0 || book > Fringe) return false;
            if (!shader) shader = Resources.Load<Shader>(ShaderPath);
            if (!shadowShader) shadowShader = Resources.Load<Shader>(ShadowShaderPath);
            if (tex[book] == null || !tex[book][0])
            {
                var b = OzSnowsetBooks.All[book];
                var t = new[] { Resources.Load<Texture2D>(BookRoot + b.name + "_A"), Resources.Load<Texture2D>(BookRoot + b.name + "_B"), Resources.Load<Texture2D>(BookRoot + b.name + "_C") };
                if (t[0] && t[1] && t[2])
                {
                    tex[book] = t; BooksLoaded++;
                    LoadedMB += (t[0].width * (float)t[0].height * 2f + t[2].width * (float)t[2].height) / (1024f * 1024f);   // BC7: one byte a pixel, no mips (a mip would bleed one frame into the next)
                }
            }
            bool ok = shader && tex[book] != null && tex[book][0];
            if (!ok && !warned) { warned = true; Debug.LogWarning($"{OzUnitEditor.Tag} winter test explosions: the shader {ShaderPath} or a flipbook under {BookRoot} is missing; the body is not drawn"); }
            return ok;
        }

        /// <summary>The Unit editor closed: every body goes, the flipbooks leave memory.</summary>
        public static void FreeAll()
        {
            for (int i = all.Count - 1; i >= 0; i--) if (all[i]) Destroy(all[i].gameObject);
            all.Clear();
            for (int b = 0; b < tex.Length; b++)
            {
                if (tex[b] != null) foreach (var t in tex[b]) if (t) Resources.UnloadAsset(t);
                tex[b] = null;
            }
            BooksLoaded = 0; LoadedMB = 0f; Live = 0;
        }

        static readonly List<OzSnowsetBody> all = new List<OzSnowsetBody>(16);
        /// <summary>0..1: the card is eaten away (coverage curve up, then nothing): how a small fire head goes under the dust.</summary>
        public float Erode;
        float sun0 = 1f, sky0, amb0, fireMul = 1f;
        int book; Book B; Material mat; Mesh mesh; MeshRenderer mr; float t, scale = 1f; bool ground, shadow; Vector3 anchor; float yaw; OzSnowsetBody caster;

        /// <summary>A card of flipbook `book` on the ground point `at` (scale x its baked size; a ground card is turned by yawDeg).
        /// Null when the flipbook or the shader is missing.</summary>
        public static OzSnowsetBody Spawn(int book, Vector3 at, float scale, float yawDeg, int queue, Color albedo, Color bounce)
        {
            if (!Warm(book)) return null;
            var b = OzSnowsetBooks.All[book];
            var go = new GameObject("OZ_Snowset_" + b.name);
            var body = go.AddComponent<OzSnowsetBody>();
            body.book = book; body.B = b; body.anchor = at; body.scale = scale; body.ground = b.ground; body.yaw = yawDeg;
            var m = new Material(shader) { renderQueue = queue, hideFlags = HideFlags.DontSave };
            m.SetTexture(pBookA, tex[book][0]); m.SetTexture(pBookB, tex[book][1]); m.SetTexture(pBookC, tex[book][2]);
            m.SetVector(pGrid, new Vector4(b.cols, b.rows, 1f / b.cols, 1f / b.rows));
            m.SetVector(pWinInv, new Vector4(1f / (b.r1 - b.r0), 1f / (b.u1 - b.u0), 0.75f / b.frameW, 0.75f / b.frameH));
            m.SetFloat(pMvMax, b.mvMax); m.SetFloat(pGMax, b.gMax); m.SetVector(pDepthM, new Vector4(b.d0 * scale, b.d1 * scale, 0f, 0f));
            m.SetColor(pAlbedo, albedo); m.SetFloat(pSunGain, b.sunGain > 0f ? b.sunGain : 1f); m.SetFloat(pSkyGain, b.skyGain); m.SetFloat(pBounceGain, b.bounceGain); m.SetColor(pBounceColor, bounce); m.SetFloat(pSoftFade, b.softFade);
            m.SetFloat(pHdr, Hdr); m.SetFloat(pFireLightGain, FireLightGain); m.SetVector(pEdge, new Vector4(EdgeLo, EdgeHi, 0f, 0f)); m.SetFloat(pKeyUp, KeyUp); m.SetFloat(pKeySide, KeySide); m.SetFloat(pPointGain, PointGain); m.SetFloat(pAmbFloor, b.ambFloor);
            body.mat = m; body.sun0 = b.sunGain > 0f ? b.sunGain : 1f; body.sky0 = b.skyGain; body.amb0 = b.ambFloor;
            body.Build(go, m, b.r0, b.r1, b.u0, b.u1, true);
            body.SetTime(0f); body.Place();
            all.Add(body); Live++; Spawned++;
            return body;
        }

        /// <summary>The soft shadow of body `of` on the ground, pushed away from the sun (by day; at night the moon's is too weak to see).</summary>
        public static OzSnowsetBody SpawnShadow(OzSnowsetBody of, int queue)
        {
            if (!of || !shadowShader) return null;
            var go = new GameObject("OZ_Snowset_Shadow");
            var body = go.AddComponent<OzSnowsetBody>();
            body.book = of.book; body.B = of.B; body.anchor = of.anchor; body.scale = of.scale; body.ground = true; body.shadow = true; body.caster = of;
            body.mat = new Material(shadowShader) { renderQueue = queue, hideFlags = HideFlags.DontSave };
            body.Build(go, body.mat, -1f, 1f, -1f, 1f, false);
            body.SetTime(0f); body.Place();
            all.Add(body); Live++;
            return body;
        }

        void Build(GameObject go, Material m, float r0, float r1, float u0, float u1, bool anchorRow)
        {
            // the card in metres on its own plane; a row of points on the anchor line, so the shader can stretch below and above it apart
            mesh = new Mesh { name = "OZ_SnowsetCard", hideFlags = HideFlags.DontSave };
            float um = anchorRow && u0 < 0f && u1 > 0f ? 0f : (u0 + u1) * 0.5f;
            float[] us = { u0, um, u1 };
            var v = new Vector3[6]; var uv = new Vector2[6];
            for (int j = 0; j < 3; j++)
                for (int i = 0; i < 2; i++)
                {
                    v[j * 2 + i] = new Vector3(i == 0 ? r0 : r1, us[j], 0f);
                    uv[j * 2 + i] = new Vector2(i, (us[j] - u0) / (u1 - u0));
                }
            mesh.vertices = v; mesh.uv = uv; mesh.triangles = new[] { 0, 2, 1, 1, 2, 3, 2, 4, 3, 3, 4, 5 };
            float far = Mathf.Max(Mathf.Abs(r0), Mathf.Abs(r1), Mathf.Abs(u0), Mathf.Abs(u1)) * 2f;
            mesh.bounds = new Bounds(Vector3.zero, new Vector3(far * 2f, far * 2f, far * 2f));          // the card turns with the camera and is stretched in the shader
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = m;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; mr.receiveShadows = false; mr.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.BlendProbes;                                                                                                                                              
        }

        /// <summary>The explosion's clock (s since its flash).</summary>
        public void SetTime(float time)
        {
            t = time;
            if (!mat) return;
            if (shadow)
            {
                float cover = B.Curve(B.cover, t), day = 1f - Mathf.Clamp01(OzUeNight.Share);
                float kEnd = Mathf.Clamp01((t - (B.Life - EndCut - 1.0f)) / 1.0f);
                mat.SetVector(pShadow, new Vector4(Mathf.Min(1f, cover * 5f) * (B.albedo.r > 0.5f ? ShadowWhite : ShadowDark) * day * (1f - kEnd), 0f, 0f, 0f));
                return;
            }
            var T = B.times; int n = T.Length;
            int i = 0;
            if (t >= T[n - 1]) i = n - 2;
            else if (t > T[0]) { int lo = 0, hi = n - 1; while (hi - lo > 1) { int mid = (lo + hi) >> 1; if (T[mid] <= t) lo = mid; else hi = mid; } i = lo; }
            float dt = Mathf.Max(1e-4f, T[i + 1] - T[i]);
            float f = Mathf.Clamp01((t - T[i]) / dt);
            mat.SetVector(pFrame, new Vector4(i, i + 1, f, dt));
            float birth = T[0] > 0f ? Mathf.Clamp01(t / T[0]) : 1f;
            float er = Mathf.Clamp01(Erode);
            bool whole = ground || er > 0f;                                                          // ground cards and small fire heads go as a whole
            float end = Mathf.Max(er, Mathf.Clamp01((t - (Life - (whole ? 0.35f : EndFade))) / Mathf.Max(0.05f, whole ? 0.35f : EndFade)));
            mat.SetVector(pLife, new Vector4(birth, end, whole ? B.fadeBottom : B.albedo.r > 0.5f ? 0f : EndBottom, 0f));                                                                                                                                   
            // the last second and a half: the coverage curve steepens, so the thinning body breaks up dark (holes, then nothing) and never lies on the snow as a pale grey veil
            float night = Mathf.Clamp01(OzUeNight.Share);
            float na = night * Mathf.Clamp(NightLift / Mathf.Max(0.02f, (B.albedo.r + B.albedo.g + B.albedo.b) / 3f), 0.3f, 4f);
            mat.SetVector(pNightAmb, new Vector4(NightAmb.x * na, NightAmb.y * na, NightAmb.z * na, 0f));
            mat.SetFloat(pFireLightGain, Mathf.Lerp(FireLightGain, FireLightNight, night));          // by day the fire's light on the smoke would wash the fireball out; at night it gives the lobes round the fire their orange
            float endK = Mathf.Clamp01((t - (Life - EndOver)) / Mathf.Max(0.05f, EndOver));
            mat.SetVector(pEdge, new Vector4(Mathf.Lerp(Mathf.Lerp(EdgeLo, EdgeEndLo, endK), 0.9f, er), Mathf.Lerp(Mathf.Lerp(EdgeHi, EdgeEndHi, endK), 1f, er), 0f, 0f));
            float dk = B.albedo.r > 0.5f ? 1f : 1f - EndDark * endK * endK;                           // white powder thins white; soot and dust keep their dark tone
            float nw = B.albedo.r > 0.5f ? Mathf.Lerp(1f, NightWhite, night) : 1f;
            mat.SetFloat(pSunGain, sun0 * dk * nw); mat.SetFloat(pSkyGain, sky0 * dk * nw); mat.SetFloat(pAmbFloor, amb0 * dk * nw);
        }

        /// <summary>The flipbook's length (s).</summary>
        public float Life => ground || Erode > 0f ? B.Life : B.Life - EndCut;
        /// <summary>This card's fire gain (x the set's): STARBURST dims its one smooth ball under the small fire heads.</summary>
        public void FireGain(float k) { fireMul = k; if (mat) mat.SetFloat(pHdr, Hdr * k); }
        /// <summary>Its life is over (the explosion removes it).</summary>
        public bool Done => t >= Life;
        /// <summary>How much fire the body shows now (0..1) and how high on the picture it stands (m): the explosion's lights follow it.</summary>
        public float FireNow => B.Curve(B.fire, t);
        public float FireHeight => B.Curve(B.capU, t) * scale;

        void LateUpdate() { Place(); }

        void Place()
        {
            var tr = transform;
            if (shadow)
            {   // a soft blob under the body: as wide as the body is now, pushed away from the sun along the ground
                float cover = caster ? caster.B.Curve(caster.B.cover, t) : 0f;
                float rad = (3f + 16f * cover) * scale;
                var sun = RenderSettings.sun; Vector3 away = sun ? -sun.transform.forward : new Vector3(-0.4f, 1f, -0.4f);
                Vector3 flat = new Vector3(-away.x, 0f, -away.z); if (flat.sqrMagnitude > 1e-6f) flat.Normalize();
                tr.SetPositionAndRotation(anchor + Vector3.up * 0.06f + flat * (rad * 0.4f), Quaternion.LookRotation(Vector3.down, flat.sqrMagnitude > 0.5f ? flat : Vector3.forward));
                tr.localScale = new Vector3(rad, rad * 1.25f, 1f);
                return;
            }
            if (ground)
            {
                var fwd = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
                tr.SetPositionAndRotation(anchor + Vector3.up * 0.03f, Quaternion.LookRotation(Vector3.down, fwd));
                tr.localScale = new Vector3(scale, scale, scale);
                mat.SetVector(pStretch, new Vector4(1f, 1f, 0f, 0f));
                return;
            }
            var cam = Camera.main;
            if (!cam) return;
            var ct = cam.transform;
            tr.SetPositionAndRotation(anchor, Quaternion.LookRotation(ct.forward, ct.up));
            tr.localScale = new Vector3(scale, scale, scale);
            // the bake looks down BakePitch degrees: a column's height shows as cos(pitch), its footprint on the ground as sin(pitch)
            float pitch = Mathf.Asin(Mathf.Clamp(-ct.forward.y, -1f, 1f)), bake = BakePitch * Mathf.Deg2Rad;
            float above = Mathf.Clamp(Mathf.Cos(pitch) / Mathf.Cos(bake), 0.35f, 1.9f), below = Mathf.Clamp(Mathf.Sin(pitch) / Mathf.Sin(bake), 0.3f, 1.25f);
            mat.SetVector(pStretch, new Vector4(below, above, 0f, 0f));
        }

        void OnDestroy()
        {
            if (mat) Destroy(mat);
            if (mesh) Destroy(mesh);
            if (all.Remove(this) && Live > 0) Live--;
        }
    }
}

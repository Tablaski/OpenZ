                                                                                                                                          
// faults. View only, level 10 only, every part behind its own switch (all on):
//  - HareLook: the hare keeps its own markings in a winter coat (off-white grey body, near-white belly, dark ear tips, its dark eyes, pink
//    nose and inner ears) and gets a soft blue-grey contact shadow, so it reads on the snow at 35 m (round 2: one flat off-white, gone);
//  - IglooBlocks: the igloos wear the block-line material of menu OpenZ/L10 The Wall/10b (grooves in the albedo and the normal map, a dark
//    door hole and inside);
//  - BigPenguins: penguins x 1.45 (round 2: dark specks at 35-70 m); BigSplash: the dive / surface splash x 2;
//  - SnowPuff: a blast on level 10 throws white / blue-white powder, never the desert's tan-brown smoke tones;
//  - DentMarks: a blast on snow leaves a dent mark (a blue-grey shaded bowl, the wall on the sun side darker, a lit rim, a rim shadow on the
//    far side, a few soot specks) in the place of the black-brown burn decal; it follows the day light (no glow at night). Ice keeps the
//    old scorch path.
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace OpenZ
{
    public static class OzL10LifeR3
    {
        public static bool HareLook = true, IglooBlocks = true, BigPenguins = true, BigSplash = true, SnowPuff = true, DentMarks = true;
        public static float PenguinScale => BigPenguins ? 1.45f : 1f;
                                                                                                                      
        public static float HareScale => HareLook ? 1.5f : 1f;
        public static float SplashK => BigSplash ? 2f : 1f;
        public static bool PuffLive => SnowPuff && OzWinter.RulesHere;   // 1.6 kit ue16_arctic_backdrop: the same test on level 10 (Rules && Here) + the Unit editor's Arctic floor
        /// <summary>The blast smoke colour on level 10 (null elsewhere: the layer's own colours).</summary>
        public static Color? BlastPuff => PuffLive ? new Color(0.86f, 0.90f, 0.96f) : (Color?)null;
        public const string IglooMatRes = "OpenZ/FX/Winter/Life/M_L10_IglooBlocks";
        public static int HaresDressed, IgloosDressed, DentDecals;

        // ------------------------------------------------------------------ the hare
        static readonly Dictionary<Mesh, Mesh> hareMeshes = new Dictionary<Mesh, Mesh>();
        static Material hareShadowMat; static Mesh flatQuad; static Texture2D blobTex;

        /// <summary>DesertCritters on level 10, each new hare: winter colours on its own vertex colours, and a contact shadow.</summary>
        public static void HareDress(GameObject go)
        {
            if (!HareLook || !go) return;
            foreach (var mf in go.GetComponentsInChildren<MeshFilter>(true))
            {
                var src = mf.sharedMesh; if (!src || !src.isReadable) continue;
                if (!hareMeshes.TryGetValue(src, out var m) || !m) { m = WinterCoat(src, mf.name.StartsWith("Ear")); hareMeshes[src] = m; }
                mf.sharedMesh = m;
            }
            if (!go.transform.Find("HareShadow") && Shadow())
            {
                var s = new GameObject("HareShadow"); s.transform.SetParent(go.transform, false);
                s.transform.localPosition = new Vector3(0f, 0.015f, 0f); s.transform.localScale = new Vector3(0.5f, 1f, 0.62f);
                s.AddComponent<MeshFilter>().sharedMesh = flatQuad;
                var r = s.AddComponent<MeshRenderer>(); r.sharedMaterial = hareShadowMat; r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
            }
            HaresDressed++;
        }

        static Mesh WinterCoat(Mesh src, bool ear)
        {
            var m = Object.Instantiate(src); m.name = src.name + "_winter"; m.hideFlags = HideFlags.DontSave;
            var cs = src.colors; var vs = src.vertices; if (cs.Length != vs.Length) return m;
            var b = src.bounds; bool tipMax = Mathf.Abs(b.max.z) >= Mathf.Abs(b.min.z);
            var o = new Color[cs.Length];
            for (int i = 0; i < cs.Length; i++)
            {
                var c = cs[i]; float l = 0.2126f * c.r + 0.7152f * c.g + 0.0722f * c.b;
                bool eye = l < 0.15f, pink = c.r > 0.9f && c.g < 0.75f && c.b < 0.75f, white = c.r > 0.97f && c.g > 0.97f;
                if (eye || pink || white) { o[i] = c; continue; }
                float g = Mathf.Clamp(0.62f + 0.36f * (l - 0.45f) / 0.45f, 0.6f, 0.97f);   // tan 0.75, cream 0.97, dark back 0.65
                var w = new Color(g * 0.99f, g * 0.995f, g, c.a);
                if (ear)
                {   // the outer 38 % of the ear: the dark tip of the winter coat
                    float tz = tipMax ? Mathf.InverseLerp(b.min.z, b.max.z, vs[i].z) : Mathf.InverseLerp(b.max.z, b.min.z, vs[i].z);
                    if (tz > 0.62f) w = Color.Lerp(w, new Color(0.10f, 0.09f, 0.09f, c.a), Mathf.SmoothStep(0f, 1f, (tz - 0.62f) / 0.12f));
                }
                o[i] = w;
            }
            m.colors = o;
            return m;
        }

        static bool Shadow()
        {
            if (hareShadowMat) return true;
            var t = Resources.Load<Material>(ZodStage.MatPath + "ZodStage_Smoke"); if (!t) return false;
            if (!blobTex) blobTex = Blob();
            if (!flatQuad) flatQuad = Quad();
            hareShadowMat = new Material(t) { hideFlags = HideFlags.DontSave, name = "L10_HareShadow" };
            hareShadowMat.SetTexture("_BaseMap", blobTex); hareShadowMat.SetColor("_BaseColor", new Color(0.16f, 0.20f, 0.30f, 0.55f));
            hareShadowMat.SetFloat("_Cull", 0f); hareShadowMat.renderQueue = 2985;
            return true;
        }

        static Texture2D Blob()
        {
            const int N = 64;
            var tex = new Texture2D(N, N, TextureFormat.RGBA32, true) { name = "L10_HareBlob", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, hideFlags = HideFlags.DontSave };
            var px = new Color32[N * N];
            for (int y = 0; y < N; y++) for (int x = 0; x < N; x++)
                {
                    float u = (x + 0.5f) / N * 2f - 1f, v = (y + 0.5f) / N * 2f - 1f, r2 = u * u + v * v;
                    float a = r2 >= 1f ? 0f : (1f - r2) * (1f - r2);
                    px[y * N + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
                }
            tex.SetPixels32(px); tex.Apply(true, true);
            return tex;
        }

        public static Mesh Quad()
        {
            var m = new Mesh { name = "L10_FlatQuad", hideFlags = HideFlags.DontSave };
            m.vertices = new[] { new Vector3(-0.5f, 0f, -0.5f), new Vector3(-0.5f, 0f, 0.5f), new Vector3(0.5f, 0f, 0.5f), new Vector3(0.5f, 0f, -0.5f) };
            m.uv = new[] { new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(1f, 0f) };
            m.colors = new[] { Color.white, Color.white, Color.white, Color.white };
            m.normals = new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up };
            m.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            m.RecalculateBounds();
            return m;
        }

        // ------------------------------------------------------------------ the igloos
        static Material iglooMat; static bool iglooTried;
        /// <summary>OzL10Life, each igloo it binds: the block-line material (made by menu 10b; missing = the round-2 look).</summary>
        public static void DressIgloo(Transform t)
        {
            if (!IglooBlocks || !t) return;
            if (!iglooMat && !iglooTried) { iglooTried = true; iglooMat = Resources.Load<Material>(IglooMatRes); if (!iglooMat) Debug.LogWarning("[OpenZ] L10 igloo blocks: " + IglooMatRes + " missing (menu OpenZ/L10 The Wall/10b)"); }
            if (!iglooMat) return;
            foreach (var r in t.GetComponentsInChildren<Renderer>(true)) { var ms = r.sharedMaterials; for (int i = 0; i < ms.Length; i++) ms[i] = iglooMat; r.sharedMaterials = ms; }
            IgloosDressed++;
        }

        // ------------------------------------------------------------------ the blast dents
        /// <summary>OpenZFxPlayer.Scorch on level 10: a dent mark on snow instead of the burn decal (true = handled). Ice and water keep the scorch.</summary>
        public static bool DentDecal(Vector3 at, float radius)
        {
            if (DentMarks && OzL10Life.On && OzUeArctic.Snow) return OzUeArctic.ScorchOnSnow(at, radius);   // 1.6 kit ue16_arctic_backdrop: the Unit editor's Arctic floor (never true in a level)
            if (!DentMarks || !OzL10Life.On || !OzWinter.Here) return false;
            var g = ZGame.I;
            if (g && OzL10IceBlast.On && OzL10IceBlast.HoldingIce(at)) return true;   // 1.6 kit l10_owner28: ice cracks there (OzL10IceBlast), no burn decal
            if (g && (OzL10Life.IceTile(g, at.x, at.z) || OzL10Life.OpenWater(g, at.x, at.z))) return false;
            OzL10Dents.Add(at, radius);
            DentDecals++;
            return true;
        }
    }

    /// <summary>Kit l10_u7u8 round 3: the dent marks of blasts on level 10's snow (OzL10LifeR3.DentDecal), drawn each frame, 55-70 s, fading
    /// over the last 15 s, at most 40; turned so the shaded wall is the one on the sun's side; tinted by the day light.</summary>
    public sealed class OzL10Dents : MonoBehaviour
    {
        struct D { public Vector3 p; public float r, age, life; public bool nat; public float yaw, sx, sz, k; public int v; }   // kit snow16_plates: nat = a natural mark (its turn, stretch, strength, picture)
        static OzL10Dents I;
        readonly List<D> list = new List<D>();
        Material mat; Mesh quad; MaterialPropertyBlock mpb; DayNight dn;
        static Texture2D tex;
        public const int Max = 40;
        static readonly int IdBase = Shader.PropertyToID("_BaseColor");

                                                                                                                                                
                                                                                                                                        
                                                                                                                                               
                                                                                                                                              
                                                                                      
        public static bool SnowLit = true;
        public static float MaxR = 1.5f, InnerShade = 0.8f;
        public static readonly Color SnowAlbedo = new Color(232f / 255f, 237f / 255f, 245f / 255f, 1f);
        public static int Merged;

        public static void Add(Vector3 at, float r)
        {
            if (!I) { var go = new GameObject("OzL10Dents"); I = go.AddComponent<OzL10Dents>(); }
            if (OzSnowDents16.Natural) { AddNatural(at, r); return; }   // kit snow16_plates
            float rr = Mathf.Clamp(r * 1.1f, 0.8f, SnowLit ? MaxR : 4f);
            if (SnowLit)
                for (int i = 0; i < I.list.Count; i++)
                {
                    var o = I.list[i]; var dx = o.p.x - at.x; var dz = o.p.z - at.z;
                    float need = (o.r + rr) * 0.95f;
                    if (dx * dx + dz * dz < need * need) { Merged++; return; }                                             // overlaps a living dent: no cluster
                }
            if (I.list.Count >= Max) I.list.RemoveAt(0);
            I.list.Add(new D { p = at, r = rr, life = 55f + Random.value * 15f });
        }
        public static int Count => I ? I.list.Count : 0;
        /// <summary>1.6 kit ue16_arctic_backdrop: every mark off the snow (the Unit editor's CLEAR FIELD / another floor). Level 10 never calls it.</summary>
        public static void Clear() { if (I) I.list.Clear(); }

                                                                                                                                         
                                                                                                                                          
                                                                                                                                       
                                                                                                                                        
                                                                                                                                          
                                                                                                           
        Mesh natQuad; MaterialPropertyBlock natMpb;
        static readonly int IdMainTex = Shader.PropertyToID("_MainTex"), IdTint = Shader.PropertyToID("_Tint"), IdFade = Shader.PropertyToID("_Fade");
        static void AddNatural(Vector3 at, float r)
        {
            float rr = Mathf.Clamp(r * 1.1f, 0.8f, MaxR) * (1f + Random.Range(-1f, 1f) * OzSnowDents16.SizeJitter);
            for (int i = 0; i < I.list.Count; i++)
            {
                var o = I.list[i]; if (!o.nat) continue;
                float dx = o.p.x - at.x, dz = o.p.z - at.z, need = (o.r + rr) * OzSnowDents16.MergeNear;
                if (dx * dx + dz * dz < need * need) { Merged++; return; }
            }
            if (I.list.Count >= Max) I.list.RemoveAt(0);
            I.list.Add(new D
            {
                p = at, r = rr, life = 55f + Random.value * 15f, nat = true, yaw = Random.value * 360f, v = Random.Range(0, OzSnowDents16.Variants),
                sx = 1f + Random.Range(-1f, 1f) * OzSnowDents16.Stretch, sz = 1f + Random.Range(-1f, 1f) * OzSnowDents16.Stretch, k = Random.Range(0.7f, 1f)
            });
            OzSnowDents16.MarksAdded++;
        }

        void DrawNatural()
        {
            float dt = Time.deltaTime; Material m = null;
            for (int i = list.Count - 1; i >= 0; i--)
            {
                var d = list[i]; if (!d.nat) continue;
                d.age += dt;
                if (d.age >= d.life) { list.RemoveAt(i); continue; }
                list[i] = d;
                if (!m) m = OzSnowDents16.MarkMaterial();
                if (!m) continue;
                if (!natQuad) { natQuad = OzL10LifeR3.Quad(); natQuad.name = "L10_SnowMarkQuad"; }
                if (natMpb == null) natMpb = new MaterialPropertyBlock();
                float a = Mathf.SmoothStep(0f, 1f, d.age / 0.35f) * (1f - Mathf.SmoothStep(0f, 1f, (d.age - (d.life - 15f)) / 15f)) * d.k * OzSnowDents16.MarkDark;
                float s = d.r * 2.4f;
                natMpb.SetTexture(IdMainTex, OzSnowDents16.Mark(d.v)); natMpb.SetColor(IdTint, OzSnowDents16.MarkTint); natMpb.SetFloat(IdFade, Mathf.Clamp01(a));
                Graphics.DrawMesh(natQuad, Matrix4x4.TRS(d.p + Vector3.up * 0.05f, Quaternion.Euler(0f, d.yaw, 0f), new Vector3(s * d.sx, 1f, s * d.sz)), m, 0, null, 0, natMpb, ShadowCastingMode.Off, false);
            }
        }

        void Awake() { I = this; }
        void OnDestroy() { if (I == this) I = null; }

        Material litMat; Mesh litQuad; static Texture2D litAlb, litNrm;
        static readonly int IdBaseMap = Shader.PropertyToID("_BaseMap");

        bool ReadyLit()
        {
            if (litMat) return true;
            var sh = Shader.Find("Universal Render Pipeline/Lit"); if (!sh) return false;
            if (!litAlb) MakeLitTex(out litAlb, out litNrm);
            var m = new Material(sh) { hideFlags = HideFlags.DontSave, name = "L10_DentSnow" };
            m.SetTexture(IdBaseMap, litAlb); m.SetColor(IdBase, SnowAlbedo);
            m.SetTexture("_BumpMap", litNrm); m.SetFloat("_BumpScale", 1f); m.EnableKeyword("_NORMALMAP");
            m.SetFloat("_Metallic", 0f); m.SetFloat("_Smoothness", 0.12f);
            m.SetFloat("_SpecularHighlights", 0f); m.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
            m.SetFloat("_EnvironmentReflections", 0f); m.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
            m.SetFloat("_Surface", 1f); m.SetFloat("_Blend", 0f); m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha); m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One); m.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f); m.SetFloat("_Cull", 0f); m.SetShaderPassEnabled("ShadowCaster", false); m.SetShaderPassEnabled("DepthOnly", false);
            m.renderQueue = 2985;
            litMat = m;
            litQuad = OzL10LifeR3.Quad(); litQuad.name = "L10_DentQuad";
            litQuad.tangents = new[] { new Vector4(1, 0, 0, -1), new Vector4(1, 0, 0, -1), new Vector4(1, 0, 0, -1), new Vector4(1, 0, 0, -1) };   // u = +x, v = +z
            if (mpb == null) mpb = new MaterialPropertyBlock();
            return true;
        }

        /// <summary>SnowLit pictures: albedo (white, the floor down to InnerShade; alpha 1 to 1.05 radii, soft to 0 at 1.2) and a tangent-space
        /// normal map of a bowl (depth 0.22 radii) with a raised rim at 1.0 radii. rho in dent radii (the quad's half size is 1.2 radii).</summary>
        static void MakeLitTex(out Texture2D alb, out Texture2D nrm)
        {
            const int N = 128;
            alb = new Texture2D(N, N, TextureFormat.RGBA32, true) { name = "L10_DentSnowA", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, anisoLevel = 4, hideFlags = HideFlags.DontSave };
            nrm = new Texture2D(N, N, TextureFormat.RGBA32, true, true) { name = "L10_DentSnowN", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, anisoLevel = 4, hideFlags = HideFlags.DontSave };
            var pa = new Color[N * N]; var pn = new Color[N * N];
            System.Func<float, float> H = rho =>
                -0.22f * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.05f, 0.92f, rho)))                                // the bowl
                + 0.07f * Mathf.Exp(-Mathf.Pow((rho - 1.0f) / 0.09f, 2f));                                                     // the thrown rim
            for (int y = 0; y < N; y++) for (int x = 0; x < N; x++)
                {
                    float u = (x + 0.5f) / N * 2f - 1f, v = (y + 0.5f) / N * 2f - 1f;
                    float rho = Mathf.Sqrt(u * u + v * v) * 1.2f;
                    float shade = Mathf.Lerp(OzL10Dents.InnerShade, 1f, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.15f, 0.9f, rho)));
                    float a = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(1.08f, 1.19f, rho));
                    pa[y * N + x] = new Color(shade, shade, shade, a);
                    float e = 1e-3f, d = rho > 1e-4f ? (H(rho + e) - H(Mathf.Max(0f, rho - e))) / (2f * e) : 0f;                // dh / drho (radii per radius)
                    float rx = rho > 1e-4f ? u * 1.2f / rho : 0f, ry = rho > 1e-4f ? v * 1.2f / rho : 0f;
                    float gx = d * rx, gy = d * ry;                                                                              // slope per radius
                    var n = new Vector3(-gx * 2.2f, -gy * 2.2f, 1f).normalized; n.z = Mathf.Max(n.z, 0.2f); n.Normalize();
                    if (rho > 1.18f) n = new Vector3(0f, 0f, 1f);
                    pn[y * N + x] = new Color(1f, n.y * 0.5f + 0.5f, n.z * 0.5f + 0.5f, n.x * 0.5f + 0.5f);                    // URP RG-or-AG unpack: x in A (with R = 1), y in G
                }
            alb.SetPixels(pa); alb.Apply(true, true);
            nrm.SetPixels(pn); nrm.Apply(true, true);
        }

        bool Ready()
        {
            if (mat) return true;
            var t = Resources.Load<Material>(ZodStage.MatPath + "ZodStage_Smoke"); if (!t) return false;
            if (!tex) tex = MakeTex();
            mat = new Material(t) { hideFlags = HideFlags.DontSave, name = "L10_DentMark" };
            mat.SetTexture("_BaseMap", tex); mat.SetColor(IdBase, Color.white); mat.SetFloat("_Cull", 0f); mat.renderQueue = 2985;
            quad = OzL10LifeR3.Quad(); mpb = new MaterialPropertyBlock(); dn = FindFirstObjectByType<DayNight>();
            return true;
        }

        void LateUpdate()
        {
            if (list.Count == 0) return;
            DrawNatural();   // kit snow16_plates: the natural marks (the loops below skip them)
            if (list.Count == 0) return;
            if (SnowLit && ReadyLit())
            {
                float ldt = Time.deltaTime;
                for (int i = list.Count - 1; i >= 0; i--)
                {
                    var d = list[i]; if (d.nat) continue; d.age += ldt;
                    if (d.age >= d.life) { list.RemoveAt(i); continue; }
                    list[i] = d;
                    float a = 1f - Mathf.SmoothStep(0f, 1f, (d.age - (d.life - 15f)) / 15f);
                    float s = d.r * 2.4f * (0.8f + 0.2f * Mathf.SmoothStep(0f, 1f, d.age / 0.25f));
                    mpb.SetColor(IdBase, new Color(SnowAlbedo.r, SnowAlbedo.g, SnowAlbedo.b, a));
                    Graphics.DrawMesh(litQuad, Matrix4x4.TRS(d.p + Vector3.up * 0.05f, Quaternion.identity, new Vector3(s, 1f, s)), litMat, 0, null, 0, mpb, ShadowCastingMode.Off, true);
                }
                return;
            }
            if (!Ready()) return;
            float dt = Time.deltaTime;
            var sun = dn ? dn.sun : RenderSettings.sun;
            float sunK = 0f, az = 45f;
            if (sun) { var f = -sun.transform.forward; sunK = sun.intensity * Mathf.Clamp01(f.y) * 0.6f; az = Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg; }
            float light = Mathf.Clamp(RenderSettings.ambientSkyColor.grayscale * 0.9f + sunK, 0.12f, 1f);
            var rot = Quaternion.Euler(0f, az, 0f);
            for (int i = list.Count - 1; i >= 0; i--)
            {
                var d = list[i]; if (d.nat) continue; d.age += dt;
                if (d.age >= d.life) { list.RemoveAt(i); continue; }
                list[i] = d;
                float a = 1f - Mathf.SmoothStep(0f, 1f, (d.age - (d.life - 15f)) / 15f);
                float s = d.r * 2.4f * (0.8f + 0.2f * Mathf.SmoothStep(0f, 1f, d.age / 0.25f));
                mpb.SetColor(IdBase, new Color(light, light, light, a));
                Graphics.DrawMesh(quad, Matrix4x4.TRS(d.p + Vector3.up * 0.05f, rot, new Vector3(s, 1f, s)), mat, 0, null, 0, mpb, ShadowCastingMode.Off, false);
            }
        }

        /// <summary>The dent picture: +V looks at the sun. rho in units of the dent radius (the quad's half size is 1.2 radii).</summary>
        static Texture2D MakeTex()
        {
            const int N = 128;
            var t = new Texture2D(N, N, TextureFormat.RGBA32, true) { name = "L10_DentMark", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, anisoLevel = 4, hideFlags = HideFlags.DontSave };
            var px = new Color[N * N];
            for (int y = 0; y < N; y++) for (int x = 0; x < N; x++)
                {
                    float u = (x + 0.5f) / N * 2f - 1f, v = (y + 0.5f) / N * 2f - 1f;
                    float rho = Mathf.Sqrt(u * u + v * v) * 1.2f; float toSun = rho > 1e-4f ? v / Mathf.Sqrt(u * u + v * v) : 0f;
                    Color c = new Color(1f, 1f, 1f, 0f);
                    System.Func<Color, Color, Color> over = (top, bot) => { float oa = top.a + bot.a * (1f - top.a); if (oa < 1e-5f) return new Color(1f, 1f, 1f, 0f); return new Color((top.r * top.a + bot.r * bot.a * (1f - top.a)) / oa, (top.g * top.a + bot.g * bot.a * (1f - top.a)) / oa, (top.b * top.a + bot.b * bot.a * (1f - top.a)) / oa, oa); };
                    if (rho < 0.95f)
                    {   // the bowl: blue-grey, the wall on the sun's side in shadow
                        float wall = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.3f, 0.9f, rho));
                        float a = 0.16f + 0.36f * wall * Mathf.Clamp01(0.25f + toSun) + 0.06f * (1f - rho);
                        c = over(new Color(0.48f, 0.56f, 0.74f, a * Mathf.SmoothStep(1f, 0f, Mathf.InverseLerp(0.85f, 0.95f, rho))), c);
                    }
                    float ring = Mathf.Exp(-Mathf.Pow((rho - 0.86f) / 0.07f, 2f));
                    c = over(new Color(0.34f, 0.42f, 0.60f, 0.42f * ring * Mathf.Clamp01(0.35f + 0.65f * toSun)), c);          // the inner ring's shade
                    float rim = Mathf.Exp(-Mathf.Pow((rho - 1.02f) / 0.08f, 2f));
                    c = over(new Color(1f, 1f, 1f, 0.55f * rim * Mathf.Clamp01(0.45f + 0.55f * toSun)), c);                    // the lit rim
                    float rimShade = Mathf.Exp(-Mathf.Pow((rho - 1.17f) / 0.08f, 2f)) * Mathf.Clamp01(-toSun);
                    c = over(new Color(0.50f, 0.58f, 0.76f, 0.30f * rimShade), c);                                             // the rim's shadow, far side
                    int cx = x / 5, cy = y / 5; float h = Mathf.Abs(Mathf.Sin(cx * 12.9898f + cy * 78.233f) * 43758.5453f) % 1f;
                    if (h > 0.9f && rho < 0.65f) c = over(new Color(0.30f, 0.32f, 0.37f, 0.38f), c);                         // soot specks
                    px[y * N + x] = c;
                }
            t.SetPixels(px); t.Apply(true, true);
            return t;
        }
    }
}

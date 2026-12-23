                                                                                                                                      
                                                                                                                         
                                                                                                                                      
                                                                                                                                       
                                                     
                                                                                                                                      
                                                                                                                                       
                                                                                                                                         
                                                                                                        
                                                                                                                                         
                                                                                                                       
                                                                                                                            
                                                                                                                                  
                                                                                                                                          
                                                          
using System.Collections.Generic;
using UnityEngine;

namespace OpenZ
{
    public class OzL10Weather : MonoBehaviour
    {
        /// <summary>Switch for all of step U4 (read when the level starts).</summary>
        public static bool On = true;
        /// <summary>The northern lights on clear nights (sky, ice, the light on the snow).</summary>
        public static bool Aurora = true;
        /// <summary>Kit l10_u4 round 3: the northern lights as folded curtains with rays (off = the round-2 picture).</summary>
        public static bool Curtains = true;
        /// <summary>Kit l10_u4 round 3: thin streaks in front of the lens (HIGH, MEDIUM; round 2: 600 soft discs).</summary>
        public static int NearCount = 1600;
        public static OzL10Weather I { get; private set; }
        /// <summary>The weather number now (0 calm .. 1 storm, gusts on top), read by the air and the sound.</summary>
        public static float W => I ? I.wNow : 0f;
                                                                                                                                            
                                                                                                                                            
                                                                                                                                           
                                                                                                                                          
                                                                                                                                        
                                                                                                                                        
                                                                                                       
        public static bool CalmLight = true;
        /// <summary>The storm strength for the air and the light: without the gust while CalmLight is on.</summary>
        public static float WCalm => I ? (CalmLight ? I.w : I.wNow) : 0f;
        public static float WindSpeed => I ? I.windSpeed : 2f;
                                                                                                                                         
        public static Vector2 WindDir = new Vector2(0.8f, -0.6f);

        // ---- schedule (seconds of weather time; the numbers of TECHNIQUES 1)
        public static float StormFirstAfter = 120f, StormFirstSpread = 150f, StormGapMin = 200f, StormGapMax = 360f, StormMin = 60f, StormMax = 90f, StormLead = 20f;
        public static float SnowSpellMin = 40f, SnowSpellMax = 120f, ClearSpellMin = 50f, ClearSpellMax = 160f, LightSnow = 0.55f;
        public static float StormEase = 30f, SnowEase = 20f;
        public static float StormSunDim = 0.3f;                                   // kit l10_u4 round 3
        public static Color StormAir = new Color(0.80f, 0.86f, 0.94f);                                                                 
        public static float AuroraGround = 0.40f;                                                                                    
        public static int[] FarCount = { 30000, 15000, 6000 };
        public const string IdLow = "amb_l10_wind_low", IdWhistle = "amb_l10_wind_whistle", IdGust = "amb_l10_wind_gust";

        struct Spell { public float a, b; public int kind; }   // kind 1 light snow, 2 storm
        readonly List<Spell> plan = new List<Spell>();
        int firstPossible;
        string region;
        bool regional;
        public float LightSnowAmount => region == "L12" ? .75f * LightSnow : LightSnow;
        public static float Snowfall => I ? I.snow : 0f;
        public static float FirstSquall => I ? I.FirstStorm() : -1f;
        float time, w, wNow, snow, windSpeed = 2f, fall = 0.8f, gustPrev, lastGust = -99f;
        float forceUntil = -1f, forceW, forceSnow;
        Vector3 off;
        int seed;
        Material skyMat, oldSky, farMat, nearMat, driftMat;
        GameObject far, near, drift;
        DayNight dn; RtsCamera rts;
        public int StormsStarted { get; private set; }
        int lastStormIdx = -1;

        static readonly int IdCenter = Shader.PropertyToID("_OzL10SnowCenter"), IdOff = Shader.PropertyToID("_OzL10SnowOff"), IdWx = Shader.PropertyToID("_OzL10Wx"),
            IdWind = Shader.PropertyToID("_OzL10WindDir"), IdAur = Shader.PropertyToID("_OzL10Aurora"), IdAurTex = Shader.PropertyToID("_OzL10AuroraTex"),
            IdAurRamp = Shader.PropertyToID("_OzL10AuroraRamp"), IdDrift = Shader.PropertyToID("_OzL10DriftTex"), IdCurt = Shader.PropertyToID("_OzL10AurCurtains");
        const string Res = "OpenZ/FX/Winter/Weather/";

        void Awake() { I = this; }

        void Start()
        {
            seed = ZGame.I ? ZGame.I.seed : 1;
            region = ZGame.I ? ZGame.I.level : null;
            regional = OzFrontier.Polar(region);
            if (regional) seed ^= region == "L09" ? 0x9313 : region == "L11" ? 0x1175 : 0x12d3;
            RockMaskBakes = 0;   // kit l10_polish_life
            BuildPlan(seed);
            dn = FindFirstObjectByType<DayNight>();
            int q = Mathf.Clamp(OzQuality.Level, 0, 2);
            farMat = Resources.Load<Material>(Res + "M_L10SnowFar"); nearMat = Resources.Load<Material>(Res + "M_L10SnowNear"); driftMat = Resources.Load<Material>(Res + "M_L10Spindrift");
            if (farMat) far = Layer("OzL10SnowFar", BuildFlakes(FarCount[q], seed * 31 + 7), farMat);
            if (nearMat && q < 2) near = Layer("OzL10SnowNear", BuildFlakes(NearCount, seed * 31 + 11), nearMat);   // kit l10_u4 round 3: NearCount
            if (driftMat && q == 0) drift = Layer("OzL10Spindrift", BuildSheets(60, seed * 31 + 13), driftMat);
            OzL10TexKeeper.Bind(IdAurTex, Resources.Load<Texture2D>(Res + "T_Aurora_Curtains"));   /* 1.6 kit l10_tex_keeper */
            OzL10TexKeeper.Bind(IdAurRamp, Resources.Load<Texture2D>(Res + "T_Aurora_Ramp"));   /* 1.6 kit l10_tex_keeper */
            OzL10TexKeeper.Bind(IdDrift, Resources.Load<Texture2D>(Res + "T_Spindrift_Sheet"));   /* 1.6 kit l10_tex_keeper */
            // These levels have their own horizon and light direction.
            if (!regional) skyMat = Resources.Load<Material>(Res + "M_L10Sky");
            if (skyMat) { oldSky = RenderSettings.skybox; skyMat = new Material(skyMat) { hideFlags = HideFlags.DontSave }; RenderSettings.skybox = skyMat; }
            Debug.Log($"[OzL10Weather] live: {plan.Count} spells, first storm at {FirstStorm():0} s, flakes {FarCount[q]} far{(near ? " + " + NearCount + " near" : "")}{(drift ? " + 60 spindrift sheets" : "")}, NIGHT & RAIN {(OzWeather.Enabled ? "ON" : "OFF")}, seed {seed}");
        }

        void OnDestroy()
        {
            if (I == this) I = null;
            if (oldSky) RenderSettings.skybox = oldSky;
            if (skyMat) Destroy(skyMat);
            void FreeLayer(GameObject go)
            {
                if (go && go.TryGetComponent<MeshFilter>(out var mf) && mf.sharedMesh)
                    Destroy(mf.sharedMesh);
            }
            FreeLayer(far); FreeLayer(near); FreeLayer(drift);
            Shader.SetGlobalVector(IdRockOn, Vector4.zero); if (rockMask) Destroy(rockMask);   // kit l10_owner28b
            Shader.SetGlobalVector(IdDriftFix, Vector4.zero);   // FIX3
            Shader.SetGlobalVector(IdWx, Vector4.zero); Shader.SetGlobalVector(IdAur, Vector4.zero);
            var ad = AudioDirector.I;
            if (ad) foreach (var k in new[] { "wx10:low", "wx10:whistle" }) if (ad.LoopActive(k)) ad.StopLoop(k, 0.5f);
        }

        GameObject Layer(string name, Mesh m, Material mat)
        {
            var go = new GameObject(name) { hideFlags = HideFlags.DontSave }; go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = m;
            var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = mat;
            if (regional && (mat == farMat || mat == nearMat))
            {
                // Keep L10's authored presets intact. Render these small flakes
                // against the lighter regional sky and brighter snow.
                var props = new MaterialPropertyBlock();
                props.SetVector("_Alpha",mat==farMat?new Vector4(.32f,.54f,1.08f,1):new Vector4(.19f,.32f,1f,1f));
                if(mat==farMat)props.SetVector("_Size",new Vector4(.29f,.48f,3.3f,8.5f));
                r.SetPropertyBlock(props);
            }
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
            r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off; r.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
            return go;
        }

        internal static Mesh BuildFlakes(int n, int s)                                                                                                                                    
        {
            var r = new System.Random(s);
            var v = new Vector3[n * 4]; var c = new Vector4[n * 4]; var sd = new Vector4[n * 4]; var ix = new int[n * 6];
            Vector2[] k = { new Vector2(-0.5f, -0.5f), new Vector2(0.5f, -0.5f), new Vector2(0.5f, 0.5f), new Vector2(-0.5f, 0.5f) };
            for (int i = 0; i < n; i++)
            {
                float cell = (float)r.NextDouble(), rank = (float)r.NextDouble();
                var seedV = new Vector4((float)r.NextDouble(), (float)r.NextDouble(), (float)r.NextDouble(), (float)r.NextDouble());
                for (int j = 0; j < 4; j++) { c[i * 4 + j] = new Vector4(k[j].x, k[j].y, cell, rank); sd[i * 4 + j] = seedV; }
                ix[i * 6] = i * 4; ix[i * 6 + 1] = i * 4 + 2; ix[i * 6 + 2] = i * 4 + 1; ix[i * 6 + 3] = i * 4; ix[i * 6 + 4] = i * 4 + 3; ix[i * 6 + 5] = i * 4 + 2;
            }
            var m = new Mesh { name = "OzL10Flakes_" + n, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32, hideFlags = HideFlags.DontSave };
            m.vertices = v; m.SetUVs(0, c); m.SetUVs(1, sd); m.SetTriangles(ix, 0, false);
            m.bounds = new Bounds(Vector3.zero, Vector3.one * 100000f);
            return m;
        }

        /// <summary>Spindrift sheets: 20-40 m along the wind, 6-12 m wide, 0.2-1.5 m up, tilted 5-15 deg; a 4 x 3 grid each so the ends fade over 3 m.</summary>
        static Mesh BuildSheets(int n, int s)
        {
            var r = new System.Random(s);
            var v = new List<Vector3>(); var c = new List<Vector4>(); var ix = new List<int>();
            Vector3 wd = new Vector3(WindDir.x, 0, WindDir.y).normalized, pd = new Vector3(-wd.z, 0, wd.x);
            for (int i = 0; i < n; i++)
            {
                float L = 20f + 20f * (float)r.NextDouble(), Wd = 6f + 6f * (float)r.NextDouble(), h = 0.2f + 1.3f * (float)r.NextDouble();
                float tilt = Mathf.Tan((5f + 10f * (float)r.NextDouble()) * Mathf.Deg2Rad) * (r.Next(2) == 0 ? 1 : -1);
                float sx = (float)r.NextDouble(), sz = (float)r.NextDouble();
                float[] al = { -L / 2, -L / 2 + 3f, L / 2 - 3f, L / 2 }, af = { 0, 1, 1, 0 }, ac = { -Wd / 2, 0, Wd / 2 }, cf = { 0.3f, 1, 0.3f };
                int b = v.Count;
                for (int y = 0; y < 3; y++) for (int x = 0; x < 4; x++)
                    {
                        v.Add(wd * al[x] + pd * ac[y] + Vector3.up * (Mathf.Clamp(al[x] * tilt * 0.08f, -0.5f, 0.5f)));
                        c.Add(new Vector4(sx, sz, h, af[x] * cf[y]));
                    }
                for (int y = 0; y < 2; y++) for (int x = 0; x < 3; x++) { int q = b + y * 4 + x; ix.AddRange(new[] { q, q + 4, q + 1, q + 1, q + 4, q + 5 }); }
            }
            var m = new Mesh { name = "OzL10Spindrift", hideFlags = HideFlags.DontSave };
            m.SetVertices(v); m.SetUVs(0, c); m.SetTriangles(ix, 0, false);
            m.bounds = new Bounds(Vector3.zero, Vector3.one * 100000f);
            return m;
        }

        // ---------------------------------------------------------------------------------------------------- schedule
        void BuildPlan(int s)
        {
            var r = new System.Random(s ^ 0x2C10A7);
            float R(float a, float b) => a + (b - a) * (float)r.NextDouble();
            // Start with a clear view of the routes. The warm spring has
            // lighter showers between squalls, the high pass has longer ones.
            bool spring = region == "L12", station = region == "L11";
            float t = regional ? (spring ? R(29f,44f) : station ? R(22f,38f) : R(13f,25f)) : R(20f, 70f);
            while (t < 7200f) { float len = spring ? R(32f,59f) : R(SnowSpellMin, SnowSpellMax); plan.Add(new Spell { a = t, b = t + len, kind = 1 }); t += len + R(ClearSpellMin, ClearSpellMax); }
            t = regional ? (spring ? R(139f,194f) : station ? R(97f,146f) : R(116f,169f))
                         : StormFirstAfter + StormLead + R(0f, StormFirstSpread);
            while (t < 7200f) { float len = spring ? R(42f,63f) : R(StormMin, StormMax); plan.Add(new Spell { a = t, b = t + len, kind = 2 }); t += len + R(StormGapMin, StormGapMax); }
            plan.Sort((a,b) => (a.a - (a.kind==2?StormLead:0f)).CompareTo(b.a - (b.kind==2?StormLead:0f)));
        }

        float FirstStorm() { foreach (var p in plan) if (p.kind == 2) return p.a; return -1f; }

        void Targets(float t, out float wT, out float snowT)
        {
            wT = 0f; snowT = 0f;
            while (firstPossible < plan.Count && plan[firstPossible].b <= t) firstPossible++;
            for (int i = firstPossible; i < plan.Count; i++)
            {
                var p = plan[i];
                if (t < p.a - (p.kind == 2 ? StormLead : 0f)) break;
                if (p.kind == 2 && t >= p.a - StormLead && t < p.b) { wT = 1f; if (t >= p.a) { snowT = 1f; if (lastStormIdx != i) { lastStormIdx = i; StormsStarted++; } } }
                else if (p.kind == 1 && t >= p.a && t < p.b) snowT = Mathf.Max(snowT, LightSnowAmount);
            }
        }

        /// <summary>Tests and pictures: hold the weather at (storm w, snowfall) for some seconds (instant = jump there now).</summary>
        public static void Force(float stormW, float snowAmount, float seconds, bool instant)
        {
            if (!I) return;
            I.forceW = stormW; I.forceSnow = snowAmount; I.forceUntil = I.time + seconds;
            if (instant) { I.w = stormW; I.snow = snowAmount; }
        }

        // ---------------------------------------------------------------------------------------------------- every frame
                                                                                                                                                
        // l10_owner28 needs the camera depth picture, which the HIGH quality exe does not give the transparent queue, so the streaks still ran
        // over the rocks there. Baked once when the map is there: 1 on every impassable tile (rocks, cliffs, the walls) and under every
        // building, grown by one tile (2 m), bilinear; the spindrift shader multiplies its alpha by (1 - mask). One texel a tile.
        static readonly int IdRock = Shader.PropertyToID("_OzL10RockMask"), IdRockOn = Shader.PropertyToID("_OzL10RockMaskOn");
        Texture2D rockMask; public static int RockTiles;
                                                                                                                                                   
                                                                                                                                                
                                                                                                                                          
                                                                                                                                                
                                                                                                                                                         
        public static bool RockMaskItems = true;
                                                                                                                                                  
        public static bool DriftCalm = true;
                                                                                                                                       
                                                                                                                    
                                                                                                                                             
                                                                                                                                          
                                                                                                                                          
                                                                                                                                             
        public static float DriftEase = 6f, DriftDarkKeep = 0.9f, DriftDarkFrom = 0.8f;
        static readonly int IdDriftFix = Shader.PropertyToID("_OzL10DriftFix");
        float driftK;
        public static int RockMaskBakes;
        int maskSig; float maskCheckT;
        static bool MaskItem(OpenZ.Sim.ZObject o) => o != null && !o.Destroyed && RockMaskItems &&
            (o.Kind == OpenZ.Sim.ZKind.Cannon || o.Kind == OpenZ.Sim.ZKind.MapItem && (o.Type == "rock" || o.Type == "map_object2"));
        static int MaskSignature()
        {
            var g = ZGame.I; if (!g || g.World == null) return 0;
            int n = 17; foreach (var o in g.World.Objects) if (MaskItem(o) || o != null && o.Kind == OpenZ.Sim.ZKind.Building && !o.Destroyed) n = n * 31 + o.Id + 1;
            return n;
        }
        void BakeRockMask()
        {
            var g = ZGame.I; if (!g || g.World == null || g.World.Map == null) return;
            var map = g.World.Map; int W = map.width, H = map.height;
            var solid = new bool[W * H];
            for (int y = 0; y < H; y++) for (int x = 0; x < W; x++) if (map.ClassAt(x, y) == OpenZ.Sim.ZClass.Impassable) solid[y * W + x] = true;
            foreach (var o in g.World.Objects)
            {
                if (o == null || o.Destroyed) continue;
                if (o.Kind == OpenZ.Sim.ZKind.Building)
                {
                    for (int y = o.LocY >> 4; y <= (o.LocY + o.HeightPix - 1) >> 4; y++) for (int x = o.LocX >> 4; x <= (o.LocX + o.WidthPix - 1) >> 4; x++) if (x >= 0 && y >= 0 && x < W && y < H) solid[y * W + x] = true;
                }
                else if (MaskItem(o))
                {   // kit l10_polish_life: rocks (three tiles), big pines, guns
                    int tx0 = o.LocX >> 4, ty0 = o.LocY >> 4;
                    int tx1 = Mathf.Max(tx0, (o.LocX + Mathf.Max(16, o.WidthPix) - 1) >> 4);
                    int ty1 = o.Kind == OpenZ.Sim.ZKind.MapItem && o.Type == "rock" ? ty0 + 2 : Mathf.Max(ty0, (o.LocY + Mathf.Max(16, o.HeightPix) - 1) >> 4);
                    for (int y = ty0; y <= ty1; y++) for (int x = tx0; x <= tx1; x++) if (x >= 0 && y >= 0 && x < W && y < H) solid[y * W + x] = true;
                }
            }
            maskSig = MaskSignature(); RockMaskBakes++;
            if (rockMask) { Destroy(rockMask); rockMask = null; }   // kit l10_polish_life: a re-bake (the old one is not readable after Apply)
            var px = new byte[W * H]; RockTiles = 0;
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    bool on = false;
                    for (int dy = -1; dy <= 1 && !on; dy++) for (int dx = -1; dx <= 1 && !on; dx++) { int xx = x + dx, yy = y + dy; on = xx < 0 || yy < 0 || xx >= W || yy >= H || solid[yy * W + xx]; }
                    if (on) { px[y * W + x] = 255; RockTiles++; }
                }
            rockMask = new Texture2D(W, H, TextureFormat.R8, false, true) { name = "OzL10RockMask", filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave };
            rockMask.SetPixelData(px, 0); rockMask.Apply(false, true);
            Shader.SetGlobalTexture(IdRock, rockMask); Shader.SetGlobalVector(IdRockOn, new Vector4(1f, 0.5f / W, 0.5f / H, 0f));   // y z: uv per metre (tile 2 m)
            if (RockMaskBakes <= 1) Debug.Log($"[OzL10Weather] spindrift rock mask (kit l10_owner28b{(RockMaskItems ? " + l10_polish_life: rock items, big pines, guns" : "")}): {RockTiles} of {W * H} tiles masked (impassable + buildings, +1 tile)");
        }

        void LateUpdate()
        {
            if (!rockMask && drift) BakeRockMask();   // kit l10_owner28b: once, when the map is there
            else if (RockMaskItems && drift && rockMask && (w > .1f || driftK > .001f) && (maskCheckT -= Time.deltaTime) <= 0f) { maskCheckT = 0.5f; if (MaskSignature() != maskSig) BakeRockMask(); }   // kit l10_polish_life: a rock / gun / building gone -> bake again
            float dt = Time.deltaTime;
            time += dt;
            bool allowed = On && OzWeather.Enabled;
            float wT, snowT;
            if (time < forceUntil) { wT = forceW; snowT = forceSnow; } else Targets(time, out wT, out snowT);
            if (!allowed) { wT = 0f; snowT = 0f; }
            float slow = allowed ? 1f : 10f;
            w = Mathf.MoveTowards(w, wT, dt * slow / StormEase);
            snow = Mathf.MoveTowards(snow, snowT, dt * slow / SnowEase);
            float g = Mathf.PerlinNoise(time * 0.23f, seed * 0.013f + 3.7f);
            float gust = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.55f, 0.85f, g));
            wNow = Mathf.Clamp01(w * (0.85f + 0.3f * gust));
            windSpeed = Mathf.Lerp(2f, 15f, wNow);
            fall = Mathf.Lerp(0.8f, 3.0f, wNow);
            off += new Vector3(WindDir.x * windSpeed, -fall, WindDir.y * windSpeed) * dt;
            if (!rts) { var cam = Camera.main; if (cam) rts = cam.GetComponent<RtsCamera>(); }
            Vector3 focus = rts ? rts.focus : (Camera.main ? Camera.main.transform.position + Camera.main.transform.forward * 60f : Vector3.zero);
            if(regional && rts && !rts.isActiveAndEnabled)
            {
                                                                                
                                                                               
                var q=rts.transform;
                float r=Mathf.Clamp(q.position.y/Mathf.Max(.08f,-q.forward.y),8f,135f);
                focus=q.position+q.forward*r;
                focus.y=0f;
            }
            Shader.SetGlobalVector(IdCenter, focus);
            Shader.SetGlobalVector(IdOff, new Vector4(off.x, off.y, off.z, time));
            Shader.SetGlobalVector(IdWx, new Vector4(wNow, snow, windSpeed, fall));
            Shader.SetGlobalVector(IdWind, new Vector4(WindDir.x, 0f, WindDir.y, 0f));
            if (far && far.activeSelf != (snow > 0.003f)) far.SetActive(snow > 0.003f);
            if (near && near.activeSelf != (snow > 0.003f)) near.SetActive(snow > 0.003f);
            if (DriftCalm)
            {                                                                                                                              
                                                                                                                                               
                                                                                                                                                
                                                                                                                                                 
                                                                                                                                                 
                                                                                                                                            
                float tgt = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.3f, 0.8f, w));
                driftK = Mathf.MoveTowards(driftK, tgt, dt / Mathf.Max(0.1f, DriftEase));
                if (drift) { bool on = drift.activeSelf ? driftK > 0.005f || w > 0.28f : w > 0.32f; if (on != drift.activeSelf) drift.SetActive(on); }
                Shader.SetGlobalVector(IdDriftFix, new Vector4(1f, driftK, DriftDarkKeep, DriftDarkFrom));
            }
            else
            {
                Shader.SetGlobalVector(IdDriftFix, Vector4.zero);
                if (drift) drift.SetActive(wNow > 0.3f);
            }

            // light: DayNight has set this frame's sun and ambient in Update; the arctic tints and the storm go over them (never accumulate)
            float tod = dn ? dn.timeOfDay : 0.08f;
            float night = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0.40f, 0.52f, tod)) * (1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0.84f, 0.92f, tod)));
            float golden = Mathf.Max(Bump(tod, 0.31f, 0.09f), Bump(tod, 0.91f, 0.07f));
            float aur = Aurora && On ? night * (1f - wNow) * (1f - 0.7f * snow) : 0f;
            Shader.SetGlobalVector(IdAur, new Vector4(aur, night, time, AuroraGround));
            Shader.SetGlobalFloat(IdCurt, Curtains ? 1f : 0f);   // kit l10_u4 round 3
            if (!On) return;
            var sun = dn ? dn.sun : RenderSettings.sun;
            float wL = CalmLight ? w : wNow;
            if (regional)
            {
                // Keep the map's own sunrise and aurora. The sky and land
                // receive this same slowly varying storm weight.
                // Applied in LightClock so a camera resampling DayNight uses the same exposure.
                Sound(gust);
                return;
            }                                                                                                                   
            if (sun)
            {
                sun.color = Color.Lerp(sun.color, new Color(1.0f, 0.66f, 0.50f), golden * 0.55f);             // arctic dusk: a low pink-orange sun
                sun.intensity *= 1f - StormSunDim * wL;                                                     // the storm dims the sun (kit l10_u4 round 3: 0.3, was 0.5)
            }
            Color grey = StormAir * Mathf.Lerp(1f, 0.3f, night);   // kit l10_u4 round 3: blue-white storm air (round 2: grey 0.66 0.71 0.75)
            RenderSettings.ambientSkyColor = Color.Lerp(Color.Lerp(RenderSettings.ambientSkyColor, new Color(0.46f, 0.42f, 0.66f), golden * 0.45f), grey, wL * 0.55f)
                                             + new Color(0.10f, 0.55f, 0.32f) * (0.06f * aur);         // the green of the lights on a clear night
            RenderSettings.ambientEquatorColor = Color.Lerp(RenderSettings.ambientEquatorColor, grey * 0.9f, wL * 0.5f);
            RenderSettings.fogColor = Color.Lerp(RenderSettings.fogColor, grey, wL * 0.7f);
            if (skyMat && golden > 0.01f)
            {   // arctic dusk / dawn sky: a warm pink horizon under a violet-blue top (DayNight has set its colours this frame)
                skyMat.SetColor("_Horizon", Color.Lerp(skyMat.GetColor("_Horizon"), new Color(1.0f, 0.70f, 0.58f), golden * 0.75f));
                skyMat.SetColor("_SkyTop", Color.Lerp(skyMat.GetColor("_SkyTop"), new Color(0.36f, 0.40f, 0.68f), golden * 0.6f));
                RenderSettings.fogColor = Color.Lerp(RenderSettings.fogColor, new Color(0.92f, 0.70f, 0.66f), golden * 0.5f);
            }
            var cm = Camera.main; if (cm) cm.backgroundColor = RenderSettings.fogColor;
            Sound(gust);
        }

        static float Bump(float t, float c, float wd) => Mathf.Clamp01(1 - Mathf.Abs(t - c) / wd);

        void Sound(float gust)
        {
            var ad = AudioDirector.I; if (!ad) return;
            bool ok = OzWeather.Enabled;
            Vector3 lp = Camera.main ? Camera.main.transform.position : Vector3.zero;
            float low = ok ? 0.18f + 0.82f * wNow : 0f, whistle = ok ? Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.35f, 1f, wNow)) * (0.7f + 0.3f * gust) : 0f;
            Loop(ad, "wx10:low", IdLow, low, 0.9f + 0.15f * wNow, lp);
            Loop(ad, "wx10:whistle", IdWhistle, whistle, 0.95f + 0.1f * gust, lp);
            if (ok && gust > 0.8f && gustPrev <= 0.8f && wNow > 0.45f && time - lastGust > 7f && AudioDirector.Has(IdGust)) { ad.Play(IdGust, lp, -1, 0.6f + 0.4f * wNow, 1f); lastGust = time; }
            gustPrev = gust;
        }

        static void Loop(AudioDirector ad, string key, string id, float vol, float pitch, Vector3 pos)
        {
            if (!AudioDirector.Has(id)) return;
            if (vol > 0.004f) { if (!ad.LoopActive(key)) ad.StartLoop(key, id, pos, null, vol, pitch); else ad.SetLoop(key, vol, pitch, pos); }
            else if (ad.LoopActive(key)) ad.StopLoop(key, 2f);
        }
    }
}

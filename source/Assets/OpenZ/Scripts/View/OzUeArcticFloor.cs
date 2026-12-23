                                                                                                                                  
// The Unit editor's Arctic floor, the part that stands in the scene: level 10's snow ground over the playground's 320 x 200 m field.
using System.Text;
using UnityEngine;
using UnityEngine.Rendering;

namespace OpenZ
{
                 
                                                                                                                               
                            
                                                                                                                                       
                                                                                                                                    
                                                                                                                                         
                                                                                                                       
                                                                                                                                      
                                                                                                                              
                                                                                                                               
                                                                                                                                      
                                                                                                                                    
                                                                                                                                    
                                                                                                                       
                                                                                                                                         
                                                                             
                                                                                                                                     
                                                                                   
               
                                                                                                                                        
                  
    [DefaultExecutionOrder(-25)]
    public sealed class OzUeArcticFloor : MonoBehaviour
    {
        public const string MatRes = "OpenZ/UnitEditor/M_UeArcticSnow", LinesRes = "OpenZ/UnitEditor/OzUeArcticLines", SnowShader = "OpenZ/L10Snow", LinesShader = "OpenZ/UeArcticLines";
        public const string WeatherRes = "OpenZ/FX/Winter/Weather/";
        /// <summary>The trail picture's and the dense mesh's rectangle (m): the field (x 0..320, z -200..0) + 8 m west / east, 5 m south / north.</summary>
        public const float X0 = -8f, Z0 = -205f, W = 336f, D = 210f;
        public const int ChunksX = 16, ChunksZ = 10, ChunkCells = 60;
        public const float ChunkM = 21f, CellM = ChunkM / ChunkCells;
        /// <summary>The frame round the pieces: 2 cm lower, lapping 0.5 m under them (no crack at the joint).</summary>
        public const float FrameDrop = 0.02f, FrameLap = 0.5f, LinesLift = 0.03f;
                                                                                                                                         
                                                                                                                                        
        // this floor's runtime material copy only (Shaders/OzL10Snow.shader unchanged; level 10 untouched):
        //   _GroundPaint by _EnvRect  the albedo (1 = the white snow as before; roads about x 0.93, patches about x 0.95 (slightly
        //                             warm), in level 10's packed hue measured in its own ground paint; the drifts' soft blue shade);
        //   _SnowDepth                0 road, 0.5 patch, 1 deep: the trench depth with SNOW COVER DEEP;
        //   _WarpTex + _WarpOn 1      (role 0) B = height: a low berm along every road and patch edge (crest 8 cm
        //                             1.1 m into the deep snow, 0 again 4.75 m from the edge), all else y 0; only inside the
        //                             pieces' rectangle less 1 m (the flat frame quad never stands over them); R G 0.5 = no bend of the paint.
        // _ShoreNew gets the relief picture too: the shader reads _WarpTex with _ShoreNew's sampler (so: clamped, filtered); _ShoreNew itself
        // is read only with _ShoreOn 1 (0 on this material). Every pattern fades to plain white in the rectangle's outer 40 m; past it the
        // clamped edge is the floor as before. Roads, patches and the deep snow lie at y 0 (units, floor lines,
        // snow marks, scorch decals and track ribbons as before); only on a berm's crest a unit stands up to 8 cm sunk in.
        public const string PaintRes = "OpenZ/UnitEditor/T_UeArcticPaint", DepthRes = "OpenZ/UnitEditor/T_UeArcticDepth", ReliefRes = "OpenZ/UnitEditor/T_UeArcticRelief";
        public const float RX0 = -160f, RZ0 = -300f, RW = 640f, RD = 400f;
                                                                                                                                         
                                                                                             
        public static readonly Vector3 ReliefLook = new Vector3(150f, 0f, -123.17f), ReliefDriveFrom = new Vector3(150f, 0f, -157.17f), ReliefDriveTo = new Vector3(150f, 0f, -99.17f);
        /// <summary>Checks: the relief is on the floor now; its state in words; times put on / taken off.</summary>
        public static bool ReliefShown { get; private set; }
        public static string ReliefState = "not set";
        public static int ReliefOn, ReliefOff;
        static readonly int IdPaint = Shader.PropertyToID("_GroundPaint"), IdEnv = Shader.PropertyToID("_EnvRect"), IdWarp = Shader.PropertyToID("_WarpTex"),
            IdWarpOn = Shader.PropertyToID("_WarpOn"), IdShoreNew = Shader.PropertyToID("_ShoreNew");
        Texture2D paintTex, depthTex, reliefTex; int reliefWanted = -1; bool reliefWarned;
        /// <summary>Snowfall: seconds from none to level 10's light snowfall; the wind bed's volume and pitch (OzL10Weather.Sound in calm air).</summary>
        public const float FallEase = 3f, WindVolume = 0.18f, WindPitch = 0.9f, CalmWind = 2f, CalmFall = 0.8f;
        const string WindKey = "ue_arctic:wind";

        public static OzUeArcticFloor I { get; private set; }
        /// <summary>Checks: the snow floor stands; why not; shows, hides, trail pictures made, flakes in the far / near layer.</summary>
        public static bool Shown { get; private set; }
        public static string State = "not made";
        public static int Shows, Hides, TrailHosts, FlakesFar, FlakesNear;

        static readonly int IdBase = Shader.PropertyToID("_BaseColor"), IdDepth = Shader.PropertyToID("_SnowDepth"),
            IdTrail = Shader.PropertyToID("_OzL10Trail"), IdRect = Shader.PropertyToID("_OzL10TrailRect"), IdTx = Shader.PropertyToID("_OzL10TrailTx"),
            IdCenter = Shader.PropertyToID("_OzL10SnowCenter"), IdOff = Shader.PropertyToID("_OzL10SnowOff"), IdWx = Shader.PropertyToID("_OzL10Wx"), IdWind = Shader.PropertyToID("_OzL10WindDir"),
            IdC1 = Shader.PropertyToID("_C1"), IdC2 = Shader.PropertyToID("_C2"), IdIceOld = Shader.PropertyToID("_OzL10TrailIceOld");

        // held for the whole run (a Resources asset someone holds is never swept: the level 10 lesson of View/OzL10TexKeeper.cs)
        static Material srcMat, farSrc, nearSrc; static Shader linesSh;

        OzUnitEditor ed; MeshRenderer quad; Camera cam; RtsCamera rts;
        Material mat, linesMat; GameObject root, lines, far, near; Mesh chunkMesh, frameMesh, linesMesh, farMesh, nearMesh;
        OzL10Trails trails;
        bool shown, failed, subscribed, fallGlobals;
        int coverShown = -1; float dimShown = -1f, fallNow, fallTime, lastHollowT = -9f; Vector3 fallOff, lastHollowAt; Color nightShown;

        /// <summary>View/OzUeFloor.cs Init: the Arctic floor's driver on the editor's root (one per visit); quad = the code-drawn floor.</summary>
        public static void Attach(OzUnitEditor editor, MeshRenderer floorQuad)
        {
            if (!OzUeArctic.On || !editor) return;
            var a = editor.GetComponent<OzUeArcticFloor>();
            if (!a) a = editor.gameObject.AddComponent<OzUeArcticFloor>();
            a.ed = editor; a.quad = floorQuad;
        }

        void Awake()
        {
            if (I && I != this) { Destroy(this); return; }
            I = this; Shown = false; State = "waiting (another background)";
        }

        void OnDestroy()
        {
            if (I != this) return;
            if (shown) Hide();
            I = null; Shown = false; State = "not made";
            ReliefShown = false; ReliefState = "not set"; paintTex = depthTex = reliefTex = null;   // kit ue16_arctic_floor_relief: Resources pictures (assets: never destroyed), held by nothing now
            if (root) Destroy(root);
            if (mat) Destroy(mat);
            if (linesMat) Destroy(linesMat);
            foreach (var m in new[] { chunkMesh, frameMesh, linesMesh, farMesh, nearMesh }) if (m) Destroy(m);
        }

        // ------------------------------------------------------------------------------------------------ every frame
        void Update()
        {
            bool want = OzUeArctic.Snow && !failed;
            if (want && !shown) Show(); else if (!want && shown) Hide();
            if (!shown) return;

            // SNOW COVER
            bool tw = OzUeArctic.TrailsWanted;
            if (tw && !trails) TrailsOn(); else if (!tw && trails) TrailsOff();
            int rw = OzUeArctic.Relief ? 1 : 0;                                                       // kit ue16_arctic_floor_relief
            if (rw != reliefWanted) { reliefWanted = rw; Relief(rw == 1); coverShown = -1; }
            int cover = OzUeArctic.Cover;
            if (cover != coverShown)
            {   // level 10's depth picture (L10_snow_depth: 1 deep, 0.5 packed, 0 road) as one value over the whole field;
                // kit ue16_arctic_floor_relief: DEEP (and OFF, where nothing is pressed) = the baked picture (roads 0, patches 0.5, deep snow 1)
                coverShown = cover;
                mat.SetTexture(IdDepth, cover == OzUeArctic.CoverPacked ? Texture2D.blackTexture : ReliefShown && depthTex ? depthTex : Texture2D.whiteTexture);
            }
            // Level 10's snow shader draws no trench shade on ground pressed lower than y -0.2 m (its ground under the ice crossings: _OzL10TrailIceOld 0).
            // This floor lies at y 0 and a tank's trench is 0.27 m deep, so the rule would wipe the shade off every trench bottom: here
            // the rule is off (the global 1; no C# of level 10 ever sets it, and it goes back to 0 with this floor).
            Shader.SetGlobalFloat(IdIceOld, 1f);
            if (trails && OzL10Trails.Live)
            {   // the picture's globals again every frame (nothing else may leave them cleared while this floor stands)
                var rt = trails.Picture;
                if (rt)
                {
                    Shader.SetGlobalTexture(IdTrail, rt);
                    Shader.SetGlobalVector(IdRect, new Vector4(X0, Z0, 1f / W, 1f / D));
                                                                                                                                             
                                                                                                                                        
                    Shader.SetGlobalVector(IdTx, OzUeArctic.TrailsHidden ? Vector4.zero : new Vector4(1f / rt.width, 1f / rt.height, 1f, 0f));
                }
            }

            // the snow's colour: level 10's ground paint median with its day tone (View/OzL10LandCut.cs: full by day, gone from dusk on)
            // and, kit ue16_arctic_backdrop_fix1, the night share (OzUeArctic.NightTint by NightK: 1 by day)
            float day = Mathf.Clamp01(1f - NightGrade.NightK * 3f);
            float dim = OzL10LandCut.SnowDayOn ? Mathf.Clamp(OzL10LandCut.SnowDayDim, 0f, 0.5f) * day : 0f;
            Color nk = OzUeArctic.NightAlbedoK;
            if (dim != dimShown || nk != nightShown)
            {
                dimShown = dim; nightShown = nk;
                // level 10 takes the share off the linear albedo; a colour property is handed over in sRGB
                Color lin = OzUeArctic.SnowGround.linear * (1f - dim); lin = new Color(lin.r * nk.r, lin.g * nk.g, lin.b * nk.b, 1f);
                Color c = QualitySettings.activeColorSpace == ColorSpace.Linear ? lin.gamma : new Color(OzUeArctic.SnowGround.r * (1f - dim) * nk.r, OzUeArctic.SnowGround.g * (1f - dim) * nk.g, OzUeArctic.SnowGround.b * (1f - dim) * nk.b, 1f);
                c.a = 1f;
                mat.SetColor(IdBase, c);
            }

            // FLOOR LINES (off by default on this floor)
            bool ln = OzUeBackdrop.FloorLines && lines;
            if (lines && lines.activeSelf != ln) lines.SetActive(ln);

            Snowfall();
        }

        // ------------------------------------------------------------------------------------------------ show / hide
        void Show()
        {
            if (!mat)
            {
                if (!srcMat) srcMat = Resources.Load<Material>(MatRes);
                var sh = srcMat ? srcMat.shader : null;
                if (!srcMat || !sh || sh.name != SnowShader || !sh.isSupported)
                {
                    failed = true;
                    State = !srcMat ? "MISSING material Resources/" + MatRes : !sh || sh.name != SnowShader ? "the material's shader is not " + SnowShader : "shader NOT SUPPORTED on this graphics card";
                    Debug.LogError($"{OzUnitEditor.Tag} Arctic floor: {State}; the code-drawn floor stays");
                    return;
                }
                mat = new Material(srcMat) { name = "UE_ArcticSnow (runtime)", hideFlags = HideFlags.DontSave };
                coverShown = -1; dimShown = -1f; nightShown = default;
                reliefWanted = -1;                                                                    // kit ue16_arctic_floor_relief: set on the new copy in Update
            }
            if (!cam) { rts = ed ? ed.Rts : null; cam = rts ? rts.GetComponent<Camera>() : Camera.main; }
            if (!root) Build();
            root.SetActive(true);
            if (quad) quad.enabled = false;
            if (!subscribed) { FxManager.Exploded += OnExplosion; subscribed = true; }
            shown = Shown = true; Shows++; State = "shown";
            Debug.Log($"{OzUnitEditor.Tag} Arctic floor: level 10's snow on {ChunksX * ChunksZ} pieces of {ChunkM:0} m ({W:0} x {D:0} m, one point every {CellM * 100f:0} cm) + the frame; snow cover {OzUeArctic.CoverWords[OzUeArctic.Cover]}, snow on vehicles {OzUeArctic.CapsWords[OzUeArctic.Caps]}, snowfall {(OzUeArctic.Snowfall ? "on" : "off")}");
        }

        void Hide()
        {
            if (root) root.SetActive(false);
            if (quad) quad.enabled = true;
            TrailsOff();
            Shader.SetGlobalFloat(IdIceOld, 0f);
            if (subscribed) { FxManager.Exploded -= OnExplosion; subscribed = false; }
            FallOff();
            OzL10Dents.Clear();
            ReliefShown = false; reliefWanted = -1;                                                   // kit ue16_arctic_floor_relief: set again at the next show
            shown = Shown = false; Hides++; State = failed ? State : "waiting (another background)";
        }

        /// <summary>Kit ue16_arctic_floor_relief: the baked pictures on this floor's material copy (on), or the source material's own
        /// values back (off: the floor exactly as before this kit). A missing picture = the floor as before + one warning, never an error.</summary>
        void Relief(bool on)
        {
            if (!mat) return;
            if (on)
            {
                if (!paintTex) paintTex = Resources.Load<Texture2D>(PaintRes);
                if (!depthTex) depthTex = Resources.Load<Texture2D>(DepthRes);
                if (!reliefTex) reliefTex = Resources.Load<Texture2D>(ReliefRes);
            }
            bool props = mat.HasProperty(IdPaint) && mat.HasProperty(IdEnv) && mat.HasProperty(IdWarp) && mat.HasProperty(IdWarpOn) && mat.HasProperty(IdShoreNew) && mat.HasProperty(IdDepth);
            bool ok = on && paintTex && depthTex && reliefTex && props;
            if (ok)
            {
                mat.SetTexture(IdPaint, paintTex); mat.SetVector(IdEnv, new Vector4(RX0, RZ0, 1f / RW, 1f / RD));
                mat.SetTexture(IdWarp, reliefTex); mat.SetTexture(IdShoreNew, reliefTex); mat.SetFloat(IdWarpOn, 1f);
                ReliefOn++;
                ReliefState = $"on: paint {paintTex.width} x {paintTex.height}, depth {depthTex.width} x {depthTex.height}, relief {reliefTex.width} x {reliefTex.height} over {RW:0} x {RD:0} m from {RX0:0}, {RZ0:0}";
            }
            else
            {
                if (srcMat && props)
                {
                    mat.SetTexture(IdPaint, srcMat.GetTexture(IdPaint)); mat.SetVector(IdEnv, srcMat.GetVector(IdEnv));
                    mat.SetTexture(IdWarp, srcMat.GetTexture(IdWarp)); mat.SetTexture(IdShoreNew, srcMat.GetTexture(IdShoreNew)); mat.SetFloat(IdWarpOn, srcMat.GetFloat(IdWarpOn));
                }
                ReliefOff++;
                ReliefState = !on ? "off (switch OzUeArctic.Relief): the floor as before"
                    : $"NOT SHOWN, the floor as before: {(paintTex ? "" : "Resources/" + PaintRes + " missing; ")}{(depthTex ? "" : "Resources/" + DepthRes + " missing; ")}{(reliefTex ? "" : "Resources/" + ReliefRes + " missing; ")}{(props ? "" : "the snow material lacks an input")}";
                if (on && !reliefWarned) { reliefWarned = true; Debug.LogWarning($"{OzUnitEditor.Tag} Arctic floor relief: {ReliefState}"); }
            }
            ReliefShown = ok;
        }

        void TrailsOn()
        {
            OzL10Trails.Frame(X0, Z0, W, D);
            var go = new GameObject("OzL10Trails (Unit editor Arctic floor)");
            trails = go.AddComponent<OzL10Trails>(); TrailHosts++;
        }

        void TrailsOff()
        {
            if (trails) Destroy(trails.gameObject);
            trails = null;
            OzL10Trails.FrameL10();
        }

        /// <summary>CLEAR FIELD / another kind of floor (OzUeArctic.Wipe): the trail picture is wiped. True = there was one.</summary>
        public static bool WipeTrails()
        {
            if (!I || !I.trails) return false;
            I.trails.Clear();
            return true;
        }

        // ------------------------------------------------------------------------------------------------ blasts
        void OnExplosion(Vector3 at, float strength)
        {   // level 10's rule (View/OzL10Life.cs OnExplosion): ground blasts only, radius 0.8 + 1.5 x strength within 0.8 .. 3.4 m
            if (!shown || !OzL10Life.Dents) return;
            var g = ZGame.I; if (!g) return;
            float y = g.GroundY(at.x, at.z);
            if (y > OzUeDust.DeckM || at.y > y + 1.5f) return;
            Hollow(at, Mathf.Clamp(0.8f + 1.5f * strength, 0.8f, 3.4f));
        }

        /// <summary>Level 10's ragged hollow (kit snow16_plates) pressed into the trail picture. One per blast: a second one within
        /// 0.3 s and 1 m is dropped (a blast may come by the event and by its scorch).</summary>
        public static void Hollow(Vector3 at, float radius)
        {
            var t = OzL10Trails.I;
            if (!I || !I.shown || !t || !OzL10Trails.Live) return;
            at.y = 0f;
            if (Time.time - I.lastHollowT < 0.3f && (at - I.lastHollowAt).sqrMagnitude < 1f) return;
            I.lastHollowT = Time.time; I.lastHollowAt = at;
            if (OzSnowDents16.Natural) t.DentNatural(at, radius); else t.Dent(at, radius);
            OzUeArctic.Hollows++;
        }

        // ------------------------------------------------------------------------------------------------ snowfall
        void Snowfall()
        {
            bool on = OzUeArctic.Snowfall;
            fallNow = Mathf.MoveTowards(fallNow, on ? OzL10Weather.LightSnow : 0f, Time.unscaledDeltaTime * OzL10Weather.LightSnow / Mathf.Max(0.1f, FallEase));
            bool live = fallNow > 0.003f;
            if (live && !far) Flakes();
            if (far && far.activeSelf != live) far.SetActive(live);
            if (near && near.activeSelf != live) near.SetActive(live);
            Wind(on);
            if (!live) { if (fallGlobals) { Shader.SetGlobalVector(IdWx, Vector4.zero); fallGlobals = false; } return; }
            float dt = OzUeControls.Playing ? Time.deltaTime : 0f;                                     // the flakes stand still while the playground is paused
            var wd = OzL10Weather.WindDir;
            fallTime += dt; fallOff += new Vector3(wd.x * CalmWind, -CalmFall, wd.y * CalmWind) * dt;
            Vector3 focus = rts ? rts.focus : cam ? cam.transform.position + cam.transform.forward * 60f : new Vector3(OzUeFloor.HX, 0f, -OzUeFloor.HZ);
            Shader.SetGlobalVector(IdCenter, focus);
            Shader.SetGlobalVector(IdOff, new Vector4(fallOff.x, fallOff.y, fallOff.z, fallTime));
            Shader.SetGlobalVector(IdWx, new Vector4(0f, fallNow, CalmWind, CalmFall));                 // no storm (x 0): the ground's spindrift stays off
            Shader.SetGlobalVector(IdWind, new Vector4(wd.x, 0f, wd.y, 0f));
            fallGlobals = true;
        }

        void Flakes()
        {
            int q = Mathf.Clamp(OzQuality.Level, 0, 2);
            if (!farSrc) farSrc = Resources.Load<Material>(WeatherRes + "M_L10SnowFar");
            if (!nearSrc) nearSrc = Resources.Load<Material>(WeatherRes + "M_L10SnowNear");
            if (!farSrc) { Debug.LogWarning($"{OzUnitEditor.Tag} Arctic snowfall: Resources/{WeatherRes}M_L10SnowFar missing, no flakes"); far = new GameObject("UE_ArcticSnowFar (none)"); far.transform.SetParent(root.transform, false); return; }
            int nFar = OzL10Weather.FarCount[Mathf.Min(q, OzL10Weather.FarCount.Length - 1)];
            farMesh = OzL10Weather.BuildFlakes(nFar, 1010 * 31 + 7); far = Layer("UE_ArcticSnowFar", farMesh, farSrc); FlakesFar = nFar;
            if (nearSrc && q < 2) { nearMesh = OzL10Weather.BuildFlakes(OzL10Weather.NearCount, 1010 * 31 + 11); near = Layer("UE_ArcticSnowNear", nearMesh, nearSrc); FlakesNear = OzL10Weather.NearCount; }
        }

        GameObject Layer(string name, Mesh m, Material material)
        {
            var go = new GameObject(name); go.transform.SetParent(root.transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = m;
            var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = material;
            r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
            r.lightProbeUsage = LightProbeUsage.Off; r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            return go;
        }

        void Wind(bool on)
        {
            var ad = AudioDirector.I; if (!ad || !AudioDirector.Has(OzL10Weather.IdLow)) return;
            Vector3 lp = cam ? cam.transform.position : Vector3.zero;
            if (on) { if (!ad.LoopActive(WindKey)) ad.StartLoop(WindKey, OzL10Weather.IdLow, lp, null, WindVolume, WindPitch); else ad.SetLoop(WindKey, WindVolume, WindPitch, lp); }
            else if (ad.LoopActive(WindKey)) ad.StopLoop(WindKey, 2f);
        }

        void FallOff()
        {
            fallNow = 0f;
            if (far) far.SetActive(false);
            if (near) near.SetActive(false);
            if (fallGlobals) { Shader.SetGlobalVector(IdWx, Vector4.zero); fallGlobals = false; }
            var ad = AudioDirector.I; if (ad && ad.LoopActive(WindKey)) ad.StopLoop(WindKey, 0.5f);
        }

        // ------------------------------------------------------------------------------------------------ the meshes
        void Build()
        {
            root = new GameObject("UE_ArcticFloor");
            chunkMesh = ChunkMesh();
            for (int cz = 0; cz < ChunksZ; cz++)
                for (int cx = 0; cx < ChunksX; cx++)
                    Piece("Snow_" + cx + "_" + cz, chunkMesh, mat, new Vector3(X0 + cx * ChunkM, 0f, Z0 + cz * ChunkM));
            frameMesh = FrameMesh();
            Piece("SnowFrame", frameMesh, mat, Vector3.zero);
            if (!linesSh) linesSh = Resources.Load<Shader>(LinesRes);
            if (linesSh && linesSh.isSupported)
            {
                var L = OzUeBackdrop.Looks[OzUeArctic.Style];
                linesMat = new Material(linesSh) { name = "UE_ArcticLines (runtime)", hideFlags = HideFlags.DontSave };
                linesMat.SetColor(IdC1, (Color)L.c1); linesMat.SetColor(IdC2, (Color)L.c2);
                linesMesh = LinesMesh();
                lines = Piece("FloorLines", linesMesh, linesMat, new Vector3(0f, LinesLift, 0f)).gameObject;
                lines.GetComponent<MeshRenderer>().receiveShadows = false;
                lines.SetActive(false);
            }
            else Debug.LogWarning($"{OzUnitEditor.Tag} Arctic floor: the lines shader Resources/{LinesRes} is {(linesSh ? "not supported" : "missing")}: the FLOOR LINES option draws nothing on this floor");
        }

        Transform Piece(string name, Mesh m, Material material, Vector3 at)
        {
            var go = new GameObject(name); go.transform.SetParent(root.transform, false); go.transform.localPosition = at;
            go.AddComponent<MeshFilter>().sharedMesh = m;
            var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = material;
            r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = true;                      // a flat floor casts nothing; the units' shadows lie on it
            r.lightProbeUsage = LightProbeUsage.Off; r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            r.allowOcclusionWhenDynamic = false;
            return go.transform;
        }

        /// <summary>One 21 m piece: 61 x 61 points, flat, y 0 (the snow shader presses the trenches into it).</summary>
        static Mesh ChunkMesh()
        {
            int n = ChunkCells + 1;
            var v = new Vector3[n * n]; var nr = new Vector3[n * n]; var ix = new int[ChunkCells * ChunkCells * 6];
            for (int z = 0; z < n; z++) for (int x = 0; x < n; x++) { v[z * n + x] = new Vector3(x * CellM, 0f, z * CellM); nr[z * n + x] = Vector3.up; }
            int k = 0;
            for (int z = 0; z < ChunkCells; z++)
                for (int x = 0; x < ChunkCells; x++)
                {
                    int a = z * n + x, b = a + n, c = b + 1, d = a + 1;                                  // a (x, z), b (x, z + 1), c (x + 1, z + 1), d (x + 1, z)
                    ix[k++] = a; ix[k++] = b; ix[k++] = c; ix[k++] = a; ix[k++] = c; ix[k++] = d;
                }
            var m = new Mesh { name = "UE_ArcticSnowPiece", hideFlags = HideFlags.DontSave };
            m.vertices = v; m.normals = nr; m.triangles = ix;
            m.bounds = new Bounds(new Vector3(ChunkM * 0.5f, -0.2f, ChunkM * 0.5f), new Vector3(ChunkM, 1.2f, ChunkM));   // the trenches go down, the banks up
            return m;
        }

        /// <summary>The frame round the pieces out to the code-drawn floor's reach (world metres; its inner edge 0.5 m under the pieces).</summary>
        static Mesh FrameMesh()
        {
            float h = OzUeFloor.QuadSize * 0.5f, cx = OzUeFloor.HX, cz = -OzUeFloor.HZ, y = -FrameDrop;
            float ix0 = X0 + FrameLap, ix1 = X0 + W - FrameLap, iz0 = Z0 + FrameLap, iz1 = Z0 + D - FrameLap;
            Vector3 o0 = new Vector3(cx - h, y, cz - h), o1 = new Vector3(cx - h, y, cz + h), o2 = new Vector3(cx + h, y, cz + h), o3 = new Vector3(cx + h, y, cz - h);
            Vector3 i0 = new Vector3(ix0, y, iz0), i1 = new Vector3(ix0, y, iz1), i2 = new Vector3(ix1, y, iz1), i3 = new Vector3(ix1, y, iz0);
            var v = new[] { o0, o1, i1, i0, o1, o2, i2, i1, o2, o3, i3, i2, o3, o0, i0, i3 };       // west, north, east, south
            var nr = new Vector3[16]; for (int i = 0; i < 16; i++) nr[i] = Vector3.up;
            var ix = new int[24];
            for (int q = 0; q < 4; q++) { int b = q * 4, t = q * 6; ix[t] = b; ix[t + 1] = b + 1; ix[t + 2] = b + 2; ix[t + 3] = b; ix[t + 4] = b + 2; ix[t + 5] = b + 3; }
            var m = new Mesh { name = "UE_ArcticSnowFrame", hideFlags = HideFlags.DontSave };
            m.vertices = v; m.normals = nr; m.triangles = ix;
            m.bounds = new Bounds(new Vector3(cx, 0f, cz), new Vector3(2f * h, 1f, 2f * h));
            return m;
        }

        /// <summary>The floor lines' quad: the field + the 20 m the other floors' lines fade over.</summary>
        static Mesh LinesMesh()
        {
            float x0 = -OzUeFloor.FD, x1 = 2f * OzUeFloor.HX + OzUeFloor.FD, z0 = -2f * OzUeFloor.HZ - OzUeFloor.FD, z1 = OzUeFloor.FD;
            var m = new Mesh { name = "UE_ArcticLines", hideFlags = HideFlags.DontSave };
            m.vertices = new[] { new Vector3(x0, 0f, z0), new Vector3(x0, 0f, z1), new Vector3(x1, 0f, z1), new Vector3(x1, 0f, z0) };
            m.normals = new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up };
            m.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            m.RecalculateBounds();
            return m;
        }

        // ------------------------------------------------------------------------------------------------ counted check lines
        /// <summary>The floor's assets load here: the snow material with level 10's shader and snow detail, the lines shader, level 10's
        /// stamp material and its five stamp pairs, its two flake materials.</summary>
        public static int SelfCheckAssets(StringBuilder log)
        {
            int f = 0;
            var m = Resources.Load<Material>(MatRes); var sh = m ? m.shader : null;
            var det = m && m.HasProperty("_SnowDetail") ? m.GetTexture("_SnowDetail") : null;
            bool plain = m && m.HasProperty("_Role") && m.GetFloat("_Role") == 0f && m.GetFloat("_ShoreOn") == 0f && m.GetFloat("_WarpOn") == 0f && m.GetFloat("_EdgeOn") == 0f
                         && m.GetFloat("_DetailTile") == 4f && m.GetFloat("_DetailStrength") == 1f && Mathf.Abs(m.GetFloat("_Smoothness") - 0.12f) < 1e-4f;
            f += OzUnitEditor.Line(log, m && sh && sh.name == SnowShader && sh.isSupported && det && plain,
                                   $"ue16_arctic: snow material Resources/{MatRes}: {(m ? "found" : "MISSING")}, shader {(sh ? sh.name + (sh.isSupported ? "" : " NOT supported") : "none")}, level 10's snow detail {(det ? det.name + " " + det.width + " px" : "MISSING")}, map role with level 10's numbers (tile 4 m, strength 1, smoothness 0.12; shore / warp / edge band off) {plain}");
            var ls = Resources.Load<Shader>(LinesRes);
            f += OzUnitEditor.Line(log, ls && ls.isSupported && ls.name == LinesShader, $"ue16_arctic: lines shader Resources/{LinesRes}: {(ls ? ls.name + (ls.isSupported ? ", supported" : ", NOT supported") : "missing")}");
            var sm = Resources.Load<Material>(OzL10Trails.Res + "M_L10TrailStamp");
            int stamps = 0; foreach (var n in new[] { "TankTread", "Tyre", "RobotFootL", "RobotFootR", "MechFoot" })
                if (Resources.Load<Texture2D>(OzL10Trails.Res + "L10_Trail_" + n + "_x4_h") && Resources.Load<Texture2D>(OzL10Trails.Res + "L10_Trail_" + n + "_x4_packed")) stamps++;
            f += OzUnitEditor.Line(log, sm && sm.shader && sm.shader.name == "Hidden/OpenZ/L10TrailStamp" && stamps == 5,
                                   $"ue16_arctic: level 10's trail stamps load here: stamp material {(sm && sm.shader ? sm.shader.name : "MISSING")}, {stamps} of 5 stamp pairs (tread, tyre, robot foot left / right, mech foot)");
            var fa = Resources.Load<Material>(WeatherRes + "M_L10SnowFar"); var ne = Resources.Load<Material>(WeatherRes + "M_L10SnowNear");
            f += OzUnitEditor.Line(log, fa && ne && fa.shader && fa.shader.name == "OpenZ/L10Snowfall",
                                   $"ue16_arctic: level 10's flake layers load here: far {(fa ? "found" : "MISSING")}, near {(ne ? "found" : "MISSING")} ({(fa && fa.shader ? fa.shader.name : "no shader")})");
            if (Application.isPlaying && AudioDirector.I)
                f += OzUnitEditor.Line(log, AudioDirector.Has(OzL10Life.StepSnow) && AudioDirector.Has(OzL10Weather.IdLow),
                                       $"ue16_arctic: level 10's snow sounds are in the sound list: {OzL10Life.StepSnow} {AudioDirector.Has(OzL10Life.StepSnow)}, {OzL10Weather.IdLow} {AudioDirector.Has(OzL10Weather.IdLow)}");
            // kit ue16_arctic_floor_relief: the three pictures load, uncompressed (no banding on the soft white), paint sRGB, depth / relief linear,
            // clamped and filtered; their rectangle holds the snow pieces + 40 m; the snow shader has every input this floor sets
            var tp = Resources.Load<Texture2D>(PaintRes); var td = Resources.Load<Texture2D>(DepthRes); var tr = Resources.Load<Texture2D>(ReliefRes);
            bool rect = RX0 + 40f <= X0 && RX0 + RW - 40f >= X0 + W && RZ0 + 40f <= Z0 && RZ0 + RD - 40f >= Z0 + D;
            bool rprops = m && m.HasProperty("_GroundPaint") && m.HasProperty("_EnvRect") && m.HasProperty("_WarpTex") && m.HasProperty("_WarpOn") && m.HasProperty("_ShoreNew") && m.HasProperty("_SnowDepth");
            bool imp = Raw(tp) && Raw(td) && Raw(tr) && Srgb(tp) && !Srgb(td) && !Srgb(tr)
                       && tp.wrapMode == TextureWrapMode.Clamp && td.wrapMode == TextureWrapMode.Clamp && tr.wrapMode == TextureWrapMode.Clamp && td.filterMode != FilterMode.Point && tr.filterMode != FilterMode.Point;
            f += OzUnitEditor.Line(log, !OzUeArctic.Relief || (imp && rect && rprops),
                                   $"ue16_arctic relief: switch {(OzUeArctic.Relief ? "on" : "off (the floor as before; not judged)")}; paint {Px(tp)}, depth {Px(td)}, relief {Px(tr)}: uncompressed, paint sRGB, depth / relief linear, clamped, filtered {imp}; their {RW:0} x {RD:0} m rectangle from {RX0:0}, {RZ0:0} holds the snow pieces + 40 m {rect}; the snow shader takes paint, frame, relief, depth {rprops}");
            return f;
        }

        static bool Raw(Texture2D t) => t && !UnityEngine.Experimental.Rendering.GraphicsFormatUtility.IsCompressedFormat(t.graphicsFormat);
        static bool Srgb(Texture2D t) => t && UnityEngine.Experimental.Rendering.GraphicsFormatUtility.IsSRGBFormat(t.graphicsFormat);
        static string Px(Texture2D t) => t ? $"{t.width} x {t.height} {t.graphicsFormat}" : "MISSING";

        public static string Status() => $"Arctic floor: {State}; shows {Shows}, hides {Hides}, trail pictures made {TrailHosts} ({OzL10Trails.Status()}), hollows {OzUeArctic.Hollows}, snow marks {OzUeArctic.Marks}, wipes {OzUeArctic.Wipes}; night light as level 10 {(OzUeArctic.NightAsLevel10 ? "on" : "off")} (moon x {OzUeArctic.NightMoonK:0.000}, ambient x {OzUeArctic.NightAmbientK:0.000}, snow x {OzUeArctic.NightAlbedoK.r:0.000} {OzUeArctic.NightAlbedoK.g:0.000} {OzUeArctic.NightAlbedoK.b:0.000}); snowfall {(OzUeArctic.Snowfall ? "on" : "off")} (flakes far {FlakesFar}, near {FlakesNear}); floor relief {ReliefState} (put on {ReliefOn}, taken off {ReliefOff})";
    }
}

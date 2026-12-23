                                                                                                          
                                                                                                                        
  
                                                                                                                                          
                                                                         
                                                                                                                                       
                                                                                                                                          
                                                                                                                                     
                                                                                                                                        
                                                                                                                                           
                      
                                                          
                                                                                                                                       
                                                                                                                                   
                                                                                                                                      
                                                                                                                                       
                                                                                                                                      
                                                                                                                                  
                                                                                                                                 
                                                                                                                                  
                                                                               
                                                                                                                                         
                                                                                     
                                                                                                                                       
                                                                                                                                     
                                                                                                                              
                                                                                                                                          
                                                                              
                                                                                                                                        
                                                                                                                                       
                                                                                                                 
                                                                                                                                  
                                                                                                                                      
                                                                                                                                    
                                                                                                                                     
                                                                                                                                    
                                                                                                                       
                                                                                 
using System.Collections.Generic;
using OpenZ.Sim;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace OpenZ
{
    [DefaultExecutionOrder(121)]   // after OzL10Trails (120) drew the frame's tracks into the picture
    public sealed class OzShuttleSnowPrints : MonoBehaviour
    {
        public static bool On = true;

        // ---------------------------------------------------------------------------------------------------- the numbers (m, s)
        /// <summary>The pad's print (metres in deep snow; on roads / packed snow pressed up to the shader's limit, see DeepComp): floor
        /// while it stands (hidden under the pad; its stamp code at most StandCodeMaxM), floor once it has left, the rim's crest, the
        /// floor's packing. Fix round exe 17: 0.065 / 0.22 / 0.10 / 0.92 before.</summary>
        public static float PadStandDepthM = 0.07f, PadDepthM = 0.28f, PadRimM = 0.17f, PadPacked = 1f, StandCodeMaxM = 0.2f;
        /// <summary>The print's shape in pad radii: the inner wall slopes from PadWallIn to the lip (a wide shaded wall; 0.88 before), the rim's
        /// crest lies at PadRimAt and its outer slope runs PadRimOut further (ragged; 1.10 and 0.6 before).</summary>
        public static float PadWallIn = 0.68f, PadRimAt = 1.16f, PadRimOut = 0.9f;
        /// <summary>The skid's copies: floor, rim, packing; the streak's length = SkidMinM + SkidPerMps x the drawn speed at the touch, at
        /// most SkidMaxM (a crash's slide: SkidMaxCrashM); no streak when the ship was never seen travelling (no direction of approach).</summary>
        public static float SkidDepthM = 0.09f, SkidRimM = 0.07f, SkidPacked = 0.7f, SkidMinM = 0.18f, SkidPerMps = 0.30f, SkidMaxM = 0.9f, SkidMaxCrashM = 7f;
        /// <summary>The ploughed heap in front of a skid (height; 0.12 before).</summary>
        public static float HeapM = 0.15f;
        /// <summary>The wash ring: its radius, the scour's depth, the deposit's height, the scoured floor's packing (a faint grey-blue tone
        /// in streaks, never a disc). 0.03 / 0.035 / none before.</summary>
        public static float WashRadiusM = 4.2f, WashScourM = 0.05f, WashRimM = 0.08f, WashPacked = 0.45f;
        /// <summary>The take-off: the print is laid LEFT when every pad is this high (m) or this long after the lift-off (s); the drag waits
        /// until the ship is this far (m) from the site, at most DragWaitSec (then toward its nose); the drag's tongue height, the bite's
        /// depth, the tongue's reach in pad radii (0.055 / 0.08 / 2.3 before).</summary>
        public static float LeaveM = 0.06f, LeaveSec = 1.2f, DragAwayM = 1.2f, DragWaitSec = 6f, DragM = 0.11f, DragBiteM = 0.18f, DragReach = 3.3f;
        /// <summary>Pressed for the ground (fix round exe 17): the snow shader scales every trail by the snow-depth factor d of the ground
        /// (0.15 road / packed .. 1 deep snow). On: each stamp is made for its ground's class (d under ClassHardBelow: 0.15, under
        /// ClassDeepFrom: 0.5, else 1): heights / class factor, soft-limited from CodeKneeM to CodeMaxM (the trail picture holds +-0.4).
        /// Off: the numbers go in as metres of code (the exe 17 look). Rebuild = true: the stamps are made again from the numbers now
        /// (for `set` in a look; prints already laid stay).</summary>
        public static bool DeepComp = true, Rebuild;
        public static float ClassHardBelow = 0.33f, ClassDeepFrom = 0.75f, CodeKneeM = 0.30f, CodeMaxM = 0.39f;
        /// <summary>A pad prints only where TrackMarks' surface strength is at least this (0 water .. 1 soft ground).</summary>
        public static float MinMark = 0.05f;
        /// <summary>The fallback pad (a disc, m) when the model's foot cannot be read.</summary>
        public static float FallbackPadR = 0.5f;
        public static int MaxSitesPerMatch = 120, StampsPerFrame = 48;

                                                                                                                                                 
                                                                                                                                              
                                                                                                   
        public static int Sites, PadPrints, PadLeft, Skids, Heaps, Washes, Drags, Stamps, SkippedShips, SkippedPads, DrawFrames;
        /// <summary>Fix round exe 17: touchdowns and lift-offs seen (any ship, also where nothing printed), the snow-depth picture read
        /// (true) or not (then the class comes from TrackMarks' surface), the last site's snow-depth factor and class (0 road / packed,
        /// 1 half, 2 deep), the game time (s) of the last touchdown and lift-off.</summary>
        public static int Touchdowns, Liftoffs, LastClass = -1; public static bool DeepRead; public static float LastDeep = -1f, LastTouchT = -1f, LastLiftT = -1f;
        /// <summary>The pad outline came from the model (true) or the fallback disc; its mean radius and its widest / narrowest radius (m).</summary>
        public static bool SoleMeasured; public static float SoleMeanR, SoleMaxR, SoleMinR;
        public static string First = "", Last = "";
        /// <summary>The rules' id of the first ship printed this match and of the last one (-1 = none yet): the look hook's `order #id`.</summary>
        public static int FirstShipId = -1, LastShipId = -1;
        public static OzShuttleSnowPrints I { get; private set; }
        public static string Status() =>
            $"[l10_shuttle_prints] {(On ? "on" : "OFF")}, {(I ? I.why : "not attached")}; sites {Sites}, pads {PadPrints} (left {PadLeft}), skids {Skids}, heaps {Heaps}, " +
            $"washes {Washes}, drags {Drags}, stamps {Stamps}, skipped ships {SkippedShips} pads {SkippedPads}; sole {(SoleMeasured ? "measured" : "fallback")} " +
            $"mean {SoleMeanR:F2} m ({SoleMinR:F2} .. {SoleMaxR:F2}); touchdowns {Touchdowns}, lift-offs {Liftoffs}; snow depth {(DeepRead ? "read" : "not read")}, " +
            $"last site factor {LastDeep:F2} class {LastClass}; first: {First}; last: {Last}";

        const string MatRes = "OpenZ/FX/Winter/Trails/M_L10TrailStamp";
        static readonly int IdTrail = Shader.PropertyToID("_OzL10Trail"), IdRect = Shader.PropertyToID("_OzL10TrailRect"),
            IdH = Shader.PropertyToID("_StampH"), IdP = Shader.PropertyToID("_StampP");

        // ---------------------------------------------------------------------------------------------------- install (as OzL10Trails)
        static bool hooked;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (!hooked) { hooked = true; SceneManager.sceneLoaded += (s, m) => Attach(); }
            Attach();
        }

        static void Attach()
        {
            if (!On || !ZGame.I || !OzWinter.Is(ZGame.I.level) || FindFirstObjectByType<OzShuttleSnowPrints>()) return;
            new GameObject("OzShuttleSnowPrints").AddComponent<OzShuttleSnowPrints>();
        }

        // ---------------------------------------------------------------------------------------------------- state
        sealed class Watch
        {
            public OzPlayableShuttle s; public int id; public bool seen, standing;
            public Vector3 approach; public float speed;                                                  // the last direction it travelled (flat, unit; zero = none), its drawn speed (smoothed)
            public bool site, crashPending, left, dragDone; public float upT;
            public readonly Vector3[] pad = new Vector3[4], touch = new Vector3[4]; public readonly bool[] padOk = new bool[4];
            public readonly int[] cls = new int[4]; public int washCls;                                     // the ground class under each pad / the centre
            public Vector3 X, Z, centre;
        }
        struct Stamp { public Texture2D h, p; public Vector3 c, X, Z; public float hx, hz; }

        readonly List<Watch> watches = new List<Watch>(8);
        readonly List<Stamp> queue = new List<Stamp>(128);
        readonly List<Vector2> solePts = new List<Vector2>(256);
        Material mat; CommandBuffer cmd; MaterialPropertyBlock mpb;
        Mesh[] pool; readonly Vector3[] qv = new Vector3[4];
        string why = "waiting";
        bool built;
        // the soles (measured once a match): per leg its outline (radius per direction), its middle, half size, mean radius
        readonly float[][] soleR = new float[4][];
        readonly float[] padHalf = new float[4]; readonly Vector2[] padMid = new Vector2[4]; readonly float[] padMeanR = new float[4];
        // the stamps of one ground class: per leg standing / left / skid and the oriented generic ones (in pad radii / wash radii)
        sealed class Set
        {
            public readonly Texture2D[] standH = new Texture2D[4], leftH = new Texture2D[4], skidH = new Texture2D[4], padP = new Texture2D[4], skidP = new Texture2D[4];
            public Texture2D heapH, heapP, dragH, washH, washP;
            public readonly List<Object> own = new List<Object>();
        }
        static readonly float[] ClassRef = { 0.15f, 0.5f, 1f };                                            // the shader's factor each class is pressed for
        readonly Set[] sets = new Set[3];
        Texture2D zeroP;
        const float HeapHalf = 2.0f, WashHalf = 1.55f;                                                     // in pad radii / wash radii
        float DragHalf => Mathf.Max(2.6f, DragReach + 0.5f);
        readonly List<Object> made = new List<Object>();
        // the codes of the class being built (metres of the trail picture's code)
        float cHeap, cDrag, cBite, cScour, cDep;
        // the ground's snow depth as the snow shader reads it (map ground material: _SnowDepth over _EnvRect), read back once a match
        byte[] depthPx; int depthW, depthH; Vector4 depthRect; bool depthTried;

        void Awake()
        {
            if (I && I != this) { Destroy(gameObject); return; }
            I = this;
            Sites = PadPrints = PadLeft = Skids = Heaps = Washes = Drags = Stamps = SkippedShips = SkippedPads = DrawFrames = 0;
            First = Last = ""; FirstShipId = LastShipId = -1; SoleMeasured = false; SoleMeanR = SoleMaxR = SoleMinR = 0f;
            Touchdowns = Liftoffs = 0; LastClass = -1; DeepRead = false; LastDeep = LastTouchT = LastLiftT = -1f; Rebuild = false;
        }

        void OnDestroy()
        {
            if (I == this) I = null;
            foreach (var o in made) if (o) Destroy(o);
            DropSets();
            if (mat) Destroy(mat);
            cmd?.Release();
        }

        bool Ready()
        {
            if (mat) return true;
            var src = Resources.Load<Material>(MatRes);
            var sh = src && src.shader ? src.shader : Shader.Find("Hidden/OpenZ/L10TrailStamp");
            if (!sh) { why = "stamp shader missing"; enabled = false; Debug.LogWarning("[OpenZ L10 shuttle prints] the stamp shader Hidden/OpenZ/L10TrailStamp is missing: no prints"); return false; }
            mat = new Material(sh) { hideFlags = HideFlags.DontSave, name = "OzShuttleSnowPrints" };
            cmd = new CommandBuffer { name = "OzShuttleSnowPrints" }; mpb = new MaterialPropertyBlock();
            pool = new Mesh[StampsPerFrame];
            var uv = new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f) };
            var tri = new[] { 0, 1, 2, 0, 2, 3 };
            for (int i = 0; i < pool.Length; i++)
            {
                var m = new Mesh { name = "OzShuttlePrint" + i, hideFlags = HideFlags.DontSave }; m.MarkDynamic();
                m.vertices = new Vector3[4]; m.uv = uv; m.triangles = tri;
                m.bounds = new Bounds(new Vector3(90f, -110f, 0f), new Vector3(1000f, 1000f, 10f));
                pool[i] = m; made.Add(m);
            }
            return true;
        }

        // ---------------------------------------------------------------------------------------------------- per frame
        void LateUpdate()
        {
            if (!On) return;
            var g = ZGame.I; var W = g ? g.World : null;
            if (W == null) { why = "no world"; return; }
            if (!OzL10Trails.Live || OzL10Trails.Frames <= 0) { why = "trail picture not ready"; return; }
            if ((AudioDirector.HoldStartLines != null && AudioDirector.HoldStartLines()) || ZodBriefing.BriefingActive || OzL10BriefingStage.Staged || W.Time <= 0.0)
            { why = "briefing / sim not started: held"; return; }
            if (!Ready()) return;
            why = "live";
            if (Rebuild) { Rebuild = false; DropSets(); }
            float dt = g.paused ? 0f : Time.deltaTime * Mathf.Max(0.05f, g.gameSpeed);

            for (int i = watches.Count - 1; i >= 0; i--) if (!watches[i].s) watches.RemoveAt(i);
            for (int i = 0; i < OzPlayableShuttle.Count; i++)
            {
                var s = OzPlayableShuttle.At(i);
                if (!s || s.Obj == null || s.PrintStageShip) continue;
                var w = Find(s); Step(g, w, dt);
            }
            Draw();
        }

        Watch Find(OzPlayableShuttle s)
        {
            for (int i = 0; i < watches.Count; i++) if (watches[i].s == s) return watches[i];
            var w = new Watch { s = s, id = s.Obj.Id };
            watches.Add(w); return w;
        }

        void Step(ZGame g, Watch w, float dt)
        {
            var s = w.s; var o = s.Obj;
            if (s.FilmOn) { w.seen = false; w.site = false; return; }                                     // a film moves it: never printed (its film draws its own)
            bool standing = !o.ShuttleAirborne && !o.Destroyed && !s.BrokenUp;
            // the direction it travelled (drawn velocity, flat)
            var v = s.Velocity; v.y = 0f; float sp = v.magnitude;
            w.speed = Mathf.Lerp(w.speed, sp, 1f - Mathf.Exp(-Mathf.Max(dt, 1e-4f) / 0.25f));
            if (!standing && sp > 0.4f) w.approach = v / sp;

            if (!w.seen)
            {   // first sight (the level 10 start ship stands from its first frame): its prints at once, standing, with the wash ring
                w.seen = true; w.standing = standing;
                if (standing) NewSite(g, w, false, false);
                return;
            }
            if (standing && !w.standing)
            {   // a touchdown
                w.standing = true;
                Touchdowns++; LastTouchT = (float)g.World.Time;
                var tp = s.transform.position;
                Debug.Log($"[OpenZ L10 shuttle prints] touchdown: shuttle #{w.id} at tile {Mathf.FloorToInt(tp.x * 0.5f)},{Mathf.FloorToInt(-tp.z * 0.5f)}, game {LastTouchT:F1} s{(s.CrashOn ? ", crash landing (the slide's grooves when it rests)" : "")}");
                if (s.CrashOn) { w.crashPending = true; for (int i = 0; i < 4; i++) w.touch[i] = s.PrintPadWorld(i); }
                else NewSite(g, w, true, false);
            }
            else if (!standing && w.standing)
            {   // a lift-off (or the ship went down): the prints stay; laid LEFT when the pads are up
                w.standing = false; w.crashPending = false; w.upT = 0f; w.left = false; w.dragDone = false;
                Liftoffs++; LastLiftT = (float)g.World.Time;
                Debug.Log($"[OpenZ L10 shuttle prints] lift-off: shuttle #{w.id}, game {LastLiftT:F1} s, {(w.site ? "its prints stay" : "no prints under it")}");
            }
            if (standing && w.crashPending && !s.CrashOn) { w.crashPending = false; NewSite(g, w, true, true); }   // the crash has come to rest: the slide's grooves
            if (!standing && w.site && !o.Destroyed && !s.BrokenUp)
            {
                w.upT += dt;
                if (!w.left)
                {
                    bool up = true;
                    for (int i = 0; i < 4 && up; i++) { var p = s.PrintPadWorld(i); if (p.y - g.GroundY(p.x, p.z) < LeaveM) up = false; }
                    if (up || w.upT >= LeaveSec) { w.left = true; LayPads(w, true); }
                }
                else if (!w.dragDone)
                {
                    var away = s.transform.position - w.centre; away.y = 0f;
                    if (away.magnitude >= DragAwayM || w.upT >= DragWaitSec)
                    {
                        var dir = away.magnitude >= 0.3f ? away.normalized : Flat(s.transform.forward, w.Z);
                        LayDrags(w, dir); w.dragDone = true; w.site = false;
                    }
                }
            }
        }

        static Vector3 Flat(Vector3 d, Vector3 fallback) { d.y = 0f; return d.sqrMagnitude > 1e-6f ? d.normalized : fallback; }

        /// <summary>A landing site: the pads where they stand now, standing prints, the wash ring, and (touchdown) the skids.</summary>
        void NewSite(ZGame g, Watch w, bool touchdown, bool crash)
        {
            var s = w.s; w.site = false;
            if (s.DeckStation >= 0 || s.Obj.ShuttleCraneStation >= 0) { SkippedShips++; Last = $"#{w.id} on a repair deck: no prints"; return; }
            if (Sites >= MaxSitesPerMatch) { SkippedShips++; Last = $"#{w.id}: the match's cap of {MaxSitesPerMatch} sites is reached"; return; }
            Build(s);
            w.X = Flat(s.transform.right, Vector3.right); w.Z = new Vector3(-w.X.z, 0f, w.X.x);                // the root's x and z, flat (z = x turned 90 deg: right-handed as the model's)
            if (Vector3.Dot(w.Z, Flat(s.transform.forward, w.Z)) < 0f) w.Z = -w.Z;
            var surf = TrackMarks.I ? TrackMarks.I.Surface : null;
            int n = 0; var mid = Vector3.zero;
            for (int i = 0; i < 4; i++)
            {
                var p = s.PrintPadWorld(i); w.pad[i] = p;
                bool ok = surf == null || surf.MarkStrength(p.x, p.z) >= MinMark;
                w.padOk[i] = ok; if (ok) { n++; mid += p; } else SkippedPads++;
            }
            if (n == 0) { Last = $"#{w.id}: no snow under its pads"; return; }
            w.site = true; w.centre = s.transform.position; w.centre.y = 0f;
            Sites++;
            float dc = DeepAt(w.centre.x, w.centre.z); w.washCls = ClassOf(dc); LastDeep = dc; LastClass = w.washCls;
            for (int i = 0; i < 4; i++) w.cls[i] = ClassOf(DeepAt(w.pad[i].x, w.pad[i].z));
            var ws = Need(w.washCls);
            Queue(ws.washH, ws.washP, w.centre, w.X, w.Z, WashRadiusM * WashHalf, WashRadiusM * WashHalf); Washes++;
            if (touchdown)
            {
                for (int i = 0; i < 4; i++)
                {
                    if (!w.padOk[i]) continue;
                    Vector3 from, dir; float len;
                    if (crash) { dir = w.pad[i] - w.touch[i]; dir.y = 0f; len = Mathf.Min(dir.magnitude, SkidMaxCrashM); if (len < 0.1f) continue; dir /= dir.magnitude; }
                    else
                    {
                        if (w.approach.sqrMagnitude < 0.5f) continue;                                         // never seen travelling: no direction to skid in
                        dir = w.approach; len = Mathf.Min(SkidMaxM, SkidMinM + SkidPerMps * Mathf.Clamp(w.speed, 0f, 3f));
                    }
                    from = w.pad[i] - dir * len;
                    var ps = Need(w.cls[i]);
                    float step = Mathf.Max(0.08f, 0.35f * padMeanR[i]); int k = Mathf.Clamp(Mathf.CeilToInt(len / step), 1, 40);
                    for (int j = 0; j < k; j++)
                    {
                        var c = Vector3.Lerp(from, w.pad[i], (float)j / k);
                        QueuePad(ps.skidH[i], ps.skidP[i], i, c, w.X, w.Z); Skids++;
                    }
                    var side = new Vector3(dir.z, 0f, -dir.x); float hh = HeapHalf * padMeanR[i];
                    Queue(ps.heapH, ps.heapP, w.pad[i], side, dir, hh, hh); Heaps++;
                }
            }
            LayPads(w, false);
            if (First.Length == 0)
            {
                var o = s.Obj; mid /= n;
                First = $"shuttle #{o.Id} of {o.Owner}, {n} feet, at tile {Mathf.FloorToInt(mid.x * 0.5f)},{Mathf.FloorToInt(-mid.z * 0.5f)} (world {mid.x:F1}, {mid.z:F1}), " +
                        $"{(touchdown ? crash ? "after a crash landing" : "at a touchdown" : "standing at first sight")}, pad sole {(SoleMeasured ? "measured" : "fallback")} {SoleMeanR:F2} m, " +
                        $"ground snow-depth factor {dc:F2} ({(DeepRead ? "the snow shader's picture" : "guessed from the track surface")}), pressed as class {w.washCls} " +
                        $"(left floor code {Code(PadDepthM, ClassRef[w.washCls]):F2} x factor {dc:F2} = {Code(PadDepthM, ClassRef[w.washCls]) * dc:F3} m seen)";
                Debug.Log("[OpenZ L10 shuttle prints] first print: " + First);
                FirstShipId = o.Id;
            }
            LastShipId = s.Obj.Id;
            Last = $"#{s.Obj.Id} {(touchdown ? crash ? "crash" : "touchdown" : "first sight")}, {n} feet";
        }

        void LayPads(Watch w, bool left)
        {
            for (int i = 0; i < 4; i++)
            {
                if (!w.padOk[i]) continue;
                var ps = Need(w.cls[i]);
                QueuePad(left ? ps.leftH[i] : ps.standH[i], ps.padP[i], i, w.pad[i], w.X, w.Z);
                PadPrints++; if (left) PadLeft++;
            }
            if (left) Last = $"#{w.id} lifted off: the prints laid at full depth";
        }

        void LayDrags(Watch w, Vector3 dir)
        {
            var side = new Vector3(dir.z, 0f, -dir.x);
            for (int i = 0; i < 4; i++)
            {
                if (!w.padOk[i]) continue;
                float hh = DragHalf * padMeanR[i]; var ps = Need(w.cls[i]);
                Queue(ps.dragH, zeroP, w.pad[i] + dir * (0.15f * padMeanR[i]), side, dir, hh, hh); Drags++;
            }
        }

        void QueuePad(Texture2D h, Texture2D p, int i, Vector3 at, Vector3 X, Vector3 Z)
        {
            var c = at + X * padMid[i].x + Z * padMid[i].y;
            Queue(h, p, c, X, Z, padHalf[i], padHalf[i]);
        }

        void Queue(Texture2D h, Texture2D p, Vector3 c, Vector3 X, Vector3 Z, float hx, float hz)
        {
            if (!h || !p) return;
            if (queue.Count >= 4000) return;
            queue.Add(new Stamp { h = h, p = p, c = c, X = X, Z = Z, hx = hx, hz = hz });
        }

        void Draw()
        {
            if (queue.Count == 0) return;
            var rt = Shader.GetGlobalTexture(IdTrail) as RenderTexture;
            if (!rt || !rt.IsCreated()) return;
            var r = Shader.GetGlobalVector(IdRect);
            if (r.z <= 0f || r.w <= 0f) return;
            float x0 = r.x, z0 = r.y, wM = 1f / r.z, dM = 1f / r.w;
            cmd.Clear();
            cmd.SetRenderTarget(rt);
            cmd.SetViewProjectionMatrices(Matrix4x4.identity, GL.GetGPUProjectionMatrix(Matrix4x4.Ortho(x0, x0 + wM, z0, z0 + dM, -1f, 1f), false));   // as OzL10Trails: no flip
            int n = Mathf.Min(queue.Count, pool.Length);
            for (int k = 0; k < n; k++)
            {
                var st = queue[k]; var m = pool[k];
                var a = st.c - st.X * st.hx - st.Z * st.hz; var b = st.c + st.X * st.hx - st.Z * st.hz;
                var c = st.c + st.X * st.hx + st.Z * st.hz; var d = st.c - st.X * st.hx + st.Z * st.hz;
                qv[0] = new Vector3(a.x, a.z, 0f); qv[1] = new Vector3(b.x, b.z, 0f); qv[2] = new Vector3(c.x, c.z, 0f); qv[3] = new Vector3(d.x, d.z, 0f);
                m.vertices = qv;
                mpb.Clear(); mpb.SetTexture(IdH, st.h); mpb.SetTexture(IdP, st.p);
                cmd.DrawMesh(m, Matrix4x4.identity, mat, 0, 0, mpb);
                cmd.DrawMesh(m, Matrix4x4.identity, mat, 0, 1, mpb);
            }
            Graphics.ExecuteCommandBuffer(cmd);
            queue.RemoveRange(0, n);
            Stamps += n; DrawFrames++;
        }

        // ==================================================================================================== the stamps, made once a match
        void Build(OzPlayableShuttle s)
        {
            if (built) return;
            built = true;
            float sumR = 0f, maxR = 0f, minR = float.MaxValue; int measured = 0;
            for (int i = 0; i < 4; i++)
            {
                var R = new float[Dirs]; var c = Vector2.zero;
                bool ok = s.PrintSole(i, solePts) && Outline(solePts, R, out c);
                float mean = 0f, mx = 0f, mn = float.MaxValue;
                if (ok) { for (int k = 0; k < Dirs; k++) { mean += R[k]; mx = Mathf.Max(mx, R[k]); mn = Mathf.Min(mn, R[k]); } mean /= Dirs; ok = mean > 0.15f && mean < 1.3f && mn > 0.05f; }
                if (!ok) { for (int k = 0; k < Dirs; k++) R[k] = FallbackPadR; c = Vector2.zero; mean = mx = mn = FallbackPadR; }
                else measured++;
                // the left pads (root +x) and the right pads are the model's own outlines; each leg gets its own seed (no two prints alike)
                soleR[i] = R; padMid[i] = c; padMeanR[i] = mean;
                sumR += mean; maxR = Mathf.Max(maxR, mx); minR = Mathf.Min(minR, mn);
            }
            SoleMeasured = measured == 4; SoleMeanR = sumR / 4f; SoleMaxR = maxR; SoleMinR = minR;
            zeroP = Tex8(8, (x, z) => 0f, "Zero", made);
            ReadDepth();
            Debug.Log($"[OpenZ L10 shuttle prints] stamps made: pad soles {(SoleMeasured ? "measured from the legs' mesh" : measured + " of 4 measured, the rest the fallback disc")}, " +
                      $"mean radius {SoleMeanR:F2} m ({SoleMinR:F2} .. {SoleMaxR:F2}); ground snow depth {(DeepRead ? $"read ({depthW} x {depthH})" : "not read: classes from the track surface")}");
        }

                                                                                                          
        Set Need(int k)
        {
            k = Mathf.Clamp(k, 0, 2);
            if (sets[k] != null) return sets[k];
            var S = new Set(); sets[k] = S;
            float rf = ClassRef[k], rim = Code(PadRimM, rf);
            for (int i = 0; i < 4; i++)
            {
                var R = soleR[i]; if (R == null) { R = new float[Dirs]; for (int d = 0; d < Dirs; d++) R[d] = FallbackPadR; soleR[i] = R; padMeanR[i] = FallbackPadR; }
                float mx = 0f; for (int d = 0; d < Dirs; d++) mx = Mathf.Max(mx, R[d]);
                padHalf[i] = mx * (PadRimAt + PadRimOut * 1.15f + 0.35f);                                  // the whole rim and its clods inside the square
                int seed = 4101 + i * 97; string nm = k + "_" + i;
                S.standH[i] = PadStamp(R, padHalf[i], Mathf.Min(StandCodeMaxM, Code(PadStandDepthM, rf)), rim, seed, "Stand" + nm, S.own);
                S.leftH[i] = PadStamp(R, padHalf[i], Code(PadDepthM, rf), rim, seed, "Left" + nm, S.own);
                S.skidH[i] = PadStamp(R, padHalf[i], Code(SkidDepthM, rf), Code(SkidRimM, rf), seed + 7, "Skid" + nm, S.own);
                S.padP[i] = PadPack(R, padHalf[i], PadPacked, "P" + nm, S.own);
                S.skidP[i] = PadPack(R, padHalf[i], SkidPacked, "SkidP" + nm, S.own);
            }
            cHeap = Code(HeapM, rf); cDrag = Code(DragM, rf); cBite = Code(DragBiteM, rf); cScour = Code(WashScourM, rf); cDep = Code(WashRimM, rf);
            S.heapH = TexHm(96, HeapHalf, HeapH, "OZ_ShuttlePrintHeap" + k, S.own);
            S.heapP = Tex8(64, (x, z) => 0.15f * Mathf.Clamp01(HeapH(x * HeapHalf, z * HeapHalf) / Mathf.Max(1e-4f, cHeap)), "HeapP" + k, S.own);
            S.dragH = TexHm(96, DragHalf, DragH, "OZ_ShuttlePrintDrag" + k, S.own);
            S.washH = TexHm(128, WashHalf, WashH, "OZ_ShuttlePrintWash" + k, S.own);
            S.washP = Tex8(64, (x, z) => WashPackAt(x * WashHalf, z * WashHalf), "WashP" + k, S.own);
            Debug.Log($"[OpenZ L10 shuttle prints] stamps for ground class {k} (snow-depth factor {rf:F2}): pad floor code {Code(PadDepthM, rf):F3} m (seen {Code(PadDepthM, rf) * rf:F3} m), " +
                      $"rim {rim:F3} (seen {rim * rf:F3} m), wash scour {cScour:F3} / ring {cDep:F3}, drag {cDrag:F3}");
            return S;
        }

        void DropSets()
        {
            for (int k = 0; k < sets.Length; k++)
            {
                if (sets[k] == null) continue;
                foreach (var o in sets[k].own) if (o) Destroy(o);
                sets[k] = null;
            }
        }

        /// <summary>Metres of relief wanted (in deep snow) to metres of the trail picture's code for the ground factor rf: divided by it (DeepComp),
        /// then soft-limited from CodeKneeM to CodeMaxM (the picture holds +-0.4 m; the snow shader multiplies by the ground's factor again).</summary>
        static float Code(float m, float rf)
        {
            float x = DeepComp ? m / Mathf.Max(0.05f, rf) : m, sg = Mathf.Sign(x); x = Mathf.Abs(x);
            float knee = Mathf.Min(CodeKneeM, CodeMaxM - 0.01f), room = CodeMaxM - knee;
            if (x > knee) x = knee + room * (float)System.Math.Tanh((x - knee) / room);
            return sg * x;
        }

        static int ClassOf(float d) => !DeepComp ? 2 : d < ClassHardBelow ? 0 : d < ClassDeepFrom ? 1 : 2;

        /// <summary>The snow shader's factor at a ground point (OzL10Snow.shader OZL10Deep: 0.15 + 0.85 x saturate((depth - 0.5) x 2)); without
        /// the picture: from TrackMarks' surface (soft ground 1, roads / hard 0.15).</summary>
        float DeepAt(float x, float z)
        {
            if (depthPx != null)
            {
                float u = (x - depthRect.x) * depthRect.z, v = (z - depthRect.y) * depthRect.w;
                if (u >= 0f && v >= 0f && u <= 1f && v <= 1f)
                {
                    float fx = u * depthW - 0.5f, fy = v * depthH - 0.5f;
                    int x0 = Mathf.Clamp(Mathf.FloorToInt(fx), 0, depthW - 1), y0 = Mathf.Clamp(Mathf.FloorToInt(fy), 0, depthH - 1);
                    int x1 = Mathf.Min(x0 + 1, depthW - 1), y1 = Mathf.Min(y0 + 1, depthH - 1); float tx = Mathf.Clamp01(fx - x0), ty = Mathf.Clamp01(fy - y0);
                    float a = Mathf.Lerp(depthPx[y0 * depthW + x0], depthPx[y0 * depthW + x1], tx), b = Mathf.Lerp(depthPx[y1 * depthW + x0], depthPx[y1 * depthW + x1], tx);
                    float d = Mathf.Lerp(a, b, ty) / 255f;
                    return Mathf.Lerp(0.15f, 1f, Mathf.Clamp01((d - 0.5f) * 2f));
                }
            }
            var surf = TrackMarks.I ? TrackMarks.I.Surface : null;
            return surf != null && surf.MarkStrength(x, z) >= 0.5f ? 1f : 0.15f;
        }

        /// <summary>Reads the map ground's snow-depth picture back once a match (the texture and rectangle the snow shader decodes; the same
        /// read-back as the penguins' shore picture, L07HutAnimals.PenguinEase.cs).</summary>
        void ReadDepth()
        {
            if (depthTried) return; depthTried = true;
            try
            {
                Material m = null;
                foreach (var r in FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
                {
                    var sm = r ? r.sharedMaterial : null;
                    if (sm && sm.HasProperty("_SnowDepth") && sm.HasProperty("_EnvRect") && sm.HasProperty("_Role") && sm.GetFloat("_Role") < 0.5f && sm.GetTexture("_SnowDepth")) { m = sm; break; }
                }
                if (!m) { Debug.LogWarning("[OpenZ L10 shuttle prints] no map ground material with _SnowDepth: ground classes from the track surface"); return; }
                var tex = m.GetTexture("_SnowDepth"); depthRect = m.GetVector("_EnvRect");
                if (depthRect.z <= 0f || depthRect.w <= 0f) return;
                int W = tex.width, H = tex.height;
                var rt = RenderTexture.GetTemporary(W, H, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
                Graphics.Blit(tex, rt);
                var prev = RenderTexture.active; RenderTexture.active = rt;
                var t2 = new Texture2D(W, H, TextureFormat.RGBA32, false, true);
                t2.ReadPixels(new Rect(0, 0, W, H), 0, 0); t2.Apply(false);
                RenderTexture.active = prev; RenderTexture.ReleaseTemporary(rt);
                var px = t2.GetPixels32(); Destroy(t2);
                depthPx = new byte[px.Length]; for (int i = 0; i < px.Length; i++) depthPx[i] = px[i].r;
                depthW = W; depthH = H; DeepRead = true;
            }
            catch (System.Exception e) { depthPx = null; DeepRead = false; Debug.LogWarning("[OpenZ L10 shuttle prints] snow depth not read (" + e.Message + "): ground classes from the track surface"); }
        }

        const int Dirs = 64, PadN = 96;

        /// <summary>The sole's convex outline about its middle as a radius per direction (Dirs directions from +x toward +z). False when
        /// the points do not span an area.</summary>
        static bool Outline(List<Vector2> pts, float[] R, out Vector2 c)
        {
            c = Vector2.zero;
            var hull = Hull(pts); if (hull.Count < 3) return false;
            float area = 0f; var cc = Vector2.zero;
            for (int i = 0; i < hull.Count; i++)
            {
                var a = hull[i]; var b = hull[(i + 1) % hull.Count]; float cr = a.x * b.y - b.x * a.y;
                area += cr; cc += (a + b) * cr;
            }
            if (Mathf.Abs(area) < 1e-4f) return false;
            c = cc / (3f * area);
            for (int k = 0; k < Dirs; k++)
            {
                float t = k * 2f * Mathf.PI / Dirs; var d = new Vector2(Mathf.Cos(t), Mathf.Sin(t)); float best = 0f;
                for (int i = 0; i < hull.Count; i++)
                {
                    var a = hull[i] - c; var e = hull[(i + 1) % hull.Count] - hull[i];
                    float den = d.x * e.y - d.y * e.x; if (Mathf.Abs(den) < 1e-7f) continue;
                    float tt = (a.x * e.y - a.y * e.x) / den, u = (a.x * d.y - a.y * d.x) / den;
                    if (tt > 0f && u >= -1e-4f && u <= 1f + 1e-4f) best = Mathf.Max(best, tt);
                }
                R[k] = best;
            }
            return true;
        }

        static List<Vector2> Hull(List<Vector2> p)
        {
            var pts = new List<Vector2>(p);
            pts.Sort((a, b) => a.x != b.x ? a.x.CompareTo(b.x) : a.y.CompareTo(b.y));
            var h = new List<Vector2>(pts.Count + 1);
            float Cross(Vector2 o, Vector2 a, Vector2 b) => (a.x - o.x) * (b.y - o.y) - (a.y - o.y) * (b.x - o.x);
            for (int i = 0; i < pts.Count; i++) { while (h.Count >= 2 && Cross(h[h.Count - 2], h[h.Count - 1], pts[i]) <= 0f) h.RemoveAt(h.Count - 1); h.Add(pts[i]); }
            for (int i = pts.Count - 2, lo = h.Count + 1; i >= 0; i--) { while (h.Count >= lo && Cross(h[h.Count - 2], h[h.Count - 1], pts[i]) <= 0f) h.RemoveAt(h.Count - 1); h.Add(pts[i]); }
            if (h.Count > 1) h.RemoveAt(h.Count - 1);
            return h;
        }

        static float RAt(float[] R, float ang)
        {
            float f = ang / (2f * Mathf.PI) * Dirs; f = ((f % Dirs) + Dirs) % Dirs;
            int i = Mathf.FloorToInt(f); float t = f - i;
            return Mathf.Lerp(R[i % Dirs], R[(i + 1) % Dirs], t);
        }

        /// <summary>A pad print (metres of code): floor at -depth inside the outline, a wide sloped inner wall (PadWallIn .. the lip: the
        /// shaded side reads from the RTS camera), a lumpy rim of pushed-up snow outside it, a few broken crust clods on the rim's outer
        /// slope. The same seed gives the same rim at every depth (the max blend keeps it, a deeper floor only deepens). The rim's lumps are
        /// taken under its crest (rim = the highest lump), so a rim pressed to the picture's limit stays lumpy.</summary>
        Texture2D PadStamp(float[] R, float half, float depth, float rim, int seed, string name, List<Object> sink)
        {
            int nc = 6 + (int)(Hash(1, 2, seed) * 4f);
            var cx = new float[10]; var cz = new float[10]; var cs = new float[10]; var ch = new float[10]; var ca = new float[10];
            float wallIn = Mathf.Clamp(PadWallIn, 0.3f, 0.95f), rimAt = Mathf.Max(1.02f, PadRimAt), rimOut = Mathf.Max(0.2f, PadRimOut);
            for (int k = 0; k < nc; k++)
            {
                float a = Hash(10 + k, 1, seed) * 6.2832f, rr = RAt(R, a) * (rimAt + 0.1f + rimOut * 0.75f * Hash(10 + k, 2, seed));
                cx[k] = Mathf.Cos(a) * rr; cz[k] = Mathf.Sin(a) * rr; cs[k] = 0.05f + 0.06f * Hash(10 + k, 3, seed);
                ch[k] = rim * (0.25f + 0.35f * Hash(10 + k, 4, seed)); ca[k] = a;
            }
            return TexHm(PadN, half, (x, z) =>
            {
                float d = Mathf.Sqrt(x * x + z * z), ang = Mathf.Atan2(z, x), Ra = Mathf.Max(0.05f, RAt(R, ang)), rho = d / Ra;
                float lump = (0.62f + 0.73f * VN(x * 4.5f + 11f, z * 4.5f + 3f, seed)) / 1.35f;
                float reach = 0.85f + 0.3f * VN(x * 2.2f + 5f, z * 2.2f + 7f, seed + 2);                    // the rim's outer edge is ragged
                float inside = 1f - SS(wallIn, 1.02f, rho);
                float floorN = (VN(x * 9f + 1f, z * 9f + 2f, seed + 1) - 0.5f) * 0.02f;
                float rimK = SS(0.95f, rimAt, rho) * (1f - SS(rimAt, rimAt + rimOut * reach, rho));
                float h = (-depth + floorN) * inside + rim * lump * rimK;
                for (int k = 0; k < nc; k++)
                {   // clods: low lumps lying along the radius
                    float dx = x - cx[k], dz = z - cz[k], c0 = Mathf.Cos(ca[k]), s0 = Mathf.Sin(ca[k]);
                    float u = (dx * c0 + dz * s0) / (cs[k] * 1.7f), v = (dz * c0 - dx * s0) / cs[k];
                    h += ch[k] * Mathf.Exp(-(u * u + v * v));
                }
                return h;
            }, "OZ_ShuttlePrint" + name, sink);
        }

        Texture2D PadPack(float[] R, float half, float packed, string name, List<Object> sink) =>
            Tex8(64, (x, z) =>
            {
                float X = x * half, Z = z * half, d = Mathf.Sqrt(X * X + Z * Z), rho = d / Mathf.Max(0.05f, RAt(R, Mathf.Atan2(Z, X)));
                return packed * (1f - SS(0.86f, 1.02f, rho));
            }, "OZ_ShuttlePrintPack" + name, sink);

        /// <summary>The ploughed heap (pad radii; the front is +z): a crescent mound ahead of the print with clods (cHeap: the class's code).</summary>
        float HeapH(float x, float z)
        {
            float d = Mathf.Sqrt(x * x + z * z); if (d < 1e-4f) return 0f;
            float cosA = z / d, front = SS(0.2f, 0.75f, cosA);
            float lump = (0.6f + 0.8f * VN(x * 2.6f + 3f, z * 2.6f + 9f, 5501)) / 1.4f;
            float bump = Mathf.Exp(-Mathf.Pow((d - (1.22f + 0.1f * VN(x * 1.3f, z * 1.3f, 5502))) / 0.28f, 2f));
            float clod = 0f;
            for (int k = 0; k < 4; k++)
            {
                float a = (0.35f + 0.3f * Hash(k, 1, 5503)) * Mathf.PI * (k % 2 == 0 ? 1f : -1f) * 0.5f + Mathf.PI * 0.5f, rr = 1.5f + 0.35f * Hash(k, 2, 5503);
                float dx = x - Mathf.Cos(a) * rr, dz = z - Mathf.Sin(a) * rr; clod += 0.35f * Mathf.Exp(-(dx * dx + dz * dz) / 0.025f);
            }
            return cHeap * (front * lump * bump + clod * front);
        }

        /// <summary>The take-off's drag (pad radii; toward +z): the rim bitten through on that side, a tongue of loose snow out to DragReach
        /// radii, widening and breaking up into clods (cDrag / cBite: the class's codes).</summary>
        float DragH(float x, float z)
        {
            float d = Mathf.Sqrt(x * x + z * z); if (d < 1e-4f) return 0f;
            float reachZ = Mathf.Max(1.6f, DragReach);
            float cosA = z / d, ang = Mathf.Acos(Mathf.Clamp(cosA, -1f, 1f));
            float bite = -cBite * (1f - SS(0.55f, 0.85f, ang)) * Mathf.Exp(-Mathf.Pow((d - 1.03f) / 0.16f, 2f));
            float width = 0.8f + 0.3f * Mathf.Max(0f, z - 1f);                                             // widens as it goes out
            float side = Mathf.Abs(x) / Mathf.Max(0.05f, width);
            float tongue = cDrag * (0.55f + 0.6f * VN(x * 3.1f + 2f, z * 3.1f + 6f, 6601)) / 1.15f * SS(0.95f, 1.25f, z) * (1f - SS(reachZ * 0.55f, reachZ, z)) * (1f - SS(0.55f, 1.0f, side));
            float clod = 0f;
            for (int k = 0; k < 7; k++)
            {
                float cz = 1.3f + (reachZ - 1.1f) * Hash(k, 1, 6602), cx0 = (Hash(k, 2, 6602) - 0.5f) * 0.9f * (0.6f + 0.4f * cz);
                float dx = x - cx0, dz = z - cz; clod += (0.5f + 0.5f * Hash(k, 3, 6602)) * Mathf.Exp(-(dx * dx * 1.6f + dz * dz) / 0.035f);
            }
            return bite + tongue + cDrag * 0.8f * clod;
        }

        /// <summary>The wash ring (wash radii): a shallow streaky scour under the engines and a narrow, lumpy, rayed deposit ring of blown
        /// powder (cScour / cDep: the class's codes; the rays' peak is the deposit's height).</summary>
        float WashH(float x, float z)
        {
            float r = Mathf.Sqrt(x * x + z * z), a = Mathf.Atan2(z, x);
            float rays = WashRays(a);
            float ringR = 1.05f + 0.07f * (VN(Mathf.Cos(a) * 1.2f + 20f, Mathf.Sin(a) * 1.2f + 20f, 7703) - 0.5f);
            float scour = -cScour * (1f - SS(0.45f, 0.95f, r)) * (0.7f + 0.3f * VN(x * 3f + 1f, z * 3f + 4f, 7704)) * (0.75f + 0.25f * rays);
            float dep = cDep * rays * Mathf.Exp(-Mathf.Pow((r - ringR) / 0.11f, 2f));
            return scour + dep;
        }

        /// <summary>0.3 .. 1 by direction: the downwash's streaks.</summary>
        static float WashRays(float a) =>
            Mathf.Clamp01(0.3f + 0.75f * VN(Mathf.Cos(a) * 3.2f + 40f, Mathf.Sin(a) * 3.2f + 40f, 7701) * (0.6f + 0.6f * VN(Mathf.Cos(a) * 9f + 60f, Mathf.Sin(a) * 9f + 60f, 7702)));

        /// <summary>The scoured floor's packing (wash radii): streaks along the rays, none at the very middle under the hull, nothing outside.</summary>
        static float WashPackAt(float x, float z)
        {
            float r = Mathf.Sqrt(x * x + z * z), a = Mathf.Atan2(z, x), rays = WashRays(a);
            return WashPacked * SS(0.2f, 0.5f, r) * (1f - SS(0.8f, 1.0f, r)) * Mathf.Clamp01((rays - 0.35f) * 1.6f);
        }

        // ---------------------------------------------------------------------------------------------------- texture makers
        delegate float Field(float x, float z);

        /// <summary>A height stamp: f(x, z) in metres over a square of +-half (x, z in the field's own units), stored as the trail picture's
        /// code s = 0.5 + h / 0.8 in a half-float (0.5 exactly outside: nothing changes there), faded to 0 over the last 12 % of the square.</summary>
        Texture2D TexHm(int N, float half, Field f, string name, List<Object> sink)
        {
            var px = new ushort[N * N];
            for (int j = 0; j < N; j++)
                for (int i = 0; i < N; i++)
                {
                    float u = (i + 0.5f) / N * 2f - 1f, v = (j + 0.5f) / N * 2f - 1f;
                    float e = Mathf.Clamp01((1f - Mathf.Max(Mathf.Abs(u), Mathf.Abs(v))) / 0.12f);
                    float h = f(u * half, v * half) * e;
                    px[j * N + i] = Mathf.FloatToHalf(Mathf.Clamp01(0.5f + h / 0.8f));
                }
            var t = new Texture2D(N, N, TextureFormat.RHalf, false, true) { name = name, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.DontSave };
            t.SetPixelData(px, 0); t.Apply(false, true);
            sink.Add(t); return t;
        }

        /// <summary>A packed stamp: f(u, v) over -1..1, 0..1, 8 bits.</summary>
        Texture2D Tex8(int N, Field f, string name, List<Object> sink)
        {
            var px = new byte[N * N];
            for (int j = 0; j < N; j++)
                for (int i = 0; i < N; i++)
                {
                    float u = (i + 0.5f) / N * 2f - 1f, v = (j + 0.5f) / N * 2f - 1f;
                    float e = Mathf.Clamp01((1f - Mathf.Max(Mathf.Abs(u), Mathf.Abs(v))) / 0.12f);
                    px[j * N + i] = (byte)Mathf.Clamp(Mathf.RoundToInt(f(u, v) * e * 255f), 0, 255);
                }
            var t = new Texture2D(N, N, TextureFormat.R8, false, true) { name = name, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.DontSave };
            t.SetPixelData(px, 0); t.Apply(false, true);
            sink.Add(t); return t;
        }

        static float Hash(int x, int y, int s)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263) + (uint)s * 1274126177u;
                h = (h ^ (h >> 13)) * 1274126177u; h ^= h >> 16;
                return (h & 0xFFFFFFu) / 16777215f;
            }
        }
        static float SS(float a, float b, float x) { float t = Mathf.Clamp01((x - a) / (b - a)); return t * t * (3f - 2f * t); }
        static float VN(float x, float y, int s)
        {
            int xi = Mathf.FloorToInt(x), yi = Mathf.FloorToInt(y); float fx = x - xi, fy = y - yi;
            fx = fx * fx * (3f - 2f * fx); fy = fy * fy * (3f - 2f * fy);
            return Mathf.Lerp(Mathf.Lerp(Hash(xi, yi, s), Hash(xi + 1, yi, s), fx), Mathf.Lerp(Hash(xi, yi + 1, s), Hash(xi + 1, yi + 1, s), fx), fy);
        }
    }
}

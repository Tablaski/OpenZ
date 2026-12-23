using System;
using System.Collections.Generic;
using OpenZ.Sim;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace OpenZ
{
                 
                                                                                                                                        
                                                                                                                                         
                                                                                                                                           
                                                                 
                                                                                                                                           
                                                                                                                                             
                                                                                                                                               
                                                                
                            
                                                                                                                                              
                                                                                                                                           
                                                                                                                                           
                                                  
                                                                                                                                                  
                                                                                                              
                                                                                                                                          
                                                                                                                                                 
                                                                                                                
               
                                                                                                                                            
                                                                                                                                        
                                                                                                     
                  
    public static class OzRepairBayFit
    {
        public static bool On = true, FitOn = true, HoldOn = true, DeckOn = true, HookOn = true;
        /// <summary>Test player argument -ozbayapron 0: the big tanks drive onto the pad as before (ZGame reads it with oz_repair_apron).</summary>
        public static bool ApronArg = true;
        public const float Cell = 0.1f;
        /// <summary>Air kept over a part (m), the hook's air over the hull (m), the deck height that counts as the lane (m, a vehicle lifted onto
        /// a plate higher than this + 0.08 is a worse place).</summary>
        public const float Air = 0.05f, HookAirM = 0.12f, LaneDeck = 0.95f;
                                                                                                                                           
                                                                                                                                                      
        public const float Sink = 0.08f;
        /// <summary>The hull's turn onto the door axis (deg/s), the drawn offset's ease out after the trip (share/s), the ramp of the offset
        /// before the door (m), the map build's share of a frame (ms).</summary>
        public static float TurnDegPerSec = 70f, EaseOutPerSec = 0.6f, RampM = 5.5f, BuildBudgetMs = 1.5f;
                                              
        public static int MapsBuilt, Solves, SolvesClear, Squeezed, HookFrames, HookLifts, HeldFrames, DeckReads, Measures, ClimbFrames;
        public static float MapMs, SolveMsMax;
        public static string Last = "-";

        public static string Status() => $"repair bay fit {(On ? "on" : "OFF")} (fit {FitOn}, hold {HoldOn}, deck {DeckOn}, hook {HookOn}): maps {MapsBuilt} ({MapMs:0.0} ms), "
            + $"kinds measured {Measures}, fits {Solves} (clear {SolvesClear}, squeezed {Squeezed}, longest {SolveMsMax:0.0} ms), hook frames {HookFrames} (lifted {HookLifts}), "
            + $"hull held {HeldFrames} frames, deck reads {DeckReads}, ramp climb frames {ClimbFrames}; last: {Last}";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            stations.Clear(); fits.Clear(); shapes.Clear(); maps.Clear(); liveN = 0; Decks = 0; liveFrame = -1;
            MapsBuilt = Solves = SolvesClear = Squeezed = HookFrames = HookLifts = HeldFrames = DeckReads = Measures = ClimbFrames = 0; MapMs = SolveMsMax = 0f; Last = "-";
            SceneManager.sceneLoaded -= Loaded; SceneManager.sceneLoaded += Loaded;
        }

        static void Loaded(Scene s, LoadSceneMode m) { if (m == LoadSceneMode.Single) { stations.Clear(); fits.Clear(); liveN = 0; Decks = 0; } }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Boot()
        {
            if (!OzRelease.IsRelease)
            {
                try
                {
                    var a = Environment.GetCommandLineArgs();
                    for (int i = 0; i + 1 < a.Length; i++)
                    {
                        if (string.Equals(a[i], "-ozbayfit", StringComparison.OrdinalIgnoreCase)) On = a[i + 1].Trim() != "0";
                        if (string.Equals(a[i], "-ozbayapron", StringComparison.OrdinalIgnoreCase)) ApronArg = a[i + 1].Trim() != "0";
                        if (string.Equals(a[i], "-ozbayholo", StringComparison.OrdinalIgnoreCase)) RepairBayView.HoloOn = a[i + 1].Trim() != "0";
                    }
                }
                catch { }
            }
            Debug.Log($"[OpenZ] repair bay fit (kit repair16_station): {(On ? "on" : "OFF")}, big tanks on the apron {(ApronArg ? "allowed" : "OFF")}, the station's hologram stream {(RepairBayView.HoloOn ? "on" : "OFF")}");
        }

        // ================================================================== the station map (station frame: x east, z north, y up from the base, m)
        /// <summary>Per 0.1 m cell of the station's body mesh: F = the highest point at or under 1.25 m (the deck, a ledge), C = the lowest point
        /// over 1.25 m (a wall, the beam's underside), H = the highest point.</summary>
        public sealed class Map
        {
            public const float X0 = -5.2f, Z0 = -4.6f, Split = 1.25f; public const int NX = 104, NZ = 92;
            public readonly float[] F = new float[NX * NZ], C = new float[NX * NZ], H = new float[NX * NZ];
            public bool Done; public int Points;
            readonly Vector3[] fv; readonly int[] tri; int at, frame = -1; float ms;

            public Map(Mesh mesh, Matrix4x4 toFrame)
            {
                var vs = mesh.vertices; fv = new Vector3[vs.Length];
                for (int i = 0; i < vs.Length; i++) { var p = toFrame.MultiplyPoint3x4(vs[i]); fv[i] = new Vector3(-p.x, p.y, -p.z); }
                tri = mesh.triangles;
                for (int i = 0; i < F.Length; i++) { F[i] = 0f; C[i] = 99f; H[i] = -1f; }
            }

                                                                                                            
            public bool Step(float budgetMs)
            {
                if (Done) return true;
                if (frame == Time.frameCount) return false;
                frame = Time.frameCount;
                var sw = System.Diagnostics.Stopwatch.StartNew();
                while (at + 2 < tri.Length)
                {
                    Tri(fv[tri[at]], fv[tri[at + 1]], fv[tri[at + 2]]); at += 3;
                    if ((at & 255) == 0 && sw.Elapsed.TotalMilliseconds > budgetMs) break;
                }
                ms += (float)sw.Elapsed.TotalMilliseconds;
                if (at + 2 >= tri.Length) { Done = true; MapsBuilt++; MapMs = ms; Debug.Log($"[OpenZ] repair bay fit: the station map is built ({tri.Length / 3} triangles, {Points} points, {ms:0.0} ms over the frames)"); }
                return Done;
            }

            void Tri(Vector3 a, Vector3 b, Vector3 c)
            {
                float L = Mathf.Max((a - b).magnitude, Mathf.Max((b - c).magnitude, (c - a).magnitude));
                int n = Mathf.Clamp(Mathf.CeilToInt(L / 0.07f), 1, 400);
                float inv = 1f / n;
                for (int u = 0; u <= n; u++)
                    for (int v = 0; v <= n - u; v++)
                    {
                        int w = n - u - v;
                        float x = (a.x * u + b.x * v + c.x * w) * inv, y = (a.y * u + b.y * v + c.y * w) * inv, z = (a.z * u + b.z * v + c.z * w) * inv;
                        int ix = (int)Mathf.Floor((x - X0) / Cell), iz = (int)Mathf.Floor((z - Z0) / Cell);
                        if (ix < 0 || iz < 0 || ix >= NX || iz >= NZ) continue;
                        int q = iz * NX + ix; Points++;
                        if (y > H[q]) H[q] = y;
                        if (y <= Split) { if (y > F[q]) F[q] = y; }
                        else if (y < C[q]) C[q] = y;
                    }
            }

            /// <summary>The deck's height under a frame point (bilinear over the cells; 0 off the deck).</summary>
            public float DeckAt(float x, float z)
            {
                float fx = (x - X0) / Cell - 0.5f, fz = (z - Z0) / Cell - 0.5f;
                int i = (int)Mathf.Floor(fx), k = (int)Mathf.Floor(fz); float u = fx - i, w = fz - k;
                float f00 = Fv(i, k), f10 = Fv(i + 1, k), f01 = Fv(i, k + 1), f11 = Fv(i + 1, k + 1);
                return Mathf.Lerp(Mathf.Lerp(f00, f10, u), Mathf.Lerp(f01, f11, u), w);
            }
            float Fv(int i, int k) => i < 0 || k < 0 || i >= NX || k >= NZ ? 0f : F[k * NX + i];
        }

                                                                                                                                                  
        public sealed class St
        {
            public int id; public Transform root; public Map map; public Matrix4x4 w2l; public float rootY;
            public float wx0, wx1, wz0, wz1;
            public bool hook; public float hx0, hx1, hz0, hz1, hookTop;
            public int keepUntil = -1; public bool live;
            public Vector3 ToFrame(Vector3 w) { var p = w2l.MultiplyPoint3x4(w); return new Vector3(-p.x, p.y, -p.z); }
            public Vector3 ToWorld(Vector3 f) => root.TransformPoint(new Vector3(-f.x, f.y, -f.z));
            public Vector3 VecToWorld(Vector3 f) => root.TransformVector(new Vector3(-f.x, f.y, -f.z));
        }

        static readonly Dictionary<int, St> stations = new Dictionary<int, St>();
        static readonly Dictionary<Mesh, Map> maps = new Dictionary<Mesh, Map>();

                                                                                                                                                      
        static MeshFilter Body(GameObject go)
        {
            MeshFilter best = null; int n = 0;
            foreach (var f in go.GetComponentsInChildren<MeshFilter>(true))
            {
                if (!f.sharedMesh || f.name.StartsWith("anim_") || f.name.StartsWith("OZ_")) continue;
                var r = f.GetComponent<MeshRenderer>(); if (!r || !r.sharedMaterial) continue;
                if (f.sharedMesh.vertexCount > n) { n = f.sharedMesh.vertexCount; best = f; }
            }
            return best;
        }

        static St Station(ZGame g, ZObject b)
        {
            if (stations.TryGetValue(b.Id, out var s) && s.root && (s.map != null || Time.frameCount < s.keepUntil)) return s;                                   
            if (g == null || !g.StaticViews.TryGetValue(b.Id, out var go) || !go) return null;
            s = new St { id = b.Id, root = go.transform, w2l = go.transform.worldToLocalMatrix, rootY = go.transform.position.y };
            stations[b.Id] = s;
            var mf = Body(go);
            if (mf && mf.sharedMesh && mf.sharedMesh.isReadable && !mf.sharedMesh.name.Contains("_without_crane"))
            {
                if (!maps.TryGetValue(mf.sharedMesh, out s.map)) { s.map = new Map(mf.sharedMesh, go.transform.worldToLocalMatrix * mf.transform.localToWorldMatrix); maps[mf.sharedMesh] = s.map; }
            }
            else
            {   // the hook still gets its cap (it needs no map); the fit waits
                s.keepUntil = Time.frameCount + 300;
                Last = $"station #{b.Id}: no readable body mesh (or its crane is split off for a shuttle): drawn as before";
            }
            float x0 = float.MaxValue, x1 = float.MinValue, z0 = float.MaxValue, z1 = float.MinValue;
            foreach (var c in new[] { new Vector3(Map.X0, 0f, Map.Z0), new Vector3(Map.X0 + Map.NX * Cell, 0f, Map.Z0), new Vector3(Map.X0, 0f, Map.Z0 + Map.NZ * Cell), new Vector3(Map.X0 + Map.NX * Cell, 0f, Map.Z0 + Map.NZ * Cell) })
            {
                var w = s.ToWorld(c); x0 = Mathf.Min(x0, w.x); x1 = Mathf.Max(x1, w.x); z0 = Mathf.Min(z0, w.z); z1 = Mathf.Max(z1, w.z);
            }
            s.wx0 = x0; s.wx1 = x1; s.wz0 = z0; s.wz1 = z1;
            return s;
        }

        // ================================================================== a vehicle kind's shape (heading frame: x right, z forward, y over its ground, m)
        /// <summary>The union of the kind's part boxes per 0.1 m cell (lowest bottom, highest top), per column (its front, lowest bottom,
        /// highest top: the straight drive sweeps it) and its track cells (bottom under 0.2 m: what it stands on).</summary>
        public sealed class Shape
        {
            public string key; public int nx, nz; public float sx0, sz0; public float[] bot, top;
            public float[] colX, colFront, colBot, colTop; public int cols;
            public float[] tx, tz; public int tracks;
            public float front, rear, x0, x1, maxTop;
            public float TopAt(float x, float z)
            {
                int i = (int)Mathf.Floor((x - sx0) / Cell), k = (int)Mathf.Floor((z - sz0) / Cell);
                if (i < 0 || k < 0 || i >= nx || k >= nz) return -99f;
                return top[k * nx + i];
            }
        }

        static readonly Dictionary<string, Shape> shapes = new Dictionary<string, Shape>();
                                                                                                                                                        
        internal static readonly List<Vector3> BoxMin = new List<Vector3>(128), BoxMax = new List<Vector3>(128);
        internal static bool ShapeKnown(string key, out Shape s) => shapes.TryGetValue(key, out s);

        internal static Shape ShapeFrom(string key)
        {
            int n = BoxMin.Count; if (n == 0) return null;
            float x0 = float.MaxValue, x1 = float.MinValue, z0 = float.MaxValue, z1 = float.MinValue, yt = float.MinValue;
            for (int i = 0; i < n; i++) { x0 = Mathf.Min(x0, BoxMin[i].x); x1 = Mathf.Max(x1, BoxMax[i].x); z0 = Mathf.Min(z0, BoxMin[i].z); z1 = Mathf.Max(z1, BoxMax[i].z); yt = Mathf.Max(yt, BoxMax[i].y); }
            var s = new Shape { key = key, front = z1, rear = z0, x0 = x0, x1 = x1, maxTop = yt };
            s.sx0 = Mathf.Floor(x0 / Cell) * Cell; s.sz0 = Mathf.Floor(z0 / Cell) * Cell;
            s.nx = Mathf.Max(1, Mathf.CeilToInt((x1 - s.sx0) / Cell)); s.nz = Mathf.Max(1, Mathf.CeilToInt((z1 - s.sz0) / Cell));
            s.bot = new float[s.nx * s.nz]; s.top = new float[s.nx * s.nz];
            for (int i = 0; i < s.bot.Length; i++) { s.bot[i] = 99f; s.top[i] = -99f; }
            for (int b = 0; b < n; b++)
            {
                var mn = BoxMin[b]; var mx = BoxMax[b];
                int i0 = Mathf.Clamp((int)Mathf.Floor((mn.x - s.sx0) / Cell), 0, s.nx - 1), i1 = Mathf.Clamp((int)Mathf.Floor((mx.x - s.sx0 - 1e-4f) / Cell), 0, s.nx - 1);
                int k0 = Mathf.Clamp((int)Mathf.Floor((mn.z - s.sz0) / Cell), 0, s.nz - 1), k1 = Mathf.Clamp((int)Mathf.Floor((mx.z - s.sz0 - 1e-4f) / Cell), 0, s.nz - 1);
                for (int k = k0; k <= k1; k++) for (int i = i0; i <= i1; i++) { int q = k * s.nx + i; if (mn.y < s.bot[q]) s.bot[q] = mn.y; if (mx.y > s.top[q]) s.top[q] = mx.y; }
            }
            s.colX = new float[s.nx]; s.colFront = new float[s.nx]; s.colBot = new float[s.nx]; s.colTop = new float[s.nx];
            var tx = new List<float>(); var tz = new List<float>();
            for (int i = 0; i < s.nx; i++)
            {
                int kf = -1; float cb = 99f, ct = -99f;
                for (int k = 0; k < s.nz; k++)
                {
                    int q = k * s.nx + i; if (s.top[q] < -50f) continue;
                    kf = k; cb = Mathf.Min(cb, s.bot[q]); ct = Mathf.Max(ct, s.top[q]);
                    if (s.bot[q] < 0.2f) { tx.Add(s.sx0 + (i + 0.5f) * Cell); tz.Add(s.sz0 + (k + 0.5f) * Cell); }
                }
                if (kf < 0) continue;
                s.colX[s.cols] = s.sx0 + (i + 0.5f) * Cell; s.colFront[s.cols] = s.sz0 + (kf + 1) * Cell; s.colBot[s.cols] = cb; s.colTop[s.cols] = ct; s.cols++;
            }
            s.tx = tx.ToArray(); s.tz = tz.ToArray(); s.tracks = s.tx.Length;
            shapes[key] = s; Measures++;
            Debug.Log($"[OpenZ] repair bay fit: kind {key} measured: {x1 - x0:0.00} m wide, {z1 - z0:0.00} m long (nose {z1:+0.00;-0.00}), {yt:0.00} m tall, {n} parts");
            return s;
        }

        // ================================================================== the fit
        public sealed class Fit
        {
            public St s; public Shape shape; public Vector2 stop, off; public float root; public bool clear, apron; public int clash;
            public Vector3 offWorld; public float doorYaw, zFull, zStart;
            /// <summary>How much of the drawn offset the vehicle carries at its rules point (0..1), and its rate per metre north.</summary>
            public float Weight(Vector3 simWorld, out float dwdz)
            {
                var f = s.ToFrame(simWorld);
                float span = Mathf.Max(0.5f, zFull - zStart), u = Mathf.Clamp01((f.z - zStart) / span);
                float lat = 1f - Mathf.Clamp01((Mathf.Abs(f.x - stop.x) - 3f) / 3f);
                dwdz = u > 0f && u < 1f ? 6f * u * (1f - u) / span * lat : 0f;
                return u * u * (3f - 2f * u) * lat;
            }
        }

        static readonly Dictionary<string, Fit> fits = new Dictionary<string, Fit>();
        static Vector2[] cands;

        /// <summary>The candidate offsets from the rules' point, nearest first (|dx| + |dz|; x -1.0..+3.0 m, z -3.0..+2.0 m, 0.1 m steps).</summary>
        static Vector2[] Cands()
        {
            if (cands != null) return cands;
            var l = new List<Vector2>();
            for (int i = -10; i <= 30; i++) for (int k = -30; k <= 20; k++) l.Add(new Vector2(i * 0.1f, k * 0.1f));
            l.Sort((a, b) => (Mathf.Abs(a.x) + Mathf.Abs(a.y)).CompareTo(Mathf.Abs(b.x) + Mathf.Abs(b.y)));
            return cands = l.ToArray();
        }

        /// <summary>The fit of this vehicle on its trip to station b (null while the station's map is still being built or the kind is not
        /// measured yet: the vehicle is drawn as before meanwhile).</summary>
        internal static Fit For(ZGame g, ZObject b, UnitView v)
        {
            if (!On || g == null || b == null || !v || v.Obj == null) return null;
            var s = Station(g, b); if (s == null || s.map == null) return null;
            if (!s.map.Done && !s.map.Step(BuildBudgetMs)) return null;
            var sh = v.BayShape(); if (sh == null) return null;
            bool apron = ZObject.RepairApronFor(v.Obj);
            string key = b.Id + "|" + sh.key + (apron ? "|apron" : "|pad");
            if (fits.TryGetValue(key, out var fit)) return fit;
            int px, py; if (apron) b.GetRepairEntrance(out px, out py); else b.GetRepairCenter(out px, out py);
            var sf = s.ToFrame(ZGame.PxToWorld(px, py));
            fit = Solve(s, sh, new Vector2(sf.x, sf.z)); fit.apron = apron;
            var door = s.root.TransformDirection(new Vector3(0f, 0f, -1f));
            fit.doorYaw = Mathf.Atan2(door.x, door.z) * Mathf.Rad2Deg;
            fit.zFull = -4.0f - sh.front - 0.1f; fit.zStart = fit.zFull - RampM;
            fit.offWorld = s.VecToWorld(new Vector3(fit.off.x, 0f, fit.off.y)); fit.offWorld.y = 0f;
            fits[key] = fit;
            Last = $"{sh.key} at station #{b.Id} ({(apron ? "apron" : "pad")}): drawn {fit.off.x:+0.0;-0.0} m east, {fit.off.y:+0.0;-0.0} m north of the rules' point, standing at {fit.root:0.00} m, "
                 + (fit.clear ? "clear of every part" : $"SQUEEZED ({fit.clash} cells touch)");
            Debug.Log("[OpenZ] repair bay fit: " + Last);
            return fit;
        }

        static Fit Solve(St s, Shape sh, Vector2 stop)
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();
            var cs = Cands(); var m = s.map;
            float bestScore = float.MaxValue; Vector2 best = Vector2.zero; float bestRoot = 0f; bool found = false;
            for (int c = 0; c < cs.Length; c++)
            {
                float d = Mathf.Abs(cs[c].x) + Mathf.Abs(cs[c].y);
                if (found && d >= bestScore) break;
                float cx = stop.x + cs[c].x, cz = stop.y + cs[c].y;
                float root = Root(m, sh, cx, cz);
                float score = d + (root > LaneDeck + 0.08f ? 1.5f : 0f);
                if (found && score >= bestScore) continue;
                if (Clashes(s, sh, cx, cz, root, true) == 0) { found = true; bestScore = score; best = cs[c]; bestRoot = root; }
            }
            var fit = new Fit { s = s, shape = sh, stop = stop, clear = found };
            if (!found)
            {   // nothing clear: the least touching place
                int least = int.MaxValue;
                for (int c = 0; c < cs.Length; c++)
                {
                    float cx = stop.x + cs[c].x, cz = stop.y + cs[c].y, root = Root(m, sh, cx, cz);
                    int n = Clashes(s, sh, cx, cz, root, false, least);
                    if (n < least) { least = n; best = cs[c]; bestRoot = root; }
                }
                fit.clash = least; Squeezed++;
            }
            else SolvesClear++;
            fit.off = best; fit.root = bestRoot; Solves++;
            SolveMsMax = Mathf.Max(SolveMsMax, (float)sw.Elapsed.TotalMilliseconds);
            return fit;
        }

        /// <summary>What it stands on there: the highest deck cell under its track cells (0 = the ground).</summary>
        static float Root(Map m, Shape sh, float cx, float cz)
        {
            float r = 0f;
            for (int t = 0; t < sh.tracks; t++)
            {
                int i = (int)Mathf.Floor((cx + sh.tx[t] - Map.X0) / Cell), k = (int)Mathf.Floor((cz + sh.tz[t] - Map.Z0) / Cell);
                if (i < 0 || k < 0 || i >= Map.NX || k >= Map.NZ) continue;
                float f = m.F[k * Map.NX + i]; if (f > r) r = f;
            }
            return r;
        }

        /// <summary>Cells where the straight drive in from the door to this place meets a solid part (a wall, the beam, a box, a ledge, the
        /// hook's column at its highest): per column of the vehicle, every station cell from the map's south edge to its front.</summary>
        static int Clashes(St s, Shape sh, float cx, float cz, float root, bool first, int cap = int.MaxValue)
        {
            var m = s.map; int n = 0;
            for (int c = 0; c < sh.cols; c++)
            {
                float x = cx + sh.colX[c];
                int i = (int)Mathf.Floor((x - Map.X0) / Cell); if (i < 0 || i >= Map.NX) continue;
                int k1 = Mathf.Min(Map.NZ - 1, (int)Mathf.Floor((cz + sh.colFront[c] - Map.Z0) / Cell - 1e-4f)); if (k1 < 0) continue;
                float b = root + sh.colBot[c], t = root + sh.colTop[c] + Air;
                bool hookCol = s.hook && x >= s.hx0 && x <= s.hx1 && t > s.hookTop;
                for (int k = 0; k <= k1; k++)
                {
                    int q = k * Map.NX + i;
                    bool bad = (t > m.C[q] && b < m.H[q]) || b < m.F[q] - Sink;
                    if (!bad && hookCol) { float z = Map.Z0 + (k + 0.5f) * Cell; bad = z >= s.hz0 && z <= s.hz1; }
                    if (bad) { n++; if (first || n >= cap) return n; }                                                                                                     
                }
            }
            return n;
        }

        /// <summary>UnitView.BaySamples: the highest deck point (world height) under the shape's track cells in its front half and in its rear
        /// half, the vehicle standing at p with heading fwd; false = no track cell over the deck (or no map yet). A half with none is MinValue.</summary>
        internal static bool StandUnder(Fit fit, Vector3 p, Vector3 fwd, Vector3 right, out float front, out float rear)
        {
            front = rear = float.MinValue;
            var s = fit.s; var sh = fit.shape; if (s == null || s.map == null || !s.map.Done || !s.root || sh.tracks == 0) return false;
            if (p.x < s.wx0 - 4f || p.x > s.wx1 + 4f || p.z < s.wz0 - 4f || p.z > s.wz1 + 4f) return false;
            var m = s.map; float midZ = 0.5f * (sh.front + sh.rear); bool any = false;
            for (int t = 0; t < sh.tracks; t++)
            {
                var f = s.ToFrame(p + right * sh.tx[t] + fwd * sh.tz[t]);
                int i = (int)Mathf.Floor((f.x - Map.X0) / Cell), k = (int)Mathf.Floor((f.z - Map.Z0) / Cell);
                if (i < 0 || k < 0 || i >= Map.NX || k >= Map.NZ) continue;
                float y = m.F[k * Map.NX + i]; if (y < 0.05f) continue;
                y += s.rootY; any = true;
                if (sh.tz[t] >= midZ) { if (y > front) front = y; } else if (y > rear) rear = y;
            }
            return any;
        }

        // ================================================================== the deck under GroundY while a bay is in use
        /// <summary>Stations whose deck GroundY reads now (ZGame.GroundY's fast test: 0 = GroundY exactly as before).</summary>
        public static int Decks;
        static readonly St[] live = new St[8]; static int liveN, liveFrame = -1;

        /// <summary>UnitView.BayHold, each frame of a vehicle's trip: this station's deck is ground for a few frames more.</summary>
        internal static void KeepDeck(Fit f)
        {
            if (!DeckOn || f == null || f.s == null) return;
            var s = f.s; s.keepUntil = Time.frameCount + 8;
            if (s.live) return;
            if (liveN >= live.Length) return;
            s.live = true; live[liveN++] = s; Decks = liveN;
        }

                                                                                                                                           
        public static float OverDeck(ZGame g, float x, float z) => OverVisibleDeck(x, z, g.GroundYBase(x, z));

        internal static float OverVisibleDeck(float x, float z, float gy)
        {
            if (liveFrame != Time.frameCount)
            {
                liveFrame = Time.frameCount;
                for (int i = liveN - 1; i >= 0; i--)
                    if (live[i] == null || !live[i].root || Time.frameCount > live[i].keepUntil) { if (live[i] != null) live[i].live = false; live[i] = live[liveN - 1]; live[--liveN] = null; }
                Decks = liveN;
            }
            for (int i = 0; i < liveN; i++)
            {
                var s = live[i];
                if (x < s.wx0 || x > s.wx1 || z < s.wz0 || z > s.wz1 || s.map == null || !s.map.Done) continue;
                var f = s.ToFrame(new Vector3(x, 0f, z));
                float d = s.map.DeckAt(f.x, f.z);
                if (d < 0.3f) continue;
                float y = s.rootY + d; DeckReads++;
                if (y > gy) gy = y;
            }
            return gy;
        }

                                                                                                            
                                                                                                                                            
                                                                                                                                             
                                                        
        public static int ProofNow(UnitView v, out string line)
        {
            line = "no fit in use";
            var fit = v ? v.BayFitNow : null; if (fit == null || fit.s == null || fit.s.map == null || !fit.s.map.Done || fit.shape == null) return -1;
            var s = fit.s; var m = s.map; var sh = fit.shape;
            var pos = v.transform.position; var q = v.BayTiltNow * Quaternion.Euler(0f, v.BayYawNow, 0f);   // the hull's tilt too (it climbs the door ramp)
            var g0 = pos - new Vector3(0f, v.BayRootLift, 0f);
            float root = g0.y - s.rootY; int n = 0, cells = 0;
            for (int k = 0; k < sh.nz; k++)
                for (int i = 0; i < sh.nx; i++)
                {
                    int c = k * sh.nx + i; if (sh.top[c] < -50f) continue; cells++;
                    float lx = sh.sx0 + (i + 0.5f) * Cell, lz = sh.sz0 + (k + 0.5f) * Cell;
                    var fb = s.ToFrame(g0 + q * new Vector3(lx, sh.bot[c], lz)); var ft = s.ToFrame(g0 + q * new Vector3(lx, sh.top[c], lz));
                    int ix = (int)Mathf.Floor((fb.x - Map.X0) / Cell), iz = (int)Mathf.Floor((fb.z - Map.Z0) / Cell);
                    if (ix < 0 || iz < 0 || ix >= Map.NX || iz >= Map.NZ) continue;
                    int qq = iz * Map.NX + ix; float b = fb.y, t = ft.y;
                    if ((t > m.C[qq] && b < m.H[qq]) || b < m.F[qq] - Sink) n++;
                }
            var fr = s.ToFrame(pos);
            string hook = "no hook over it";
            if (s.root)
                foreach (var r in s.root.GetComponentsInChildren<Renderer>())
                    if (r.name == "anim_hook" && v.BayTopUnder(r.bounds.center, r.bounds.extents.x + 0.25f, r.bounds.extents.z + 0.25f, out float top)) { hook = $"hook bottom {r.bounds.min.y - top:+0.00;-0.00} m over the hull under it"; break; }
            line = $"{sh.key}: drawn at station frame x {fr.x:+0.00;-0.00} z {fr.z:+0.00;-0.00}, root {root:0.00} m over the station base, hull {Mathf.DeltaAngle(fit.doorYaw, v.BayYawNow):+0.0;-0.0} deg off the door axis, "
                 + $"lane share {v.BayWeight:0.00}; {n} of {cells} part cells inside the station; {hook}; fit {(fit.clear ? "clear" : "SQUEEZED")} ({fit.off.x:+0.0;-0.0}, {fit.off.y:+0.0;-0.0}) {(fit.apron ? "apron" : "pad")}";
            return n;
        }

        // ================================================================== the hoist hook
                                                                                                                                                  
                                                                                                                                                        
        public static float HookWant(ZObject o, Transform hook, float want, float drop, float maxReel)
        {
            if (!On || !HookOn || o == null || !hook || OzStationCrane.Away(o.Id)) return want;
            var g = ZGame.I; if (g == null) return want;
            var s = Station(g, o); if (s == null) return want;
            var r = hook.GetComponent<Renderer>(); if (!r) return want;
            var hb = r.bounds; float bottom0 = hb.min.y + drop;                                            // the hook's bottom at rest (drop 0)
            var a = s.ToFrame(hb.min); var c = s.ToFrame(hb.max);
            s.hx0 = Mathf.Min(a.x, c.x) - 0.1f; s.hx1 = Mathf.Max(a.x, c.x) + 0.1f; s.hz0 = Mathf.Min(a.z, c.z) - 0.1f; s.hz1 = Mathf.Max(a.z, c.z) + 0.1f;
            s.hookTop = bottom0 + maxReel - s.rootY; s.hook = true;
            if (o.RepairOccupantId < 0 || !g.Views.TryGetValue(o.RepairOccupantId, out var v) || !v) return want;
            if (!v.BayTopUnder(hb.center, hb.extents.x + 0.25f, hb.extents.z + 0.25f, out float top)) return want;
            HookFrames++;
            float allowed = bottom0 - top - HookAirM;
            if (allowed >= want) return want;
            HookLifts++;
            return Mathf.Max(allowed, -maxReel);
        }
    }
}

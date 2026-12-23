                                                                                                                                            
                                                                                                                 
                                                                                                                                
                                                                                                                                   
                                                                                                                                
                                                                                           
                                                                                                                                
                                                                                                                              
                                                                                                                              
                                                                                                                             
                                                                    
                                                                                                                                 
                                                                                                                                  
                                                   
using System;
using System.Collections.Generic;
using UnityEngine;

namespace OpenZ
{
    public sealed partial class OzSnowCaps
    {
                                                                                                                                            
                                                                                                                                          
                                                                                                               
        public static int MinSpots = 4, MaxSpots = 8;
        public static float SpotsPerM2 = 0.7f;
        /// <summary>A puff's radius as a share of the vehicle's footprint diagonal (a 6 m tank: 0.21 to 0.36 m, clamped to 0.08..RadiusCapM).</summary>
        public static float RadiusMin = 0.035f, RadiusMax = 0.06f, RadiusCapM = 0.40f;
        /// <summary>Two puffs' centres keep at least this many times the sum of their radii apart (1 = they just touch; was 0.8 = overlapping).</summary>
        public static float Spacing = 1.05f;
        /// <summary>Up-facing = the triangle's normal within this cosine of the vehicle's up.</summary>
        public static float UpCos = 0.80f;
        /// <summary>No puff within this distance (m, flat) of a seat.</summary>
        public static float SeatClearM = 0.55f;
        /// <summary>The first puff starts at this cap amount, the last at this one (each takes GrowBand more to reach full size).</summary>
        public static float FirstAt = 0.10f, LastAt = 0.66f;

        static readonly string[] IgnoreNames = { "frag", "wreck", "shadow", "blob", "glow", "decal", "select", "collider" };
                                                                                                                                    
                                                                                                                                                  
                                                                                                                                           
                                                                                                                                                
        static readonly string[] OwnCoverNames = { "wheel", "track", "tread", "tyre", "tire", "link", "sprocket", "idler", "guide", "suspension", "hatch", "door", "ladder",
            "rung", "antenna", "aerial", "barrel", "recoil", "muzzle", "rocket", "missile", "lamp", "lens", "owner", "cabin" };   // cabin: the floor inside an open hatch
        static readonly string[] ParentCoverNames = { "wheel", "tyre", "tire", "sprocket", "idler", "hatch", "door", "ladder", "antenna", "aerial", "barrel", "recoil", "rocket", "missile" };
                                                                                                                                                             
        static readonly string[] OwnerNames = { "owner" };
        static bool CoverOnly(Transform t, Transform root)
        {
            if (Has(t.name, OwnCoverNames)) return true;
            for (var x = t.parent; x && x != root; x = x.parent) if (Has(x.name, ParentCoverNames)) return true;
            return false;
        }

        sealed class SpotSet
        {
            public int count, mainPart;
            public int[] part; public bool[] used; public Vector3[] pos; public float[] r, t, squash, yaw; public Matrix4x4[] local;
            public Mesh[] drift;                                                                                              
        }
        static readonly Dictionary<ulong, SpotSet> sets = new Dictionary<ulong, SpotSet>();
        static readonly List<MeshFilter> mfTmp = new List<MeshFilter>(), carriers = new List<MeshFilter>(), covers = new List<MeshFilter>();
        static readonly List<Transform> trTmp = new List<Transform>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetSession() { sets.Clear(); TypesBuilt = TypesWithout = 0; }

        static bool Has(string path, string[] words) { for (int i = 0; i < words.Length; i++) if (path.IndexOf(words[i], StringComparison.OrdinalIgnoreCase) >= 0) return true; return false; }
        static string PathOf(Transform t, Transform root) { string s = t.name; for (var x = t.parent; x && x != root; x = x.parent) s = x.name + "/" + s; return s; }

        /// <summary>A crew figure riding the vehicle (a jeep driver, a hatch commander, a boarding robot): never snowed.</summary>
        static bool RobotPart(Transform t, Transform root)
        {
            for (var x = t; x && x != root; x = x.parent)
            {
                if (x.TryGetComponent<TeamPaint>(out var tp) && tp.IsRobotBody) return true;
                if (x.TryGetComponent<Animator>(out var an) && an.isHuman) return true;
                if (x.TryGetComponent<UnitView>(out var uv) && uv.Obj != null && uv.Obj.IsRobot) return true;
            }
            return false;
        }

        /// <summary>Gives this vehicle its parts and its model's spots (reads the model once per model).</summary>
        void Bind(Cap c)
        {
            ulong key = 1469598103934665603UL; bool keyed = false;
            try
            {
                var v = c.view; var root = v.transform;
                mfTmp.Clear(); carriers.Clear(); covers.Clear(); v.GetComponentsInChildren(false, mfTmp);
                int unread = 0;
                foreach (char ch in c.obj.Type ?? "") { key ^= ch; key *= 1099511628211UL; }
                for (int i = 0; i < mfTmp.Count; i++)
                {
                    var mf = mfTmp[i]; var mesh = mf.sharedMesh; if (!mesh) continue;
                    if (!mf.TryGetComponent<MeshRenderer>(out var mr) || !mr.enabled) continue;
                    if (RobotPart(mf.transform, root)) continue;
                    string path = PathOf(mf.transform, root);
                    if (Has(path, IgnoreNames)) continue;
                    if (!mesh.isReadable) { unread++; continue; }
                    bool cover = CoverOnly(mf.transform, root);
                    (cover ? covers : carriers).Add(mf);
                    key ^= (ulong)(uint)mesh.GetInstanceID() + (cover ? 7UL : 3UL); key *= 1099511628211UL;
                }
                keyed = true;
                if (!sets.TryGetValue(key, out var set))
                {
                    set = carriers.Count > 0 ? Build(root, c.obj.Type, unread) : new SpotSet();
                    sets[key] = set;
                    if (set.count > 0) TypesBuilt++; else TypesWithout++;
                    if (carriers.Count == 0) Debug.Log("[OzSnowCaps] " + c.obj.Type + ": no caps (no carrier part: every readable part is cover-only by its name; cover-only parts " + covers.Count + ", meshes not readable in this build " + unread + ")");
                }
                if (set.count == 0 && set.drift == null) return;
                c.parts = new Transform[carriers.Count]; c.partM = new Matrix4x4[carriers.Count];
                for (int i = 0; i < carriers.Count; i++) c.parts[i] = carriers[i].transform;
                c.main = carriers[Mathf.Clamp(set.mainPart, 0, carriers.Count - 1)].GetComponent<MeshRenderer>();
                layer = c.main ? c.main.gameObject.layer : root.gameObject.layer;
                c.set = set;
            }
            catch (Exception e) { c.set = null; if (keyed && !sets.ContainsKey(key)) { sets[key] = new SpotSet(); TypesWithout++; } Debug.LogWarning("[OzSnowCaps] " + (c.obj != null ? c.obj.Type : "?") + ": no caps, the model read failed: " + e.Message); }
        }

        // ---- the model read (once per model)
        static float[] hi; static int gx, gz; static float gCell; static Vector3 gMin;
        static byte[] tg; static byte curTag;                                                                                 
        static short[] pidG; static short curPart;                                                                         
        static float HiAt(float x, float z)
        {
            int ix = Mathf.FloorToInt((x - gMin.x) / gCell), iz = Mathf.FloorToInt((z - gMin.z) / gCell);
            return ix < 0 || iz < 0 || ix >= gx || iz >= gz ? float.MinValue : hi[iz * gx + ix];
        }
        static bool OwnerAt(float x, float z)
        {
            int ix = Mathf.FloorToInt((x - gMin.x) / gCell), iz = Mathf.FloorToInt((z - gMin.z) / gCell);
            return ix >= 0 && iz >= 0 && ix < gx && iz < gz && tg[iz * gx + ix] != 0;
        }
        static void Stamp(Vector3 p)
        {
            int ix = Mathf.Clamp(Mathf.FloorToInt((p.x - gMin.x) / gCell), 0, gx - 1), iz = Mathf.Clamp(Mathf.FloorToInt((p.z - gMin.z) / gCell), 0, gz - 1);
            if (p.y > hi[iz * gx + ix]) { hi[iz * gx + ix] = p.y; tg[iz * gx + ix] = curTag; pidG[iz * gx + ix] = curPart; }
        }
        static void Raster(Vector3 A, Vector3 B, Vector3 C)
        {
            Stamp(A); Stamp(B); Stamp(C);
            float d = (B.z - C.z) * (A.x - C.x) + (C.x - B.x) * (A.z - C.z);
            if (Mathf.Abs(d) < 1e-12f) return;                                                        // a wall seen from above: its corners are in
            int x0 = Mathf.Clamp(Mathf.FloorToInt((Mathf.Min(A.x, Mathf.Min(B.x, C.x)) - gMin.x) / gCell), 0, gx - 1), x1 = Mathf.Clamp(Mathf.FloorToInt((Mathf.Max(A.x, Mathf.Max(B.x, C.x)) - gMin.x) / gCell), 0, gx - 1);
            int z0 = Mathf.Clamp(Mathf.FloorToInt((Mathf.Min(A.z, Mathf.Min(B.z, C.z)) - gMin.z) / gCell), 0, gz - 1), z1 = Mathf.Clamp(Mathf.FloorToInt((Mathf.Max(A.z, Mathf.Max(B.z, C.z)) - gMin.z) / gCell), 0, gz - 1);
            for (int iz = z0; iz <= z1; iz++)
                for (int ix = x0; ix <= x1; ix++)
                {
                    float px = gMin.x + (ix + 0.5f) * gCell, pz = gMin.z + (iz + 0.5f) * gCell;
                    float w0 = ((B.z - C.z) * (px - C.x) + (C.x - B.x) * (pz - C.z)) / d, w1 = ((C.z - A.z) * (px - C.x) + (A.x - C.x) * (pz - C.z)) / d, w2 = 1f - w0 - w1;
                    if (w0 < -0.01f || w1 < -0.01f || w2 < -0.01f) continue;
                    float y = w0 * A.y + w1 * B.y + w2 * C.y;
                    if (y > hi[iz * gx + ix]) { hi[iz * gx + ix] = y; tg[iz * gx + ix] = curTag; pidG[iz * gx + ix] = curPart; }
                }
        }
        /// <summary>P (the vehicle's frame) can carry a puff of radius rc (the frame's units; s = metres per unit).</summary>
        static bool Fits(Vector3 P, float rc, float s)
        {
            float h0 = HiAt(P.x, P.z);
            if (h0 == float.MinValue || P.y < h0 - 0.06f / s) return false;                             // something lies over this point
            if (OwnerAt(P.x, P.z)) return false;                                                       // never on a team colour stripe or band
            for (int a = 0; a < 6; a++)
            {
                float ang = (a * 60f + 15f) * Mathf.Deg2Rad, cx = Mathf.Cos(ang) * rc, cz = Mathf.Sin(ang) * rc;
                if (OwnerAt(P.x + cx * 0.7f, P.z + cz * 0.7f)) return false;
                float hA = HiAt(P.x + cx * 0.7f, P.z + cz * 0.7f);
                if (hA == float.MinValue || Mathf.Abs(hA - P.y) > 0.09f / s) return false;             // an edge, a step or a slope under the puff
                float hB = HiAt(P.x + cx * 1.05f, P.z + cz * 1.05f);
                if (hB != float.MinValue && hB > P.y + 0.14f / s) return false;                         // a wall or another part stands in the puff
            }
            return true;
        }

                                                                                                                          
        // V2 heavy, once per cached model, in the same frame as the
        // existing height map. x is actual metal at the grid corner.
        // y marks a corner where the surrounding four cells can carry snow.
        static Vector2[] HullContacts(Vector3[] vs, int[] tris, int part, float scale,
            int[] dist, int[] comp, float[] thickness)
        {
            int stride = gx + 1;
            var grid = new Vector2[stride * (gz + 1)];
            for (int q = 0; q < grid.Length; q++) grid[q].x = float.MinValue;
            for (int i = 0; i + 2 < tris.Length; i += 3)
            {
                var a = vs[tris[i]];
                var b = vs[tris[i + 1]];
                var c = vs[tris[i + 2]];
                float ux = a.x - c.x, uz = a.z - c.z;
                float vx = b.x - c.x, vz = b.z - c.z;
                float det = ux * vz - vx * uz;
                if (Mathf.Abs(det) < 1e-10f) continue;
                int left = Mathf.CeilToInt((Mathf.Min(a.x, Mathf.Min(b.x, c.x)) - gMin.x) / gCell);
                int right = Mathf.FloorToInt((Mathf.Max(a.x, Mathf.Max(b.x, c.x)) - gMin.x) / gCell);
                int front = Mathf.CeilToInt((Mathf.Min(a.z, Mathf.Min(b.z, c.z)) - gMin.z) / gCell);
                int back = Mathf.FloorToInt((Mathf.Max(a.z, Mathf.Max(b.z, c.z)) - gMin.z) / gCell);
                for (int z = front; z <= back; z++)
                for (int x = left; x <= right; x++)
                {
                    float px = gMin.x + x * gCell - c.x, pz = gMin.z + z * gCell - c.z;
                    float m = (px * vz - pz * vx) / det;
                    float n = (pz * ux - px * uz) / det;
                    if (m < -.0001f || n < -.0001f || m + n > 1.0001f) continue;
                    int q = z * stride + x;
                    float h = c.y + m * (a.y - c.y) + n * (b.y - c.y);
                    if (h > grid[q].x) grid[q].x = h;
                }
            }

            // Do not span the air between the track, bins and rear deck.
            // Treat a cut cell as a margin so adjacent snow falls to zero.
            for (int z = 0; z < gz; z++)
            for (int x = 0; x < gx; x++)
            {
                int k = z * gx + x;
                if (pidG[k] != part || dist[k] <= 1) continue;
                int q = z * stride + x;
                float lo = hi[k] - .128f / scale;
                // Keep the drift on one plate at a time. A high bin beside
                // a low track can satisfy the previous centre-height test.
                float h00 = grid[q].x, h10 = grid[q + 1].x;
                float h01 = grid[q + stride].x, h11 = grid[q + stride + 1].x;
                float maxStep = .09f / scale;
                if (h00 < lo || h10 < lo || h01 < lo || h11 < lo ||
                    Mathf.Abs(h00 - h10) > maxStep || Mathf.Abs(h00 - h01) > maxStep ||
                    Mathf.Abs(h11 - h10) > maxStep || Mathf.Abs(h11 - h01) > maxStep)
                    dist[k] = 1;
            }
            // Single raised vertices on a stepped lip form spikes. Require
            // an adjacent lifted vertex in the same continuous patch.
            for (int z = 1; z < gz; z++)
            for (int x = 1; x < gx; x++)
            {
                int k = z * gx + x, l = k - 1, u = k - gx, ul = u - 1;
                if (pidG[k] != part || dist[k] <= 1 || dist[l] <= 1 ||
                    dist[u] <= 1 || dist[ul] <= 1 || comp[k] != comp[l] ||
                    comp[k] != comp[u] || comp[k] != comp[ul]) continue;
                int q = z * stride + x;
                float roof = .25f * (hi[k] + hi[l] + hi[u] + hi[ul]);
                if (grid[q].x >= roof - .072f / scale &&
                    thickness[k] + thickness[l] + thickness[u] + thickness[ul] > 0f)
                    grid[q].y = 1f;
            }
            return grid;
        }

        static float DriftNoise(float x, float z)
        {
            int ix = Mathf.FloorToInt(x), iz = Mathf.FloorToInt(z); float fx = x - ix, fz = z - iz; fx = fx * fx * (3f - 2f * fx); fz = fz * fz * (3f - 2f * fz);
            float H(int a, int b) { uint h = (uint)(a * 374761393 + b * 668265263); h = (h ^ (h >> 13)) * 1274126177u; return ((h ^ (h >> 16)) & 0xFFFF) / 65535f; }
            return Mathf.Lerp(Mathf.Lerp(H(ix, iz), H(ix + 1, iz), fx), Mathf.Lerp(H(ix, iz + 1), H(ix + 1, iz + 1), fx), fz);
        }

        /// <summary>From the height picture (hi, tg, pidG; the vehicle's frame, s = metres per unit): the flat up-facing patches of every carrier
        /// part, each cell with a snow depth (0 at the patch edge, full DriftCoreM in, a noise in it) and the cap amount at which it comes;
        /// one mesh per part in the part's own space. Vertex: the place 3 cm under the deck; uv0.x = the amount it comes at; uv1.xyz = the way
        /// up to its full depth. The shader lifts it (Shaders/OzSnowPuff.shader, _DriftAmount).</summary>
        static void BuildDrifts(SpotSet set, int nc, Matrix4x4[] pm, float s, float diag, List<Vector3> seats, string type, Vector3[][] pv, int[][] pt)
        {
            int N = gx * gz; float cellM = gCell * s, stepU = DriftSlope * cellM / s;
            var valid = new bool[N];
            int[] dxs = { 1, -1, 0, 0 }, dzs = { 0, 0, 1, -1 };
            for (int iz = 0; iz < gz; iz++)
                for (int ix = 0; ix < gx; ix++)
                {
                    int c = iz * gx + ix;
                    if (hi[c] == float.MinValue || pidG[c] < 0 || pidG[c] >= nc || tg[c] != 0) continue;
                    bool ok = true;
                    for (int d = 0; d < 4 && ok; d++)
                    {
                        int nx = ix + dxs[d], nz = iz + dzs[d]; if (nx < 0 || nz < 0 || nx >= gx || nz >= gz) continue;
                        int n = nz * gx + nx; if (hi[n] == float.MinValue || pidG[n] != pidG[c]) continue;
                        float dh = Mathf.Abs(hi[n] - hi[c]); if (dh > stepU && dh < stepU * 3f) ok = false;   // a slope (a step is an edge, not a slope)
                    }
                    if (!ok) continue;
                    float px = gMin.x + (ix + 0.5f) * gCell, pz = gMin.z + (iz + 0.5f) * gCell;
                    for (int j = 0; j < seats.Count && ok; j++) { float ex = (px - seats[j].x) * s, ez = (pz - seats[j].z) * s; ok = ex * ex + ez * ez >= SeatClearM * SeatClearM; }
                    valid[c] = ok;
                }
            bool Joined(int a, int b) => valid[a] && valid[b] && pidG[a] == pidG[b] && Mathf.Abs(hi[a] - hi[b]) <= stepU;
            // patches (joined cells); the small ones carry no snow
            var comp = new int[N]; for (int i = 0; i < N; i++) comp[i] = -1;
            var stack = new List<int>(); var cells = new List<int>(); int nComp = 0;
            for (int c0 = 0; c0 < N; c0++)
            {
                if (!valid[c0] || comp[c0] >= 0) continue;
                stack.Clear(); cells.Clear(); stack.Add(c0); comp[c0] = nComp;
                while (stack.Count > 0)
                {
                    int c = stack[stack.Count - 1]; stack.RemoveAt(stack.Count - 1); cells.Add(c);
                    int ix = c % gx, iz = c / gx;
                    for (int d = 0; d < 4; d++)
                    {
                        int nx = ix + dxs[d], nz = iz + dzs[d]; if (nx < 0 || nz < 0 || nx >= gx || nz >= gz) continue;
                        int n = nz * gx + nx; if (comp[n] >= 0 || !Joined(c, n)) continue;
                        comp[n] = nComp; stack.Add(n);
                    }
                }
                if (cells.Count * cellM * cellM < DriftMinPatchM2) foreach (int c in cells) { valid[c] = false; comp[c] = -2; }
                nComp++;
            }
            // cells from the patch edge (8 neighbours: a corner counts)
            var dist = new int[N]; var queue = new List<int>();
            for (int c = 0; c < N; c++)
            {
                if (!valid[c]) continue;
                int ix = c % gx, iz = c / gx; bool edge = false;
                for (int oz = -1; oz <= 1 && !edge; oz++)
                    for (int ox = -1; ox <= 1 && !edge; ox++)
                    {
                        if (ox == 0 && oz == 0) continue;
                        int nx = ix + ox, nz = iz + oz;
                        edge = nx < 0 || nz < 0 || nx >= gx || nz >= gz || comp[nz * gx + nx] != comp[c];
                    }
                if (edge) { dist[c] = 1; queue.Add(c); }
            }
            for (int qi = 0; qi < queue.Count; qi++)
            {
                int c = queue[qi], ix = c % gx, iz = c / gx;
                for (int d = 0; d < 4; d++)
                {
                    int nx = ix + dxs[d], nz = iz + dzs[d]; if (nx < 0 || nz < 0 || nx >= gx || nz >= gz) continue;
                    int n = nz * gx + nx; if (!valid[n] || dist[n] != 0 || comp[n] != comp[c]) continue;
                    dist[n] = dist[c] + 1; queue.Add(n);
                }
            }
            float tMax = Mathf.Clamp(diag * DriftThickK, DriftMinM, DriftMaxM) * (HeightK / 0.5f);
            var th = new float[N]; var ap = new float[N];
            for (int c = 0; c < N; c++)
            {
                if (!valid[c]) continue;
                int ix = c % gx, iz = c / gx;
                float q = Mathf.Clamp01((dist[c] - 1f) * cellM / Mathf.Max(0.05f, DriftCoreM));
                float n1 = DriftNoise((ix + 0.5f) * cellM / 0.32f + 7.3f, (iz + 0.5f) * cellM / 0.32f + 1.9f), n2 = DriftNoise((ix + 0.5f) * cellM / 0.13f + 31.1f, (iz + 0.5f) * cellM / 0.13f + 12.7f);
                float qn = Mathf.Clamp01(q * 0.8f + 0.12f + (n1 - 0.5f) * 0.42f + (n2 - 0.5f) * 0.14f);
                if (dist[c] <= 1) qn = Mathf.Min(qn, 0.08f);
                float k = Mathf.Clamp01((qn - 0.05f) / 0.85f); th[c] = tMax * k * k * (3f - 2f * k);
                ap[c] = 1.0f - qn;
            }
            {   // the amount a cell comes at, softened once: a smoother outline
                var a2 = new float[N];
                for (int c = 0; c < N; c++)
                {
                    if (!valid[c]) continue;
                    int ix = c % gx, iz = c / gx; float sum = ap[c] * 2f, wsum = 2f;
                    for (int d = 0; d < 4; d++)
                    {
                        int nx = ix + dxs[d], nz = iz + dzs[d]; if (nx < 0 || nz < 0 || nx >= gx || nz >= gz) continue;
                        int n = nz * gx + nx; if (comp[n] != comp[c]) continue; sum += ap[n]; wsum += 1f;
                    }
                    a2[c] = sum / wsum;
                }
                ap = a2;
            }
            for (int pass = 0; pass < 2; pass++)
            {   // soften the depth
                var t2 = new float[N];
                for (int c = 0; c < N; c++)
                {
                    if (!valid[c]) continue;
                    int ix = c % gx, iz = c / gx; float sum = th[c] * 2f, wsum = 2f;
                    for (int d = 0; d < 4; d++)
                    {
                        int nx = ix + dxs[d], nz = iz + dzs[d]; if (nx < 0 || nz < 0 || nx >= gx || nz >= gz) continue;
                        int n = nz * gx + nx; if (comp[n] != comp[c]) continue; sum += th[n]; wsum += 1f;
                    }
                    t2[c] = sum / wsum;
                }
                th = t2;
            }
            // the meshes
            var vb = new List<Vector3>[nc]; var vf = new List<Vector3>[nc]; var u0 = new List<Vector2>[nc]; var u1 = new List<Vector4>[nc]; var tr = new List<int>[nc];
            var vmap = new Dictionary<long, int>(); long cornerN = (long)(gx + 1) * (gz + 1);
            // On the V2 turret the radio box and deck have nearly equal
            // heights, but a real gap narrower than the 10 cm raster cell.
            // Reuse the model scan from Build to leave pinned V1s alone.
            int radioPart = -1, hullPart = -1;
            float radioReach = 0f, radioLift = 0f, radioAt = 1f;
            if (type == OzHeavyTank.Type)
            {
                for (int i = 0; i < trTmp.Count; i++)
                {
                    if (trTmp[i].name != OzHeavyTank.FrameNode) continue;
                    for (int k = 0; k < nc; k++)
                        if (carriers[k].name == "HeavyTankHull" && pv[k] != null && pt[k] != null)
                        { hullPart = k; break; }
                    for (int k = 0; k < nc; k++)
                    {
                        if (carriers[k].name != "HeavyTankTurret") continue;
                        radioPart = k;
                        var toTurret = pm[k].inverse;
                        // Maximum local Z reach from a vertex to any other
                        // corner of its cell, accounting for turret yaw.
                        radioReach = gCell * (Mathf.Abs(toTurret.m20) + Mathf.Abs(toTurret.m22));
                        break;
                    }
                    break;
                }
            }
            var deck = hullPart < 0 ? null : HullContacts(pv[hullPart], pt[hullPart], hullPart, s, dist, comp, th);
            int[] cox = { 0, 1, 0, 1 }, coz = { 0, 0, 1, 1 }; var vi = new int[4]; int any = 0;
            for (int c = 0; c < N; c++)
            {
                if (!valid[c]) continue;
                // A roof profile includes conservative vertex stamps along vertical
                // panels. Use those as the contact margin, never as a suspended
                // sheet across a gap between bins, the tread or a gun mount.
                if (dist[c] <= 1) continue;
                int ix = c % gx, iz = c / gx, p = pidG[c], m = comp[c];
                if (vb[p] == null) { vb[p] = new List<Vector3>(); vf[p] = new List<Vector3>(); u0[p] = new List<Vector2>(); u1[p] = new List<Vector4>(); tr[p] = new List<int>(); }
                var inv = pm[p].inverse;
                for (int k = 0; k < 4; k++)
                {
                    int cx = ix + cox[k], cz = iz + coz[k]; long key = m * cornerN + (long)cz * (gx + 1) + cx;
                    if (!vmap.TryGetValue(key, out int id))
                    {
                        float sh = 0f, st = 0f, sa = 0f; int cnt = 0; bool outside = false;
                        for (int oz = -1; oz <= 0; oz++)
                            for (int ox = -1; ox <= 0; ox++)
                            {
                                int nx = cx + ox, nz = cz + oz;
                                if (nx < 0 || nz < 0 || nx >= gx || nz >= gz || comp[nz * gx + nx] != m) { outside = true; continue; }
                                int n = nz * gx + nx;
                            if (dist[n] <= 1) outside = true;
                            sh += hi[n]; st += th[n]; sa += ap[n]; cnt++;
                            }
                        float h = sh / cnt, t = outside ? 0f : st / cnt, a = outside ? 2f : sa / cnt;
                        if (p == hullPart)
                        {
                            int stride = gx + 1, q = cz * stride + cx;
                            // The stamped centre can be higher than the plate
                            // under this vertex. Pin the foot into real metal.
                            h = Mathf.Min(h, deck[q].x - .004f / s);
                            if (t > 0f && (deck[q].y == 0f ||
                                (deck[q - 1].y == 0f && deck[q + 1].y == 0f &&
                                 deck[q - stride].y == 0f && deck[q + stride].y == 0f)))
                            {
                                t = 0f;
                                a = 2f;
                            }
                            else if (t > 0f)
                            {
                                // A lifted vertex has all eight neighbours in the grid.
                                // Ease the depth down at the tips of narrow shelves.
                                float sides = deck[q - 1].y + deck[q + 1].y +
                                    deck[q - stride].y + deck[q + stride].y;
                                float corners = deck[q - stride - 1].y + deck[q - stride + 1].y +
                                    deck[q + stride - 1].y + deck[q + stride + 1].y;
                                float support = Mathf.Clamp01((2f * sides + corners - 1f) * .1f);
                                t = Mathf.Min(t, .010f + .110f * support * support * (3f - 2f * support));
                            }
                        }
                        var R = new Vector3(gMin.x + cx * gCell, h - 0.03f / s, gMin.z + cz * gCell);
                        var up = t > 0f ? new Vector3(0f, (t + 0.04f) / s, 0f) : Vector3.zero;
                        id = vb[p].Count; vmap[key] = id;
                        var b0 = inv.MultiplyPoint3x4(R); var dv = inv.MultiplyVector(up);
                        // The V2 radio lid is only four cells wide. When yawed,
                        // cutting the grid to its lip leaves isolated spikes.
                        // Sample its snow here and fit a single continuous cap
                        // below. Leave the slot and the rear vents open.
                        if (p == radioPart && b0.y > .5f && b0.z >= 1f - radioReach)
                        {
                            if (b0.z >= 1.17f && b0.z <= 1.565f && Mathf.Abs(b0.x) < .7f && dv.y > 0f)
                            {
                                radioLift = Mathf.Max(radioLift, dv.y);
                                radioAt = Mathf.Min(radioAt, a);
                            }
                            b0.y = Mathf.Min(b0.y, .65f);
                            dv = Vector3.zero;
                            a = 2f;
                        }
                        vb[p].Add(b0); vf[p].Add(b0 + dv); u0[p].Add(new Vector2(a, 0f)); u1[p].Add(new Vector4(dv.x, dv.y, dv.z, 0f));
                    }
                    vi[k] = id;
                }
                // Do not draw the buried support sheet itself. It is invisible
                // over flat armour, but can otherwise span a narrow hollow.
                if (u1[p][vi[0]].sqrMagnitude == 0f && u1[p][vi[1]].sqrMagnitude == 0f &&
                    u1[p][vi[2]].sqrMagnitude == 0f && u1[p][vi[3]].sqrMagnitude == 0f) continue;
                bool flip = pm[p].determinant < 0f;
                if (!flip) { tr[p].Add(vi[0]); tr[p].Add(vi[2]); tr[p].Add(vi[3]); tr[p].Add(vi[0]); tr[p].Add(vi[3]); tr[p].Add(vi[1]); }
                else { tr[p].Add(vi[0]); tr[p].Add(vi[3]); tr[p].Add(vi[2]); tr[p].Add(vi[0]); tr[p].Add(vi[1]); tr[p].Add(vi[3]); }
            }
            if (radioPart >= 0 && radioLift > 0f)
                RadioDrift(vb[radioPart], vf[radioPart], u0[radioPart], u1[radioPart], tr[radioPart], radioLift, radioAt);
            // vmap ids are per part list: a patch lies on one part, so a key never crosses parts
            var meshes = new Mesh[nc]; int cellsUsed = 0;
            for (int p = 0; p < nc; p++)
            {
                if (tr[p] == null || tr[p].Count == 0) continue;
                var mesh = new Mesh { name = "OzSnowDrift" };
                if (vb[p].Count > 65535) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                mesh.SetVertices(vf[p]); mesh.SetTriangles(tr[p], 0); mesh.RecalculateNormals(); mesh.RecalculateBounds();
                var full = mesh.bounds; var nrm = mesh.normals;
                mesh.SetVertices(vb[p]); mesh.normals = nrm; mesh.SetUVs(0, u0[p]); mesh.SetUVs(1, u1[p]);
                full.Expand(0.1f / s); mesh.bounds = full;
                meshes[p] = mesh; any++; cellsUsed += tr[p].Count / 6;
            }
            set.drift = any > 0 ? meshes : null;
            Debug.Log("[OzSnowCaps] " + type + ": settled snow on " + any + " of " + nc + " parts, " + (cellsUsed * cellM * cellM).ToString("0.0") + " m2 in " + cellsUsed + " cells of " + (cellM * 100f).ToString("0") + " cm, depth " + (tMax * 100f).ToString("0") + " cm");
        }

        // Built once with the turret, in the same mesh and growth shader.
        // The entire rim sits below the measured V2 lid surface and inside
        // the antenna feet. Local +Y is up, including turns of the turret.
        static void RadioDrift(List<Vector3> foot, List<Vector3> full, List<Vector2> onset,
            List<Vector4> rise, List<int> faces, float lift, float at)
        {
            const int sides = 18, rings = 4;
            int pole = foot.Count;
            float peak = Mathf.Clamp(lift + .007f, .09f, .139f);
            void Point(float dx, float dz, float r2)
            {
                var basePoint = new Vector3(-.119f + .052f * r2 + .58f * dx, .677f,
                    1.365f + .164f * dz - .012f * dx);
                float y = peak * (1f - r2) * (1f + .055f * dz - .08f * dx);
                foot.Add(basePoint);
                full.Add(basePoint + Vector3.up * y);
                rise.Add(new Vector4(0f, y, 0f, 0f));
                onset.Add(new Vector2(at + .09f * r2, 0f));
            }

            Point(0f, 0f, 0f);
            for (int ring = 1; ring <= rings; ring++)
            {
                float radius = ring / (float)rings;
                int first = foot.Count;
                for (int i = 0; i < sides; i++)
                {
                    float theta = 2f * Mathf.PI * i / sides;
                    float rim = radius * (1f + .064f * Mathf.Sin(3f * theta + .35f)
                        + .035f * Mathf.Sin(5f * theta - .57f));
                    Point(rim * Mathf.Cos(theta), rim * Mathf.Sin(theta), radius * radius);
                    int outer = first + i, next = first + (i + 1) % sides;
                    if (ring == 1) { faces.Add(pole); faces.Add(next); faces.Add(outer); }
                    else
                    {
                        faces.Add(outer - sides); faces.Add(next - sides); faces.Add(next);
                        faces.Add(outer - sides); faces.Add(next); faces.Add(outer);
                    }
                }
            }
        }

        static SpotSet Build(Transform root, string type, int unread)
        {
            var set = new SpotSet();
            var rootInv = root.worldToLocalMatrix; float s = Mathf.Max(1e-4f, Mathf.Abs(root.lossyScale.y));
            int nc = carriers.Count, np = nc + covers.Count;
            var pv = new Vector3[np][]; var pt = new int[np][]; var pm = new Matrix4x4[np];
            Vector3 mn = Vector3.one * float.MaxValue, mx = Vector3.one * float.MinValue;
            for (int k = 0; k < np; k++)
            {
                var mf = k < nc ? carriers[k] : covers[k - nc]; var mesh = mf.sharedMesh;
                pm[k] = rootInv * mf.transform.localToWorldMatrix;
                var src = mesh.vertices; var tri = mesh.triangles;
                if (src == null || tri == null || src.Length == 0 || tri.Length < 3 || tri.Length > 450000) continue;
                for (int i = 0; i < src.Length; i++) { src[i] = pm[k].MultiplyPoint3x4(src[i]); mn = Vector3.Min(mn, src[i]); mx = Vector3.Max(mx, src[i]); }
                pv[k] = src; pt[k] = tri;
            }
            Vector3 size = mx - mn;
            if (size.x <= 0f || size.z <= 0f) { Debug.Log("[OzSnowCaps] " + type + ": no caps (empty model)"); return set; }
            gCell = 0.10f / s; gMin = mn;
            gx = Mathf.CeilToInt(size.x / gCell) + 1; gz = Mathf.CeilToInt(size.z / gCell) + 1;
            while ((long)gx * gz > 30000) { gCell *= 1.25f; gx = Mathf.CeilToInt(size.x / gCell) + 1; gz = Mathf.CeilToInt(size.z / gCell) + 1; }
            hi = new float[gx * gz]; for (int i = 0; i < hi.Length; i++) hi[i] = float.MinValue;
            tg = new byte[gx * gz]; pidG = new short[gx * gz];
            var tA = new List<Vector3>(); var tB = new List<Vector3>(); var tC = new List<Vector3>(); var tN = new List<Vector3>(); var tPart = new List<int>(); var cum = new List<double>();
            double total = 0.0;
            for (int k = 0; k < np; k++)
            {
                var vs = pv[k]; var tri = pt[k]; if (vs == null) continue;
                curTag = (byte)(Has((k < nc ? carriers[k] : covers[k - nc]).name, OwnerNames) ? 1 : 0); curPart = (short)k;
                bool flip = pm[k].determinant < 0f;                                                   // a mirrored part: its triangles wind the other way
                for (int i = 0; i + 2 < tri.Length; i += 3)
                {
                    Vector3 A = vs[tri[i]], B = vs[tri[i + 1]], C = vs[tri[i + 2]];
                    Raster(A, B, C);
                    if (k >= nc) continue;                                                             // cover only
                    Vector3 n = Vector3.Cross(B - A, C - A); float a2 = n.magnitude; if (a2 < 1e-10f) continue;
                    n /= a2; if (flip) n = -n;
                    if (n.y < UpCos) continue;
                    total += 0.5 * a2 * s * s * n.y;                                                   // m2 seen from above
                    tA.Add(A); tB.Add(B); tC.Add(C); tN.Add(n); tPart.Add(k); cum.Add(total);
                }
            }
            float diag = new Vector2(size.x, size.z).magnitude * s;
            if (tA.Count == 0) { hi = null; tg = null; pidG = null; Debug.Log("[OzSnowCaps] " + type + ": no caps (no up-facing surface found)"); return set; }

            trTmp.Clear(); root.GetComponentsInChildren(true, trTmp);
            var seats = new List<Vector3>();
            for (int i = 0; i < trTmp.Count; i++) if (trTmp[i].name.IndexOf("seat", StringComparison.OrdinalIgnoreCase) >= 0) seats.Add(rootInv.MultiplyPoint3x4(trTmp[i].position));

            int seed = 17; foreach (char ch in type ?? "") seed = seed * 31 + ch;
            var rng = new System.Random(seed);
            int want = Mathf.Clamp(Mathf.RoundToInt((float)total * SpotsPerM2), MinSpots, MaxSpots);
            var cP = new List<Vector3>(); var cN = new List<Vector3>(); var cR = new List<float>(); var cK = new List<int>();
            for (int it = 0; it < 700 && cP.Count < want; it++)
            {
                double u = rng.NextDouble() * total; int lo = 0, hiI = cum.Count - 1;
                while (lo < hiI) { int mid = (lo + hiI) >> 1; if (cum[mid] < u) lo = mid + 1; else hiI = mid; }
                float r1 = Mathf.Sqrt((float)rng.NextDouble()), r2 = (float)rng.NextDouble();
                Vector3 P = tA[lo] * (1f - r1) + tB[lo] * (r1 * (1f - r2)) + tC[lo] * (r1 * r2);
                float rW = Mathf.Clamp(diag * Mathf.Lerp(RadiusMin, RadiusMax, (float)rng.NextDouble()), 0.08f, Mathf.Max(0.08f, RadiusCapM));
                if (!Fits(P, rW / s, s)) { rW = Mathf.Max(0.08f, rW * 0.65f); if (!Fits(P, rW / s, s)) continue; }
                bool bad = false;
                for (int j = 0; j < seats.Count && !bad; j++) { float dx = (P.x - seats[j].x) * s, dz = (P.z - seats[j].z) * s; bad = dx * dx + dz * dz < SeatClearM * SeatClearM; }
                for (int j = 0; j < cP.Count && !bad; j++) bad = (P - cP[j]).magnitude * s < Spacing * (rW + cR[j]);                                                                                                
                if (bad) continue;
                cP.Add(P); cN.Add(tN[lo]); cR.Add(rW); cK.Add(tPart[lo]);
            }
            if (Drifts) { try { BuildDrifts(set, nc, pm, s, diag, seats, type, pv, pt); } catch (Exception e) { set.drift = null; Debug.LogWarning("[OzSnowCaps] " + type + ": no drifts, the build failed: " + e.Message); } }
            hi = null; tg = null; pidG = null;
            int n2 = cP.Count;
            if (n2 < 3 && set.drift == null) { Debug.Log("[OzSnowCaps] " + type + ": no caps (only " + n2 + " place found on " + nc + " parts, top area " + total.ToString("0.0") + " m2)"); return set; }
            if (n2 < 3) n2 = 0;   // drifts only: no clump spots
            set.count = n2; set.part = new int[n2]; set.pos = new Vector3[n2]; set.r = new float[n2]; set.t = new float[n2]; set.squash = new float[n2]; set.yaw = new float[n2]; set.local = new Matrix4x4[n2];
            var per = new int[nc]; set.used = new bool[nc];
            for (int k = 0; k < n2; k++)
            {
                int p = cK[k]; var inv = pm[p].inverse; var mf = carriers[p];
                Vector3 posL = inv.MultiplyPoint3x4(cP[k] - cN[k] * (0.03f / s));                       // 3 cm into the deck: no gap under the foot
                Vector3 nL = inv.MultiplyVector(cN[k]).normalized;
                float ps = Mathf.Max(1e-4f, Mathf.Abs(mf.transform.lossyScale.y));
                set.part[k] = p; set.used[p] = true; set.pos[k] = posL; set.r[k] = cR[k]; per[p]++;
                set.yaw[k] = (float)rng.NextDouble() * 360f; set.squash[k] = 0.8f + 0.4f * (float)rng.NextDouble();
                set.t[k] = Mathf.Lerp(FirstAt, LastAt, (k + 0.5f * (float)rng.NextDouble()) / n2);
                set.local[k] = Matrix4x4.TRS(posL, Quaternion.FromToRotation(Vector3.up, nL) * Quaternion.AngleAxis(set.yaw[k], Vector3.up), Vector3.one / ps);
            }
            for (int p = 1; p < nc; p++) if (per[p] > per[set.mainPart]) set.mainPart = p;
            if (set.drift != null)
            {   // the part that carries the most settled snow is the one whose visibility hides the cap
                int bestV = -1;
                for (int p = 0; p < nc; p++) { int vc = set.drift[p] ? set.drift[p].vertexCount : 0; if (vc > bestV) { bestV = vc; set.mainPart = p; } }
            }
            Debug.Log("[OzSnowCaps] " + type + ": " + n2 + " puff spots on " + nc + " parts (wanted " + want + "), top area " + total.ToString("0.0") + " m2, footprint " + diag.ToString("0.0") + " m, cover-only parts " + covers.Count + ", meshes not readable " + unread);
            return set;
        }
    }
}

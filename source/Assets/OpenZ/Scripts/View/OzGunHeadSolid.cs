                                                                                                                                              
                                                                                                                                      
                                                                                                                 
using System.Collections.Generic;
using OpenZ.Sim;
using UnityEngine;

namespace OpenZ
{
                 
                                                                                                                                               
                                                                                                                                         
                                                                                                                                               
                                                                                                                                               
                                                                                                                                                  
                                                                                                                
                                                                                                                                                   
                                                                                                                                             
                                                                                                                                                     
                                                                                                                                             
                                                                                                                                                 
                                                                                                                                                  
                                 
                                                                                                                                               
                                                                                                                                               
                                                                                                                                             
                                                                                                                                                     
                                                                                                                                                   
                                                                                                                                       
                                                                                                                                                
                                                                                                                                          
                                                                                                                                                  
                                                                                                                                                 
                                                                                                                                                       
                                                                                                                                                
                  
    public static partial class OzGunHeadSolid
    {
        public static bool On = true;
        public static bool SolidMesh = true, StablePose = true, Settle = true, Watch = true, LogRest = true;
        public static readonly HashSet<string> Types = new HashSet<string> { "gatling", "howitzer", "missile_cannon", "gun" };
        /// <summary>Wall thickness of an open part: ThickK x its box diagonal, ThickMin..ThickMax (m); at most RoomK of the room behind a vertex,
        /// never under MinOffset (a rim of no height would stay open).</summary>
        public static float ThickK = 0.025f, ThickMin = 0.012f, ThickMax = 0.035f, RoomK = 0.45f, MinOffset = 0.0015f;
        /// <summary>How far its lowest point lies in the ground (m); what counts as touching (m over that); the tip step (deg) and its cap.</summary>
        public static float Sink = 0.005f, ContactBand = 0.012f, TipStepDeg = 1.5f, MinMargin = 0.02f, MaxSlopeDeg = 30f, BandM = 0.15f;
        public static int TipMax = 60, BandKeep = 512;   // 1.6 kit fx16_gun_head_solid_fix1 (N93 round 2): 512 (was 256): the rest, the settle and the watch all fit by these
        /// <summary>Lie it on a side face (more than SideDeg from the gun's own down) when a stable one exists, not upright on its cut bottom.</summary>
        public static bool PreferSide = true; public static float SideDeg = 45f;
        /// <summary>The settle after the landing: its length (s), the rock's largest angle (deg), the bounce's largest height (m).</summary>
        public static float SettleSeconds = 0.32f, RockDegMax = 7f, BounceMax = 0.05f;
        /// <summary>Check aid, never saved: a landing tile for the next tosses (view only: the rules' blast stays at its own spot); -1 = off.</summary>
        public static int TestTileX = -1, TestTileY = -1;
        /// <summary>Counters (look / log): heads made solid, solid meshes built, open edges closed, rest plans, tip steps, rests, on ice, handed to
        /// water, falls; the last rest in words.</summary>
        public static int Heads, MeshesBuilt, EdgesClosed, Plans, TipSteps, Rests, IceRests, ToWater, Falls, PlanFails;
        public static string LastRest = "-", LastMesh = "-";

        internal static bool Applies(ZObject o) => On && o != null && o.Kind == ZKind.Cannon && Types.Contains(o.Type);

        // =============================================================================================== ground (with level 10 ice)
        /// <summary>Level 10 ice that holds at p (the ice sheet, a crossing slab not broken, a broken slab's intact ring).</summary>
        public static bool IceHolds(Vector3 p) => OzL10IceView.I && OzL10IceWalk.Solid(p);

        /// <summary>The ground a piece lies on at (x, z): ZGame.GroundY, raised to the ice top where level 10 ice holds.</summary>
        public static float Ground(float x, float z)
        {
            if (WaterOn) return GroundW(x, z);                                                                         // 1.6 kit fx16_gun_head_solid_fix1 (N93 round 2): open water holds nothing up: its bed (View/OzGunHeadSolid.Water.cs)
            var g = ZGame.I; float y = g ? g.GroundY(x, z) : 0f;
            if (OzL10IceView.I && OzL10IceWalk.Solid(new Vector3(x, 0f, z))) y = Mathf.Max(y, OzL10IceView.IceTop);
            return y;
        }

        static string SurfaceName(Vector3 p)
        {
            var g = ZGame.I;
            if (IceHolds(p) && g && g.World != null && g.World.Map != null)
            {
                int k = g.World.Map.IceKind(Mathf.FloorToInt(p.x * 0.5f), Mathf.FloorToInt(-p.z * 0.5f));
                return k == 3 ? "ford slab (ice)" : "ice sheet";
            }
            return "ground";
        }

        // =============================================================================================== the solid meshes
        sealed class Solid { public Mesh mesh; public Vector3[] hull, verts, bodyHull, bodyVerts; public Vector3 com; public float vol; public int closed, twins; }   // 1.6 kit fx16_gun_head_solid_fix4 (N93 round 5): + its body
        static readonly Dictionary<Mesh, Solid> cache = new Dictionary<Mesh, Solid>();

        /// <summary>The renderers that count as the head's solid body (no glow, decal or effect quads).</summary>
        internal static bool Body(Renderer r)
        {
            if (!r || !r.enabled || !(r is MeshRenderer) || !r.gameObject.activeInHierarchy) return false;
            if (r.sharedMaterial && r.sharedMaterial.renderQueue >= 2450) return false;
            var n = r.name.ToLowerInvariant();
            if (n.Contains("shadow") || n.Contains("label") || n.Contains("selection") || n.Contains("marker") || n.Contains("decal") || OzWreckGround.FxName(n)) return false;
            return !(n.Contains("lamp") || n.Contains("beacon") || n.Contains("glow") || n.Contains("halo") || n.Contains("lens") || n.Contains("bulb") || n.Contains("beam"));
        }

        /// <summary>UnitView (the throw): every body mesh under the piece becomes its closed copy. Returns the meshes swapped.</summary>
        public static int Swap(Transform piece)
        {
            if (!piece || !SolidMesh) return 0;
            var swT = System.Diagnostics.Stopwatch.StartNew();                                                             // 1.6 kit fx16_gun_head_solid_fix1 (N93 round 2): the throw frame's cost
            int n = 0;
            foreach (var r in piece.GetComponentsInChildren<MeshRenderer>())
            {
                if (!Body(r) || !r.TryGetComponent<MeshFilter>(out var mf) || !mf.sharedMesh) continue;
                var s = Get(mf.sharedMesh);
                if (s == null || !s.mesh) continue;
                if (mf.sharedMesh != s.mesh) { mf.sharedMesh = s.mesh; n++; }
            }
            if (n > 0) Heads++;
            LastSwapMs = (float)swT.Elapsed.TotalMilliseconds;                                                            // 1.6 kit fx16_gun_head_solid_fix1 (N93 round 2)
            return n;
        }

        static Solid Get(Mesh src)
        {
            if (cache.TryGetValue(src, out var s)) return s;
            foreach (var kv in cache) if (kv.Value != null && kv.Value.mesh == src) return kv.Value;   // already the solid copy
            s = null;
            try { s = Build(src); }
            catch (System.Exception e) { Debug.LogWarning("[OpenZ N93] solid copy of " + src.name + " failed: " + e.Message); }
            if (cache.Count > 64) { var dead = new List<Mesh>(); foreach (var k in cache.Keys) if (!k) dead.Add(k); foreach (var k in dead) cache.Remove(k); }
            cache[src] = s;
            return s;
        }

        const float Weld = 1e-4f, Cell = 0.1f;

        // N93. Crumple the detached casing toward its resting side, before both mesh thickness and support are computed.
        // This runs once on the prewarmed copy. Toggle before prewarming a scene for comparison.
        public static bool FoldGatlingWreck = false;
        static void FoldCasing(Vector3[] v, Vector3[] normals, Vector4[] tangents)
        {
            // The ring stays in place. Blend the far panel onto its new plane without a crease or a split UV seam.
            const float shift = 0.20f, width = 0.90f, height = 0.84f;
            for (int i = 0; i < v.Length; ++i)
            {
                float a = Mathf.Clamp01((0.15f - v[i].x) / width), b = Mathf.Clamp01((v[i].y - 0.26f) / height);
                if (a == 0f || b == 0f) continue;
                float u = a * a * (3f - 2f * a), w = b * b * (3f - 2f * b);
                v[i].z += shift * u * w;

                // Local shear z += f(x,y). Apply its derivative to the tangent and inverse transpose to the normal.
                float dx = -shift * w * 6f * a * (1f - a) / width, dy = shift * u * 6f * b * (1f - b) / height;
                if (normals != null)
                {
                    var n = normals[i];
                    normals[i] = new Vector3(n.x - dx * n.z, n.y - dy * n.z, n.z).normalized;
                }
                if (tangents != null)
                {
                    var t = tangents[i];
                    var p = new Vector3(t.x, t.y, t.z + dx * t.x + dy * t.y).normalized;
                    tangents[i] = new Vector4(p.x, p.y, p.z, t.w);
                }
            }
        }

        static Solid Build(Mesh src)
        {
            if (!src.isReadable) return null;
            int subs = src.subMeshCount;
            for (int s = 0; s < subs; s++) if (src.GetTopology(s) != MeshTopology.Triangles) return null;
            var v = src.vertices; int n0 = v.Length;
            if (n0 == 0) return null;
            var nrm = src.normals; bool hn = nrm != null && nrm.Length == n0;
            var tan = src.tangents; bool ht = tan != null && tan.Length == n0;
            if (FoldGatlingWreck && ((n0 == 10438 && src.name == "gatling_tilt_parts") ||
                (n0 == 6375 && src.name == "gatling_tilt_parts_noseat")))
                FoldCasing(v, hn ? nrm : null, ht ? tan : null);
            var uv0 = new List<Vector2>(); src.GetUVs(0, uv0); bool h0 = uv0.Count == n0;
            var uv1 = new List<Vector2>(); src.GetUVs(1, uv1); bool h1 = uv1.Count == n0;
            var col = src.colors; bool hc = col != null && col.Length == n0;

            // weld (0.1 mm): a vertex joins the first kept one within Weld in its own cell or the 26 round it
            var w = new int[n0]; var at = new Dictionary<Vector3Int, List<int>>(n0); var wp = new List<Vector3>(n0);
            for (int i = 0; i < n0; i++)
            {
                var k = new Vector3Int(Mathf.FloorToInt(v[i].x / Weld), Mathf.FloorToInt(v[i].y / Weld), Mathf.FloorToInt(v[i].z / Weld));
                int j = -1;
                for (int dx = -1; dx <= 1 && j < 0; dx++) for (int dy = -1; dy <= 1 && j < 0; dy++) for (int dz = -1; dz <= 1 && j < 0; dz++)
                {
                    if (!at.TryGetValue(new Vector3Int(k.x + dx, k.y + dy, k.z + dz), out var l)) continue;
                    foreach (int r in l) { var d = wp[r] - v[i]; if (Mathf.Abs(d.x) <= Weld && Mathf.Abs(d.y) <= Weld && Mathf.Abs(d.z) <= Weld) { j = r; break; } }
                }
                if (j < 0) { j = wp.Count; wp.Add(v[i]); if (!at.TryGetValue(k, out var l2)) at[k] = l2 = new List<int>(2); l2.Add(j); }
                w[i] = j;
            }
            int W = wp.Count;

            // triangles (all sub-meshes), back twins dropped
            var T = new List<int>(); var Ts = new List<int>(); var keep = new List<bool>();
            for (int s = 0; s < subs; s++) { var idx = src.GetTriangles(s); for (int i = 0; i + 2 < idx.Length; i += 3) { T.Add(idx[i]); T.Add(idx[i + 1]); T.Add(idx[i + 2]); Ts.Add(s); keep.Add(true); } }
            int nt = Ts.Count, twins = 0;
            var firstOf = new Dictionary<ulong, int>();
            for (int t = 0; t < nt; t++)
            {
                int a = w[T[3 * t]], b = w[T[3 * t + 1]], c = w[T[3 * t + 2]];
                if (a == b || b == c || a == c) continue;
                int lo = Mathf.Min(a, Mathf.Min(b, c)), hi = Mathf.Max(a, Mathf.Max(b, c)), mid = a + b + c - lo - hi;
                ulong key = ((ulong)lo * (ulong)W + (ulong)mid) * (ulong)W + (ulong)hi;
                if (firstOf.TryGetValue(key, out int f))
                {
                    if (f >= 0 && Cyc(w, T, f) != Cyc(w, T, t)) { keep[t] = false; twins++; firstOf[key] = -1; }   // the reversed copy of f
                }
                else firstOf[key] = t;
            }

            // open = a directed use of a welded edge with no reverse use left to pair with (counted with multiplicity: an edge two triangles
            // use the same way, or a third triangle on an edge, gets its own rims too; every vertex stays balanced, so the rims always close)
            var dirUse = new Dictionary<long, int>();
            for (int t = 0; t < nt; t++)
            {
                if (!keep[t] || Degenerate(w, T, t)) continue;
                for (int e = 0; e < 3; e++) { long k = DKey(w[T[3 * t + e]], w[T[3 * t + (e + 1) % 3]], W); dirUse.TryGetValue(k, out int c0); dirUse[k] = c0 + 1; }
            }
            var budget = new Dictionary<long, int>(); var isOpen = new bool[3 * nt];
            foreach (var kv in dirUse) { long a0 = kv.Key / W, b0 = kv.Key % W; dirUse.TryGetValue(b0 * W + a0, out int back); if (kv.Value > back) budget[kv.Key] = kv.Value - back; }
            for (int t = 0; t < nt; t++)
            {
                if (!keep[t] || Degenerate(w, T, t)) continue;
                for (int e = 0; e < 3; e++)
                {
                    long k = DKey(w[T[3 * t + e]], w[T[3 * t + (e + 1) % 3]], W);
                    if (budget.TryGetValue(k, out int bl) && bl > 0) { isOpen[3 * t + e] = true; budget[k] = bl - 1; }
                }
            }
            // parts (welded vertices joined by triangles)
            var par = new int[W]; for (int i = 0; i < W; i++) par[i] = i;
            int Find(int x) { while (par[x] != x) { par[x] = par[par[x]]; x = par[x]; } return x; }
            for (int t = 0; t < nt; t++)
            {
                if (!keep[t] || Degenerate(w, T, t)) continue;
                int r0 = Find(w[T[3 * t]]); par[Find(w[T[3 * t + 1]])] = r0; par[Find(w[T[3 * t + 2]])] = Find(r0);
            }
            var open = new HashSet<int>(); int openEdges = 0; var openV = new HashSet<int>();                                   // 1.6 kit fx16_gun_head_solid_fix4 (N93 round 5): the open-edge vertices (the cut)
            for (int t = 0; t < nt; t++)
            {
                if (!keep[t] || Degenerate(w, T, t)) continue;
                for (int e = 0; e < 3; e++) if (isOpen[3 * t + e]) { open.Add(Find(w[T[3 * t]])); openEdges++; openV.Add(T[3 * t + e]); openV.Add(T[3 * t + (e + 1) % 3]); }
            }

            var res = new Solid { twins = twins, closed = openEdges };
            if (open.Count == 0 && twins == 0) { res.mesh = src; Finish(res, src); return res; }   // closed already (the gun v1): kept as it is

            // welded normals (area weighted) and each open part's box
            var wn = new Vector3[W];
            var bmin = new Dictionary<int, Vector3>(); var bmax = new Dictionary<int, Vector3>();
            for (int t = 0; t < nt; t++)
            {
                if (!keep[t] || Degenerate(w, T, t)) continue;
                int a = w[T[3 * t]], b = w[T[3 * t + 1]], c = w[T[3 * t + 2]];
                var fn = Vector3.Cross(wp[b] - wp[a], wp[c] - wp[a]);
                wn[a] += fn; wn[b] += fn; wn[c] += fn;
                int r = Find(a); if (!open.Contains(r)) continue;
                for (int j = 0; j < 3; j++)
                {
                    var p = wp[w[T[3 * t + j]]];
                    if (!bmin.TryGetValue(r, out var mn)) { bmin[r] = p; bmax[r] = p; }
                    else { bmin[r] = Vector3.Min(mn, p); bmax[r] = Vector3.Max(bmax[r], p); }
                }
            }
            for (int i = 0; i < W; i++) { float l = wn[i].magnitude; wn[i] = l > 1e-12f ? wn[i] / l : Vector3.zero; }
            if (hn) for (int i = 0; i < n0; i++) if (wn[w[i]] == Vector3.zero && nrm[i].sqrMagnitude > 1e-12f) wn[w[i]] = nrm[i].normalized;   // no area round it: its own normal
            var thick = new Dictionary<int, float>();
            foreach (var r in open) thick[r] = Mathf.Clamp(ThickK * (bmax[r] - bmin[r]).magnitude, ThickMin, ThickMax);

            // the room behind each welded vertex of an open part (a short ray along -normal against that part's triangles; grid of 0.1 m cells)
            var grid = new Dictionary<Vector3Int, List<int>>();
            for (int t = 0; t < nt; t++)
            {
                if (!keep[t] || Degenerate(w, T, t) || !open.Contains(Find(w[T[3 * t]]))) continue;
                Vector3 a = wp[w[T[3 * t]]], b = wp[w[T[3 * t + 1]]], c = wp[w[T[3 * t + 2]]];
                var lo = CellOf(Vector3.Min(a, Vector3.Min(b, c))); var hi = CellOf(Vector3.Max(a, Vector3.Max(b, c)));
                for (int x = lo.x; x <= hi.x; x++) for (int y = lo.y; y <= hi.y; y++) for (int z = lo.z; z <= hi.z; z++)
                { var key = new Vector3Int(x, y, z); if (!grid.TryGetValue(key, out var l)) grid[key] = l = new List<int>(); l.Add(t); }
            }
            var dv = new float[W]; var seen = new HashSet<int>(); var cand = new HashSet<int>();
            for (int t = 0; t < nt; t++)
            {
                if (!keep[t] || Degenerate(w, T, t)) continue;
                int r = Find(w[T[3 * t]]); if (!open.Contains(r)) continue;
                for (int j = 0; j < 3; j++)
                {
                    int vi = w[T[3 * t + j]]; if (!seen.Add(vi)) continue;
                    float d = thick[r], L = 2f * d; var o = wp[vi]; var dir = -wn[vi];
                    if (dir == Vector3.zero) { dv[vi] = MinOffset; continue; }
                    var lo = CellOf(Vector3.Min(o, o + dir * L)); var hi = CellOf(Vector3.Max(o, o + dir * L));
                    cand.Clear();
                    for (int x = lo.x; x <= hi.x; x++) for (int y = lo.y; y <= hi.y; y++) for (int z = lo.z; z <= hi.z; z++)
                        if (grid.TryGetValue(new Vector3Int(x, y, z), out var l)) foreach (int q in l) cand.Add(q);
                    float best = float.PositiveInfinity;
                    foreach (int q in cand)
                    {
                        int qa = w[T[3 * q]], qb = w[T[3 * q + 1]], qc = w[T[3 * q + 2]];
                        if (qa == vi || qb == vi || qc == vi) continue;
                        float h = RayTri(o, dir, wp[qa], wp[qb], wp[qc]);
                        if (h > 1e-5f && h < best) best = h;
                    }
                    dv[vi] = Mathf.Max(Mathf.Min(d, RoomK * best), MinOffset);
                }
            }

            // the copy: every original vertex and kept triangle, then the inner skins, then the rims
            var V = new List<Vector3>(v); var N = hn ? new List<Vector3>(nrm) : null; var TA = ht ? new List<Vector4>(tan) : null;
            var U0 = h0 ? new List<Vector2>(uv0) : null; var U1 = h1 ? new List<Vector2>(uv1) : null; var C = hc ? new List<Color>(col) : null;
            var outT = new List<int>[subs]; for (int s = 0; s < subs; s++) outT[s] = new List<int>();
            var inner = new Dictionary<int, int>();
            int Inner(int i)
            {
                if (inner.TryGetValue(i, out int j)) return j;
                j = V.Count; inner[i] = j; int k = w[i];
                V.Add(v[i] - wn[k] * dv[k]);
                if (hn) N.Add(-nrm[i]); if (ht) TA.Add(new Vector4(tan[i].x, tan[i].y, tan[i].z, -tan[i].w));
                if (h0) U0.Add(uv0[i]); if (h1) U1.Add(uv1[i]); if (hc) C.Add(col[i]);
                return j;
            }
            int rims = 0;
            for (int t = 0; t < nt; t++)
            {
                if (!keep[t]) continue;
                int a = T[3 * t], b = T[3 * t + 1], c = T[3 * t + 2], s = Ts[t];
                outT[s].Add(a); outT[s].Add(b); outT[s].Add(c);
                if (Degenerate(w, T, t) || !open.Contains(Find(w[a]))) continue;
                int ia = Inner(a), ib = Inner(b), ic = Inner(c);
                outT[s].Add(ia); outT[s].Add(ic); outT[s].Add(ib);                                                     // the inner skin, turned inward
                for (int e = 0; e < 3; e++)
                {
                    int p = T[3 * t + e], q = T[3 * t + (e + 1) % 3];
                    if (!isOpen[3 * t + e]) continue;
                    // the rim of open edge p -> q: (q, p, p') (q, p', q'), its own flat vertices
                    Vector3 Q = v[q], Pp = v[p], Pi = V[Inner(p)], Qi = V[Inner(q)];
                    var fnr = Vector3.Cross(Pp - Q, Pi - Q); if (fnr.sqrMagnitude < 1e-16f) fnr = Vector3.Cross(Pi - Q, Qi - Q);
                    fnr = fnr.sqrMagnitude > 1e-16f ? fnr.normalized : wn[w[p]];
                    var te = (Pp - Q).sqrMagnitude > 1e-12f ? (Pp - Q).normalized : Vector3.right;
                    int b0 = V.Count;
                    int[] from = { q, p, p, q }; Vector3[] pos = { Q, Pp, Pi, Qi };
                    for (int k = 0; k < 4; k++)
                    {
                        V.Add(pos[k]); if (hn) N.Add(fnr); if (ht) TA.Add(new Vector4(te.x, te.y, te.z, 1f));
                        if (h0) U0.Add(uv0[from[k]]); if (h1) U1.Add(uv1[from[k]]); if (hc) C.Add(col[from[k]]);
                    }
                    outT[s].Add(b0); outT[s].Add(b0 + 1); outT[s].Add(b0 + 2);
                    outT[s].Add(b0); outT[s].Add(b0 + 2); outT[s].Add(b0 + 3);
                    rims++;
                }
            }
            var m = new Mesh { name = src.name + "_solid", indexFormat = V.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16 };
            m.SetVertices(V);
            if (hn) m.SetNormals(N); if (ht) m.SetTangents(TA); if (h0) m.SetUVs(0, U0); if (h1) m.SetUVs(1, U1); if (hc) m.SetColors(C);
            m.subMeshCount = subs;
            for (int s = 0; s < subs; s++) m.SetTriangles(outT[s], s, false);
            if (!hn) m.RecalculateNormals();
            m.RecalculateBounds();                                                                                    // its real box (the source carries the whole gun's)
            res.mesh = m; MeshesBuilt++; EdgesClosed += rims;
            LastMesh = $"{src.name}: {nt} tris, {twins} back copies dropped, {openEdges} open edges in {open.Count} part(s) closed by rims, inner skin {inner.Count} vertices -> {m.vertexCount} vertices";
            Debug.Log("[OpenZ N93] solid " + LastMesh);
            Finish(res, m); BodyOf(res, v, T, keep, openV);                                                               // 1.6 kit fx16_gun_head_solid_fix4 (N93 round 5): its body, without the torn fringe
            return res;
        }

        static bool Degenerate(int[] w, List<int> T, int t) { int a = w[T[3 * t]], b = w[T[3 * t + 1]], c = w[T[3 * t + 2]]; return a == b || b == c || a == c; }
        static int Cyc(int[] w, List<int> T, int t)
        {   // which of the two turns the triangle's welded corners have: the corner after the smallest one
            int a = w[T[3 * t]], b = w[T[3 * t + 1]], c = w[T[3 * t + 2]];
            if (a < b && a < c) return b; if (b < a && b < c) return c; return a;
        }
        static long DKey(int a, int b, int W) => (long)a * W + b;
        static Vector3Int CellOf(Vector3 p) => new Vector3Int(Mathf.FloorToInt(p.x / Cell), Mathf.FloorToInt(p.y / Cell), Mathf.FloorToInt(p.z / Cell));

        static float RayTri(Vector3 o, Vector3 d, Vector3 a, Vector3 b, Vector3 c)
        {
            Vector3 e1 = b - a, e2 = c - a, p = Vector3.Cross(d, e2); float det = Vector3.Dot(e1, p);
            if (Mathf.Abs(det) < 1e-12f) return float.PositiveInfinity;
            var s = o - a; float u = Vector3.Dot(s, p) / det; if (u < -1e-6f || u > 1f + 1e-6f) return float.PositiveInfinity;
            var q = Vector3.Cross(s, e1); float vv = Vector3.Dot(d, q) / det; if (vv < -1e-6f || u + vv > 1f + 1e-6f) return float.PositiveInfinity;
            return Vector3.Dot(e2, q) / det;
        }

        /// <summary>The mesh's own convex hull vertices (its lowest point in any pose is one of them) and the centre of its closed volume.</summary>
        static void Finish(Solid s, Mesh m)
        {
            var v = m.vertices; var used = new HashSet<Vector3>(); var pts = new List<Vector3>();
            double vx = 0, vy = 0, vz = 0, vol6 = 0; double ax = 0, ay = 0, az = 0, area = 0;
            for (int k = 0; k < m.subMeshCount; k++)
            {
                var idx = m.GetTriangles(k);
                for (int i = 0; i + 2 < idx.Length; i += 3)
                {
                    Vector3 a = v[idx[i]], b = v[idx[i + 1]], c = v[idx[i + 2]];
                    if (used.Add(a)) pts.Add(a); if (used.Add(b)) pts.Add(b); if (used.Add(c)) pts.Add(c);
                    double d6 = Vector3.Dot(a, Vector3.Cross(b, c)); vol6 += d6; var sum = a + b + c;
                    vx += d6 * sum.x; vy += d6 * sum.y; vz += d6 * sum.z;
                    double ar = Vector3.Cross(b - a, c - a).magnitude; area += ar; ax += ar * sum.x / 3.0; ay += ar * sum.y / 3.0; az += ar * sum.z / 3.0;
                }
            }
            if (vol6 > 1e-6) { s.com = new Vector3((float)(vx / (4 * vol6)), (float)(vy / (4 * vol6)), (float)(vz / (4 * vol6))); s.vol = (float)(vol6 / 6.0); }
            else { s.com = area > 0 ? new Vector3((float)(ax / area), (float)(ay / area), (float)(az / area)) : m.bounds.center; s.vol = Mathf.Max(1e-4f, m.bounds.size.x * m.bounds.size.y * m.bounds.size.z * 0.1f); }
            s.verts = pts.ToArray();
            var hl = Hull.Make(pts);
            if (hl != null) { var hv = new HashSet<int>(); foreach (var f in hl) { hv.Add(f.a); hv.Add(f.b); hv.Add(f.c); } s.hull = new Vector3[hv.Count]; int n = 0; foreach (int i in hv) s.hull[n++] = pts[i]; }
            else s.hull = pts.Count <= 4096 ? pts.ToArray() : null;
        }

        // =============================================================================================== the rest plan
        /// <summary>What a planned head rests on (in its rotation space: p = Inverse(piece.rotation) x (world - piece.position)).</summary>
        public sealed class RestPlan
        {
            public Vector3[] pts; public Vector3 com; public Quaternion rot; public Vector3 at; public bool ice; public int contacts, tips, facets, stable;
            public float margin, area, slopeDeg; public Vector3 face; public string surface = "ground"; public int bandPts; public float press; public bool body; public float dig, lean, centreH; public int firm; public bool settled;   /* 1.6 kit fx16_gun_head_solid_fix5 (N93 round 6) */   // 1.6 kit fx16_gun_head_solid_fix4 (N93 round 5)
        }

        /// <summary>The pose the head will lie in at `spot` (x, z) and where its pivot must be; null = it cannot be planned (nothing solid, no hull).</summary>
        public static RestPlan Plan(Transform piece, Vector3 spot, ZObject unit)
        {
            if (!piece) return null;
            var swP = System.Diagnostics.Stopwatch.StartNew(); PlanCacheBegin(); bool useBody = BodyFor(unit);   /* 1.6 kit fx16_gun_head_solid_fix4 (N93 round 5) */                                          // 1.6 kit fx16_gun_head_solid_fix1 (N93 round 2): the throw frame's cost; ground probes cached for this frame
            var inv = Quaternion.Inverse(piece.rotation); var pp = piece.position;
            var pts = new List<Vector3>(); Vector3 com = Vector3.zero; float wsum = 0f; var parts = new List<(Solid s, Matrix4x4 m)>();
            foreach (var r in piece.GetComponentsInChildren<MeshRenderer>())
            {
                if (!Body(r) || !r.TryGetComponent<MeshFilter>(out var mf) || !mf.sharedMesh) continue;
                var s = Get(mf.sharedMesh); if (s == null || s.hull == null) continue;
                var M = r.localToWorldMatrix; parts.Add((s, M));
                foreach (var h in RestHull(s, useBody)) pts.Add(inv * (M.MultiplyPoint3x4(h) - pp));                          // 1.6 kit fx16_gun_head_solid_fix4 (N93 round 5): its body's hull
                var ls = r.transform.lossyScale; float wv = s.vol * Mathf.Abs(ls.x * ls.y * ls.z);
                com += (inv * (M.MultiplyPoint3x4(s.com) - pp)) * wv; wsum += wv;
            }
            if (pts.Count < 4 || wsum <= 0f) { PlanFails++; return null; }
            com /= wsum;
            var faces = Hull.Make(pts);
            if (faces == null) { PlanFails++; return null; }
            var hv = new HashSet<int>(); foreach (var f in faces) { hv.Add(f.a); hv.Add(f.b); hv.Add(f.c); }
            var hp = new Vector3[hv.Count]; { int n = 0; foreach (int i in hv) hp[n++] = pts[i]; }
            var fl = Hull.Facets(pts, faces);
            // the stable faces: the centre of mass over the face (its projection inside it by MinMargin)
            var good = new List<Hull.Facet>(); float hmin = float.MaxValue;
            foreach (var f in fl)
            {
                f.h = f.off - Vector3.Dot(f.n, com);
                f.margin = Hull.Margin(pts, faces, f, com + f.n * f.h);
                if (f.margin >= MinMargin) { good.Add(f); hmin = Mathf.Min(hmin, f.h); }
            }
            if (good.Count == 0) { foreach (var f in fl) if (f.h < hmin) { hmin = f.h; } foreach (var f in fl) if (f.h <= hmin + 1e-4f) good.Add(f); }
            // a wreck lies on its side (as the old draw meant): faces turned more than SideDeg from the gun's own down come first, when stable ones exist
            float hside = float.MaxValue; foreach (var f in good) if (PreferSide && Vector3.Angle(f.n, Vector3.down) > SideDeg) hside = Mathf.Min(hside, f.h);
            bool side = hside < float.MaxValue; float hpick = side ? hside : hmin;
            var pick = new List<Hull.Facet>(); foreach (var f in good) if ((!side || Vector3.Angle(f.n, Vector3.down) > SideDeg) && f.h <= hpick * 1.15f + 0.03f) pick.Add(f);
            int firmN = 0; var settledF = SettledOn ? SettledFace(good, out firmN) : null;                               // 1.6 kit fx16_gun_head_solid_fix5 (N93 round 6): the settled pose
            var face = settledF ?? pick[Random.Range(0, pick.Count)];
            var plan = new RestPlan { pts = hp, com = com, face = face.n, facets = fl.Count, stable = good.Count, area = face.area, margin = face.margin };
            // its face down, any turn about the vertical, the trees it fells (item 360), the ground's slope
            var q0 = Quaternion.FromToRotation(face.n, Vector3.down); float bedDeg = 0f;                                    // 1.6 kit fx16_gun_head_solid_fix5 (N93 round 6): the bed-in
            var lean = settledF != null && useBody && BedIn ? BedInLean(hp, parts, inv, pp, useBody, com, q0, out bedDeg) : Quaternion.identity;
            float bedDig = bedDeg > 0f ? BedDigM : 0f;
            plan.settled = settledF != null; plan.firm = firmN; plan.centreH = face.h; plan.lean = bedDeg; plan.dig = bedDig;
            var q = Quaternion.AngleAxis(TestYawDeg >= 0f ? TestYawDeg : Random.Range(0f, 360f), Vector3.up) * lean * q0;   // 1.6 kit fx16_gun_head_solid_fix1 (N93 round 2): TestYawDeg (check aid)
            q = OzTreeCrush.TurretPick(piece, spot, q, unit);
            var gn = GroundNormal(spot, hp, q);
            plan.slopeDeg = Vector3.Angle(gn, Vector3.up);
            q = Quaternion.FromToRotation(Vector3.up, gn) * q;
            plan.ice = IceHolds(spot); plan.surface = SurfaceName(spot);
            // its lowest points Sink into the ground; on uneven ground it tips over its contact edge until its centre is over what it touches
            float y = 0f; int con = 0; float m = 0f; int tips = 0; float stepDeg = TipStepDeg; planDig = bedDig;   /* 1.6 kit fx16_gun_head_solid_fix5 (N93 round 6) */
            for (; tips <= TipMax; tips++)
            {
                y = Fit(hp, spot, q);
                m = SupportMargin(hp, com, spot, q, y, out con, out Vector3 axis, out Vector3 anchor);
                if (m >= 0f || tips == TipMax || axis == Vector3.zero) break;
                // turn about the contact edge (or the line across the single contact) through its contact point, the way that lowers the centre;
                // the step halves when neither way lowers it (0.1 deg at least)
                var piv = new Vector3(spot.x, y, spot.z); Quaternion best = q; Vector3 bestSpot = spot; float by = float.MaxValue;
                for (int sgn = -1; sgn <= 1; sgn += 2)
                {
                    var R = Quaternion.AngleAxis(sgn * stepDeg, axis); var q2 = R * q; var s2 = anchor + R * (piv - anchor);
                    var spot2 = new Vector3(s2.x, spot.y, s2.z); float y2 = Fit(hp, spot2, q2);
                    float cy = y2 + (q2 * com).y; if (cy < by) { by = cy; best = q2; bestSpot = spot2; }
                }
                if (by >= y + (q * com).y - 1e-5f) { stepDeg *= 0.5f; if (stepDeg < 0.1f) break; continue; }
                q = best; spot = bestSpot; TipSteps++;
            }
            planDig = 0f;   /* 1.6 kit fx16_gun_head_solid_fix5 (N93 round 6) */
            // the final fit: every drawn vertex within BandM over its lowest hull point counts too (a bump of the ground between its hull contacts)
            float lowHull = float.MaxValue; foreach (var p in hp) lowHull = Mathf.Min(lowHull, (q * p).y);
            var band = new List<Vector3>();
            foreach (var (s, M) in parts) if (RestVerts(s, useBody) != null) foreach (var v in RestVerts(s, useBody)) { var p = inv * (M.MultiplyPoint3x4(v) - pp); if ((q * p).y < lowHull + BandM) band.Add(p); }
            int bandAll = band.Count;                                                                                                                                                               
            // the settle and the watch fit by the hull and the lowest BandKeep of the band (a few hundred ground probes a frame at most)
            if (band.Count > BandKeep) { var qq = q; band.Sort((a, b) => (qq * a).y.CompareTo((qq * b).y)); band.RemoveRange(BandKeep, band.Count - BandKeep); }
            var keepPts = new List<Vector3>(hp); keepPts.AddRange(band); plan.pts = keepPts.ToArray(); plan.bandPts = bandAll;
            y = Fit(plan.pts, spot, q); plan.body = useBody; plan.press = PressAt(spot); y -= plan.press + plan.dig;   /* 1.6 kit fx16_gun_head_solid_fix4 (N93 round 5): on snow a little deeper; 1.6 kit fx16_gun_head_solid_fix5 (N93 round 6): + the bed-in dig */                                                                                    // 1.6 kit fx16_gun_head_solid_fix1 (N93 round 2): the rest height from the SAME points the settle and the watch fit by
            plan.rot = q; plan.at = new Vector3(spot.x, y, spot.z); plan.contacts = con; plan.margin = m; plan.tips = tips;
            Plans++; LastPlanMs = (float)swP.Elapsed.TotalMilliseconds;                                                  // 1.6 kit fx16_gun_head_solid_fix1 (N93 round 2)
            return plan;
        }

        /// <summary>The pivot height that puts the deepest of the points Sink into the ground under each.</summary>
        internal static float Fit(Vector3[] pts, Vector3 spot, Quaternion q)
        {
            float y = float.MinValue;
            foreach (var p in pts) { var w = q * p; float need = Ground(spot.x + w.x, spot.z + w.z) - w.y; if (need > y) y = need; }
            return y - Sink;
        }

        /// <summary>How far the centre (projected down) is inside the contact points' outline (+) or outside it (-), the contacts, and the axis to
        /// tip about (the outline edge nearest the centre, or across the single contact); zero axis = nothing to tip about.</summary>
        static float SupportMargin(Vector3[] pts, Vector3 com, Vector3 spot, Quaternion q, float y, out int contacts, out Vector3 axis, out Vector3 anchor)
        {
            anchor = new Vector3(spot.x, y, spot.z);
            var c2 = new List<Vector2>(); int low = -1; float lowGap = float.MaxValue;
            for (int i = 0; i < pts.Length; i++)
            {
                var w = q * pts[i]; float gx = spot.x + w.x, gz = spot.z + w.z, gap = y + w.y - Ground(gx, gz) + Sink;
                if (gap < ContactBand + planDig) c2.Add(new Vector2(w.x, w.z));   /* 1.6 kit fx16_gun_head_solid_fix5 (N93 round 6): what the bed-in digs in touches */
                if (gap < lowGap) { lowGap = gap; low = i; }
            }
            contacts = c2.Count; axis = Vector3.zero;
            var wc = q * com; var cc = new Vector2(wc.x, wc.z);
            var hull2 = Hull2(c2);
            if (hull2.Count >= 3)
            {
                float dmin = float.MaxValue; Vector2 ea = Vector2.zero, eb = Vector2.zero;
                for (int i = 0; i < hull2.Count; i++)
                {   // the signed distance to each outline edge (counter-clockwise outline: + = inside); the least one decides
                    var a = hull2[i]; var b = hull2[(i + 1) % hull2.Count]; var e = b - a; float l = e.magnitude; if (l < 1e-6f) continue;
                    float d = (e.x * (cc.y - a.y) - e.y * (cc.x - a.x)) / l;
                    if (d < dmin) { dmin = d; ea = a; eb = b; }
                }
                if (dmin >= 0f) return dmin;
                var ed = eb - ea; axis = new Vector3(ed.x, 0f, ed.y).normalized;                   // outside: tip about the edge it is beyond
                anchor = new Vector3(spot.x + ea.x, Ground(spot.x + ea.x, spot.z + ea.y), spot.z + ea.y);
                return dmin;
            }
            if (hull2.Count == 2) { var ed = hull2[1] - hull2[0]; if (ed.sqrMagnitude > 1e-8f) { axis = new Vector3(ed.x, 0f, ed.y).normalized; anchor = new Vector3(spot.x + hull2[0].x, Ground(spot.x + hull2[0].x, spot.z + hull2[0].y), spot.z + hull2[0].y); return -0.01f; } }
            if (low >= 0)
            {
                var w = q * pts[low]; var d = new Vector3(wc.x - w.x, 0f, wc.z - w.z);
                if (d.sqrMagnitude > 1e-10f) axis = Vector3.Cross(Vector3.up, d.normalized);
                anchor = new Vector3(spot.x + w.x, y + w.y, spot.z + w.z);
            }
            return -1f;
        }

        /// <summary>Andrew's monotone chain: the counter-clockwise outline of 2D points.</summary>
        static List<Vector2> Hull2(List<Vector2> p)
        {
            var o = new List<Vector2>();
            if (p.Count < 3) { o.AddRange(p); return o; }
            p.Sort((a, b) => a.x != b.x ? a.x.CompareTo(b.x) : a.y.CompareTo(b.y));
            var h = new Vector2[2 * p.Count]; int k = 0;
            for (int i = 0; i < p.Count; i++) { while (k >= 2 && Cross2(h[k - 2], h[k - 1], p[i]) <= 0f) k--; h[k++] = p[i]; }
            for (int i = p.Count - 2, t = k + 1; i >= 0; i--) { while (k >= t && Cross2(h[k - 2], h[k - 1], p[i]) <= 0f) k--; h[k++] = p[i]; }
            for (int i = 0; i < k - 1; i++) o.Add(h[i]);
            return o;
        }
        static float Cross2(Vector2 o, Vector2 a, Vector2 b) => (a.x - o.x) * (b.y - o.y) - (a.y - o.y) * (b.x - o.x);

        /// <summary>The ground's normal under the head (a plane through four ground samples at the head's own reach); flat past MaxSlopeDeg.</summary>
        static Vector3 GroundNormal(Vector3 spot, Vector3[] pts, Quaternion q)
        {
            float r = 0f; foreach (var p in pts) { var w = q * p; r = Mathf.Max(r, new Vector2(w.x, w.z).magnitude); }
            r = Mathf.Clamp(r * 0.6f, 0.4f, 1.5f);
            float xa = Ground(spot.x - r, spot.z), xb = Ground(spot.x + r, spot.z), za = Ground(spot.x, spot.z - r), zb = Ground(spot.x, spot.z + r);
            var n = Vector3.Cross(new Vector3(0f, zb - za, 2f * r), new Vector3(2f * r, xb - xa, 0f)).normalized;
            if (n.y < 0f) n = -n;
            return Vector3.Angle(n, Vector3.up) > MaxSlopeDeg ? Vector3.up : n;
        }

        static bool IsSolid(Mesh m) { foreach (var kv in cache) if (kv.Value != null && kv.Value.mesh == m) return true; return false; }

        /// <summary>OzWreckTurretRest: a head this kit lays down is watched by its own rest (never the box measure).</summary>
        public static bool Owns(Transform t) => t && (t.TryGetComponent<OzGunHeadRest>(out _) || t.TryGetComponent<OzGunHeadSink>(out _));   // 1.6 kit fx16_gun_head_solid_fix1 (N93 round 2): + a head going into the water

        // =============================================================================================== the log line
        internal static void Report(Transform piece, RestPlan plan, ZObject unit, float settle)
        {
            Rests++; if (plan.ice) IceRests++;
            float low = float.MaxValue; Vector3 lowAt = piece.position; int meshes = 0, open = 0;
            foreach (var r in piece.GetComponentsInChildren<MeshRenderer>())
            {
                if (!Body(r) || !r.TryGetComponent<MeshFilter>(out var mf) || !mf.sharedMesh) continue;
                meshes++; if (!IsSolid(mf.sharedMesh)) open++;                                                          // a mesh drawn that is not a closed copy
                var M = r.localToWorldMatrix; var v = mf.sharedMesh.vertices;
                foreach (var p in v) { var w = M.MultiplyPoint3x4(p); if (w.y < low) { low = w.y; lowAt = w; } }
            }
            var pp = piece.position; float gPivot = Ground(pp.x, pp.z), gLow = Ground(lowAt.x, lowAt.z);
            float lowest = low; var lowestAt = lowAt; if (WaterOn) NearestSupport(piece, ref low, ref lowAt, ref gLow);
            float bodyGap = BodyGap(piece, plan, out float fringeDepth); DentUnder(piece, plan);                            // 1.6 kit fx16_gun_head_solid_fix4 (N93 round 5)   // 1.6 kit fx16_gun_head_solid_fix1 (N93 round 2)
            float tilt = Vector3.Angle(piece.rotation * plan.face, Vector3.down);
            var g = ZGame.I;
            LastRest = $"head rest {unit?.Type}#{unit?.Id} {(g ? g.level : "-")}: at ({pp.x:F2}, {pp.y:F3}, {pp.z:F2}) on {plan.surface}, ground {gPivot:F3} there; {(WaterOn ? "point nearest its support" : "lowest drawn point")} {low:F3} at ({lowAt.x:F2}, {lowAt.z:F2}), ground {gLow:F3} under it, gap {low - gLow:+0.000;-0.000} m; {(WaterOn ? $"lowest drawn point {lowest:F3} over {(WaterAt(lowestAt, out _, out _) ? "OPEN WATER" : "ice / ground")}; BODY gap {bodyGap:+0.000;-0.000} m ({(plan.body ? "rests on its body, fringe left out" : "no fringe: all of it")}), fringe deepest {fringeDepth:+0.000;-0.000} m, pressed {plan.press:F2} m into snow; throw frame: copies {LastSwapMs:F2} ms, plan {LastPlanMs:F2} ms; " : "")}" +
                       $"{SettleWords(plan)}contacts {plan.contacts}, centre inside them by {plan.margin:F3} m, face {plan.area:F2} m2 ({plan.stable} stable of {plan.facets} faces), tilt off its face {tilt:F1} deg, ground slope {plan.slopeDeg:F1} deg, tip steps {plan.tips}, fit points {plan.pts.Length} (hull + lowest band of {plan.bandPts}), settle {settle:F2} s, meshes {meshes} (not solid {open})";
            if (LogRest) Debug.Log("[OpenZ N93] " + LastRest);
        }
    }

    // =================================================================================================== the convex hull
    public static partial class OzGunHeadSolid
    {
        internal static class Hull
        {
            public struct Face { public int a, b, c; public Vector3 n; public float off; public bool alive; }
            public sealed class Facet { public Vector3 n; public float off, area, h, margin; public List<int> tris = new List<int>(); }

            sealed class QF { public int a, b, c; public Vector3 n; public float off; public bool alive = true; public List<int> outside = new List<int>(); }

            /// <summary>Quickhull: the points deduplicated on a 0.5 mm grid; an initial tetrahedron; each outside point kept in the list of the face
            /// it is farthest outside; a face's farthest point is the eye; the faces it sees are found by walking from that face across edges (one
            /// connected region); their horizon gets a cone; the orphaned points go to the new faces they are outside of, else they are dropped.
            /// eps = 1e-4 of the points' extent (floats). Null when the points are flat or too few. Faces index p; outward (Cross(b - a, c - a)).</summary>
            public static List<Face> Make(List<Vector3> pin)
            {
                var ids = new List<int>(); var grid = new HashSet<Vector3Int>();
                for (int i = 0; i < pin.Count; i++)
                {
                    var g = new Vector3Int(Mathf.RoundToInt(pin[i].x / 5e-4f), Mathf.RoundToInt(pin[i].y / 5e-4f), Mathf.RoundToInt(pin[i].z / 5e-4f));
                    if (grid.Add(g)) ids.Add(i);
                }
                int n = ids.Count; if (n < 4) return null;
                var p = new Vector3[n]; for (int i = 0; i < n; i++) p[i] = pin[ids[i]];
                float scale = 1e-6f; foreach (var q in p) scale = Mathf.Max(scale, Mathf.Abs(q.x), Mathf.Abs(q.y), Mathf.Abs(q.z));
                float eps = 1e-4f * scale;
                int i0 = 0, i1 = 0; for (int i = 1; i < n; i++) { if (p[i].x < p[i0].x) i0 = i; if (p[i].x > p[i1].x) i1 = i; }
                if ((p[i1] - p[i0]).magnitude < eps) return null;
                var d = (p[i1] - p[i0]).normalized; int i2 = -1; float bd = eps;
                for (int i = 0; i < n; i++) { float x = Vector3.Cross(p[i] - p[i0], d).magnitude; if (x > bd) { bd = x; i2 = i; } }
                if (i2 < 0) return null;
                var nn = Vector3.Cross(p[i1] - p[i0], p[i2] - p[i0]).normalized; int i3 = -1; bd = eps;
                for (int i = 0; i < n; i++) { float x = Mathf.Abs(Vector3.Dot(p[i] - p[i0], nn)); if (x > bd) { bd = x; i3 = i; } }
                if (i3 < 0) return null;
                var centre = (p[i0] + p[i1] + p[i2] + p[i3]) * 0.25f;
                var F = new List<QF>(); var edge = new Dictionary<long, int>();
                long K(int u, int v) => (long)u * n + v;
                int Add(int a, int b, int c, bool orient)
                {
                    var nr = Vector3.Cross(p[b] - p[a], p[c] - p[a]); float l = nr.magnitude; nr = l > 0f ? nr / l : nr;
                    float off = Vector3.Dot(nr, p[a]);
                    if (orient && Vector3.Dot(nr, centre) - off > 0f) { int t = b; b = c; c = t; nr = -nr; off = -off; }
                    int k = F.Count; F.Add(new QF { a = a, b = b, c = c, n = nr, off = off });
                    edge[K(a, b)] = k; edge[K(b, c)] = k; edge[K(c, a)] = k;
                    return k;
                }
                void Assign(List<int> cands, List<int> faces)
                {
                    foreach (int q in cands)
                    {
                        int best = -1; float bv = eps;
                        foreach (int k in faces) { float dd = Vector3.Dot(F[k].n, p[q]) - F[k].off; if (dd > bv) { bv = dd; best = k; } }
                        if (best >= 0) F[best].outside.Add(q);
                    }
                }
                var start = new List<int> { Add(i0, i1, i2, true), Add(i0, i1, i3, true), Add(i0, i2, i3, true), Add(i1, i2, i3, true) };
                var rest = new List<int>(n); for (int i = 0; i < n; i++) if (i != i0 && i != i1 && i != i2 && i != i3) rest.Add(i);
                Assign(rest, start);
                var stack = new Stack<int>(start);
                var vis = new List<int>(); var seen = new HashSet<int>(); var horizon = new List<(int, int)>(); var orphans = new List<int>(); var made = new List<int>();
                int guard = 0;
                while (stack.Count > 0 && guard++ < 200000)
                {
                    int k0 = stack.Pop(); var f0 = F[k0];
                    if (!f0.alive || f0.outside.Count == 0) continue;
                    int eye = f0.outside[0]; float far = float.MinValue;
                    foreach (int q in f0.outside) { float dd = Vector3.Dot(f0.n, p[q]) - f0.off; if (dd > far) { far = dd; eye = q; } }
                    var e = p[eye];
                    vis.Clear(); seen.Clear(); vis.Add(k0); seen.Add(k0);
                    for (int i = 0; i < vis.Count; i++)
                    {   // the region the eye sees: walked from k0 across edges
                        var g = F[vis[i]];
                        Walk(g.a, g.b); Walk(g.b, g.c); Walk(g.c, g.a);
                        void Walk(int u, int v)
                        {
                            if (!edge.TryGetValue(K(v, u), out int h) || seen.Contains(h)) return;
                            if (F[h].alive && Vector3.Dot(F[h].n, e) - F[h].off > eps) { seen.Add(h); vis.Add(h); }
                        }
                    }
                    horizon.Clear();
                    foreach (int fk in vis)
                    {
                        var g = F[fk];
                        Rim(g.a, g.b); Rim(g.b, g.c); Rim(g.c, g.a);
                        void Rim(int u, int v) { if (!edge.TryGetValue(K(v, u), out int h) || !seen.Contains(h)) horizon.Add((u, v)); }
                    }
                    orphans.Clear();
                    foreach (int fk in vis)
                    {
                        var g = F[fk]; g.alive = false; orphans.AddRange(g.outside); g.outside.Clear();
                        Drop(g.a, g.b, fk); Drop(g.b, g.c, fk); Drop(g.c, g.a, fk);
                    }
                    made.Clear();
                    foreach (var (u, v) in horizon) made.Add(Add(u, v, eye, false));
                    orphans.Remove(eye);
                    Assign(orphans, made);
                    foreach (int k in made) stack.Push(k);
                }
                var outF = new List<Face>();
                foreach (var f in F) if (f.alive) outF.Add(new Face { a = ids[f.a], b = ids[f.b], c = ids[f.c], n = f.n, off = f.off, alive = true });
                return outF;
                void Drop(int u, int v, int k) { if (edge.TryGetValue(K(u, v), out int g) && g == k) edge.Remove(K(u, v)); }
            }

            /// <summary>The flat faces: neighbouring hull triangles in one plane (2 degrees, 4 mm) joined, the largest first.</summary>
            public static List<Facet> Facets(List<Vector3> p, List<Face> f)
            {
                int n = p.Count; var em = new Dictionary<long, int>(); var area = new float[f.Count];
                for (int i = 0; i < f.Count; i++)
                {
                    em[(long)f[i].a * n + f[i].b] = i; em[(long)f[i].b * n + f[i].c] = i; em[(long)f[i].c * n + f[i].a] = i;
                    area[i] = 0.5f * Vector3.Cross(p[f[i].b] - p[f[i].a], p[f[i].c] - p[f[i].a]).magnitude;
                }
                var order = new List<int>(); for (int i = 0; i < f.Count; i++) order.Add(i);
                order.Sort((x, y) => area[y].CompareTo(area[x]));
                var gid = new int[f.Count]; for (int i = 0; i < gid.Length; i++) gid[i] = -1;
                var outL = new List<Facet>(); float cosTol = Mathf.Cos(2f * Mathf.Deg2Rad); var st = new Stack<int>();
                foreach (int s in order)
                {
                    if (gid[s] >= 0) continue;
                    var fc = new Facet(); int g = outL.Count; gid[s] = g; st.Push(s); var n0 = f[s].n; float o0 = f[s].off;
                    while (st.Count > 0)
                    {
                        int i = st.Pop(); fc.tris.Add(i);
                        int[] cs = { f[i].a, f[i].b, f[i].c };
                        for (int e = 0; e < 3; e++)
                        {
                            int u = cs[e], v = cs[(e + 1) % 3];
                            if (!em.TryGetValue((long)v * n + u, out int j) || gid[j] >= 0) continue;
                            if (Vector3.Dot(f[j].n, n0) < cosTol) continue;
                            if (Mathf.Abs(Vector3.Dot(n0, p[f[j].a]) - o0) > 0.004f || Mathf.Abs(Vector3.Dot(n0, p[f[j].b]) - o0) > 0.004f || Mathf.Abs(Vector3.Dot(n0, p[f[j].c]) - o0) > 0.004f) continue;
                            gid[j] = g; st.Push(j);
                        }
                    }
                    var nsum = Vector3.zero; float a = 0f; foreach (int i in fc.tris) { nsum += f[i].n * area[i]; a += area[i]; }
                    fc.n = nsum.sqrMagnitude > 0f ? nsum.normalized : n0; fc.area = a;
                    float off = float.MinValue; foreach (int i in fc.tris) { off = Mathf.Max(off, Vector3.Dot(fc.n, p[f[i].a])); off = Mathf.Max(off, Vector3.Dot(fc.n, p[f[i].b])); off = Mathf.Max(off, Vector3.Dot(fc.n, p[f[i].c])); }
                    fc.off = off; outL.Add(fc);
                }
                return outL;
            }

            /// <summary>q on the facet's plane: + its distance to the facet's outline when inside the facet, - when outside.</summary>
            public static float Margin(List<Vector3> p, List<Face> f, Facet fc, Vector3 q)
            {
                bool inside = false;
                foreach (int i in fc.tris)
                {
                    Vector3 a = p[f[i].a], b = p[f[i].b], c = p[f[i].c];
                    if (Vector3.Dot(Vector3.Cross(b - a, q - a), fc.n) >= -1e-9f && Vector3.Dot(Vector3.Cross(c - b, q - b), fc.n) >= -1e-9f && Vector3.Dot(Vector3.Cross(a - c, q - c), fc.n) >= -1e-9f) { inside = true; break; }
                }
                var es = new HashSet<long>(); int n = p.Count;
                foreach (int i in fc.tris) { es.Add((long)f[i].a * n + f[i].b); es.Add((long)f[i].b * n + f[i].c); es.Add((long)f[i].c * n + f[i].a); }
                float dmin = float.MaxValue;
                foreach (long k in es)
                {
                    int u = (int)(k / n), v = (int)(k % n);
                    if (es.Contains((long)v * n + u)) continue;                                                   // inside the facet
                    var ab = p[v] - p[u]; float t = Mathf.Clamp01(Vector3.Dot(q - p[u], ab) / Mathf.Max(ab.sqrMagnitude, 1e-12f));
                    dmin = Mathf.Min(dmin, (q - (p[u] + t * ab)).magnitude);
                }
                if (dmin == float.MaxValue) dmin = 0f;
                return inside ? dmin : -dmin;
            }
        }
    }
}

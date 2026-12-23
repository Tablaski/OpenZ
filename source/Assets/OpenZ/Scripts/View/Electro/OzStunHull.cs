using System.Collections.Generic;
using UnityEngine;

namespace OpenZ
{

    /// <summary>
    /// The points ON a stunned
    /// unit's own skin that the stun arcs crawl between. Before, the arcs ran between points on ONE box round the whole model (all
    /// renderers in one AABB, faces of that box: for the round shuttle the corners of that box sit far off the hull) and bowed out by a
    /// fifth of their length: lines in the air, wider than the ship. Here every body PART gives its own points:
    /// <list type="bullet">
    /// <item>a readable mesh (the shuttle kit and the vehicles in the built player: exe 21 counted BuiltReadable for every vehicle):
    /// points spread over its TRIANGLES by area (cached per mesh once), with the interpolated vertex normal;</item>
    /// <item>a mesh that is not readable in the player: a point on the part's own ROUNDED box (an L4 superellipsoid fitted to the
    /// renderer's local bounds): it touches the box faces in the middle and rounds the corners off;</item>
    /// <item>robots (Humanoid): points round the body segments (hips-spine-chest-head, upper / lower arms and legs), on a capsule of a
    /// share of the segment's length, riding the bone.</item>
    /// </list>
    /// Fix round 2 after exe 21 (lead: "only ONE to THREE short squiggles show at any moment, always at the unit's silhouette ... nothing
    /// crawls over the top of the hull"). Two causes, both here: (1) the old vertex pick stepped through a part's 120 vertex samples by
    /// 7919, and 7919 = 7920 - 1 with 7920 divisible by 120, 24, 36, 40, 48, 60, 72, 80 ...: the step was -1, so the up to 40 points of a
    /// part were CONSECUTIVE vertices of its buffer, one patch of the mesh (on the shuttle one pod's rim and the nose); (2) vertices
    /// anywhere: undersides, under the turret, inside the fenders, on the far side; the arcs between them run inside or behind the hull
    /// and the depth test hides them. Now the candidates (CandTotal, spread over the parts by surface, then over each part's triangles by
    /// area) are filtered to the SEEN skin: no undersides (normal up-share below UnderMax), and on a height grid over the unit's
    /// footprint (root frame, cells of CellShare x the half size) a point is kept only near the TOP of its cell (TopTol + TopTolSize x
    /// half size) or on an exposed wall (a side face whose outward neighbour cell is lower); then up to MaxPts are picked spread out
    /// (min spacing SpreadShare x the half size). The arcs (OzStunArcs) are also pulled toward the camera when drawn.
    /// Every point keeps the transform it rides (a turning turret, the shuttle's legs, a robot's arm), its local position and its
    /// outward normal. Built once when the stun starts (no per-frame allocation). View only: never the sim's random.
    /// </summary>
    public sealed class OzStunHull
    {
        public struct Pt { public Transform t; public Vector3 lp, ln; }
        public readonly List<Pt> pts = new List<Pt>(64);
        /// <summary>The half size of the fitted points (m, world): the largest half extent of their box when built.</summary>
        public float Size { get; private set; } = 1f;
        /// <summary>fix round 2: the height of the highest fitted point above the unit's root (m) when built (the stun light sits above it).</summary>
        public float Top { get; private set; } = 1f;
        public bool Robot { get; private set; }
        public Transform Root { get; private set; }
        public int Parts { get; private set; }
        public int ReadableParts { get; private set; }

        /// <summary>Counters for the look check (OpenZElectroFx Report / the look hook's get). fix round 2: CandSeen = surface candidates
        /// made, CandUnder = dropped as underside, CandHidden = dropped as covered from above (not on the seen skin), CandKept = kept on
        /// the seen skin, LastPts / LastKept = the last hull's points and kept candidates.</summary>
        public static int Built, BuiltReadable, BuiltRounded, BuiltBones;
        public static int CandSeen, CandUnder, CandHidden, CandKept, LastPts, LastKept;

        /// <summary>fix round 2 tuning (all m or shares): points per hull (was 56), surface candidates per hull, samples cached per mesh,
        /// the underside limit (normal's up share), the height-grid cell (share of the half size, clamped), the top tolerance, a wall's
        /// up-share limit, the spread spacing.</summary>
        public static int MaxPts = 64, CandTotal = 420, MeshSamples = 256;
        public static float UnderMax = -0.2f, CellShare = 0.28f, CellMin = 0.18f, CellMax = 0.6f, TopTol = 0.12f, TopTolSize = 0.08f,
                            WallUp = 0.55f, WallDrop = 0.05f, SpreadShare = 0.2f;

        const int CandCap = 640, GridCap = 48;
        struct Cand { public Transform t; public Vector3 lp, ln, rp, rn; }
        static readonly Cand[] cand = new Cand[CandCap];
        static readonly int[] order = new int[CandCap];
        static readonly float[] top = new float[GridCap * GridCap];
        static readonly Dictionary<Mesh, Vector3[]> meshPts = new Dictionary<Mesh, Vector3[]>();
        static readonly Dictionary<Mesh, Vector3[]> meshNrm = new Dictionary<Mesh, Vector3[]>();
        static readonly List<Renderer> rs = new List<Renderer>(48);
        static readonly string[] SkipKeys = { "cone", "decal", "ring", "shadow", "marker", "plume", "jet", "exhaust", "dust", "trail", "light", "lamp", "beacon", "blink", "select", "outline", "lod1", "lod2", "lod3", "collider", "proxy" };

        public static OzStunHull Build(Component view, bool robot, uint seed)
        {
            if (!view) return null;
            var h = new OzStunHull { Root = view.transform, Robot = robot };
            var rng = new ElectroBoltShape.Rng(seed == 0u ? 0x2545F491u : seed);
            if (robot) h.FromBones(view, ref rng);
            if (h.pts.Count < 6) { h.pts.Clear(); h.FromParts(view, ref rng, robot); }
            if (h.pts.Count < 2) return h;
            // the size from the points themselves; the top above the root
            var b = new Bounds(h.W(0), Vector3.zero);
            for (int i = 1; i < h.pts.Count; i++) b.Encapsulate(h.W(i));
            h.Size = Mathf.Max(0.3f, Mathf.Max(b.extents.x, Mathf.Max(b.extents.y, b.extents.z)));
            h.Top = Mathf.Max(0.3f, b.max.y - h.Root.position.y);
            LastPts = h.pts.Count;
            Built++;
            return h;
        }

        public Vector3 W(int i) { var p = pts[i]; return p.t ? p.t.TransformPoint(p.lp) : (Root ? Root.position : Vector3.zero); }
        public Vector3 N(int i) { var p = pts[i]; var n = p.t ? p.t.TransformDirection(p.ln) : Vector3.up; float m = n.magnitude; return m > 1e-5f ? n / m : Vector3.up; }

        /// <summary>fix round 2: where the stun's blue point light goes: over the unit's centre, `lift` m above its top (was 0.3 m over the
        /// hull's CENTRE, i.e. inside the hull: its light reached the ground but never the hull's top, the side the camera sees).</summary>
        public Vector3 LightPos(Vector3 centre, float lift) => new Vector3(centre.x, (Root ? Root.position.y : centre.y) + Top + lift, centre.z);

        // ------------------------------------------------------------------ robots: capsules round the Humanoid segments
        static readonly HumanBodyBones[] SegA = { HumanBodyBones.Hips, HumanBodyBones.Spine, HumanBodyBones.Chest, HumanBodyBones.Neck,
            HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm,
            HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg };
        static readonly HumanBodyBones[] SegB = { HumanBodyBones.Spine, HumanBodyBones.Chest, HumanBodyBones.Neck, HumanBodyBones.Head,
            HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand,
            HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot, HumanBodyBones.RightLowerLeg, HumanBodyBones.RightFoot };
        /// <summary>capsule radius as a share of the segment length (trunk wide, limbs slim) and points per segment.</summary>
        static readonly float[] SegR = { 0.75f, 0.75f, 0.6f, 0.9f, 0.32f, 0.3f, 0.32f, 0.3f, 0.3f, 0.26f, 0.3f, 0.26f };
        static readonly int[] SegN = { 4, 4, 4, 4, 3, 2, 3, 2, 3, 3, 3, 3 };

        void FromBones(Component view, ref ElectroBoltShape.Rng rng)
        {
            var anim = view.GetComponentInChildren<Animator>();
            if (!anim || !anim.isHuman) return;
            for (int s = 0; s < SegA.Length; s++)
            {
                var a = anim.GetBoneTransform(SegA[s]); var bt = anim.GetBoneTransform(SegB[s]);
                if (s == 2 && !a) a = anim.GetBoneTransform(HumanBodyBones.Spine);
                if (s == 3 && !a) a = anim.GetBoneTransform(HumanBodyBones.Chest);
                if (!a || !bt) continue;
                Vector3 pa = a.position, pb = bt.position, d = pb - pa; float len = d.magnitude;
                if (len < 0.03f) continue;
                if (s == 3) { pb += d / len * len * 0.8f; d = pb - pa; len = d.magnitude; }          // the head: past the head bone to the crown
                ElectroBoltShape.Frame(d, out var u, out var v);
                float r = Mathf.Clamp(len * SegR[s], 0.04f, 0.32f);
                for (int k = 0; k < SegN[s] && pts.Count < MaxPts; k++)
                {
                    float t = (k + 0.25f + 0.5f * rng.Next()) / SegN[s];
                    float ang = rng.Next() * 6.2831853f;
                    var nrm = u * Mathf.Cos(ang) + v * Mathf.Sin(ang);
                    var w = pa + d * t + nrm * (r + 0.02f);
                    pts.Add(new Pt { t = a, lp = a.InverseTransformPoint(w), ln = a.InverseTransformDirection(nrm) });
                }
            }
            if (pts.Count >= 6) BuiltBones++;
        }

        // ------------------------------------------------------------------ rigid parts: surface candidates, filtered to the seen skin
        void FromParts(Component view, ref ElectroBoltShape.Rng rng, bool robot)
        {
            rs.Clear(); view.GetComponentsInChildren(false, rs);
            // the parts and their area (a part gets candidates by its share of the summed surface)
            float total = 0f; int nParts = 0;
            for (int i = 0; i < rs.Count; i++)
            {
                var r = rs[i];
                if (!Usable(r, robot)) { rs[i] = null; continue; }
                var e = Ext(r); total += e.x * e.y + e.y * e.z + e.z * e.x; nParts++;
            }
            if (nParts == 0 || total <= 0f) return;
            var root = view.transform; var inv = Quaternion.Inverse(root.rotation); var rootPos = root.position;
            int nc = 0, candMax = Mathf.Clamp(CandTotal, 16, CandCap);
            bool anyReadable = false;
            foreach (var r in rs)
            {
                if (!r || nc >= candMax) continue;
                var e = Ext(r); float share = (e.x * e.y + e.y * e.z + e.z * e.x) / total;
                int n = Mathf.Clamp(Mathf.RoundToInt(share * candMax), 3, Mathf.Max(3, MeshSamples));
                if (nc + n > candMax) n = candMax - nc;
                if (n <= 0) break;
                Parts++;
                var tr = r.transform;
                var mf = r is MeshRenderer ? r.GetComponent<MeshFilter>() : null;
                var mesh = mf ? mf.sharedMesh : null;
                if (mesh && mesh.isReadable && !r.isPartOfStaticBatch && Samples(mesh, out var sp, out var sn))
                {
                    anyReadable = true; ReadableParts++;
                    for (int k = 0; k < n; k++)
                    {
                        int j = rng.Int(sp.Length);
                        Add(ref nc, tr, sp[j], sn[j], inv, rootPos);
                    }
                }
                else
                {
                    bool world = r is SkinnedMeshRenderer;                                              // its local bounds are in root-bone space: use the world box
                    var lb = world ? r.bounds : r.localBounds; var c = lb.center; var ex = lb.extents;
                    for (int k = 0; k < n; k++)
                    {
                        // a direction, then onto the L4 unit ball: |x|^4 + |y|^4 + |z|^4 = 1 (a rounded box)
                        var d = new Vector3(rng.Next() * 2f - 1f, rng.Next() * 2f - 1f, rng.Next() * 2f - 1f);
                        if (d.sqrMagnitude < 1e-4f) d = Vector3.up;
                        float q = Mathf.Pow(d.x * d.x * d.x * d.x + d.y * d.y * d.y * d.y + d.z * d.z * d.z * d.z, 0.25f);
                        d /= Mathf.Max(q, 1e-4f);
                        var lp = c + Vector3.Scale(d, ex);
                        var gn = new Vector3(d.x * d.x * d.x / Mathf.Max(ex.x, 1e-3f), d.y * d.y * d.y / Mathf.Max(ex.y, 1e-3f), d.z * d.z * d.z / Mathf.Max(ex.z, 1e-3f));
                        if (gn.sqrMagnitude < 1e-8f) gn = Vector3.up;
                        gn.Normalize();
                        if (world) Add(ref nc, tr, tr.InverseTransformPoint(lp), tr.InverseTransformDirection(gn), inv, rootPos);
                        else Add(ref nc, tr, lp, gn, inv, rootPos);
                    }
                }
            }
            if (anyReadable) BuiltReadable++; else BuiltRounded++;
            Select(nc, ref rng);
        }

        static void Add(ref int nc, Transform tr, Vector3 lp, Vector3 ln, Quaternion inv, Vector3 rootPos)
        {
            if (nc >= CandCap) return;
            var w = tr.TransformPoint(lp); var wn = tr.TransformDirection(ln);
            float m = wn.magnitude; wn = m > 1e-6f ? wn / m : Vector3.up;
            cand[nc++] = new Cand { t = tr, lp = lp, ln = ln, rp = inv * (w - rootPos), rn = inv * wn };
            CandSeen++;
        }

        /// <summary>fix round 2: keeps the candidates on the skin the strategy camera sees (no undersides; near the top of their cell of a
        /// height grid over the footprint, or on an exposed wall), then picks up to MaxPts of them spread out.</summary>
        void Select(int nc, ref ElectroBoltShape.Rng rng)
        {
            if (nc <= 0) return;
            float minX = float.MaxValue, maxX = float.MinValue, minZ = float.MaxValue, maxZ = float.MinValue;
            int alive = 0;
            for (int i = 0; i < nc; i++)
            {
                if (cand[i].rn.y < UnderMax) { cand[i].t = null; CandUnder++; continue; }
                var p = cand[i].rp; alive++;
                if (p.x < minX) minX = p.x; if (p.x > maxX) maxX = p.x; if (p.z < minZ) minZ = p.z; if (p.z > maxZ) maxZ = p.z;
            }
            if (alive == 0) return;
            float half = Mathf.Max(0.3f, 0.5f * Mathf.Max(maxX - minX, maxZ - minZ));
            float cell = Mathf.Clamp(half * CellShare, CellMin, CellMax);
            int gx = Mathf.Clamp(Mathf.CeilToInt((maxX - minX) / cell) + 1, 1, GridCap), gz = Mathf.Clamp(Mathf.CeilToInt((maxZ - minZ) / cell) + 1, 1, GridCap);
            for (int i = 0; i < gx * gz; i++) top[i] = float.MinValue;
            for (int i = 0; i < nc; i++)
            {
                if (!cand[i].t) continue;
                int c = Cell(cand[i].rp.x, cand[i].rp.z, minX, minZ, cell, gx, gz);
                if (cand[i].rp.y > top[c]) top[c] = cand[i].rp.y;
            }
            float tol = TopTol + TopTolSize * half;
            int kept = 0;
            for (int i = 0; i < nc; i++)
            {
                if (!cand[i].t) continue;
                var p = cand[i].rp; var n = cand[i].rn;
                bool keep = p.y >= top[Cell(p.x, p.z, minX, minZ, cell, gx, gz)] - tol;
                if (!keep && n.y < WallUp)
                {   // a wall: kept when the cell one step out along its normal is lower (nothing stands in front of it) or off the grid
                    var hn = new Vector2(n.x, n.z); float hl = hn.magnitude;
                    if (hl > 0.2f)
                    {
                        hn /= hl;
                        float ox = p.x + hn.x * cell, oz = p.z + hn.y * cell;
                        int ix = Mathf.FloorToInt((ox - minX) / cell), iz = Mathf.FloorToInt((oz - minZ) / cell);
                        keep = ix < 0 || iz < 0 || ix >= gx || iz >= gz || top[iz * gx + ix] < p.y - WallDrop;
                    }
                }
                if (keep) order[kept++] = i; else { cand[i].t = null; CandHidden++; }
            }
            CandKept += kept; LastKept = kept;
            if (kept == 0) return;
            // spread: shuffled, then greedy with a minimum spacing; the rest fills up without it
            for (int i = kept - 1; i > 0; i--) { int j = rng.Int(i + 1); int tmp = order[i]; order[i] = order[j]; order[j] = tmp; }
            int want = Mathf.Clamp(MaxPts, 2, PickCap);
            float sep2 = (SpreadShare * half) * (SpreadShare * half);
            int np = 0;
            for (int pass = 0; pass < 2 && np < want; pass++)
                for (int k = 0; k < kept && np < want; k++)
                {
                    int i = order[k]; if (i < 0) continue;
                    if (pass == 0 && TooClose(i, np, sep2)) continue;
                    pts.Add(new Pt { t = cand[i].t, lp = cand[i].lp, ln = cand[i].ln });
                    picked[np++] = i; order[k] = -1;
                }
            for (int i = 0; i < nc; i++) cand[i].t = null;                                        // no stale references in the static buffer
        }

        const int PickCap = 128;
        static readonly int[] picked = new int[PickCap];
        static bool TooClose(int i, int np, float sep2)
        {
            for (int q = 0; q < np; q++) if ((cand[picked[q]].rp - cand[i].rp).sqrMagnitude < sep2) return true;
            return false;
        }

        static int Cell(float x, float z, float minX, float minZ, float cell, int gx, int gz)
        {
            int ix = Mathf.Clamp(Mathf.FloorToInt((x - minX) / cell), 0, gx - 1), iz = Mathf.Clamp(Mathf.FloorToInt((z - minZ) / cell), 0, gz - 1);
            return iz * gx + ix;
        }

        static Vector3 Ext(Renderer r)
        {
            var e = r is SkinnedMeshRenderer ? r.bounds.extents : Vector3.Scale(r.localBounds.extents, r.transform.lossyScale);
            return new Vector3(Mathf.Abs(e.x), Mathf.Abs(e.y), Mathf.Abs(e.z));
        }

        static bool Usable(Renderer r, bool robot)
        {
            if (!r || !r.enabled || !r.gameObject.activeInHierarchy) return false;
            if (r is ParticleSystemRenderer || r is TrailRenderer || r is LineRenderer || r is SpriteRenderer || r is BillboardRenderer) return false;
            if (!(r is MeshRenderer) && !(r is SkinnedMeshRenderer)) return false;
            if (!robot && r is SkinnedMeshRenderer) return false;                                       // a vehicle: its hull, not the driver in the hatch
            if (OpenZPyroBurnSurface.NotBody(r)) return false;                                          // muzzle / flame / glow / helper / transparent
            string n = r.name.ToLowerInvariant();
            foreach (var k in SkipKeys) if (n.Contains(k)) return false;
            var e = Ext(r);
            if (Mathf.Max(e.x, Mathf.Max(e.y, e.z)) < 0.06f) return false;                              // bolts, rivets, tiny details
            return true;
        }

        /// <summary>fix round 2: MeshSamples points spread over the mesh's triangles by AREA (stratified, seeded by the mesh's size), each
        /// with its interpolated vertex normal (the face normal where the mesh has none). Cached per mesh; built once.</summary>
        static bool Samples(Mesh m, out Vector3[] p, out Vector3[] n)
        {
            if (meshPts.TryGetValue(m, out p)) { n = meshNrm[m]; return p != null; }
            p = null; n = null;
            try
            {
                var v = m.vertices; var nn = m.normals; var tri = m.triangles;
                int nt = tri != null ? tri.Length / 3 : 0;
                if (v != null && v.Length > 0 && nt > 0)
                {
                    bool hasN = nn != null && nn.Length == v.Length;
                    var cum = new float[nt]; float acc = 0f;
                    for (int i = 0; i < nt; i++)
                    {
                        Vector3 a = v[tri[3 * i]], b = v[tri[3 * i + 1]], c = v[tri[3 * i + 2]];
                        acc += Vector3.Cross(b - a, c - a).magnitude * 0.5f; cum[i] = acc;
                    }
                    if (acc > 1e-9f)
                    {
                        int k = Mathf.Max(8, MeshSamples);
                        p = new Vector3[k]; n = new Vector3[k];
                        var r = new ElectroBoltShape.Rng(((uint)v.Length * 2654435761u) ^ ((uint)nt * 40503u) ^ 0x5bd1e995u);
                        for (int s = 0; s < k; s++)
                        {
                            float x = (s + r.Next()) / k * acc;
                            int lo = 0, hi = nt - 1;
                            while (lo < hi) { int mid = (lo + hi) >> 1; if (cum[mid] < x) lo = mid + 1; else hi = mid; }
                            int ia = tri[3 * lo], ib = tri[3 * lo + 1], ic = tri[3 * lo + 2];
                            float u = r.Next(), w = r.Next(); if (u + w > 1f) { u = 1f - u; w = 1f - w; }
                            p[s] = v[ia] + (v[ib] - v[ia]) * u + (v[ic] - v[ia]) * w;
                            var fn = Vector3.Cross(v[ib] - v[ia], v[ic] - v[ia]);
                            var sn = hasN ? nn[ia] * (1f - u - w) + nn[ib] * u + nn[ic] * w : fn;
                            n[s] = sn.sqrMagnitude > 1e-10f ? sn.normalized : (fn.sqrMagnitude > 1e-12f ? fn.normalized : Vector3.up);
                        }
                    }
                }
            }
            catch { p = null; n = null; }
            meshPts[m] = p; meshNrm[m] = n;
            return p != null;
        }
    }
}

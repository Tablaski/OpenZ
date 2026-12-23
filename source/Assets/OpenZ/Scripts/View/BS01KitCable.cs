using UnityEngine;

namespace OpenZ
{
    /// <summary>
    /// A flexible part of a BS-01 type kit that spans two bones or reaches the weapon (bs01_types DESIGN.md section 4):
    /// the psycho's brass feed belt (drum -> right pad, pad -> MG receiver) and the pyro's fuel hose (right tank -> hip clip
    /// -> flamer). Every LateUpdate, after WeaponHold (order 80) has placed the gun, a Catmull-Rom tube is rebuilt through the
    /// socket transforms with a sag on each span. Belt: alternating brass rounds and dark links; hose: rubber with brass
    /// ferrules. UVs point at the flat cells of the shared kit atlas, so it uses the kit material (M_BS01_Kit). Hidden while
    /// Suspended (seated, ragdoll: set by BS01TypeKit), when an end is missing or inactive, or when a span is over maxSpan.
    /// </summary>
    [DefaultExecutionOrder(90), RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public class BS01KitCable : MonoBehaviour
    {
        public enum Style { Belt, Hose }
        public Style style = Style.Belt;
        public Transform[] points;
        public float radius = 0.026f, sag = 0.1f, maxSpan = 1.2f;
        [Range(4, 16)] public int segmentsPerSpan = 10;
        [Range(4, 8)] public int sides = 6;
        [System.NonSerialized] public bool Suspended;

                                                                                                                  
        static readonly Vector2 UvBrass = new Vector2(0.6875f, 0.8125f), UvLink = new Vector2(0.9375f, 0.8125f),
                                UvRubber = new Vector2(0.4375f, 0.6875f), UvFerrule = new Vector2(0.8125f, 0.8125f);

        MeshFilter mf; MeshRenderer mr; Mesh mesh;
        Vector3[] verts, norms; Vector2[] uvs; Color32[] cols; int[] tris;
        Vector3[] path = new Vector3[0];

        void OnEnable()
        {
            mf = GetComponent<MeshFilter>(); mr = GetComponent<MeshRenderer>();
            mesh = new Mesh { name = "BS01KitCable" };                 // never shared: a cloned unit gets its own
            mesh.MarkDynamic();
            cachedMesh = null;
            ozBuilt = false;
            mf.sharedMesh = mesh;
        }

        void OnDisable()
        {
            if (mesh) { if (Application.isPlaying) Destroy(mesh); else DestroyImmediate(mesh); }
            mesh = null;
        }

                                                                                                                                   
        public static bool OzFast = true;
                                                                        
        public static long OzSkipped;
        UnitView ozView; bool ozLooked, ozBuilt; Vector3[] ozCtrl, ozFrameN, ozFrameB;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void OzBoot()
        {
            OzFast = CacheGeometry = true; OzSkipped = 0;
            if (!OzRelease.IsRelease)
            {
                try
                {
                    var a = System.Environment.GetCommandLineArgs();
                    for (int i = 0; i < a.Length; i++)
                    {
                        if (string.Equals(a[i], "-ozuncachedcables", System.StringComparison.OrdinalIgnoreCase)) CacheGeometry = false;
                        if (string.Equals(a[i], "-ozperfold", System.StringComparison.OrdinalIgnoreCase)) OzFast = false;
                        if (string.Equals(a[i], "-ozcable", System.StringComparison.OrdinalIgnoreCase) && i + 1 < a.Length) OzFast = a[i + 1].Trim() != "0";
                    }
                }
                catch { }
            }
            Debug.Log("[OpenZ Perf] belt and hose " + (OzFast ? "on (not rebuilt while the robot is unseen, work arrays kept)" : "OFF (as 1.5)"));
        }

        // A ring belongs to one moving path point. Duplicate end vertices retain
        // their per-segment UV and sleeve radius, including the two seam sides.
        Mesh cachedMesh;
        int cachedN, cachedSides;
        Style cachedStyle;
        Vector2[] circle;
        bool[] raised;
        public static bool CacheGeometry = true;

        void PrepareTopology(int segments)
        {
            if (circle == null || circle.Length != sides)
            {
                circle = new Vector2[sides];
                for (int j = 0; j < sides; j++)
                {
                    float angle = j * Mathf.PI * 2 / sides;
                    circle[j] = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                }
            }
            if (raised == null || raised.Length != segments) raised = new bool[segments];
            int ti = 0;
            for (int k = 0; k < segments; k++)
            {
                float f = (k + 0.5f) / segments;
                bool sleeve = style != Style.Belt && (Mathf.Abs(f - 0.12f) < 0.03f || Mathf.Abs(f - 0.88f) < 0.03f || Mathf.Abs(f - 0.5f) < 0.02f);
                raised[k] = sleeve;
                var uv = style == Style.Belt ? ((k & 1) == 0 ? UvBrass : UvLink) : (sleeve ? UvFerrule : UvRubber);
                int start = k * sides * 2;
                for (int j = 0; j < sides; j++)
                {
                    int a = start + j, b = start + (j + 1) % sides;
                    uvs[a] = uvs[a + sides] = uv;
                    tris[ti++] = a; tris[ti++] = b; tris[ti++] = a + sides;
                    tris[ti++] = b; tris[ti++] = b + sides; tris[ti++] = a + sides;
                }
            }
        }

        void UpdateRings(int segments, Matrix4x4 inv, Vector3[] normals, Vector3[] binormals, float r)
        {
            bool changed = cachedMesh != mesh || cachedN != segments || cachedSides != sides || cachedStyle != style || mesh.vertexCount != verts.Length;
            if (changed) PrepareTopology(segments);
            for (int k = 0; k <= segments; k++)
            {
                int next = k * sides * 2, prior = next - sides;
                float r0 = k > 0 && raised[k - 1] ? r * 1.3f : r;
                float r1 = k < segments && raised[k] ? r * 1.3f : r;
                for (int j = 0; j < sides; j++)
                {
                    Vector3 direction = normals[k] * circle[j].x + binormals[k] * circle[j].y;
                    Vector3 normal = inv.MultiplyVector(direction).normalized;
                    if (k > 0)
                    {
                        verts[prior + j] = inv.MultiplyPoint3x4(path[k] + direction * r0);
                        norms[prior + j] = normal;
                    }
                    if (k < segments)
                    {
                        verts[next + j] = k > 0 && r0 == r1 ? verts[prior + j] : inv.MultiplyPoint3x4(path[k] + direction * r1);
                        norms[next + j] = normal;
                    }
                }
            }
            mesh.vertices = verts; mesh.normals = norms;
            if (changed)
            {
                mesh.uv = uvs; mesh.colors32 = cols;
                mesh.SetTriangles(tris, 0, false);
                cachedMesh = mesh; cachedN = segments; cachedSides = sides; cachedStyle = style;
            }
            mesh.RecalculateBounds();
        }

        void LateUpdate()
        {

            if (OzFast && ozBuilt)
            {   // 1.6 kit perf16_cable: nobody can see this robot (View/OzFarUnits.cs Unseen): its belt / hose keeps the mesh it has
                if (!ozLooked) { ozLooked = true; ozView = GetComponentInParent<UnitView>(); }
                if (OzFarUnits.Unseen(ozView)) { OzSkipped++; return; }
            }
            Rebuild(); ozBuilt = true;
        }

        public void Rebuild()
        {
            if (!mesh || !mr) return;
            bool ok = !Suspended && points != null && points.Length >= 2;
            float s = transform.lossyScale.y;
            if (ok)
                for (int i = 0; i < points.Length; i++)
                {
                    if (!points[i] || !points[i].gameObject.activeInHierarchy) { ok = false; break; }
                    if (i > 0 && (points[i].position - points[i - 1].position).magnitude > maxSpan * Mathf.Max(0.5f, s)) { ok = false; break; }
                }
            mr.forceRenderingOff = !ok;
            if (!ok) return;

            // control points: every span gets a sagging midpoint (gravity in world space)
            int nCtrl = points.Length * 2 - 1;
            Vector3[] ctrl;
            if (OzFast) { if (ozCtrl == null || ozCtrl.Length != nCtrl) ozCtrl = new Vector3[nCtrl]; ctrl = ozCtrl; }   // 1.6 kit perf16_cable: every entry is written below
            else ctrl = new Vector3[nCtrl];
            for (int i = 0; i < points.Length; i++)
            {
                ctrl[i * 2] = points[i].position;
                if (i + 1 < points.Length)
                {
                    var a = points[i].position; var b = points[i + 1].position;
                    ctrl[i * 2 + 1] = (a + b) * 0.5f + Vector3.down * sag * s * Mathf.Clamp01((b - a).magnitude / (0.6f * s));
                }
            }
            int nSeg = (nCtrl - 1) * segmentsPerSpan / 2;
            nSeg = Mathf.Max(nSeg, 4);
            if (path.Length != nSeg + 1) path = new Vector3[nSeg + 1];
            for (int k = 0; k <= nSeg; k++)
            {
                float u = (float)k / nSeg * (nCtrl - 1);
                int i = Mathf.Min(Mathf.FloorToInt(u), nCtrl - 2); float t = u - i;
                var p0 = ctrl[Mathf.Max(i - 1, 0)]; var p1 = ctrl[i]; var p2 = ctrl[i + 1]; var p3 = ctrl[Mathf.Min(i + 2, nCtrl - 1)];
                path[k] = 0.5f * ((2 * p1) + (-p0 + p2) * t + (2 * p0 - 5 * p1 + 4 * p2 - p3) * t * t + (-p0 + 3 * p1 - 3 * p2 + p3) * t * t * t);
            }

            // each segment owns its two rings, so a segment's UV never blends into another atlas cell
            int vPerSeg = sides * 2, nv = nSeg * vPerSeg, nt = nSeg * sides * 6;
            if (verts == null || verts.Length != nv)
            {
                verts = new Vector3[nv]; norms = new Vector3[nv]; uvs = new Vector2[nv]; cols = new Color32[nv]; tris = new int[nt];
                for (int i = 0; i < nv; i++) cols[i] = new Color32(255, 255, 255, 0);
                mesh.Clear();
            }
            var inv = transform.worldToLocalMatrix;
            Vector3 tPrev = (path[1] - path[0]).normalized;
            Vector3 n0 = Vector3.Cross(tPrev, Vector3.up); if (n0.sqrMagnitude < 1e-6f) n0 = Vector3.Cross(tPrev, Vector3.right); n0.Normalize();
            Vector3[] frameN, frameB;
            if (OzFast) { if (ozFrameN == null || ozFrameN.Length != nSeg + 1) { ozFrameN = new Vector3[nSeg + 1]; ozFrameB = new Vector3[nSeg + 1]; } frameN = ozFrameN; frameB = ozFrameB; }   // 1.6 kit perf16_cable: every entry is written below
            else { frameN = new Vector3[nSeg + 1]; frameB = new Vector3[nSeg + 1]; }
            for (int k = 0; k <= nSeg; k++)
            {   // parallel transport: no twisting when the belt swings
                var tk = (path[Mathf.Min(k + 1, nSeg)] - path[Mathf.Max(k - 1, 0)]).normalized;
                n0 = Vector3.ProjectOnPlane(n0, tk); if (n0.sqrMagnitude < 1e-8f) n0 = Vector3.Cross(tk, Vector3.up); n0.Normalize();
                frameN[k] = n0; frameB[k] = Vector3.Cross(tk, n0);
            }
            float r = radius * s;
            if (CacheGeometry && OzFast)
            {
                UpdateRings(nSeg, inv, frameN, frameB, r);
                return;
            }
            cachedMesh = null;
            int vi = 0, ti = 0;
            for (int k = 0; k < nSeg; k++)
            {
                Vector2 uv; float rr = r;
                if (style == Style.Belt) uv = (k & 1) == 0 ? UvBrass : UvLink;
                else
                {
                    float f = (k + 0.5f) / nSeg;
                    bool ferrule = Mathf.Abs(f - 0.12f) < 0.03f || Mathf.Abs(f - 0.88f) < 0.03f || Mathf.Abs(f - 0.5f) < 0.02f;
                    uv = ferrule ? UvFerrule : UvRubber; rr = ferrule ? r * 1.3f : r;
                }
                int baseV = vi;
                for (int e = 0; e < 2; e++)
                {
                    int kk = k + e;
                    for (int j = 0; j < sides; j++)
                    {
                        float a = j * Mathf.PI * 2 / sides;
                        var dir = frameN[kk] * Mathf.Cos(a) + frameB[kk] * Mathf.Sin(a);
                        verts[vi] = inv.MultiplyPoint3x4(path[kk] + dir * rr);
                        norms[vi] = inv.MultiplyVector(dir).normalized;
                        uvs[vi] = uv;
                        vi++;
                    }
                }
                for (int j = 0; j < sides; j++)
                {
                    int j1 = (j + 1) % sides;
                    int a0 = baseV + j, a1 = baseV + j1, b0 = baseV + sides + j, b1 = baseV + sides + j1;
                    tris[ti++] = a0; tris[ti++] = a1; tris[ti++] = b0;          // clockwise seen from outside (Unity front face)
                    tris[ti++] = a1; tris[ti++] = b1; tris[ti++] = b0;
                }
            }
            mesh.vertices = verts; mesh.normals = norms; mesh.uv = uvs; mesh.colors32 = cols;
            mesh.SetTriangles(tris, 0, false);
            mesh.RecalculateBounds();
        }
    }
}

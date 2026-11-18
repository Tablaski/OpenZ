// OpenZ (GPL-3.0) - version 1.6, level 10 "The Wall", kit l10_polish_life (28 Nov 2026), point C:
// MEASURED off Unity on the saved meshes (kit tools\measure_walls*.py, rock_normals.py, cure_sim.py; after menus 6, 6c, 6d, 6e, 11b, 13):
//  1 ROCK: menu 6e (OpenZSetup.L10U2e.cs L10U2eNormals, 75 deg smoothing welded by position) tilts the corner normals of steep rim faces
//    towards the flat top: 2,866 steep rock triangles have a corner normal with y > 0.55 and 1,586 NEAR-VERTICAL faces (|n.y| < 0.2) have a
//    corner with y > 0.4. TeamLit's level 10 snow cover (OzSnowCover.hlsl: k = normal.y + noise +-0.275, white from k 0.49) then paints
//    white wedges / whole triangles on the wall sides, along the triangle edges = light triangles on a grey wall.
//  2 SNOW SHELLS of the side walls (OUT3_Snow_*, CLF3_Snow_*; 14,039 triangles after menu 13): 100 wound down (menu 13 kept |n.y| either
//    way; Cull Back -> holes / dark slivers), 32 in loose bits of <= 4 triangles, 119 hang beside a rock face (>= 3 of 7 sample points
//    not resting on anything and the rock top within 1.2 m >= 0.4 m higher), and the cut border floats: border vertices hover p50 0.56 m
//    over the surface under them (3,399 at 0.15-1.2 m, 1,593 more over a drop): thin white plates with open edges in the air.
// This menu (re-runnable, always from the recorded sources):
//  RockNormalCapOn  each corner of a steep rock face (|face n.y| < 0.5) whose world normal y is above face n.y + CapAbove (0.05) is turned
//                   towards the face normal until y = face n.y + 0.05 (that corner gets its own vertex); positions, UVs, colours unchanged.
//                   The rock material has _FlatShade 1, so its LIGHT uses the facet normal anyway (TeamLit 768-772): the vertex normal
//                   only drives the snow cover (TeamLit 751) - no shading seam can come from the cap.
//  SnowDropOn       drops the down-wound, loose (<= 4 triangles) and beside-the-rock triangles of the side-wall snow shells.
//  SnowDrapeOn      (DrapeSafeOn, skeptic 28 Nov) lowers a border vertex that rests 0.15-0.6 m over the surface under it onto it (+ 3 cm),
//                   and by 0.5 m (a bent cornice lip) one that hangs in the air and stays in the air; normals re-welded by position (60 deg).
// Output: new mesh assets in Assets/OpenZ/Models/Environment/L10/Clip/Rim (rock *_rim, snow *_rim_tops), reused in place on a re-run (same
// GUID). Names chosen so menu 6e (only *_u2b), 11b (only *_u2b) and 13 (skips *_tops) never touch them. Menu 2 (and 4) place the rim again
// from the models and bring the old faults back: after either, run 13 and then this menu 14 again. NEVER run menu 6 or 6c ALONE after 13 /
// 14 (skeptic 28 Nov): L10U2bBend (OpenZSetup.L10U2b.cs 113-137) takes any mesh whose name does not end in "_u2b" (the *_tops and *_rim
// ones) as a model source, bends it a SECOND time and records it as the source. To redo a bend: menu 2 (or 4, 6, 6c, 6d), then 13, then 14.
// RimCleanOn = false: the menu changes nothing (today's meshes). Menu 14b puts back the meshes of before menu 14 (rim_sources.txt).
// shards are the ROCK meshes' own triangles. TeamLit's snow-on-objects cover whitens every face whose normal.y + noise is over 0.55, so every
// SLOPED facet of the low-poly crag (face n.y 0.5..0.9: 30..60 deg slopes, 4,400 m2 on the twelve rim meshes) is a pure white plane with
// straight triangle edges in the middle of a wall, and every small flat LEDGE triangle half way up a face is a white notch. The first cap
// only touched faces steeper than n.y 0.5, so the shards stayed. The snow shells add a few more planes that hang over rock faces.
//  RockTopsOnlyOn   every rock triangle gets a snow normal of its own: a TOP triangle (face n.y >= TopY 0.8, no rock above it, and its
//                   patch of joined up-facing triangles is big (>= 15 m2) or lies at the local crest: highest rock within 3 m not more
//                   than 1.2 m above it) gets world up = white; every other triangle gets its face normal turned down to y 0.05 = bare rock
//                   (no cover, no drip band). Result: grey rock faces, white only on the tops, the border = the crest's own edge.
//                   Positions, UVs, colours, tangents unchanged; the light uses the facet normal (_FlatShade 1). Replaces the cap when on.
//  SnowTopsOnlyOn   after the drop / drape, a side-wall snow shell triangle stays only if all 7 of its sample points rest within 2 m over
//                   a TOP rock triangle or have no rim rock under them at all (the shell over the outer ground): no shell over a rock face.
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace OpenZ.EditorTools
{
    public static class OzL10RimMeshes
    {
        public static bool RimCleanOn = true, RockNormalCapOn = true, SnowDropOn = true, SnowDrapeOn = true;
        /// <summary>look cure 30 Nov: see the file head. False = menu 14 as it was on 29 Nov (the cap only).</summary>
        public static bool RockTopsOnlyOn = true, SnowTopsOnlyOn = true;
        public static float TopY = 0.8f, TopBigArea = 15f, TopCrestR = 3f, TopCrestRise = 1.2f, TopRockY = 0.05f, ShellRest = 2f;
        public static int ShellPoints = 7;
        /// <summary>
        /// meshes (scratch topsim.py, numbers in batch_1_6\FIX3_NOTES.md): about 1,200 of 4,500 top triangles (about 12 % of the white area).</summary>
        public static bool TopTrimOn = true;
        /// <summary>
        /// hidden at a time, batch_1_6\proof5_runs\_sheet_r05: the white polygons left on the crags are the rock's OWN top triangles).
        /// One snow normal per triangle draws the snow line exactly along the triangle edges: white polygons with razor edges on a
        /// low-poly crag. With this on, a corner that a TOP triangle and a bare triangle share gets a normal NEAR the snow cover's
        /// threshold (0.55) on both sides (TopSoftTopY on the top's side, TopSoftRockY on the bare side), so the cover's own 3 m noise
        /// (+-0.275) draws the line: it eats a little into the top and flecks the upper part of the face, and no longer follows the
        /// the line off the triangle edges, so the tops keep their straight outlines either way: OFF (the meshes stay exactly the
        /// </summary>
        public static bool TopSoftEdgeOn = false;
        public static float TopSoftTopY = 0.62f, TopSoftRockY = 0.45f;
        /// <summary>
        /// The rock's own top triangles). One snow normal per triangle makes the snow cover's line run
        /// exactly along the mesh edges. With this on the snow normal's y is ONE VALUE PER PLACE, the same for every triangle that
        /// meets there: the share (by area) of TOP triangles among the triangles round the place, eased, between TopRockY (bare) and 1
        /// (snow). So the value runs smoothly across every edge, falls from 1 inside a top to about a half on its border and to bare
        /// one triangle further, and the cover's own 3 m noise (+-0.275 round the 0.55 threshold) draws a lumpy, rounded line somewhere
        /// in between, never on a mesh edge. A top that stands alone (no place of it has a share of TopBlendAlone or more: a single
        /// facet or a thin strip inside rock) is turned to bare rock first. The light is untouched (_FlatShade uses the facet normal).
        /// </summary>
        public static bool TopBlendOn = true;
        public static float TopBlendAlone = 0.8f, TopBlendGain = 1.0f;
        static int BlendAlone;
        public static float TopSmallArea = 3f, TopEdgeY = 0.9f, TopSliverM = 0.35f;
        static int TrimTurned;
        /// <summary>Skeptic 28 Nov (VERIFY.md): the drape moves only a border vertex that RESTS (0.15-0.6 m over the surface under it: down
        /// onto it) and lips 0.5 m only a vertex that hangs in the AIR and is still in the air after the drop; a vertex inside the rock or
        /// beside a rock face is left where it is. Measured off Unity: the first rule (every vertex 0.15-1.2 m down to the surface, every
        /// vertex over 1.2 m down 0.5 m) made 484 new steep (> 60 deg) white triangles and 39 triangles beside a rock face; this one 220 / 16.
        /// False = the first rule.</summary>
        public static bool DrapeSafeOn = true;
        /// <summary>Fixer A 28 Nov (critic point 4b): after the drape, a moved triangle that became steeper than 60 deg or beside a rock face is
        /// put back to its pre-drape vertices (DrapeRollback), so the drape adds 0 / 0 by construction. False = the drape as the skeptic left it.</summary>
        public static bool DrapeRollbackOn = true;
        const string Dir = "Assets/OpenZ/Models/Environment/L10/Clip/Rim";
        const string Record = Dir + "/rim_sources.txt";
        const string RockMat = "M_CliffV3_Rock_L10", SnowMat = "M_CliffV3_Snow_L10";
        static readonly string[] GroundMats = { "M_L10_SnowOuter", "M_L10_SnowBed", "M_L10_SnowFloor" };
        // CapAbove 0.05 (skeptic 28 Nov, was 0.2): with the real edge-noise texture the snow cover left 851 m2 white on the 0.2-0.5 steep
        // faces at 0.2 (662 triangles at least half white), 267 m2 / 137 at 0.05; near-vertical faces 0 either way; tops unchanged
        const float Cell = 2f, SteepY = 0.5f, CapAbove = 0.05f, RestGap = 0.6f, NearR = 1.2f, SideRise = 0.4f;
        const float DrapeMin = 0.15f, DrapeMax = 1.2f, DrapeLift = 0.03f, LipDrop = 0.5f;

        [MenuItem("OpenZ/L10 The Wall/14 Rim clean: rock normals + snow shells (kit l10_polish_life)")]
        public static void Menu() => Debug.Log("[OpenZ] L10 rim clean (kit l10_polish_life): " + Run());

        [MenuItem("OpenZ/L10 The Wall/14b Rim clean: put back the meshes of before menu 14 (kit l10_polish_life)")]
        public static void RevertMenu() => Debug.Log("[OpenZ] L10 rim clean revert (kit l10_polish_life): " + Revert());

        static string GoPath(Transform t) { var s = t.name; while (t.parent) { t = t.parent; s = t.name + "/" + s; } return s; }
        static string MatName(Renderer r) => r && r.sharedMaterial ? r.sharedMaterial.name : "";
        static bool SideWallSnow(string n) => n.StartsWith("OUT3_Snow_") || n.StartsWith("CLF3_Snow_");

        static Dictionary<string, string[]> ReadRecord()
        {
            var rec = new Dictionary<string, string[]>();
            if (File.Exists(Record)) foreach (var l in File.ReadAllLines(Record)) { var a = l.Split('|'); if (a.Length == 3) rec[a[0]] = a; }
            return rec;
        }

        static Mesh LoadMesh(string path, string name) => AssetDatabase.LoadAllAssetsAtPath(path).OfType<Mesh>().FirstOrDefault(m => m.name == name);

        /// <summary>The mesh this menu starts from: the recorded source when the renderer already shows a menu-14 mesh, else the current one.</summary>
        static Mesh SourceOf(MeshFilter mf, Dictionary<string, string[]> rec)
        {
            var cur = mf.sharedMesh; if (!cur) return null;
            string p = GoPath(mf.transform);
            if (cur.name.EndsWith("_rim") || cur.name.EndsWith("_rim_tops"))
                return rec.TryGetValue(p, out var a) ? LoadMesh(a[1], a[2]) : null;
            string ap = AssetDatabase.GetAssetPath(cur);
            if (string.IsNullOrEmpty(ap)) return null;
            rec[p] = new[] { p, ap, cur.name };
            return cur;
        }

        // ---- world triangles in a 2 m x/z grid (vertical-line hits)
        sealed class Tris
        {
            public readonly List<Vector3> A = new List<Vector3>(), B = new List<Vector3>(), C = new List<Vector3>();
            public readonly List<float> Ny = new List<float>();
            readonly Dictionary<long, List<int>> grid = new Dictionary<long, List<int>>();
            static long Key(int x, int z) => ((long)x << 32) ^ (uint)z;
            public void Add(MeshFilter mf, Mesh m)
            {
                var M = mf.transform.localToWorldMatrix; bool neg = M.determinant < 0f; var v = m.vertices;
                for (int s = 0; s < m.subMeshCount; s++)
                {
                    var t = m.GetTriangles(s);
                    for (int i = 0; i < t.Length; i += 3)
                    {
                        Vector3 a = M.MultiplyPoint3x4(v[t[i]]), b = M.MultiplyPoint3x4(v[t[i + 1]]), c = M.MultiplyPoint3x4(v[t[i + 2]]);
                        var n = Vector3.Cross(b - a, c - a); if (n.sqrMagnitude < 1e-12f) continue; n = n.normalized; if (neg) n = -n;
                        int id = A.Count; A.Add(a); B.Add(b); C.Add(c); Ny.Add(n.y);
                        int x0 = Mathf.FloorToInt(Mathf.Min(a.x, Mathf.Min(b.x, c.x)) / Cell), x1 = Mathf.FloorToInt(Mathf.Max(a.x, Mathf.Max(b.x, c.x)) / Cell);
                        int z0 = Mathf.FloorToInt(Mathf.Min(a.z, Mathf.Min(b.z, c.z)) / Cell), z1 = Mathf.FloorToInt(Mathf.Max(a.z, Mathf.Max(b.z, c.z)) / Cell);
                        if (x1 - x0 > 40 || z1 - z0 > 40) continue;
                        for (int x = x0; x <= x1; x++) for (int z = z0; z <= z1; z++)
                            { long k = Key(x, z); if (!grid.TryGetValue(k, out var l)) grid[k] = l = new List<int>(); l.Add(id); }
                    }
                }
            }
            /// <summary>Heights (and face n.y) of every triangle crossed by the vertical line at x, z.</summary>
            public void Hits(float x, float z, List<Vector2> outHits)
            {
                outHits.Clear();
                if (!grid.TryGetValue(Key(Mathf.FloorToInt(x / Cell), Mathf.FloorToInt(z / Cell)), out var l)) return;
                foreach (int i in l)
                {
                    Vector3 a = A[i], b = B[i], c = C[i];
                    float v0x = c.x - a.x, v0z = c.z - a.z, v1x = b.x - a.x, v1z = b.z - a.z, v2x = x - a.x, v2z = z - a.z;
                    float den = v0x * v1z - v1x * v0z; if (Mathf.Abs(den) < 1e-10f) continue;
                    float u = (v2x * v1z - v1x * v2z) / den, w = (v0x * v2z - v2x * v0z) / den;
                    if (u < -1e-6f || w < -1e-6f || u + w > 1f + 1e-6f) continue;
                    outHits.Add(new Vector2(a.y + u * (c.y - a.y) + w * (b.y - a.y), Ny[i]));
                }
            }
        }

        // rock vertices (world) in the same grid, for "the rock top within 1.2 m"
        static readonly Dictionary<long, List<Vector3>> rockPts = new Dictionary<long, List<Vector3>>();
        static long PKey(int x, int z) => ((long)x << 32) ^ (uint)z;
        static float RockTopNear(Vector3 p)
        {
            float best = float.NegativeInfinity; int cx = Mathf.FloorToInt(p.x / Cell), cz = Mathf.FloorToInt(p.z / Cell);
            for (int dx = -1; dx <= 1; dx++) for (int dz = -1; dz <= 1; dz++)
                if (rockPts.TryGetValue(PKey(cx + dx, cz + dz), out var l))
                    foreach (var q in l) { float ex = q.x - p.x, ez = q.z - p.z; if (ex * ex + ez * ez <= NearR * NearR && q.y > best) best = q.y; }
            return best;
        }

        static bool InMap(float x, float z) => x >= 0f && x <= 180f && z >= -220f && z <= 0f;   // the run-time map ground: plane y = 0

        /// <summary>0 inside the rock, 1 resting on a surface, 2 beside a rock face (side), 3 in the air (overhang).</summary>
        static int Classify(Vector3 p, Tris rock, Tris ground, List<Vector2> h)
        {
            rock.Hits(p.x, p.z, h);
            float upY = float.PositiveInfinity, upN = 0f, below = float.NegativeInfinity;
            foreach (var q in h) { if (q.x > p.y + 0.02f) { if (q.x < upY) { upY = q.x; upN = q.y; } } else below = Mathf.Max(below, q.x); }
            if (!float.IsPositiveInfinity(upY) && upN > 0f) return 0;
            ground.Hits(p.x, p.z, h); foreach (var q in h) if (q.x <= p.y + 0.02f) below = Mathf.Max(below, q.x);
            if (InMap(p.x, p.z) && p.y >= -0.02f) below = Mathf.Max(below, 0f);
            if (p.y - below <= RestGap) return 1;
            return RockTopNear(p) >= p.y + SideRise ? 2 : 3;
        }

        static float SurfaceBelow(Vector3 p, Tris rock, Tris ground, List<Vector2> h)
        {
            float below = float.NegativeInfinity;
            rock.Hits(p.x, p.z, h); foreach (var q in h) if (q.x <= p.y + 0.02f) below = Mathf.Max(below, q.x);
            ground.Hits(p.x, p.z, h); foreach (var q in h) if (q.x <= p.y + 0.02f) below = Mathf.Max(below, q.x);
            if (InMap(p.x, p.z) && p.y >= -0.02f) below = Mathf.Max(below, 0f);
            return below;
        }

        static Vector3Int Q(Vector3 p) => new Vector3Int(Mathf.RoundToInt(p.x * 1000f), Mathf.RoundToInt(p.y * 1000f), Mathf.RoundToInt(p.z * 1000f));

        static void SaveAs(Mesh made, string name, MeshFilter mf)
        {
            Directory.CreateDirectory(Dir);
            string path = $"{Dir}/{name}.asset"; made.name = name;
            var old = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (old) { EditorUtility.CopySerialized(made, old); old.name = name; EditorUtility.SetDirty(old); Object.DestroyImmediate(made); made = old; }
            else AssetDatabase.CreateAsset(made, path);
            mf.sharedMesh = made;
            var mc = mf.GetComponent<MeshCollider>(); if (mc) { mc.sharedMesh = null; mc.sharedMesh = made; }
        }

        // ---- 30 Nov: every rim rock triangle (world), with its TOP flag; the live ones in the 2 m grid
        sealed class RockSet
        {
            public readonly List<Vector3> A = new List<Vector3>(), B = new List<Vector3>(), C = new List<Vector3>(), Fn = new List<Vector3>();
            public readonly List<float> Ar = new List<float>(); public readonly List<bool> Top = new List<bool>();
            readonly Dictionary<long, List<int>> grid = new Dictionary<long, List<int>>();
            readonly Dictionary<long, List<Vector3>> pts = new Dictionary<long, List<Vector3>>();
            static long Key(int x, int z) => ((long)x << 32) ^ (uint)z;
            /// <summary>Adds every triangle of the mesh (degenerate ones too, so triangle k of the mesh is first + k); returns first.</summary>
            public int Add(Transform tr, Mesh m, bool inGrid)
            {
                var M = tr.localToWorldMatrix; bool neg = M.determinant < 0f; var v = m.vertices; int first = A.Count;
                if (inGrid) foreach (var q in v) { var p = M.MultiplyPoint3x4(q); long k = Key(Mathf.FloorToInt(p.x / Cell), Mathf.FloorToInt(p.z / Cell)); if (!pts.TryGetValue(k, out var l)) pts[k] = l = new List<Vector3>(); l.Add(p); }
                for (int s = 0; s < m.subMeshCount; s++)
                {
                    var t = m.GetTriangles(s);
                    for (int i = 0; i < t.Length; i += 3)
                    {
                        Vector3 a = M.MultiplyPoint3x4(v[t[i]]), b = M.MultiplyPoint3x4(v[t[i + 1]]), c = M.MultiplyPoint3x4(v[t[i + 2]]);
                        var f = Vector3.Cross(b - a, c - a); float ar = f.magnitude * 0.5f; f = ar > 1e-9f ? f.normalized : Vector3.forward; if (neg) f = -f;
                        int id = A.Count; A.Add(a); B.Add(b); C.Add(c); Fn.Add(f); Ar.Add(ar); Top.Add(false);
                        if (!inGrid) continue;
                        int x0 = Mathf.FloorToInt(Mathf.Min(a.x, Mathf.Min(b.x, c.x)) / Cell), x1 = Mathf.FloorToInt(Mathf.Max(a.x, Mathf.Max(b.x, c.x)) / Cell);
                        int z0 = Mathf.FloorToInt(Mathf.Min(a.z, Mathf.Min(b.z, c.z)) / Cell), z1 = Mathf.FloorToInt(Mathf.Max(a.z, Mathf.Max(b.z, c.z)) / Cell);
                        if (x1 - x0 > 40 || z1 - z0 > 40) continue;
                        for (int x = x0; x <= x1; x++) for (int z = z0; z <= z1; z++) { long k = Key(x, z); if (!grid.TryGetValue(k, out var l)) grid[k] = l = new List<int>(); l.Add(id); }
                    }
                }
                return first;
            }
            /// <summary>The triangle the vertical line at x, z crosses: the lowest one above y (above) or the highest one at or under y; -1 = none. hy = its height there.</summary>
            public int Hit(float x, float z, float y, bool above, out float hy)
            {
                int best = -1; hy = above ? float.PositiveInfinity : float.NegativeInfinity;
                if (!grid.TryGetValue(Key(Mathf.FloorToInt(x / Cell), Mathf.FloorToInt(z / Cell)), out var l)) return -1;
                foreach (int i in l)
                {
                    Vector3 a = A[i], b = B[i], c = C[i];
                    float v0x = c.x - a.x, v0z = c.z - a.z, v1x = b.x - a.x, v1z = b.z - a.z, v2x = x - a.x, v2z = z - a.z;
                    float den = v0x * v1z - v1x * v0z; if (Mathf.Abs(den) < 1e-10f) continue;
                    float u = (v2x * v1z - v1x * v2z) / den, w = (v0x * v2z - v2x * v0z) / den;
                    if (u < -1e-5f || w < -1e-5f || u + w > 1f + 1e-5f) continue;
                    float h = a.y + u * (c.y - a.y) + w * (b.y - a.y);
                    if (above ? (h > y && h < hy) : (h <= y && h > hy)) { hy = h; best = i; }
                }
                return best;
            }
            /// <summary>The highest rock vertex within r (x/z) of p.</summary>
            public float CrestNear(Vector3 p, float r)
            {
                float best = float.NegativeInfinity; int cx = Mathf.FloorToInt(p.x / Cell), cz = Mathf.FloorToInt(p.z / Cell), rr = Mathf.CeilToInt(r / Cell);
                for (int dx = -rr; dx <= rr; dx++) for (int dz = -rr; dz <= rr; dz++)
                    if (pts.TryGetValue(Key(cx + dx, cz + dz), out var l))
                        foreach (var q in l) { float ex = q.x - p.x, ez = q.z - p.z; if (ex * ex + ez * ez <= r * r && q.y > best) best = q.y; }
                return best;
            }
        }

        /// <summary>Marks the TOP triangles of one rock mesh (file head: RockTopsOnlyOn). first = the mesh's first triangle in the set.</summary>
        static void MarkTops(RockSet R, Transform tr, Mesh src, int first, ref int nTop, ref int nLedge, ref float aTop, ref float aLedge)
        {
            var M = tr.localToWorldMatrix; var v = src.vertices;
            var ids = new Dictionary<Vector3Int, int>(); var id = new int[v.Length];
            for (int i = 0; i < v.Length; i++) { var k = Q(M.MultiplyPoint3x4(v[i])); if (!ids.TryGetValue(k, out int x)) ids[k] = x = ids.Count; id[i] = x; }
            var tris = new List<int>(); for (int s = 0; s < src.subMeshCount; s++) tris.AddRange(src.GetTriangles(s));
            int T = tris.Count / 3; var par = Enumerable.Range(0, T).ToArray();
            int F(int x) { while (par[x] != x) { par[x] = par[par[x]]; x = par[x]; } return x; }
            var edge = new Dictionary<long, int>();
            for (int k = 0; k < T; k++)
            {
                if (R.Fn[first + k].y < TopY) continue;
                for (int e = 0; e < 3; e++)
                {
                    int p = id[tris[k * 3 + e]], q = id[tris[k * 3 + (e + 1) % 3]]; long ek = p < q ? ((long)p << 32) | (uint)q : ((long)q << 32) | (uint)p;
                    if (edge.TryGetValue(ek, out int o)) { int ra = F(o), rb = F(k); if (ra != rb) par[ra] = rb; } else edge[ek] = k;
                }
            }
            var cov = new bool[T]; var area = new Dictionary<int, float>(); var crestArea = new Dictionary<int, float>();
            for (int k = 0; k < T; k++)
            {
                int g = first + k; if (R.Fn[g].y < TopY) continue;
                var cen = (R.A[g] + R.B[g] + R.C[g]) / 3f;
                int up = R.Hit(cen.x, cen.z, cen.y + 0.05f, true, out _); cov[k] = up >= 0 && up != g;
                bool crest = R.CrestNear(cen, TopCrestR) - cen.y <= TopCrestRise;
                int r0 = F(k); area.TryGetValue(r0, out float s0); area[r0] = s0 + R.Ar[g];
                if (crest && !cov[k]) { crestArea.TryGetValue(r0, out float s1); crestArea[r0] = s1 + R.Ar[g]; }
            }
            for (int k = 0; k < T; k++)
            {
                int g = first + k; if (R.Fn[g].y < TopY) continue;
                int r0 = F(k); crestArea.TryGetValue(r0, out float ca);
                bool top = !cov[k] && (area[r0] >= TopBigArea || ca >= 0.5f * area[r0]);
                R.Top[g] = top; if (top) { nTop++; aTop += R.Ar[g]; } else { nLedge++; aLedge += R.Ar[g]; }
            }
            if (!TopTrimOn) return;
            // FIX3 30 Nov (proof exe 3: straight-edged white planes still on the right-hand crag at 2,2 NW, a small pale notch face at 67,2 N):
            // one trim pass over the tops just marked. A top patch under TopSmallArea m2 (a notch / ledge face at a crest) -> rock; a top
            // triangle on its patch border (an edge shared with a bare rock triangle, or an open edge) that slopes (face n.y < TopEdgeY) or
            // is a sliver (shortest altitude < TopSliverM m) -> rock. Shells follow (SnowTopsOnlyOn reads R.Top after this). One pass only.
            var eAll = new Dictionary<long, int>(); var eTop = new Dictionary<long, int>();
            long EK(int k, int e) { int p = id[tris[k * 3 + e]], q = id[tris[k * 3 + (e + 1) % 3]]; return p < q ? ((long)p << 32) | (uint)q : ((long)q << 32) | (uint)p; }
            for (int k = 0; k < T; k++)
                for (int e = 0; e < 3; e++)
                {
                    long ek = EK(k, e); eAll.TryGetValue(ek, out int na); eAll[ek] = na + 1;
                    if (R.Top[first + k]) { eTop.TryGetValue(ek, out int nt); eTop[ek] = nt + 1; }
                }
            var tArea = new Dictionary<int, float>();
            for (int k = 0; k < T; k++) if (R.Top[first + k]) { int r0 = F(k); tArea.TryGetValue(r0, out float s0); tArea[r0] = s0 + R.Ar[first + k]; }
            var turn = new List<int>();
            for (int k = 0; k < T; k++)
            {
                int g = first + k; if (!R.Top[g]) continue;
                bool border = false;
                for (int e = 0; e < 3; e++) { long ek = EK(k, e); eTop.TryGetValue(ek, out int nt); if (eAll[ek] == 1 || nt < eAll[ek]) border = true; }
                float lmax = Mathf.Max((R.B[g] - R.A[g]).magnitude, Mathf.Max((R.C[g] - R.B[g]).magnitude, (R.A[g] - R.C[g]).magnitude));
                float alt = 2f * R.Ar[g] / Mathf.Max(lmax, 1e-6f);
                if (tArea[F(k)] < TopSmallArea || border && (R.Fn[g].y < TopEdgeY || alt < TopSliverM)) turn.Add(g);
            }
            foreach (int g in turn) { R.Top[g] = false; nTop--; aTop -= R.Ar[g]; nLedge++; aLedge += R.Ar[g]; }
            TrimTurned += turn.Count;
        }

        /// <summary>The rock mesh with one snow normal per triangle: world up on a TOP triangle, the face normal turned down to y TopRockY on
        /// every other one (the facet keeps its side for _FlatShade: dot(face, normal) stays positive). Nothing else changes.</summary>
        static Mesh TopsOnlyNormals(RockSet R, Transform tr, Mesh src, int first)
        {
            var M = tr.localToWorldMatrix; var W2N = M.transpose;
            var v = new List<Vector3>(); src.GetVertices(v);
            var n = new List<Vector3>(); src.GetNormals(n);
            if (n.Count != v.Count) return Object.Instantiate(src);
            bool hasCol = src.HasVertexAttribute(VertexAttribute.Color); var col = new List<Color32>(); if (hasCol) src.GetColors(col);
            bool hasTan = src.HasVertexAttribute(VertexAttribute.Tangent); var tan = new List<Vector4>(); if (hasTan) src.GetTangents(tan);
            var uvs = new List<Vector4>[8];
            for (int ch = 0; ch < 8; ch++)
                if (src.HasVertexAttribute((VertexAttribute)((int)VertexAttribute.TexCoord0 + ch))) { uvs[ch] = new List<Vector4>(); src.GetUVs(ch, uvs[ch]); }
            var dup = new Dictionary<(int, Vector3Int), int>(); var subs = new List<int[]>(); int g = first;
            // TopSoftEdgeOn: which places are shared by a TOP triangle and a bare one (1 = a top touches it, 2 = a bare one does)
            var mix = new Dictionary<Vector3Int, int>();
            if (TopSoftEdgeOn)
            {
                int g0 = first;
                for (int s = 0; s < src.subMeshCount; s++)
                {
                    var t0 = src.GetTriangles(s);
                    for (int i = 0; i < t0.Length; i += 3, g0++)
                        for (int k = 0; k < 3; k++) { var pk = Q(v[t0[i + k]]); mix.TryGetValue(pk, out int fl); mix[pk] = fl | (R.Top[g0] ? 1 : 2); }
                }
            }
            // TopBlendOn: one snow value a place = the eased share (by area) of TOP triangles round it; lone tops are turned to rock first
            Dictionary<Vector3Int, float> blend = null;
            if (TopBlendOn)
            {
                for (int pass = 0; pass < 2; pass++)
                {
                    var aTop = new Dictionary<Vector3Int, float>(); var aAll = new Dictionary<Vector3Int, float>(); int g0 = first;
                    for (int s = 0; s < src.subMeshCount; s++)
                    {
                        var t0 = src.GetTriangles(s);
                        for (int i = 0; i < t0.Length; i += 3, g0++)
                            for (int k = 0; k < 3; k++)
                            {
                                var pk = Q(v[t0[i + k]]); float ar = R.Ar[g0];
                                aAll.TryGetValue(pk, out float sa); aAll[pk] = sa + ar;
                                if (R.Top[g0]) { aTop.TryGetValue(pk, out float st); aTop[pk] = st + ar; }
                            }
                    }
                    blend = new Dictionary<Vector3Int, float>();
                    foreach (var kv in aAll) { aTop.TryGetValue(kv.Key, out float st); blend[kv.Key] = kv.Value > 1e-9f ? st / kv.Value : 0f; }
                    if (pass == 1) break;
                    int turned = 0; g0 = first;                                           // a top with no place of a share of TopBlendAlone or more stands alone: bare rock
                    for (int s = 0; s < src.subMeshCount; s++)
                    {
                        var t0 = src.GetTriangles(s);
                        for (int i = 0; i < t0.Length; i += 3, g0++)
                        {
                            if (!R.Top[g0]) continue;
                            float best = Mathf.Max(blend[Q(v[t0[i]])], Mathf.Max(blend[Q(v[t0[i + 1]])], blend[Q(v[t0[i + 2]])]));
                            if (best < TopBlendAlone) { R.Top[g0] = false; turned++; }
                        }
                    }
                    BlendAlone += turned;
                    if (turned == 0) break;
                }
            }
            for (int s = 0; s < src.subMeshCount; s++)
            {
                var t = src.GetTriangles(s);
                for (int i = 0; i < t.Length; i += 3, g++)
                {
                    var f = R.Fn[g]; Vector3 nw;
                    var hz = new Vector3(f.x, 0f, f.z); if (hz.sqrMagnitude < 1e-6f) hz = Vector3.right; hz.Normalize();
                    if (TopBlendOn)
                    {
                        for (int k = 0; k < 3; k++)
                        {
                            int vi = t[i + k];
                            float w = Mathf.Clamp01(blend[Q(v[vi])] * TopBlendGain); w = w * w * (3f - 2f * w);
                            float y = Mathf.Lerp(TopRockY, 1f, w);
                            if (!R.Top[g] && f.y < 0f) y = Mathf.Min(y, TopRockY);          // an underside never takes snow
                            var nlb = W2N.MultiplyVector(hz * Mathf.Sqrt(Mathf.Max(0f, 1f - y * y)) + Vector3.up * y).normalized;
                            var keyb = (vi, Q(nlb));
                            if (!dup.TryGetValue(keyb, out int nb))
                            {
                                nb = v.Count; dup[keyb] = nb;
                                v.Add(v[vi]); n.Add(nlb); if (hasCol) col.Add(col[vi]); if (hasTan) tan.Add(tan[vi]);
                                for (int ch = 0; ch < 8; ch++) if (uvs[ch] != null) uvs[ch].Add(uvs[ch][vi]);
                            }
                            t[i + k] = nb;
                        }
                        continue;
                    }
                    if (R.Top[g]) nw = Vector3.up;
                    else { float y = Mathf.Min(f.y, TopRockY); nw = hz * Mathf.Sqrt(1f - y * y) + Vector3.up * y; }
                    var nl0 = W2N.MultiplyVector(nw).normalized;
                    float ys = R.Top[g] ? TopSoftTopY : TopSoftRockY;
                    var nlSoft = W2N.MultiplyVector(hz * Mathf.Sqrt(1f - ys * ys) + Vector3.up * ys).normalized;
                    for (int k = 0; k < 3; k++)
                    {
                        int vi = t[i + k];
                        var nl = TopSoftEdgeOn && mix.TryGetValue(Q(v[vi]), out int both) && both == 3 ? nlSoft : nl0;
                        var key = (vi, Q(nl));
                        if (!dup.TryGetValue(key, out int ni))
                        {
                            ni = v.Count; dup[key] = ni;
                            v.Add(v[vi]); n.Add(nl); if (hasCol) col.Add(col[vi]); if (hasTan) tan.Add(tan[vi]);
                            for (int ch = 0; ch < 8; ch++) if (uvs[ch] != null) uvs[ch].Add(uvs[ch][vi]);
                        }
                        t[i + k] = ni;
                    }
                }
                subs.Add(t);
            }
            var made = Object.Instantiate(src);
            made.indexFormat = v.Count > 65535 ? IndexFormat.UInt32 : src.indexFormat;
            made.SetVertices(v); made.SetNormals(n); if (hasCol) made.SetColors(col); if (hasTan) made.SetTangents(tan);
            for (int ch = 0; ch < 8; ch++) if (uvs[ch] != null) made.SetUVs(ch, uvs[ch]);
            for (int s = 0; s < subs.Count; s++) made.SetTriangles(subs[s], s);
            made.RecalculateBounds();
            return made;
        }

        /// <summary>Drops every triangle of a cleaned side-wall snow shell that does not rest over a TOP rock triangle (file head: SnowTopsOnlyOn).</summary>
        static int ShellTopsOnly(RockSet R, Transform tr, Mesh made)
        {
            var M = tr.localToWorldMatrix; var v = made.vertices; int dropped = 0;
            for (int s = 0; s < made.subMeshCount; s++)
            {
                var t = made.GetTriangles(s); var keep = new List<int>(t.Length);
                for (int i = 0; i < t.Length; i += 3)
                {
                    Vector3 a = M.MultiplyPoint3x4(v[t[i]]), b = M.MultiplyPoint3x4(v[t[i + 1]]), c = M.MultiplyPoint3x4(v[t[i + 2]]); int ok = 0;
                    foreach (var w in W7)
                    {
                        var p = (a * w.x + b * w.y + c * w.z) / (w.x + w.y + w.z);
                        int h = R.Hit(p.x, p.z, p.y + 0.3f, false, out float hy);
                        if (h < 0 || (R.Top[h] && p.y - hy <= ShellRest)) ok++;
                    }
                    if (ok >= ShellPoints) { keep.Add(t[i]); keep.Add(t[i + 1]); keep.Add(t[i + 2]); } else dropped++;
                }
                made.SetTriangles(keep, s);
            }
            return dropped;
        }

        public static string Run()
        {
            if (!RimCleanOn) return "off (OzL10RimMeshes.RimCleanOn = false): nothing changed";
            var scene = EditorSceneManager.GetActiveScene();
            if (scene.name != OzWinter.Scene) return "open " + OzWinter.Scene + " first";
            var root = GameObject.Find("L10_Outer"); if (!root) return "no L10_Outer";
            var rec = ReadRecord();
            var rocks = new List<(MeshFilter mf, Mesh src)>(); var snows = new List<(MeshFilter mf, Mesh src)>();
            var rockT = new Tris(); var groundT = new Tris(); rockPts.Clear();
            foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true))
            {
                var r = mf.GetComponent<MeshRenderer>(); string mat = MatName(r);
                bool isRock = mat == RockMat, isSnow = mat == SnowMat && SideWallSnow(mf.name), isGround = GroundMats.Contains(mat);
                if (!isRock && !isSnow && !isGround) continue;
                var src = isGround ? mf.sharedMesh : SourceOf(mf, rec); if (!src) continue;   // saved with m_IsReadable 0: readable in the editor (menu 13 reads them the same way)
                bool live = mf.gameObject.activeInHierarchy && r.enabled;
                if (isRock) { rocks.Add((mf, src)); if (live) rockT.Add(mf, src); }
                else if (isSnow) snows.Add((mf, src));
                else if (live) groundT.Add(mf, src);
                if (isRock && live)
                {
                    var M = mf.transform.localToWorldMatrix;
                    foreach (var v in src.vertices)
                    {
                        var p = M.MultiplyPoint3x4(v); long k = PKey(Mathf.FloorToInt(p.x / Cell), Mathf.FloorToInt(p.z / Cell));
                        if (!rockPts.TryGetValue(k, out var l)) rockPts[k] = l = new List<Vector3>(); l.Add(p);
                    }
                }
            }
            var h = new List<Vector2>();
            int capCorners = 0, capTris = 0, rockMeshes = 0, nTop = 0, nLedge = 0, shellTopDrop = 0; float aTop = 0f, aLedge = 0f;
            RockSet RS = null;
            if (RockTopsOnlyOn)
            {   // 30 Nov: white only on the tops (replaces the cap). Every mesh goes into the set first: a ledge is judged against ALL rim rock
                RS = new RockSet(); var firsts = new List<int>(); TrimTurned = 0;
                foreach (var (mf, src) in rocks) firsts.Add(RS.Add(mf.transform, src, mf.gameObject.activeInHierarchy && mf.GetComponent<MeshRenderer>().enabled));
                for (int i = 0; i < rocks.Count; i++) MarkTops(RS, rocks[i].mf.transform, rocks[i].src, firsts[i], ref nTop, ref nLedge, ref aTop, ref aLedge);
                for (int i = 0; i < rocks.Count; i++)
                {
                    var made = TopsOnlyNormals(RS, rocks[i].mf.transform, rocks[i].src, firsts[i]);
                    SaveAs(made, rocks[i].src.name + "_rim", rocks[i].mf); rockMeshes++;
                }
            }
            else if (RockNormalCapOn)
                foreach (var (mf, src) in rocks)
                {
                    var made = CapRockNormals(src, mf.transform, ref capCorners, ref capTris);
                    SaveAs(made, src.name + "_rim", mf); rockMeshes++;
                }
            int snowMeshes = 0, before = 0, dDown = 0, dLoose = 0, dSide = 0, draped = 0, lipped = 0, rolled = 0;
            if (SnowDropOn || SnowDrapeOn)
                foreach (var (mf, src) in snows)
                {
                    var made = CleanSnow(src, mf.transform, rockT, groundT, h, ref before, ref dDown, ref dLoose, ref dSide, ref draped, ref lipped, ref rolled);
                    if (SnowTopsOnlyOn && RS != null) shellTopDrop += ShellTopsOnly(RS, mf.transform, made);
                    SaveAs(made, (src.name.EndsWith("_tops") ? src.name.Substring(0, src.name.Length - 5) : src.name) + "_rim_tops", mf); snowMeshes++;
                }
            Directory.CreateDirectory(Dir);
            File.WriteAllLines(Record, rec.Values.Select(a => string.Join("|", a)).OrderBy(s => s));
            AssetDatabase.SaveAssets(); AssetDatabase.ImportAsset(Record);
            EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
            return (RS != null ? $"rock TOPS ONLY (30 Nov): {rockMeshes} meshes, {RS.A.Count} triangles, white tops {nTop} ({aTop:0} m2), up-facing ledges turned to rock {nLedge} ({aLedge:0} m2); FIX3 top trim {(TopTrimOn ? "on: " + TrimTurned + " tops turned to rock (small patch < " + TopSmallArea + " m2, border n.y < " + TopEdgeY + ", sliver < " + TopSliverM + " m)" : "off")}; shell triangles not over a top dropped {shellTopDrop}; " : "") +
                   $"rock: {rockMeshes} meshes, {capCorners} steep-face corners turned (on {capTris} triangles); snow (side walls): {snowMeshes} meshes, " +
                   $"{before} triangles, dropped {dDown} wound down + {dLoose} loose + {dSide} beside the rock; border vertices draped {draped}, " +
                   $"lipped {lipped} (0.5 m), put back by the rollback {rolled}{(DrapeRollbackOn ? "" : " (DrapeRollbackOn false)")}; scene saved";
        }

        static Mesh CapRockNormals(Mesh src, Transform tr, ref int corners, ref int trisTouched)
        {
            var M = tr.localToWorldMatrix; bool neg = M.determinant < 0f;
            var N2W = M.inverse.transpose; var W2N = M.transpose;   // normals: world = (M^-1)^T n, local = M^T n
            var v = new List<Vector3>(); src.GetVertices(v);
            var n = new List<Vector3>(); src.GetNormals(n);
            if (n.Count != v.Count) return Object.Instantiate(src);   // no normals: nothing to cap (the source asset is never changed)
            bool hasCol = src.HasVertexAttribute(VertexAttribute.Color); var col = new List<Color32>(); if (hasCol) src.GetColors(col);
            var uvs = new List<Vector4>[8];
            for (int ch = 0; ch < 8; ch++)
                if (src.HasVertexAttribute((VertexAttribute)((int)VertexAttribute.TexCoord0 + ch))) { uvs[ch] = new List<Vector4>(); src.GetUVs(ch, uvs[ch]); }
            var dup = new Dictionary<(int, Vector3Int), int>();
            var subs = new List<int[]>();
            for (int s = 0; s < src.subMeshCount; s++)
            {
                var t = src.GetTriangles(s);
                for (int i = 0; i < t.Length; i += 3)
                {
                    Vector3 a = M.MultiplyPoint3x4(v[t[i]]), b = M.MultiplyPoint3x4(v[t[i + 1]]), c = M.MultiplyPoint3x4(v[t[i + 2]]);
                    var f = Vector3.Cross(b - a, c - a); if (f.sqrMagnitude < 1e-12f) continue; f = f.normalized; if (neg) f = -f;
                    if (Mathf.Abs(f.y) >= SteepY) continue;
                    bool touched = false;
                    for (int k = 0; k < 3; k++)
                    {
                        int vi = t[i + k];
                        var wn = N2W.MultiplyVector(n[vi]).normalized; float cap = f.y + CapAbove;
                        if (wn.y <= cap) continue;
                        float lo = 0f, hi = 1f;   // largest share of the smooth normal that keeps y at the cap
                        for (int it = 0; it < 14; it++) { float m = (lo + hi) * 0.5f; if (Vector3.Lerp(f, wn, m).normalized.y > cap) hi = m; else lo = m; }
                        var nw = Vector3.Lerp(f, wn, lo).normalized;
                        var nl = W2N.MultiplyVector(nw).normalized;
                        var key = (vi, Q(nl));
                        if (!dup.TryGetValue(key, out int ni))
                        {
                            ni = v.Count; dup[key] = ni;
                            v.Add(v[vi]); n.Add(nl); if (hasCol) col.Add(col[vi]);
                            for (int ch = 0; ch < 8; ch++) if (uvs[ch] != null) uvs[ch].Add(uvs[ch][vi]);
                        }
                        t[i + k] = ni; corners++; touched = true;
                    }
                    if (touched) trisTouched++;
                }
                subs.Add(t);
            }
            var made = Object.Instantiate(src);
            made.indexFormat = v.Count > 65535 ? IndexFormat.UInt32 : src.indexFormat;
            made.SetVertices(v); made.SetNormals(n); if (hasCol) made.SetColors(col);
            for (int ch = 0; ch < 8; ch++) if (uvs[ch] != null) made.SetUVs(ch, uvs[ch]);
            for (int s = 0; s < subs.Count; s++) made.SetTriangles(subs[s], s);
            if (uvs[0] != null) made.RecalculateTangents();
            made.RecalculateBounds();
            return made;
        }

        static readonly Vector3[] W7 = { new Vector3(4, 1, 1), new Vector3(1, 4, 1), new Vector3(1, 1, 4), new Vector3(1, 1, 1), new Vector3(2, 2, 1), new Vector3(1, 2, 2), new Vector3(2, 1, 2) };

        static Mesh CleanSnow(Mesh src, Transform tr, Tris rock, Tris ground, List<Vector2> h, ref int before, ref int dDown, ref int dLoose, ref int dSide, ref int draped, ref int lipped, ref int rolled)
        {
            var M = tr.localToWorldMatrix; var Mi = tr.worldToLocalMatrix; bool neg = M.determinant < 0f;
            var v = src.vertices; var W = new Vector3[v.Length]; for (int i = 0; i < v.Length; i++) W[i] = M.MultiplyPoint3x4(v[i]);
            // welded vertex ids (by world position, 1 mm) for loose bits and borders
            var id = new int[v.Length]; var ids = new Dictionary<Vector3Int, int>();
            for (int i = 0; i < v.Length; i++) { var k = Q(W[i]); if (!ids.TryGetValue(k, out int x)) ids[k] = x = ids.Count; id[i] = x; }
            var subs = new List<int[]>(); for (int s = 0; s < src.subMeshCount; s++) subs.Add(src.GetTriangles(s));
            // loose bits: union-find over welded ids
            var par = Enumerable.Range(0, ids.Count).ToArray();
            int F(int x) { while (par[x] != x) { par[x] = par[par[x]]; x = par[x]; } return x; }
            foreach (var t in subs) for (int i = 0; i < t.Length; i += 3) { int r = F(id[t[i]]); for (int k = 1; k < 3; k++) { int q = F(id[t[i + k]]); if (q != r) par[q] = r; } }
            var compSize = new Dictionary<int, int>();
            foreach (var t in subs) for (int i = 0; i < t.Length; i += 3) { int r = F(id[t[i]]); compSize[r] = compSize.TryGetValue(r, out int c0) ? c0 + 1 : 1; }
            var keptSubs = new List<List<int>>();
            foreach (var t in subs)
            {
                var keep = new List<int>(t.Length);
                for (int i = 0; i < t.Length; i += 3)
                {
                    before++;
                    Vector3 a = W[t[i]], b = W[t[i + 1]], c = W[t[i + 2]];
                    var f = Vector3.Cross(b - a, c - a); if (neg) f = -f;
                    bool drop = false;
                    if (SnowDropOn)
                    {
                        if (f.sqrMagnitude > 1e-12f && f.y < 0f) { dDown++; drop = true; }
                        else if (compSize[F(id[t[i]])] <= 4) { dLoose++; drop = true; }
                        else
                        {
                            int side = 0;
                            foreach (var w in W7) if (Classify((a * w.x + b * w.y + c * w.z) / (w.x + w.y + w.z), rock, ground, h) == 2) side++;
                            if (side >= 3) { dSide++; drop = true; }
                        }
                    }
                    if (!drop) { keep.Add(t[i]); keep.Add(t[i + 1]); keep.Add(t[i + 2]); }
                }
                keptSubs.Add(keep);
            }
            if (SnowDrapeOn)
            {
                var edgeUse = new Dictionary<long, int>();
                long EK(int x, int y) => x < y ? ((long)x << 32) | (uint)y : ((long)y << 32) | (uint)x;
                foreach (var t in keptSubs) for (int i = 0; i < t.Count; i += 3)
                    for (int k = 0; k < 3; k++) { long e = EK(id[t[i + k]], id[t[i + (k + 1) % 3]]); edgeUse[e] = edgeUse.TryGetValue(e, out int u) ? u + 1 : 1; }
                var border = new HashSet<int>();
                foreach (var kv in edgeUse) if (kv.Value == 1) { border.Add((int)(kv.Key >> 32)); border.Add((int)(kv.Key & 0xffffffff)); }
                var dy = new Dictionary<int, float>();
                for (int i = 0; i < v.Length; i++)
                {
                    if (!border.Contains(id[i]) || dy.ContainsKey(id[i])) continue;
                    float below = SurfaceBelow(W[i], rock, ground, h), hov = W[i].y - below;
                    if (DrapeSafeOn)
                    {   // skeptic 28 Nov: 1 = resting -> down onto the surface; 3 = in the air and still in the air 0.5 m lower -> the lip
                        int c0 = Classify(W[i], rock, ground, h);
                        if (c0 == 1 && hov > DrapeMin) { dy[id[i]] = -(hov - DrapeLift); draped++; }
                        else if (c0 == 3 && Classify(W[i] + Vector3.down * LipDrop, rock, ground, h) == 3) { dy[id[i]] = -LipDrop; lipped++; }
                        else dy[id[i]] = 0f;
                    }
                    else if (hov > DrapeMin && hov <= DrapeMax) { dy[id[i]] = -(hov - DrapeLift); draped++; }
                    else if (hov > DrapeMax) { dy[id[i]] = -LipDrop; lipped++; }
                    else dy[id[i]] = 0f;
                }
                if (DrapeRollbackOn) rolled += DrapeRollback(keptSubs, id, W, dy, neg, rock, ground, h);
                for (int i = 0; i < v.Length; i++) if (dy.TryGetValue(id[i], out float d) && d != 0f) v[i] = Mi.MultiplyPoint3x4(W[i] + new Vector3(0f, d, 0f));
            }
            var made = Object.Instantiate(src);
            made.vertices = v;
            for (int s = 0; s < keptSubs.Count; s++) made.SetTriangles(keptSubs[s], s);
            WeldNormals(made, src);
            made.RecalculateBounds();
            return made;
        }

        /// <summary>Fixer A 28 Nov (critic point 4b, DrapeRollbackOn): the drape may only IMPROVE. Every kept triangle with a moved vertex that,
        /// after the drape, is steeper than 60 deg (face n.y under 0.5, a flip included) while it was not before, or lies beside a rock face
        /// (>= 3 of its 7 sample points Classify 2) while it did not before, gets all its moved vertices put back to the pre-drape place.
        /// Repeated until nothing changes (a put-back vertex can turn a neighbour bad), so the drape adds 0 steep and 0 beside-a-face
        /// triangles by construction. Returns the number of welded vertices put back.</summary>
        static int DrapeRollback(List<List<int>> keptSubs, int[] id, Vector3[] W, Dictionary<int, float> dy, bool neg, Tris rock, Tris ground, List<Vector2> h)
        {
            Vector3 At(int vi, bool after) => after && dy.TryGetValue(id[vi], out float d) ? W[vi] + new Vector3(0f, d, 0f) : W[vi];
            bool Steep(Vector3 a, Vector3 b, Vector3 c)
            {
                var f = Vector3.Cross(b - a, c - a); if (neg) f = -f;
                return f.sqrMagnitude > 1e-12f && f.normalized.y < 0.5f;
            }
            bool Side(Vector3 a, Vector3 b, Vector3 c)
            {
                int side = 0;
                foreach (var w in W7) if (Classify((a * w.x + b * w.y + c * w.z) / (w.x + w.y + w.z), rock, ground, h) == 2 && ++side >= 3) return true;
                return false;
            }
            var before = new Dictionary<long, (bool steep, bool side)>();
            int putBack = 0;
            for (int pass = 0; pass < 200; pass++)
            {
                var back = new HashSet<int>();
                for (int s = 0; s < keptSubs.Count; s++)
                {
                    var t = keptSubs[s];
                    for (int i = 0; i < t.Count; i += 3)
                    {
                        bool any = false;
                        for (int k = 0; k < 3; k++) if (dy.TryGetValue(id[t[i + k]], out float d0) && d0 != 0f) { any = true; break; }
                        if (!any) continue;
                        long key = ((long)s << 32) | (uint)i;
                        if (!before.TryGetValue(key, out var b0))
                        {
                            Vector3 a0 = W[t[i]], b1 = W[t[i + 1]], c0 = W[t[i + 2]];
                            before[key] = b0 = (Steep(a0, b1, c0), Side(a0, b1, c0));
                        }
                        Vector3 a = At(t[i], true), b = At(t[i + 1], true), c = At(t[i + 2], true);
                        if ((!b0.steep && Steep(a, b, c)) || (!b0.side && Side(a, b, c)))
                            for (int k = 0; k < 3; k++) { int q = id[t[i + k]]; if (dy.TryGetValue(q, out float d1) && d1 != 0f) back.Add(q); }
                    }
                }
                if (back.Count == 0) break;
                foreach (int q in back) dy[q] = 0f;
                putBack += back.Count;
            }
            return putBack;
        }

        /// <summary>Area-weighted face normals summed over every vertex at the same place, a face counted only within 60 deg of the vertex's old normal.</summary>
        static void WeldNormals(Mesh m, Mesh src)
        {
            var v = m.vertices; var n0 = src.normals; bool has0 = n0 != null && n0.Length == v.Length;
            var faces = new Dictionary<Vector3Int, List<Vector3>>();
            for (int s = 0; s < m.subMeshCount; s++)
            {
                var t = m.GetTriangles(s);
                for (int i = 0; i < t.Length; i += 3)
                {
                    var f = Vector3.Cross(v[t[i + 1]] - v[t[i]], v[t[i + 2]] - v[t[i]]);
                    for (int k = 0; k < 3; k++) { var q = Q(v[t[i + k]]); if (!faces.TryGetValue(q, out var l)) faces[q] = l = new List<Vector3>(); l.Add(f); }
                }
            }
            var nn = new Vector3[v.Length];
            for (int i = 0; i < v.Length; i++)
            {
                Vector3 old = has0 ? n0[i] : Vector3.up, s = Vector3.zero;
                if (faces.TryGetValue(Q(v[i]), out var l)) foreach (var f in l) if (f.sqrMagnitude > 1e-12f && Vector3.Dot(f.normalized, old) > 0.5f) s += f;
                nn[i] = s.sqrMagnitude > 1e-12f ? s.normalized : old;
            }
            m.normals = nn;
            if (m.HasVertexAttribute(VertexAttribute.TexCoord0)) m.RecalculateTangents();
        }

        public static string Revert()
        {
            var scene = EditorSceneManager.GetActiveScene();
            if (scene.name != OzWinter.Scene) return "open " + OzWinter.Scene + " first";
            var rec = ReadRecord(); int put = 0, miss = 0;
            foreach (var a in rec.Values)
            {
                var go = GameObject.Find(a[0]); var mf = go ? go.GetComponent<MeshFilter>() : null; var m = LoadMesh(a[1], a[2]);
                if (!mf || !m) { miss++; continue; }
                mf.sharedMesh = m; var mc = mf.GetComponent<MeshCollider>(); if (mc) { mc.sharedMesh = null; mc.sharedMesh = m; } put++;
            }
            EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
            return $"{put} meshes put back, {miss} not found; the *_rim assets stay in {Dir}";
        }
    }
}

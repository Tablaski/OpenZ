// OpenZ (GPL-3.0)
// His picture refs_owner\owner_30nov_rim_rocks_bare_white_slivers_no_drift.webp: ragged white
// slivers along the rim rock crest).
// CAUSE, measured on the scene's own meshes (batch_1_6\proof5_runs\tools\rim_analyze.py, rim_spot.py; sheet _sheet_r01): the white planes
// are NOT the rock, not its menu 14 tops and not the snow shells. They are the OUTER GROUND (OUT3_Ground_*, material M_L10_SnowOuter): the
// land outside the map climbs from the map's level to its plateau THROUGH the rim rock in triangles 4 to 10 m long, and over 5,256 m2
// (a third of the rim rock's footprint) its surface lies ABOVE the rock top, by 2.5 m in the middle case. Wherever such a big flat or
// sloped white triangle comes out of the rock it is a white plane with straight edges on the crag, and along every crest the tips of
// those triangles stand up as teeth. Hiding one material at a time in proof exe 4 said the same (a third of the white planes went with
// M_L10_SnowOuter, 6-12 % with the rock, 5-10 % with the shells).
// CURE, at the source, for the whole rim (menu 15, re-runnable, always from the recorded source meshes):
//   the rule    where the rock lies close under the snow (up to GapFull 0.8 m) the ROCK is the top surface: the outer ground goes
//               Under (0.35 m) below the highest up-facing rock surface at its place; from 0.8 to GapNone 2.5 m the lowering eases out
//               (the snow dips smoothly to the rock); a rock buried deeper stays buried under the plateau;
//   the mesh    the outer ground is first made fine where it meets the rock (every edge of a triangle within Reach of rock is split
//               until it is at most MaxEdge long; an edge is split for BOTH triangles that share it, so no crack and no T-joint),
//               then the vertices over rock are lowered under it. The snow now ends where the rock ends, along the rock's own line.
//   kept        positions outside the rock's reach, UVs, colours; normals and tangents are made again (the surface changed).
// Output: Assets/OpenZ/Models/Environment/L10/Clip/Rim/<source name>_snowunder_u2b.asset (same GUID on a re-run), sources recorded in
// Clip/Rim/outer_sources.txt. The name ends in _u2b so menu 6 / 6c never take it for a model source and bend it a second time.
// ORDER: after a menu 2 rebuild ONLY 13, then 14, then 15 (15 reads the rock meshes menu 14 made). Menu 15b puts the sources back.
// Switch OuterUnderOn (false = the menu changes nothing).
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace OpenZ.EditorTools
{
    public static class OzL10OuterSnowUnder
    {
        public static bool OuterUnderOn = true;
        /// <summary>Metres under the rock top; longest edge kept near rock (m); how far round rock the ground is made fine (m); most split passes.</summary>
        public static float Under = 0.35f, MaxEdge = 1.0f, Reach = 1.5f;
        /// <summary>The rule works where the rock lies CLOSE under the snow: a vertex up to GapFull over the rock top goes Under below
        /// it; from GapFull to GapNone the lowering eases out (the snow surface dips smoothly to meet the rock, a drift's own shape);
        /// from GapNone on nothing moves: a rock buried deep under the plateau stays buried (the first run lowered every vertex over
        /// rock and dug pits with 10 m snow walls down to such rocks).</summary>
        public static float GapFull = 0.8f, GapNone = 2.5f;
        public static int MaxPasses = 5;
        const string Dir = "Assets/OpenZ/Models/Environment/L10/Clip/Rim";
        const string Record = Dir + "/outer_sources.txt";
        const string RockMat = "M_CliffV3_Rock_L10", GroundMat = "M_L10_SnowOuter", Suffix = "_snowunder_u2b";
        const float Cell = 2f;

        [MenuItem("OpenZ/L10 The Wall/15 Rim: outer snow never over the rim rock (kit l10_polish_life)")]
        public static void Menu() => Debug.Log("[OpenZ] L10 outer snow under the rim rock (kit l10_polish_life): " + Run());

        [MenuItem("OpenZ/L10 The Wall/15b Rim: put back the outer ground of before menu 15 (kit l10_polish_life)")]
        public static void RevertMenu() => Debug.Log("[OpenZ] L10 outer snow revert (kit l10_polish_life): " + Revert());

        static string GoPath(Transform t) { var s = t.name; while (t.parent) { t = t.parent; s = t.name + "/" + s; } return s; }
        static string MatName(Renderer r) => r && r.sharedMaterial ? r.sharedMaterial.name : "";
        static bool IsGround(MeshFilter mf) => mf.gameObject.name.StartsWith("OUT3_Ground_") && !mf.gameObject.name.Contains("_Far") && MatName(mf.GetComponent<MeshRenderer>()) == GroundMat;

        static Dictionary<string, string[]> ReadRecord()
        {
            var rec = new Dictionary<string, string[]>();
            if (File.Exists(Record)) foreach (var l in File.ReadAllLines(Record)) { var a = l.Split('|'); if (a.Length == 3) rec[a[0]] = a; }
            return rec;
        }
        static Mesh LoadMesh(string path, string name) => AssetDatabase.LoadAllAssetsAtPath(path).OfType<Mesh>().FirstOrDefault(m => m.name == name);

        static Mesh SourceOf(MeshFilter mf, Dictionary<string, string[]> rec)
        {
            var cur = mf.sharedMesh; if (!cur) return null;
            string p = GoPath(mf.transform);
            if (cur.name.EndsWith(Suffix)) return rec.TryGetValue(p, out var a) ? LoadMesh(a[1], a[2]) : null;
            string ap = AssetDatabase.GetAssetPath(cur);
            if (string.IsNullOrEmpty(ap)) return null;
            rec[p] = new[] { p, ap, cur.name };
            return cur;
        }

        // ---- the rim rock's up-facing triangles (world) in a 2 m grid: the highest rock surface on a vertical line
        sealed class RockTop
        {
            readonly List<Vector3> A = new List<Vector3>(), B = new List<Vector3>(), C = new List<Vector3>();
            readonly Dictionary<long, List<int>> grid = new Dictionary<long, List<int>>();
            static long Key(int x, int z) => ((long)x << 32) ^ (uint)z;
            public int Count => A.Count;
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
                        if (n.y < 0.05f) continue;                                       // only what is seen from above (Cull Back): an underside is no top
                        int id = A.Count; A.Add(a); B.Add(b); C.Add(c);
                        int x0 = Mathf.FloorToInt(Mathf.Min(a.x, Mathf.Min(b.x, c.x)) / Cell), x1 = Mathf.FloorToInt(Mathf.Max(a.x, Mathf.Max(b.x, c.x)) / Cell);
                        int z0 = Mathf.FloorToInt(Mathf.Min(a.z, Mathf.Min(b.z, c.z)) / Cell), z1 = Mathf.FloorToInt(Mathf.Max(a.z, Mathf.Max(b.z, c.z)) / Cell);
                        if (x1 - x0 > 60 || z1 - z0 > 60) continue;
                        for (int x = x0; x <= x1; x++) for (int z = z0; z <= z1; z++) { long k = Key(x, z); if (!grid.TryGetValue(k, out var l)) grid[k] = l = new List<int>(); l.Add(id); }
                    }
                }
            }
            /// <summary>The highest up-facing rock surface at x, z; false = no rock there.</summary>
            public bool Top(float x, float z, out float y)
            {
                y = float.NegativeInfinity;
                if (!grid.TryGetValue(Key(Mathf.FloorToInt(x / Cell), Mathf.FloorToInt(z / Cell)), out var l)) return false;
                foreach (int i in l)
                {
                    Vector3 a = A[i], b = B[i], c = C[i];
                    float v0x = c.x - a.x, v0z = c.z - a.z, v1x = b.x - a.x, v1z = b.z - a.z, v2x = x - a.x, v2z = z - a.z;
                    float den = v0x * v1z - v1x * v0z; if (Mathf.Abs(den) < 1e-10f) continue;
                    float u = (v2x * v1z - v1x * v2z) / den, w = (v0x * v2z - v2x * v0z) / den;
                    if (u < -1e-5f || w < -1e-5f || u + w > 1f + 1e-5f) continue;
                    float h = a.y + u * (c.y - a.y) + w * (b.y - a.y); if (h > y) y = h;
                }
                return !float.IsNegativeInfinity(y);
            }
            /// <summary>Rock at the point or within r of it (8 points round it) whose top is less than maxGap under the height y.</summary>
            public bool Near(float x, float z, float r, float y, float maxGap)
            {
                if (Top(x, z, out float t0) && y - t0 < maxGap) return true;
                for (int k = 0; k < 8; k++) { float a = k * 0.7853982f; if (Top(x + Mathf.Cos(a) * r, z + Mathf.Sin(a) * r, out float t) && y - t < maxGap) return true; }
                return false;
            }
        }

        // ---- one outer ground mesh as growing lists (every vertex attribute it has is carried; a new vertex is the mean of its edge's two)
        sealed class Soup
        {
            public readonly List<Vector3> P = new List<Vector3>();          // world
            public readonly List<Color> Col = new List<Color>(); public bool hasCol;
            public readonly List<Vector4>[] Uv = { new List<Vector4>(), new List<Vector4>(), new List<Vector4>(), new List<Vector4>() }; public readonly bool[] hasUv = new bool[4];
            public List<int> T = new List<int>();
            readonly Dictionary<long, int> mid = new Dictionary<long, int>();
            public int Mid(int a, int b)
            {
                long k = a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a;
                if (mid.TryGetValue(k, out int m)) return m;
                m = P.Count; P.Add((P[a] + P[b]) * 0.5f);
                if (hasCol) Col.Add((Col[a] + Col[b]) * 0.5f);
                for (int c = 0; c < 4; c++) if (hasUv[c]) Uv[c].Add((Uv[c][a] + Uv[c][b]) * 0.5f);
                mid[k] = m; return m;
            }
        }

        static long EdgeKey(Vector3 a, Vector3 b)
        {   // by place, not by index: both sides of a seam split the same edge
            long ka = Q(a), kb = Q(b); return ka < kb ? ka * 1000003L ^ kb : kb * 1000003L ^ ka;
        }
        static long Q(Vector3 p) => ((long)Mathf.RoundToInt(p.x * 100f) * 73856093L) ^ ((long)Mathf.RoundToInt(p.y * 100f) * 19349663L) ^ ((long)Mathf.RoundToInt(p.z * 100f) * 83492791L);

        public static string Run()
        {
            var sc = EditorSceneManager.GetActiveScene();
            if (sc.name != OzWinter.Scene) return "open " + OzWinter.Scene + " first (open: " + sc.name + ")";
            if (!OuterUnderOn) return "OuterUnderOn is false: nothing changed";
            var all = Object.FindObjectsByType<MeshFilter>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            var rock = new RockTop();
            foreach (var mf in all) if (mf.sharedMesh && MatName(mf.GetComponent<MeshRenderer>()) == RockMat) rock.Add(mf, mf.sharedMesh);
            if (rock.Count == 0) return "no rim rock (" + RockMat + ") in the scene: nothing changed";
            var rec = ReadRecord();
            var grounds = all.Where(IsGround).OrderBy(f => f.gameObject.name).ToList();
            if (grounds.Count == 0) return "no outer ground (OUT3_Ground_*, " + GroundMat + "): nothing changed";
            Directory.CreateDirectory(Dir);
            int nMesh = 0, lowered = 0, triBefore = 0, triAfter = 0; float overBefore = 0f, overAfter = 0f; var names = new List<string>();
            foreach (var mf in grounds)
            {
                var src = SourceOf(mf, rec); if (!src) { names.Add(mf.gameObject.name + ": SOURCE MISSING"); continue; }
                if (src.subMeshCount != 1) { names.Add(mf.gameObject.name + ": " + src.subMeshCount + " submeshes, left as it is"); continue; }
                var M = mf.transform.localToWorldMatrix; var Mi = mf.transform.worldToLocalMatrix;
                var s = new Soup();
                foreach (var p in src.vertices) s.P.Add(M.MultiplyPoint3x4(p));
                var cols = src.colors; s.hasCol = cols != null && cols.Length == s.P.Count; if (s.hasCol) s.Col.AddRange(cols);
                for (int c = 0; c < 4; c++) { var l = new List<Vector4>(); src.GetUVs(c, l); s.hasUv[c] = l.Count == s.P.Count; if (s.hasUv[c]) s.Uv[c].AddRange(l); }
                for (int sm = 0; sm < src.subMeshCount; sm++) s.T.AddRange(src.GetTriangles(sm));
                triBefore += s.T.Count / 3; overBefore += OverArea(s, rock);
                // 1. fine where it meets the rock
                for (int pass = 0; pass < MaxPasses; pass++)
                {
                    var split = new HashSet<long>();
                    for (int i = 0; i < s.T.Count; i += 3)
                    {
                        Vector3 a = s.P[s.T[i]], b = s.P[s.T[i + 1]], c = s.P[s.T[i + 2]];
                        float ab = (a - b).magnitude, bc = (b - c).magnitude, ca = (c - a).magnitude;
                        if (Mathf.Max(ab, Mathf.Max(bc, ca)) <= MaxEdge) continue;
                        var g = (a + b + c) / 3f;
                        float mg = GapNone + 0.5f; Vector3 mab = (a + b) * 0.5f, mbc = (b + c) * 0.5f, mca = (c + a) * 0.5f;
                        if (!(rock.Near(a.x, a.z, Reach, a.y, mg) || rock.Near(b.x, b.z, Reach, b.y, mg) || rock.Near(c.x, c.z, Reach, c.y, mg) || rock.Near(g.x, g.z, Reach, g.y, mg)
                              || rock.Near(mab.x, mab.z, 0f, mab.y, mg) || rock.Near(mbc.x, mbc.z, 0f, mbc.y, mg) || rock.Near(mca.x, mca.z, 0f, mca.y, mg))) continue;
                        if (ab > MaxEdge) split.Add(EdgeKey(a, b)); if (bc > MaxEdge) split.Add(EdgeKey(b, c)); if (ca > MaxEdge) split.Add(EdgeKey(c, a));
                    }
                    if (split.Count == 0) break;
                    var nt = new List<int>(s.T.Count * 2);
                    for (int i = 0; i < s.T.Count; i += 3)
                    {
                        int ia = s.T[i], ib = s.T[i + 1], ic = s.T[i + 2];
                        bool sab = split.Contains(EdgeKey(s.P[ia], s.P[ib])), sbc = split.Contains(EdgeKey(s.P[ib], s.P[ic])), sca = split.Contains(EdgeKey(s.P[ic], s.P[ia]));
                        int n = (sab ? 1 : 0) + (sbc ? 1 : 0) + (sca ? 1 : 0);
                        if (n == 0) { nt.Add(ia); nt.Add(ib); nt.Add(ic); continue; }
                        if (n == 3)
                        {
                            int mab = s.Mid(ia, ib), mbc = s.Mid(ib, ic), mca = s.Mid(ic, ia);
                            nt.Add(ia); nt.Add(mab); nt.Add(mca); nt.Add(mab); nt.Add(ib); nt.Add(mbc); nt.Add(mca); nt.Add(mbc); nt.Add(ic); nt.Add(mab); nt.Add(mbc); nt.Add(mca);
                            continue;
                        }
                        // turn the triangle so that the pattern is one of two cases
                        for (int turn = 0; turn < 3 && !(n == 1 ? sab : (sab && sbc)); turn++) { int t0 = ia; ia = ib; ib = ic; ic = t0; bool e0 = sab; sab = sbc; sbc = sca; sca = e0; }
                        if (n == 1) { int m = s.Mid(ia, ib); nt.Add(ia); nt.Add(m); nt.Add(ic); nt.Add(m); nt.Add(ib); nt.Add(ic); }
                        else { int m1 = s.Mid(ia, ib), m2 = s.Mid(ib, ic); nt.Add(m1); nt.Add(ib); nt.Add(m2); nt.Add(ia); nt.Add(m1); nt.Add(m2); nt.Add(ia); nt.Add(m2); nt.Add(ic); }
                    }
                    s.T = nt;
                }
                // 2. under the rock (the same height for every vertex at one place: no crack along a seam)
                for (int i = 0; i < s.P.Count; i++)
                {
                    var p = s.P[i];
                    if (!rock.Top(p.x, p.z, out float ry)) continue;
                    float gap = p.y - ry; if (gap <= -Under || gap >= GapNone) continue;
                    float want = Mathf.Lerp(ry - Under, p.y, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(GapFull, GapNone, gap)));
                    if (want < p.y - 1e-4f) { p.y = want; s.P[i] = p; lowered++; }
                }
                overAfter += OverArea(s, rock);
                // 3. the mesh
                var made = new Mesh { indexFormat = s.P.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : src.indexFormat };
                var local = new Vector3[s.P.Count]; for (int i = 0; i < local.Length; i++) local[i] = Mi.MultiplyPoint3x4(s.P[i]);
                made.vertices = local;
                if (s.hasCol) made.SetColors(s.Col);
                for (int c = 0; c < 4; c++) if (s.hasUv[c]) made.SetUVs(c, s.Uv[c]);
                made.SetTriangles(s.T, 0, true);
                made.RecalculateNormals(); made.RecalculateTangents(); made.RecalculateBounds();
                string name = src.name + Suffix, path = $"{Dir}/{name}.asset"; made.name = name;
                var old = AssetDatabase.LoadAssetAtPath<Mesh>(path);
                if (old) { EditorUtility.CopySerialized(made, old); old.name = name; EditorUtility.SetDirty(old); Object.DestroyImmediate(made); made = old; }
                else AssetDatabase.CreateAsset(made, path);
                mf.sharedMesh = made; EditorUtility.SetDirty(mf);
                var mc = mf.GetComponent<MeshCollider>(); if (mc) { mc.sharedMesh = null; mc.sharedMesh = made; EditorUtility.SetDirty(mc); }
                triAfter += s.T.Count / 3; nMesh++;
            }
            File.WriteAllLines(Record, rec.Values.Select(a => string.Join("|", a)));
            AssetDatabase.SaveAssets(); AssetDatabase.Refresh();
            EditorSceneManager.MarkSceneDirty(sc); EditorSceneManager.SaveScene(sc);
            return $"{nMesh} outer ground meshes, triangles {triBefore} -> {triAfter}, vertices lowered under the rock {lowered}, outer snow lying THIN over rim rock (under {GapFull} m over it) {overBefore:0} m2 -> {overAfter:0} m2 (Under {Under}, MaxEdge {MaxEdge}, Reach {Reach}, GapFull {GapFull}, GapNone {GapNone}); scene saved" + (names.Count > 0 ? "; " + string.Join("; ", names) : "");
        }

        /// <summary>Area (m2, by the triangles' centres and corners) of the ground that lies above an up-facing rock surface.</summary>
        static float OverArea(Soup s, RockTop rock)
        {
            float sum = 0f;
            for (int i = 0; i < s.T.Count; i += 3)
            {
                Vector3 a = s.P[s.T[i]], b = s.P[s.T[i + 1]], c = s.P[s.T[i + 2]]; var g = (a + b + c) / 3f;
                if (!rock.Top(g.x, g.z, out float ry) || g.y <= ry + 0.03f || g.y >= ry + GapFull) continue;   // the THIN cover only (under GapFull): where planes and teeth come from
                var cr = Vector3.Cross(b - a, c - a); sum += 0.5f * Mathf.Abs(cr.y);
            }
            return sum;
        }

        public static string Revert()
        {
            var sc = EditorSceneManager.GetActiveScene();
            if (sc.name != OzWinter.Scene) return "open " + OzWinter.Scene + " first (open: " + sc.name + ")";
            var rec = ReadRecord(); int n = 0;
            foreach (var mf in Object.FindObjectsByType<MeshFilter>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (!mf.sharedMesh || !mf.sharedMesh.name.EndsWith(Suffix)) continue;
                if (!rec.TryGetValue(GoPath(mf.transform), out var a)) continue;
                var m = LoadMesh(a[1], a[2]); if (!m) continue;
                mf.sharedMesh = m; EditorUtility.SetDirty(mf);
                var mc = mf.GetComponent<MeshCollider>(); if (mc) { mc.sharedMesh = null; mc.sharedMesh = m; }
                n++;
            }
            if (n > 0) { EditorSceneManager.MarkSceneDirty(sc); EditorSceneManager.SaveScene(sc); }
            return n + " outer ground meshes put back to their sources" + (n > 0 ? "; scene saved" : "");
        }
    }
}

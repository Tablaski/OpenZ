// OpenZ (GPL-3.0)
// CAUSE, measured by readback in Play (round 4): the rendered map ground TER_Ground is the FBX mesh and has no riser of its own. The stairs
// are the OUTER GROUND (OUT3_Ground_*, role 1) standing 0.15-0.51 m OVER the map ground and the floor patch inside the map ground's
// tile-stepped holes on land, where the round 4 soft band is off (his place, world x 115-127 z -5.5: outer 0.51, map 0.00): the map
// ground's tile-stepped hole border cuts the outer ground's rise, so the rise shows as a riser with tile steps.
// CURE (menu 15c, after 15 and before 17; re-runnable from the recorded sources; 15d takes it back): every outer ground vertex inside the
// map that stands more than Over (3 cm) over the map ground at the nearest hole border (within Reach + 1 m of it, or under the map ground
// itself) is LOWERED to Under (3 cm) under that border height, easing back to its own height over Reach (3 m) into the hole, and fading
// out over the last EdgeFade (1.5 m) to the map's outer edge (nothing moves outside the map). Never raised. Band-on places change too, but
// there the shader lays the outer ground to the band's height anyway (weight 1), so only the band-off pockets change on screen.
// Output: Assets/OpenZ/Models/Environment/L10/Clip/Rim/<source>_mapunder_u2b.asset; sources in Clip/Rim/outer_mapunder_sources.txt.
// Switch MapUnderOn (false = the menu changes nothing). Preview() writes nothing and gives the numbers.
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace OpenZ.EditorTools
{
    public static class OzL10OuterGroundUnderMap
    {
        public static bool MapUnderOn = true;
        public static float Over = 0.03f, Under = 0.03f, Reach = 3f, EdgeFade = 1.5f, MaxDrop = 0.6f;
        const string Dir = "Assets/OpenZ/Models/Environment/L10/Clip/Rim";
        const string Record = Dir + "/outer_mapunder_sources.txt";
        const string Suffix = "_mapunder_u2b";
        const float CS = 0.25f, X0 = -4f, Z0 = -224f; const int W = 752, H = 912;   // x -4..184, z -224..4

        [MenuItem("OpenZ/L10 The Wall/15c Rim: outer ground never over the map ground at its holes (kit l10_polish_life)")]
        public static void Menu() => Debug.Log("[OpenZ] L10 outer ground under the map ground (kit l10_polish_life): " + Run());
        [MenuItem("OpenZ/L10 The Wall/15d Rim: put back the outer ground of before menu 15c (kit l10_polish_life)")]
        public static void RevertMenu() => Debug.Log("[OpenZ] L10 outer ground 15c revert (kit l10_polish_life): " + Revert());

        static string GoPath(Transform t) { var s = t.name; while (t.parent) { t = t.parent; s = t.name + "/" + s; } return s; }
        static bool IsGround(MeshFilter mf) { var r = mf.GetComponent<MeshRenderer>(); return mf.gameObject.name.StartsWith("OUT3_Ground_") && !mf.gameObject.name.Contains("_Far") && r && r.sharedMaterial && r.sharedMaterial.name == "M_L10_SnowOuter"; }
        static float Ein(float x, float z) => Mathf.Min(Mathf.Min(x, 180f - x), Mathf.Min(z + 220f, -z));
        static int Cell(float x, float z) { int i = Mathf.FloorToInt((x - X0) / CS), j = Mathf.FloorToInt((z - Z0) / CS); return (i < 0 || j < 0 || i >= W || j >= H) ? -1 : j * W + i; }

        static Dictionary<string, string[]> ReadRecord()
        {
            var rec = new Dictionary<string, string[]>();
            if (File.Exists(Record)) foreach (var l in File.ReadAllLines(Record)) { var a = l.Split('|'); if (a.Length == 3) rec[a[0]] = a; }
            return rec;
        }
        static Mesh LoadMesh(string path, string name) => AssetDatabase.LoadAllAssetsAtPath(path).OfType<Mesh>().FirstOrDefault(m => m.name == name);
        static Mesh SourceOf(MeshFilter mf, Dictionary<string, string[]> rec)
        {
            var cur = mf.sharedMesh; if (!cur) return null; string p = GoPath(mf.transform);
            if (cur.name.EndsWith(Suffix)) return rec.TryGetValue(p, out var a) ? LoadMesh(a[1], a[2]) : null;
            string ap = AssetDatabase.GetAssetPath(cur); if (string.IsNullOrEmpty(ap)) return null;
            rec[p] = new[] { p, ap, cur.name }; return cur;
        }

        /// <summary>Rasterise world triangles into the grid (the highest surface per cell).</summary>
        static void Raster(float[] g, Vector3[] v, int[] t)
        {
            for (int i = 0; i < t.Length; i += 3)
            {
                Vector3 a = v[t[i]], b = v[t[i + 1]], c = v[t[i + 2]];
                int i0 = Mathf.FloorToInt((Mathf.Min(a.x, Mathf.Min(b.x, c.x)) - X0) / CS), i1 = Mathf.FloorToInt((Mathf.Max(a.x, Mathf.Max(b.x, c.x)) - X0) / CS);
                int j0 = Mathf.FloorToInt((Mathf.Min(a.z, Mathf.Min(b.z, c.z)) - Z0) / CS), j1 = Mathf.FloorToInt((Mathf.Max(a.z, Mathf.Max(b.z, c.z)) - Z0) / CS);
                i0 = Mathf.Max(i0, 0); j0 = Mathf.Max(j0, 0); i1 = Mathf.Min(i1, W - 1); j1 = Mathf.Min(j1, H - 1);
                float d = (b.z - c.z) * (a.x - c.x) + (c.x - b.x) * (a.z - c.z); if (Mathf.Abs(d) < 1e-9f) continue;
                for (int j = j0; j <= j1; j++) for (int k = i0; k <= i1; k++)
                {
                    float px = X0 + (k + 0.5f) * CS, pz = Z0 + (j + 0.5f) * CS;
                    float l1 = ((b.z - c.z) * (px - c.x) + (c.x - b.x) * (pz - c.z)) / d, l2 = ((c.z - a.z) * (px - c.x) + (a.x - c.x) * (pz - c.z)) / d, l3 = 1f - l1 - l2;
                    if (l1 < -1e-4f || l2 < -1e-4f || l3 < -1e-4f) continue;
                    float y = l1 * a.y + l2 * b.y + l3 * c.y; int q = j * W + k; if (float.IsNaN(g[q]) || y > g[q]) g[q] = y;
                }
            }
        }
        static float[] NewGrid() { var g = new float[W * H]; for (int i = 0; i < g.Length; i++) g[i] = float.NaN; return g; }
        static Vector3[] World(MeshFilter mf, Mesh m) { var M = mf.transform.localToWorldMatrix; var v = m.vertices; for (int i = 0; i < v.Length; i++) v[i] = M.MultiplyPoint3x4(v[i]); return v; }

        sealed class MapGround { public float[] h; public int[] src; public float[] dist; }
        static MapGround Map(out string why)
        {
            why = null; var ter = Object.FindObjectsByType<MeshFilter>(FindObjectsSortMode.None).FirstOrDefault(f => f.name == "TER_Ground");
            if (!ter || !ter.sharedMesh) { why = "no TER_Ground"; return null; }
            var mg = new MapGround { h = NewGrid(), src = new int[W * H], dist = new float[W * H] };
            Raster(mg.h, World(ter, ter.sharedMesh), ter.sharedMesh.triangles);
            // nearest map-ground cell for every hole cell inside the map, up to Reach + 1 m (BFS from the hole border; Euclidean to the carried source)
            var q = new Queue<int>(); float lim = Reach + 1f;
            for (int c = 0; c < mg.src.Length; c++) { mg.src[c] = -1; mg.dist[c] = float.MaxValue; if (!float.IsNaN(mg.h[c])) { mg.src[c] = c; mg.dist[c] = 0f; } }
            for (int c = 0; c < mg.src.Length; c++) if (mg.src[c] == c) { int i = c % W, j = c / W; bool edge = false; for (int dj = -1; dj <= 1 && !edge; dj++) for (int di = -1; di <= 1; di++) { int ii = i + di, jj = j + dj; if (ii < 0 || jj < 0 || ii >= W || jj >= H) continue; if (float.IsNaN(mg.h[jj * W + ii])) { edge = true; break; } } if (edge) q.Enqueue(c); }
            while (q.Count > 0)
            {
                int c = q.Dequeue(); int i = c % W, j = c / W, s = mg.src[c]; int si = s % W, sj = s / W;
                for (int dj = -1; dj <= 1; dj++) for (int di = -1; di <= 1; di++)
                {
                    int ii = i + di, jj = j + dj; if (ii < 0 || jj < 0 || ii >= W || jj >= H) continue; int n = jj * W + ii;
                    if (!float.IsNaN(mg.h[n])) continue;
                    float dd = Mathf.Sqrt((ii - si) * (ii - si) + (jj - sj) * (jj - sj)) * CS; if (dd > lim || dd >= mg.dist[n] - 1e-4f) continue;
                    mg.dist[n] = dd; mg.src[n] = s; q.Enqueue(n);
                }
            }
            return mg;
        }

        /// <summary>The lowered height of one outer vertex (world), or its own height.</summary>
        static float Want(MapGround mg, Vector3 p)
        {
            float ein = Ein(p.x, p.z); if (ein <= 0f) return p.y;
            int c = Cell(p.x, p.z); if (c < 0 || mg.src[c] < 0) return p.y;
            float hb = mg.h[mg.src[c]], d = mg.dist[c]; if (p.y - hb <= Over || d > Reach) return p.y;
            float y = Mathf.Lerp(hb - Under, p.y, Mathf.SmoothStep(0f, 1f, d / Reach));
            float fe = Mathf.SmoothStep(0f, 1f, ein / EdgeFade);
            y = p.y - Mathf.Min((p.y - y) * fe, MaxDrop);   // MaxDrop: a rock foot buried in the outer ground is never laid bare
            return y < p.y ? y : p.y;
        }

        /// <summary>Hole border cells (map ground cells next to a hole, inside the map, 2 m inside the edge or more) where the outer ground
        /// one cell into the hole stands more than 5 cm over the border height. Returns metres (cells x 0.25).</summary>
        static float BorderOver(MapGround mg, float[] outer, float x0, float x1, float z0, float z1)
        {
            int n = 0;
            for (int c = 0; c < mg.h.Length; c++)
            {
                if (float.IsNaN(mg.h[c])) continue; int i = c % W, j = c / W; float x = X0 + (i + 0.5f) * CS, z = Z0 + (j + 0.5f) * CS;
                if (x < x0 || x > x1 || z < z0 || z > z1 || Ein(x, z) < 0.5f) continue;
                bool hit = false;
                for (int k = 0; k < 4 && !hit; k++) { int ii = i + (k == 0 ? 1 : k == 1 ? -1 : 0), jj = j + (k == 2 ? 1 : k == 3 ? -1 : 0); if (ii < 0 || jj < 0 || ii >= W || jj >= H) continue; int nb = jj * W + ii; if (float.IsNaN(mg.h[nb]) && !float.IsNaN(outer[nb]) && outer[nb] - mg.h[c] > 0.05f) hit = true; }
                if (hit) n++;
            }
            return n * CS;
        }

        static string Work(bool write)
        {
            var sc = EditorSceneManager.GetActiveScene();
            if (sc.name != OzWinter.Scene) return "open " + OzWinter.Scene + " first (open: " + sc.name + ")";
            if (!MapUnderOn) return "MapUnderOn is false: nothing changed";
            var mg = Map(out var why); if (mg == null) return why;
            var rec = ReadRecord();
            var grounds = Object.FindObjectsByType<MeshFilter>(FindObjectsInactive.Exclude, FindObjectsSortMode.None).Where(IsGround).OrderBy(f => f.gameObject.name).ToList();
            var before = NewGrid(); var after = NewGrid(); int moved = 0, deep = 0, nMesh = 0; float maxDrop = 0f; var notes = new List<string>();
            var made = new List<(MeshFilter mf, Mesh src, Vector3[] w)>();
            foreach (var mf in grounds)
            {
                var src = SourceOf(mf, rec); if (!src) { notes.Add(mf.name + ": SOURCE MISSING"); continue; }
                var w = World(mf, src); var t = src.triangles; Raster(before, w, t);
                var nw = (Vector3[])w.Clone();
                for (int i = 0; i < nw.Length; i++) { float y = Want(mg, nw[i]); float drop = nw[i].y - y; if (drop > 1e-4f) { moved++; maxDrop = Mathf.Max(maxDrop, drop); if (drop > 0.3f) deep++; nw[i].y = y; } }
                Raster(after, nw, t); made.Add((mf, src, nw));
            }
            float allB = BorderOver(mg, before, -1, 181, -221, 1), allA = BorderOver(mg, after, -1, 181, -221, 1);
            float hisB = BorderOver(mg, before, 105, 145, -12, 0), hisA = BorderOver(mg, after, 105, 145, -12, 0);
            float eB = BorderOver(mg, before, 160, 180, -32, -14), eA = BorderOver(mg, after, 160, 180, -32, -14);
            float wB = BorderOver(mg, before, 0, 30, -95, -45), wA = BorderOver(mg, after, 0, 30, -95, -45);
            string nums = $"hole borders with the outer ground over the map ground by more than 5 cm: whole rim {allB:0} m -> {allA:0} m; his 67,2 N box (x 105-145, z -12..0) {hisB:0.0} -> {hisA:0.0} m; E79,10 box (x 160-180, z -32..-14) {eB:0.0} -> {eA:0.0} m; west 10,26-10,42 box {wB:0.0} -> {wA:0.0} m; outer vertices lowered {moved}, most {maxDrop:0.00} m, lowered more than 0.3 m {deep}";
            if (!write) return "PREVIEW (nothing written): " + nums + (notes.Count > 0 ? "; " + string.Join("; ", notes) : "");
            Directory.CreateDirectory(Dir);
            foreach (var (mf, src, nw) in made)
            {
                var Mi = mf.transform.worldToLocalMatrix; var loc = new Vector3[nw.Length]; for (int i = 0; i < loc.Length; i++) loc[i] = Mi.MultiplyPoint3x4(nw[i]);
                var m = Object.Instantiate(src); m.vertices = loc; m.RecalculateNormals(); m.RecalculateTangents(); m.RecalculateBounds();
                string name = src.name + Suffix, path = $"{Dir}/{name}.asset"; m.name = name;
                var old = AssetDatabase.LoadAssetAtPath<Mesh>(path);
                if (old) { EditorUtility.CopySerialized(m, old); old.name = name; EditorUtility.SetDirty(old); Object.DestroyImmediate(m); m = old; } else AssetDatabase.CreateAsset(m, path);
                mf.sharedMesh = m; EditorUtility.SetDirty(mf);
                var mc = mf.GetComponent<MeshCollider>(); if (mc) { mc.sharedMesh = null; mc.sharedMesh = m; EditorUtility.SetDirty(mc); }
                nMesh++;
            }
            File.WriteAllLines(Record, rec.Values.Select(a => string.Join("|", a)));
            AssetDatabase.SaveAssets(); AssetDatabase.Refresh();
            EditorSceneManager.MarkSceneDirty(sc); EditorSceneManager.SaveScene(sc);
            return $"{nMesh} outer ground meshes written; " + nums + "; scene saved" + (notes.Count > 0 ? "; " + string.Join("; ", notes) : "");
        }

        public static string Preview() => Work(false);
        public static string Run() => Work(true);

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
            return n + " outer ground meshes put back to their sources (menu 15's)" + (n > 0 ? "; scene saved" : "");
        }
    }
}

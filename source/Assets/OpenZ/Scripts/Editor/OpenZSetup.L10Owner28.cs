                                                                                                                                            
                                                                                                                                              
                                                                                                                                            
                                                  
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace OpenZ.EditorTools
{
    public static partial class OpenZSetup
    {
        public static string L10Owner28Robots()
        {
            var scene = EditorSceneManager.GetActiveScene();
            if (scene.name != "L10_TheWall") return "open L10_TheWall first (now: " + scene.name + ")";
            string a = OpenZBS01.SwapScene();
            string b = "";
            try { b = OpenZRobotsV3.SwapLasers(); } catch (System.Exception e) { b = "laser swap: " + e.Message; }
            EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
            string msg = "[OpenZ] L10 start robots (kit l10_owner28): " + a + "; " + b;
            Debug.Log(msg);
            return msg;
        }

        [MenuItem("OpenZ/L10 The Wall/11 Start robots: BS-01 models (owner 28 Nov)")]
        public static void L10Owner28RobotsMenu() => L10Owner28Robots();

                                                                                                                                         
        // triangles that leave the rock through a side face). A rim snow triangle is dropped when it is steep (its normal more than 60 degrees
        // from up), its middle lies OUTSIDE the nearest (bent) rim rock face by more than 0.3 m and within 3 m of it: a white shard standing
        // out of a basalt side wall. Flat snow on ledges and tops, and snow draped on the rock (under 0.3 m), stay. Called at the end of
        // menu 6e's stick (so menus 2 / 6 / 6c / 6e keep it) and by menu 11. Switch L10Owner28ShardsOn.
        public static bool L10Owner28ShardsOn = true;
        public static int L10Owner28ShardsDropped;

        public static string L10Owner28DropShards(GameObject root)
        {
            if (!L10Owner28ShardsOn || !root) return "shards: off";
            var P = new System.Collections.Generic.List<Vector3>(); var T = new System.Collections.Generic.List<int>();
            foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true))
            {
                if (!mf.sharedMesh || !(mf.name.StartsWith("CLF3_Rock_") || mf.name.StartsWith("OUT3_Rock_"))) continue;
                var M = mf.transform.localToWorldMatrix; int o = P.Count;
                foreach (var v in mf.sharedMesh.vertices) P.Add(M.MultiplyPoint3x4(v));
                foreach (var i in mf.sharedMesh.triangles) T.Add(o + i);
            }
            if (T.Count == 0) return "shards: no rim rock";
            const float Cell = 2f, Reach = 3f;
            var grid = new System.Collections.Generic.Dictionary<long, System.Collections.Generic.List<int>>();
            System.Func<int, int, long> Key = (x, z) => ((long)x << 32) ^ (uint)z;
            for (int t = 0; t < T.Count; t += 3)
            {
                Vector3 a = P[T[t]], b = P[T[t + 1]], c = P[T[t + 2]];
                int x0 = Mathf.FloorToInt((Mathf.Min(a.x, Mathf.Min(b.x, c.x)) - Reach) / Cell), x1 = Mathf.FloorToInt((Mathf.Max(a.x, Mathf.Max(b.x, c.x)) + Reach) / Cell);
                int z0 = Mathf.FloorToInt((Mathf.Min(a.z, Mathf.Min(b.z, c.z)) - Reach) / Cell), z1 = Mathf.FloorToInt((Mathf.Max(a.z, Mathf.Max(b.z, c.z)) + Reach) / Cell);
                for (int x = x0; x <= x1; x++) for (int z = z0; z <= z1; z++)
                    { long k = Key(x, z); System.Collections.Generic.List<int> l; if (!grid.TryGetValue(k, out l)) grid[k] = l = new System.Collections.Generic.List<int>(); l.Add(t); }
            }
            int meshes = 0, dropped = 0, kept = 0;
            foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true))
            {
                var m = mf.sharedMesh;
                if (!m || !(mf.name.StartsWith("CLF3_Snow_") || mf.name.StartsWith("OUT3_Snow_") || mf.name.StartsWith("L10_EastSaddle"))) continue;
                if (!m.name.EndsWith("_u2b")) continue;                                                   // only the scene's own bent copies, never a source model
                var M = mf.transform.localToWorldMatrix; var v = m.vertices;
                var W = new Vector3[v.Length]; for (int i = 0; i < v.Length; i++) W[i] = M.MultiplyPoint3x4(v[i]);
                bool any = false;
                for (int sub = 0; sub < m.subMeshCount; sub++)
                {
                    var tri = m.GetTriangles(sub); var keep = new System.Collections.Generic.List<int>(tri.Length);
                    for (int t = 0; t < tri.Length; t += 3)
                    {
                        Vector3 a = W[tri[t]], b = W[tri[t + 1]], c = W[tri[t + 2]];
                        var n = Vector3.Cross(b - a, c - a); bool drop = false;
                        if (n.sqrMagnitude > 1e-10f && Mathf.Abs(n.normalized.y) < 0.5f)
                        {
                            var cen = (a + b + c) / 3f; System.Collections.Generic.List<int> cand;
                            if (grid.TryGetValue(Key(Mathf.FloorToInt(cen.x / Cell), Mathf.FloorToInt(cen.z / Cell)), out cand))
                            {
                                float best = float.MaxValue; Vector3 bq = Vector3.zero, bn = Vector3.zero;
                                foreach (int rt in cand)
                                {
                                    Vector3 ra = P[T[rt]], rb = P[T[rt + 1]], rc = P[T[rt + 2]];
                                    var q = L10O28Closest(cen, ra, rb, rc); float d = (cen - q).sqrMagnitude;
                                    if (d < best) { best = d; bq = q; bn = Vector3.Cross(rb - ra, rc - ra); }
                                }
                                float dist = Mathf.Sqrt(best);
                                if (dist > 0.3f && dist < Reach && bn.sqrMagnitude > 1e-10f && Vector3.Dot(cen - bq, bn) > 0f) drop = true;
                            }
                        }
                        if (drop) { dropped++; any = true; } else { keep.Add(tri[t]); keep.Add(tri[t + 1]); keep.Add(tri[t + 2]); kept++; }
                    }
                    if (keep.Count != tri.Length) m.SetTriangles(keep, sub);
                }
                if (any) { EditorUtility.SetDirty(m); meshes++; var mc = mf.GetComponent<MeshCollider>(); if (mc) { mc.sharedMesh = null; mc.sharedMesh = m; } }
            }
            AssetDatabase.SaveAssets();
            L10Owner28ShardsDropped = dropped;
            return $"shards: {dropped} steep snow triangles standing out of the rim rock dropped ({kept} kept) in {meshes} meshes";
        }

        static Vector3 L10O28Closest(Vector3 p, Vector3 a, Vector3 b, Vector3 c)
        {
            Vector3 ab = b - a, ac = c - a, ap = p - a;
            float d1 = Vector3.Dot(ab, ap), d2 = Vector3.Dot(ac, ap); if (d1 <= 0f && d2 <= 0f) return a;
            Vector3 bp = p - b; float d3 = Vector3.Dot(ab, bp), d4 = Vector3.Dot(ac, bp); if (d3 >= 0f && d4 <= d3) return b;
            float vc = d1 * d4 - d3 * d2; if (vc <= 0f && d1 >= 0f && d3 <= 0f) return a + ab * (d1 / (d1 - d3));
            Vector3 cp = p - c; float d5 = Vector3.Dot(ab, cp), d6 = Vector3.Dot(ac, cp); if (d6 >= 0f && d5 <= d6) return c;
            float vb = d5 * d2 - d1 * d6; if (vb <= 0f && d2 >= 0f && d6 <= 0f) return a + ac * (d2 / (d2 - d6));
            float va = d3 * d6 - d5 * d4; if (va <= 0f && (d4 - d3) >= 0f && (d5 - d6) >= 0f) return b + (c - b) * ((d4 - d3) / ((d4 - d3) + (d5 - d6)));
            float den = 1f / (va + vb + vc); return a + ab * (vb * den) + ac * (vc * den);
        }

        [MenuItem("OpenZ/L10 The Wall/11b Rim: drop snow shards standing out of the rock (owner 28 Nov)")]
        public static void L10Owner28ShardsMenu()
        {
            var sc = EditorSceneManager.GetActiveScene(); var root = GameObject.Find("L10_Outer");
            string r = "[OpenZ] L10 rim (kit l10_owner28) " + L10Owner28DropShards(root);
            EditorSceneManager.MarkSceneDirty(sc); EditorSceneManager.SaveScene(sc); Debug.Log(r);
        }
    }
}

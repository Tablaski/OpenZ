                                                                                                                                      
                                                                                                                         
                                                                                                                                        
                                                                                                                                      
                                                                                                                                           
                                                                                                                                         
                                                                                                                                           
                                                                                                                                           
                                                                                                                                         
                                                                                                                                    
                                                                                  
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace OpenZ.EditorTools
{
    public static partial class OpenZSetup
    {
        /// <summary>Kit l10_u2 round 5: rim snow carried by the bent rock under it, and normals recomputed (on).</summary>
        public static bool L10U2eStickOn = true;
        const float L10U2eReach = 1.6f, L10U2eFull = 0.9f, L10U2eCell = 2f;

        [MenuItem("OpenZ/L10 The Wall/6e U2e: rim snow kept on the bent rim rocks (no stray shards)")]
        public static string L10PlaceU2e()
        {
            var sc = EditorSceneManager.GetActiveScene();
            if (sc.name != OzWinter.Scene) { string why = "[OpenZ] L10 U2e: open " + OzWinter.Scene + " first (open: " + sc.name + ")"; Debug.LogError(why); return why; }
            var root = GameObject.Find("L10_Outer");
            string r = "[OpenZ] L10 U2e " + (root ? L10U2eStick(root) : "no L10_Outer (menu 4 first)");
            EditorSceneManager.MarkSceneDirty(sc); EditorSceneManager.SaveScene(sc);
            Debug.Log(r); return r;
        }

        static bool L10U2eRock(string n) => n.StartsWith("CLF3_Rock_") || n.StartsWith("OUT3_Rock_");
        static bool L10U2eSnow(string n) => n.StartsWith("CLF3_Snow_") || n.StartsWith("OUT3_Snow_") || n.StartsWith("L10_EastSaddle");

        /// <summary>Called by menu 6's bend after every mesh is bent (and by menu 6e).</summary>
        static string L10U2eStick(GameObject root)
        {
            if (!L10U2eStickOn) return "stick: off (L10U2eStickOn)";
            string recPath = $"{L10ClipU2b}/u2b_sources.txt";
            if (!File.Exists(recPath)) return "stick: no " + recPath;
            var rec = new Dictionary<string, string[]>();
            foreach (var l in File.ReadAllLines(recPath)) { var a = l.Split('|'); if (a.Length >= 4 && a[0] == "M") rec[a[1]] = a; }
            Mesh Source(Transform t, Mesh cur)
            {
                if (!cur.name.EndsWith("_u2b")) return cur;
                if (!rec.TryGetValue(L10Path(t), out var a)) return null;
                return AssetDatabase.LoadAllAssetsAtPath(a[2]).OfType<Mesh>().FirstOrDefault(m => m.name == a[3]);
            }

            // the rock triangles, unbent (A) and bent (B), in world space, in a 2 m grid over x / z
            var A = new List<Vector3>(); var B = new List<Vector3>(); var tris = new List<int>();
            var rocks = new List<MeshFilter>();
            foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true))
            {
                if (!mf.sharedMesh || !L10U2eRock(mf.name)) continue;
                var src = Source(mf.transform, mf.sharedMesh); if (!src || src.vertexCount != mf.sharedMesh.vertexCount) continue;
                var M = mf.transform.localToWorldMatrix; int o = A.Count;
                foreach (var v in src.vertices) A.Add(M.MultiplyPoint3x4(v));
                foreach (var v in mf.sharedMesh.vertices) B.Add(M.MultiplyPoint3x4(v));
                foreach (var i in src.triangles) tris.Add(o + i);
                rocks.Add(mf);
            }
            if (tris.Count == 0) return "stick: no bent rim rock";
            var grid = new Dictionary<long, List<int>>();
            long Key(int x, int z) => ((long)x << 32) ^ (uint)z;
            for (int t = 0; t < tris.Count; t += 3)
            {
                Vector3 a = A[tris[t]], b = A[tris[t + 1]], c = A[tris[t + 2]];
                int x0 = Mathf.FloorToInt((Mathf.Min(a.x, Mathf.Min(b.x, c.x)) - L10U2eReach) / L10U2eCell), x1 = Mathf.FloorToInt((Mathf.Max(a.x, Mathf.Max(b.x, c.x)) + L10U2eReach) / L10U2eCell);
                int z0 = Mathf.FloorToInt((Mathf.Min(a.z, Mathf.Min(b.z, c.z)) - L10U2eReach) / L10U2eCell), z1 = Mathf.FloorToInt((Mathf.Max(a.z, Mathf.Max(b.z, c.z)) + L10U2eReach) / L10U2eCell);
                for (int x = x0; x <= x1; x++) for (int z = z0; z <= z1; z++)
                    { long k = Key(x, z); if (!grid.TryGetValue(k, out var lst)) grid[k] = lst = new List<int>(); lst.Add(t); }
            }

            int meshes = 0, carried = 0, blended = 0; float maxFix = 0f;
            foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true))
            {
                if (!mf.sharedMesh || !L10U2eSnow(mf.name) || !mf.sharedMesh.name.EndsWith("_u2b")) continue;
                var bent = mf.sharedMesh; var src = Source(mf.transform, bent);
                if (!src || src.vertexCount != bent.vertexCount) continue;
                var M = mf.transform.localToWorldMatrix; var Mi = mf.transform.worldToLocalMatrix;
                var sv = src.vertices; var bv = bent.vertices;
                for (int i = 0; i < sv.Length; i++)
                {
                    var p = M.MultiplyPoint3x4(sv[i]);
                    if (!grid.TryGetValue(Key(Mathf.FloorToInt(p.x / L10U2eCell), Mathf.FloorToInt(p.z / L10U2eCell)), out var cand)) continue;
                    float best = float.MaxValue; int bt = -1; Vector3 bq = Vector3.zero, bbc = Vector3.zero;
                    foreach (int t in cand)
                    {
                        var q = L10U2eClosest(p, A[tris[t]], A[tris[t + 1]], A[tris[t + 2]], out var bc);
                        float d = (p - q).sqrMagnitude; if (d < best) { best = d; bt = t; bq = q; bbc = bc; }
                    }
                    float dist = Mathf.Sqrt(best);
                    if (bt < 0 || dist >= L10U2eReach) continue;
                    Vector3 a0 = A[tris[bt]], b0 = A[tris[bt + 1]], c0 = A[tris[bt + 2]], a1 = B[tris[bt]], b1 = B[tris[bt + 1]], c1 = B[tris[bt + 2]];
                    var n0 = Vector3.Cross(b0 - a0, c0 - a0); var n1 = Vector3.Cross(b1 - a1, c1 - a1);
                    if (n0.sqrMagnitude < 1e-10f || n1.sqrMagnitude < 1e-10f) continue;
                    var q1 = a1 * bbc.x + b1 * bbc.y + c1 * bbc.z;
                    var p1 = q1 + Quaternion.FromToRotation(n0.normalized, n1.normalized) * (p - bq);   // the offset turns with the triangle
                    float w = 1f - L10Ss(L10U2eFull, L10U2eReach, dist);
                    var cur = M.MultiplyPoint3x4(bv[i]);
                    var fin = Vector3.Lerp(cur, p1, w);
                    maxFix = Mathf.Max(maxFix, (fin - cur).magnitude);
                    bv[i] = Mi.MultiplyPoint3x4(fin);
                    if (w > 0.999f) carried++; else blended++;
                }
                bent.vertices = bv;
                L10U2eNormals(bent, src);
                EditorUtility.SetDirty(bent); meshes++;
                var mc = mf.GetComponent<MeshCollider>(); if (mc) { mc.sharedMesh = null; mc.sharedMesh = bent; }
            }
            int rn = 0;
            foreach (var mf in rocks)
            {
                if (!mf.sharedMesh.name.EndsWith("_u2b")) continue;
                var src = Source(mf.transform, mf.sharedMesh); if (!src) continue;
                L10U2eNormals(mf.sharedMesh, src); EditorUtility.SetDirty(mf.sharedMesh); rn++;
            }
            AssetDatabase.SaveAssets();
            Debug.Log("[OpenZ] L10 rim (kit l10_owner28) " + L10Owner28DropShards(root));   // 1.6 kit l10_owner28: no snow shards out of the rock
            return $"stick: {meshes} snow meshes, {carried} vertices carried by the bent rock + {blended} blended (largest correction {maxFix:0.00} m); normals recomputed on {meshes} snow + {rn} rock meshes";
        }

        /// <summary>Closest point on triangle abc to p (Ericson), with its barycentric weights.</summary>
        static Vector3 L10U2eClosest(Vector3 p, Vector3 a, Vector3 b, Vector3 c, out Vector3 bc)
        {
            Vector3 ab = b - a, ac = c - a, ap = p - a;
            float d1 = Vector3.Dot(ab, ap), d2 = Vector3.Dot(ac, ap);
            if (d1 <= 0f && d2 <= 0f) { bc = new Vector3(1, 0, 0); return a; }
            Vector3 bp = p - b; float d3 = Vector3.Dot(ab, bp), d4 = Vector3.Dot(ac, bp);
            if (d3 >= 0f && d4 <= d3) { bc = new Vector3(0, 1, 0); return b; }
            float vc = d1 * d4 - d3 * d2;
            if (vc <= 0f && d1 >= 0f && d3 <= 0f) { float v = d1 / (d1 - d3); bc = new Vector3(1 - v, v, 0); return a + v * ab; }
            Vector3 cp = p - c; float d5 = Vector3.Dot(ab, cp), d6 = Vector3.Dot(ac, cp);
            if (d6 >= 0f && d5 <= d6) { bc = new Vector3(0, 0, 1); return c; }
            float vb = d5 * d2 - d1 * d6;
            if (vb <= 0f && d2 >= 0f && d6 <= 0f) { float w = d2 / (d2 - d6); bc = new Vector3(1 - w, 0, w); return a + w * ac; }
            float va = d3 * d6 - d5 * d4;
            if (va <= 0f && (d4 - d3) >= 0f && (d5 - d6) >= 0f) { float w = (d4 - d3) / ((d4 - d3) + (d5 - d6)); bc = new Vector3(0, 1 - w, w); return b + w * (c - b); }
            float den = 1f / (va + vb + vc); float vv = vb * den, ww = vc * den;
            bc = new Vector3(1 - vv - ww, vv, ww); return a + ab * vv + ac * ww;
        }

        /// <summary>Normals of a bent mesh: area-weighted face normals summed over every vertex at the same place (UV seams stay smooth),
        /// a face counted only when it lies within 75 degrees of the vertex's own unbent normal (hard edges stay hard).</summary>
        static void L10U2eNormals(Mesh m, Mesh src)
        {
            var v = m.vertices; var t = m.triangles; var n0 = src.normals; bool has0 = n0 != null && n0.Length == v.Length;
            var fn = new Vector3[t.Length / 3];
            for (int i = 0; i < t.Length; i += 3) fn[i / 3] = Vector3.Cross(v[t[i + 1]] - v[t[i]], v[t[i + 2]] - v[t[i]]);
            var faces = new Dictionary<Vector3Int, List<int>>();
            Vector3Int Q(Vector3 p) => new Vector3Int(Mathf.RoundToInt(p.x * 1000f), Mathf.RoundToInt(p.y * 1000f), Mathf.RoundToInt(p.z * 1000f));
            for (int i = 0; i < t.Length; i++) { var k = Q(v[t[i]]); if (!faces.TryGetValue(k, out var l)) faces[k] = l = new List<int>(); l.Add(i / 3); }
            var nn = new Vector3[v.Length]; const float cosLimit = 0.2588f;   // 75 degrees
            for (int i = 0; i < v.Length; i++)
            {
                if (!faces.TryGetValue(Q(v[i]), out var l)) { nn[i] = has0 ? n0[i] : Vector3.up; continue; }
                Vector3 s = Vector3.zero;
                foreach (int f in l) { var d = fn[f]; if (!has0 || Vector3.Dot(d.normalized, n0[i]) > cosLimit) s += d; }
                nn[i] = s.sqrMagnitude > 1e-12f ? s.normalized : (has0 ? n0[i] : Vector3.up);
            }
            m.normals = nn; m.RecalculateTangents(); m.RecalculateBounds();
        }
    }
}

using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace OpenZ.EditorTools
{
                 
                                                                                                                                        
                                                                                                                                       
                                                                                                                                      
                                                                                                                                          
                  
    public static partial class OpenZSetup
    {
        const string L10FordsEdgeAsset = "Assets/OpenZ/Models/Environment/L10_ice_edge_fords.asset";

        [MenuItem("OpenZ/L10 The Wall/12 Ice = fords only: cut the ice edge (owner 28 Nov)")]
        public static void L10Owner28bFordsOnly() => Debug.Log("[OpenZ] L10 fords only (kit l10_owner28b): " + L10Owner28bCutEdge());

        public static string L10Owner28bCutEdge()
        {
            var scene = EditorSceneManager.GetActiveScene();
            if (scene.name != OzWinter.Scene) return "open L10_TheWall first";
            var ta = Resources.Load<TextAsset>("OpenZ/Maps/L10_grid");
            if (!ta) return "L10_grid missing";
            var mw = Regex.Match(ta.text, "\"width\": (\\d+)"); var mh = Regex.Match(ta.text, "\"height\": (\\d+)");
            var mi = Regex.Match(ta.text, "\"ice\": \\[([0-9, ]*)\\]");
            int w = int.Parse(mw.Groups[1].Value), h = int.Parse(mh.Groups[1].Value);
            var parts = mi.Groups[1].Value.Split(',');
            if (parts.Length != w * h) return "ice layer size " + parts.Length;
            var keep = new bool[w * h]; int kept = 0;
            for (int k = 0; k < parts.Length; k++) { int v = int.Parse(parts[k].Trim()); keep[k] = v == 2 || v == 3; if (keep[k]) kept++; }
            bool Near(Vector3 p)
            {
                int tx = Mathf.FloorToInt(p.x * 0.5f), ty = Mathf.FloorToInt(-p.z * 0.5f);
                for (int dy = -1; dy <= 1; dy++)
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        int x = tx + dx, y = ty + dy;
                        if (x >= 0 && y >= 0 && x < w && y < h && keep[y * w + x]) return true;
                    }
                return false;
            }
            var root = GameObject.Find("Environment/L10_IceEdge");
            if (!root) return $"ice layer {kept} ice tiles; no Environment/L10_IceEdge in the scene";
            int before = 0, after = 0, objs = 0;
            foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true))
            {
                var src = mf.sharedMesh; if (!src) continue;
                if (src.name.EndsWith("_fords")) { objs++; continue; }       // already cut
                var verts = src.vertices; var l2w = mf.transform.localToWorldMatrix;
                var cut = Object.Instantiate(src); cut.name = src.name + "_fords";
                for (int s = 0; s < src.subMeshCount; s++)
                {
                    var tri = src.GetTriangles(s); var keepT = new System.Collections.Generic.List<int>(tri.Length);
                    for (int t = 0; t < tri.Length; t += 3)
                    {
                        before++;
                        var c = l2w.MultiplyPoint3x4((verts[tri[t]] + verts[tri[t + 1]] + verts[tri[t + 2]]) / 3f);
                        if (!Near(c)) continue;
                        keepT.Add(tri[t]); keepT.Add(tri[t + 1]); keepT.Add(tri[t + 2]); after++;
                    }
                    cut.SetTriangles(keepT, s);
                }
                cut.RecalculateBounds();
                var old = AssetDatabase.LoadAssetAtPath<Mesh>(L10FordsEdgeAsset);
                if (old) AssetDatabase.DeleteAsset(L10FordsEdgeAsset);
                AssetDatabase.CreateAsset(cut, L10FordsEdgeAsset);
                mf.sharedMesh = cut; objs++;
            }
            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
            return $"ice layer {kept} ice tiles (fords + rim); ice edge triangles {before} -> {after} on {objs} mesh(es); scene saved";
        }

                                                                                                                                       
                                                                                             
                                                                                                                                                
                                                                                                                          
                                                                                                                                                
                                                                                                                                               
                                                                                                   
        [MenuItem("OpenZ/L10 The Wall/13 Job 14b: ice edge off + snow shells tops only (owner 28 Nov)")]
        public static void L10Owner28bJob14b() => Debug.Log("[OpenZ] L10 Job 14b (kit l10_owner28b): " + L10Owner28bJob14bRun());

        public static string L10Owner28bJob14bRun()
        {
            var scene = EditorSceneManager.GetActiveScene();
            if (scene.name != OzWinter.Scene) return "open L10_TheWall first";
            string edge = "no Environment/L10_IceEdge";
            var root = GameObject.Find("Environment/L10_IceEdge");
            if (root) { root.SetActive(false); edge = "Environment/L10_IceEdge switched off"; }
            const float cosMax = 0.6428f;   // cos 50 deg
            int shells = 0, before = 0, after = 0;
            foreach (var mr in Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (!mr.sharedMaterial || mr.sharedMaterial.name != "M_CliffV3_Snow_L10") continue;
                var mf = mr.GetComponent<MeshFilter>(); var src = mf ? mf.sharedMesh : null; if (!src) continue;
                if (src.name.EndsWith("_tops")) { shells++; continue; }   // already cut
                var l2w = mf.transform.localToWorldMatrix; var v = src.vertices; var n = src.normals; bool hasN = n != null && n.Length == v.Length;
                var cut = Object.Instantiate(src); cut.name = src.name + "_tops";
                for (int s = 0; s < src.subMeshCount; s++)
                {
                    var tri = src.GetTriangles(s); var keep = new System.Collections.Generic.List<int>(tri.Length);
                    for (int t = 0; t < tri.Length; t += 3)
                    {
                        before++;
                        Vector3 a = l2w.MultiplyPoint3x4(v[tri[t]]), b = l2w.MultiplyPoint3x4(v[tri[t + 1]]), c = l2w.MultiplyPoint3x4(v[tri[t + 2]]);
                        var fn = Vector3.Cross(b - a, c - a); if (fn.sqrMagnitude < 1e-12f) continue;
                        if (Mathf.Abs(fn.normalized.y) < cosMax) continue;   // a steep face (a flap down the wall)
                        if (hasN)
                        {
                            var vn = l2w.MultiplyVector(n[tri[t]] + n[tri[t + 1]] + n[tri[t + 2]]);
                            if (vn.sqrMagnitude > 1e-12f && vn.normalized.y < cosMax) continue;   // facing sideways or down
                        }
                        keep.Add(tri[t]); keep.Add(tri[t + 1]); keep.Add(tri[t + 2]); after++;
                    }
                    cut.SetTriangles(keep, s);
                }
                cut.RecalculateNormals(); cut.RecalculateBounds();
                var dir = System.IO.Path.GetDirectoryName(AssetDatabase.GetAssetPath(src)); if (string.IsNullOrEmpty(dir) || !dir.StartsWith("Assets")) dir = "Assets/OpenZ/Models/Environment/L10/Clip/U2b";
                var path = (dir + "/" + src.name + "_tops.asset").Replace('\\', '/');
                if (AssetDatabase.LoadAssetAtPath<Mesh>(path)) AssetDatabase.DeleteAsset(path);
                AssetDatabase.CreateAsset(cut, path);
                mf.sharedMesh = cut; shells++;
            }
            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
            return $"{edge}; snow shells {shells}, triangles {before} -> {after} (tops only); scene saved";
        }
    }
}

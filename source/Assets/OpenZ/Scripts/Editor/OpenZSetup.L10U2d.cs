                                                                                                                                        
                                                                                                                                          
                                                                                                                                          
                                                                                                                                         
                          
                                                                                                                                        
                                                                                                                                          
                                                                                                                                           
                                                                                                            
                                                                                                                              
                                                                                                       
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace OpenZ.EditorTools
{
    public static partial class OpenZSetup
    {
        const string L10TexU2d = L10Tex + "/U2d";
        static string L10U2dExport => Path.Combine(OpenZPaths.RepoRoot, "work", "staging", "v1_6", "kits", "l10_u2", "round4_u2d", "export");

        [MenuItem("OpenZ/L10 The Wall/6d U2d: map edge round 4 (soft edge band, outer ground under the map, snow on empty pads)")]
        public static string L10PlaceU2d()
        {
            var sc = EditorSceneManager.GetActiveScene();
            if (sc.name != OzWinter.Scene) { string why = "[OpenZ] L10 U2d: open " + OzWinter.Scene + " first (open: " + sc.name + ")"; Debug.LogError(why); return why; }
            Directory.CreateDirectory(L10TexU2d);
            string src = Path.Combine(L10U2dExport, "L10_edge_u2d.png"), dst = $"{L10TexU2d}/L10_edge_u2d.png";
            if (!File.Exists(src)) { string why = "[OpenZ] L10 U2d: kit picture missing: " + src; Debug.LogError(why); return why; }
            if (!File.Exists(dst) || !File.ReadAllBytes(src).SequenceEqual(File.ReadAllBytes(dst))) { File.Copy(src, dst, true); AssetDatabase.ImportAsset(dst, ImportAssetOptions.ForceUpdate); }
            var ti = (TextureImporter)AssetImporter.GetAtPath(dst);
            ti.textureType = TextureImporterType.Default; ti.sRGBTexture = false; ti.mipmapEnabled = false; ti.wrapMode = TextureWrapMode.Clamp;
            ti.filterMode = FilterMode.Bilinear; ti.textureCompression = TextureImporterCompression.Uncompressed; ti.npotScale = TextureImporterNPOTScale.None;
            ti.maxTextureSize = 4096; ti.isReadable = false; ti.SaveAndReimport();
            var edge = AssetDatabase.LoadAssetAtPath<Texture2D>(dst);
            string done = "";
            foreach (var mn in new[] { "M_L10_SnowMap", "M_L10_SnowOuter", "M_L10_SnowFloor" })   // + the floor patch over the cliff tiles (role 3)
            {
                var m = AssetDatabase.LoadAssetAtPath<Material>($"{L10Mats}/{mn}.mat");
                if (!m || !m.HasProperty("_EdgeTex")) { done += mn + " MISSING "; continue; }
                m.SetTexture("_EdgeTex", edge); m.SetFloat("_EdgeOn", 1f); EditorUtility.SetDirty(m); done += mn + " ";
            }
            AssetDatabase.SaveAssets();
            string fill = L10U2dWaterFill();
            OzL10Shores.Apply();
            EditorSceneManager.MarkSceneDirty(sc);
            EditorSceneManager.SaveScene(sc);
            string msg = $"[OpenZ] L10 U2d: edge band {edge.width}x{edge.height} on [{done.Trim()}]; {fill}; bed floor {OzL10Rim.BedFloorAlbedo} (on {OzL10Rim.BedFloor}), band on {OzL10Rim.EdgeBand}";
            Debug.Log(msg);
            return msg;
        }

                                                                                                                                                  
                                                                                                                                           
                                                                                                                                              
                                                                                                                                     
                                                                                           
        static string L10U2dWaterFill()
        {
            var wat = GameObject.Find("WAT_Water"); if (!wat) return "water fill: no WAT_Water";
            var wmf = wat.GetComponent<MeshFilter>(); var wmr = wat.GetComponent<MeshRenderer>(); if (!wmf || !wmr || !wmf.sharedMesh) return "water fill: WAT_Water has no mesh";
            var M = wat.transform.localToWorldMatrix; var v = wmf.sharedMesh.vertices; var tri = wmf.sharedMesh.triangles;
            const float C = 0.25f; int nx = Mathf.RoundToInt(180f / C), nz = Mathf.RoundToInt(220f / C);
            var cov = new bool[nx * nz]; var w = new Vector3[v.Length]; double ys = 0;
            for (int i = 0; i < v.Length; i++) { w[i] = M.MultiplyPoint3x4(v[i]); ys += w[i].y; }
            float wy = (float)(ys / Mathf.Max(1, v.Length));
            for (int t = 0; t + 2 < tri.Length; t += 3)
            {
                Vector3 a = w[tri[t]], b = w[tri[t + 1]], c = w[tri[t + 2]];
                int i0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.x, Mathf.Min(b.x, c.x)) / C)), i1 = Mathf.Min(nx - 1, Mathf.FloorToInt(Mathf.Max(a.x, Mathf.Max(b.x, c.x)) / C));
                int j0 = Mathf.Max(0, Mathf.FloorToInt(-Mathf.Max(a.z, Mathf.Max(b.z, c.z)) / C)), j1 = Mathf.Min(nz - 1, Mathf.FloorToInt(-Mathf.Min(a.z, Mathf.Min(b.z, c.z)) / C));
                for (int j = j0; j <= j1; j++)
                    for (int i = i0; i <= i1; i++)
                    {
                        float px = (i + 0.5f) * C, pz = -(j + 0.5f) * C;
                        float d1 = (px - b.x) * (a.z - b.z) - (a.x - b.x) * (pz - b.z), d2 = (px - c.x) * (b.z - c.z) - (b.x - c.x) * (pz - c.z), d3 = (px - a.x) * (c.z - a.z) - (c.x - a.x) * (pz - a.z);
                        bool neg = d1 < 0 || d2 < 0 || d3 < 0, pos = d1 > 0 || d2 > 0 || d3 > 0;
                        if (!(neg && pos)) cov[j * nx + i] = true;
                    }
            }
            string sp = Path.Combine(L10U2cExport, "L10_shore_u2c.png"); if (!File.Exists(sp)) return "water fill: no " + sp;
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false, true); tex.LoadImage(File.ReadAllBytes(sp));
            var verts = new System.Collections.Generic.List<Vector3>(); var idx = new System.Collections.Generic.List<int>(); int cells = 0;
            for (int j = 0; j < nz; j++)
            {
                int run = -1;
                for (int i = 0; i <= nx; i++)
                {
                    bool want = false;
                    if (i < nx && !cov[j * nx + i])
                    {
                        float px = (i + 0.5f) * C, pz = -(j + 0.5f) * C;
                        float sd = tex.GetPixelBilinear((px + 24f) / 228f, (pz + 244f) / 268f).r * 12f - 6f;
                        want = sd < 0.8f;
                    }
                    if (want) { cells++; if (run < 0) run = i; continue; }
                    if (run >= 0)
                    {
                        float x0 = run * C, x1 = i * C, z0 = -j * C, z1 = -(j + 1) * C; int k = verts.Count;
                        verts.Add(new Vector3(x0, wy, z0)); verts.Add(new Vector3(x1, wy, z0)); verts.Add(new Vector3(x1, wy, z1)); verts.Add(new Vector3(x0, wy, z1));
                        idx.Add(k); idx.Add(k + 1); idx.Add(k + 2); idx.Add(k); idx.Add(k + 2); idx.Add(k + 3);
                        run = -1;
                    }
                }
            }
            Object.DestroyImmediate(tex);
            var mesh = new Mesh { name = "L10_U2d_WaterFill", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            mesh.SetVertices(verts); mesh.SetTriangles(idx, 0); mesh.RecalculateNormals(); mesh.RecalculateBounds();
            string dir = Env + "/L10/Clip/U2d"; Directory.CreateDirectory(dir); string ap = dir + "/L10_U2d_WaterFill.asset";
            var old = AssetDatabase.LoadAssetAtPath<Mesh>(ap);
            if (old) { EditorUtility.CopySerialized(mesh, old); mesh = old; } else AssetDatabase.CreateAsset(mesh, ap);
            AssetDatabase.SaveAssets();
            var go = GameObject.Find("L10_U2d_WaterFill");
            if (!go) { go = new GameObject("L10_U2d_WaterFill"); go.AddComponent<MeshFilter>(); go.AddComponent<MeshRenderer>(); }
            go.layer = wat.layer; go.isStatic = false;
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.GetComponent<MeshRenderer>(); r.sharedMaterial = wmr.sharedMaterial; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = wmr.receiveShadows; r.sortingOrder = wmr.sortingOrder;
            return $"water fill: {cells} cells ({cells * C * C:0} m2), {verts.Count / 4} quads at y {wy:0.000}";
        }
    }
}

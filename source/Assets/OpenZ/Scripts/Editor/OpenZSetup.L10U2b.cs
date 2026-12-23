                                                                                                                                          
// where the playable map meets the land outside. Menu OpenZ/L10 The Wall/6 (safe to run twice; menu 2 runs it after menu 4):
//  1. organic shores inside the map: the kit's L10_shore_new (a rounded, wandering water line) and the water material's filled ice mask
//     are copied in; the map ground's snow shader lays the shore to it (Shaders/OzL10Snow.shader, _ShoreOn; switch OzL10Shores.On);
//  2. the land round the map is bent: every rim / outer land / outer ice / outer bed mesh (and every piece standing on it) is moved by one
//     smooth field, 0 within 1.5 m of the map edge, full from 18 m to 50 m out, gone at 85 m, up to about 7 m (wander 34 m and 10 m), so the
//     channels leaving the map lose their straight parallel banks while ground, bed, ice and rock stay together; the source meshes are
//     kept (Clip/U2b/u2b_sources.txt), the bent copies are Clip/U2b/*_u2b.asset;
//  3. the north strip (the narrow ice at the foot of the north rock, x 18-100): every 3-6 m either rock-foot boulders half in the ice
//     or a ragged drift spilling from the rock foot onto the ice (its south shore wanders with the organic shores) (scene root L10_U2b, hidden with the switch off);
//  4. (OFF, L10U2bEastDrifts) low snow drifts over the thin rock slivers east of the east ridge: in Play they read as flat plates.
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
        const string L10TexU2b = L10Tex + "/U2b", L10ClipU2b = Env + "/L10/Clip/U2b";
        static string L10U2bExport => Path.Combine(OpenZPaths.RepoRoot, "work", "staging", "v1_6", "kits", "l10_u2", "round2_u2b", "export");

        [MenuItem("OpenZ/L10 The Wall/6 U2b: organic shores, bent outer banks, north strip debris")]
        public static string L10PlaceU2b()
        {
            var sc = EditorSceneManager.GetActiveScene();
            if (sc.name != OzWinter.Scene) { string why = "[OpenZ] L10 U2b: open " + OzWinter.Scene + " first (open: " + sc.name + ")"; Debug.LogError(why); return why; }
            var sb = new System.Text.StringBuilder("[OpenZ] L10 U2b\n");
            sb.AppendLine(L10U2bShores());
            sb.AppendLine(L10U2bBend());
            sb.AppendLine(L10U2bDebris());
            EditorSceneManager.MarkSceneDirty(sc);
            Debug.Log(sb.ToString());
            return sb.ToString();
        }

        // ---------------------------------------------------------------------------------------------------- 1. organic shores
        static Texture2D L10U2bTexture(string file, TextureImporter like, bool single)
        {
            Directory.CreateDirectory(L10TexU2b);
            string src = Path.Combine(L10U2bExport, file), dst = $"{L10TexU2b}/{file}";
            if (!File.Exists(src)) return null;
            bool changed = !File.Exists(dst) || !File.ReadAllBytes(src).SequenceEqual(File.ReadAllBytes(dst));
            if (changed) { File.Copy(src, dst, true); AssetDatabase.ImportAsset(dst, ImportAssetOptions.ForceUpdate); }
            var ti = (TextureImporter)AssetImporter.GetAtPath(dst);
            if (like != null)
            {
                var st = new TextureImporterSettings(); like.ReadTextureSettings(st); ti.SetTextureSettings(st);
                ti.maxTextureSize = like.maxTextureSize; ti.textureCompression = like.textureCompression;
                var p = like.GetPlatformTextureSettings("Standalone"); if (p.overridden) { p.name = "Standalone"; ti.SetPlatformTextureSettings(p); }
            }
            else
            {   // the shore field: data, read in the vertex shader (no mips), exact
                ti.textureType = TextureImporterType.SingleChannel; ti.sRGBTexture = false; ti.mipmapEnabled = false;
                ti.wrapMode = TextureWrapMode.Clamp; ti.filterMode = FilterMode.Bilinear; ti.textureCompression = TextureImporterCompression.Uncompressed;
                ti.maxTextureSize = 4096; ti.isReadable = false;
                var s1 = new TextureImporterSettings(); ti.ReadTextureSettings(s1); s1.singleChannelComponent = TextureImporterSingleChannelComponent.Red; ti.SetTextureSettings(s1);
            }
            ti.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(dst);
        }

        static string L10U2bShores()
        {
            var shoreNew = L10U2bTexture("L10_shore_new.png", null, true);
            var sdf = AssetDatabase.LoadAssetAtPath<Texture2D>($"{L10Tex}/L10_ground_sdf.png");
            var maskPath = $"{L10Tex}/L10_ice_mask.png";
            var ice = L10U2bTexture("L10_ice_mask_u2b.png", (TextureImporter)AssetImporter.GetAtPath(maskPath), false);
            var snow = AssetDatabase.LoadAssetAtPath<Material>($"{L10Mats}/M_L10_SnowMap.mat");
            if (!shoreNew || !sdf || !snow) return $"shores: MISSING (shore_new {(bool)shoreNew}, sdf {(bool)sdf}, M_L10_SnowMap {(bool)snow})";
            snow.SetTexture("_ShoreSdf", sdf); snow.SetTexture("_ShoreNew", shoreNew); snow.SetFloat("_ShoreOn", 1f); EditorUtility.SetDirty(snow);
            string swapped = "";
            var water = AssetDatabase.LoadAssetAtPath<Material>($"{MatEnv}/M_L10_IceWater.mat");
            var oldMask = AssetDatabase.LoadAssetAtPath<Texture2D>(maskPath);
            if (water && ice)
                foreach (var pn in water.GetTexturePropertyNames())
                    if (water.GetTexture(pn) == oldMask) { water.SetTexture(pn, ice); swapped += pn + " "; }
            if (water) EditorUtility.SetDirty(water);
            OzL10Shores.Apply();
            return $"shores: M_L10_SnowMap _ShoreOn 1 (_ShoreSdf {sdf.name}, _ShoreNew {shoreNew.name} {shoreNew.width}x{shoreNew.height}); M_L10_IceWater ice mask -> {(ice ? ice.name : "MISSING")} on [{swapped.Trim()}]";
        }

        // ---------------------------------------------------------------------------------------------------- 2. the land round the map, bent
        static float L10Ss(float a, float b, float x) { float t = Mathf.Clamp01((x - a) / (b - a)); return t * t * (3 - 2 * t); }
        static float L10Out(Vector3 p) { float ox = Mathf.Max(0, Mathf.Max(L10Map.xMin - p.x, p.x - L10Map.xMax)), oz = Mathf.Max(0, Mathf.Max(L10Map.yMin - p.z, p.z - L10Map.yMax)); return Mathf.Sqrt(ox * ox + oz * oz); }
        static float L10N(float x, float z, float lam, float o) => (Mathf.PerlinNoise(x / lam + o, z / lam + o * 0.37f) - 0.5f) * 2.4f;
        /// <summary>The bend at a world point (x, z metres): 0 within 1.5 m of the map, full 18-50 m out, 0 from 85 m.</summary>
        public static Vector2 L10U2bBendAt(Vector3 p)
        {
            float d = L10Out(p), w = L10Ss(1.5f, 18f, d) * (1f - L10Ss(50f, 85f, d));
            if (w <= 0f) return L10U2cOuterAt(p);   // kit l10_u2 round 3: + the far wander (OpenZSetup.L10U2c.cs)
            return w * new Vector2(5f * L10N(p.x, p.z, 34f, 11.3f) + 1.3f * L10N(p.x, p.z, 10f, 51.7f), 5f * L10N(p.x, p.z, 34f, 73.1f) + 1.3f * L10N(p.x, p.z, 10f, 91.9f)) + L10U2cOuterAt(p);
        }

        static string L10Path(Transform t) { var s = t.name; while (t.parent) { t = t.parent; s = t.name + "/" + s; } return s; }

        static string L10U2bBend()
        {
            var root = GameObject.Find("L10_Outer"); if (!root) return "bend: no L10_Outer (menu 4 first)";
            Directory.CreateDirectory(L10ClipU2b);
            string recPath = $"{L10ClipU2b}/u2b_sources.txt";
            var rec = new Dictionary<string, string[]>();
            if (File.Exists(recPath)) foreach (var l in File.ReadAllLines(recPath)) { var a = l.Split('|'); if (a.Length >= 3) rec[a[0] + "|" + a[1]] = a; }
            var outRec = new List<string>();
            int meshes = 0, verts = 0, moved = 0; float maxD = 0;
            foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true))
            {
                var t = mf.transform; string path = L10Path(t);
                if (path.Contains("/Pieces/") || path.Contains("/Islets/") || !mf.sharedMesh) continue;
                Mesh src = mf.sharedMesh;
                if (src.name.EndsWith("_u2b"))
                {   // a bent copy of an earlier run: back to its source
                    if (!rec.TryGetValue("M|" + path, out var a)) { outRec.Add($"M|{path}|?|{src.name}"); continue; }
                    src = AssetDatabase.LoadAllAssetsAtPath(a[2]).OfType<Mesh>().FirstOrDefault(m => m.name == a[3]);
                    if (!src) continue;
                }
                var M = t.localToWorldMatrix; var Mi = t.worldToLocalMatrix;
                bool rimMesh = L10U2cRimMesh(t.name);   // kit l10_u2 round 3: rim / outer rock and snow take the rim wander too
                var v = src.vertices; bool any = false;
                for (int i = 0; i < v.Length; i++)
                {
                    var p = M.MultiplyPoint3x4(v[i]); var d = L10U2bBendAt(p); var rim = rimMesh ? L10U2cRimAt(p) : Vector3.zero;   // kit l10_u2 round 3
                    if (d.sqrMagnitude < 1e-6f && rim.sqrMagnitude < 1e-6f) continue;
                    any = true; maxD = Mathf.Max(maxD, d.magnitude + rim.magnitude);
                    v[i] = Mi.MultiplyPoint3x4(p + new Vector3(d.x, 0, d.y) + rim);
                }
                if (!any) { if (mf.sharedMesh != src) mf.sharedMesh = src; continue; }
                var m2 = Object.Instantiate(src); m2.name = src.name.Replace("_u2b", "") + "_u2b"; m2.vertices = v; m2.RecalculateBounds();
                string ap = $"{L10ClipU2b}/{t.name}_{meshes}_u2b.asset";
                var old = AssetDatabase.LoadAssetAtPath<Mesh>(ap);
                if (old) { EditorUtility.CopySerialized(m2, old); m2 = old; } else AssetDatabase.CreateAsset(m2, ap);
                mf.sharedMesh = m2;
                var mc = t.GetComponent<MeshCollider>(); if (mc) mc.sharedMesh = m2;
                outRec.Add($"M|{path}|{AssetDatabase.GetAssetPath(src)}|{src.name}");
                meshes++; verts += v.Length;
            }
            foreach (var parentName in new[] { "Pieces" })
            {
                var par = root.transform.Find(parentName); if (!par) continue;
                foreach (Transform c in par)
                {
                    string path = L10Path(c); Vector3 p0 = c.position;
                    if (rec.TryGetValue("T|" + path, out var a) && a.Length >= 5) p0 = new Vector3(float.Parse(a[2], System.Globalization.CultureInfo.InvariantCulture), float.Parse(a[3], System.Globalization.CultureInfo.InvariantCulture), float.Parse(a[4], System.Globalization.CultureInfo.InvariantCulture));
                    var d = L10U2bBendAt(p0); var rp = L10U2cRimAt(p0);   // kit l10_u2 round 3: pieces ride the rim wander (sideways only)
                    c.position = p0 + new Vector3(d.x + rp.x, 0, d.y + rp.z);
                    if (d.sqrMagnitude > 1e-6f) moved++;
                    outRec.Add(string.Format(System.Globalization.CultureInfo.InvariantCulture, "T|{0}|{1}|{2}|{3}", path, p0.x, p0.y, p0.z));
                }
            }
            File.WriteAllLines(recPath, outRec);
            AssetDatabase.SaveAssets();
            string stick = L10U2eStick(root);                                                                                                            
            return $"bend: {meshes} meshes ({verts} vertices) and {moved} pieces moved, largest move {maxD:0.00} m (sources in {recPath}); {stick}";
        }

        // ---------------------------------------------------------------------------------------------------- 3 + 4. north strip debris, east drifts
        static Mesh L10U2bDrift(string name, Vector3 c, float a, float b, float h, float yaw, float baseY, int seed)
        {
            const int N = 18; var verts = new List<Vector3>(); var uvs = new List<Vector2>(); var cols = new List<Color>(); var tris = new List<int>();
            var rot = Quaternion.Euler(0, yaw, 0); float s0 = seed * 3.7f;
            for (int j = 0; j <= N; j++) for (int i = 0; i <= N; i++)
                {
                    float u = i / (float)N * 2 - 1, v = j / (float)N * 2 - 1;
                    float r2 = Mathf.Clamp01(u * u + v * v);
                    float edge = 1f + 0.22f * (Mathf.PerlinNoise(u * 1.7f + s0, v * 1.7f) - 0.5f);
                    var lp = rot * new Vector3(u * a * edge, 0, v * b * edge);
                    float bump = ((Mathf.PerlinNoise((c.x + lp.x) * 0.6f + s0, (c.z + lp.z) * 0.6f) - 0.5f) * 0.35f) * (1 - r2);
                    float y = Mathf.Lerp(baseY, h + bump, Mathf.Pow(1 - r2, 0.55f));
                    verts.Add(new Vector3(lp.x, y, lp.z)); uvs.Add(new Vector2((c.x + lp.x) / 8f, (c.z + lp.z) / 8f));
                    cols.Add(new Color(1f - 0.06f * r2, 1f - 0.06f * r2, 1f - 0.06f * r2, 1));
                }
            for (int j = 0; j < N; j++) for (int i = 0; i < N; i++) { int q = j * (N + 1) + i; tris.AddRange(new[] { q, q + N + 1, q + 1, q + 1, q + N + 1, q + N + 2 }); }
            var m = new Mesh { name = name }; m.SetVertices(verts); m.SetUVs(0, uvs); m.SetColors(cols); m.SetTriangles(tris, 0);
            m.RecalculateNormals(); m.RecalculateTangents(); m.RecalculateBounds();
            string ap = $"{L10ClipU2b}/{name}.asset"; var old = AssetDatabase.LoadAssetAtPath<Mesh>(ap);
            if (old) { EditorUtility.CopySerialized(m, old); m = old; } else AssetDatabase.CreateAsset(m, ap);
            return m;
        }

        /// <summary>A drift spilling from a rock foot (local z 0) south into the ice: v 0 at the rock (buried 0.6 m in it), 1 at a ragged tip.</summary>
        static Mesh L10U2bLobe(string name, Vector3 c, float w, float len, float h, float yaw, int seed)
        {
            const int N = 20; var verts = new List<Vector3>(); var uvs = new List<Vector2>(); var cols = new List<Color>(); var tris = new List<int>();
            var rot = Quaternion.Euler(0, yaw, 0); float s0 = seed * 2.9f;
            for (int j = 0; j <= N; j++) for (int i = 0; i <= N; i++)
                {
                    float u = i / (float)N * 2 - 1, v = j / (float)N;
                    float tip = len * (0.75f + 0.5f * Mathf.PerlinNoise(u * 1.9f + s0, s0 * 0.3f));           // ragged tongue end
                    float half = w * (0.8f + 0.4f * Mathf.PerlinNoise(v * 2.3f + s0, 7.1f)) * Mathf.Sqrt(Mathf.Max(0f, 1f - v * v * 0.85f));
                    var lp = rot * new Vector3(u * half, 0, -v * tip);
                    float body = Mathf.Pow(1f - v, 1.4f) * Mathf.Pow(Mathf.Max(0f, 1f - u * u), 0.7f);
                    float bump = (Mathf.PerlinNoise((c.x + lp.x) * 0.9f + s0, (c.z + lp.z) * 0.9f) - 0.5f) * 0.18f * body;
                    float y = Mathf.Lerp(-0.34f, h, body) + bump;
                    verts.Add(new Vector3(lp.x, y, lp.z)); uvs.Add(new Vector2((c.x + lp.x) / 8f, (c.z + lp.z) / 8f));
                    cols.Add(new Color(1f - 0.05f * (1 - body), 1f - 0.05f * (1 - body), 1f - 0.04f * (1 - body), 1));
                }
            for (int j = 0; j < N; j++) for (int i = 0; i < N; i++) { int q = j * (N + 1) + i; tris.AddRange(new[] { q, q + 1, q + N + 1, q + 1, q + N + 2, q + N + 1 }); }
            var m = new Mesh { name = name }; m.SetVertices(verts); m.SetUVs(0, uvs); m.SetColors(cols); m.SetTriangles(tris, 0);
            m.RecalculateNormals(); m.RecalculateTangents(); m.RecalculateBounds();
            string ap = $"{L10ClipU2b}/{name}.asset"; var old = AssetDatabase.LoadAssetAtPath<Mesh>(ap);
            if (old) { EditorUtility.CopySerialized(m, old); m = old; } else AssetDatabase.CreateAsset(m, ap);
            return m;
        }

                                                                                                                                                             
        static bool L10U2bEastDrifts = false;

        static string L10U2bDebris()
        {
            var old = GameObject.Find("L10_U2b"); if (old) Object.DestroyImmediate(old);
            var root = new GameObject("L10_U2b"); var strip = new GameObject("NorthStrip"); strip.transform.SetParent(root.transform, false);
            var east = new GameObject("EastDrifts"); east.transform.SetParent(root.transform, false);
            var snowMat = AssetDatabase.LoadAssetAtPath<Material>($"{L10Mats}/M_CliffV3_Snow_L10.mat");
            var mats = L10U2Materials();
            // the new shore field (the same picture the shader reads), from the kit
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false, true);
            string u2cShore = Path.Combine(L10U2cExport, "L10_shore_u2c.png"); bool u2c = File.Exists(u2cShore);   // kit l10_u2 round 3: the north strip follows the round-3 shore
            tex.LoadImage(File.ReadAllBytes(u2c ? u2cShore : Path.Combine(L10U2bExport, "L10_shore_new.png")));
            float D(float x, float z) => tex.GetPixelBilinear((x + 24f) / 228f, (z + 244f) / 268f).r * (u2c ? 12f : 4f) - (u2c ? 6f : 2f);
            var ground = GameObject.Find("COL_Terrain")?.GetComponent<Collider>();
            var rng = new System.Random(2611); int nb = 0, nd = 0;
            float x = 18f;
            while (x < 100f)
            {
                float zN = float.NaN, zS = float.NaN;
                for (float z = -6f; z > -16f; z -= 0.1f) { if (D(x, z) < 0) { if (float.IsNaN(zN)) zN = z; zS = z; } else if (!float.IsNaN(zN)) break; }
                if (!float.IsNaN(zN) && zN - zS > 0.8f)
                {
                    if (rng.Next(5) < 2)
                    {   // rock-foot boulders, 2.3-3.9 m, half in the ice (sometimes a second, smaller one beside)
                        int k = rng.Next(3) == 0 ? 2 : 1;
                        for (int q = 0; q < k; q++)
                        {
                            string piece = rng.Next(2) == 0 ? "WIN_rock_boulders_a" : "WIN_rock_boulders_b";
                            var mesh = L10MeshIn($"{L10MeshyModels}/{piece}.fbx"); if (!mesh) continue;
                            float s = q == 0 ? 0.6f + (float)rng.NextDouble() * 0.4f : 0.3f + (float)rng.NextDouble() * 0.2f;
                            var g = new GameObject($"NS_boulder_{nb}"); g.transform.SetParent(strip.transform, false);
                            g.transform.SetPositionAndRotation(new Vector3(x + q * (1.8f + (float)rng.NextDouble()), -0.2f - 0.6f * s, zN + 0.2f - (float)rng.NextDouble() * (q == 0 ? 0.6f : 1.4f)), Quaternion.Euler((float)rng.NextDouble() * 8f, (float)rng.NextDouble() * 360f, 0));
                            g.transform.localScale = new Vector3(s * (0.9f + (float)rng.NextDouble() * 0.3f), s * (0.7f + (float)rng.NextDouble() * 0.3f), s);
                            g.AddComponent<MeshFilter>().sharedMesh = mesh; g.AddComponent<MeshRenderer>().sharedMaterial = mats["M_" + piece];
                            nb++;
                        }
                    }
                    else if (snowMat)
                    {   // a drift spilling from the rock foot into the ice: high at the rock, a ragged tongue on the ice
                        float w = 2.4f + (float)rng.NextDouble() * 2.2f, len = Mathf.Clamp((zN - zS) * (0.4f + (float)rng.NextDouble() * 0.5f), 1.0f, 2.6f) + 0.6f, h = 0.3f + (float)rng.NextDouble() * 0.3f;
                        var c = new Vector3(x, 0, zN + 0.6f);
                        var m = L10U2bLobe($"L10_NorthDrift_{nd}", c, w, len, h, (float)(rng.NextDouble() * 24 - 12), 200 + nd);
                        var g = new GameObject(m.name); g.transform.SetParent(strip.transform, false); g.transform.position = c;
                        g.AddComponent<MeshFilter>().sharedMesh = m; g.AddComponent<MeshRenderer>().sharedMaterial = snowMat;
                        nd++;
                    }
                }
                x += 3f + (float)rng.NextDouble() * 3f;
            }
            // east of the east ridge (x 182-196): the thin dark slivers of the big rim piece get low drifts over their feet
            var rocks = GameObject.Find("L10_Outer")?.GetComponentsInChildren<MeshFilter>(true).Where(f => f.gameObject.name == "CLF3_Rock_E" || f.gameObject.name == "OUT3_Rock_E").ToList() ?? new List<MeshFilter>();
            var pts = new List<Vector3>(); foreach (var f in rocks) { var M = f.transform.localToWorldMatrix; foreach (var v in f.sharedMesh.vertices) { var p = M.MultiplyPoint3x4(v); if (p.x > 182f && p.x < 196f && p.z < -8f && p.z > -212f) pts.Add(p); } }
            int ne = 0;
            if (L10U2bEastDrifts && pts.Count > 0 && snowMat)
            {   // a 3 m cell grid: cells whose rock is low and thin (top under 2.8 m over the ground) are slivers: one drift per run of them
                var cells = pts.GroupBy(p => (Mathf.FloorToInt(p.x / 3f), Mathf.FloorToInt(p.z / 3f))).Select(g => (k: g.Key, top: g.Max(p => p.y), n: g.Count()));
                foreach (var c0 in cells.Where(c => c.top > 0.25f && c.top < 2.8f).OrderBy(c => c.k.Item2))
                {
                    var c = new Vector3(c0.k.Item1 * 3f + 1.5f, 0, c0.k.Item2 * 3f + 1.5f);
                    if (ground && ground.Raycast(new Ray(c + Vector3.up * 100, Vector3.down), out var hit, 200)) c.y = hit.point.y;
                    var m = L10U2bDrift($"L10_EastDrift_{ne}", c, 2.6f, 2.2f, c0.top + 0.25f - c.y, (float)(rng.NextDouble() * 360), -0.3f, 300 + ne);
                    var g = new GameObject(m.name); g.transform.SetParent(east.transform, false); g.transform.position = c;
                    g.AddComponent<MeshFilter>().sharedMesh = m; g.AddComponent<MeshRenderer>().sharedMaterial = snowMat;
                    ne++;
                }
            }
            OzL10Shores.Apply();
            return $"debris: north strip {nb} rock-foot boulders + {nd} drifts; east {ne} drifts over thin rock ({pts.Count} rock points x 182-196)";
        }
    }
}

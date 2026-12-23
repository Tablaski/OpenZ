                                                                                                                                        
                                                                                                                                         
                                                                                                                                       
                                                                                                                                       
                                
                                                                                                                                     
                                                                                                                                        
                                                                                                                                            
                                                                                                                                       
                                                                                                                                          
                                                                                                                       
                                                                                                                                       
                                                                                                                                         
                                                                                                                                       
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace OpenZ.EditorTools
{
    public static partial class OpenZSetup
    {
        const string L10TexU2c = L10Tex + "/U2c";
        static string L10U2cExport => Path.Combine(OpenZPaths.RepoRoot, "work", "staging", "v1_6", "kits", "l10_u2", "round3_u2c", "export");
        /// <summary>The rim wander in menu 6's bend (off = the round-2 bend only; run menu 6 again).</summary>
        public static bool L10U2cRimOn = true;

        [MenuItem("OpenZ/L10 The Wall/6c U2c: map edge round 3 (wandering rims, bent paint, stronger shores, no flat plates)")]
        public static string L10PlaceU2c()
        {
            var sc = EditorSceneManager.GetActiveScene();
            if (sc.name != OzWinter.Scene) { string why = "[OpenZ] L10 U2c: open " + OzWinter.Scene + " first (open: " + sc.name + ")"; Debug.LogError(why); return why; }
            var sb = new System.Text.StringBuilder("[OpenZ] L10 U2c\n");
            sb.AppendLine(L10U2cTextures());
            sb.AppendLine(L10U2bBend());
            sb.AppendLine(L10U2bDebris());
            sb.AppendLine(L10U2cWall());
            OzL10Shores.Apply();
            var outer = GameObject.Find("L10_Outer");
            int hidden = 0, noShadow = 0;
            if (outer)
                foreach (var t in outer.GetComponentsInChildren<Transform>(true))
                {
                    if (OzL10Rim.IsPlate(t.name) && !t.gameObject.activeSelf) hidden++;
                    var r = t.GetComponent<Renderer>(); if (r && OzL10Rim.IsOuterRock(t.name) && r.shadowCastingMode == UnityEngine.Rendering.ShadowCastingMode.Off) noShadow++;
                }
            sb.AppendLine($"rim: {hidden} flat snow plates hidden, {noShadow} outer rock / snow masses without cast shadow");
            EditorSceneManager.MarkSceneDirty(sc);
            EditorSceneManager.SaveScene(sc);
            Debug.Log(sb.ToString());
            return sb.ToString();
        }

        static Texture2D L10U2cData(string file, bool single, TextureImporter like)
        {
            Directory.CreateDirectory(L10TexU2c);
            string src = Path.Combine(L10U2cExport, file), dst = $"{L10TexU2c}/{file}";
            if (!File.Exists(src)) return null;
            bool changed = !File.Exists(dst) || !File.ReadAllBytes(src).SequenceEqual(File.ReadAllBytes(dst));
            if (changed) { File.Copy(src, dst, true); AssetDatabase.ImportAsset(dst, ImportAssetOptions.ForceUpdate); }
            var ti = (TextureImporter)AssetImporter.GetAtPath(dst);
            if (like != null)
            {
                var st = new TextureImporterSettings(); like.ReadTextureSettings(st); ti.SetTextureSettings(st);
                ti.maxTextureSize = like.maxTextureSize; ti.textureCompression = like.textureCompression;
                var pl = like.GetPlatformTextureSettings("Standalone"); if (pl.overridden) { pl.name = "Standalone"; ti.SetPlatformTextureSettings(pl); }
            }
            else
            {   // data read in the vertex shader: linear, no mips, exact, clamped, kept at its own size
                ti.textureType = single ? TextureImporterType.SingleChannel : TextureImporterType.Default;
                ti.sRGBTexture = false; ti.mipmapEnabled = false; ti.wrapMode = TextureWrapMode.Clamp; ti.filterMode = FilterMode.Bilinear;
                ti.textureCompression = TextureImporterCompression.Uncompressed; ti.npotScale = TextureImporterNPOTScale.None;
                ti.maxTextureSize = 4096; ti.isReadable = false;
                if (single) { var s1 = new TextureImporterSettings(); ti.ReadTextureSettings(s1); s1.singleChannelComponent = TextureImporterSingleChannelComponent.Red; ti.SetTextureSettings(s1); }
            }
            ti.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(dst);
        }

        static string L10U2cTextures()
        {
            var shore = L10U2cData("L10_shore_u2c.png", true, null);
            var warp = L10U2cData("L10_warp_u2c.png", false, null);
            string maskPath = $"{L10Tex}/L10_ice_mask.png";
            var ice = L10U2cData("L10_ice_mask_u2c.png", false, (TextureImporter)AssetImporter.GetAtPath(maskPath));
            var snow = AssetDatabase.LoadAssetAtPath<Material>($"{L10Mats}/M_L10_SnowMap.mat");
            var floorGo = GameObject.Find("GND3_FloorPatch"); var floor = floorGo ? floorGo.GetComponent<Renderer>()?.sharedMaterial : null;
            if (!shore || !warp || !snow) return $"textures: MISSING (shore {(bool)shore}, warp {(bool)warp}, M_L10_SnowMap {(bool)snow})";
            snow.SetTexture("_ShoreNew", shore); snow.SetVector("_ShoreEnc", new Vector4(12f, -6f, 0f, 0f)); snow.SetFloat("_ShoreOn", 1f);
            snow.SetTexture("_WarpTex", warp); snow.SetFloat("_WarpOn", 1f); EditorUtility.SetDirty(snow);
            if (floor && floor != snow)
            {
                floor.SetTexture("_WarpTex", warp); floor.SetTexture("_ShoreNew", shore); floor.SetVector("_ShoreEnc", new Vector4(12f, -6f, 0f, 0f));
                floor.SetFloat("_WarpOn", 1f); EditorUtility.SetDirty(floor);
            }
            string swapped = "";
            var water = AssetDatabase.LoadAssetAtPath<Material>($"{MatEnv}/M_L10_IceWater.mat");
            if (water && ice)
                foreach (var pn in water.GetTexturePropertyNames())
                {
                    var t = water.GetTexture(pn); if (!t) continue;
                    string tp = AssetDatabase.GetAssetPath(t);
                    if (tp == maskPath || tp.EndsWith("/L10_ice_mask_u2b.png")) { water.SetTexture(pn, ice); swapped += pn + " "; }
                }
            if (water) EditorUtility.SetDirty(water);
            AssetDatabase.SaveAssets();
            return $"textures: M_L10_SnowMap shore {shore.name} {shore.width}x{shore.height} (decode 12, -6), warp {warp.name}; floor patch {(floor ? floor.name : "none")}; M_L10_IceWater mask -> {(ice ? ice.name : "MISSING")} on [{swapped.Trim()}]";
        }

        // ---------------------------------------------------------------------------------------------------- the rim wander
        static bool L10U2cRimMesh(string n) => L10U2cRimOn && (n.StartsWith("CLF3_Rock_") || n.StartsWith("CLF3_Snow_") || n.StartsWith("OUT3_Rock_") || n.StartsWith("OUT3_Snow_") || n.StartsWith("L10_EastSaddle"));

        /// <summary>The rim wander at a world point: outward (the smooth normal of the map rectangle) by 0.3-6.5 m (38 / 13 m wander), none
        /// 9 m inside the map edge, full from the edge out to 45 m, gone at 85 m; crests above 0.8 m rise or sink by up to about 0.26 x their
        /// height (22 m wander). The ground meshes never take it (they stay welded to the map); rock, snow and the pieces on them do.</summary>
        public static Vector3 L10U2cRimAt(Vector3 p)
        {
            if (!L10U2cRimOn) return Vector3.zero;
            float dW = L10Map.xMin - p.x, dE = p.x - L10Map.xMax, dS = L10Map.yMin - p.z, dN = p.z - L10Map.yMax;   // + outside that side
            bool inside = dW <= 0f && dE <= 0f && dS <= 0f && dN <= 0f;
            float s = inside ? Mathf.Max(Mathf.Max(dW, dE), Mathf.Max(dS, dN)) : L10Out(p);
            if (s < -12f || s > 85f) return Vector3.zero;
            const float k = 0.3f;
            Vector2 n = new Vector2(-1f, 0f) * Mathf.Exp(k * Mathf.Clamp(dW, -30f, 30f)) + new Vector2(1f, 0f) * Mathf.Exp(k * Mathf.Clamp(dE, -30f, 30f))
                      + new Vector2(0f, -1f) * Mathf.Exp(k * Mathf.Clamp(dS, -30f, 30f)) + new Vector2(0f, 1f) * Mathf.Exp(k * Mathf.Clamp(dN, -30f, 30f));
            if (n.sqrMagnitude < 1e-8f) return Vector3.zero;
            n.Normalize();
                                                                                                                                               
            float a = Mathf.Clamp01(0.5f + 0.45f * L10N(p.x, p.z, 55f, 5.1f) + 0.22f * L10N(p.x, p.z, 17f, 8.3f));
            float amp = Mathf.Lerp(0.5f, 11f, a);
            float ramp = L10Ss(-12f, 0f, s) * (1f - L10Ss(45f, 85f, s));
            float dy = p.y > 0.8f ? (p.y - 0.8f) * 0.42f * L10N(p.x, p.z, 26f, 2.9f) * L10Ss(-12f, -3f, s) * (1f - L10Ss(30f, 60f, s)) : 0f;
            return new Vector3(n.x * amp * ramp, dy, n.y * amp * ramp);
        }

                                                                                                                                           
                                                                                                                                            
                                                                                                                                       
        public static Vector2 L10U2cOuterAt(Vector3 p)
        {
            if (!L10U2cRimOn) return Vector2.zero;
            float s = L10Out(p); if (s < 8f || s > 140f) return Vector2.zero;
            float dW = L10Map.xMin - p.x, dE = p.x - L10Map.xMax, dS = L10Map.yMin - p.z, dN = p.z - L10Map.yMax;
            Vector2 n = new Vector2(Mathf.Max(0f, dE) - Mathf.Max(0f, dW), Mathf.Max(0f, dN) - Mathf.Max(0f, dS));
            if (n.sqrMagnitude < 1e-6f) return Vector2.zero;
            n.Normalize();
            float a = Mathf.Clamp01(0.5f + 0.45f * L10N(p.x, p.z, 70f, 21.7f) + 0.2f * L10N(p.x, p.z, 24f, 37.1f));
            return n * (14f * a * L10Ss(8f, 30f, s) * (1f - L10Ss(90f, 140f, s)));
        }

        // ---------------------------------------------------------------------------------------------------- the wall's outline
        /// <summary>The destructible rock wall (255 tile pillars, kit U2): every pillar and its damaged copy bent by one smooth world field
        /// (up to about 0.9 m sideways at 7 / 2.8 m, tops +-8 %), so its outline and snow tops lose the ruler-straight tile steps; the field
        /// is the same for neighbours, so the pillars stay joined. View only (the rules use the tile grid). Kept sources: Clip/U2c.</summary>
        public static bool L10U2cWallOn = true;
        const string L10ClipU2c = Env + "/L10/Clip/U2c";
        static string L10U2cWall()
        {
            var zo = GameObject.Find("ZodObjects"); if (!zo) return "wall: no ZodObjects";
            Directory.CreateDirectory(L10ClipU2c);
            string recPath = $"{L10ClipU2c}/u2c_wall_sources.txt";
            var rec = new System.Collections.Generic.Dictionary<string, string[]>();
            if (File.Exists(recPath)) foreach (var l in File.ReadAllLines(recPath)) { var a = l.Split('|'); if (a.Length >= 3) rec[a[0]] = a; }
            var outRec = new System.Collections.Generic.List<string>();
            int meshes = 0; float maxD = 0f;
            foreach (Transform rock in zo.transform)
            {
                if (!rock.name.StartsWith("rock_")) continue;
                foreach (var mf in rock.GetComponentsInChildren<MeshFilter>(true))
                {
                    if (!mf.sharedMesh) continue;
                    string key = rock.name + "/" + mf.name;
                    Mesh src = mf.sharedMesh;
                    if (src.name.EndsWith("_u2c"))
                    {
                        if (!rec.TryGetValue(key, out var a)) continue;
                        src = AssetDatabase.LoadAllAssetsAtPath(a[1]).OfType<Mesh>().FirstOrDefault(m => m.name == a[2]);
                        if (!src) continue;
                    }
                    outRec.Add($"{key}|{AssetDatabase.GetAssetPath(src)}|{src.name}");
                    if (!L10U2cWallOn) { mf.sharedMesh = src; continue; }
                    var M = mf.transform.localToWorldMatrix; var Mi = mf.transform.worldToLocalMatrix;
                    var v = src.vertices;
                    for (int i = 0; i < v.Length; i++)
                    {
                        var p = M.MultiplyPoint3x4(v[i]);
                        var d = new Vector3(0.55f * (L10N(p.x, p.z, 7f, 31.7f) + 0.45f * L10N(p.x, p.z, 2.8f, 47.3f)), 0f, 0.55f * (L10N(p.x, p.z, 7f, 63.1f) + 0.45f * L10N(p.x, p.z, 2.8f, 77.9f)));
                        if (p.y > 0.2f) d.y = (p.y - 0.2f) * 0.07f * L10N(p.x, p.z, 9f, 13.3f);
                        maxD = Mathf.Max(maxD, d.magnitude);
                        v[i] = Mi.MultiplyPoint3x4(p + d);
                    }
                    var m2 = Object.Instantiate(src); m2.name = src.name + "_u2c"; m2.vertices = v; m2.RecalculateNormals(); m2.RecalculateTangents(); m2.RecalculateBounds();
                    string ap = $"{L10ClipU2c}/{rock.name}_{mf.name}_u2c.asset";
                    var old = AssetDatabase.LoadAssetAtPath<Mesh>(ap);
                    if (old) { EditorUtility.CopySerialized(m2, old); m2 = old; } else AssetDatabase.CreateAsset(m2, ap);
                    mf.sharedMesh = m2; meshes++;
                }
            }
            File.WriteAllLines(recPath, outRec);
            AssetDatabase.SaveAssets();
            return $"wall: {meshes} pillar meshes bent (largest move {maxD:0.00} m; sources in {recPath})";
        }
    }
}

                                                                                                                                       
                                                                                                                                         
                                                                                                                                
                                                                  
                                                                                                                                       
                                                                                            
                                                                                                                                           
                                                                                                                           
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace OpenZ.EditorTools
{
    /// <summary>First-import settings for level 10's kit folders (so a 4096 picture is never compressed twice).</summary>
    public class OzL10ImportRules : AssetPostprocessor
    {
        void OnPreprocessTexture()
        {
            string p = assetPath;
            if (!p.StartsWith("Assets/OpenZ/Textures/L10/") || !assetImporter.importSettingsMissing) return;
            var ti = (TextureImporter)assetImporter;
            OpenZSetup.L10TextureRule(ti, p);
        }

        void OnPreprocessModel()
        {
            string p = assetPath;
            if (!assetImporter.importSettingsMissing) return;
            if (!(p.StartsWith("Assets/OpenZ/Models/L10/") || p.StartsWith("Assets/OpenZ/Models/Environment/L10/"))) return;
            OpenZSetup.L10ModelRule((ModelImporter)assetImporter, p);
        }
    }

    public static partial class OpenZSetup
    {
        const string L10OutModels = Env + "/L10", L10WallModels = Root + "/Models/L10/Wall", L10MeshyModels = Root + "/Models/L10/Meshy";
        const string L10TexOuter = L10Tex + "/Outer", L10TexWall = L10Tex + "/Wall", L10TexMeshy = L10Tex + "/Meshy";
        const string L10Mats = MatEnv + "/L10";
        static string L10OuterExport => Path.Combine(L10Kit, "world", "outer_world_kit", "export");
        static string L10WallExport => Path.Combine(L10Kit, "models", "rock_wall_kit", "export", "WallSlices");
        static string L10MeshyKit => Path.Combine(L10Kit, "models", "meshy_models_kit");

        /// <summary>The map rectangle in world metres (x 0..180, z -220..0).</summary>
        static readonly Rect L10Map = new Rect(0, -220, 180, 220);

        // ---------------------------------------------------------------------------------------------------------------- import rules
        internal static void L10TextureRule(TextureImporter ti, string p)
        {
            string f = Path.GetFileNameWithoutExtension(p).ToLowerInvariant();
            bool normal = f.EndsWith("_normal"), linear = f.Contains("edge_blend") || f.EndsWith("_mask");
            ti.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            ti.sRGBTexture = !normal && !linear; ti.mipmapEnabled = true; ti.isReadable = false;
            ti.filterMode = FilterMode.Trilinear; ti.anisoLevel = 4; ti.wrapMode = TextureWrapMode.Repeat;
            ti.textureCompression = TextureImporterCompression.CompressedHQ;
            int max = 2048;
            if (p.Contains("/Meshy/")) max = f.Contains("prop_") || f.Contains("igloo") || f.Contains("bush") ? 1024 : 2048;   // models kit 5.4: 2048 big pieces, 1024 props (4096 kept on disk)
            else if (p.Contains("/Outer/"))
            {
                if (f.Contains("outer_paint")) { max = 8192; ti.wrapMode = TextureWrapMode.Clamp; ti.anisoLevel = 8; }
                else if (f.Contains("rock")) { max = 4096; ti.anisoLevel = 8; }                         // outer kit round 3: rock texture at 4096
                else if (f.Contains("edge_blend")) { max = 2048; ti.wrapMode = TextureWrapMode.Clamp; ti.textureCompression = TextureImporterCompression.Uncompressed; ti.alphaSource = TextureImporterAlphaSource.None; }
                else max = 1024;
            }
            else if (p.Contains("/Wall/"))
            {
                if (f.Contains("atlas")) { ti.wrapMode = TextureWrapMode.Clamp; ti.anisoLevel = 8; }
            }
            ti.maxTextureSize = max;
        }

        internal static void L10ModelRule(ModelImporter mi, string p)
        {
            bool outer = p.StartsWith(L10OutModels + "/");
            mi.globalScale = 1; mi.useFileUnits = true;
            mi.bakeAxisConversion = outer;                       //                                                                                                                    
            mi.importCameras = false; mi.importLights = false; mi.importAnimation = false; mi.animationType = ModelImporterAnimationType.None;
            mi.meshCompression = ModelImporterMeshCompression.Off; mi.importNormals = ModelImporterNormals.Import; mi.addCollider = false;
            mi.importTangents = ModelImporterTangents.CalculateMikk;
            mi.indexFormat = ModelImporterIndexFormat.UInt32;
            mi.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;   // the slot names tell which of our materials goes where
            mi.isReadable = p.StartsWith(L10WallModels + "/");   // the wall: OzRockSolid keeps the real shape (as level 7)
        }

        // ---------------------------------------------------------------------------------------------------------------- files
        static IEnumerable<(string src, string dst)> L10U2Files()
        {
            string o = L10OuterExport, ot = Path.Combine(o, "textures");
            foreach (var f in new[] { "L10_cliffs_v3.fbx", "L10_outer_v3.fbx" }) yield return (Path.Combine(o, f), $"{L10OutModels}/{f}");
            foreach (var f in new[] { "cliffv3_rock_L10_albedo.png", "cliffv3_rock_L10_normal.png", "cliffv3_top_L10_albedo.png", "cliffv3_top_L10_normal.png",
                                      "L10_edge_blend.png", "L10_edge_blend_ground.png", "L10_outer_paint.png" })
                yield return (Path.Combine(ot, f), $"{L10TexOuter}/{f}");
            string w = L10WallExport;
            foreach (var f in Directory.GetFiles(w, "L10_RockWall_*.fbx")) yield return (f, $"{L10WallModels}/{Path.GetFileName(f)}");
            foreach (var f in Directory.GetFiles(Path.Combine(w, "chunks"), "*.fbx")) yield return (f, $"{L10WallModels}/{Path.GetFileName(f)}");
            foreach (var f in new[] { "L10_Basalt_albedo.png", "L10_Basalt_normal.png", "L10_Basalt_mask.png" }) yield return (Path.Combine(w, "Textures", f), $"{L10TexWall}/{f}");
            yield return (Path.Combine(w, "rockz2_atlas_WinterWall.png"), $"{L10TexWall}/rockz2_atlas_WinterWall.png");
            foreach (var f in Directory.GetFiles(Path.Combine(L10MeshyKit, "fbx"), "WIN_*.fbx")) yield return (f, $"{L10MeshyModels}/{Path.GetFileName(f)}");
            foreach (var f in Directory.GetFiles(Path.Combine(L10MeshyKit, "textures"), "WIN_*.png"))
                if (f.EndsWith("_albedo.png") || f.EndsWith("_normal.png")) yield return (f, $"{L10TexMeshy}/{Path.GetFileName(f)}");   // roughness / metallic: a smoothness value per model instead (TeamLit has no roughness map)
        }

        [MenuItem("OpenZ/L10 The Wall/3 Import U2 kits (rim, outer land, rock wall, models)")]
        public static string L10ImportU2()
        {
            var log = new System.Text.StringBuilder(); int copied = 0, same = 0;
            var files = L10U2Files().ToList();
            foreach (var (src, dst) in files)
            {
                if (!File.Exists(src)) { string why = "[OpenZ] L10 U2: missing " + src + ": nothing imported"; Debug.LogError(why); return why; }
            }
            AssetDatabase.StartAssetEditing();
            try
            {
                foreach (var (src, dst) in files)
                {
                    if (SameFile(src, dst)) { same++; continue; }
                    Directory.CreateDirectory(Path.GetDirectoryName(dst)); File.Copy(src, dst, true); copied++; log.AppendLine("copied " + dst);
                }
            }
            finally { AssetDatabase.StopAssetEditing(); }
            AssetDatabase.Refresh();
            // settings again on every run (the first import got them from OzL10ImportRules; this keeps them if a file was imported before)
            int fixedImp = 0;
            foreach (var (_, dst) in files)
            {
                var imp = AssetImporter.GetAtPath(dst);
                if (imp is TextureImporter ti)
                {
                    var before = EditorJsonUtility.ToJson(ti); L10TextureRule(ti, dst);
                    if (EditorJsonUtility.ToJson(ti) != before) { ti.SaveAndReimport(); fixedImp++; }
                }
                else if (imp is ModelImporter mi)
                {
                    var before = EditorJsonUtility.ToJson(mi); L10ModelRule(mi, dst);
                    if (EditorJsonUtility.ToJson(mi) != before) { mi.SaveAndReimport(); fixedImp++; }
                }
            }
            var mats = L10U2Materials();
            AssetDatabase.SaveAssets();
            string done = $"[OpenZ] L10 U2 import: {copied} copied, {same} already the same, {fixedImp} import settings set again; {mats.Count} materials\n{log}";
            Debug.Log(done); return done;
        }

        // ---------------------------------------------------------------------------------------------------------------- materials
        static Material L10Mat(string name, Shader sh)
        {
            Directory.CreateDirectory(L10Mats);
            string p = $"{L10Mats}/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(p);
            if (!m) { m = new Material(sh); AssetDatabase.CreateAsset(m, p); }
            else if (m.shader != sh) m.shader = sh;
            m.enableInstancing = true; EditorUtility.SetDirty(m);
            return m;
        }

        static T L10Load<T>(string p) where T : Object => AssetDatabase.LoadAssetAtPath<T>(p);

        //                                                                                                                                                       
        static void L10RockLook(Material m, bool flat)
        {
            m.SetFloat("_Triplanar", 0); m.SetFloat("_TriVertical", 0); m.SetFloat("_TopBlend", 0); m.SetFloat("_TeamMode", 0); m.SetFloat("_Accent", 0);
            m.SetFloat("_Degreen", 0); m.SetFloat("_HueShift", 0); m.SetFloat("_SatScale", 1); m.SetFloat("_ValScale", 1); m.SetFloat("_Metallic", 0);
            m.SetFloat("_Stylize", 1); m.SetFloat("_Degrime", 0.2f); m.SetFloat("_DegrimeLod", 2); m.SetColor("_DarkColor", new Color(0, 0, 0, 1));
            m.SetFloat("_SoftFill", 0.6f); m.SetFloat("_AmbientBoost", 1.25f); m.SetColor("_KeyWarm", new Color(1.06f, 1f, 0.92f, 1));
            m.SetColor("_RimColor", new Color(0.1f, 0.1f, 0.11f, 1)); m.SetFloat("_RimPower", 3.2f); m.SetColor("_BaseColor", Color.white);
            m.SetFloat("_FlatShade", flat ? 1 : 0);
            m.SetFloat("_NightClass", 0);                        // night_v2 environment class (as the rocks / cliffs of the other levels): auto made the snow glow at night
            m.SetTextureScale("_BaseMap", Vector2.one); m.SetTextureOffset("_BaseMap", Vector2.zero);
        }

        static void L10Normal(Material m, Texture n, float strength)
        {
            m.SetFloat("_UseNormalMap", n ? 1 : 0); if (n) m.SetTexture("_BumpMap", n); m.SetFloat("_BumpScale", strength);
        }

        static Dictionary<string, Material> L10U2Materials()
        {
            var all = new Dictionary<string, Material>();
            var team = Shader.Find("OpenZ/TeamLit"); var snow = Shader.Find("OpenZ/L10Snow");
            // ground: map, outer, bed (one shader, one look across the edge)
            foreach (var (n, role, sm) in new[] { ("M_L10_SnowMap", 0f, 0.12f), ("M_L10_SnowOuter", 1f, 0.12f), ("M_L10_SnowBed", 2f, 0.05f), ("M_L10_SnowFloor", 3f, 0.12f) })
            {
                var m = L10Mat(n, snow);
                m.SetTexture("_GroundPaint", L10Load<Texture>($"{L10Tex}/L10_ground_paint.png"));
                m.SetTexture("_OuterPaint", L10Load<Texture>($"{L10TexOuter}/L10_outer_paint.png"));
                m.SetTexture("_EdgeBlend", L10Load<Texture>($"{L10TexOuter}/L10_edge_blend_ground.png"));
                m.SetTexture("_SnowDetail", L10Load<Texture>($"{L10Tex}/L10_snow_detail.png"));
                m.SetVector("_EnvRect", new Vector4(-24, -244, 1f / 228, 1f / 268)); m.SetFloat("_DetailTile", 4); m.SetFloat("_DetailStrength", 1f);
                m.SetFloat("_Role", role); m.SetFloat("_Smoothness", sm); m.SetVector("_LumRule", new Vector4(0.45f, 0.62f, 0, 0)); m.SetColor("_BaseColor", Color.white);
                m.SetVector("_UnderIce", new Vector4(-0.17f, 6f, 0.6f, 0.03f)); m.SetColor("_BedColor", new Color(67 / 255f, 80 / 255f, 94 / 255f, 1));
                m.SetColor("_SnowColor", new Color(232 / 255f, 237 / 255f, 245 / 255f, 1));                                  // the map's ground paint median   // the map's lake bed paint median (2,740 water tiles)
                all[n] = m;
            }
            // rim rock, rock tops, snow pillows (outer kit manifest)
            {
                var m = L10Mat("M_CliffV3_Rock_L10", team); L10RockLook(m, true);
                m.SetTexture("_BaseMap", L10Load<Texture>($"{L10TexOuter}/cliffv3_rock_L10_albedo.png")); m.SetFloat("_UseVertexColor", 1); m.SetFloat("_VertexColorSRGB", 1); m.SetFloat("_Smoothness", 0.05f);
                L10Normal(m, L10Load<Texture>($"{L10TexOuter}/cliffv3_rock_L10_normal.png"), 1f); all[m.name] = m;
                var t = L10Mat("M_CliffV3_Top_L10", team); L10RockLook(t, true);
                t.SetTexture("_BaseMap", L10Load<Texture>($"{L10TexOuter}/cliffv3_top_L10_albedo.png")); t.SetFloat("_UseVertexColor", 1); t.SetFloat("_VertexColorSRGB", 1); t.SetFloat("_Smoothness", 0.05f);
                L10Normal(t, L10Load<Texture>($"{L10TexOuter}/cliffv3_top_L10_normal.png"), 1f); all[t.name] = t;
                var s = L10Mat("M_CliffV3_Snow_L10", team); L10RockLook(s, false);
                s.SetTexture("_BaseMap", L10Load<Texture>($"{L10TexOuter}/cliffv3_top_L10_albedo.png")); s.SetFloat("_UseVertexColor", 1); s.SetFloat("_VertexColorSRGB", 1); s.SetFloat("_Smoothness", 0.05f);
                L10Normal(s, null, 1f); all[s.name] = s;
            }
                                                                             
            {
                var b = L10Mat("M_RockZ_WinterBasalt", team); L10RockLook(b, false);
                b.SetTexture("_BaseMap", L10Load<Texture>($"{L10TexWall}/L10_Basalt_albedo.png")); b.SetFloat("_UseVertexColor", 1); b.SetFloat("_VertexColorSRGB", 1);
                L10Normal(b, L10Load<Texture>($"{L10TexWall}/L10_Basalt_normal.png"), 1f);
                b.SetFloat("_UseMaskMap", 1); b.SetTexture("_MaskMap", L10Load<Texture>($"{L10TexWall}/L10_Basalt_mask.png")); b.SetFloat("_Smoothness", 1f);
                b.SetFloat("_SeeThru", 1); all[b.name] = b;
                var w = L10Mat("M_RockZ_Winter", team); L10RockLook(w, false);
                w.SetTexture("_BaseMap", L10Load<Texture>($"{L10TexWall}/rockz2_atlas_WinterWall.png")); w.SetFloat("_UseVertexColor", 1); w.SetFloat("_VertexColorSRGB", 1);
                w.SetFloat("_Smoothness", 0.05f); L10Normal(w, null, 1f); w.SetFloat("_SeeThru", 1); all[w.name] = w;
            }
            //                                                                                                                            
            foreach (var f in Directory.GetFiles(Path.Combine(L10MeshyKit, "fbx"), "WIN_*.fbx").Select(Path.GetFileNameWithoutExtension).Where(x => !x.Contains("_LOD")))
            {
                string n = f.Substring(4);
                var m = L10Mat("M_" + f, team); L10RockLook(m, false);
                m.SetTexture("_BaseMap", L10Load<Texture>($"{L10TexMeshy}/{f}_albedo.png")); m.SetFloat("_UseVertexColor", 0);
                L10Normal(m, L10Load<Texture>($"{L10TexMeshy}/{f}_normal.png"), 1f);
                bool rocky = n.StartsWith("rock_") || n.StartsWith("mountain_") || n.StartsWith("hill_");
                bool ice = n.StartsWith("ice");
                m.SetFloat("_Smoothness", ice ? 0.45f : n.StartsWith("pine") || n.StartsWith("bush") ? 0.08f : n.StartsWith("prop_") ? 0.25f : 0.12f);
                m.SetFloat("_Metallic", 0);
                if (rocky) { m.SetColor("_DarkColor", new Color(0.075f, 0.072f, 0.085f, 1)); m.SetFloat("_DarkThreshold", 0.14f); }   // basalt 22-42 under the target: lifted in the darks only (snow untouched)
                else { m.SetColor("_DarkColor", new Color(0, 0, 0, 1)); m.SetFloat("_DarkThreshold", 0.12f); }
                all[m.name] = m;
            }
            return all;
        }

        // ---------------------------------------------------------------------------------------------------------------- placement
        static Mesh L10MeshIn(string fbx, string name = null)
        {
            var ms = AssetDatabase.LoadAllAssetsAtPath(fbx).OfType<Mesh>();
            return name == null ? ms.FirstOrDefault() : ms.FirstOrDefault(x => x.name == name);
        }

        [System.Serializable] class L10Item { public string id, piece, piece_lod0, ring, zone; public int lod; public float x, y, z, scale, unity_yaw_deg, tilt_deg, tilt_heading_deg, out_m; }
        [System.Serializable] class L10Items { public L10Item[] items; }
        [System.Serializable] class L10Placement { public L10Items surroundings; }

        [MenuItem("OpenZ/L10 The Wall/4 Place U2 in the open scene (rim, outer land, rock wall, models, map edge)")]
        public static string L10PlaceU2()
        {
            var sc = EditorSceneManager.GetActiveScene();
            if (sc.name != OzWinter.Scene) { string why = "[OpenZ] L10 U2: open " + OzWinter.Scene + " first (open: " + sc.name + ")"; Debug.LogError(why); return why; }
            var mats = L10U2Materials();
            var sb = new System.Text.StringBuilder();
            var env = GameObject.Find("Environment");
            if (!env) return "[OpenZ] L10 U2: no Environment in the scene";

            // 1. the environment: old border rock out, water sheet and river bed clipped at the map, map ground on the shared snow shader
            foreach (var n in new[] { "TER_Apron", "TER_Cliffs" }) { var t = env.transform.Find(n); if (t) t.gameObject.SetActive(false); }
            var ter = env.transform.Find("TER_Ground"); if (ter) ter.GetComponent<MeshRenderer>().sharedMaterial = mats["M_L10_SnowMap"];
            {   // the river bed stays whole: it is the floor of the 24 m apron channels under the outer kit's ice (only a lower copy of an old run is put back)
                var bed = env.transform.Find("TER_RiverBed"); var bedSrc = L10MeshIn($"{Env}/L10_environment.fbx", "TER_RiverBed");
                if (bed && bedSrc) bed.GetComponent<MeshFilter>().sharedMesh = bedSrc;
            }
            foreach (var n in new[] { "WAT_Water" })
            {
                var t = env.transform.Find(n); if (!t) { sb.AppendLine("missing " + n); continue; }
                var src = L10MeshIn($"{Env}/L10_environment.fbx", n) ?? L10MeshIn($"{Env}/L10_environment.fbx", t.GetComponent<MeshFilter>().sharedMesh.name.Replace("_clip", ""));
                if (!src) { sb.AppendLine("no source mesh for " + n); continue; }
                var clip = L10ClipMesh(src, t.localToWorldMatrix, L10Map, n + "_clip");
                Directory.CreateDirectory($"{L10OutModels}/Clip");
                string ap = $"{L10OutModels}/Clip/{n}_clip.asset";
                var old = AssetDatabase.LoadAssetAtPath<Mesh>(ap);
                if (old) { EditorUtility.CopySerialized(clip, old); clip = old; } else AssetDatabase.CreateAsset(clip, ap);
                t.GetComponent<MeshFilter>().sharedMesh = clip;
                sb.AppendLine($"{n}: {src.triangles.Length / 3} -> {clip.triangles.Length / 3} triangles inside the map rectangle");
            }

            // 2. rim and outer land
            var old2 = GameObject.Find("L10_Outer"); if (old2) Object.DestroyImmediate(old2);
            var root = new GameObject("L10_Outer");
            var matIce = AssetDatabase.LoadAssetAtPath<Material>($"{MatEnv}/M_L10_IceWater.mat");
            int rend = 0; var unknown = new HashSet<string>();
            foreach (var f in new[] { "L10_cliffs_v3", "L10_outer_v3" })
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{L10OutModels}/{f}.fbx");
                if (!prefab) { sb.AppendLine("missing model " + f + ": run menu 3"); continue; }
                var go = (GameObject)Object.Instantiate(prefab, root.transform); go.name = f;
                foreach (var r in go.GetComponentsInChildren<MeshRenderer>(true))
                {
                    string on = r.gameObject.name;
                    if (on.StartsWith("COL_") || on.StartsWith("MRK")) { r.gameObject.SetActive(false); continue; }   // the environment's own collider stays the one the game reads
                    var ms = r.sharedMaterials; var nm = new Material[ms.Length];
                    for (int i = 0; i < ms.Length; i++)
                    {
                        string mn = ms[i] ? ms[i].name.Split('.')[0] : "";
                        Material m = null;
                        if (mats.TryGetValue(mn, out var direct)) m = direct;
                        else if (mn.StartsWith("M_L10_Ground")) m = on.StartsWith("OUT3_") ? mats["M_L10_SnowOuter"] : on.StartsWith("GND3") ? mats["M_L10_SnowFloor"] : mats["M_L10_SnowMap"];
                        else if (mn.StartsWith("M_L10_LakeBed")) m = mats["M_L10_SnowBed"];
                        else if (mn.StartsWith("M_L10_IceWater")) m = matIce;
                        if (!m) { unknown.Add(on + ":" + mn); m = ms[i]; }
                        nm[i] = m;
                    }
                    r.sharedMaterials = nm; rend++;
                    bool ice = on.StartsWith("OUT3_Ice"), flatGround = on.StartsWith("OUT3_Ground") || on.StartsWith("OUT3_Bed") || on.StartsWith("GND3");
                    r.shadowCastingMode = ice || flatGround ? UnityEngine.Rendering.ShadowCastingMode.Off : UnityEngine.Rendering.ShadowCastingMode.On;
                    r.receiveShadows = true;
                }
            }
            sb.AppendLine($"rim and outer land: {rend} renderers" + (unknown.Count > 0 ? "; materials not known: " + string.Join(", ", unknown) : ""));
            sb.AppendLine(L10WeldEdge(root.transform, env.transform));
            sb.AppendLine(L10TrimRim(root.transform));
            sb.AppendLine(L10EastSaddles(root.transform, mats));

            //                                                                                      
            var pl = JsonUtility.FromJson<L10Placement>(File.ReadAllText(Path.Combine(L10OuterExport, "L10_outer_placement.json")));
            var pieces = new GameObject("Pieces"); pieces.transform.SetParent(root.transform, false);
            var meshCache = new Dictionary<string, Mesh>(); int placed = 0, missing = 0;
            foreach (var it in pl.surroundings.items)
            {
                if (!meshCache.TryGetValue(it.piece, out var mesh)) meshCache[it.piece] = mesh = L10MeshIn($"{L10MeshyModels}/{it.piece}.fbx");
                if (!mesh || !mats.TryGetValue("M_" + it.piece_lod0, out var mat)) { missing++; continue; }
                var g = new GameObject(it.id + "_" + it.piece);
                g.transform.SetParent(pieces.transform, false);
                float a = (it.tilt_heading_deg + 90f) * Mathf.Deg2Rad;
                var tilt = it.tilt_deg != 0 ? Quaternion.AngleAxis(-it.tilt_deg, new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a))) : Quaternion.identity;
                g.transform.SetPositionAndRotation(new Vector3(it.x, it.y, it.z), tilt * Quaternion.Euler(0, it.unity_yaw_deg, 0));
                g.transform.localScale = Vector3.one * it.scale;
                g.AddComponent<MeshFilter>().sharedMesh = mesh;
                var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = mat;
                r.shadowCastingMode = it.ring == "near" ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
                placed++;
            }
            sb.AppendLine($"pieces: {placed} placed, {missing} without mesh / material");
            sb.AppendLine(L10Islets(root.transform, mats));

            // 4. the destructible rock wall: one slice per rock tile, on the scene's rock objects
            sb.AppendLine(L10PlaceWall(mats));

            EditorSceneManager.MarkSceneDirty(sc); EditorSceneManager.SaveScene(sc); AssetDatabase.SaveAssets();
            string r2 = "[OpenZ] L10 U2 placed:\n" + sb;
            Debug.Log(r2); return r2;
        }

        /// <summary>The map edge without a step: the outer ground's vertices within WeldM outside the map rectangle are drawn to the map's own
        /// surface height at the nearest edge point (map ground, cliff-tile floor patch, river bed: the highest), smoothstep over WeldM, so
        /// the outer land leaves the map at the map's own height and shape, then rolls into its own relief. Copies of the meshes are
        /// saved (Models/Environment/L10/Clip/*_weld.asset); the FBX stays as delivered.</summary>
        const float WeldM = 6f;
        static string L10WeldEdge(Transform outerRoot, Transform env)
        {
            var tmp = new List<GameObject>(); var inner = new List<MeshCollider>();
            void Col(Transform src)
            {
                if (!src) return; var mf = src.GetComponent<MeshFilter>(); if (!mf || !mf.sharedMesh) return;
                var g = new GameObject("tmp_weld_" + src.name); g.transform.SetPositionAndRotation(src.position, src.rotation); g.transform.localScale = src.lossyScale;
                var c = g.AddComponent<MeshCollider>(); c.sharedMesh = mf.sharedMesh; tmp.Add(g); inner.Add(c);
            }
            Col(env.Find("TER_Ground")); Col(env.Find("TER_RiverBed"));
            foreach (var t in outerRoot.GetComponentsInChildren<Transform>(true)) if (t.name == "GND3_FloorPatch") Col(t);
            float Inner(Vector3 p)
            {
                float best = float.NegativeInfinity;
                foreach (var c in inner) if (c.Raycast(new Ray(new Vector3(p.x, 200, p.z), Vector3.down), out var h, 400)) best = Mathf.Max(best, h.point.y);
                return best;
            }
            int meshes = 0, moved = 0; float worst = 0; Directory.CreateDirectory($"{L10OutModels}/Clip");
            try
            {
                foreach (var mf in outerRoot.GetComponentsInChildren<MeshFilter>(true))
                {
                    string n = mf.gameObject.name;
                    if (!n.StartsWith("OUT3_Ground_") || n.Contains("_Far")) continue;
                    var src = mf.sharedMesh; var v = src.vertices; var M = mf.transform.localToWorldMatrix; var Mi = M.inverse;
                    var changed = new bool[v.Length]; int mv = 0;
                    for (int i = 0; i < v.Length; i++)
                    {
                        var p = M.MultiplyPoint3x4(v[i]);
                        float dx = Mathf.Max(Mathf.Max(L10Map.xMin - p.x, p.x - L10Map.xMax), 0), dz = Mathf.Max(Mathf.Max(L10Map.yMin - p.z, p.z - L10Map.yMax), 0);
                        float d = Mathf.Sqrt(dx * dx + dz * dz);
                        if (d <= 0 || d > WeldM) continue;
                        var e = new Vector3(Mathf.Clamp(p.x, L10Map.xMin + 0.05f, L10Map.xMax - 0.05f), 0, Mathf.Clamp(p.z, L10Map.yMin + 0.05f, L10Map.yMax - 0.05f));
                        float hi = Inner(e); if (float.IsNegativeInfinity(hi)) continue;
                        float k = Mathf.SmoothStep(0, 1, d / WeldM), ny = Mathf.Lerp(hi, p.y, k);
                        worst = Mathf.Max(worst, Mathf.Abs(ny - p.y)); p.y = ny; v[i] = Mi.MultiplyPoint3x4(p); changed[i] = true; mv++;
                    }
                    if (mv == 0) continue;
                    var m = Object.Instantiate(src); m.name = n + "_weld"; m.vertices = v;
                    var keep = src.normals; m.RecalculateNormals(); var fresh = m.normals;
                    for (int i = 0; i < keep.Length; i++) if (!changed[i]) fresh[i] = keep[i];
                    m.normals = fresh; m.RecalculateBounds();
                    string ap = $"{L10OutModels}/Clip/{n}_weld.asset";
                    var old = AssetDatabase.LoadAssetAtPath<Mesh>(ap);
                    if (old) { EditorUtility.CopySerialized(m, old); m = old; } else AssetDatabase.CreateAsset(m, ap);
                    mf.sharedMesh = m; meshes++; moved += mv;
                }
            }
            finally { foreach (var g in tmp) Object.DestroyImmediate(g); }
            return $"map-edge weld: {meshes} outer ground meshes, {moved} vertices within {WeldM} m outside the map drawn to the map's edge height (largest move {worst:0.00} m)";
        }

                                                                                                                                                 
                                                                                                                                                
                                                                                                                                                         
        const float ThinM = 2.6f, LowM = 2.3f, ThinTallM = 3.5f;
        static string L10TrimRim(Transform outerRoot)
        {
            var sb = new System.Text.StringBuilder("rim rock trim:");
            foreach (var mf in outerRoot.GetComponentsInChildren<MeshFilter>(true))
            {
                if (!mf.gameObject.name.StartsWith("CLF3_Rock_") && !mf.gameObject.name.StartsWith("OUT3_Rock_")) continue;
                var src = mf.sharedMesh; var v = src.vertices; var M = mf.transform.localToWorldMatrix;
                var key = new Dictionary<Vector3Int, int>(); var id = new int[v.Length];
                for (int i = 0; i < v.Length; i++) { var k = Vector3Int.RoundToInt(v[i] * 1000); if (!key.TryGetValue(k, out var q)) { q = key.Count; key[k] = q; } id[i] = q; }
                var par = Enumerable.Range(0, key.Count).ToArray();
                int F(int x) { while (par[x] != x) { par[x] = par[par[x]]; x = par[x]; } return x; }
                var subTris = Enumerable.Range(0, src.subMeshCount).Select(s => src.GetTriangles(s)).ToArray();
                foreach (var t in subTris) for (int i = 0; i < t.Length; i += 3) { int a = F(id[t[i]]); par[F(id[t[i + 1]])] = a; par[F(id[t[i + 2]])] = F(a); }
                var box = new Dictionary<int, Bounds>();
                foreach (var t in subTris) for (int i = 0; i < t.Length; i++) { int r = F(id[t[i]]); var w = M.MultiplyPoint3x4(v[t[i]]); if (box.TryGetValue(r, out var b)) { b.Encapsulate(w); box[r] = b; } else box[r] = new Bounds(w, Vector3.zero); }
                var drop = new HashSet<int>(box.Where(kv => Mathf.Min(kv.Value.size.x, kv.Value.size.z) < ThinM || kv.Value.max.y < LowM
                    || (Mathf.Min(kv.Value.size.x, kv.Value.size.z) < ThinTallM && kv.Value.max.y > 4.5f && kv.Value.size.x * kv.Value.size.z < 40f)).Select(kv => kv.Key));   // thin and tall: the A04 rock
                if (drop.Count == 0) continue;
                var m = Object.Instantiate(src); m.name = mf.gameObject.name + "_trim";
                for (int s = 0; s < subTris.Length; s++)
                {
                    var keep = new List<int>(); var t = subTris[s];
                    for (int i = 0; i < t.Length; i += 3) if (!drop.Contains(F(id[t[i]]))) { keep.Add(t[i]); keep.Add(t[i + 1]); keep.Add(t[i + 2]); }
                    m.SetTriangles(keep, s);
                }
                m.RecalculateBounds();
                string ap = $"{L10OutModels}/Clip/{m.name}.asset"; var old = AssetDatabase.LoadAssetAtPath<Mesh>(ap);
                if (old) { EditorUtility.CopySerialized(m, old); m = old; } else AssetDatabase.CreateAsset(m, ap);
                mf.sharedMesh = m;
                sb.Append($" {mf.gameObject.name} {drop.Count} of {box.Count} parts out (" + string.Join(" ", drop.Select(d => $"{box[d].center.x:0},{box[d].center.z:0}")) + ");");
            }
            return sb.ToString();
        }

                                                                                                                                       
                                                                                                                                           
                                                                                                                                 
        static readonly float[] SaddleZ = { -33f, -79f, -121f, -163f, -199f };
        static string L10EastSaddles(Transform outerRoot, Dictionary<string, Material> mats)
        {
            var par = new GameObject("EastSaddles"); par.transform.SetParent(outerRoot, false);
            var rocks = outerRoot.GetComponentsInChildren<MeshFilter>(true).Where(f => f.gameObject.name == "CLF3_Rock_E" || f.gameObject.name == "OUT3_Rock_E").ToList();
            var pts = new List<Vector3>(); foreach (var f in rocks) { var M = f.transform.localToWorldMatrix; foreach (var v in f.sharedMesh.vertices) pts.Add(M.MultiplyPoint3x4(v)); }
            var ground = GameObject.Find("COL_Terrain")?.GetComponent<Collider>();
            var sb = new System.Text.StringBuilder("east saddles:"); var rng = new System.Random(1077); int k = 0;
            foreach (float z0 in SaddleZ)
            {
                float b = 3.8f + (float)rng.NextDouble() * 2.2f, xw = 173.2f, xe = 188f;
                var near = pts.Where(p => Mathf.Abs(p.z - z0) < b && p.x > xw && p.x < xe).ToList();
                float top = near.Count > 0 ? near.Max(p => p.y) : 0f;
                if (top < 4f) { sb.Append($" z {z0:0} skipped (ridge top {top:0.0} m: no ridge to break there)"); continue; }   // a drift on flat land reads as a blob
                float H = Mathf.Min(top + 0.45f, 4.6f), cx = 180.5f, a = 7.3f;                    // a high crag pokes through the drift (never one smooth dome over it)
                const int N = 28; var verts = new List<Vector3>(); var uvs = new List<Vector2>(); var cols = new List<Color>(); var tris = new List<int>();
                float seed = (float)rng.NextDouble() * 50f;
                for (int j = 0; j <= N; j++) for (int i = 0; i <= N; i++)
                    {
                        float u = i / (float)N * 2 - 1, v = j / (float)N * 2 - 1;
                        float x = Mathf.Max(cx + u * a, xw), z = z0 + v * b * (1f + 0.25f * Mathf.Sin(u * 2.1f + seed));
                        float r2 = Mathf.Clamp01(u * u + v * v);
                        float g0 = ground && ground.Raycast(new Ray(new Vector3(x, 100, z), Vector3.down), out var hit, 200) ? hit.point.y : 0f;
                        float bump = ((Mathf.PerlinNoise(x * 0.35f + seed, z * 0.35f) - 0.5f) * 0.9f + (Mathf.PerlinNoise(x * 1.1f, z * 1.1f + seed) - 0.5f) * 0.25f) * (1 - r2);
                        float y = Mathf.Lerp(Mathf.Min(g0, 0f) - 0.35f, H + bump, Mathf.Pow(1 - r2, 0.42f));   // the rim of the drift goes under the snow land
                        verts.Add(new Vector3(x, y, z)); uvs.Add(new Vector2(x / 8f, z / 8f)); cols.Add(new Color(1f - 0.07f * r2, 1f - 0.07f * r2, 1f - 0.07f * r2, 1));
                    }
                for (int j = 0; j < N; j++) for (int i = 0; i < N; i++) { int q = j * (N + 1) + i; tris.AddRange(new[] { q, q + N + 1, q + 1, q + 1, q + N + 1, q + N + 2 }); }
                var m = new Mesh { name = $"L10_EastSaddle_{k}" }; m.SetVertices(verts); m.SetUVs(0, uvs); m.SetColors(cols); m.SetTriangles(tris, 0); m.RecalculateNormals(); m.RecalculateTangents(); m.RecalculateBounds();
                string ap = $"{L10OutModels}/Clip/{m.name}.asset"; var old = AssetDatabase.LoadAssetAtPath<Mesh>(ap);
                if (old) { EditorUtility.CopySerialized(m, old); m = old; } else AssetDatabase.CreateAsset(m, ap);
                var g = new GameObject(m.name); g.transform.SetParent(par.transform, false);
                g.AddComponent<MeshFilter>().sharedMesh = m; var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = mats["M_CliffV3_Snow_L10"];
                sb.Append($" z {z0:0} (ridge top {top:0.0} m, {2 * b:0.0} m long)"); k++;
            }
            return sb.ToString();
        }

        /// <summary>The small cliff-tile islets in the map's water (2-6 m, pill-shaped snow in the kit): a heap of snowy boulders from the
        /// models kit on each (3.8-4.5 m, 1.4-1.9 m high: unit size), turned along the islet, so no pill outline is left.</summary>
        static string L10Islets(Transform outerRoot, Dictionary<string, Material> mats)
        {
            var w = OpenZ.Sim.ZWorld.Create(Resources.Load<TextAsset>("OpenZ/default_settings").text, Resources.Load<TextAsset>($"OpenZ/Maps/{OzWinter.Level}_grid").text, 1);
            var map = w.Map; int W = map.WidthPix / 16, H = map.HeightPix / 16;
            bool Imp(int x, int y) => map.ClassAt(x, y) == OpenZ.Sim.ZClass.Impassable;
            bool Wat(int x, int y) { var c = map.ClassAt(x, y); return c == OpenZ.Sim.ZClass.Water || c == OpenZ.Sim.ZClass.DeepWater; }
            var rockT = new HashSet<(int, int)>(); foreach (var o in w.Objects) if (o.Type == "rock") { rockT.Add((o.LocX / 16, o.LocY / 16)); rockT.Add((o.LocX / 16, o.LocY / 16 + 1)); rockT.Add((o.LocX / 16, o.LocY / 16 + 2)); }
            var parent = new GameObject("Islets"); parent.transform.SetParent(outerRoot, false);
            var ground = GameObject.Find("COL_Terrain")?.GetComponent<Collider>();
            var seen = new HashSet<(int, int)>(); int made = 0; var rng = new System.Random(1010);
            var sb = new System.Text.StringBuilder();
            for (int y = 0; y < H; y++) for (int x = 0; x < W; x++)
                {
                    if (seen.Contains((x, y)) || !Imp(x, y)) continue;
                    var tl = new List<(int x, int y)>(); var q = new Queue<(int, int)>(); q.Enqueue((x, y)); seen.Add((x, y));
                    while (q.Count > 0) { var (cx, cy) = q.Dequeue(); tl.Add((cx, cy)); foreach (var (dx, dy) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) }) { int nx = cx + dx, ny = cy + dy; if (nx < 0 || ny < 0 || nx >= W || ny >= H || seen.Contains((nx, ny)) || !Imp(nx, ny)) continue; seen.Add((nx, ny)); q.Enqueue((nx, ny)); } }
                    if (tl.Count > 6 || tl.Any(t => rockT.Contains(t))) continue;
                    int nb = 0, nw = 0; var set = new HashSet<(int, int)>(tl);
                    foreach (var (cx, cy) in tl) foreach (var (dx, dy) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) }) { int nx = cx + dx, ny = cy + dy; if (nx < 0 || ny < 0 || nx >= W || ny >= H || set.Contains((nx, ny))) continue; nb++; if (Wat(nx, ny)) nw++; }
                    if (nb == 0 || nw * 2 < nb) continue;                                              // an islet: at least half its sides are water
                    float minX = tl.Min(t => t.x), maxX = tl.Max(t => t.x), minY = tl.Min(t => t.y), maxY = tl.Max(t => t.y);
                    var c = new Vector3((minX + maxX) + 1, 0, -((minY + maxY) + 1));
                    float lenX = (maxX - minX + 1) * 2, lenZ = (maxY - minY + 1) * 2, len = Mathf.Max(lenX, lenZ);
                    if (ground && ground.Raycast(new Ray(c + Vector3.up * 100, Vector3.down), out var hit, 200)) c.y = hit.point.y;
                    string piece = rng.Next(2) == 0 ? "WIN_rock_boulders_a" : "WIN_rock_boulders_b";
                    var mesh = L10MeshIn($"{L10MeshyModels}/{piece}.fbx"); if (!mesh) continue;
                    float s = Mathf.Clamp(len / 3.9f * 1.05f, 0.75f, 1.35f);
                    float yaw = (lenX >= lenZ ? 90f : 0f) + (float)(rng.NextDouble() * 30 - 15) + (rng.Next(2) == 0 ? 0 : 180);
                    var g = new GameObject($"ISL_{tl[0].x}_{tl[0].y}_{piece}"); g.transform.SetParent(parent.transform, false);
                    g.transform.SetPositionAndRotation(c + Vector3.down * 0.15f, Quaternion.Euler(0, yaw, 0)); g.transform.localScale = new Vector3(s, s * (0.85f + (float)rng.NextDouble() * 0.3f), s);
                    g.AddComponent<MeshFilter>().sharedMesh = mesh; var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = mats["M_" + piece];
                    made++; sb.Append($" {tl[0].x},{tl[0].y}({tl.Count})");
                }
            return $"islets: {made} boulder heaps on small cliff-tile islets:{sb}";
        }

        [System.Serializable] class L10Slice { public string scene_object, kind; public int wall; public int[] tile; public float[] unity_local_pos; }

        static string L10PlaceWall(Dictionary<string, Material> mats)
        {
            var text = File.ReadAllText(Path.Combine(L10WallExport, "l10_rockwall_manifest.json"));
            // the slices table is a map of name -> slice: read the names with a light scan, each value with JsonUtility
            var slices = new List<(string name, L10Slice s)>();
            int at = text.IndexOf("\"slices\"");
            var rx = new System.Text.RegularExpressions.Regex("\"(L10Rock_\\d+_\\d+_(?:Pillar|Damaged))\"\\s*:\\s*\\{");
            foreach (System.Text.RegularExpressions.Match m in rx.Matches(text, at))
            {
                int start = m.Index + m.Length - 1, depth = 0, end = start;
                for (int i = start; i < text.Length; i++) { if (text[i] == '{') depth++; else if (text[i] == '}') { depth--; if (depth == 0) { end = i; break; } } }
                slices.Add((m.Groups[1].Value, JsonUtility.FromJson<L10Slice>(text.Substring(start, end - start + 1))));
            }
            var zod = GameObject.Find("ZodObjects"); if (!zod) return "wall: no ZodObjects";
            var byName = new Dictionary<string, Transform>(); foreach (Transform t in zod.transform) byName[t.name] = t;
            var ground = GameObject.Find("COL_Terrain")?.GetComponent<Collider>();
            var chunks = Enumerable.Range(0, 8).Select(i => L10MeshIn($"{L10WallModels}/RockZ_Winter_Chunk_{i}.fbx")).Where(x => x).ToArray();
            var meshes = new Dictionary<string, Mesh>();
            foreach (var f in Directory.GetFiles(L10WallModels, "L10_RockWall_*.fbx")) foreach (var m in AssetDatabase.LoadAllAssetsAtPath(f.Replace('\\', '/')).OfType<Mesh>()) meshes[m.name] = m;
            var rockMats = new[] { mats["M_RockZ_WinterBasalt"], mats["M_RockZ_Winter"] };
            // one ground height per wall (the lowest of its tiles: nothing floats; where the ground is higher the drift foot sinks in), so the
            // snow seams between slices stay exact
            var wallY = new Dictionary<int, float>(); var spread = new Dictionary<int, float>();
            foreach (var g in slices.Where(x => x.s.kind == "Pillar").GroupBy(x => x.s.wall))
            {
                var hs = new List<float>();
                foreach (var (_, s) in g)
                {
                    var p = new Vector3(s.unity_local_pos[0], 0, s.unity_local_pos[2]);
                    if (ground && ground.Raycast(new Ray(p + Vector3.up * 200, Vector3.down), out var hit, 400)) hs.Add(hit.point.y);
                }
                hs.Sort(); wallY[g.Key] = hs.Count > 0 ? hs[0] : 0; spread[g.Key] = hs.Count > 0 ? hs[hs.Count - 1] - hs[0] : 0;
            }
            int made = 0, noObj = 0, noMesh = 0;
            foreach (var (name, s) in slices.Where(x => x.s.kind == "Pillar"))
            {
                if (!byName.TryGetValue(s.scene_object, out var t)) { noObj++; continue; }
                string dn = name.Replace("_Pillar", "_Damaged");
                if (!meshes.TryGetValue(name, out var pm) || !meshes.TryGetValue(dn, out var dm)) { noMesh++; continue; }
                if (PrefabUtility.IsPartOfPrefabInstance(t.gameObject)) PrefabUtility.UnpackPrefabInstance(PrefabUtility.GetOutermostPrefabInstanceRoot(t.gameObject), PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                for (int i = t.childCount - 1; i >= 0; i--) Object.DestroyImmediate(t.GetChild(i).gameObject);
                foreach (var oldc in t.GetComponents<Component>()) if (!(oldc is Transform)) Object.DestroyImmediate(oldc);
                t.SetPositionAndRotation(new Vector3(s.unity_local_pos[0], wallY[s.wall], s.unity_local_pos[2]), Quaternion.identity); t.localScale = Vector3.one;
                var rp = t.gameObject.AddComponent<RockPillar>();
                rp.pillar = L10Part(t, "Pillar", pm, rockMats, true);
                rp.damaged = L10Part(t, "Damaged", dm, rockMats, false);
                rp.rubble = null; rp.chunks = chunks; rp.chunkMaterial = rockMats[0];
                made++;
            }
            return $"wall: {made} slices placed ({noObj} without a scene rock, {noMesh} without a mesh), chunks {chunks.Length}; wall ground y " +
                   string.Join(", ", wallY.OrderBy(k => k.Key).Select(k => $"{k.Key}: {k.Value:0.00} (spread {spread[k.Key]:0.00})"));
        }

        static GameObject L10Part(Transform parent, string name, Mesh mesh, Material[] mats, bool active)
        {
            var go = new GameObject(name); go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterials = mesh.subMeshCount > 1 ? mats : new[] { mats[0] };
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On; mr.receiveShadows = true;
            go.SetActive(active); return go;
        }

        /// <summary>A copy of the mesh with every triangle cut to the world rectangle (exact edge: polygon clip, all vertex data interpolated).</summary>
        static Mesh L10ClipMesh(Mesh src, Matrix4x4 toWorld, Rect r, string name)
        {
            var v = src.vertices; var n = src.normals; var uv = src.uv; var uv2 = src.uv2; var col = src.colors; var tan = src.tangents;
            bool hn = n.Length == v.Length, hu = uv.Length == v.Length, hu2 = uv2.Length == v.Length, hc = col.Length == v.Length, ht = tan.Length == v.Length;
            var toLocal = toWorld.inverse;
            var oV = new List<Vector3>(); var oN = new List<Vector3>(); var oU = new List<Vector2>(); var oU2 = new List<Vector2>(); var oC = new List<Color>(); var oT = new List<Vector4>();
            var subs = new List<List<int>>();
            for (int sm = 0; sm < src.subMeshCount; sm++)
            {
                var tri = src.GetTriangles(sm); var outTri = new List<int>(); subs.Add(outTri);
                for (int k = 0; k < tri.Length; k += 3)
                {
                    // vertex = (world position, source index weights)
                    var poly = new List<(Vector3 w, int a, int b, float t)>();
                    for (int j = 0; j < 3; j++) poly.Add((toWorld.MultiplyPoint3x4(v[tri[k + j]]), tri[k + j], tri[k + j], 0f));
                    bool allIn = poly.All(p => p.w.x >= r.xMin && p.w.x <= r.xMax && p.w.z >= r.yMin && p.w.z <= r.yMax);
                    // general clip: keep vertices as weighted sums of source vertices
                    var cur = poly.Select(p => (p.w, new Dictionary<int, float> { { p.a, 1f } })).ToList();
                    if (!allIn)
                    {
                        for (int plane = 0; plane < 4 && cur.Count > 0; plane++)
                        {
                            System.Func<Vector3, float> d = plane == 0 ? (System.Func<Vector3, float>)(w => w.x - r.xMin) : plane == 1 ? (w => r.xMax - w.x) : plane == 2 ? (w => w.z - r.yMin) : (w => r.yMax - w.z);
                            var nxt = new List<(Vector3, Dictionary<int, float>)>();
                            for (int i = 0; i < cur.Count; i++)
                            {
                                var A = cur[i]; var B = cur[(i + 1) % cur.Count];
                                float da = d(A.Item1), db = d(B.Item1);
                                if (da >= 0) nxt.Add(A);
                                if ((da >= 0) != (db >= 0))
                                {
                                    float t = da / (da - db); var w = new Dictionary<int, float>();
                                    foreach (var kv in A.Item2) w[kv.Key] = (w.TryGetValue(kv.Key, out var x) ? x : 0) + kv.Value * (1 - t);
                                    foreach (var kv in B.Item2) w[kv.Key] = (w.TryGetValue(kv.Key, out var x) ? x : 0) + kv.Value * t;
                                    nxt.Add((Vector3.Lerp(A.Item1, B.Item1, t), w));
                                }
                            }
                            cur = nxt;
                        }
                    }
                    if (cur.Count < 3) continue;
                    int b0 = oV.Count;
                    foreach (var (w, wt) in cur)
                    {
                        oV.Add(toLocal.MultiplyPoint3x4(w));
                        Vector3 nn = Vector3.zero; Vector2 u1 = Vector2.zero, u2 = Vector2.zero; Color c = Color.clear; Vector4 tt = Vector4.zero;
                        foreach (var kv in wt) { if (hn) nn += n[kv.Key] * kv.Value; if (hu) u1 += uv[kv.Key] * kv.Value; if (hu2) u2 += uv2[kv.Key] * kv.Value; if (hc) c += col[kv.Key] * kv.Value; if (ht) tt += tan[kv.Key] * kv.Value; }
                        if (hn) oN.Add(nn.normalized); if (hu) oU.Add(u1); if (hu2) oU2.Add(u2); if (hc) oC.Add(c); if (ht) oT.Add(tt);
                    }
                    for (int i = 1; i + 1 < cur.Count; i++) { outTri.Add(b0); outTri.Add(b0 + i); outTri.Add(b0 + i + 1); }
                }
            }
            var m = new Mesh { name = name, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            m.SetVertices(oV); if (hn) m.SetNormals(oN); if (hu) m.SetUVs(0, oU); if (hu2) m.SetUVs(1, oU2); if (hc) m.SetColors(oC); if (ht) m.SetTangents(oT);
            m.subMeshCount = subs.Count; for (int i = 0; i < subs.Count; i++) m.SetTriangles(subs[i], i);
            m.RecalculateBounds();
            return m;
        }
    }
}

// OpenZ (GPL-3.0) - version 1.6, level 10 "The Wall" (winter), kit l10_route (Unity step U1): the level's import and build menus.
// Copies the finished off-Unity kits into the project (map grid, environment model round 3, ground textures, ice edge model), sets their
// import settings, makes the level's four environment materials and builds the scene with OpenZSetup.BuildLevel("L10").
// Only level 10's own files are written: no model, material or prefab of another level. Safe to run twice (copies only what differs).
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
        const string L10Tex = Tex + "/L10";
        static string L10Kit => Path.Combine(OpenZPaths.RepoRoot, "work", "staging", "v1_6", "level10_winter");
        static string L10EnvExport => Path.Combine(L10Kit, "world", "environment_kit", "export");   // round 3 = the delivered one (never _work_round4_attempt)

        /// <summary>(source under the level kit, destination in the project).</summary>
        static IEnumerable<(string src, string dst)> L10Files()
        {
            string e = L10EnvExport;
            yield return (Path.Combine(L10Kit, "layout", "L10_grid.json"), $"{Root}/Resources/OpenZ/Maps/L10_grid.json");
            yield return (Path.Combine(e, "L10_environment.fbx"), $"{Env}/L10_environment.fbx");
            yield return (Path.Combine(e, "L10_environment.json"), $"{Env}/L10_environment.json");
            yield return (Path.Combine(e, "L10_ice_edge.fbx"), $"{Env}/L10_ice_edge.fbx");
            yield return (Path.Combine(e, "L10_ice_edge.json"), $"{Env}/L10_ice_edge.json");
            yield return (Path.Combine(e, "L10_ice_floes.json"), $"{Env}/L10_ice_floes.json");
            foreach (var t in new[] { "L10_ground_paint.png", "L10_ground_sdf.png", "L10_snow_detail.png", "L10_snow_depth.png", "L10_ice_mask.png" })
                yield return (Path.Combine(e, t), $"{L10Tex}/{t}");
            // the rock faces of the placeholder border rock (TER_Cliffs / TER_Apron) wear the rim kit's real stone until the rim kit replaces them (U2)
            yield return (Path.Combine(L10Kit, "world", "outer_world_kit", "export", "textures", "cliffv3_rock_L10_albedo.png"), $"{L10Tex}/L10_cliff_rock.png");
        }

        static bool SameFile(string a, string b)
        {
            if (!File.Exists(b)) return false;
            var fa = new FileInfo(a); var fb = new FileInfo(b);
            if (fa.Length != fb.Length) return false;
            using (var sa = File.OpenRead(a)) using (var sb = File.OpenRead(b))
            {
                var ba = new byte[1 << 16]; var bb = new byte[1 << 16];
                int na;
                while ((na = sa.Read(ba, 0, ba.Length)) > 0) { int nb = sb.Read(bb, 0, na); if (nb != na) return false; for (int i = 0; i < na; i++) if (ba[i] != bb[i]) return false; }
            }
            return true;
        }

        static void L10LinearTexture(string path, bool mips, bool uncompressed, TextureWrapMode wrap, bool r8 = false)
        {
            var ti = (TextureImporter)AssetImporter.GetAtPath(path);
            if (ti == null) { Debug.LogWarning("[OpenZ] L10: missing texture " + path); return; }
            ti.textureType = TextureImporterType.Default; ti.sRGBTexture = false; ti.mipmapEnabled = mips; ti.wrapMode = wrap;
            ti.filterMode = FilterMode.Bilinear; ti.maxTextureSize = 8192; ti.isReadable = false;
            ti.textureCompression = uncompressed ? TextureImporterCompression.Uncompressed : TextureImporterCompression.CompressedHQ;
            var ps = ti.GetDefaultPlatformTextureSettings(); ps.format = r8 ? TextureImporterFormat.R8 : uncompressed ? TextureImporterFormat.RGBA32 : TextureImporterFormat.Automatic;
            ps.textureCompression = ti.textureCompression; ps.maxTextureSize = 8192; ti.SetPlatformTextureSettings(ps);
            ti.SaveAndReimport();
        }

        /// <summary>Level 10's four environment materials (EnvMaterial asks this first; null = not a level 10 material).</summary>
        static Material L10EnvMaterial(string n)
        {
            Texture T(string f) => AssetDatabase.LoadAssetAtPath<Texture>($"{L10Tex}/{f}");
            switch (n)
            {
                case "M_L10_Ground": return SaveMat(MatEnv, n, Lit(T("L10_ground_paint.png"), 0.12f));      // the snow ground paint (the snow shader of step U3 takes its place)
                case "M_L10_LakeBed": return SaveMat(MatEnv, n, Lit(T("L10_ground_paint.png"), 0.05f));     // the bed colours are painted under every water area
                case "M_L10_CliffRock": return SaveMat(MatEnv, n, Cliff(T("L10_cliff_rock.png")));          // real stone (the rim kit's rock), triplanar
                case "M_L10_IceWater": return SaveMat(MatEnv, n, WaterStylized(false));                    // the game's water until the ice look of step U3
            }
            return null;
        }

        [MenuItem("OpenZ/L10 The Wall/1 Import the kits (grid, environment, textures, materials)")]
        public static string L10Import()
        {
            var log = new System.Text.StringBuilder(); int copied = 0, same = 0;
            foreach (var (src, dst) in L10Files())
            {
                if (!File.Exists(src)) { string why = "[OpenZ] L10: missing " + src + ": nothing imported"; Debug.LogError(why); return why; }
                if (SameFile(src, dst)) { same++; continue; }
                Directory.CreateDirectory(Path.GetDirectoryName(dst)); File.Copy(src, dst, true); copied++; log.AppendLine("copied " + dst);
            }
            AssetDatabase.Refresh();
            SetTexture($"{L10Tex}/L10_ground_paint.png", 8192, 16, TextureWrapMode.Clamp, false);
            SetTexture($"{L10Tex}/L10_cliff_rock.png", 2048, 8, TextureWrapMode.Repeat, false);
            L10LinearTexture($"{L10Tex}/L10_ground_sdf.png", false, true, TextureWrapMode.Clamp);
            L10LinearTexture($"{L10Tex}/L10_ice_mask.png", true, false, TextureWrapMode.Clamp);
            L10LinearTexture($"{L10Tex}/L10_snow_detail.png", true, false, TextureWrapMode.Repeat);
            L10LinearTexture($"{L10Tex}/L10_snow_depth.png", false, true, TextureWrapMode.Clamp, true);
            foreach (var f in new[] { "L10_environment", "L10_ice_edge" })
            {
                var imp = AssetImporter.GetAtPath($"{Env}/{f}.fbx") as ModelImporter;
                if (imp == null) { string why = "[OpenZ] L10: " + f + ".fbx did not import"; Debug.LogError(why); return why; }
                imp.indexFormat = ModelImporterIndexFormat.UInt32; imp.isReadable = f == "L10_environment"; imp.importCameras = false; imp.importLights = false;
                imp.bakeAxisConversion = true; imp.SaveAndReimport();
            }
            var model = $"{Env}/L10_environment.fbx"; var modelImp = (ModelImporter)AssetImporter.GetAtPath(model);
            var own = new HashSet<string> { "M_L10_Ground", "M_L10_LakeBed", "M_L10_CliffRock", "M_L10_IceWater" };
            var foreign = AssetDatabase.LoadAllAssetsAtPath(model).OfType<Material>().Select(m => m.name)
                .Concat(modelImp.GetExternalObjectMap().Keys.Where(k => k.type == typeof(Material)).Select(k => k.name))
                .Distinct().Where(nm => !own.Contains(nm) && nm != "No Name").ToList();
            if (foreign.Count > 0) { string why = "[OpenZ] L10: the model carries other materials (" + string.Join(", ", foreign) + "): nothing remapped"; Debug.LogError(why); return why; }
            RemapEnvironmentOf("L10_environment");
            string done = $"[OpenZ] L10 import: {copied} copied, {same} already the same; materials {string.Join(", ", own)}\n{log}";
            Debug.Log(done); return done;
        }

        [MenuItem("OpenZ/L10 The Wall/2 Build L10 The Wall Scene")] public static void BuildL10()
        {
            BuildLevel(OzWinter.Level);
            if (AssetDatabase.LoadAssetAtPath<GameObject>($"{L10OutModels}/L10_outer_v3.fbx")) L10PlaceU2();   // 1.6 kit l10_u2: rim, outer land, wall, models (Editor/OpenZSetup.L10U2.cs)
            if (AssetDatabase.LoadAssetAtPath<GameObject>($"{L10OutModels}/L10_outer_v3.fbx")) { L10PlaceU2b(); L10PlaceU2c(); L10PlaceU2d(); L10PlaceU3(); L10PlaceU8(); }
            L10Owner28Robots();   // 1.6 kit l10_owner28: the placed start robots as BS-01 (Editor/OpenZSetup.L10Owner28.cs)   // 1.6 kit l10_u2 round 3: + menu 6c; 1.6 kit l10_u7u8: + menus 5 and 10 after a rebuild  // 1.6 kit l10_u2 round 2: shores, bent outer banks, debris (Editor/OpenZSetup.L10U2b.cs)
        }

        /// <summary>The open level 10 scene against its map: markers, buildings, flags, units, rocks, build settings, card. No Play.</summary>
        [MenuItem("OpenZ/L10 The Wall/9 Check the open scene (no Play)")]
        public static string L10Check()
        {
            var sb = new System.Text.StringBuilder(); int pass = 0, all = 0;
            void Line(bool ok, string what) { all++; if (ok) pass++; sb.AppendLine((ok ? "PASS " : "FAIL ") + what); }
            var sc = EditorSceneManager.GetActiveScene();
            Line(sc.name == OzWinter.Scene, "open scene " + sc.name);
            var map = JsonUtility.FromJson<ZMapJson>(File.ReadAllText($"{Root}/Resources/OpenZ/Maps/L10_grid.json"));
            Line(map.width == 90 && map.height == 110 && map.objects.Length == 346, $"map {map.width} x {map.height}, {map.objects.Length} objects");
            var env = GameObject.Find("Environment");
            int mk = 0, mkOk = 0;
            if (env) foreach (Transform t in env.GetComponentsInChildren<Transform>())
                {
                    if (!t.name.StartsWith("MRK_tile_")) continue; mk++;
                    var p = t.name.Split('_'); int tx = int.Parse(p[2]), ty = int.Parse(p[3].Split('.')[0]);
                    if ((t.position - new Vector3(tx * 2 + 1, 0, -(ty * 2 + 1))).magnitude < 0.01f) mkOk++;
                }
            Line(mk == 4 && mkOk == 4, $"tile markers {mkOk} of {mk} where the grid says");
            var root = GameObject.Find("ZodObjects");
            int Count(string pre) => root ? root.transform.Cast<Transform>().Count(t => t.name.StartsWith(pre + "_")) : 0;
            Line(Count("fort_front") + Count("fort_back") == 2, "forts " + (Count("fort_front") + Count("fort_back")));
            Line(Count("flag") == 9, "flags " + Count("flag"));
            Line(Count("rock") == 255, "wall rocks " + Count("rock"));
            Line(Count("gun") + Count("gatling") == 10, "guns " + (Count("gun") + Count("gatling")));
            Line(Count("robot_factory") + Count("vehicle_factory") + Count("radar") == 9, "factories and radar " + (Count("robot_factory") + Count("vehicle_factory") + Count("radar")));
            var g = Object.FindFirstObjectByType<ZGame>(); Line(g && g.level == OzWinter.Level, "ZGame level " + (g ? g.level : "none"));
            var rts = Object.FindFirstObjectByType<RtsCamera>(); Line(rts && rts.mapSizeMeters == new Vector2(180, 220), "camera map size " + (rts ? rts.mapSizeMeters.ToString() : "none"));
            Line(EditorBuildSettings.scenes.Any(s => s.path == $"{Root}/Scenes/{OzWinter.Scene}.unity" && s.enabled), "scene in the build settings");
            Line(OzLevelL10.Registered, "card registered (menu order " + string.Join(" ", OzLevelDef.All.Select(d => d.Id)) + ")");
            string r = $"L10 open scene check: PASS {pass}/{all}\n{sb}";
            if (pass == all) Debug.Log(r); else Debug.LogWarning(r);
            return r;
        }
    }
}

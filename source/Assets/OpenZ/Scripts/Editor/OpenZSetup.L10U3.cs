// OpenZ (GPL-3.0) - version 1.6, level 10 "The Wall" (winter), kit l10_u3 (Unity step U3, GATE A slice): copies the effects kit's ice,
// trail and snow pictures and the penguin kit into the project with the effects spec's import settings (EFFECTS_SPEC.md section 0),
// turns on the ice in level 10's own water material (keyword _WATER_L10_ICE of OpenZ/WaterV4, textures), gives the snow ground its
// snow-depth map (deep / packed trails), places the ice edge with thickness (environment kit L10_ice_edge.fbx, four materials), and
// keeps the trail stamp shader in builds. Menu: OpenZ/L10 The Wall/5. Only level 10's own files, materials and scene are written.
// Safe to run twice (copies only what differs, rebuilds its own objects).
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace OpenZ.EditorTools
{
    public static partial class OpenZSetup
    {
        static string U3Stage => Path.GetFullPath(Path.Combine(Application.dataPath, @"..\..\..\..\work\staging\v1_6\level10_winter"));
        const string U3Winter = "Assets/OpenZ/Resources/OpenZ/FX/Winter", U3Critters = "Assets/OpenZ/Resources/OpenZ/Critters";
        static readonly string[] U3IceFiles = { "T_IceCracks_Wide", "T_IceCracks_Fine", "T_Ice_Clarity", "T_Ice_Normal", "T_Ice_FrostNoise", "T_Ice_EdgeFace" };
        static readonly string[] U3TrailKinds = { "TankTread", "Tyre", "RobotFootL", "RobotFootR", "MechFoot" };

        static bool U3Copy(string src, string dstAsset)
        {
            string dst = Path.Combine(Directory.GetParent(Application.dataPath).FullName, dstAsset.Replace('/', Path.DirectorySeparatorChar));
            Directory.CreateDirectory(Path.GetDirectoryName(dst));
            if (File.Exists(dst))
            {
                var a = new FileInfo(src); var b = new FileInfo(dst);
                if (a.Length == b.Length && System.Linq.Enumerable.SequenceEqual(File.ReadAllBytes(src), File.ReadAllBytes(dst))) return false;
            }
            File.Copy(src, dst, true);
            return true;
        }

        static void U3Tex(string path, bool srgb, bool normal, TextureWrapMode wu, TextureWrapMode wv, bool mips, int max, TextureImporterCompression comp, TextureImporterFormat fmt = TextureImporterFormat.Automatic)
        {
            var ti = AssetImporter.GetAtPath(path) as TextureImporter;
            if (!ti) { Debug.LogWarning("[OpenZ] L10 U3: no importer for " + path); return; }
            ti.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            ti.sRGBTexture = srgb; ti.alphaSource = normal ? TextureImporterAlphaSource.None : TextureImporterAlphaSource.FromInput; ti.alphaIsTransparency = false;
            ti.wrapModeU = wu; ti.wrapModeV = wv; ti.mipmapEnabled = mips; ti.maxTextureSize = max; ti.textureCompression = comp;
            ti.filterMode = FilterMode.Trilinear; ti.anisoLevel = 4; ti.isReadable = false;
            var ps = ti.GetPlatformTextureSettings("Standalone");
            if (fmt != TextureImporterFormat.Automatic) { ps.overridden = true; ps.format = fmt; ps.maxTextureSize = max; }
            else ps.overridden = false;
            ti.SetPlatformTextureSettings(ps);
            ti.SaveAndReimport();
        }

        [MenuItem("OpenZ/L10 The Wall/5 U3 slice: ice, trails, snow on objects, penguins (copy, materials, ice edge)")]
        public static void L10PlaceU3()
        {
            string fx = U3Stage + @"\effects\effects_kit\";
            int copied = 0;
            foreach (var n in U3IceFiles) if (U3Copy(fx + @"ice\" + n + ".png", U3Winter + "/Ice/" + n + ".png")) copied++;
            foreach (var k in U3TrailKinds)
                foreach (var s in new[] { "_x4_h", "_x4_packed" })
                    if (U3Copy(fx + @"trails\L10_Trail_" + k + s + ".png", U3Winter + "/Trails/L10_Trail_" + k + s + ".png")) copied++;
            if (U3Copy(fx + @"snow_on_objects\T_SnowCover_EdgeNoise.png", U3Winter + "/Snow/T_SnowCover_EdgeNoise.png")) copied++;
            string pk = U3Stage + @"\models\penguin_kit\";
            if (U3Copy(pk + "penguin_tex.png", U3Critters + "/penguin_tex.png")) copied++;
            if (U3Copy(pk + "Penguin.fbx", U3Critters + "/Penguin.fbx")) copied++;
            AssetDatabase.Refresh();

            // import settings: effects spec section 0
            var R = TextureWrapMode.Repeat; var C = TextureWrapMode.Clamp; var HQ = TextureImporterCompression.CompressedHQ;
            U3Tex(U3Winter + "/Ice/T_IceCracks_Wide.png", false, false, R, R, true, 4096, HQ);
            U3Tex(U3Winter + "/Ice/T_IceCracks_Fine.png", false, false, R, R, true, 2048, HQ);
            U3Tex(U3Winter + "/Ice/T_Ice_Clarity.png", false, false, R, R, true, 2048, HQ);
            U3Tex(U3Winter + "/Ice/T_Ice_Normal.png", false, true, R, R, true, 1024, HQ);
            U3Tex(U3Winter + "/Ice/T_Ice_FrostNoise.png", false, false, R, R, true, 1024, HQ);
            U3Tex(U3Winter + "/Ice/T_Ice_EdgeFace.png", true, false, R, C, true, 1024, HQ);
            U3Tex(U3Winter + "/Snow/T_SnowCover_EdgeNoise.png", false, false, R, R, true, 1024, HQ);
            foreach (var k in U3TrailKinds)
            {
                bool strip = k == "TankTread" || k == "Tyre";
                U3Tex(U3Winter + "/Trails/L10_Trail_" + k + "_x4_h.png", false, false, C, strip ? R : C, true, 2048, TextureImporterCompression.Uncompressed, TextureImporterFormat.R16);
                U3Tex(U3Winter + "/Trails/L10_Trail_" + k + "_x4_packed.png", false, false, C, strip ? R : C, true, 2048, TextureImporterCompression.Uncompressed, TextureImporterFormat.R8);
            }

            // the trail stamp shader kept in builds (View/OzL10Trails.cs loads this material)
            string stampPath = U3Winter + "/Trails/M_L10TrailStamp.mat";
            var stampSh = Shader.Find("Hidden/OpenZ/L10TrailStamp");
            var stamp = AssetDatabase.LoadAssetAtPath<Material>(stampPath);
            if (!stamp && stampSh) { stamp = new Material(stampSh); AssetDatabase.CreateAsset(stamp, stampPath); }

            // ice in the level's water material
            var water = AssetDatabase.LoadAssetAtPath<Material>(MatEnv + "/M_L10_IceWater.mat");
            if (water)
            {
                water.SetFloat("_L10Ice", 1f); water.EnableKeyword("_WATER_L10_ICE");
                water.SetTexture("_L10IceMask", AssetDatabase.LoadAssetAtPath<Texture2D>(L10Tex + "/L10_ice_mask.png"));
                water.SetTexture("_L10IceNormal", AssetDatabase.LoadAssetAtPath<Texture2D>(U3Winter + "/Ice/T_Ice_Normal.png"));
                water.SetTexture("_L10IceWide", AssetDatabase.LoadAssetAtPath<Texture2D>(U3Winter + "/Ice/T_IceCracks_Wide.png"));
                water.SetTexture("_L10IceFine", AssetDatabase.LoadAssetAtPath<Texture2D>(U3Winter + "/Ice/T_IceCracks_Fine.png"));
                water.SetTexture("_L10IceClarity", AssetDatabase.LoadAssetAtPath<Texture2D>(U3Winter + "/Ice/T_Ice_Clarity.png"));
                water.SetTexture("_L10IceFrost", AssetDatabase.LoadAssetAtPath<Texture2D>(U3Winter + "/Ice/T_Ice_FrostNoise.png"));
                // open water: the style brief's dark arctic water (#1F3A5C) instead of the river turquoise the U1 copy carried (C1b / C5:
                // dark navy water between the floes); the bed under it seen through a cold blue, not the river's green
                water.SetColor("_ShallowColor", new Color(0.180f, 0.333f, 0.420f)); water.SetColor("_MidColor", new Color(0.137f, 0.271f, 0.380f));
                water.SetColor("_DeepColor", new Color(0.122f, 0.227f, 0.361f)); water.SetColor("_DeepPatchColor", new Color(0.102f, 0.192f, 0.314f));
                water.SetColor("_BedTintShallow", new Color(0.62f, 0.80f, 0.88f)); water.SetColor("_BedTint", new Color(0.42f, 0.62f, 0.78f));
                EditorUtility.SetDirty(water);
            }
            else Debug.LogWarning("[OpenZ] L10 U3: M_L10_IceWater missing (run menu 1)");

            // the snow ground's deep / packed map
            var snowMap = AssetDatabase.LoadAssetAtPath<Material>(L10Mats + "/M_L10_SnowMap.mat");
            if (snowMap)
            {
                snowMap.SetTexture("_SnowDepth", AssetDatabase.LoadAssetAtPath<Texture2D>(L10Tex + "/L10_snow_depth.png"));
                snowMap.SetTexture("_IceMask", AssetDatabase.LoadAssetAtPath<Texture2D>(L10Tex + "/L10_ice_mask.png"));     // the ground under a crossing sinks below the ice
                EditorUtility.SetDirty(snowMap);
            }

            // ice edge materials (spec 9-R3 item 10): opaque, so the part under the water shows through the water's refraction
            var lit = Shader.Find("Universal Render Pipeline/Lit");
            Material U3Mat(string name, Color c, float smooth, Texture2D tex)
            {
                string p = L10Mats + "/" + name + ".mat";
                var m = AssetDatabase.LoadAssetAtPath<Material>(p);
                if (!m) { m = new Material(lit); AssetDatabase.CreateAsset(m, p); }
                m.shader = lit; m.SetColor("_BaseColor", c); m.SetFloat("_Smoothness", smooth); m.SetFloat("_Metallic", 0f);
                m.SetTexture("_BaseMap", tex); m.SetFloat("_EnvironmentReflections", 1f); m.SetFloat("_SpecularHighlights", 1f);
                EditorUtility.SetDirty(m); return m;
            }
            var edgeTex = AssetDatabase.LoadAssetAtPath<Texture2D>(U3Winter + "/Ice/T_Ice_EdgeFace.png");
            var mLip = U3Mat("M_L10_IceEdgeLip", new Color(0.804f, 0.929f, 0.945f), 0.7f, null);          // #CDEDF1
            var mSide = U3Mat("M_L10_IceEdgeSide", Color.white, 0.85f, edgeTex);                           // T_Ice_EdgeFace
            var mUnder = U3Mat("M_L10_IceEdgeUnder", new Color(0.180f, 0.561f, 0.627f), 0.5f, null);      // #2E8FA0
            AssetDatabase.SaveAssets();

            // place the ice edge in the open level 10 scene
            var scene = EditorSceneManager.GetActiveScene();
            if (scene.name != OzWinter.Scene) { Debug.LogWarning("[OpenZ] L10 U3: open L10_TheWall to place the ice edge"); return; }
            var env = GameObject.Find("Environment");
            var old = GameObject.Find("L10_IceEdge"); if (old) Object.DestroyImmediate(old);
            var fbx = AssetDatabase.LoadAssetAtPath<GameObject>(Env + "/L10_ice_edge.fbx");
            int edges = 0;
            if (fbx)
            {
                var root = new GameObject("L10_IceEdge"); if (env) root.transform.SetParent(env.transform, false);
                foreach (var mf in fbx.GetComponentsInChildren<MeshFilter>(true))
                {
                    if (mf.name != "ICE_Edge") continue;                                                      // the floes are step U6
                    var go = new GameObject("ICE_Edge"); go.transform.SetParent(root.transform, false);
                    go.transform.SetPositionAndRotation(mf.transform.position, mf.transform.rotation); go.transform.localScale = mf.transform.lossyScale;
                    go.AddComponent<MeshFilter>().sharedMesh = mf.sharedMesh;
                    var mr = go.AddComponent<MeshRenderer>();
                    mr.sharedMaterials = new[] { mLip, mSide, mUnder };
                    mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; mr.receiveShadows = true;
                    GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic);
                    edges++;
                }
            }
            EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
            Debug.Log($"[OpenZ] L10 U3 (kit l10_u3): {copied} files copied, ice on in M_L10_IceWater ({(water ? string.Join(" ", water.shaderKeywords) : "missing")}), snow depth on the map ground, ice edge {edges}, scene saved");
        }
    }
}

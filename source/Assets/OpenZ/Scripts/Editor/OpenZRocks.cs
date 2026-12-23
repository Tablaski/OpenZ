using System.Collections.Generic;
using System.IO;
using System.Linq;
using OpenZ.Sim;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace OpenZ.EditorTools
{
    /// <summary>
    /// Imports the RockZ kit (projects/blender/export/rocks_z, see its README_IMPORT) and rebuilds every Zod rock of the
    /// open level as a tall striated pillar: one per rock on its bottom (blocking) tile, variant A-D (never the same as the
    /// left / upper neighbour), yaw 90 x k +- 8 deg, scale 0.95-1.1; a side facing a road, water or a building is squashed
    /// so the pillar never clips into it. Children: Pillar (active), Damaged, Rubble (inactive) + a RockPillar component.
    /// </summary>
    public static class OpenZRocks
    {
        const string Dst = "Assets/OpenZ/Models/RocksZ";

        // rocks_v2 (VX18): the v2 kit (jointed mesa blocks + strata/sand atlas); same mesh names, pivots and stages as v1
        static string Src => Path.Combine(OpenZPaths.RepoRoot, "projects", "blender", "export", "rocks_z_v2");

        [MenuItem("OpenZ/Rocks: Import RockZ kit")]
        public static string Import()
        {
            Directory.CreateDirectory(Dst);
            int n = 0;
            foreach (var f in Directory.GetFiles(Src, "RockZ_*_*.fbx"))
            {
                var dst = $"{Dst}/{Path.GetFileName(f)}";
                File.Copy(f, dst, true); n++;
            }
            foreach (var f in Directory.GetFiles(Src, "rockz2_atlas_*.png"))
            {   // rocks_v2 copy: one 1024 atlas per biome (bottom half rock strata 16 x 8 m, top half sand / gravel)
                File.Copy(f, $"{Dst}/{Path.GetFileName(f)}", true); n++;
            }
            AssetDatabase.Refresh();
            foreach (var path in Directory.GetFiles(Dst, "*.fbx").Select(p => p.Replace('\\', '/')))
            {
                var mi = (ModelImporter)AssetImporter.GetAtPath(path);
                mi.globalScale = 1; mi.useFileUnits = true; mi.bakeAxisConversion = false; mi.importCameras = false; mi.importLights = false;
                mi.meshCompression = ModelImporterMeshCompression.Off; mi.importNormals = ModelImporterNormals.Import; mi.addCollider = false;
                mi.isReadable = path.Contains("_Chunk_"); mi.importAnimation = false; mi.animationType = ModelImporterAnimationType.None;
                mi.materialImportMode = ModelImporterMaterialImportMode.None;
                mi.SaveAndReimport();
            }
            foreach (var path in Directory.GetFiles(Dst, "rockz2_atlas_*.png").Select(p => p.Replace('\\', '/')))
            {   // rocks_v2: sRGB colour atlas, clamped (UVs stay inside their half), trilinear + aniso like the cliffs v3 textures
                var ti = (TextureImporter)AssetImporter.GetAtPath(path);
                ti.textureType = TextureImporterType.Default; ti.sRGBTexture = true; ti.mipmapEnabled = true; ti.wrapMode = TextureWrapMode.Clamp;
                ti.filterMode = FilterMode.Trilinear; ti.anisoLevel = 8; ti.maxTextureSize = 2048; ti.textureCompression = TextureImporterCompression.CompressedHQ;   // textures_v2: 2048 atlas, 128 px/m
                ti.SaveAndReimport();
            }
            Mat("Desert"); Mat("City");
            AssetDatabase.SaveAssets();
            return $"imported {n} FBX";
        }

        /// <summary>One shared vertex-colour TeamLit material per biome (README settings; desert graded to the L02 sandstone).</summary>
        internal static Material Mat(string biome)
        {
            string p = $"{Dst}/M_RockZ_{biome}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(p);
            if (!m) { m = new Material(Shader.Find("OpenZ/TeamLit")); AssetDatabase.CreateAsset(m, p); }
            // rocks_v2: atlas x vertex colour with the M_CliffV3_Rock values (clean stylized, no grading), see-through on
            m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{Dst}/rockz2_atlas_{biome}.png"));
            m.SetTextureScale("_BaseMap", Vector2.one); m.SetTextureOffset("_BaseMap", Vector2.zero); m.SetColor("_BaseColor", Color.white);
            m.SetFloat("_Triplanar", 0); m.SetFloat("_TriVertical", 0); m.SetFloat("_TopBlend", 0); m.SetFloat("_Accent", 0); m.SetFloat("_Degreen", 0);
            if (m.HasProperty("_SeeThru")) m.SetFloat("_SeeThru", 1);
            m.SetFloat("_UseVertexColor", 1); m.SetFloat("_VertexColorSRGB", 1); m.SetFloat("_TeamMode", 0);
            m.SetFloat("_FlatShade", 1); m.SetFloat("_Stylize", 1); m.SetFloat("_Degrime", 0f /* textures_v2: no de-grime blur */); m.SetFloat("_DegrimeLod", 2); m.SetFloat("_Smoothness", 0.05f); m.SetFloat("_Metallic", 0);
            m.SetColor("_RimColor", new Color(0.12f, 0.10f, 0.08f)); m.SetFloat("_RimPower", 3.2f);
            if (m.HasProperty("_SoftFill")) m.SetFloat("_SoftFill", 0.6f);
            if (m.HasProperty("_AmbientBoost")) m.SetFloat("_AmbientBoost", 1.25f);
            if (m.HasProperty("_KeyWarm")) m.SetColor("_KeyWarm", new Color(1.06f, 1f, 0.92f));
            m.SetColor("_DarkColor", Color.black); m.SetFloat("_DarkThreshold", 0.12f);
                                                                                                                                
            m.SetFloat("_SatScale", 1f); m.SetFloat("_ValScale", 1f); m.SetFloat("_HueShift", 0f);
            if (biome == "Volcanic")
            {   // BUDGETS.md section 5: smooth shading stays (no flat shade), the seams glow from the emission map, day and night
                m.SetFloat("_FlatShade", 0);
                var emis = AssetDatabase.LoadAssetAtPath<Texture2D>($"{Dst}/rockz2_emis_Volcanic.png");
                if (emis) { m.SetTexture("_EmissionMap", emis); m.SetColor("_EmissionMapColor", new Color(2.2f, 1.0f, 0.3f)); m.SetFloat("_EmissionNight", 0f); }
            }
            m.enableInstancing = true;
            EditorUtility.SetDirty(m);
            return m;
        }

        static Mesh MeshOf(string name) => AssetDatabase.LoadAllAssetsAtPath($"{Dst}/{name}.fbx").OfType<Mesh>().FirstOrDefault();

        [MenuItem("OpenZ/Rocks: Rebuild rocks in open level")]
        public static string RebuildOpenLevelMenu()
        {
            var s = RebuildOpenLevel();                                                // level 7: tint and heights come after the rebuild, as in its menu 3
            if (EditorSceneManager.GetActiveScene().name.StartsWith(OzVolcanic.Level)) { OzL07Scene.RockTint(); s += OzL07Scene.RockHeights(); }
            return s;
        }

        public static string RebuildOpenLevel()
        {
            var scene = EditorSceneManager.GetActiveScene();
            if (OzDesert.IsNewScene(scene.name)) return OpenCampaignRocks(scene.name.Substring(0,3), true);
            if (scene.name == "L01_VirginSoldiers" || scene.name == "L20_Z")
                return OpenCampaignRocks(scene.name == "L01_VirginSoldiers" ? "L01" : "L20", true);

            string lv = OzCity.LevelOfScene(scene.name) ?? (scene.name.StartsWith(OzVolcanic.Level) ? OzVolcanic.Level : "L02");
            string result = BuildPillars(lv, GameObject.Find("ZodObjects").transform, GameObject.Find("COL_Terrain")?.GetComponent<Collider>());
            if (result.StartsWith("kit meshes missing")) return result;
            EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveOpenScenes(); AssetDatabase.SaveAssets();
            return result;
        }

        // Target just the open scene, preserving existing dressing. The full level builder passes its
        // unsaved scene's level and roots directly to BuildPillars, then performs its single normal save.
        public static string ValidateCampaignRocks(string lv) => OpenCampaignRocks(lv, false);
        static string OpenCampaignRocks(string lv, bool rebuild)
        {
            var scene = EditorSceneManager.GetActiveScene();
            string path = lv == "L03" ? "L03_DeathValley" : lv == "L04" ? "L04_DesertIslands" : lv == "L01" ? "L01_VirginSoldiers" : lv == "L20" ? "L20_Z" : throw new System.ArgumentOutOfRangeException(nameof(lv));
            if (scene.path != $"Assets/OpenZ/Scenes/{path}.unity" || UnityEngine.SceneManagement.SceneManager.sceneCount != 1 ||
                EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || (rebuild && scene.isDirty))
                throw new System.InvalidOperationException("Open just the requested campaign scene, stop play and save any edits first.");
            var roots = scene.GetRootGameObjects();
            var game = roots.Single(o => o.name == "ZGame").GetComponent<ZGame>();
            if (!game || game.level != lv) throw new InvalidDataException("Level binding mismatch: " + lv);
            var root = roots.Single(o => o.name == "ZodObjects").transform;
            var ground = roots.Single(o => o.name == "Environment").GetComponentsInChildren<MeshCollider>().Single(m => m.name == "COL_Terrain");
            string result = BuildPillars(lv, root, ground, !rebuild);
            if (rebuild)
            {
                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene)) throw new IOException("Could not save " + scene.path);
            }
            return result;
        }

        internal static string BuildPillars(string lv, Transform root, Collider ground, bool validateOnly = false)
        {
            bool campaign = OzDesert.IsNew(lv) || lv == "L01" || lv == "L20";
            void Check(bool ok, string error) { if (!ok) throw new InvalidDataException(lv + ": " + error); }
            string biome = OzCity.Is(lv) ? "City" : OzVolcanic.Is(lv) ? "Volcanic" : "Desert";
            var mat = campaign || OzVolcanic.IsCaldera(lv) || OzFrontier.Added(lv) ? AssetDatabase.LoadAssetAtPath<Material>($"{Dst}/M_RockZ_{biome}.mat") : Mat(biome);
            var pillars = "ABCD".Select(c => MeshOf($"RockZ_{biome}_Pillar_{c}")).ToArray();
            var dmg = MeshOf($"RockZ_{biome}_Damaged"); var rub = MeshOf($"RockZ_{biome}_Rubble");
            var chunks = Enumerable.Range(0, 8).Select(i => MeshOf($"RockZ_{biome}_Chunk_{i}")).Where(x => x).ToArray();
            bool kit = pillars.All(x => x) && dmg && rub;
            if (campaign)
            {
                var atlas = AssetDatabase.LoadAssetAtPath<Texture2D>($"{Dst}/rockz2_atlas_{biome}.png");
                Check(kit && pillars.Distinct().Count() == 4 && chunks.Distinct().Count() == 8, "incomplete RockZ meshes");
                Check(mat && atlas && mat.shader && mat.shader.name == "OpenZ/TeamLit" && mat.GetTexture("_BaseMap") == atlas, "invalid RockZ material");
                Check(root && ground && ground.enabled && ground.gameObject.activeInHierarchy && ground.gameObject.scene == root.gameObject.scene, "terrain");
                Physics.SyncTransforms();
            }
            else if (!kit) return "kit meshes missing: run Import first";

            var w = ZWorld.Create(Resources.Load<TextAsset>("OpenZ/default_settings").text, Resources.Load<TextAsset>($"OpenZ/Maps/{lv}_grid").text, 1);
            var byName = new Dictionary<string, Transform>();
            foreach (Transform t in root)
            {
                if (campaign && t.name.StartsWith("rock_")) Check(!byName.ContainsKey(t.name), "duplicate " + t.name);
                byName[t.name] = t;
            }
            int seed = lv == "L03" ? 3 : lv == "L04" ? 4 : lv == "L01" ? 1 : lv == "L20" ? 20 : OzCity.IsBridgeGame(lv) ? 18 : lv == "L17" ? 17 : OzVolcanic.Is(lv) ? 7 : 2;
            var plan = Layout(w, seed, new HashSet<string>(byName.Keys)).ToArray();
            int originalCount = root.childCount;
            if (campaign)
            {
                int expected = lv == "L01" ? 151 : lv == "L03" ? 179 : lv == "L04" ? 353 : 543;
                Check(plan.Length == expected && plan.Select(p => p.key).Distinct().Count() == expected &&
                    byName.Keys.Count(k => k.StartsWith("rock_")) == expected && w.Objects.Count(o => o.Type == "rock") == expected, "rock registration");
            }
            // Preflight every surface and marker before modifying any object. Only generated placeholders
            // and existing RockZ views are valid inputs. Never unpack or alter a shared prefab asset.
            var positions = new Vector3[plan.Length];
            for (int i = 0; i < plan.Length; i++)
            {
                var p = plan[i];
                var pos = new Vector3(2 * p.x + 1, 0, -2 * p.y - 1);
                if (ground && ground.Raycast(new Ray(pos + Vector3.up * 200, Vector3.down), out var hit, 400)) pos.y = hit.point.y;
                else if (campaign) throw new InvalidDataException(lv + ": no terrain under " + p.key);
                positions[i] = pos;
                if (!campaign) continue;
                var t = byName[p.key];
                var pf = PrefabUtility.GetCorrespondingObjectFromSource(t.gameObject);
                bool marker = pf && PrefabUtility.IsOutermostPrefabInstanceRoot(t.gameObject) &&
                    (OzDesert.Is(lv) ? pf.name.StartsWith("Z_rock_desert_") : pf.name == "Z_city_block");
                Check(t.gameObject.activeInHierarchy && (marker || (!pf && t.GetComponent<RockPillar>())), "unexpected root " + p.key);
                Check(!w.Path.TilePassableGrid(p.x, p.y, true, false) && !w.Path.TilePassableGrid(p.x, p.y, false, false), "unblocked " + p.key);
            }
            int squashed = 0;
            for (int i = 0; i < plan.Length; i++)
            {
                var p = plan[i]; var t = byName[p.key];
                if (p.sx < p.sy) squashed++;
                if (p.sz < p.sy) squashed++;
                if (!validateOnly)
                {
                    if (campaign && PrefabUtility.IsOutermostPrefabInstanceRoot(t.gameObject))
                        PrefabUtility.UnpackPrefabInstance(t.gameObject, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                    for (int j = t.childCount - 1; j >= 0; j--) Object.DestroyImmediate(t.GetChild(j).gameObject);
                    foreach (var old in t.GetComponents<Component>()) if (!(old is Transform)) Object.DestroyImmediate(old);
                    t.SetPositionAndRotation(positions[i], Quaternion.identity); t.localScale = Vector3.one;
                    var rp = t.gameObject.AddComponent<RockPillar>();
                    rp.pillar = Part(t, "Pillar", pillars[p.variant], mat, p.yaw, p.sx, p.sy, p.sz, true);
                    rp.damaged = Part(t, "Damaged", dmg, mat, p.yaw, p.sx, p.sy, p.sz, false);
                    rp.rubble = OzVolcanic.Is(lv) ? null : Part(t, "Rubble", rub, mat, p.yaw, p.sx, p.sy, p.sz, false);
                    rp.chunks = chunks; rp.chunkMaterial = mat;
                }
                if (!campaign) continue;
                var view = t.GetComponent<RockPillar>();
                Check(view && view.enabled && t.childCount == 3 && !t.GetComponentInChildren<Collider>(true) &&
                    !t.GetComponent<Renderer>() && (t.position - positions[i]).sqrMagnitude < 0.000001f &&
                    t.localScale == Vector3.one && t.rotation == Quaternion.identity, "invalid rock view " + p.key);
                Check(view.chunkMaterial == mat && view.chunks != null && view.chunks.SequenceEqual(chunks), "invalid chunks " + p.key);
                void VerifyPart(GameObject go, string name, Mesh mesh, bool active)
                {
                    Check(go && go.name == name && go.transform.parent == t && go.activeSelf == active &&
                        go.GetComponent<MeshFilter>()?.sharedMesh == mesh && go.GetComponent<MeshRenderer>()?.sharedMaterial == mat &&
                        go.GetComponent<MeshRenderer>().enabled && go.transform.localPosition == Vector3.zero &&
                        go.transform.localRotation == Quaternion.Euler(0, p.yaw, 0) &&
                        go.transform.localScale == PartScale(p.yaw, p.sx, p.sy, p.sz), p.key + "/" + name);
                }
                VerifyPart(view.pillar, "Pillar", pillars[p.variant], true);
                VerifyPart(view.damaged, "Damaged", dmg, false);
                VerifyPart(view.rubble, "Rubble", rub, false);
            }
            if (campaign) Check(root.childCount == originalCount && root.GetComponentsInChildren<RockPillar>(true).Length == plan.Length, "rock count");
            return $"{lv}: {plan.Length} {biome} pillars {(validateOnly ? "verified" : "built")} ({squashed} sides narrowed)";
        }

        static IEnumerable<(string key, int x, int y, int variant, float yaw, float sx, float sy, float sz)> Layout(ZWorld w, int levelSeed, HashSet<string> names)
        {
            // tiles a pillar must not spill into: roads, water and building footprints
            var blocked = new HashSet<(int, int)>();
            for (int x = 0; x < w.Map.WidthPix / 16; x++) for (int y = 0; y < w.Map.HeightPix / 16; y++) { var c = w.Map.ClassAt(x, y); if (c == ZClass.Road || c == ZClass.Water || c == ZClass.DeepWater) blocked.Add((x, y)); }
            foreach (var o in w.Objects) if (o.Kind == ZKind.Building || o.Kind == ZKind.Cannon)
                for (int x = o.LocX / 16; x < (o.LocX + o.WidthPix) / 16; x++) for (int y = o.LocY / 16; y < (o.LocY + o.HeightPix) / 16; y++) blocked.Add((x, y));
            var placed = new Dictionary<(int, int), int>();
            foreach (var o in w.Objects.Where(x => x.Type == "rock").OrderBy(x => x.LocY).ThenBy(x => x.LocX))
            {
                if (o.Source == null || !names.Contains($"rock_{o.Source.x}_{o.Source.y}")) continue;
                int tx = o.LocX / 16, ty = o.LocY / 16 + 2;                               // the bottom (blocking) tile
                var rng = new System.Random(tx * 7919 + ty * 104729 + levelSeed);
                var avoid = new HashSet<int>();
                if (placed.TryGetValue((tx - 1, ty), out var l)) avoid.Add(l);
                if (placed.TryGetValue((tx, ty - 1), out var u)) avoid.Add(u);
                int variant; do variant = rng.Next(4); while (avoid.Contains(variant) && avoid.Count < 4);
                placed[(tx, ty)] = variant;

                float yaw = 90f * rng.Next(4) + (float)(rng.NextDouble() * 16 - 8), s = 0.95f + (float)rng.NextDouble() * 0.15f;
                // squash a side that faces a road / water / building so the pillar (reach ~1.3 m) stays on its tile
                float sx = s, sz = s;
                if (blocked.Contains((tx - 1, ty)) || blocked.Contains((tx + 1, ty))) sx = 0.78f;
                if (blocked.Contains((tx, ty - 1)) || blocked.Contains((tx, ty + 1))) sz = 0.78f;

                yield return ($"rock_{o.Source.x}_{o.Source.y}", tx, ty, variant, yaw, sx, s, sz);
            }
        }

        static Vector3 PartScale(float yaw, float sx, float sy, float sz)
        {
            bool swap = Mathf.RoundToInt(yaw / 90f) % 2 != 0;
            return swap ? new Vector3(sz, sy, sx) : new Vector3(sx, sy, sz);
        }

        static GameObject Part(Transform parent, string name, Mesh mesh, Material mat, float yaw, float sx, float sy, float sz, bool active)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localRotation = Quaternion.Euler(0, yaw, 0);
            // world-axis squash: yaw is a multiple of 90 deg (+-8), so swap the axes on 90 / 270
            go.transform.localScale = PartScale(yaw, sx, sy, sz);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On; mr.receiveShadows = true;
            go.SetActive(active);
            return go;
        }
    }
}

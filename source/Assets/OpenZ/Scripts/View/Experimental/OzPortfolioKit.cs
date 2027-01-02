// OpenZ-VK (GPL-3.0).
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using OpenZ.Sim;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace OpenZ.Experimental
{
    public sealed class OzPortfolioKit : ScriptableObject
    {
        [Serializable]
        public sealed class Biome
        {
            public string name, template, bridge;
            // Legacy kits reference converted campaign scenes no longer shipped in the player.
            internal string MatchTemplate => name switch
            {
                "desert" => "SM21F", "volcanic" => "SM24F", "arctic" => "SM27F",
                "jungle" => "SM30F", "city" => "SM33F", _ => template
            };
            public Material ground, cliff, pit, water;
            public Material rockChunkMaterial;
            public Mesh[] rockChunks;
            public RockStyle[] rocks;
        }

        [Serializable]
        public sealed class RockStyle
        {
            public Mesh pillar, damaged;
            public Material[] materials, damagedMaterials;
        }

        [Serializable]
        public sealed class Model
        {
            public string name;
            public GameObject prefab;
        }

        public Biome[] biomes;
        public Model[] models;
        static OzPortfolioKit instance;
        internal static OzPortfolioKit Instance => instance ? instance : instance = Resources.Load<OzPortfolioKit>("OpenZ/PortfolioKit");
        internal static OzPortfolioMap Pending { get; set; }
        internal Biome For(string planet) => Array.Find(biomes, biome => biome.name == planet);
        GameObject Prefab(string key) => Array.Find(models, model => model.name == key)?.prefab;
        internal static string ScenePath(string template) => "Packages/org.openz.aimaps/Scenes/" + template + "_Converted.unity";

        internal static OzPortfolioMap PendingFor(Scene scene) =>
            Pending != null && scene.path == ScenePath(Instance.For(Pending.grid.planet).MatchTemplate) ? Pending : null;

        internal void ReplaceMatchViews(Scene scene, ZMapData grid)
        {
            foreach (var root in scene.GetRootGameObjects())
            {
                if (root.name == "ZodObjects")
                {
                    root.SetActive(false);
                    root.name = "Template objects";
                    Destroy(root);
                }
                else if (root.name == "OZ_TowerMounts_Baked") root.SetActive(false);
            }
            var maps = new GameObject("ZodObjects");
            SceneManager.MoveGameObjectToScene(maps, scene);
            Physics.SyncTransforms();
            var terrain = scene.GetRootGameObjects().Select(root => root.GetComponent<OzConversionTerrainV2>()).FirstOrDefault(view => view);
            var collider = terrain ? terrain.GetComponentInChildren<MeshCollider>() : null;
            foreach (var entry in grid.objects)
                if (entry.ot == 2 || entry.ot == 7) Place(entry, grid, maps.transform, collider);
            var camera = scene.GetRootGameObjects().Select(root => root.GetComponent<RtsCamera>()).FirstOrDefault(view => view);
            if (camera)
            {
                var fort = grid.objects.First(obj => obj.owner == "red" && obj.kind == "building:fort_back");
                camera.mapSizeMeters = new Vector2(grid.width * 2, grid.height * 2);
                camera.focus = new Vector3(fort.x * 2 + 10, 0, -(fort.y * 2 + 12));
            }
        }

        // Saved maps are replaced on edits. Keep the resolved deployment for the lifetime of that revision.
        static readonly System.Runtime.CompilerServices.ConditionalWeakTable<OzPortfolioMap,ZMapData> deployments = new();
        internal static ZMapData PreviewGrid(OzPortfolioMap map) => deployments.GetValue(map,BuildDeployment);

        static ZMapData BuildDeployment(OzPortfolioMap map)
        {
            // MatchGrid already applies legacy vehicles and seats the configured guns on their fort tiles.
            var grid = map.MatchGrid();
            if (!map.HasStartingVehicleSlots || !map.startingVehicleSlots.Any(t => !string.IsNullOrEmpty(t))) return grid;
            var world = ZWorld.PortfolioDeployment(map, grid, out int authored);
            foreach (var unit in world.Objects.Skip(authored))
            {
                if (!unit.IsMobile || unit.Destroyed) continue;
                bool robot = unit.Kind == ZKind.Robot;
                grid.objects.Add(new ZMapData.Obj
                {
                    x = unit.LocX/ZConst.TILE, y = unit.LocY/ZConst.TILE,
                    owner = unit.Owner == Team.Red ? "red" : "blue",
                    kind = (robot ? "robot:" : "vehicle:")+unit.Type,
                    ot = robot ? 5 : 4, health_percent = 100,
                    squad = unit.HeroMemberName, at = robot ? new[] { unit.MemberIndex } : null
                });
            }
            return grid;
        }

        GameObject ModelFor(string type,string key,string hero = null)
        {
            string path = type switch
            {
                ZMTank.Type or ZFlameTank.Type => OzMediumTank.Dir+OzMediumTank.Key,
                ZEvilZod.Type => OzEvilZodView.PrefabPath,
                OzBigTanks.Mammoth => OzBigTanks.Dir+OzBigTanks.MammothKey,
                OzBigTanks.Bizon => OzBigTanks.Dir+OzBigTanks.BizonKey,
                ZWorld.ShuttleType => OzPlayableShuttle.UnitPrefabPath,
                _ when hero is "alan" or "brad" => OzHeroSquadView.PrefabDir+"Z_hero_"+hero,
                _ => null
            };
            return path == null ? Prefab(key) : Resources.Load<GameObject>(path);
        }

        static float BridgeLength(string family) => family == "arctic" ? 18 : family == "city" ? 12 : family == "jungle" ? 22 : 20.6f;

        internal void BindManualOpening(ZWorld world, Transform root, MeshCollider floor)
        {
            var retained = new HashSet<ZMapData.Obj>(world.Map.objects);
            var original = new HashSet<ZMapData.Obj>(world.OriginalOpeningObjects);
            var removed = new HashSet<string>();
            foreach (var o in original)
                if (!retained.Contains(o)) removed.Add($"{o.Type}_{o.x}_{o.y}");
            foreach (Transform child in root)
            {
                string key = child.name;
                int suffix = key.LastIndexOf('_');
                if (!removed.Contains(key) && !(suffix > 0 && removed.Contains(key.Substring(0, suffix)))) continue;
                child.gameObject.SetActive(false);
                child.name += "_original";
            }
            foreach (var o in world.Map.objects)
            {
                if (original.Contains(o) || (o.ot != 2 && o.ot != 7)) continue;
                var model = Place(o, world.Map, root, floor);
                model.name = $"{o.Type}_{o.x}_{o.y}";
            }
        }

        static ZSettings previewSettings;
        internal static int SquadSize(string type)
        {
            previewSettings??=ZSettings.Parse(Resources.Load<TextAsset>("OpenZ/default_settings").text);
            return Math.Max(1,previewSettings.Unit(type)?.group_amount??1);
        }

        // Authored robots are squad orders. Starting slots, by contrast, have already
        // been expanded by BuildDeployment and carry an individual member index.
        Transform PlaceEditorItem(ZMapData.Obj data,ZMapData grid,Transform parent,MeshCollider floor)
        {
            int count=data.ot==5&&data.at?.Length!=1?SquadSize(data.Type):1;
            if(count==1)return Place(data,grid,parent,floor);
            var group=new GameObject(data.Type+" squad").transform;
            group.SetParent(parent,false);
            group.localPosition=new Vector3(data.x*2+1,0,-(data.y*2+1));
            for(int i=0;i<count;i++)
            {
                float angle=2*Mathf.PI*i/count+(count==4?Mathf.PI/4:0);
                float radius=count==2?.59f:.76f;
                var offset=new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle))*radius;
                if(data.owner=="blue")offset=-offset;
                var member=Place(data,grid,parent,floor,offset);
                member.SetParent(group,true);
            }
            return group;
        }

        Transform Place(ZMapData.Obj data, ZMapData grid, Transform root, MeshCollider floor, Vector3 offset=default)
        {
            string planet = grid.planet;
            string type = data.Type, key = type;
            if (type.StartsWith("map_object",StringComparison.Ordinal)) type = key = planet == "city" ? "city_block" : "rock";
            if (type == "rock")
            {
                return PlaceRock(data, grid, For(planet), root, floor);
            }
            int width = 1, height = 1;
            float yaw = 0;
            Vector3 scale = Vector3.one;
            bool bridge = type == "bridge_vert" || type == "bridge_horz";
            if (bridge)
            {
                bool vertical = type == "bridge_vert";
                int length = 5 + data.extra_links;
                width = vertical ? 4 : length; height = vertical ? length : 4;
                string family = For(planet).bridge;
                float modelLength = BridgeLength(family);
                yaw = vertical ? 0 : 90;
                scale = new Vector3(8 / 7.8f, 1, 2 * length / modelLength);
                key = "bridge_" + family + (data.health_percent == 0 ? "_destroyed" : "_intact");
            }
            else switch (type)
            {
                case "fort_front": key = "fort"; width = 10; height = 12; yaw = 180; break;
                case "fort_back": key = "fort"; width = 10; height = 11; break;
                case "vehicle_factory": case "robot_factory": width = 4; height = 5; yaw = 180; break;
                case "radar": width = 4; height = 3; yaw = 180; break;
                case "repair": width = 5; height = 4; yaw = 180; break;
                case "rockets": key = "grenades"; break;
                default:
                    if (data.ot == 5) key = "bs01_" + type;
                    else if (data.ot == 3 || data.ot == 4) width = height = 2;
                    if (data.ot >= 3 && data.ot <= 5 && data.owner == "blue") yaw = 180;
                    break;
            }
            var prefab = ModelFor(type,key,data.squad);
            if (!prefab) throw new InvalidOperationException("Missing runtime map model: " + key);
            var view = Instantiate(prefab, root);
            view.name = type + "_" + data.x + "_" + data.y;
            var position = root.TransformPoint(new Vector3(data.x * 2 + width, 0, -(data.y * 2 + height))+offset);
            // The simulation spawns squad members on the leader tile. Fan out their models only.
            if (data.ot == 5 && data.at?.Length == 1 && data.at[0] > 0)
            {
                float angle = (data.at[0]-1)*Mathf.PI*.4f;
                position += new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle))*1.65f;
            }
            if (bridge) position.y += .06f;
            else if (floor && floor.Raycast(new Ray(position + Vector3.up * 100, Vector3.down), out var hit, 200))
                position.y = hit.point.y;
            view.transform.SetPositionAndRotation(position, Quaternion.Euler(0, yaw, 0));
            view.transform.localScale = scale;
            if (type == ZFlameTank.Type) OzFlameTankView.FitModel(view,ZMapData.ParseOwner(data.owner));
            if (view.TryGetComponent<TeamPaint>(out var paint))
            {
                paint.Team = ZMapData.ParseOwner(data.owner);
                paint.Apply();
            }
            return view.transform;
        }

        static Transform PlaceRock(ZMapData.Obj data, ZMapData grid, Biome biome, Transform root, MeshCollider floor)
        {
            int x = data.x, y = data.y + 2;
            if (biome.rocks == null || biome.rocks.Length == 0)
                throw new InvalidOperationException("Missing runtime rock models for " + biome.name);
            var style = biome.rocks[(x + 3 * y) % biome.rocks.Length];
            var random = new System.Random(x * 7919 + y * 104729);
            float yaw = 90 * random.Next(4) + (float)(random.NextDouble() * 14 - 7);
            if (biome.name == "jungle") yaw = 90 * random.Next(4);
            var position = root.TransformPoint(new Vector3(2 * x + 1, 0, -(2 * y + 1)));
            if (floor && floor.Raycast(new Ray(position + Vector3.up * 100, Vector3.down), out var hit, 200))
                position.y = hit.point.y;
            var rock = new GameObject($"rock_{data.x}_{data.y}").AddComponent<RockPillar>();
            rock.transform.SetParent(root, false);
            rock.transform.position = position;
            bool isRoadGate = grid.ClassAt(x, y) == ZClass.Road;
            rock.pillar = Part("Pillar", style.pillar, style.materials, data.health_percent > 50);
            rock.damaged = Part("Damaged", style.damaged, style.damagedMaterials, data.health_percent is > 0 and <= 50);
            rock.chunks = biome.rockChunks;
            rock.chunkMaterial = biome.rockChunkMaterial;
            return rock.transform;

            GameObject Part(string name, Mesh mesh, Material[] materials, bool active)
            {
                var part = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
                part.transform.SetParent(rock.transform, false);
                part.transform.localRotation = Quaternion.Euler(0, yaw, 0);
                var bounds = mesh.bounds;
                float radiusX = Mathf.Max(Mathf.Abs(bounds.min.x), Mathf.Abs(bounds.max.x));
                float radiusZ = Mathf.Max(Mathf.Abs(bounds.min.z), Mathf.Abs(bounds.max.z));
                bool swap = (Mathf.RoundToInt(yaw / 90) & 1) != 0;
                bool tightX = isRoadGate || grid.ClassAt(x - 1, y) != ZClass.Ground || grid.ClassAt(x + 1, y) != ZClass.Ground;
                bool tightZ = isRoadGate || grid.ClassAt(x, y - 1) != ZClass.Ground || grid.ClassAt(x, y + 1) != ZClass.Ground;
                float sx = Mathf.Min(1, ((swap ? tightZ : tightX) ? .91f : 1.24f) / Mathf.Max(.01f, radiusX));
                float sz = Mathf.Min(1, ((swap ? tightX : tightZ) ? .91f : 1.24f) / Mathf.Max(.01f, radiusZ));
                part.transform.localScale = new Vector3(sx, 1, sz);
                part.GetComponent<MeshFilter>().sharedMesh = mesh;
                part.GetComponent<MeshRenderer>().sharedMaterials = materials;
                part.SetActive(active);
                return part;
            }
        }

        internal const string CacheFolder = "OpenZMinimaps";
        internal static string BundledFolder =>
#if UNITY_EDITOR
            Path.GetFullPath(Path.Combine(Application.dataPath,"../Library",CacheFolder));
#else
            Path.Combine(Application.streamingAssetsPath,CacheFolder);
#endif
        internal static string CacheKey(ZMapData grid)
        {
            string version = OzAiTerrainV5.ForV8(grid.planet) ? "overview-v8/" : grid.PaintedIce ? "overview-ice-v3/" : "overview-v1/";
            if (grid.planet == "volcanic" && OzAiTerrainV5.ForV8(grid.planet)) version = "overview-v8-steam/";
            return Hash128.Compute(version + OzPortfolioMap.TerrainVersion + "/" + JsonUtility.ToJson(grid)).ToString();
        }

        internal static IEnumerable<(string name,ZMapData grid)> GuideExamples(TextAsset data,string key = null)
        {
            using var stream = new MemoryStream(data.bytes);
            using var reader = new BinaryReader(stream);
            while (stream.Position < stream.Length)
            {
                string name = reader.ReadString();
                int length = reader.ReadInt32();
                if (length <= 0 || length > stream.Length-stream.Position) throw new InvalidDataException(name);
                if (key != null && name != key) { stream.Position += length; continue; }
                using var block = new MemoryStream(reader.ReadBytes(length));
                using var gzip = new System.IO.Compression.GZipStream(block,System.IO.Compression.CompressionMode.Decompress);
                using var json = new StreamReader(gzip);
                var grid = JsonUtility.FromJson<ZMapData>(json.ReadToEnd());
                grid.aiMap = true;
                OzPortfolioGenerator.Decorate(grid);
                yield return (name,grid);
            }
        }

#if UNITY_EDITOR
        // Editor-only local warmup. Personal maps are never added to the player catalog.
        public static void WarmLocalMaps()
        {
            VerifyPreviewModels();
            BakeCatalog();
            WarmPreviews(OzPortfolioLibrary.Entries);
        }

        internal static void WarmPreviews(IEnumerable<OzPortfolioMap> entries)
        {
            Directory.CreateDirectory(LocalFolder);
            int count = 0;
            foreach (var entry in entries)
            {
                var grid = PreviewGrid(entry);
                BakeOne(grid,LocalFolder,entry.id);
                Debug.Log($"[Map cache] {entry.id} {CacheKey(grid)} deployment " +
                    string.Join(", ",grid.objects.Where(o => o.ot >= 3 && o.ot <= 5 && o.owner is "red" or "blue")
                        .Select(o => $"{o.owner} {o.Type} ({o.x},{o.y})")));
                count++;
            }
            Debug.Log($"[Map cache] {count} local maps ready.");
        }

        public static void VerifyPreviewModels()
        {
            var root = new GameObject("Portfolio model check");
            root.SetActive(false);
            try
            {
                var kit = Instance;
                var grid = new ZMapData { planet = "desert" };
                int checkedModels = 0;
                foreach (string type in OzPortfolioMap.StartingArmyTypes.Concat(OzPortfolioMap.CannonTypes))
                {
                    bool heroes = type == "heroes";
                    foreach (string member in heroes ? ZHeroSquads.Get(ZHeroSquads.AlanBrad).Members : new string[] { null })
                    {
                        bool robot = heroes || ZBuildLists.IsRobot(type);
                        var item = new ZMapData.Obj { kind = "preview:"+(heroes ? "grunt" : type), owner = "red",
                            ot = robot ? 5 : ZBuildLists.IsCannon(type) ? 3 : 4, squad = member, health_percent = 100 };
                        var model = kit.Place(item,grid,root.transform,null);
                        if (!model.GetComponentsInChildren<Renderer>(true).Any(r => r.enabled) ||
                            type == ZFlameTank.Type && !model.GetComponentsInChildren<Transform>(true).Any(t => t.name == OzFlameTankView.TurretNode))
                            throw new InvalidOperationException("Incomplete preview model: "+type);
                        checkedModels++;
                    }
                }
                foreach (var model in kit.models)
                    if (!model.prefab) throw new InvalidOperationException("Missing portfolio asset: "+model.name);
                Debug.Log($"[Map cache] Verified {checkedModels} deployment models and {kit.models.Length} kit references.");
            }
            finally { DestroyImmediate(root); }
        }

        public static void CopyCatalog(string streamingAssets)
        {
            var target = Directory.CreateDirectory(Path.Combine(streamingAssets,CacheFolder)).FullName;
            File.Copy(Path.Combine(BundledFolder,"index.json"),Path.Combine(target,"index.json"),true);
            foreach (var file in File.ReadAllLines(Path.Combine(BundledFolder,"catalog.txt")))
            {
                if (file != Path.GetFileName(file) || !file.EndsWith(".jpg",StringComparison.Ordinal))
                    throw new InvalidDataException("Invalid minimap catalog entry.");
                File.Copy(Path.Combine(BundledFolder,file),Path.Combine(target,file),true);
            }
        }

        public static void BakeCatalog()
        {
            Directory.CreateDirectory(BundledFolder);
            var folder = BundledFolder;
            int baked = 0;
            var expected = new HashSet<string>();
            var index = new Catalog { terrainV8 = OzAiTerrainV5.BiomesV8 };
            // Replay-only grids still resolve old matches, but have no selectable map card.
            var selectable = new HashSet<string>(OzAiMapCatalog.SkirmishMaps
                .Concat(OzAiMapCatalog.OfficialSkirmishMaps).Select(map => map.Id), StringComparer.Ordinal);
            foreach (var asset in Resources.LoadAll<TextAsset>("OpenZ/Maps").OrderBy(a => a.name))
            {
                if (!asset.name.EndsWith("_grid",StringComparison.Ordinal)) continue;
                string id = asset.name.Substring(0,asset.name.Length-5);
                if (!selectable.Contains(id)) continue;
                var map = ZMapData.FromJson(asset.text);
                var key = CacheKey(map);
                index.maps.Add(new MapEntry { id = id, key = key,
                    width = map.width, height = map.height, zones = map.zones.Count,
                    flags = map.objects.Count(o => o.kind == "map_item:flag"),
                    forts = map.objects.Count(o => o.kind is "building:fort_front" or "building:fort_back") });
                if (BakeOne(map,folder,asset.name,expected)) baked++;
            }
            if (expected.Count == 0) throw new InvalidOperationException("No map grids found.");
            int examples = 0;
            var guide = Resources.Load<TextAsset>("OpenZ/AiMaps/GeneratorExamples/GuideGrids");
            if (!guide) throw new InvalidDataException("Map Setup examples are missing.");
            foreach (var (name,grid) in GuideExamples(guide))
            {
                if (BakeOne(grid,folder,name,expected,overviewOnly:true)) baked++;
                examples++;
            }
            Debug.Log($"[Map cache] {examples} Map Setup examples ready.");
            File.WriteAllText(Path.Combine(folder,"index.json"),JsonUtility.ToJson(index));
            File.WriteAllLines(Path.Combine(folder,"catalog.txt"),expected.Select(Path.GetFileName).OrderBy(n => n));
            Debug.Log($"[Map cache] {index.maps.Count} maps ready, {baked} rebuilt.");
        }

        static bool BakeOne(ZMapData map,string folder,string name,HashSet<string> expected = null,bool overviewOnly = false)
        {
            string prefix = Path.Combine(folder,CacheKey(map));
            string[] files = overviewOnly ? new[] {prefix+".jpg"} : new[] {prefix+".jpg",prefix+".small.jpg",prefix+".terrain.jpg"};
            expected?.UnionWith(files);
            if (files.All(CompleteJpeg)) return false;
            Debug.Log("[Map cache] Baking "+name);
            map.aiMap = true;
            using var view = new Preview(map,true);
            var work = view.Build();
            try { while (work.MoveNext()) {} }
            finally { (work as IDisposable)?.Dispose(); }
            view.SetOverviewLayers(OzPortfolioMinimap.AllLayers);
            view.RenderOverview();
            WriteImage(files[0],view.Texture,1920);
            if (!overviewOnly)
            {
                WriteImage(files[1],view.Texture,640);
                view.HideModels();
                view.RenderOverview();
                WriteImage(files[2],view.Texture,2560);
            }
            if (!files.All(CompleteJpeg)) throw new InvalidDataException("Incomplete minimap: "+name);
            return true;
        }

        static bool CompleteJpeg(string path)
        {
            if (!File.Exists(path)) return false;
            using var input = File.OpenRead(path);
            if (input.Length < 1000 || input.ReadByte()!=255 || input.ReadByte()!=216) return false;
            input.Position = input.Length-2;
            return input.ReadByte()==255 && input.ReadByte()==217;
        }
#endif
        [Serializable] sealed class Catalog { public bool terrainV8; public List<MapEntry> maps = new(); }
        [Serializable] sealed class MapEntry
        {
            public string id,key;
            public int width,height,zones,flags,forts;
        }
        static Dictionary<string,MapEntry> catalog;
        internal static bool LoadCatalogMap(string id,OzLevelInfo info,int target)
        {
            if (catalog == null)
            {
                catalog = new Dictionary<string,MapEntry>(StringComparer.Ordinal);
                string path = Path.Combine(BundledFolder,"index.json");
                if (File.Exists(path))
                {
                    try
                    {
                        var index = JsonUtility.FromJson<Catalog>(File.ReadAllText(path));
                        if (index.terrainV8 != OzAiTerrainV5.BiomesV8) return false;
                        foreach (var map in index.maps)
                            if (map.key?.Length == 32 && map.key.All(Uri.IsHexDigit)) catalog[map.id] = map;
                    }
                    catch (Exception e) { Debug.LogWarning("[Map cache] "+e.Message); }
                }
            }
            if (!catalog.TryGetValue(id,out var entry)) return false;
            info.Mini = ReadImage(entry.key+(target <= 640 ? ".small.jpg" : ".jpg"));
            if (!info.Mini) return false;
            info.Width = entry.width; info.Height = entry.height;
            info.Zones = entry.zones; info.Flags = entry.flags; info.Forts = entry.forts;
            return true;
        }

        static string LocalFolder => Path.Combine(
#if UNITY_EDITOR
            OzPortfolioLibrary.CheckRoot ??
#endif
            Application.persistentDataPath,"OpenZ-VK",CacheFolder);
        internal static Texture2D CachedImage(ZMapData grid,string suffix = ".jpg") => ReadImage(CacheKey(grid)+suffix);
        static Texture2D ReadImage(string key)
        {
            foreach (string folder in new[] { BundledFolder,LocalFolder })
            {
                string path = Path.Combine(folder,key);
                if (!File.Exists(path)) continue;
                Texture2D image = null;
                try
                {
                    if (new FileInfo(path).Length > (key.EndsWith(".png",StringComparison.Ordinal) ? 64 : 16)*1024*1024) continue;
                    image = new Texture2D(2,2,TextureFormat.RGB24,true)
                        { name = key, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear };
                    if (image.LoadImage(File.ReadAllBytes(path),true)) return image;
                }
                catch (Exception e) { Debug.LogWarning("[Map cache] "+e.Message); }
                if (image) ReleasePreviewObject(image);
            }
            return null;
        }

        internal static void CacheOverview(ZMapData grid, RenderTexture source,bool terrain = false)
        {
            try
            {
                Directory.CreateDirectory(LocalFolder);
                string prefix = Path.Combine(LocalFolder,CacheKey(grid));
                if (terrain) WriteImage(prefix+".terrain.jpg",source,2560);
                else
                {
                    WriteImage(prefix+".jpg",source,1920);
                    WriteImage(prefix+".small.jpg",source,640);
                }
            }
            catch (Exception e) { Debug.LogWarning("[Map cache] "+e.Message); }
        }

        internal static void WriteImage(string path, RenderTexture source,int edge)
        {
            float scale = Mathf.Min(1,(float)edge/Math.Max(source.width,source.height));
            var previous = RenderTexture.active;
            var target = RenderTexture.GetTemporary(Mathf.Max(1,Mathf.RoundToInt(source.width*scale)),
                Mathf.Max(1,Mathf.RoundToInt(source.height*scale)),0,RenderTextureFormat.ARGB32);
            var image = new Texture2D(target.width,target.height,TextureFormat.RGB24,false);
            try
            {
                Graphics.Blit(source,target);
                RenderTexture.active = target;
                image.ReadPixels(new Rect(0,0,target.width,target.height),0,0,false);
                byte[] bytes = path.EndsWith(".png",StringComparison.Ordinal) ? image.EncodeToPNG() : image.EncodeToJPG(94);
                File.WriteAllBytes(path+".tmp",bytes);
                if (File.Exists(path)) File.Replace(path+".tmp",path,null);
                else File.Move(path+".tmp",path);
            }
            finally
            {
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(target);
                ReleasePreviewObject(image);
            }
        }
        static void ReleasePreviewObject(UnityEngine.Object obj)
        {
            if (Application.isPlaying) Destroy(obj);
            else DestroyImmediate(obj);
        }

        internal sealed class Preview : IDisposable
        {
            // Render the same meshes as the map, off the playfield, once per palette.
            internal static RenderTexture DetailIcon(OzPortfolioMap.Detail item,string objectType=null)
            {
                var stage=new GameObject("Tile brush");
                stage.transform.position=new Vector3(0,-3000,0);
                var target=RenderTexture.GetTemporary(128,128,24,RenderTextureFormat.ARGB32);
                try
                {
                    Bounds? bounds=null;
                    void Add(Mesh mesh,Material[] materials,Vector3 position,Quaternion rotation,Vector3 scale)
                    {
                        var obj=new GameObject("Resource",typeof(MeshFilter),typeof(MeshRenderer)){layer=Layer};
                        obj.transform.SetParent(stage.transform,false);
                        obj.transform.SetLocalPositionAndRotation(position,rotation);
                        obj.transform.localScale=scale;
                        obj.GetComponent<MeshFilter>().sharedMesh=mesh;
                        var renderer=obj.GetComponent<MeshRenderer>();
                        renderer.sharedMaterials=materials;
                        var box=bounds??renderer.bounds;box.Encapsulate(renderer.bounds);bounds=box;
                    }
                    if(objectType!=null)
                    {
                        var prefab=Instance.ModelFor(objectType,objectType=="rockets"?"grenades":objectType);
                        if(!prefab)throw new InvalidOperationException("Missing model "+objectType);
                        var model=Instantiate(prefab,stage.transform,false);
                        foreach(var child in model.GetComponentsInChildren<Transform>(true))child.gameObject.layer=Layer;
                        foreach(var renderer in model.GetComponentsInChildren<Renderer>())
                        {
                            if(!renderer.enabled||renderer is ParticleSystemRenderer)continue;
                            var combined=bounds??renderer.bounds;
                            combined.Encapsulate(renderer.bounds);bounds=combined;
                        }
                    }
                    else
                    {
                    var brush = OzTerrainV8.Brush(item.Plant,item.Model);
                    if (brush != null)
                        Add(brush.mesh,brush.materials,brush.offset,brush.rotation,brush.factor);
                    else if(item.Plant>=0)
                    {
                        var plant=Resources.Load<OzJungleV7Assets>("OpenZ/AiMaps/JungleV7").plants[item.Plant];
                        Add(plant.mesh,plant.materials,Vector3.zero,plant.rotation,plant.scale);
                    }
                    else if(item.Model is "pine" or "small" or "boulder")
                    {
                        var winter=Resources.Load<OzArcticV6Assets>(OzArcticV6Assets.Resource);
                        bool stone=item.Model=="boulder",tall=item.Model=="pine";
                        Add(stone?winter.rimBoulder:tall?winter.rimTall:winter.rimSmall,
                            new[]{stone?winter.boulderMaterial:tall?winter.tallMaterial:winter.smallMaterial},
                            Vector3.zero,Quaternion.identity,Vector3.one);
                    }
                    else
                    {
                        var library=Resources.Load<OzBiomeV7Assets>(OzBiomeV7Assets.Resource);
                        if(item.Model=="slab")
                        {
                            var previous=RenderTexture.active;
                            try{Graphics.Blit(library.cityPanel,target);}
                            finally{RenderTexture.active=previous;}
                            return target;
                        }
                        foreach(var p in library.models.First(m=>m.key==item.Model).parts)
                            Add(p.mesh,new[]{p.material},p.position,p.rotation,p.scale);
                    }
                    }
                    var box=bounds.Value;
                    var obj=new GameObject("Thumbnail camera");
                    obj.transform.SetParent(stage.transform,false);
                    var lens=obj.AddComponent<Camera>();
                    lens.enabled=false;lens.orthographic=true;lens.aspect=1;
                    lens.cullingMask=1<<Layer;
                    lens.clearFlags=CameraClearFlags.SolidColor;
                    lens.backgroundColor=new Color(.13f,.14f,.17f);
                    lens.orthographicSize=box.extents.magnitude;
                    var angle=Quaternion.Euler(32,32,0);
                    lens.transform.SetPositionAndRotation(box.center-angle*Vector3.forward*40,angle);
                    lens.farClipPlane=80;
                    RenderPipeline.SubmitRenderRequest(lens,new UniversalRenderPipeline.SingleCameraRequest {destination=target});
                    return target;
                }
                catch(Exception e)
                {
                    Debug.LogWarning("Resource preview unavailable: "+e.Message);
                    RenderTexture.ReleaseTemporary(target);return null;
                }
                finally{stage.SetActive(false);Destroy(stage);}
            }
            const int Layer = 30;
            readonly GameObject root;
            readonly Camera camera;
            ZMapData grid;
            internal OzConversionTerrainV2.AshCache EditorAsh;
            OzConversionTerrainV2 terrainPreview;
            internal bool TryRedrawDetails(ZMapData next)
            {
                if(!terrainPreview||terrainPreview.RepaintDetails==null||grid.planet!=next.planet)return false;
                var copy=JsonUtility.FromJson<ZMapData>(JsonUtility.ToJson(grid));
                copy.tiles=next.tiles;
                if(JsonUtility.ToJson(copy)!=JsonUtility.ToJson(next))return false;
                int Art(ZMapData g,int i)=>g.tiles?.Length==g.classes.Length?g.tiles[i]:0;
                for(int i=0;i<grid.classes.Length;i++)
                {
                    if(Art(grid,i)==Art(next,i))continue;
                    if(Art(grid,i)!=0&&OzPortfolioMap.DetailAt(grid,i)==null||
                        Art(next,i)!=0&&OzPortfolioMap.DetailAt(next,i)==null)return false;
                }
                terrainPreview.RepaintDetails(next);
                grid=next;return true;
            }
            readonly RenderTexture texture;
            readonly int nativeWidth, nativeHeight;
            readonly List<Transform> flags = new();
            readonly List<(ZMapData.Obj item, Renderer[] renderers)> inspectable = new();
            OzTerritoryBorders previewBorders;
            int borderRevision;

            internal ZMapData.Obj PickItem(Vector2 uv)
            {
                var ray = camera.ViewportPointToRay(uv);
                float best = float.PositiveInfinity;
                ZMapData.Obj hit = null;
                foreach (var entry in inspectable)
                    foreach (var renderer in entry.renderers)
                    {
                        if (!renderer || !renderer.enabled || !renderer.gameObject.activeInHierarchy) continue;
                        if (!renderer.bounds.IntersectRay(ray, out float distance) || distance >= best) continue;
                        best = distance;
                        hit = entry.item;
                    }
                return hit;
            }

            float HeightAt(float x, float z)
            {
                var origin = root.transform.position;
                float y = terrainFloor && terrainFloor.Raycast(new Ray(origin + new Vector3(x, 100, z), Vector3.down), out var hit, 200)
                    ? hit.point.y - origin.y : 0;
                return Mathf.Max(y, waterHeight - origin.y);
            }

            internal IEnumerator ShowBorders(int mode)
            {
                int revision = ++borderRevision;
                if (!previewBorders)
                {
                    if (mode == OzTerritoryBorders.None) yield break;
                    var node = new GameObject("Preview territory borders") { layer = Layer };
                    node.transform.SetParent(root.transform, false);
                    previewBorders = node.AddComponent<OzTerritoryBorders>();
                    previewBorders.ConfigurePreview(grid, HeightAt);
                }
                while (revision == borderRevision && root && root.activeSelf)
                {
                    bool ready;
                    if (terrainFloor) terrainFloor.enabled = true;
                    try { ready = previewBorders.PreparePreview(mode); }
                    finally { if (terrainFloor) terrainFloor.enabled = false; }
                    if (ready) { Render(); yield break; }
                    yield return null;
                }
            }
            readonly List<(Transform Model, OzPortfolioMinimap.Marker Kind)> overviewModels;
            Material overviewBanner;
            MeshCollider terrainFloor;
            float waterHeight = float.NegativeInfinity;
            internal RenderTexture Texture => texture;
            internal ZMapData Grid => grid;
            internal const int PreviewWidth = 1920;
            internal float ConversionProgress { get; private set; }
            internal int ViewRevision { get; private set; }
            float angle, pitch = 55, zoom = 1;
            Vector2 offset;

            [Serializable]
            sealed class CameraSettings
            {
                public float angle, pitch, zoom;
                public Vector2 pan;
            }

            internal string SaveCamera() => JsonUtility.ToJson(new CameraSettings
            {
                angle = Mathf.Repeat(angle, 360),
                pitch = pitch,
                zoom = zoom,
                pan = new Vector2(offset.x / grid.width, offset.y / grid.height)
            });

            internal void RestoreCamera(string json)
            {
                if (string.IsNullOrEmpty(json)) return;
                CameraSettings saved;
                try { saved = JsonUtility.FromJson<CameraSettings>(json); }
                catch (ArgumentException) { return; }
                if (saved == null || !float.IsFinite(saved.angle) || !float.IsFinite(saved.pitch) ||
                    !float.IsFinite(saved.zoom) || !float.IsFinite(saved.pan.x) || !float.IsFinite(saved.pan.y) ||
                    saved.pitch < 24 || saved.pitch > 83 || saved.zoom < .27f || saved.zoom > 1.65f) return;
                angle = saved.angle;
                pitch = saved.pitch;
                zoom = saved.zoom;
                offset = new Vector2(saved.pan.x * grid.width, saved.pan.y * grid.height);
            }

            internal Preview(ZMapData grid, bool overview = false, int overviewEdge = 2560)
            {
                this.grid = grid;
                if (overview) overviewModels = new();
                root = new GameObject("Maps Portfolio preview") { layer = Layer };
                root.transform.position = new Vector3(0, -1500, 0);
                var cameraObject = new GameObject("Offscreen map camera");
                cameraObject.transform.SetParent(root.transform, false);
                camera = cameraObject.AddComponent<Camera>();
                camera.enabled = false;
                camera.orthographic = true;
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = new Color(.15f,.17f,.12f);
                camera.cullingMask = 1 << Layer;
                camera.farClipPlane = 900;
                int scale = overview ? Math.Max(1, overviewEdge / Math.Max(grid.width, grid.height)) : 1;
                texture = new RenderTexture(overview ? grid.width * scale : PreviewWidth,
                    overview ? grid.height * scale : 1080, 24, RenderTextureFormat.ARGB32)
                    { filterMode = FilterMode.Bilinear, name = "Portfolio HD preview" };
                if (overview) { texture.useMipMap = true; texture.filterMode = FilterMode.Trilinear; }
                camera.aspect = (float)texture.width / texture.height;
                nativeWidth = texture.width;
                nativeHeight = texture.height;
                texture.Create();
                var lamp = new GameObject("Preview sun");
                lamp.transform.SetParent(root.transform, false);
                lamp.transform.rotation = Quaternion.Euler(55, -34, 0);
                var light = lamp.AddComponent<Light>();
                light.type = LightType.Directional;
                light.cullingMask = 1 << Layer;
                light.intensity = 1.65f;
                if (overview)
                {
                    light.shadows = LightShadows.Soft;
                    light.shadowStrength = .65f;
                    camera.backgroundColor = new Color(.09f, .17f, .21f);
                }
            }

            Texture2D backdrop;
            Material backdropMaterial;
            Mesh backdropMesh;

            string AnalysisSuffix => $".analysis-{(OzAiTerrainV5.ForV8(grid.planet) ? "v8" : "v7")}-{texture.width}x{texture.height}.png";
            internal void CacheAnalysisTerrain(ZMapData recorded)
            {
                try
                {
                    Directory.CreateDirectory(LocalFolder);
                    WriteImage(Path.Combine(LocalFolder,CacheKey(recorded)+AnalysisSuffix),texture,Math.Max(texture.width,texture.height));
                }
                catch (Exception e) { Debug.LogWarning("[Analysis terrain] "+e.Message); }
            }

            internal bool RestoreTerrain(ZMapData recorded)
            {
                var shader = Shader.Find("Universal Render Pipeline/Unlit");
                if (!shader) return false;
                backdrop = CachedImage(recorded,AnalysisSuffix);
                if (!backdrop) return false;
                // Render the prelit terrain underneath the live replay objects in the same map UVs.
                float w = grid.width*2, h = grid.height*2;
                backdropMesh = new Mesh
                {
                    vertices = new[] { Vector3.zero,new Vector3(w,0,0),new Vector3(w,0,-h),new Vector3(0,0,-h) },
                    uv = new[] { Vector2.up,Vector2.one,Vector2.right,Vector2.zero },
                    triangles = new[] { 0,1,2,0,2,3 }
                };
                backdropMaterial = new Material(shader) { mainTexture = backdrop };
                var plane = new GameObject("Cached replay terrain",typeof(MeshFilter),typeof(MeshRenderer)) { layer = Layer };
                plane.transform.SetParent(root.transform,false);
                plane.transform.localPosition = Quaternion.Euler(60,0,0)*Vector3.forward*4;
                plane.GetComponent<MeshFilter>().sharedMesh = backdropMesh;
                var renderer = plane.GetComponent<MeshRenderer>();
                renderer.sharedMaterial = backdropMaterial;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                return true;
            }

#if UNITY_EDITOR
            internal Action<string, Color32[]> InspectPixels;
#endif
            internal IEnumerator Build(bool terrainOnly = false,bool editableDetails=false)
            {
                var profile = Instance.For(grid.planet);
                var target = new GameObject("Converted terrain");
                target.transform.SetParent(root.transform, false);
                target.SetActive(false);
                var conversion = target.AddComponent<OzConversionTerrainV2>();
                conversion.mapId = grid.file;
                conversion.ground = profile.ground; conversion.cliff = profile.cliff;
                conversion.pit = profile.pit; conversion.water = profile.water;
                conversion.bakeWithPaletteV3 = true;
                terrainPreview=conversion;
                conversion.EditableDetails=editableDetails;
                conversion.EditorAsh=EditorAsh;
#if UNITY_EDITOR
                conversion.InspectPixels = InspectPixels;
#endif
                conversion.RuntimeGrid = grid;
                conversion.DeferRuntimeBuild = true;
                conversion.OverviewOnly = overviewModels != null;
                target.SetActive(true);
                foreach (float terrainProgress in conversion.BuildSteps(grid, true, true, scenePerimeter: false))
                {
                    ConversionProgress = .70f * terrainProgress;
                    SetLayers(target.transform);
                    yield return null;
                }
                if (!conversion.IsPaletteV5 || conversion.IsPaletteV7 != OzAiTerrainV5.ForV7(grid.planet))
                    throw new InvalidOperationException("Generated terrain does not match the selected biome renderer.");
                if (grid.HasLava) OzLava.AddPreviewSurface(grid, target.transform);
                var floor = target.GetComponentInChildren<MeshCollider>();
                terrainFloor = floor;
                foreach (var renderer in target.GetComponentsInChildren<MeshRenderer>())
                    if (renderer.name.StartsWith("WAT_", StringComparison.Ordinal))
                        waterHeight = Mathf.Max(waterHeight, renderer.bounds.max.y);
                SetLayers(target.transform);
                Physics.SyncTransforms();
                if (terrainOnly)
                {
                    if (floor) floor.enabled = false;
                    ConversionProgress = 1;
                    yield break;
                }
                var objects = new GameObject("Preview models");
                objects.transform.SetParent(root.transform, false);
                var categories = overviewModels == null ? null :
                    OzPortfolioMinimap.Sites(grid).ToDictionary(site => site.Item, site => site.Kind);
                var forts = new List<(ZMapData.Obj Data, Transform Model)>();
                var cannons = new List<(ZMapData.Obj Data, Transform Model)>();
                try
                {
                    ConversionProgress = .70f;
                    yield return null;
                    for (int i = 0; i < grid.objects.Count; i++)
                    {
                        var data = grid.objects[i];
                        var model = editableDetails ? Instance.PlaceEditorItem(data, grid, objects.transform, floor) :
                            Instance.Place(data, grid, objects.transform, floor);
                        if (data.Type is "fort_front" or "fort_back") forts.Add((data, model));
                        if (data.ot == 3) cannons.Add((data, model));
                        if (categories != null && categories.TryGetValue(grid.objects[i], out var kind))
                        {
                            overviewModels.Add((model, kind));
                            model.localScale *= OverviewScale(kind);
                            if (kind == OzPortfolioMinimap.Marker.Flag && model.Find("Banner") is Transform banner)
                            {
                                // Register the finished banner with the renderer on the first layer pass.
                                model.gameObject.SetActive(false);
                                banner.localRotation = Quaternion.Euler(48, 0, 0);
                                if (grid.objects[i].owner == "neutral" && banner.TryGetComponent<Renderer>(out var cloth))
                                {
                                    if (!overviewBanner && Shader.Find("Universal Render Pipeline/Unlit") is Shader shader)
                                        overviewBanner = new Material(shader) { color = new Color(1f, .61f, .04f) };
                                    if (overviewBanner)
                                    {
                                        cloth.sharedMaterial = overviewBanner;
                                        cloth.SetPropertyBlock(null, 0);
                                        cloth.SetPropertyBlock(null);
                                    }
                                }
                            }
                        }
                        if (grid.objects[i].kind == "map_item:flag") flags.Add(model);
                        if ((overviewModels == null || editableDetails) && (data.ot is 2 or 3 or 4 or 5 ||
                            data.Type is "flag" or "grenades" or "rockets"))
                            inspectable.Add((data, model.GetComponentsInChildren<Renderer>(true)
                                .Where(r => r is MeshRenderer or SkinnedMeshRenderer).ToArray()));
                        PrepareModel(model);
                        if(editableDetails)editorModels.Add((data,model));
                        if ((i & 31) == 31)
                        {
                            ConversionProgress = .70f + .30f * (i + 1) / grid.objects.Count;
                            yield return null;
                        }
                    }
                    foreach (var (cannon, model) in cannons)
                    {
                        foreach (var (fort, fortModel) in forts)
                        {
                            if (cannon.owner != fort.owner || !TowerMounts.IsTurretTile(fort.x, fort.y, cannon.x, cannon.y))
                                continue;
                            int pad = TowerMounts.PadForSpot(fortModel, (cannon.x - fort.x) * ZConst.TILE,
                                (cannon.y - fort.y) * ZConst.TILE);
                            TowerMounts.ApplySeat(model, fortModel, pad, cannon.Type);
                            break;
                        }
                    }
                    ConversionProgress = 1;
                }
                finally { if (floor) floor.enabled = false; }
            }

            static float OverviewScale(OzPortfolioMinimap.Marker kind)=>kind switch
            {
                OzPortfolioMinimap.Marker.Flag=>2.1f,
                OzPortfolioMinimap.Marker.Squad or OzPortfolioMinimap.Marker.Grenades=>1.55f,
                OzPortfolioMinimap.Marker.Cannon or OzPortfolioMinimap.Marker.Vehicle=>1.42f,
                _=>1f
            };

            static void PrepareModel(Transform model)
            {
                foreach(var behaviour in model.GetComponentsInChildren<MonoBehaviour>(true))behaviour.enabled=false;
                foreach(var animator in model.GetComponentsInChildren<Animator>(true))animator.enabled=false;
                foreach(var audio in model.GetComponentsInChildren<AudioSource>(true))audio.enabled=false;
                SetLayers(model);
            }

            readonly List<(ZMapData.Obj data,Transform model)> editorModels=new();
            static (string,string,int,int,int,int,int,string) ModelKey(ZMapData.Obj o)=>
                (o.kind,o.owner,o.x,o.y,o.health_percent,o.extra_links,o.at?.Length==1?o.at[0]:-1,o.squad);

            Transform EditorModel(ZMapData.Obj data,ZMapData map,Transform parent,OzPortfolioMinimap.Marker kind)
            {
                var model=Instance.PlaceEditorItem(data,map,parent,terrainFloor);
                PrepareModel(model);
                model.localScale*=OverviewScale(kind);
                if(data.ot==3)
                    foreach(var (fort,body) in editorModels)
                    {
                        if(fort.ot!=2||fort.oid>=2||fort.owner!=data.owner||
                           !TowerMounts.IsTurretTile(fort.x,fort.y,data.x,data.y))continue;
                        int pad=TowerMounts.PadForSpot(body,(data.x-fort.x)*ZConst.TILE,(data.y-fort.y)*ZConst.TILE);
                        TowerMounts.ApplySeat(model,body,pad,data.Type);
                        break;
                    }
                return model;
            }

            // Only the candidate frame contains the proposed models. The editor, navigator
            // and save path keep the original scene and texture until the click is accepted.
            internal void RenderPlacement(ZMapData candidate,RenderTexture destination,bool details)
            {
                var temporary=new GameObject("Placement preview");
                temporary.transform.SetParent(root.transform,false);
                var hidden=new List<GameObject>();
                bool floorEnabled=terrainFloor&&terrainFloor.enabled;
                bool repaint=details&&terrainPreview&&terrainPreview.RepaintDetails!=null;
                try
                {
                    if(repaint)terrainPreview.RepaintDetails(candidate);
                    if(!details)
                    {
                        var proposed=candidate.objects.Select(ModelKey).ToHashSet();
                        var existing=grid.objects.Select(ModelKey).ToHashSet();
                        foreach(var (data,model) in editorModels)
                            if(model.gameObject.activeSelf&&!proposed.Contains(ModelKey(data)))
                            {
                                hidden.Add(model.gameObject);
                                model.gameObject.SetActive(false);
                            }
                        if(terrainFloor)terrainFloor.enabled=true;
                        var kinds=OzPortfolioMinimap.Sites(candidate).ToDictionary(s=>s.Item,s=>s.Kind);
                        foreach(var data in candidate.objects)
                            if(!existing.Contains(ModelKey(data)))
                                EditorModel(data,candidate,temporary.transform,kinds.GetValueOrDefault(data));
                    }
                    RenderPipeline.SubmitRenderRequest(camera,new UniversalRenderPipeline.SingleCameraRequest{destination=destination});
                }
                finally
                {
                    if(terrainFloor)terrainFloor.enabled=floorEnabled;
                    temporary.SetActive(false);
                    ReleasePreviewObject(temporary);
                    foreach(var original in hidden)original.SetActive(true);
                    if(repaint)terrainPreview.RepaintDetails(grid);
                }
            }

            // Stamping a new item on unchanged terrain need not rebuild the whole map.
            internal bool TryAppendPlacement(ZMapData next)
            {
                if(editorModels.Count==0||next.objects.Count<=grid.objects.Count)return false;
                var copy=JsonUtility.FromJson<ZMapData>(JsonUtility.ToJson(grid));
                copy.objects=next.objects;
                if(JsonUtility.ToJson(copy)!=JsonUtility.ToJson(next))return false;
                var existing=grid.objects.Select(ModelKey).ToHashSet();
                var additions=next.objects.Where(o=>!existing.Contains(ModelKey(o))).ToArray();
                if(additions.Length!=next.objects.Count-grid.objects.Count||
                   !existing.IsSubsetOf(next.objects.Select(ModelKey)))return false;
                var kinds=OzPortfolioMinimap.Sites(next).ToDictionary(s=>s.Item,s=>s.Kind);
                bool floorEnabled=terrainFloor&&terrainFloor.enabled;
                try
                {
                    if(terrainFloor)terrainFloor.enabled=true;
                    var parent=root.transform.Find("Preview models");
                    foreach(var data in additions)
                    {
                        var kind=kinds.GetValueOrDefault(data);
                        var model=EditorModel(data,next,parent,kind);
                        editorModels.Add((data,model));
                        if(kinds.ContainsKey(data))overviewModels.Add((model,kind));
                        inspectable.Add((data,model.GetComponentsInChildren<Renderer>(true)
                            .Where(r=>r is MeshRenderer or SkinnedMeshRenderer).ToArray()));
                    }
                    grid=next;
                    RenderOverview();
                    return true;
                }
                finally{if(terrainFloor)terrainFloor.enabled=floorEnabled;}
            }

            static void SetLayers(Transform root)
            {
                foreach (var child in root.GetComponentsInChildren<Transform>(true)) child.gameObject.layer = Layer;
            }

            internal void BeginExamine()
            {
                // RenderOverview fits the ground plane with a non-square projection.
                camera.aspect = (float)texture.width / texture.height;
                angle = 0;
                pitch = 55;
                zoom = 1;
                offset = Vector2.zero;
                Render();
            }

            internal void Move(float yaw, float tilt, float distance, Vector2 pan)
            {
                angle += yaw;
                if (tilt != 0) pitch = Mathf.Clamp(pitch + tilt, 24, 90);
                zoom = Mathf.Clamp(zoom + distance, .27f, 1.65f);
                offset += pan;
                Render();
            }

            internal void Reset()
            {
                angle = 0;
                pitch = 90;
                offset = Vector2.zero;
                float aspect = (float)texture.width / texture.height;
                zoom = (Mathf.Max(grid.height, grid.width / aspect) + 10) /
                    (Mathf.Max(grid.width, grid.height) + 10);
                Render();
            }

            internal void SetFlagSize(float size)
            {
                foreach (var flag in flags) flag.localScale = Vector3.one * size;
            }

            internal void CenterOn(Vector2 mapPoint)
            {
                offset = new Vector2((2 * mapPoint.x - 1) * grid.width, (2 * mapPoint.y - 1) * grid.height);
                Render();
            }

            internal Vector2 MapPointAt(Vector2 viewportPoint)
            {
                var ray = camera.ViewportPointToRay(viewportPoint);
                var plane = new Plane(Vector3.up, root.transform.position);
                plane.Raycast(ray, out float distance);
                var point = ray.GetPoint(distance) - root.transform.position;
                return new Vector2(point.x / (2 * grid.width), 1 + point.z / (2 * grid.height));
            }

            // Replay samples share the terrain camera. Only transform and ownership change.
            readonly Dictionary<int,(Transform model,string type,int owner)> replayModels = new();
            readonly HashSet<int> visibleModels = new();
            Transform staging;
            Replay.DebugFrame renderedFrame;
            int renderedPerspective;
            float renderedFraction;
            string renderedGroup;
            float playbackWindow;
            int playbackFrames;

            internal bool AdjustReplayResolution(bool playing, float elapsed)
            {
                if (playing)
                {
                    if (texture.width != nativeWidth || Math.Max(nativeWidth, nativeHeight) <= 1920) return false;
                    playbackWindow += Mathf.Min(.1f, elapsed);
                    playbackFrames++;
                    if (playbackWindow < 1f) return false;
                    bool slow = playbackFrames < 29 * playbackWindow;
                    playbackWindow = 0;
                    playbackFrames = 0;
                    if (!slow) return false;
                }
                else
                {
                    playbackWindow = 0;
                    playbackFrames = 0;
                    if (texture.width == nativeWidth) return false;
                }
                // Both map views share this texture. Restore full detail when paused.
                float scale = playing ? 1920f / Math.Max(nativeWidth, nativeHeight) : 1f;
                texture.Release();
                texture.width = Math.Max(1, Mathf.RoundToInt(nativeWidth * scale));
                texture.height = Math.Max(1, Mathf.RoundToInt(nativeHeight * scale));
                texture.Create();
                renderedFrame = null;
                return true;
            }
            readonly Dictionary<int, ReplayDeck> measuredDecks = new();
            readonly List<ReplayDeck> activeDecks = new();

            internal readonly struct ReplayDeck
            {
                readonly bool vertical;
                readonly float across, start, end, height, ramp;

                internal ReplayDeck(Transform model, bool vertical, string family)
                {
                    bool stone = family == "desert";
                    this.vertical = vertical;
                    var center = model.position;
                    across = vertical ? center.x : center.z;
                    ramp = stone ? Mathf.Max(1.1f, (OzBridgeKit.DesertModelLength * .5f - 8.9f) *
                        Mathf.Abs(model.lossyScale.z) + .125f) : 2f;
                    if (ZGame.MeasureBridgeDeck(model.gameObject, out float y, out float x0, out float x1, out float z0, out float z1))
                    {
                        height = y;
                        start = vertical ? z0 : x0;
                        end = vertical ? z1 : x1;
                    }
                    else
                    {
                        height = center.y + (stone ? 1f : .12f);
                        float middle = vertical ? center.z : center.x;
                        float half = BridgeLength(family) * Mathf.Abs(model.lossyScale.z) * .5f;
                        start = middle - half;
                        end = middle + half;
                    }
                }

                internal float Lift(Vector3 p)
                {
                    if (Mathf.Abs((vertical ? p.x : p.z) - across) > 4f) return p.y;
                    float along = vertical ? p.z : p.x;
                    float distance = Mathf.Max(start - along, along - end);
                    return Mathf.Lerp(Mathf.Max(height, p.y), p.y, distance / ramp);
                }
            }

            internal HashSet<int> RenderSample(Replay.DebugFrame frame, AiDecisionGroup group, HashSet<int> obstacles,
                Replay.AnalysisMotion motion, int perspective = 0, HashSet<int> hidden = null)
            {
                float fraction = motion.Fraction;
                bool sameSample = renderedFrame == frame && renderedGroup == group?.id && renderedPerspective == perspective;
                renderedPerspective = perspective;
                if (sameSample && renderedFraction == fraction) return visibleModels;
                renderedFraction = fraction;
                renderedFrame = frame;
                renderedGroup = group?.id;
                if (!sameSample) visibleModels.Clear();
                if (terrainFloor) terrainFloor.enabled = true;
                try
                {
                    // Resolve intact decks before any units, independent of recording order or fog.
                    if (!sameSample)
                    {
                        activeDecks.Clear();
                        foreach (var bridge in frame.objects)
                        {
                            if (bridge.destroyed || bridge.type is not ("bridge_vert" or "bridge_horz")) continue;
                            if (!measuredDecks.TryGetValue(bridge.id, out var deck))
                            {
                                var model = ReplayModel(bridge);
                                PlaceModel(model, bridge);
                                model.gameObject.SetActive(true);
                                Physics.SyncTransforms();
                                deck = new ReplayDeck(model, bridge.type == "bridge_vert", Instance.For(grid.planet).bridge);
                                measuredDecks[bridge.id] = deck;
                                replayModels[bridge.id] = (model, bridge.type, bridge.owner);
                            }
                            activeDecks.Add(deck);
                        }
                    }
                    foreach (var u in frame.objects)
                    {
                        if (u.destroyed || hidden?.Contains(u.id) == true || string.IsNullOrEmpty(u.type) ||
                            (u.type == ZWorld.DetailPropType && !obstacles.Contains(u.id)) ||
                            (group != null && u.mobile && Array.IndexOf(group.members,u.id) < 0)) continue;
                        if (sameSample)
                        {
                            if (motion.Moves(u)) PlaceModel(replayModels[u.id].model, u);
                            continue;
                        }
                        replayModels.TryGetValue(u.id,out var entry);
                        var model = entry.model;
                        if (!model || entry.type != u.type)
                        {
                            if (model) { model.gameObject.SetActive(false); Destroy(model.gameObject); }
                            model = ReplayModel(u);
                        }
                        if ((entry.model != model || entry.owner != u.owner) && model.TryGetComponent<TeamPaint>(out var paint))
                        {
                            paint.Team = (Team)Math.Clamp(u.owner,0,8);
                        }
                        if (u.type == "flag" && (entry.model != model || entry.owner != u.owner) &&
                            model.Find("Banner") is Transform banner && banner.TryGetComponent<Renderer>(out var cloth))
                        {
                            if (!overviewBanner && Shader.Find("Universal Render Pipeline/Unlit") is Shader shader)
                                overviewBanner = new Material(shader);
                            if (overviewBanner) cloth.sharedMaterial = overviewBanner;
                            var properties = new MaterialPropertyBlock();
                            Color tint = u.owner == 0 ? Color.white : Multiplayer.AnalysisMap.Team(u.owner);
                            properties.SetColor("_BaseColor", tint);
                            properties.SetColor("_Color", tint);
                            cloth.SetPropertyBlock(properties, 0);
                        }
                        replayModels[u.id] = (model,u.type,u.owner);
                        visibleModels.Add(u.id);
                        if (u.type is not ("bridge_vert" or "bridge_horz")) PlaceModel(model, u);
                        if (u.mobile && float.IsFinite(u.heading)) model.localRotation = Quaternion.Euler(0,u.heading,0);
                        model.gameObject.SetActiveFast(true);
                    }
                }
                finally { if (terrainFloor) terrainFloor.enabled = false; }
                foreach (var pair in replayModels)
                    if (!visibleModels.Contains(pair.Key)) pair.Value.model.gameObject.SetActiveFast(false);
                RenderOverview();
                return visibleModels;

                void PlaceModel(Transform model, Replay.DebugUnit u)
                {
                    var point = motion.Position(u);
                    var position = root.transform.TransformPoint(new Vector3(point.x/8f,0,-point.y/8f));
                    if (u.type is "bridge_vert" or "bridge_horz") position.y += .06f;
                    else
                    {
                        if (terrainFloor && terrainFloor.Raycast(new Ray(position+Vector3.up*100,Vector3.down),out var hit,200))
                            position.y = hit.point.y;
                        if (u.mobile)
                            foreach (var deck in activeDecks) position.y = deck.Lift(position);
                    }
                    model.position = position;
                }
            }

            string ObstacleResource(Replay.DebugUnit unit)
            {
                var set = ZDetailPropsData.For(grid.file);
                if (set == null) return null;
                for (int i = 0; i < set.Tiles.Length; i++)
                {
                    var tiles = set.Tiles[i];
                    if (tiles.Length < 2 || tiles[0] != unit.x/16 || tiles[1] != unit.y/16) continue;
                    string uid = set.Uids[i];
                    if (uid.StartsWith("SD1_",StringComparison.Ordinal))
                        uid = "SD1_"+uid.Substring(uid.LastIndexOf('_')+1);
                    return "OpenZ/DetailsV2/DV2_"+uid;
                }
                return null;
            }

            Transform ReplayModel(Replay.DebugUnit unit)
            {
                string type = unit.type;
                bool robot = ZBuildLists.IsRobot(type);
                bool bridge = type is "bridge_vert" or "bridge_horz";
                // Instantiate under an inactive parent so preview copies cannot start gameplay scripts.
                if (!staging)
                {
                    staging = new GameObject("Static replay staging").transform;
                    staging.SetParent(root.transform,false);
                    staging.gameObject.SetActive(false);
                }
                string resource = type == ZWorld.DetailPropType ? ObstacleResource(unit) : null;
                var prefab = resource == null ? null : Resources.Load<GameObject>(resource);
                // Some scene-only variants have no standalone portfolio prefab.
                if (type.StartsWith("map_object",StringComparison.Ordinal) || type is ZWorld.DetailPropType or ZWorld.WreckType)
                    type = grid.planet == "city" ? "city_block" : "rock";
                if (!prefab && !bridge && type is not ("rock" or "fort_front" or "fort_back" or "rockets") &&
                    !Instance.ModelFor(type,robot ? "bs01_"+type : type))
                    type = unit.mobile ? "medium" : "rock";
                int links = 0;
                if (bridge)
                    foreach (var obj in grid.objects)
                    {
                        if (obj.kind?.EndsWith(":"+type,StringComparison.Ordinal) != true) continue;
                        var (w, h) = ZWorld.BuildingSize(type, obj.extra_links);
                        if (Math.Abs(obj.x*16+w*8-unit.x) >= 16 || Math.Abs(obj.y*16+h*8-unit.y) >= 16) continue;
                        links = Math.Max(w,h) - 5;
                        break;
                    }
                var data = new ZMapData.Obj { kind = "preview:"+type, ot = robot ? 5 : unit.mobile ? 4 : 0,
                    owner = "neutral", health_percent = 100, extra_links = links,
                    x = Math.Max(0,unit.x/16), y = Math.Max(0,unit.y/16) };
                var model = prefab ? Instantiate(prefab,staging).transform : Instance.Place(data,grid,staging,null);
                model.gameObject.SetActive(false);
                foreach (var collider in model.GetComponentsInChildren<Collider>(true)) collider.enabled = false;
                foreach (var body in model.GetComponentsInChildren<Rigidbody>(true)) body.isKinematic = true;
                foreach (var light in model.GetComponentsInChildren<Light>(true)) light.enabled = false;
                foreach (var script in model.GetComponentsInChildren<MonoBehaviour>(true)) script.enabled = false;
                foreach (var animator in model.GetComponentsInChildren<Animator>(true)) animator.enabled = false;
                foreach (var animation in model.GetComponentsInChildren<Animation>(true)) animation.enabled = false;
                foreach (var fx in model.GetComponentsInChildren<ParticleSystem>(true))
                {
                    var settings = fx.main;
                    settings.playOnAwake = false;
                    if (fx.isPlaying) fx.Stop(false,ParticleSystemStopBehavior.StopEmittingAndClear);
                }
                foreach (var audio in model.GetComponentsInChildren<AudioSource>(true)) audio.enabled = false;
                if (type == "flag" && model.Find("Banner") is Transform banner)
                    banner.localRotation = Quaternion.Euler(48,0,0);
                model.localScale *= type == "flag" ? 2.1f : robot ? 1.55f : unit.mobile ? 1.42f : 1f;
                SetLayers(model);
                model.SetParent(root.transform,false);
                return model;
            }

            internal void HideModels() => root.transform.Find("Preview models").gameObject.SetActive(false);

            internal void SetOverviewLayers(int layers)
            {
                foreach (var (model, kind) in overviewModels)
                    model.gameObject.SetActive(OzPortfolioMinimap.Visible(layers, kind));
            }

            internal void RenderOverview() => RenderOverview(0, 60);

            internal void RenderOverview(float yaw, float elevation)
            {
                // Fit the turned footprint without cropping corners. At zero yaw this
                // is the replay projection with one-to-one ground and texture UVs.
                var rotation = Quaternion.Euler(elevation, yaw, 0);
                float sine = Mathf.Abs(Mathf.Sin(yaw * Mathf.Deg2Rad));
                float fit = Mathf.Abs(Mathf.Cos(yaw * Mathf.Deg2Rad)) +
                    sine * Mathf.Max((float)grid.width / grid.height, (float)grid.height / grid.width);
                var focus = root.transform.position + new Vector3(grid.width, 0, -grid.height);
                float distance = Mathf.Max(128, grid.height * fit * (elevation >= 60 ? .5f : 1f) + 32);
                camera.transform.SetPositionAndRotation(focus - rotation * Vector3.forward * distance, rotation);
                camera.orthographicSize = grid.height * fit * Mathf.Sin(elevation * Mathf.Deg2Rad);
                camera.aspect = grid.width * fit / camera.orthographicSize;
                ViewRevision++;
                var request = new UniversalRenderPipeline.SingleCameraRequest { destination = texture };
                // On the first offscreen frame the ice kit may still show the open-water
                // surface. Prime it before returning an image that can be cached.
                if (ViewRevision == 1 && grid.PaintedIce) RenderPipeline.SubmitRenderRequest(camera, request);
                RenderPipeline.SubmitRenderRequest(camera, request);
            }

            internal void Render() => RenderInto(texture);

            void RenderInto(RenderTexture target)
            {
                var rotation = Quaternion.Euler(pitch, angle, 0);
                var focus = root.transform.position + new Vector3(grid.width + offset.x, 0, -grid.height + offset.y);
                camera.orthographicSize = (Mathf.Max(grid.width, grid.height) + 10) * zoom;
                camera.transform.SetPositionAndRotation(focus - rotation * Vector3.forward * 370, rotation);
                RenderPipeline.SubmitRenderRequest(camera, new UniversalRenderPipeline.SingleCameraRequest { destination = target });
                ViewRevision++;
            }

            internal byte[] Capture()
            {
                var previous = RenderTexture.active;
                var poster = RenderTexture.GetTemporary(PreviewWidth,1080,24,RenderTextureFormat.ARGB32);
                var image = new Texture2D(poster.width,poster.height,TextureFormat.RGB24,false);
                try
                {
                    camera.aspect = (float)poster.width/poster.height;
                    RenderInto(poster);
                    RenderTexture.active = poster;
                    image.ReadPixels(new Rect(0,0,poster.width,poster.height),0,0,false);
                    return image.EncodeToJPG(91);
                }
                finally
                {
                    RenderTexture.active = previous;
                    RenderTexture.ReleaseTemporary(poster);
                    Destroy(image);
                }
            }

            public void Dispose()
            {
                if (backdrop) ReleasePreviewObject(backdrop);
                if (backdropMaterial) ReleasePreviewObject(backdropMaterial);
                if (backdropMesh) ReleasePreviewObject(backdropMesh);
                if (overviewBanner) ReleasePreviewObject(overviewBanner);
                root.SetActive(false);
                ReleasePreviewObject(root);
                texture.Release();
                ReleasePreviewObject(texture);
            }
        }
    }
}

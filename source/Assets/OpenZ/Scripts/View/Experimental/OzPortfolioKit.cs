// OpenZ-VK (GPL-3.0).
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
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
            public Material ground, cliff, pit, water;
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
            Pending != null && scene.path == ScenePath(Instance.For(Pending.grid.planet).template) ? Pending : null;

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
                if (entry.ot == 2 || entry.ot == 7) Place(entry, grid.planet, maps.transform, collider);
            var camera = scene.GetRootGameObjects().Select(root => root.GetComponent<RtsCamera>()).FirstOrDefault(view => view);
            if (camera)
            {
                var fort = grid.objects.First(obj => obj.owner == "red" && obj.kind == "building:fort_back");
                camera.mapSizeMeters = new Vector2(grid.width * 2, grid.height * 2);
                camera.focus = new Vector3(fort.x * 2 + 10, 0, -(fort.y * 2 + 12));
            }
        }

        void Place(ZMapData.Obj data, string planet, Transform root, MeshCollider floor)
        {
            string type = data.Type, key = type;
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
                float modelLength = family == "arctic" ? 18 : family == "city" ? 12 : family == "jungle" ? 22 : 20.6f;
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
                case "rock":
                    int variation = data.x * 13 + data.y * 17;
                    key = planet == "city" ? "city_block" : "rock_desert_" + (variation & 3);
                    yaw = (variation & 15) * 22.5f;
                    break;
                case "rockets": key = "grenades"; break;
                default:
                    if (data.ot == 5) key = "bs01_" + type;
                    else if (data.ot == 3 || data.ot == 4) width = height = 2;
                    if (data.ot >= 3 && data.ot <= 5 && data.owner == "blue") yaw = 180;
                    break;
            }
            var prefab = Prefab(key);
            if (!prefab) throw new InvalidOperationException("Missing runtime map model: " + key);
            var view = Instantiate(prefab, root);
            view.name = type + "_" + data.x + "_" + data.y;
            var position = root.TransformPoint(new Vector3(data.x * 2 + width, 0, -(data.y * 2 + height + (type == "rock" ? 4 : 0))));
            if (bridge) position.y += .06f;
            else if (floor && floor.Raycast(new Ray(position + Vector3.up * 100, Vector3.down), out var hit, 200))
                position.y = hit.point.y;
            view.transform.SetPositionAndRotation(position, Quaternion.Euler(0, yaw, 0));
            view.transform.localScale = scale;
            if (view.TryGetComponent<TeamPaint>(out var paint))
            {
                paint.Team = ZMapData.ParseOwner(data.owner);
                paint.Apply();
            }
            if (type == "rock")
            {
                var properties = new MaterialPropertyBlock();
                foreach (var renderer in view.GetComponentsInChildren<Renderer>())
                {
                    if (!renderer.sharedMaterials.Any(material => material && material.HasProperty("_OzAiRockV5Detail"))) continue;
                    renderer.GetPropertyBlock(properties);
                    properties.SetFloat("_OzAiRockV5", OzAiTerrainV4.Profile(planet));
                    properties.SetFloat("_OzAiRockV5Detail", 1);
                    renderer.SetPropertyBlock(properties);
                }
            }
        }

        internal sealed class Preview : IDisposable
        {
            const int Layer = 30;
            readonly GameObject root;
            readonly Camera camera;
            readonly ZMapData grid;
            readonly RenderTexture texture;
            readonly List<Transform> flags = new();
            MeshCollider terrainFloor;
            float waterHeight = float.NegativeInfinity;
            MeshFilter borders;
            Material borderMaterial;
            internal RenderTexture Texture => texture;
            internal const int PreviewWidth = 1920;
            internal float ConversionProgress { get; private set; }
            internal int ViewRevision { get; private set; }
            float angle, pitch = 55, zoom = 1;
            Vector2 offset;

            internal Preview(ZMapData grid)
            {
                this.grid = grid;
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
                texture = new RenderTexture(PreviewWidth, 1080, 24, RenderTextureFormat.ARGB32)
                    { filterMode = FilterMode.Bilinear, name = "Portfolio HD preview" };
                camera.aspect = (float)texture.width / texture.height;
                texture.Create();
                var lamp = new GameObject("Preview sun");
                lamp.transform.SetParent(root.transform, false);
                lamp.transform.rotation = Quaternion.Euler(55, -34, 0);
                var light = lamp.AddComponent<Light>();
                light.type = LightType.Directional;
                light.cullingMask = 1 << Layer;
                light.intensity = 1.65f;
            }

            internal IEnumerator Build()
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
                conversion.RuntimeGrid = grid;
                conversion.DeferRuntimeBuild = true;
                target.SetActive(true);
                foreach (float terrainProgress in conversion.BuildSteps(grid, true, true))
                {
                    ConversionProgress = .70f * terrainProgress;
                    SetLayers(target.transform);
                    yield return null;
                }
                if (!conversion.IsPaletteV5) throw new InvalidOperationException("V5 terrain was not constructed.");
                var floor = target.GetComponentInChildren<MeshCollider>();
                terrainFloor = floor;
                foreach (var renderer in target.GetComponentsInChildren<MeshRenderer>())
                    if (renderer.name.StartsWith("WAT_", StringComparison.Ordinal))
                        waterHeight = Mathf.Max(waterHeight, renderer.bounds.max.y);
                SetLayers(target.transform);
                Physics.SyncTransforms();
                var objects = new GameObject("Preview models");
                objects.transform.SetParent(root.transform, false);
                try
                {
                    ConversionProgress = .70f;
                    yield return null;
                    for (int i = 0; i < grid.objects.Count; i++)
                    {
                        Instance.Place(grid.objects[i], grid.planet, objects.transform, floor);
                        var model = objects.transform.GetChild(objects.transform.childCount - 1);
                        if (grid.objects[i].kind == "map_item:flag") flags.Add(model);
                        foreach (var behaviour in model.GetComponentsInChildren<MonoBehaviour>(true)) behaviour.enabled = false;
                        SetLayers(model);
                        if ((i & 31) == 31)
                        {
                            ConversionProgress = .70f + .30f * (i + 1) / grid.objects.Count;
                            yield return null;
                        }
                    }
                    ConversionProgress = 1;
                }
                finally { if (floor) floor.enabled = false; }
            }

            static void SetLayers(Transform root)
            {
                foreach (var child in root.GetComponentsInChildren<Transform>(true)) child.gameObject.layer = Layer;
            }

            internal void Move(float yaw, float tilt, float distance, Vector2 pan)
            {
                angle += yaw;
                pitch = Mathf.Clamp(pitch + tilt, 24, 83);
                zoom = Mathf.Clamp(zoom + distance, .27f, 1.65f);
                offset += pan;
                Render();
            }

            internal void Reset()
            {
                angle = 0;
                pitch = 55;
                zoom = 1;
                offset = Vector2.zero;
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

            internal void SetTerritoryBorders(int size)
            {
                if (borders && borders.sharedMesh)
                {
                    Destroy(borders.sharedMesh);
                    borders.sharedMesh = null;
                }
                if (size == 0 || !terrainFloor) return;
                if (!borders)
                {
                    var overlay = new GameObject("Preview territory borders") { layer = Layer };
                    overlay.transform.SetParent(root.transform, false);
                    borders = overlay.AddComponent<MeshFilter>();
                    borderMaterial = new Material(Shader.Find("OpenZ/Overlay"));
                    var renderer = overlay.AddComponent<MeshRenderer>();
                    renderer.sharedMaterial = borderMaterial;
                    renderer.shadowCastingMode = ShadowCastingMode.Off;
                    renderer.receiveShadows = false;
                }

                var tiles = OzPortfolioMinimap.TerritoryIndices(grid);
                var vertices = new List<Vector3>();
                var colors = new List<Color>();
                var triangles = new List<int>();
                var neutral = grid.planet == "arctic" ? new Color(.32f, .32f, .32f) : Color.white;
                float radius = .28f * size;
                terrainFloor.enabled = true;
                Physics.SyncTransforms();
                try
                {
                    for (int y = 0; y < grid.height; y++)
                    for (int x = 0; x < grid.width; x++)
                    {
                        int tile = x + y * grid.width;
                        if (x > 0 && y % 2 == 0 && tiles[tile] != tiles[tile - 1]) Dot(x, y, x * 2, -(2 * y + 1));
                        if (y > 0 && x % 2 == 0 && tiles[tile] != tiles[tile - grid.width]) Dot(x, y, 2 * x + 1, -2 * y);
                    }
                }
                finally { terrainFloor.enabled = false; }

                var mesh = new Mesh { name = "Preview territory dots", indexFormat = IndexFormat.UInt32 };
                mesh.SetVertices(vertices);
                mesh.SetColors(colors);
                mesh.SetTriangles(triangles, 0);
                borders.sharedMesh = mesh;

                void Dot(int x, int y, float worldX, float worldZ)
                {
                    var terrain = grid.ClassAt(x, y);
                    if (terrain == ZClass.Impassable || terrain == ZClass.DeepWater) return;
                    var center = root.transform.TransformPoint(new Vector3(worldX, 0, worldZ));
                    if (!terrainFloor.Raycast(new Ray(center + Vector3.up * 100, Vector3.down), out var hit, 200)) return;
                    center = root.transform.InverseTransformPoint(hit.point);
                    if (terrain == ZClass.Water) center.y = Mathf.Max(center.y, waterHeight - root.transform.position.y);
                    center.y += .10f;
                    int start = vertices.Count;
                    vertices.Add(center);
                    colors.Add(neutral);
                    const int sides = 12;
                    for (int i = 0; i < sides; i++)
                    {
                        float a = i * (2 * Mathf.PI / sides);
                        var direction = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                        vertices.Add(center + direction * radius * .62f);
                        colors.Add(neutral);
                        vertices.Add(center + direction * radius);
                        colors.Add(new Color(.10f, .10f, .10f));
                        int near = start + 1 + 2 * i, next = start + 1 + 2 * ((i + 1) % sides);
                        triangles.Add(start); triangles.Add(near); triangles.Add(next);
                        triangles.Add(near); triangles.Add(near + 1); triangles.Add(next);
                        triangles.Add(next); triangles.Add(near + 1); triangles.Add(next + 1);
                    }
                }
            }

            internal void Render()
            {
                var rotation = Quaternion.Euler(pitch, angle, 0);
                var focus = root.transform.position + new Vector3(grid.width + offset.x, 0, -grid.height + offset.y);
                camera.orthographicSize = (Mathf.Max(grid.width, grid.height) + 10) * zoom;
                camera.transform.SetPositionAndRotation(focus - rotation * Vector3.forward * 370, rotation);
                RenderPipeline.SubmitRenderRequest(camera, new UniversalRenderPipeline.SingleCameraRequest { destination = texture });
                ViewRevision++;
            }

            internal byte[] Capture()
            {
                Render();
                var previous = RenderTexture.active;
                var image = new Texture2D(texture.width, texture.height, TextureFormat.RGB24, false);
                try
                {
                    RenderTexture.active = texture;
                    image.ReadPixels(new Rect(0, 0, texture.width, texture.height), 0, 0, false);
                    return image.EncodeToJPG(91);
                }
                finally { RenderTexture.active = previous; Destroy(image); }
            }

            public void Dispose()
            {
                root.SetActive(false);
                if (borders && borders.sharedMesh) Destroy(borders.sharedMesh);
                if (borderMaterial) Destroy(borderMaterial);
                Destroy(root);
                texture.Release();
                Destroy(texture);
            }
        }
    }
}

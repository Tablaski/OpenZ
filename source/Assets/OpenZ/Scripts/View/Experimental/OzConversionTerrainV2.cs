// OpenZ-VK (GPL-3.0).
using System.Collections.Generic;
using System.Linq;
using OpenZ.Sim;
using UnityEngine;
using UnityEngine.Rendering;

namespace OpenZ.Experimental
{
    /// <summary>Build a continuous surface from a Zod grid. Gameplay uses the native tile and object records.</summary>
    [DefaultExecutionOrder(-500)]
    public partial class OzConversionTerrainV2 : MonoBehaviour
    {
        public string mapId;
        public Material ground, cliff, pit, water;
        public bool bakeWithPaletteV3;
        internal ZMapData RuntimeGrid { get; set; }
        internal bool DeferRuntimeBuild { get; set; }

        public bool IsPaletteV3 { get; private set; }
        public bool IsPaletteV4 { get; private set; }
        public bool IsPaletteV5 { get; private set; }
        public bool IsPaletteV6 { get; private set; }
        internal OzArcticV6.Ice ArcticIce { get; private set; }

        const int Apron = 24;
        const float WaterLevel = -.33f;
        readonly List<Object> generated = new List<Object>();
        Material previousSky, convertedSky;
        internal bool OverviewOnly;

        protected void Awake()
        {
            if (DeferRuntimeBuild) return;
            var portfolio = OzPortfolioKit.PendingFor(gameObject.scene);
            RuntimeGrid ??= portfolio?.grid;
            if (RuntimeGrid != null)
            {
                mapId = RuntimeGrid.file;
                if (portfolio != null)
                    foreach (Transform child in transform) child.gameObject.SetActive(false);
                Build(RuntimeGrid, true);
            }
            else
            {
                var asset = Resources.Load<TextAsset>("OpenZ/Maps/" + mapId + "_grid");
                Build(ZMapData.FromJson(asset.text), true);
            }
            Physics.SyncTransforms();
        }

        public void Build(ZMapData map, bool render)
        {
            foreach (var _ in BuildSteps(map, render, false)) { }
        }

        internal IEnumerable<float> BuildSteps(ZMapData map, bool render, bool incremental, bool scenePerimeter = true)
        {
            int step = map.width * map.height > 30000 ? 2 : 1;
            int width = (map.width * 2 + Apron * 2) / step, height = (map.height * 2 + Apron * 2) / step;
            int stride = width + 1;
            var vertices = new List<Vector3>(stride * (height + 1));
            var uv = new List<Vector2>(vertices.Capacity);
            var channels = new[] { new List<int>(), new List<int>(), new List<int>() };
            var bridgeSpans = BridgeSpans(map);
            bool generatedMap = RuntimeGrid != null;
            // Early converted scenes predate the aiMap field. Identify them by
            // catalog entry without touching the recorded grid or simulation.
            bool legacyV7 = render && !generatedMap && !map.aiMap && OzAiTerrainV5.Active &&
                OzAiTerrainV5.ForV7(map.planet) && OzAiMapCatalog.V2.Any(entry => entry.Id == mapId);
            bool useV4 = render && (legacyV7 || bakeWithPaletteV3 && map.aiMap) && (generatedMap || OzAiTerrainV4.Active(map.planet));
            IsPaletteV4 = useV4;
            IsPaletteV5 = useV4 && (RuntimeGrid != null || OzAiTerrainV5.Active);
            IsPaletteV7 = IsPaletteV5 && OzAiTerrainV5.ForV7(map.planet);
            var profileV8 = IsPaletteV7 ? OzTerrainV8.For(map.planet) : null;
            bool biomeV7 = IsPaletteV7 && map.planet != "jungle";
            bool arcticV5 = IsPaletteV5 && map.planet == "arctic";
            var arcticKit = arcticV5 && !generatedMap ? OzArcticV6.For(map) : null;
            IsPaletteV6 = arcticKit != null;
            bool desertV5 = IsPaletteV5 && map.planet == "desert";
            bool clearHardBridgeShoulders = IsPaletteV5 && map.planet is "arctic" or "desert" or "volcanic";
            var waterUnderBridge = render ? BridgeWater(map, desertV5) : null;
            ArcticIce = IsPaletteV6 ? new OzArcticV6.Ice(map, waterUnderBridge) : null;
            var bridgeClearance = useV4 ? OzAiTerrainV4.Bridges(map) : System.Array.Empty<OzAiTerrainV4.Bridge>();
            var ridges = useV4 ? OzAiTerrainV4.StraightRidges(map) : null;
            var terraces = useV4 && map.planet == "jungle" ? new OzJungleTerracesV4(map) : null;
            // Legacy picking uses the original heights and triangle order.
            var picking = legacyV7 && IsPaletteV7 ? new List<Vector3>(vertices.Capacity) : null;
            var pickingChannels = picking == null ? null : new[] { new List<int>(), new List<int>(), new List<int>() };
            bool UnderBridge(ZMapData data, int index) => bridgeSpans[index];
            bool WaterUnderBridge(ZMapData data, int index) => waterUnderBridge[index];
            bool StraightRidge(ZMapData data, int index) => ridges[index];
            for (int row = 0; row <= height; row++)
            {
                for (int col = 0; col <= width; col++)
                {
                    float x = col * step - Apron, z = row * step - Apron;
                    vertices.Add(new Vector3(x, Height(x, z), -z));
                    picking?.Add(new Vector3(x, Elevation(map, x, z, Mask(map, x, z, UnderBridge), 0, 0), -z));
                    uv.Add(new Vector2(x / (map.width * 2), 1 - z / (map.height * 2)));
                }
                if (incremental && (row + 1) % 12 == 0) yield return .35f * (row + 1) / (height + 1);
            }

            for (int row = 0; row < height; row++)
            {
                for (int col = 0; col < width; col++)
                {
                    int a = row * stride + col, b = a + 1, c = a + stride, d = c + 1;
                    AddTriangle(a, b, c);
                    AddTriangle(c, b, d);
                }
                if (incremental && (row + 1) % 16 == 0) yield return .35f + .3f * (row + 1) / height;
            }

            // The render mesh is also the picking surface, including the dry banks and the pit beds.
            var mesh = NewMesh("Converted terrain V2", vertices);
            mesh.SetUVs(0, uv);
            mesh.subMeshCount = channels.Length;
            for (int i = 0; i < channels.Length; i++) mesh.SetTriangles(channels[i], i, false);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            var terrain = new GameObject("COL_Terrain", typeof(MeshCollider));
            terrain.transform.SetParent(transform, false);
            var collision = mesh;
            if (picking != null)
            {
                collision = NewMesh("Original converted picking surface", picking);
                collision.SetUVs(0, uv);
                collision.subMeshCount = pickingChannels.Length;
                for (int i = 0; i < pickingChannels.Length; i++) collision.SetTriangles(pickingChannels[i], i, false);
                collision.RecalculateNormals();
                collision.RecalculateBounds();
            }
            terrain.GetComponent<MeshCollider>().sharedMesh = collision;
            if (!render) yield break;
            if (incremental) yield return .70f;

            // The native terrain collider and path grid remain unchanged. Cut
            // the display surface under tile-only spans after freezing the collider.
            if (IsPaletteV7)
            {
                var crossings = OzAiTerrainV5.FixedCrossings(map);
                if (crossings.Length > 0)
                {
                    var all = new List<OzAiTerrainV4.Bridge>(bridgeClearance);
                    foreach (var span in crossings)
                    {
                        var envelope = span.Envelope;
                        all.Add(envelope);
                        for (int along = 1; along < span.tiles-1; along++)
                        for (int cross = 0; cross < 4; cross++)
                        {
                            int x = span.x + (span.vertical ? cross : along);
                            int y = span.y + (span.vertical ? along : cross);
                            waterUnderBridge[y*map.width+x] = true;
                        }
                        for (int i = 0; i < vertices.Count; i++)
                        {
                            var p = vertices[i];
                            float shoulder = envelope.ShoulderClearance(p.x,-p.z);
                            if (shoulder <= 0) continue;
                            float depth = envelope.Clearance(p.x,-p.z);
                            p.y = Mathf.Lerp(p.y, Mathf.Min(p.y, .01f), shoulder);
                            p.y = Mathf.Lerp(p.y, Mathf.Min(p.y, -1.7f), depth);
                            vertices[i] = p;
                        }
                    }
                    bridgeClearance = all.ToArray();
                    if (IsPaletteV6) ArcticIce = new OzArcticV6.Ice(map, waterUnderBridge);
                }
            }

            var arcticEdges = arcticV5 ? new ArcticEdges(map) : null;
            var palette = (bakeWithPaletteV3 || IsPaletteV7) && PaletteV3.Supports(map.planet) &&
                map.tiles?.Length == map.width * map.height ? new PaletteV3(map) : null;
            IsPaletteV3 = palette != null || (bakeWithPaletteV3 && map.planet == "arctic");
            var surfaceGround = map.planet switch
            {
                "volcanic" => VolcanicGround(map, palette, useV4),
                "arctic" => ArcticGround(map, useV4, arcticEdges),
                _ => LandGround(map, palette, useV4)
            };
            if (useV4)
            {
                surfaceGround.SetFloat("_OzAiTerrainProfile", OzAiTerrainV4.Profile(map.planet));
                surfaceGround.name = map.planet + " palette V4";
            }
            var rockFace = map.planet == "jungle" ? surfaceGround
                : map.planet == "volcanic" && !useV4 ? cliff : TiledRock(arcticKit ? arcticKit.basalt : cliff, useV4);
            if (arcticKit)
            {
                surfaceGround.SetTexture("_OzArcticDetail", arcticKit.snowDetail);
                surfaceGround.SetFloat("_OzArcticV6", 1);
                rockFace.SetFloat("_TriScale", .09f);
            }
            var floor = map.planet == "jungle" ? surfaceGround
                : map.planet == "volcanic" ? pit : TiledRock(pit, useV4);
            if (IsPaletteV5)
            {
                surfaceGround.SetFloat("_OzAiTerrainV5", 1);
                if ((generatedMap || biomeV7) && surfaceGround.HasProperty("_OzAiRockV5Detail"))
                    surfaceGround.SetFloat("_OzAiRockV5Detail", 1);
                if (rockFace != surfaceGround && rockFace.HasProperty("_OzAiRockV5"))
                {
                    rockFace.SetFloat("_OzAiRockV5", OzAiTerrainV4.Profile(map.planet));
                    if (generatedMap || biomeV7) rockFace.SetFloat("_OzAiRockV5Detail", biomeV7 ? 2 : 1);
                    rockFace.SetTexture("_OzAiV5GroundPaint", surfaceGround.GetTexture("_BaseMap"));
                    rockFace.SetVector("_OzAiV5GroundRect", new Vector4(0, -2 * map.height, .5f / map.width, .5f / map.height));
                }
            }
            bool cityV5 = IsPaletteV5 && map.planet == "city";
            if (biomeV7 && rockFace.HasProperty("_BaseColor") && (cityV5 || desertV5))
            {
                var kit = Resources.Load<OzBiomeV7Assets>(OzBiomeV7Assets.Resource);
                if (kit)
                {
                    var stone = cityV5 ? kit.cityStone : kit.desertStone;
                    var top = cityV5 ? kit.cityTop : kit.desertTop;
                    if (stone && top)
                    {
                        // The painted rock beds already include joints. Keep the top
                        // projection but omit procedural cracks on both materials.
                        rockFace.SetTexture("_BaseMap", stone);
                        rockFace.SetTexture("_OzV7Ledge", top);
                        rockFace.SetFloat("_TopBlend", 0);
                        rockFace.SetFloat("_OzAiRockV5Detail", 3);
                        rockFace.SetFloat("_OzAiRockV5", 0);
                        rockFace.SetFloat("_FlatShade", 1);
                        rockFace.SetFloat("_Smoothness", .05f);
                        rockFace.SetFloat("_TriHeight", cityV5 ? 26 : 29);
                        rockFace.SetFloat("_TriScale", cityV5 ? .074f : .082f);
                    }
                }
                var tint = cityV5 ? new Color(.86f,.83f,.82f,1) : new Color(.92f,.84f,.77f,1);
                rockFace.SetColor("_BaseColor",rockFace.GetColor("_BaseColor")*tint);
            }
            bool jungleRim=IsPaletteV7 && !biomeV7 && mapId!="SM16";
            if (jungleRim) JungleRim(map,vertices,terraces,bridgeClearance);
            if (IsPaletteV7 && !biomeV7) JungleV7(map, surfaceGround, vertices, stride, step, waterUnderBridge, bridgeClearance);
            terrain.AddComponent<MeshFilter>().sharedMesh = IsPaletteV5 ? map.planet switch
            {
                "city" => CityBorderSurface(map, vertices, uv, channels, bridgeClearance, waterUnderBridge),
                "arctic" => ArcticSnowBanks(map, vertices, channels, stride, step, arcticEdges, bridgeClearance, HeightWithWetness),
                "jungle" when mapId == "SM16" => JungleRavineSurface(map, vertices, uv, channels, stride, step, bridgeClearance),
                _ when IsPaletteV7 => JungleBankSurface(map, mesh, vertices, uv, channels, bridgeClearance, stride, step),
                _ => mesh
            } : mesh;
            if (biomeV7)
                BiomeDetailsV7(map, surfaceGround, terrain.GetComponent<MeshFilter>().sharedMesh, bridgeClearance, arcticKit ?? (profileV8 != null && arcticV5 ? OzArcticV6.For(map) : null));
            profileV8?.Bind(surfaceGround);
            if (biomeV7 && (cityV5 || desertV5)) LayeredRim(map,rockFace,cityV5);
            if (biomeV7 && arcticV5)
                foreach (var root in gameObject.scene.GetRootGameObjects())
                    foreach (var lighting in root.GetComponentsInChildren<DayNight>(true))
                        lighting.arcticLight=false; // L10 already gets a cold tint from its snow material.
            terrain.AddComponent<MeshRenderer>().sharedMaterials = cityV5
                ? new[] { surfaceGround, rockFace, floor, biomeV7 ? rockFace : CityBorderConcrete() }
                : new[] { surfaceGround, rockFace, floor };
            if (incremental) yield return .87f;
            // Portfolio ice uses the same mask and material as a converted crossing.
            // Keep the generated map's own snow, cliffs and boundary dressing.
            var winterWater = arcticKit;
            if (generatedMap && arcticV5 && map.PaintedIce)
            {
                winterWater = OzArcticV6.For(map);
                if (winterWater) ArcticIce = new OzArcticV6.Ice(map, waterUnderBridge);
            }
            BuildWater(map, useV4, arcticEdges, waterUnderBridge, winterWater, vertices, stride, step, jungleRim ? step : 0);
            if (arcticKit) OzArcticV6.BuildRim(map, arcticKit, transform, Height);
            // Portfolio previews start with an empty terrain root. The imported
            // street strips beyond the playable area belong to the match scene.
            if (cityV5 && scenePerimeter) BuildCityBorderRuins(map, Height);
            if (profileV8 != null)
            {
                if (scenePerimeter && map.planet != "desert")
                {
                    previousSky = RenderSettings.skybox;
                    convertedSky = profileV8.CreateSky();
                    generated.Add(convertedSky);
                    RenderSettings.skybox = convertedSky;
                }
                if (!OverviewOnly)
                    BuildV8Horizon(map,profileV8,Height);
            }
            if (IsPaletteV5 && map.planet == "volcanic")
            {
                float SceneryHeight(float x,float z) => IsPaletteV7 ? VolcanicShelf(map,x,z,Height(x,z)) : Height(x,z);
                SeatVolcanicLandmarks(map, SceneryHeight);
                BuildVolcanicVents(map, SceneryHeight, bridgeClearance);
            }
            string profile = profileV8 != null ? "V8" : IsPaletteV7 ? "V7" : IsPaletteV6 ? "V6" : IsPaletteV5 ? "V5" : IsPaletteV4 ? "V4" : IsPaletteV3 ? "V3" : "V2";
            float shaderProfile = surfaceGround.HasProperty("_OzAiTerrainProfile") ? surfaceGround.GetFloat("_OzAiTerrainProfile") : 0;
            Debug.Log($"[AI map terrain] {mapId} {profile}, {surfaceGround.shader.name}, shader profile {shaderProfile}");
            if (terraces?.HasTerraces == true) SeatTerraceViews();

            float Height(float x, float z) => HeightWithWetness(x, z, -1);

            float HeightWithWetness(float x, float z, float wetOverride)
            {
                float clearance = 0, shoulderClearance = 0;
                foreach (var bridge in bridgeClearance)
                {
                    clearance = Mathf.Max(clearance, bridge.Clearance(x, z));
                    if (clearHardBridgeShoulders)
                        shoulderClearance = Mathf.Max(shoulderClearance, bridge.ShoulderClearance(x, z));
                }
                if (desertV5 && shoulderClearance > 0)
                    clearance = Mathf.Max(clearance, Mathf.SmoothStep(0, 1, Mask(map, x, z, WaterUnderBridge) * 2));
                float ridge = useV4 ? Mask(map, x, z, StraightRidge) : 0;
                float height = Elevation(map, x, z, Mask(map, x, z, UnderBridge), clearance, ridge, wetOverride,
                    shoulderClearance, generatedMap);
                if (terraces?.HasTerraces == true && clearance == 0)
                    height += TerraceAdjustment(map, terraces, x, z, height);
                return height;
            }

            void SeatTerraceViews()
            {
                foreach (var root in gameObject.scene.GetRootGameObjects())
                {
                    if (root.name != "ZodObjects") continue;
                    foreach (Transform view in root.transform)
                    {
                        if (view.name.StartsWith("bridge_", System.StringComparison.Ordinal)) continue;
                        var position = view.position;
                        float x = position.x, z = -position.z;
                        if (TerraceAdjustment(map, terraces, x, z, 0) == 0) continue;
                        float reference = Elevation(map, x, z, Mask(map, x, z, UnderBridge), 0, 0);
                        view.position += Vector3.up * (Height(x, z) - reference);
                    }
                }
            }

            void AddTriangle(int a, int b, int c)
            {
                Classify(vertices, channels, a, b, c);
                if (picking != null) Classify(picking, pickingChannels, a, b, c);
            }

            static void Classify(List<Vector3> vertices, List<int>[] channels, int a, int b, int c)
            {
                float lo = Mathf.Min(vertices[a].y, Mathf.Min(vertices[b].y, vertices[c].y));
                float hi = Mathf.Max(vertices[a].y, Mathf.Max(vertices[b].y, vertices[c].y));
                var triangles = channels[hi < -0.35f ? 2 : hi > 0.9f || hi - lo > 0.8f ? 1 : 0];
                triangles.Add(a);
                triangles.Add(b);
                triangles.Add(c);
            }
        }

        Mesh JungleRavineSurface(ZMapData map, List<Vector3> source, List<Vector2> uv, List<int>[] channels,
            int stride, int step, OzAiTerrainV4.Bridge[] bridges)
        {
            var surface = new List<Vector3>(source);
            int across = Mathf.Max(1, 2 / step), along = Mathf.Max(1, 4 / step);
            for (int index = along * stride; index < source.Count - along * stride; index++)
            {
                var point = source[index];
                float x = point.x, z = -point.z;
                float left = Mathf.Min(x - 74, 99 - x), right = Mathf.Min(x - 109, 129 - x);
                float interior = Mathf.Min(Mathf.Max(left, right), Mathf.Min(z - 54, 192 - z));
                if (interior <= 0 || Mask(map, x, z, Road) > 0 ||
                    System.Array.Exists(bridges, bridge => bridge.Clearance(x, z) > 0)) continue;
                float surfaceY = 0, total = 0;
                for (int row = -along; row <= along; row++)
                for (int col = -across; col <= across; col++)
                {
                    float weight = (along + 1 - Mathf.Abs(row)) * (across + 1 - Mathf.Abs(col));
                    surfaceY += source[index + row * stride + col].y * weight;
                    total += weight;
                }
                var role = map.ClassAt(Mathf.FloorToInt(x * .5f), Mathf.FloorToInt(z * .5f));
                float limit = role is ZClass.Impassable or ZClass.Water or ZClass.DeepWater ? 1.9f : .55f;
                float adjustment = Mathf.Clamp(surfaceY / total - point.y, -limit, limit);
                point.y += adjustment * Mathf.SmoothStep(0, 1, interior / 3);
                surface[index] = point;
            }
            var mesh = NewMesh("SM16 ravine render surface", surface);
            mesh.SetUVs(0, uv);
            mesh.subMeshCount = channels.Length;
            for (int i = 0; i < channels.Length; i++) mesh.SetTriangles(channels[i], i, false);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        static float TerraceAdjustment(ZMapData map, OzJungleTerracesV4 terraces, float x, float z, float height)
        {
            float tx = x * .5f - .5f, ty = z * .5f - .5f;
            int left = Mathf.FloorToInt(tx), top = Mathf.FloorToInt(ty);
            float fx = tx - left, fy = ty - top;
            return Read(left, top) * (1 - fx) * (1 - fy) + Read(left + 1, top) * fx * (1 - fy)
                + Read(left, top + 1) * (1 - fx) * fy + Read(left + 1, top + 1) * fx * fy;

            float Read(int col, int row) =>
                col >= 0 && row >= 0 && col < map.width && row < map.height &&
                terraces.TryGetHeight(row * map.width + col, out float sample) ? sample - height : 0;
        }

        Material TiledRock(Material original, bool useV4)
        {
            var material = new Material(original);
            material.SetFloat("_Triplanar", 1);
            material.SetFloat("_TriScale", useV4 ? .15f : .11f);
            generated.Add(material);
            return material;
        }

        // World-space noise breaks straight grid edges. The centres of ordinary tiles stay near the
        // road grade, while solid tiles rise or sink according to their corresponding palette role.
        static float Elevation(ZMapData map, float x, float z, float span, float clearance, float ridge,
            float wetOverride = -1, float shoulderClearance = 0, bool generatedMap = false)
        {
            float warpX = (Mathf.PerlinNoise(x * .27f, z * .27f) - .5f) * .7f;
            float warpZ = (Mathf.PerlinNoise(z * .29f + 7, x * .29f) - .5f) * .7f;
            bool city = map.planet == "city", jungle = map.planet == "jungle", arctic = map.planet == "arctic";
            float wet = wetOverride >= 0 ? wetOverride : Mask(map, x + warpX, z + warpZ, Wet);
            float solid = Mask(map, x + warpX, z + warpZ, Solid);
            float road = Mask(map, x, z, Road);
            if (generatedMap && road < .5f && wet < .5f)
            {
                float sx = x + warpX, sz = z + warpZ;
                float shoulders = (Mask(map, sx - .8f, sz, Solid) + Mask(map, sx + .8f, sz, Solid) +
                    Mask(map, sx, sz - .8f, Solid) + Mask(map, sx, sz + .8f, Solid)) * .25f;
                solid = Mathf.Lerp(solid, shoulders, .62f);
            }
            float outside = Mathf.Max(Mathf.Max(-x, x - map.width * 2), Mathf.Max(-z, z - map.height * 2));
            float rim = Mathf.SmoothStep(0, 1, Mathf.Max(0, outside - 1) / 9);
            float support = 0;
            if (solid > .28f)
                support = (Mask(map, x - 2, z, Solid) + Mask(map, x + 2, z, Solid)
                    + Mask(map, x, z - 2, Solid) + Mask(map, x, z + 2, Solid)) * .25f;
            float bankHeight = Mathf.SmoothStep(0, 1, (solid - .28f) / .72f)
                * Mathf.Lerp(.35f, 1, Mathf.Clamp01(support * 1.7f));
            float straight = Mathf.SmoothStep(0, 1, (ridge - .5f) / .36f);
            bankHeight = Mathf.Lerp(bankHeight, .88f, straight) * (1 - Mathf.Max(clearance, shoulderClearance));
            float relief = Mathf.Max(bankHeight, rim);
            float hummock = Mathf.PerlinNoise(x * .085f, z * .085f);
            float baseHeight = (hummock - .42f) * (city ? .11f : .32f) * (1 - road);
            float deep = Mathf.Max(Mask(map, x + warpX, z + warpZ, Deep), span);
            float ravine = Mathf.SmoothStep(0, 1, (Mathf.Max(wet, span) - .20f) / .65f)
                * Mathf.Lerp(city ? 1.18f : jungle ? .88f : .65f, 2.5f, deep);
            float elevation = city ? 2.75f + hummock * 1.7f : (jungle ? 3.1f : 2.2f) + hummock * 3.4f;
            elevation = Mathf.Lerp(elevation, (jungle ? 4.9f : city ? 3.6f : 3.9f), straight * .8f);
            if (arctic)
            {
                float drift = Mathf.PerlinNoise((x + z * .52f) * .16f, z * .049f);
                baseHeight += drift * drift * .52f * (1 - road) * (1 - wet);
                // The ramp toes and corner bases seat at road grade, below the snow drifts.
                baseHeight *= 1 - shoulderClearance;
                elevation = Mathf.Lerp(3.6f, 6.4f, hummock);
                elevation += Mathf.SmoothStep(0, 1, (outside - 5) / 18)
                    * (2 + Mathf.PerlinNoise(x * .034f + 57, z * .046f) * 13);
            }
            float height = baseHeight + relief * elevation * (1 - Mathf.SmoothStep(0, 1, span * 2)) - ravine;
            // Keep the lateral bridge envelope below the rails and the water plane.
            // The falloff reaches zero at both approaches, preserving the road grade.
            return Mathf.Lerp(height, Mathf.Min(height, -.5f), clearance);
        }

        static bool[] BridgeSpans(ZMapData map)
        {
            var spans = new bool[map.width * map.height];
            foreach (var obj in map.objects)
            {
                bool vertical = obj.kind == "building:bridge_vert";
                if (!vertical && obj.kind != "building:bridge_horz") continue;
                int length = 5 + (obj.extra_links < 100 ? obj.extra_links : 0);
                for (int along = 1; along < length - 1; along++)
                for (int across = 0; across < 4; across++)
                {
                    int x = obj.x + (vertical ? across : along), y = obj.y + (vertical ? along : across);
                    if (x < map.width && y < map.height) spans[y * map.width + x] = true;
                }
            }
            return spans;
        }

        static bool Wet(ZMapData map, int index) =>
            (map.HasLava && map.lava[index] > 0) || map.classes[index] == (int)ZClass.Water || map.classes[index] == (int)ZClass.DeepWater;
        static bool Solid(ZMapData map, int index) => map.classes[index] == (int)ZClass.Impassable && !Wet(map, index);
        static bool Road(ZMapData map, int index) => map.classes[index] == (int)ZClass.Road;
        static bool Lava(ZMapData map, int index) => map.HasLava && map.lava[index] > 0;
        static bool Deep(ZMapData map, int index) => Lava(map, index) || map.classes[index] == (int)ZClass.DeepWater;
        delegate bool TileRole(ZMapData map, int index);

        static float Mask(ZMapData map, float x, float z, TileRole role)
        {
            float tx = x * .5f - .5f, ty = z * .5f - .5f;
            int ix = Mathf.FloorToInt(tx), iy = Mathf.FloorToInt(ty);
            float Cell(int col, int row) =>
                col >= 0 && col < map.width && row >= 0 && row < map.height && role(map, row * map.width + col) ? 1 : 0;
            return Mathf.Lerp(Mathf.Lerp(Cell(ix, iy), Cell(ix + 1, iy), tx - ix),
                Mathf.Lerp(Cell(ix, iy + 1), Cell(ix + 1, iy + 1), tx - ix), ty - iy);
        }

        // One editor session only. The masks sample adjoining tiles and the palette
        // offsets its lookup by noise. Keep a two-tile halo around every changed input.
        internal sealed class AshCache
        {
            int width, height;
            int[] classes, tiles, lava;
            internal Color32[] Paint, Roads;

            internal bool[] Changes(ZMapData map)
            {
                if (width != map.width || height != map.height || (lava != null) != map.HasLava ||
                    (tiles != null) != (map.tiles?.Length == width * height)) return null;
                var dirty = new bool[width * height];
                for (int k = 0; k < dirty.Length; k++)
                {
                    if (classes[k] == map.classes[k] && (tiles == null || tiles[k] == map.tiles[k]) &&
                        (lava == null || lava[k] == map.lava[k])) continue;
                    int x = k % width, y = k / width;
                    for (int j = Mathf.Max(0, y - 2); j <= Mathf.Min(height - 1, y + 2); j++)
                    for (int i = Mathf.Max(0, x - 2); i <= Mathf.Min(width - 1, x + 2); i++)
                        dirty[j * width + i] = true;
                }
                return dirty;
            }

            internal void Store(ZMapData map, Color32[] paint, Color32[] roads)
            {
                width = map.width;
                height = map.height;
                classes = (int[])map.classes.Clone();
                tiles = map.tiles?.Length == width * height ? (int[])map.tiles.Clone() : null;
                lava = map.HasLava ? (int[])map.lava.Clone() : null;
                Paint = paint;
                // Fault traces depend on the whole map and mutate the road field in place.
                Roads = (Color32[])roads.Clone();
            }
        }
        internal AshCache EditorAsh;

        Material VolcanicGround(ZMapData map, PaletteV3 palette, bool useV4)
        {
            // L07's detail albedo and normals are tileable. Its full-map paint and field are rebuilt
            // here from this layout's road and shore masks, so the original map cannot bleed through.
            int samplesPerTile = IsPaletteV7 ? Mathf.Clamp(2048/Mathf.Max(map.width,map.height),6,16) : 6;
            int w = map.width * samplesPerTile, h = map.height * samplesPerTile;
            var cache = EditableDetails && IsPaletteV7 ? EditorAsh : null;
            var dirty = cache?.Changes(map);
            var paint = dirty == null ? new Color32[w * h] : (Color32[])cache.Paint.Clone();
            var field = dirty == null ? new Color32[w * h] : (Color32[])cache.Roads.Clone();
            var ash = new Color32(107, 95, 85, 255);
            var asphalt = new Color32(91, 77, 75, 255);
            PaintGroundRows(h, row =>
            {
                for (int col = 0; col < w; col++)
                {
                    if (dirty != null && !dirty[(h - row - 1) / samplesPerTile * map.width + col / samplesPerTile])
                    {
                        col += samplesPerTile - 1;
                        continue;
                    }
                    float x = (col + .5f) * 2 / samplesPerTile, z = (h - row - .5f) * 2 / samplesPerTile;
                    float mottle = Mathf.PerlinNoise(x * .13f, z * .13f);
                    float road = RoadBlend(Mask(map, x, z, Road), useV4, .22f, .54f);
                    float heat = Mask(map, x, z, Lava);
                    Color shadeColor;
                    if (palette != null)
                        shadeColor = palette.VolcanicPaint(map, x, z, road, heat, mottle);
                    else
                    {
                        float shade = .81f + mottle * .38f + (Mathf.PerlinNoise(x * .72f, z * .72f) - .5f) * .18f;
                        Color baseColor = Color.Lerp(ash, asphalt, road);
                        shadeColor = Color.Lerp(baseColor * shade, new Color(.25f, .115f, .065f), Mathf.Clamp01(heat * 1.6f));
                    }
                    if (IsPaletteV5)
                    {
                        float ashWeight = (1 - road) * (1 - heat) * (.49f + .20f * mottle);
                        float grey = shadeColor.grayscale * (.88f + .20f * mottle);
                        shadeColor = Color.Lerp(shadeColor, new Color(grey * 1.01f, grey, grey * 1.035f), ashWeight);
                    }
                    shadeColor.a = Mathf.Clamp01(heat * 1.15f);
                    if(IsPaletteV7 && heat>0 && heat<1)
                    {
                        float cinder=Mathf.PerlinNoise(x*1.73f,z*1.79f);
                        shadeColor.a=Mathf.Clamp01(heat*(.48f+.73f*cinder+.17f*mottle));
                    }
                    int index = row * w + col;
                    paint[index] = shadeColor;
                    field[index] = new Color(road, 1, 0, 0);
                }
            });
            cache?.Store(map, paint, field);
            if (IsPaletteV7) LavaFaults(map,field,w,h);
            var material = new Material(ground) { name = palette == null ? "Converted volcanic ground" : "Volcanic palette V3" };
            generated.Add(material);
            material.SetTexture("_BaseMap", NewTexture(w, h, paint, false, "Converted ash and asphalt"));
            material.SetTexture("_GroundSdf", NewTexture(w, h, field, true, "Converted road mask"));
            material.SetVector("_GroundSize", new Vector4(map.width * 2, map.height * 2));
            material.SetVector("_DetailStr", new Vector4(.95f, 1.55f, .4f, .2f));
            if (palette != null)
            {
                material.SetVector("_DetailStr", new Vector4(1.15f, 1.75f, .4f, .29f));
                material.SetFloat("_DetailNormalStr", 1.28f);
            }
            return material;
        }

        void BuildWater(ZMapData map, bool useV4, ArcticEdges arcticEdges, bool[] underDeck, OzArcticV6Assets arcticKit,
            List<Vector3> bed, int stride, int step, int fringe)
        {
            var vertices = new List<Vector3>();
            var indices = new List<int>();
            bool WetSurface(ZMapData data, int index) => Water(data, index) || underDeck[index];
            // Continue the sheet to the foot of the exterior bank when a swamp
            // reaches a map edge. Otherwise the submerged bed ends in a straight cut.
            Vector3 Corner(int x,int y) => new Vector3(x,WaterLevel,-y);
            for (int y = -fringe; y < map.height * 2 + fringe; y++)
            for (int x = -fringe; x < map.width * 2 + fringe; x++)
            {
                float center = Mask(map, Mathf.Clamp(x+.5f,.5f,map.width*2-.5f),
                    Mathf.Clamp(y+.5f,.5f,map.height*2-.5f), WetSurface);
                // On Arctic V5 the bank, rather than the quads of this submerged sheet,
                // determines the visible shoreline. Extend the sheet under the dry edge.
                bool shoreline = arcticEdges != null && arcticEdges.Sample(x + .5f, y + .5f).x > .005f;
                if (center < .12f && !shoreline) continue;
                int a = vertices.Count;
                vertices.Add(Corner(x,y));
                vertices.Add(Corner(x+1,y));
                vertices.Add(Corner(x,y+1));
                vertices.Add(Corner(x+1,y+1));
                indices.AddRange(new[] { a, a + 1, a + 2, a + 2, a + 1, a + 3 });
            }
            if (vertices.Count == 0) return;
            var mesh = NewMesh("Converted water", vertices);
            mesh.SetUVs(0, vertices.ConvertAll(p => new Vector2(p.x, p.z) * .1f));
            mesh.SetTriangles(indices, 0);
            mesh.RecalculateNormals();
            var surface = new GameObject("WAT_Converted", typeof(MeshFilter), typeof(MeshRenderer));
            surface.transform.SetParent(transform, false);
            surface.GetComponent<MeshFilter>().sharedMesh = mesh;
            var oasis = IsPaletteV7 && map.planet == "desert"
                ? Resources.Load<OzBiomeV7Assets>(OzBiomeV7Assets.Resource)?.desertWater : null;
            var canal = IsPaletteV7 && map.planet=="city" && NarrowCanals(map)
                ? Resources.Load<OzBiomeV7Assets>(OzBiomeV7Assets.Resource)?.canalWater : null;
            var look = new Material(oasis ? oasis : canal ? canal : arcticKit ? arcticKit.iceWater : water);
            if (IsPaletteV7 && map.planet=="city")
                Debug.Log($"[V7 water] {mapId}: {look.name}");
            if (oasis) BindDesertBed(map, look, bed, stride, step);
            // The original current map is tied to the reference scene's dimensions and river.
            look.DisableKeyword("_WATER_FLOWMAP");
            if (look.HasProperty("_UseFlowMap")) look.SetFloat("_UseFlowMap", 0);
            if (arcticKit)
            {
                // The authored bed and flow point at The Wall. Keep the tiled ice, water and
                // bed detail, and use the north-up ice coverage for this map.
                look.DisableKeyword("_WATER_BEDMAP");
                float[] shore = null;
                if (IsPaletteV7 && !ArcticIce.Authored)
                {
                    // L10 uses a signed shoreline, independent of the lighting and visible bed.
                    // Keep the ice field, dynamics and material colours from the Arctic kit.
                    shore = arcticEdges.WaterDistance(underDeck);
                    look.SetVector("_OzV7Shore", new Vector4(1, OzL10Shores16.RimWidth,
                        OzL10Shores16.ShallowReach, OzL10Shores16.RimStrength));
                    look.SetVector("_OzV7ShoreTint", ((Color)OzL10Shores16.RimColour).linear);
                }
                else ArcticOpenWaterV6(look);
                ArcticIce.Bind(look, generated, shore);
                Debug.Log($"[AI map Arctic V6] {mapId}: {ArcticIce.FrozenCount} frozen water tiles, " +
                    $"mask {(ArcticIce.Authored ? "The Wall 1.6" : "converted")}");
            }
            else
            {
                if (useV4 && map.planet == "arctic") ArcticWaterLook(look);
                if (arcticEdges != null) ArcticOpenWaterV5(look);
            }
            generated.Add(look);
            surface.GetComponent<MeshRenderer>().sharedMaterial = look;
            if (IsPaletteV5 && map.planet == "city") BuildCityOutfalls(map);
        }

        static bool Water(ZMapData map, int index) =>
            map.classes[index] == (int)ZClass.Water || map.classes[index] == (int)ZClass.DeepWater;

        static bool[] BridgeWater(ZMapData map, bool connectBanks)
        {
            var water = new bool[map.width * map.height];
            bool WetTile(int x, int y) => map.ClassAt(x, y) == ZClass.Water || map.ClassAt(x, y) == ZClass.DeepWater;
            foreach (var obj in map.objects)
            {
                bool vertical = obj.Type == "bridge_vert";
                if (!vertical && obj.Type != "bridge_horz") continue;
                int length = 5 + (obj.extra_links < 100 ? obj.extra_links : 0);
                for (int along = 1; along < length - 1; along++)
                {
                    int x = obj.x + (vertical ? 0 : along), y = obj.y + (vertical ? along : 0);
                    int dx = vertical ? 1 : 0, dy = vertical ? 0 : 1;
                    bool leftWet = WetTile(x - dx, y - dy), rightWet = WetTile(x + 4 * dx, y + 4 * dy);
                    // Some native banks put a blocked tile between the channel and the outer rail.
                    // Extend the visible water through that tile only when both sides lead to water.
                    bool leftLip = connectBanks && !leftWet && map.ClassAt(x - dx, y - dy) == ZClass.Impassable &&
                        WetTile(x - 2 * dx, y - 2 * dy);
                    bool rightLip = connectBanks && !rightWet && map.ClassAt(x + 4 * dx, y + 4 * dy) == ZClass.Impassable &&
                        WetTile(x + 5 * dx, y + 5 * dy);
                    bool channel = (leftWet || leftLip) && (rightWet || rightLip);
                    if (!leftWet && !rightWet && !channel) continue;
                    for (int across = leftLip && channel ? -1 : 0; across <= (rightLip && channel ? 4 : 3); across++)
                    {
                        int cx = x + across * dx, cy = y + across * dy;
                        if (cx >= 0 && cy >= 0 && cx < map.width && cy < map.height) water[cy * map.width + cx] = true;
                    }
                }
            }
            return water;
        }

        Mesh NewMesh(string name, List<Vector3> vertices)
        {
            var mesh = new Mesh { name = name, indexFormat = vertices.Count > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            mesh.SetVertices(vertices);
            generated.Add(mesh);
            return mesh;
        }

        // Only the studio rebuilds the surface repeatedly during a session. The pixel
        // kernels read immutable terrain data. Texture uploads stay on the main thread.
        void PaintGroundRows(int height, System.Action<int> row)
        {
            if (!EditableDetails)
            {
                for (int y = 0; y < height; y++) row(y);
                return;
            }
            var options = new System.Threading.Tasks.ParallelOptions
            {
                MaxDegreeOfParallelism = System.Math.Clamp(System.Environment.ProcessorCount / 2, 1, 8)
            };
            System.Threading.Tasks.Parallel.For(0, height, options, row);
        }

#if UNITY_EDITOR
        internal System.Action<string, Color32[]> InspectPixels;
#endif
        Texture2D NewTexture(int w, int h, Color32[] pixels, bool linear, string name, bool editable = false)
        {
#if UNITY_EDITOR
            InspectPixels?.Invoke(name, pixels);
#endif
            var texture = new Texture2D(w, h, TextureFormat.RGBA32, !linear, linear)
            {
                name = name, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, anisoLevel = 8
            };
            texture.SetPixels32(pixels);
            texture.Apply(!linear, !editable);
            generated.Add(texture);
            return texture;
        }

        protected void OnDestroy() => Clear();

        void BuildV8Horizon(ZMapData map,OzTerrainV8.Profile profile,System.Func<float,float,float> height)
        {
            if (profile.models.Length == 0) return;
            var dry = profile.models.Where(model => model.name is "ridge" or "blueIce" or "massifA" or "massifB"
                or "igloo" or "drape" or "hut" or "temple" or "damaged" or "gate" or "idol" or "broken" or "arch"
                or "slab" or "hall" or "crane" or "crash" or "cargoA" or "cargoB" or "tanks").ToArray();
            var wet = profile.models.Where(model => model.name is "barge" or "swamp" or "floe" or "shelf").ToArray();
            var horizon = new GameObject("Frontier horizon").transform;
            horizon.SetParent(transform,false);
            for (int side=0;side<4;side++)
            {
                bool horizontal = side < 2;
                int length = 2 * (horizontal ? map.width : map.height);
                int depth = 2 * (horizontal ? map.height : map.width);
                bool far = side % 2 == 1;
                var random = new System.Random(length * depth + side);
                for (int along=Apron/2;along<=length-Apron/2;along+=Apron)
                {
                    int edge = far ? depth/2-1 : 0;
                    int index = horizontal ? edge*map.width+along/2 : along/2*map.width+edge;
                    if (Road(map,index)) continue;
                    float outside = far ? depth + Apron/2 : -Apron/2;
                    float x = horizontal ? along : outside;
                    float z = horizontal ? outside : along;
                    float y = height(x,z);
                    bool water = Wet(map,index) && y <= WaterLevel;
                    if (!water && y < WaterLevel) continue;
                    var candidates = water ? wet : dry;
                    if (candidates.Length == 0) continue;
                    var prop = candidates[random.Next(candidates.Length)];
                    var size = prop.bounds.size;
                    float scale = Mathf.Min(1,Apron*.5f / Mathf.Max(size.x,size.y,size.z));
                    var face = Quaternion.Euler(0,random.Next(360),0);
                    var piece = new GameObject(prop.name,typeof(MeshFilter),typeof(MeshRenderer));
                    piece.transform.SetParent(horizon,false);
                    var foot = new Vector3(x,water ? WaterLevel : y,-z);
                    piece.transform.SetLocalPositionAndRotation(foot+face*(prop.offset*scale),face*prop.rotation);
                    piece.transform.localScale = prop.factor*scale;
                    piece.GetComponent<MeshFilter>().sharedMesh = prop.mesh;
                    piece.GetComponent<MeshRenderer>().sharedMaterials = prop.materials;
                }
            }
        }

        public void Clear()
        {
            if (convertedSky && RenderSettings.skybox == convertedSky) RenderSettings.skybox = previousSky;
            convertedSky = previousSky = null;
            foreach (var asset in generated)
            {
                if (Application.isPlaying) Destroy(asset);
                else DestroyImmediate(asset);
            }
            generated.Clear();
        }
    }
}

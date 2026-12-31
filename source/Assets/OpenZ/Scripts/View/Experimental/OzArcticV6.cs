// OpenZ-VK (GPL-3.0).
using System;
using System.Collections.Generic;
using OpenZ.Sim;
using UnityEngine;

namespace OpenZ.Experimental
{
    internal static class OzArcticV6
    {
        static OzArcticV6Assets assets;
        static bool tried;

        public static OzArcticV6Assets For(ZMapData map)
        {
            if (!OzAiTerrainV5.ArcticV6 || !OzAiTerrainV5.Active || !OzAiTerrainV4.Active("arctic") ||
                map == null || !map.aiMap || map.planet != "arctic") return null;
            if (!tried)
            {
                tried = true;
                assets = Resources.Load<OzArcticV6Assets>(OzArcticV6Assets.Resource);
                if (!assets || !assets.Complete)
                {
                    Debug.LogError("[AI map Arctic V6] The OpenZ 1.6 winter art kit is incomplete.");
                    assets = null;
                }
            }
            return assets;
        }

        public static bool Reference(ZMapData map) =>
            map.file == "p02_bb_orig10.map" && map.width == 90 && map.height == 110;

        // The large and small pines and igloos replace the views at the same native object
        // anchors. Keep the existing binding, collider and destruction components on the parent.
        public static void Dress(ZGame game)
        {
            var map = game.World.Map;
            var kit = For(map);
            if (!kit) return;
            var terrain = UnityEngine.Object.FindFirstObjectByType<OzConversionTerrainV2>();
            if (terrain && terrain.IsPaletteV7) terrain.SnowLedges(game,kit);
            int pines = 0, igloos = 0;
            foreach (var obj in game.World.Objects)
            {
                if (obj.Kind != ZKind.MapItem || obj.Destroyed ||
                    !game.StaticViews.TryGetValue(obj.Id, out var view) || !view) continue;
                int variation = (obj.LocX * 31 + obj.LocY * 73) >> 4;
                var model = obj.Type switch
                {
                    "map_object2" => (variation & 1) == 0 ? kit.pineTall : kit.pineTallB,
                    "map_object3" => kit.pineSmall,
                    "hut" => kit.igloo,
                    _ => null
                };
                if (!model) continue;
                var oldRenderers = view.GetComponentsInChildren<Renderer>(true);
                var art = UnityEngine.Object.Instantiate(model, view.transform);
                art.name = obj.Type == "hut" ? "Igloo" : "Pine";
                art.transform.SetPositionAndRotation(
                    new Vector3(view.transform.position.x, game.GroundY(view.transform.position.x, view.transform.position.z),
                        view.transform.position.z),
                    Quaternion.Euler(0, obj.Type == "hut" ? 0 : variation % 360, 0));
                // The old imported props can have their own scale. The winter kit is in metres.
                Vector3 inherited = view.transform.lossyScale;
                art.transform.localScale = new Vector3(1 / inherited.x, 1 / inherited.y, 1 / inherited.z);
                var material = model == kit.pineTall ? kit.tallMaterial : model == kit.pineTallB ? kit.tallBMaterial :
                    model == kit.pineSmall ? kit.smallMaterial : kit.iglooMaterial;
                foreach (var renderer in art.GetComponentsInChildren<Renderer>(true)) renderer.sharedMaterial = material;
                foreach (var collider in art.GetComponentsInChildren<Collider>(true)) collider.enabled = false;
                foreach (var renderer in oldRenderers) renderer.enabled = false;
                if (obj.Type == "hut") igloos++;
                else pines++;
            }
            Debug.Log($"[AI map Arctic V6] {game.level}: {pines} native pines, {igloos} igloos");
        }

        // The Wall places unbound trees and boulders on the exterior slopes. Extend this
        // to each dry edge as broken stands, keeping the lake outlets and corners clear.
        public static void BuildRim(ZMapData map, OzArcticV6Assets kit, Transform parent, Func<float, float, float> height)
        {
            var rim = new GameObject("Arctic V6 exterior slopes").transform;
            rim.SetParent(parent, false);
            int count = 0;
            for (int side = 0; side < 4; side++)
            {
                bool acrossX = side < 2;
                int length = (acrossX ? map.width : map.height) * 2;
                int depth = (acrossX ? map.height : map.width) * 2;
                bool far = side % 2 == 1;
                for (int along = 4; along < length - 4; along += 3)
                {
                    int edge = far ? depth / 2 - 1 : 0;
                    int cell = along / 2;
                    ZClass role = acrossX ? map.ClassAt(cell, edge) : map.ClassAt(edge, cell);
                    if (role is ZClass.Water or ZClass.DeepWater or ZClass.Road) continue;
                    float stands = Mathf.PerlinNoise(along * .052f + 12, side * 3.27f + 1);
                    for (int band = 0; band < 3; band++)
                    {
                        float h = Mathf.PerlinNoise(along * .38f + band * 7.3f, side * 1.94f + 22);
                        bool boulder = band == 0 && (role == ZClass.Impassable || stands > .56f) && h > .43f;
                        if (!boulder && stands + h * .28f <= .61f) continue;
                        float run = along + (h - .5f) * 2.7f;
                        float offset = 4.5f + band * 6.1f + h * 2.6f;
                        float outside = far ? depth + offset : -offset;
                        float x = acrossX ? run : outside, z = acrossX ? outside : run;
                        bool tall = h > .51f;
                        var mesh = boulder ? kit.rimBoulder : tall ? kit.rimTall : kit.rimSmall;
                        var material = boulder ? kit.boulderMaterial : tall ? kit.tallMaterial : kit.smallMaterial;
                        var instance = new GameObject(mesh.name, typeof(MeshFilter), typeof(MeshRenderer));
                        instance.transform.SetParent(rim, false);
                        instance.transform.SetLocalPositionAndRotation(new Vector3(x, height(x, z) - .12f, -z),
                            Quaternion.Euler(0, 770 * h, 0));
                        instance.transform.localScale = Vector3.one * (.68f + h * .55f);
                        instance.GetComponent<MeshFilter>().sharedMesh = mesh;
                        instance.GetComponent<MeshRenderer>().sharedMaterial = material;
                        count++;
                    }
                }
            }
            Debug.Log($"[AI map Arctic V6] {count} exterior trees and boulders");
        }

        public sealed class Ice
        {
            readonly ZMapData map;
            readonly byte[] thickness;
            readonly byte[] cracks;
            readonly Vector4 rect;
            public bool Authored { get; }
            public int FrozenCount { get; }

            public Ice(ZMapData map, bool[] bridgeWater)
            {
                this.map = map;
                var reference = Reference(map) ? Resources.Load<TextAsset>(OzL10Life.IceMaskRes) : null;
                byte[] original = reference ? reference.bytes : null;
                int area = map.width * map.height;
                Authored = original?.Length == area + 4 &&
                    (original[0] | original[1] << 8) == map.width && (original[2] | original[3] << 8) == map.height;
                rect = new Vector4(0, -map.height * 2, .5f / map.width, .5f / map.height);
                bool painted=map.PaintedIce;
                thickness = new byte[area];
                cracks = new byte[area];
                for (int row = 0; row < map.height; row++)
                for (int col = 0; col < map.width; col++)
                {
                    int i = row * map.width + col;
                    if (!Wet(col, row) || bridgeWater[i]) continue;
                    if(painted)thickness[i]=map.tiles[i]==ZMapData.FreshIce?(byte)255:(byte)0;
                    else if (Authored) thickness[i] = original[i + 4];
                    else
                    {
                        // The reference puts ice in patches within the water class. Use native
                        // ice artwork and sheltered margins as evidence, leaving deep centres open.
                        int dry = 0, nativeIce = 0, crossing = 0;
                        for (int dy = -2; dy <= 2; dy++)
                        for (int dx = -2; dx <= 2; dx++)
                        {
                            int x = col + dx, y = row + dy;
                            if (x < 0 || y < 0 || x >= map.width || y >= map.height) continue;
                            int sample = y * map.width + x;
                            if (!Wet(x, y)) dry++;
                            if (OzAiTerrainV5.ArcticIceAt(map, sample)) nativeIce++;
                            if (bridgeWater[sample]) crossing++;
                        }
                        if (crossing != 0) continue;
                        float cold = Mathf.PerlinNoise(col * .095f + 32, row * .095f + 19);
                        float coverage = Mathf.Max(nativeIce * .18f,
                            map.ClassAt(col, row) == ZClass.Water ? (dry - 5) * .065f + (cold - .57f) * 2.8f : 0);
                        thickness[i] = (byte)Mathf.RoundToInt(255 * Mathf.Clamp01(coverage));
                        float stress = Mathf.PerlinNoise(col * .11f + 63, row * .11f + 7);
                        cracks[i] = (byte)Mathf.RoundToInt(255 * Mathf.InverseLerp(.48f, .74f, stress));
                    }
                    if (thickness[i] >= 77) FrozenCount++;
                }
            }

            public float At(int col, int row) => col >= 0 && row >= 0 && col < map.width && row < map.height
                ? thickness[row * map.width + col] / 255f : 0;

            bool Wet(int col, int row) => map.ClassAt(col, row) is ZClass.Water or ZClass.DeepWater;

            public void Bind(Material water, List<UnityEngine.Object> generated, float[] shore = null)
            {
                if (Authored) return; // The material references the official full-resolution mask.
                int width = map.width * 4, height = map.height * 4;
                var pixels = new Color32[width * height];
                for (int row = 0; row < height; row++)
                for (int col = 0; col < width; col++)
                {
                    float x = (col + .5f) * .25f - .5f, y = (row + .5f) * .25f - .5f;
                    float edge = (Mathf.PerlinNoise(x * .81f + 6, y * .81f + 2) - .5f) * .34f;
                    byte r = Sample(thickness, x + edge, y - edge);
                    byte g = Sample(cracks, x, y);
                    // RGB carries the original ice data. V7 packs distance to shore in
                    // the spare alpha channel with a half metre of overlap on land.
                    byte a = shore == null ? (byte)255 :
                        (byte)Mathf.RoundToInt((shore[row * width + col] + .5f) * (255f / 4.5f));
                    pixels[(height - 1 - row) * width + col] = new Color32(r, g, (byte)(r / 3), a);
                }
                var mask = new Texture2D(width, height, TextureFormat.RGBA32, true, true)
                    { name = "Arctic V6 lake cover", wrapMode = TextureWrapMode.Clamp, anisoLevel = 4 };
                mask.SetPixels32(pixels);
                mask.Apply(true, true);
                generated.Add(mask);
                water.SetTexture("_L10IceMask", mask);
                water.SetVector("_OzAiIceRect", rect);
            }

            byte Sample(byte[] values, float x, float y)
            {
                int left = Mathf.FloorToInt(x), top = Mathf.FloorToInt(y);
                float a = Mathf.Lerp(Read(left, top), Read(left + 1, top), x - left);
                float b = Mathf.Lerp(Read(left, top + 1), Read(left + 1, top + 1), x - left);
                return (byte)Mathf.RoundToInt(Mathf.Lerp(a, b, y - top));

                byte Read(int col, int row) => col >= 0 && row >= 0 && col < map.width && row < map.height
                    ? values[row * map.width + col] : (byte)0;
            }
        }
    }
}

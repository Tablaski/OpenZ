// OpenZ-VK (GPL-3.0).
using System;
using System.Collections.Generic;
using OpenZ.Sim;
using OpenZ.Experimental;
using UnityEngine;

namespace OpenZ
{
    internal static class OzPortfolioMinimap
    {
        internal enum Marker { Fort, Flag, Factory, Radar, Repair, Vehicle, Cannon, Squad, Grenades, Bridge, Rock }

        internal const int Borders = 1 << 11;
        internal const int AllLayers = (Borders << 1) - 1;
        internal static bool Visible(int layers, Marker kind) => (layers & (1 << (int)kind)) != 0;

        // Normalized silhouettes keep thin features proportional at every zoom level.
        static bool Symbol(Marker kind, float x, float y)
        {
            float u = Math.Abs(x), v = Math.Abs(y);
            return kind switch
            {
                Marker.Fort => u < .94f && y > -.81f && y < .78f &&
                    (y > -.38f || u < .19f || u > .56f) && (u > .23f || y < .17f),
                Marker.Flag => x > -.67f && x < -.47f && v < .92f ||
                    x >= -.47f && x < .88f && y > -.88f + (x + .47f) * .32f && y < .19f - (x + .47f) * .27f,
                Marker.Factory => u < .94f && y < .75f && (y > -.5f + ((x + 1) % .65f) * .72f ||
                    x > .54f && y > -.91f) && !(y > .21f && y < .48f && (u < .13f || u > .44f && u < .7f)),
                Marker.Radar => u < .95f && y > -.44f && x*x + (y + .61f)*(y + .61f) < .93f ||
                    u < .13f && v < .83f || u < .59f && y > .58f && y < .84f,
                Marker.Repair => u < .86f && v < .86f && Math.Min(u, v) < .28f,
                Marker.Vehicle => u < .75f && v < .79f && v > .49f || x*x + y*y < .14f || x > 0 && x < .99f && v < .13f,
                Marker.Cannon => x*x + (y - .26f)*(y - .26f) < .35f || x > 0 && x < .9f && Math.Abs(y + x) < .21f ||
                    y > .53f && y < .82f && u < .85f,
                Marker.Squad => x*x + (y + .48f)*(y + .48f) < .16f || y > .04f && y < .8f && x*x + (y - .8f)*(y - .8f) < .69f,
                Marker.Grenades => x*x + (y - .22f)*(y - .22f) < .43f || y < -.26f && y > -.82f && x > -.26f && x < .49f,
                Marker.Bridge => u < .94f && v < .77f && (v > .46f || u < .12f || u > .57f && u < .8f),
                _ => u + v * .55f < 1 && y > -.78f + x * .24f && y < .63f
            };
        }

        static readonly Color32 Ink = new Color32(21, 22, 24, 255);
        static readonly Color32 Paper = new Color32(246, 220, 167, 255);
        static readonly Color32 Blue = new Color32(105, 184, 244, 255);
        static readonly Color32 Red = new Color32(246, 126, 104, 255);
        static readonly Dictionary<string, Color32[]> Palettes = new()
        {
            ["desert"] = new Color32[] { new(156,119,76,255), new(115,114,106,255), new(65,150,144,255), new(178,132,88,255), new(43,106,117,255) },
            ["volcanic"] = new Color32[] { new(101,86,76,255), new(133,117,106,255), new(66,126,126,255), new(119,109,108,255), new(51,99,104,255) },
            ["arctic"] = new Color32[] { new(213,228,228,255), new(147,175,186,255), new(61,131,175,255), new(148,185,194,255), new(31,77,122,255) },
            ["jungle"] = new Color32[] { new(95,117,63,255), new(120,116,100,255), new(100,96,55,255), new(130,100,68,255), new(71,75,47,255) },
            ["city"] = new Color32[] { new(87,92,91,255), new(119,119,110,255), new(104,113,69,255), new(157,157,145,255), new(68,86,58,255) }
        };

        internal readonly struct Site
        {
            internal readonly ZMapData.Obj Item;
            internal readonly Marker Kind;
            internal readonly float X, Y, Size;
            internal Site(ZMapData.Obj item, Marker kind, float x, float y, float size)
            { Item = item; Kind = kind; X = x; Y = y; Size = size; }
        }

        internal static IEnumerable<Site> Sites(ZMapData grid)
        {
            foreach (var obj in grid.objects)
            {
                if (obj.ot == 2)
                {
                    var (w, h) = ZWorld.BuildingSize(obj.Type, obj.extra_links);
                    Marker kind = obj.oid switch { 0 or 1 => Marker.Fort, 2 => Marker.Radar, 3 => Marker.Repair, 6 or 7 => Marker.Bridge, _ => Marker.Factory };
                    yield return new Site(obj, kind, obj.x + w * .5f, obj.y + h * .5f, kind == Marker.Fort ? 7 : 3.8f);
                }
                else if (obj.ot == 3 || obj.ot == 4 || obj.ot == 5)
                    yield return new Site(obj, obj.ot == 3 ? Marker.Cannon : obj.ot == 4 ? Marker.Vehicle : Marker.Squad,
                        obj.x + (obj.ot == 5 ? .5f : 1), obj.y + (obj.ot == 5 ? .5f : 1), 2.8f);
                else if (obj.kind == "map_item:flag")
                    yield return new Site(obj, Marker.Flag, obj.x + .5f, obj.y + .5f, 3);
                else if (obj.kind == "map_item:rock")
                    yield return new Site(obj, Marker.Rock, obj.x + .5f, obj.y + 2.5f, 1);
                else if (obj.kind == "map_item:grenades" || obj.kind == "map_item:rockets")
                    yield return new Site(obj, Marker.Grenades, obj.x + .5f, obj.y + .5f, 2.2f);
            }
        }

        internal static Color32 Tint(Marker kind, string owner = "neutral")
        {
            if (owner == "blue") return Blue;
            if (owner == "red") return Red;
            return kind switch
            {
                Marker.Radar => new Color32(204, 172, 249, 255),
                Marker.Factory => new Color32(159, 211, 176, 255),
                Marker.Repair => new Color32(244, 189, 142, 255),
                Marker.Cannon => new Color32(245, 168, 94, 255),
                Marker.Bridge => new Color32(191, 157, 114, 255),
                Marker.Rock => new Color32(173, 151, 129, 255),
                _ => Paper
            };
        }

        internal static Texture2D Legend(Marker kind)
        {
            var image = new Raster(96, 96);
            image.Glyph(kind, 48, 48, 82, Tint(kind), transparent: true);
            return image.Texture("Portfolio legend " + kind);
        }

        // Keep only the open inspector's terrain. Filtering redraws the overlays from this clean copy.
        internal sealed class TerrainCache
        {
            internal ZMapData Grid;
            internal bool Tinted;
            internal Color32[] Pixels;
        }

        internal static Texture2D Build(ZMapData map, int target, int layers = AllLayers, TerrainCache cache = null)
        {
            int scale = Math.Max(2, target / Math.Max(map.width, map.height));
            var raster = new Raster(map.width * scale, map.height * scale);
            var palette = Palettes[map.planet];
            var zones = TerritoryIndices(map);
            var ownership = new Color32?[map.zones.Count];
            var sites = new List<Site>(Sites(map));
            if (layers != AllLayers) sites.RemoveAll(site => !Visible(layers, site.Kind));
            bool arctic = map.planet == "arctic" && map.tiles?.Length == map.classes.Length;
            foreach (var site in sites)
                if (site.Kind == Marker.Fort)
                    ownership[zones[(int)site.Y * map.width + (int)site.X]] = Tint(site.Kind, site.Item.owner);

            bool tinted = Visible(layers, Marker.Fort);
            if (cache != null && cache.Grid == map && cache.Tinted == tinted && cache.Pixels?.Length == raster.Pixels.Length)
                Array.Copy(cache.Pixels, raster.Pixels, raster.Pixels.Length);
            else
            {
                DrawTerrain(raster, map, scale, palette, zones, ownership, arctic);
                if (cache != null)
                {
                    cache.Grid = map;
                    cache.Tinted = tinted;
                    cache.Pixels = (Color32[])raster.Pixels.Clone();
                }
            }

            foreach (var site in sites)
                if (site.Kind == Marker.Rock)
                {
                    var stone = Shift(palette[3], (Noise(site.Item.x, site.Item.y) - 128) / 9);
                    // Keep a dark edge on small previews so walls remain visible on sand.
                    if (scale < 7)
                    {
                        int x = site.Item.x * scale, y = (site.Item.y + 2) * scale;
                        raster.Box(x, y, scale, scale, Ink);
                        raster.Box(x, y, scale - 1, scale - 1, stone);
                    }
                    else raster.Glyph(site.Kind, (int)(site.X * scale), (int)(site.Y * scale), scale, stone);
                }
            if ((layers & Borders) != 0) DrawBorders(raster, map, zones, scale);
            foreach (var site in sites)
            {
                if (site.Kind == Marker.Bridge)
                {
                    DrawBridge(raster, site.Item, scale, palette[2]);
                    continue;
                }
                if (site.Kind == Marker.Rock) continue;
                var color = Tint(site.Kind, site.Item.owner);
                int cx = (int)(site.X * scale), cy = (int)(site.Y * scale);
                if (site.Kind == Marker.Fort)
                {
                    var (fw, fh) = ZWorld.BuildingSize(site.Item.Type, 0);
                    raster.Fort(site.Item.x * scale, site.Item.y * scale, fw * scale, fh * scale, color);
                }
                raster.Glyph(site.Kind, cx, cy, Math.Max(7, (int)(site.Size * scale)), color);
            }
            return raster.Texture("Portfolio minimap " + map.file);
        }

        internal static Texture2D BorderOverlay(ZMapData map, int target = 1536)
        {
            int scale = Math.Max(2, target / Math.Max(map.width, map.height));
            var raster = new Raster(map.width * scale, map.height * scale);
            DrawBorders(raster, map, TerritoryIndices(map), scale);
            return raster.Texture("Portfolio territory borders");
        }

        static void DrawBorders(Raster raster, ZMapData map, int[] zones, int scale)
        {
            Color32 color = map.planet == "arctic" ? new Color32(255, 222, 0, 255) : new Color32(255, 255, 255, 255);
            for (int y = 0; y < map.height; y++)
            for (int x = 0; x < map.width; x++)
            {
                int i = x + y * map.width;
                if (x != 0 && zones[i - 1] != zones[i]) Boundary(raster, x, y, scale, false, color);
                if (y != 0 && zones[i - map.width] != zones[i]) Boundary(raster, x, y, scale, true, color);
            }
        }

        static void DrawTerrain(Raster raster, ZMapData map, int scale, Color32[] palette, int[] zones, Color32?[] ownership, bool arctic)
        {
#if UNITY_5_3_OR_NEWER
            var relief = OzTerrainV8.For(map.planet)?.Relief();
#endif
            for (int y = 0; y < map.height; y++)
            for (int x = 0; x < map.width; x++)
            {
                int index = x + y * map.width, type = map.classes[index], lava = map.LavaKind(x, y);
                bool ice = arctic && map.tiles[index] is OzPortfolioMap.GeneratedIceTile or ZMapData.FreshIce;
                Color32 color = lava == 2 ? new Color32(241, 130, 41, 255) : lava == 1 ? new Color32(173, 66, 34, 255) :
                    ice ? new Color32(129, 199, 215, 255) : palette[type];
                if (map.planet=="jungle" && map.tiles?.Length==map.classes.Length && map.tiles[index]==OzPortfolioMap.JungleForest)
                    color=new Color32(37,98,57,255);
                if (ownership[zones[index]] is Color32 side) color = Color32.Lerp(color, side, .18f);
                int grain = (Noise(x, y) - 127) / 42;
                float nw = Relief(x, y), ne = Relief(x + 1, y), sw = Relief(x, y + 1), se = Relief(x + 1, y + 1);
                bool west = x > 0 && map.classes[index - 1] != type;
                bool east = x + 1 < map.width && map.classes[index + 1] != type;
                bool north = y > 0 && map.classes[index - map.width] != type;
                bool south = y + 1 < map.height && map.classes[index + map.width] != type;
                int edge = Math.Max(1, scale / 5);
                int px = x * scale, py = y * scale;
                bool fluid = type == (int)ZClass.Water || lava != 0;
                bool coast = (fluid || type == (int)ZClass.Ground) && (west || east || north || south);
                for (int dy = 0; dy < scale; dy++)
                {
                    float v = (dy + .5f) / scale;
                    float left = nw + (sw - nw) * v, right = ne + (se - ne) * v;
                    for (int dx = 0; dx < scale; dx++)
                    {
                        float u = (dx + .5f) / scale;
                        int detail = grain + (int)(left + (right - left) * u) + (Noise(px + dx, py + dy) - 127) / 32;
#if UNITY_5_3_OR_NEWER
                        detail += OzTerrainV8.Profile.Shade(relief,px+dx,py+dy,scale);
#endif
                        // Round shore corners within half a tile. Keep roads and bridge approaches exact.
                        if (coast)
                        {
                            int ix = index + (u < .5f ? (west ? -1 : 0) : (east ? 1 : 0));
                            int iy = index + (v < .5f ? (north ? -map.width : 0) : (south ? map.width : 0));
                            if (ix != index && iy != index && map.classes[ix] == map.classes[iy] &&
                                map.classes[ix + iy - index] == map.classes[ix] &&
                                (fluid ? map.classes[ix] == (int)ZClass.Ground : map.classes[ix] == (int)ZClass.Water))
                            {
                                float radius = (1 - Math.Abs(u - .5f)) * (1 - Math.Abs(v - .5f));
                                float coverage = Math.Clamp((radius - .5f) * scale + .5f, 0f, 1f);
                                var shore = Color32.Lerp(palette[map.classes[ix]], color, coverage);
                                raster.Dot(px + dx, py + dy, Shift(shore, detail + (Math.Abs(radius - .5f) < .14f ? 21 : 0)));
                                continue;
                            }
                        }
                        bool lit = west && dx < edge || north && dy < edge;
                        bool shaded = east && dx >= scale - edge || south && dy >= scale - edge;
                        if (fluid)
                            detail += lit || shaded ? 22 : (py + dy + (px + dx) / 26) % 7 == 0 ? 8 : 0;
                        else if (type != (int)ZClass.Ground)
                            detail += lit ? 19 : shaded ? -24 : type == (int)ZClass.Impassable && dy % Math.Max(3, scale / 2) == 1 ? -11 : 0;
                        else if (map.planet == "city" && (dx == 0 || dy == 0)) detail -= 8;
                        raster.Dot(px + dx, py + dy, Shift(color, detail));
                    }
                }
                if (type == (int)ZClass.Ground && scale >= 6 && Noise(x * 3, y * 7) > 246)
                    Detail(raster, map.planet, px, py, scale, color);
            }
        }

        internal static int[] TerritoryIndices(ZMapData map)
        {
            var zones = new int[map.width * map.height];
            for (int i = 0; i < map.zones.Count; i++)
            {
                var zone = map.zones[i];
                for (int y = zone.y; y < zone.y + zone.h; y++)
                    Array.Fill(zones, i, y * map.width + zone.x, zone.w);
            }
            return zones;
        }

        static float Relief(int x, int y)
        {
            int a = x / 5, b = y / 5;
            float u = x % 5 * .2f, v = y % 5 * .2f;
            float north = Noise(a, b) * (1 - u) + Noise(a + 1, b) * u;
            float south = Noise(a, b + 1) * (1 - u) + Noise(a + 1, b + 1) * u;
            return (north * (1 - v) + south * v - 127) * .12f;
        }

        static int Noise(int x, int y)
        {
            unchecked
            {
                uint number = (uint)x * 374761393u + (uint)y * 668265263u + 163345u;
                number = (number ^ number >> 13) * 1274126177u;
                return (int)((number ^ number >> 16) & 255);
            }
        }

        static Color32 Shift(Color32 color, int amount) => new Color32(
            (byte)Math.Clamp(color.r + amount, 0, 255), (byte)Math.Clamp(color.g + amount, 0, 255),
            (byte)Math.Clamp(color.b + amount, 0, 255), 255);

        static void Detail(Raster raster, string planet, int x, int y, int scale, Color32 ground)
        {
            int n = Math.Max(1, scale / 8), cx = x + scale / 2, cy = y + scale / 2;
            if (planet == "jungle" || planet == "desert")
            {
                raster.Box(cx - 2 * n, cy, 5 * n, 2 * n, Shift(ground, -24));
                raster.Box(cx - n, cy - 3 * n, 3 * n, 4 * n, new Color32(57, 78, 40, 255));
                raster.Box(cx - 2 * n, cy - n, 4 * n, n, new Color32(125, 139, 73, 255));
            }
            else raster.Box(cx - n, cy + n, 3 * n, n, Shift(ground, -29));
        }

        static void Boundary(Raster raster, int x, int y, int scale, bool horizontal, Color32 color)
        {
            int radius = Math.Max(1, (int)Math.Round(scale / 8f));
            int thickness = radius + Math.Max(1, radius / 2);
            for (int i = 0; i < scale; i++)
            {
                if (((horizontal ? x : y) * scale + i) % (2 * scale) >= scale) continue;
                int px = x * scale + (horizontal ? i : 0), py = y * scale + (horizontal ? 0 : i);
                raster.Box(px - (horizontal ? 0 : thickness), py - (horizontal ? thickness : 0), horizontal ? 1 : 2 * thickness + 1, horizontal ? 2 * thickness + 1 : 1, Ink);
                raster.Box(px - (horizontal ? 0 : radius), py - (horizontal ? radius : 0),
                    horizontal ? 1 : radius * 2 + 1, horizontal ? radius * 2 + 1 : 1, color);
            }
        }

        static void DrawBridge(Raster raster, ZMapData.Obj bridge, int scale, Color32 water)
        {
            bool vertical = bridge.oid == 6;
            int width = 2 * scale, length = 5 + bridge.extra_links;
            var deck = Tint(Marker.Bridge);
            bool destroyed = bridge.health_percent == 0;
            int gap = Math.Max(1, length / 4);
            for (int i = 0; i < length; i++)
            {
                int x = (bridge.x + (vertical ? 1 : i)) * scale, y = (bridge.y + (vertical ? i : 1)) * scale;
                if (destroyed && i >= gap && i < length - gap)
                {
                    raster.Box(x, y, vertical ? width : scale, vertical ? scale : width, water);
                    continue;
                }
                var paint = destroyed ? new Color32(222, 129, 81, 255) : i % 2 == 0 ? deck : Shift(deck, -18);
                raster.Box(x, y, vertical ? width : scale, vertical ? scale : width, Ink);
                int rail = Math.Max(1, scale / 7);
                raster.Box(x + (vertical ? rail : 0), y + (vertical ? 0 : rail), vertical ? width - 2 * rail : scale - 1,
                    vertical ? scale - 1 : width - 2 * rail, paint);
            }
        }

        sealed class Raster
        {
            readonly int width, height;
            readonly Color32[] pixels;
            internal Color32[] Pixels => pixels;
            internal Raster(int width, int height)
            { this.width = width; this.height = height; pixels = new Color32[width * height]; }
            internal void Dot(int x, int y, Color32 color)
            {
                if ((uint)x < width && (uint)y < height) pixels[x + (height - 1 - y) * width] = color;
            }
            internal void Box(int x, int y, int w, int h, Color32 color)
            {
                int left = Math.Max(0, x), right = Math.Min(width, x + w);
                if (left >= right) return;
                for (int row = Math.Max(0, y); row < Math.Min(height, y + h); row++)
                    Array.Fill(pixels, color, (height - 1 - row) * width + left, right - left);
            }
            internal void Fort(int x, int y, int w, int h, Color32 team)
            {
                int bevel = Math.Max(1, Math.Min(w, h) / 6);
                int trim = Math.Max(1, bevel / 5);
                for (int row = 0; row < h; row++)
                {
                    int end = Math.Min(row, h - row - 1);
                    int inset = Math.Max(0, bevel - end);
                    Box(x + inset, y + row, w - 2 * inset, 1, Ink);
                    if (end < trim) continue;
                    int rim = inset + trim;
                    Box(x + rim, y + row, w - 2 * rim, 1, team);
                    if (end < 2 * trim) continue;
                    int inner = rim + trim;
                    var face = Color32.Lerp(Ink, team, .36f - row * .22f / h);
                    Box(x + inner, y + row, w - 2 * inner, 1, face);
                }
            }

            internal void Glyph(Marker kind, int cx, int cy, int size, Color32 color, bool transparent = false)
            {
                int left = cx - size / 2, top = cy - size / 2;
                float step = 2f / size;
                for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    int px = left + x, py = top + y;
                    if ((uint)px >= width || (uint)py >= height) continue;
                    int hits = 0, rim = 0;
                    for (int j = 0; j < 2; j++)
                    for (int i = 0; i < 2; i++)
                    {
                        float a = (x + .25f + .5f * i) * step - 1, b = (y + .25f + .5f * j) * step - 1;
                        if (Symbol(kind, a * 1.18f, b * 1.18f)) hits++;
                        else if (Symbol(kind, a, b) || Symbol(kind, a * 1.18f, b * 1.18f - .17f)) rim++;
                    }
                    if (hits + rim == 0) continue;
                    var paint = Color32.Lerp(Ink, color, (float)hits / (hits + rim));
                    if (transparent) paint.a = (byte)(255 * (hits + rim) / 4);
                    else if (hits + rim < 4)
                        paint = Color32.Lerp(pixels[px + (height - 1 - py) * width], paint, (hits + rim) * .25f);
                    Dot(px, py, paint);
                }
            }
            internal Texture2D Texture(string name)
            {
                var texture = new Texture2D(width, height, TextureFormat.RGBA32, true)
                    { filterMode = FilterMode.Trilinear, wrapMode = TextureWrapMode.Clamp, name = name };
                texture.SetPixels32(pixels);
                texture.Apply(true, true);
                return texture;
            }
        }
    }
}

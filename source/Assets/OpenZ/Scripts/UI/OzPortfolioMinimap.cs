// OpenZ-VK (GPL-3.0).
using System;
using System.Collections.Generic;
using OpenZ.Sim;
using UnityEngine;

namespace OpenZ
{
    internal static class OzPortfolioMinimap
    {
        internal enum Marker { Fort, Flag, Factory, Radar, Repair, Vehicle, Cannon, Squad, Grenades, Bridge, Rock }

        static readonly string[][] Glyphs =
        {
            new[] { "#.#.#.#", "#######", "#######", ".#####.", ".##.##.", ".##.##.", "#######" },
            new[] { "######.", "##.####", "#####..", "##.....", "##.....", "##.....", "####..." },
            new[] { ".....##", ".#...##", "##.#.##", "#######", "##.#.##", "##.#.##", "#######" },
            new[] { "#.....#", "##...##", ".#####.", "..###..", "...#...", "...#...", ".#####." },
            new[] { ".#####.", "###.###", "###.###", "#.....#", "###.###", "###.###", ".#####." },
            new[] { "..###..", "..#####", "..###..", "#######", "#######", ".#.#.#.", ".#####." },
            new[] { ".....##", "....##.", "...##..", "..##...", ".#####.", "##.#.##", "#######" },
            new[] { "..###..", "..###..", ".#####.", "...#...", "..###..", "..#.#..", ".##.##." },
            new[] { "..###..", ".#####.", ".##.##.", "##...##", "###.###", ".#####.", "..###.." },
            new[] { "##...##", "#######", "##...##", "#######", "##...##", "#######", "##...##" },
            new[] { "..###..", ".#####.", "######.", "#######", ".######", ".#####.", "..###.." }
        };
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
            var image = new Raster(32, 32);
            image.Glyph(kind, 16, 16, 25, Tint(kind), transparent: true);
            return image.Texture("Portfolio legend " + kind);
        }

        internal static Texture2D Build(ZMapData map, int target)
        {
            int scale = Math.Max(2, target / Math.Max(map.width, map.height));
            var raster = new Raster(map.width * scale, map.height * scale);
            var palette = Palettes[map.planet];
            var zones = TerritoryIndices(map);
            var ownership = new Color32?[map.zones.Count];
            var sites = new List<Site>(Sites(map));
            bool arctic = map.planet == "arctic" && map.tiles?.Length == map.classes.Length;
            foreach (var site in sites)
                if (site.Kind == Marker.Fort)
                    ownership[zones[(int)site.Y * map.width + (int)site.X]] = Tint(site.Kind, site.Item.owner);

            for (int y = 0; y < map.height; y++)
            for (int x = 0; x < map.width; x++)
            {
                int index = x + y * map.width, type = map.classes[index], lava = map.LavaKind(x, y);
                bool ice = arctic && map.tiles[index] == OzPortfolioMap.GeneratedIceTile;
                Color32 color = lava == 2 ? new Color32(241, 130, 41, 255) : lava == 1 ? new Color32(173, 66, 34, 255) :
                    ice ? new Color32(129, 199, 215, 255) : palette[type];
                if (ownership[zones[index]] is Color32 side) color = Color32.Lerp(color, side, .18f);
                int grain = (Noise(x / 4, y / 4) + Noise(x, y) - 255) / 18;
                bool west = x > 0 && map.classes[index - 1] != type;
                bool east = x + 1 < map.width && map.classes[index + 1] != type;
                bool north = y > 0 && map.classes[index - map.width] != type;
                bool south = y + 1 < map.height && map.classes[index + map.width] != type;
                int edge = Math.Max(1, scale / 5);
                int px = x * scale, py = y * scale;
                for (int dy = 0; dy < scale; dy++)
                for (int dx = 0; dx < scale; dx++)
                {
                    int detail = grain + (Noise(px + dx, py + dy) - 127) / 32;
                    bool lit = west && dx < edge || north && dy < edge;
                    bool shaded = east && dx >= scale - edge || south && dy >= scale - edge;
                    if (type == (int)ZClass.Water || lava != 0)
                        detail += lit || shaded ? 22 : (py + dy + (px + dx) / 26) % 7 == 0 ? 8 : 0;
                    else if (type != (int)ZClass.Ground)
                        detail += lit ? 19 : shaded ? -24 : type == (int)ZClass.Impassable && dy % Math.Max(3, scale / 2) == 1 ? -11 : 0;
                    else if (map.planet == "city" && (dx == 0 || dy == 0)) detail -= 8;
                    raster.Dot(px + dx, py + dy, Shift(color, detail));
                }
                if (type == (int)ZClass.Ground && scale >= 6 && Noise(x * 3, y * 7) > 246)
                    Detail(raster, map.planet, px, py, scale, color);
            }

            foreach (var site in sites)
                if (site.Kind == Marker.Rock)
                {
                    var stone = Shift(palette[3], (Noise(site.Item.x, site.Item.y) - 128) / 9);
                    // Small previews have too few pixels for the seven-pixel
                    // glyph. Keep a dark edge so walls remain visible on sand.
                    if (scale < 7)
                    {
                        int x = site.Item.x * scale, y = (site.Item.y + 2) * scale;
                        raster.Box(x, y, scale, scale, Ink);
                        raster.Box(x, y, scale - 1, scale - 1, stone);
                    }
                    else raster.Glyph(site.Kind, (int)(site.X * scale), (int)(site.Y * scale), scale, stone);
                }
            for (int y = 0; y < map.height; y++)
            for (int x = 0; x < map.width; x++)
            {
                int i = x + y * map.width;
                if (x != 0 && zones[i - 1] != zones[i]) Boundary(raster, x, y, scale, false, ownership[zones[i]] ?? ownership[zones[i - 1]] ?? Paper);
                if (y != 0 && zones[i - map.width] != zones[i]) Boundary(raster, x, y, scale, true, ownership[zones[i]] ?? ownership[zones[i - map.width]] ?? Paper);
            }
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
                    raster.Box(site.Item.x * scale, site.Item.y * scale, fw * scale, fh * scale, Shift(color, -102));
                    raster.Box(site.Item.x * scale + 2, site.Item.y * scale + 2, fw * scale - 4, fh * scale - 4, Shift(color, -46));
                }
                raster.Glyph(site.Kind, cx, cy, Math.Max(7, (int)(site.Size * scale)), color);
            }
            return raster.Texture("Portfolio minimap " + map.file);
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
            int thickness = Math.Max(1, scale / 7);
            for (int i = 0; i < scale; i++)
            {
                if (((horizontal ? x : y) * scale + i) % (2 * scale) >= scale) continue;
                int px = x * scale + (horizontal ? i : 0), py = y * scale + (horizontal ? 0 : i);
                raster.Box(px - (horizontal ? 0 : thickness), py - (horizontal ? thickness : 0), horizontal ? 1 : 2 * thickness + 1, horizontal ? 2 * thickness + 1 : 1, Ink);
                raster.Dot(px, py, color);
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
            internal void Glyph(Marker kind, int cx, int cy, int size, Color32 color, bool transparent = false)
            {
                var glyph = Glyphs[(int)kind];
                int edge = Math.Max(1, size / 18), left = cx - size / 2, top = cy - size / 2;
                if (!transparent && size < 7) { Box(left, top, size, size, color); return; }
                for (int pass = 0; pass < 2; pass++)
                for (int row = 0; row < glyph.Length; row++)
                for (int col = 0; col < glyph[row].Length; col++)
                {
                    if (glyph[row][col] != '#') continue;
                    int d = pass == 0 ? edge : 0;
                    int x = col * size / 7, y = row * size / 7;
                    Box(left + x - d, top + y - d, (col + 1) * size / 7 - x + 2 * d,
                        (row + 1) * size / 7 - y + 2 * d, pass == 0 ? Ink : color);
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

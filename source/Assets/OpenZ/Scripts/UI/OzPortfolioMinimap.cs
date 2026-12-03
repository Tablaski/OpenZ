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
                if (site.Kind == Marker.Bridge) DrawBridge(raster, site.Item, scale);
                else if (site.Kind == Marker.Rock)
                {
                    var stone = Shift(palette[3], (Noise(site.Item.x, site.Item.y) - 128) / 9);
                    raster.Glyph(site.Kind, (int)(site.X * scale), (int)(site.Y * scale), scale, stone);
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
                if (site.Kind == Marker.Bridge || site.Kind == Marker.Rock) continue;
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

        internal static Texture2D SettingIllustration(string setting, int option)
        {
            const int scale = 3, width = 480, height = 320;
            var image = new Raster(width * scale, height * scale);
            var surface = new Color32(27, 35, 31, 255);
            var line = new Color32(68, 87, 74, 255);
            var teal = new Color32(84, 157, 167, 255);
            var ochre = new Color32(225, 175, 102, 255);
            var stone = Tint(Marker.Rock);
            Box(0, 0, width, height, surface);
            for (int y = 16; y < height; y += 16)
            for (int x = 16; x < width; x += 16) Circle(x, y, 1, line);
            Frame(15, 15, 450, 290, 1, line);

            switch (setting)
            {
                case "Planet":
                    if (option == 0)
                    {
                        int i = 0;
                        foreach (var palette in Palettes.Values) Biome(62 + i++ * 89, 160, 34, palette);
                    }
                    else
                    {
                        string planet = OzPortfolioGenerator.Planets[option - 1];
                        var palette = Palettes[planet];
                        Biome(240, 160, 109, palette, planet == "volcanic");
                    }
                    break;
                case "Map size":
                    Field(105 + option * 67, 83 + option * 43);
                    break;
                case "Map shape":
                    if (option == 0)
                    {
                        Frame(65, 118, 84, 84, 3, ochre);
                        Frame(172, 132, 133, 56, 3, ochre);
                        Frame(350, 100, 60, 120, 3, ochre);
                    }
                    else Field(option == 1 ? 206 : option == 2 ? 342 : 131, option == 2 ? 124 : 206);
                    break;
                case "Fort distance":
                    int separation = option == 0 ? 112 : 43 + option * 30;
                    int rise = option == 4 ? 73 : 33;
                    Arrow(240 - separation + 36, 160 + rise - 9, 240 + separation - 36, 160 - rise + 9, ochre);
                    Glyph(Marker.Fort, 240 - separation, 160 + rise, 51, Blue);
                    Glyph(Marker.Fort, 240 + separation, 160 - rise, 51, Red);
                    break;
                case "Territory density":
                case "Territory variety":
                    int columns = setting == "Territory density" ? 2 + option : 3;
                    int rows = setting == "Territory density" && option == 2 ? 3 : 2;
                    for (int y = 0; y < rows; y++)
                    {
                        int remaining = 342, left = 69;
                        for (int x = 0; x < columns; x++)
                        {
                            int extra = setting == "Territory variety" && x + 1 < columns ? (x % 2 == y ? 1 : -1) * 23 * option : 0;
                            int w = remaining / (columns - x) + extra;
                            int h = 180 / rows;
                            Box(left + 3, 70 + y * h + 3, w - 6, h - 6, line);
                            Glyph(Marker.Flag, left + w / 2, 70 + y * h + h / 2, 24, Paper);
                            left += w; remaining -= w;
                        }
                    }
                    break;
                case "Strategic axes":
                case "Opening objectives":
                    if (setting == "Opening objectives")
                    {
                        Marker objective = new[] { Marker.Flag, Marker.Vehicle, Marker.Rock, Marker.Bridge }[option];
                        Arrow(140, 160, 181, 160, Blue);
                        Arrow(340, 160, 299, 160, Red);
                        Glyph(objective, 240, 160, 70, Tint(objective));
                    }
                    else
                    {
                        for (int i = 0; i < (option == 4 ? 3 : 1); i++)
                        {
                            int y = option == 3 ? 87 : 160 + (i - 1) * (option == 4 ? 67 : 0);
                            Arrow(98, y, 382, y, i == 1 ? Paper : ochre);
                        }
                        if (option == 1) Glyph(Marker.Flag, 240, 160, 50, Paper);
                        if (option == 2) Glyph(Marker.Bridge, 240, 160, 50, Tint(Marker.Bridge));
                    }
                    break;
                case "Bridges":
                case "Vehicle route":
                    Line(226, 55, 262, setting == "Vehicle route" ? 205 : 265, 33, teal);
                    if (setting == "Vehicle route")
                    {
                        int y = option == 1 ? 160 : 258;
                        Line(79, 159, 150, y, 3, ochre);
                        Line(150, y, 335, y, 3, ochre);
                        Arrow(335, y, 404, 159, ochre);
                        Glyph(Marker.Vehicle, 85, 159, 42, Paper);
                    }
                    else if (option != 1)
                    {
                        Span(102, option == 4);
                        Span(217, option >= 3);
                    }
                    break;
                case "Wet terrain":
                case "Wet terrain patterns":
                case "Infantry-only objectives":
                    if (setting == "Wet terrain patterns" && option == 0)
                    {
                        Circle(132, 133, 39, teal); Circle(298, 104, 35, teal); Circle(338, 212, 53, teal);
                    }
                    else
                    {
                        int waterWidth = setting == "Wet terrain" ? 16 + option * 9 : 26;
                        Line(83, 242, 231, 154, waterWidth, teal);
                        Line(231, 154, 396, 85, waterWidth, teal);
                        if (setting == "Wet terrain patterns" && option == 2) Line(231, 154, 331, 252, 19, teal);
                        if (setting == "Infantry-only objectives" && option != 1)
                        {
                            Glyph(Marker.Squad, 132, 148, 44, Blue);
                            Arrow(161, 148, 267, 197, Paper);
                            Glyph(Marker.Flag, 301, 204, 40, Paper);
                            if (option >= 3) Glyph(Marker.Flag, 345, 214, 36, Paper);
                            if (option >= 4) Glyph(Marker.Flag, 389, 227, 36, Paper);
                        }
                    }
                    break;
                case "Roads":
                    for (int i = 0; i < (option == 0 ? 2 : option); i++)
                    {
                        int y = 87 + i * 72;
                        Line(79, y + 34, 178, y, 9, line);
                        Line(178, y, 396, y, 9, line);
                        Line(79, y + 34, 178, y, 2, Paper);
                        Line(178, y, 396, y, 2, Paper);
                    }
                    break;
                case "Central space":
                case "Passage width":
                    int gap = setting == "Central space" ? 38 + 22 * option : 22 + 24 * option;
                    Box(74, 65, 166 - gap, 190, line);
                    Box(240 + gap, 65, 166 - gap, 190, line);
                    Arrow(240 - gap + 7, 160, 240 + gap - 7, 160, ochre);
                    Arrow(240 + gap - 7, 160, 240 - gap + 7, 160, ochre);
                    break;
                case "Destroyable rocks":
                case "Permanent obstacles":
                case "Rock formations":
                case "Rock gates":
                    if (setting == "Rock formations" && option == 2)
                    {
                        Glyph(Marker.Flag, 240, 160, 40, Paper);
                        for (int i = -3; i <= 3; i++)
                            Glyph(Marker.Rock, 240 + i * 27, 105 + Math.Abs(i) * 5, 36, stone);
                    }
                    else if (setting == "Rock gates" || setting == "Rock formations")
                    {
                        if (setting != "Rock gates" || option != 1) Barrier(setting == "Rock formations" && option == 0 ? 124 : 103);
                        if (setting == "Rock gates" && option == 3) Barrier(217);
                        if (setting == "Rock formations" && option == 1) Barrier(217);
                    }
                    else if (setting == "Permanent obstacles")
                    {
                        for (int i = 0; i < (option == 0 ? 2 : option); i++)
                        {
                            int y = 90 + 68 * i;
                            Line(121 + i * 16, y, 338 - i * 14, y, 17, line);
                            Line(133 + i * 16, y - 10, 326 - i * 14, y - 10, 2, stone);
                        }
                    }
                    else Items(Marker.Rock, option == 0 ? 5 : (option - 1) * 3);
                    break;
                case "Collectible guns": Items(Marker.Cannon, option == 0 ? 4 : (option - 1) * 2); break;
                case "Collectible tanks": Items(Marker.Vehicle, option == 0 ? 4 : (option - 1) * 2); break;
                case "Grenade supplies": Items(Marker.Grenades, 2 + option); break;
                case "Vehicle depots":
                case "Car parks":
                    if (option > 1)
                        for (int i = 0; i < (option == 2 || option == 4 ? 1 : 2); i++)
                        {
                            int x = option == 3 ? 149 + i * 182 : 240;
                            int spots = option == 4 ? 5 : 3, w = spots * 49 + 14;
                            Frame(x - w / 2, 120, w, 80, 2, line);
                            for (int j = 0; j < spots; j++) Glyph(Marker.Vehicle, x + (j - spots / 2) * 49, 160, 35, Paper);
                        }
                    else Items(Marker.Vehicle, option == 0 ? 3 : 0);
                    break;
                case "Radars":
                    Glyph(Marker.Radar, 105, 160, 52, Blue);
                    Glyph(Marker.Radar, 375, 160, 52, Red);
                    if (option == 1) { Glyph(Marker.Radar, 201, 111, 44, Tint(Marker.Radar)); Glyph(Marker.Radar, 279, 209, 44, Tint(Marker.Radar)); }
                    break;
                case "Repair centers": Items(Marker.Repair, option == 0 ? 4 : (option - 1) * 2); break;
                case "Factory density": Items(Marker.Factory, option == 0 ? 4 : 2 * option); break;
                case "Infrastructure placement":
                    Glyph(Marker.Fort, 78, 159, 38, Blue);
                    Glyph(Marker.Fort, 402, 159, 38, Red);
                    Glyph(Marker.Factory, option == 0 ? 137 : 204, 194, 44, Tint(Marker.Factory));
                    Glyph(Marker.Repair, option == 0 ? 343 : 276, 126, 44, Tint(Marker.Repair));
                    break;
            }
            return image.Texture("Setting illustration " + setting);

            void Box(int x, int y, int w, int h, Color32 color) => image.Box(x * scale, y * scale, w * scale, h * scale, color);
            void Glyph(Marker kind, int x, int y, int size, Color32 color) => image.Glyph(kind, x * scale, y * scale, size * scale, color);
            void Circle(int x, int y, int radius, Color32 color)
            {
                int r = radius * scale;
                for (int dy = -r; dy <= r; dy++)
                {
                    int dx = (int)Math.Sqrt(r * r - dy * dy);
                    image.Box(x * scale - dx, y * scale + dy, 2 * dx + 1, 1, color);
                }
            }
            void Frame(int x, int y, int w, int h, int thickness, Color32 color)
            {
                Box(x, y, w, thickness, color); Box(x, y + h - thickness, w, thickness, color);
                Box(x, y, thickness, h, color); Box(x + w - thickness, y, thickness, h, color);
            }
            void Line(int ax, int ay, int bx, int by, int radius, Color32 color)
            {
                int steps = Math.Max(1, Math.Max(Math.Abs(bx - ax), Math.Abs(by - ay)));
                for (int i = 0; i <= steps; i++) Circle(ax + (bx - ax) * i / steps, ay + (by - ay) * i / steps, radius, color);
            }
            void Arrow(int ax, int ay, int bx, int by, Color32 color)
            {
                double angle = Math.Atan2(by - ay, bx - ax);
                Line(ax, ay, bx, by, 2, color);
                for (int side = -1; side <= 1; side += 2)
                    Line(bx, by, bx - (int)(21 * Math.Cos(angle + side * .56)), by - (int)(21 * Math.Sin(angle + side * .56)), 2, color);
            }
            void Field(int w, int h)
            {
                Box(240 - w / 2, 160 - h / 2, w, h, line);
                Frame(240 - w / 2, 160 - h / 2, w, h, 3, ochre);
            }
            void Biome(int x, int y, int radius, Color32[] palette, bool volcanic = false)
            {
                Circle(x, y, radius + 3, Paper); Circle(x, y, radius, palette[0]);
                Line(x - radius * 2 / 3, y + radius / 4, x + radius * 2 / 3, y - radius / 5,
                    Math.Max(3, radius / 6), volcanic ? new Color32(241, 130, 41, 255) : palette[2]);
                Circle(x - radius / 4, y - radius / 2, radius / 7, palette[3]);
            }
            void Span(int y, bool broken)
            {
                Box(160, y - 8, broken ? 62 : 163, 16, ochre);
                if (broken) Box(272, y - 8, 51, 16, ochre);
            }
            void Barrier(int y)
            {
                for (int x = 103; x <= 377; x += 35)
                    if (Math.Abs(x - 240) > 40) Glyph(Marker.Rock, x, y, 37, stone);
                Arrow(240, y + 31, 240, y - 31, ochre);
            }
            void Items(Marker kind, int count)
            {
                if (count == 0)
                {
                    Circle(240, 160, 51, line);
                    Glyph(kind, 240, 160, 49, stone);
                    Line(203, 198, 277, 122, 3, Red);
                    return;
                }
                int rows = (count + 3) / 4;
                for (int i = 0; i < count; i++)
                {
                    int columns = Math.Min(4, count - i / 4 * 4);
                    int y = 160 + (2 * (i / 4) - rows + 1) * 39;
                    Glyph(kind, 240 + (2 * (i % 4) - columns + 1) * 40, y, 53, Tint(kind));
                }
            }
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

        static void DrawBridge(Raster raster, ZMapData.Obj bridge, int scale)
        {
            bool vertical = bridge.oid == 6;
            int width = 2 * scale, length = 5 + bridge.extra_links;
            var deck = Tint(Marker.Bridge);
            for (int i = 0; i < length; i++)
            {
                int x = (bridge.x + (vertical ? 1 : i)) * scale, y = (bridge.y + (vertical ? i : 1)) * scale;
                var paint = bridge.health_percent == 0 ? i % 2 == 0 ? Ink : new Color32(186, 98, 79, 255) : i % 2 == 0 ? deck : Shift(deck, -18);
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

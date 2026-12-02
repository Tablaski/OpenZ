// OpenZ-VK (GPL-3.0).
using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading;

namespace OpenZ.Sim
{
    internal static class OzPortfolioGenerator
    {
        internal static readonly string[] Planets = { "desert", "volcanic", "arctic", "jungle", "city" };
        static readonly string[][] Types = {
            Array.Empty<string>(), Array.Empty<string>(),
            new[] { "fort_front", "fort_back", "radar", "repair", "robot_factory", "vehicle_factory", "bridge_vert", "bridge_horz" },
            new[] { "gatling", "gun", "howitzer", "missile_cannon" },
            new[] { "jeep", "light", "medium", "heavy", "apc", "missile_launcher", "crane" },
            new[] { "grunt", "psycho", "sniper", "tough", "pyro", "laser" },
            Array.Empty<string>(), new[] { "flag", "rock", "grenades", "rockets", "hut" }
        };
        static readonly string[] Categories = { "", "", "building", "cannon", "vehicle", "robot", "", "map_item" };
        static readonly Dictionary<string, (string[] First, string[] Second)> MapNames = new()
        {
            ["desert"] = (
                new[] { "Amber", "Copper", "Golden", "Dusty", "Windworn", "Sunbaked", "Ochre", "Mirage", "Silent", "Rusty", "Dry", "Saffron", "Scorched", "Hidden", "Lost", "Shifting" },
                new[] { "Basin", "Bluff", "Canyon", "Crossing", "Dunes", "Flats", "Gulch", "Mesa", "Oasis", "Pass", "Plateau", "Quarry", "Reach", "Ridge", "Sands", "Trail" }),
            ["volcanic"] = (
                new[] { "Ashen", "Basalt", "Blackened", "Cinder", "Ember", "Fiery", "Fractured", "Glowing", "Molten", "Obsidian", "Red", "Scorched", "Smoldering", "Sooty", "Sulfur", "Trembling" },
                new[] { "Caldera", "Causeway", "Chasm", "Cone", "Crater", "Divide", "Fissure", "Forge", "Heights", "Pass", "Plateau", "Ridge", "Rift", "Slopes", "Vent", "Wastes" }),
            ["arctic"] = (
                new[] { "Bitter", "Boreal", "Frosted", "Frozen", "Glass", "Icy", "Ivory", "Northern", "Pale", "Polar", "Silent", "Silver", "Snowbound", "Still", "White", "Winter" },
                new[] { "Bay", "Bluff", "Glacier", "Fjord", "Inlet", "Narrows", "Pass", "Point", "Ridge", "Shelf", "Sound", "Strait", "Summit", "Tundra", "Valley", "Waters" }),
            ["jungle"] = (
                new[] { "Bramble", "Emerald", "Fern", "Green", "Hidden", "Ironwood", "Jade", "Lost", "Misty", "Mossy", "Overgrown", "Rainwashed", "Shadowed", "Sunken", "Twisted", "Verdant" },
                new[] { "Banks", "Canopy", "Clearing", "Crossing", "Delta", "Falls", "Gorge", "Grove", "Lagoon", "Marsh", "Ravine", "Run", "Terraces", "Thicket", "Trail", "Wetlands" }),
            ["city"] = (
                new[] { "Asphalt", "Broken", "Brick", "Concrete", "Crossed", "Distant", "Flooded", "Foundry", "Harbor", "Iron", "Midnight", "Neon", "Old", "Rainy", "Rusted", "Silent" },
                new[] { "Arcade", "Blocks", "Boulevard", "Canal", "Crossing", "Depot", "Docks", "Gate", "Grid", "Market", "Overpass", "Quay", "Square", "Terminal", "Underpass", "Yards" })
        };
        // Two-fort reference sizes. Small wide and extra-large tall rotate a reference footprint.
        static readonly (int Width, int Height)[,] Dimensions =
        {
            { (98, 98), (98, 76), (72, 90) },
            { (120, 120), (128, 104), (94, 120) },
            { (128, 128), (128, 112), (110, 128) },
            { (160, 160), (150, 120), (120, 150) }
        };

        [Serializable]
        internal sealed class Settings
        {
            internal int planet = -1, size = 1, shape, forts, sectors = 1, axes, bridges, openings, territoryVariety;
            internal int wet = -1, wetPatterns, roads = -1, route, center = -1, infantry = -1, rocks = -1;
            internal int cliffs = -1, formations, passage = 1, gates, guns = -1, vehicles = -1, depots = -1, grenades = -1;
            internal int radars, repairs = -1, factories = -1, infrastructure;
            internal bool advanced;
            internal Settings Copy() => (Settings)MemberwiseClone();
        }

        internal static bool KnownObject(ZMapData.Obj obj) =>
            obj.ot >= 2 && obj.ot < Types.Length && obj.oid >= 0 && obj.oid < Types[obj.ot].Length &&
            obj.kind == Categories[obj.ot] + ":" + Types[obj.ot][obj.oid];

        internal static OzPortfolioMap Generate(string seed, Settings settings, CancellationToken stop, bool fullyRandom = false)
        {
            var random = new RandomSeed(seed);
            for (int attempt = 0; attempt < 128; attempt++)
            {
                stop.ThrowIfCancellationRequested();
                if (fullyRandom && attempt % 8 == 0) settings = RandomSettings(random);
                var layout = new Layout(settings, random);
                var grid = layout.Build();
                if (grid == null || !layout.HasEnoughRoads() || !layout.HasClearFortExits() || !OzPortfolioMap.ValidGrid(grid) ||
                    !layout.CanReachObjectives(attempt >= 12)) continue;
                string hash = Digest(seed);
                string id = "PM" + hash.Substring(0, 20);
                var words = MapNames[grid.planet];
                int first = Convert.ToInt32(hash.Substring(20, 4), 16) % words.First.Length;
                int second = Convert.ToInt32(hash.Substring(24, 4), 16) % words.Second.Length;
                grid.file = id;
                return new OzPortfolioMap { grid = grid, id = id, seed = seed, title = words.First[first] + " " + words.Second[second] };
            }
            throw new InvalidOperationException("No fair layout matched these settings. Try a larger map or fewer constraints.");
        }

        static Settings RandomSettings(RandomSeed random) => new Settings
        {
            advanced = true,
            planet = random.Next(Planets.Length), size = random.Next(4), shape = 1 + random.Next(3),
            forts = 1 + random.Next(4), sectors = random.Next(3), axes = 1 + random.Next(31),
            bridges = random.Next(5), openings = random.Next(16), territoryVariety = random.Next(3),
            wet = random.Next(3), wetPatterns = RandomWetPattern(random), roads = random.Next(3),
            route = random.Next(3), center = random.Next(3), infantry = random.Next(5) == 4 ? 1 : 0,
            rocks = random.Next(5), cliffs = random.Next(3), formations = 1 + random.Next(7),
            passage = random.Next(3), gates = random.Next(4), guns = random.Next(4), vehicles = random.Next(4),
            depots = random.Next(5), grenades = random.Next(4), radars = random.Next(2),
            repairs = random.Next(3), factories = random.Next(3), infrastructure = random.Next(4)
        };

        static int RandomWetPattern(RandomSeed random)
        {
            int pattern = 1 + random.Next(7);
            return pattern == 1 ? pattern : pattern & ~1;
        }

        internal static string Digest(string value)
        {
            using var sha = SHA256.Create();
            return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(value))).Replace("-", "").ToLowerInvariant();
        }

        internal sealed class RandomSeed
        {
            uint state;
            internal RandomSeed(string seed)
            {
                state = Convert.ToUInt32(Digest(seed).Substring(0, 8), 16);
                if (state == 0) state = 0x3f247961;
            }
            internal int Next(int maximum)
            {
                state ^= state << 13;
                state ^= state >> 17;
                state ^= state << 5;
                return (int)(state % (uint)maximum);
            }
        }

        sealed class Layout
        {
            const int FortWidth = 10, ExitDepth = 6, BridgeSetback = 4, RoadGateX = 7;
            readonly Settings settings;
            readonly RandomSeed random;
            readonly ZMapData map;
            readonly bool[] reserved;
            readonly List<int> required = new List<int>();
            readonly HashSet<int> protectedClearance = new();
            readonly int w, h, cx, cy;
            readonly bool volcanic;
            readonly int cols, rows, axes, formations, width, wet, roads, cliffs, rockCount, bridgeMode;
            int fortX, fortY, botFortX, botFortY;
            int RoadFloor => map.planet switch { "arctic" => 70, "jungle" => 80, "city" => 75, _ => 60 };
            int BridgeLength => 12 + wet * 4;
            int[] CentralBridgeColumns => new[] { cx - 17, cx + 13 };
            int[] OuterBridgeColumns => new[] { cx - 33, w - (cx - 33) - 4 };

            internal bool HasEnoughRoads() => RoadTiles() * 1000 >= map.classes.Length * RoadFloor;
            int RoadTiles() => map.classes.Count(tile => tile == (int)ZClass.Road);

            internal Layout(Settings settings, RandomSeed random)
            {
                this.settings = settings;
                this.random = random;
                string planet = Planets[settings.planet < 0 ? random.Next(Planets.Length) : settings.planet];
                volcanic = planet == "volcanic";
                int shape = settings.shape == 0 ? random.Next(3) : settings.shape - 1;
                (w, h) = Dimensions[settings.size, shape];
                cx = w / 2;
                cy = h / 2;
                cols = new[] { 3, 4, 6 }[settings.sectors];
                rows = settings.sectors == 2 && settings.size > 1 ? 6 : 4;
                axes = settings.axes == 0 ? 1 << random.Next(5) : settings.axes;
                width = settings.advanced ? new[] { 2, 4, 6 }[settings.passage] : 2 + 2 * random.Next(3);
                formations = settings.advanced && settings.formations != 0 ? settings.formations : 1 << random.Next(3);
                wet = Choice(settings.wet, 3);
                roads = Choice(settings.roads, 3);
                cliffs = Choice(settings.cliffs, 3);
                rockCount = Choice(settings.rocks, 5);
                bool repairOpening = settings.advanced && Mask(settings.openings, 3);
                bridgeMode = settings.bridges == 0 ? repairOpening ? 3 : 1 + random.Next(4) : settings.bridges;
                map = new ZMapData { planet = planet, width = w, height = h, aiMap = true, skirmish = true,
                    classes = new int[w * h], lava = new int[w * h], zones = new List<ZMapData.Zone>(),
                    objects = new List<ZMapData.Obj>() };
                reserved = new bool[w * h];
            }

            int Choice(int option, int count) => settings.advanced && option >= 0 ? option : random.Next(count);
            bool Mask(int mask, int bit) => (mask & 1 << bit) != 0;
            int Index(int x, int y) => x + y * w;
            int Mirror(int i) => map.classes.Length - 1 - i;
            static ZMapData.Obj Item(int kind, int type, int x, int y, string owner = "neutral", int tech = 1) =>
                new ZMapData.Obj { kind = Categories[kind] + ":" + Types[kind][type], ot = kind, oid = type, x = x, y = y,
                    owner = owner, blevel = tech - 1, health_percent = 100 };

            internal ZMapData Build()
            {
                int spacing = settings.forts == 0 ? 1 + random.Next(4) : settings.forts;
                PaintRim();
                CreateZones();
                if (!SetForts(spacing)) return null;
                MakeTerrain();
                MakeRoutes();
                AddObjectives();
                BakeTileFallback();
                return map;
            }

            void PaintRim()
            {
                for (int y = 0; y < cy; y++)
                for (int x = 0; x < w; x++)
                {
                    if (Math.Min(Math.Min(x, w - 1 - x), y) >= 3 + (int)(2.4 * (1 + Math.Sin((x + y) * .28)))) continue;
                    int i = Index(x, y);
                    map.classes[i] = map.classes[Mirror(i)] = (int)ZClass.Impassable;
                    reserved[i] = reserved[Mirror(i)] = true;
                }
            }

            void CreateZones()
            {
                int[] edges = Boundaries(h, rows, settings.advanced ? settings.territoryVariety : random.Next(3));
                var vertical = Enumerable.Range(0, rows / 2)
                    .Select(_ => Boundaries(w, cols, settings.advanced ? settings.territoryVariety : 1)).ToArray();
                for (int y = 0; y < rows; y++)
                {
                    int[] xs = y < rows / 2 ? vertical[y] : vertical[rows - 1 - y];
                    for (int x = 0; x < cols; x++)
                        map.zones.Add(new ZMapData.Zone { x = xs[x], y = edges[y], w = xs[x + 1] - xs[x], h = edges[y + 1] - edges[y] });
                }
            }

            int[] Boundaries(int extent, int parts, int variation)
            {
                var values = new int[parts + 1];
                values[parts] = extent;
                for (int i = 1; i <= parts / 2; i++)
                {
                    if (i * 2 == parts) values[i] = extent / 2;
                    else
                    {
                        int spread = variation * Math.Max(1, extent / parts / 8);
                        values[i] = extent * i / parts + random.Next(2 * spread + 1) - spread;
                        values[parts - i] = extent - values[i];
                    }
                }
                return values;
            }

            bool SetForts(int spacing)
            {
                int chosenTech = 1 + random.Next(3);
                double ratio = new[] { .29, .46, .64, .79 }[spacing - 1];
                double desired = Math.Sqrt(w * w + h * h) * (ratio + (random.Next(9) - 4) * .006);
                bool west = random.Next(2) == 0;
                int targetX = spacing == 4 ? w / 8 : cx - 5 - w / (spacing == 3 ? 7 : 12) + random.Next(13) - 6;
                if (!west) targetX = w - targetX - 10;
                int[] bridgeColumns = bridgeMode switch
                {
                    1 => Array.Empty<int>(),
                    3 => CentralBridgeColumns.Concat(OuterBridgeColumns).ToArray(),
                    _ => CentralBridgeColumns
                };
                int bridgeY = cy - BridgeLength / 2;
                double best = double.MaxValue;
                foreach (var zone in map.zones.Take(map.zones.Count / 2))
                for (int y = Math.Max(7, zone.y + 2); y <= Math.Min(cy - 18, zone.y + zone.h - 12); y++)
                for (int x = Math.Max(8, zone.x + 2); x <= Math.Min(w - 18, zone.x + zone.w - 10); x++)
                {
                    bool conflict = false;
                    foreach (int bx in bridgeColumns)
                        if (BridgeConflicts(bx, bridgeY, 4, BridgeLength, x, y, 12, y + 12) ||
                            BridgeConflicts(bx, bridgeY, 4, BridgeLength,
                                w - x - 10, h - y - 12, 11, h - y - 12 - ExitDepth))
                        {
                            conflict = true;
                            break;
                        }
                    if (conflict) continue;
                    int dx = w - 2 * x - 10, dy = h - 2 * y - 12;
                    double score = Math.Abs(desired - Math.Sqrt(dx * dx + dy * dy)) + .40 * Math.Abs(x - targetX);
                    if (score >= best) continue;
                    best = score;
                    fortX = x; fortY = y;
                }
                if (best == double.MaxValue) return false;
                botFortX = w - fortX - 10;
                botFortY = h - fortY - 12;
                Keep(fortX - 2, fortY - 2, 14, 17);
                Keep(fortX, fortY + 12, FortWidth, ExitDepth);
                ReserveClearance(fortX, fortY, FortWidth, 12 + ExitDepth, 1);
                map.objects.Add(Item(2, 0, fortX, fortY, "blue", chosenTech));
                map.objects.Add(Item(2, 1, botFortX, botFortY, "red", chosenTech));
                Pair(5, 0, fortX - 2, fortY + 13, 1, 1, owned: true);
                Pair(5, 1, fortX + 10, fortY + 13, 1, 1, owned: true);
                Pair(4, chosenTech > 2 ? 1 : 0, fortX + 11, fortY + 13, 2, 2, owned: true);
                int radarX = fortX + 18 < w - 3 ? fortX + 14 : fortX - 8;
                Keep(radarX - 1, fortY + 1, 6, 5);
                ReserveClearance(radarX, fortY + 2, 4, 3, 2);
                Pair(2, 2, radarX, fortY + 2, 4, 3, owned: true);
                required.Add(Index(fortX + 4, fortY + 12));
                required.Add(Index(botFortX + 4, botFortY - 2));
                return true;
            }

            internal bool HasClearFortExits()
            {
                foreach (var (x, y, depth, apron) in new[]
                {
                    (fortX, fortY, 12, fortY + 12), (botFortX, botFortY, 11, botFortY - ExitDepth)
                })
                {
                    for (int dy = 0; dy < ExitDepth; dy++)
                    for (int dx = 0; dx < FortWidth; dx++)
                    {
                        int cell = Index(x + dx, apron + dy);
                        if (map.classes[cell] > (int)ZClass.Road || map.lava[cell] != 0) return false;
                    }
                    foreach (var bridge in map.objects.Where(o => o.ot == 2 && o.oid is 6 or 7))
                    {
                        var (bw, bh) = ZWorld.BuildingSize(bridge.Type, bridge.extra_links);
                        if (BridgeConflicts(bridge.x, bridge.y, bw, bh, x, y, depth, apron)) return false;
                    }
                }
                return true;
            }

            static bool BridgeConflicts(int bx, int by, int bw, int bh, int x, int y, int depth, int apron) =>
                bx < x + FortWidth + BridgeSetback && bx + bw > x - BridgeSetback &&
                by < Math.Max(y + depth + BridgeSetback, apron + ExitDepth) &&
                by + bh > Math.Min(y - BridgeSetback, apron);

            static bool Inside(ZMapData.Zone z, int x, int y) => x >= z.x && y >= z.y && x < z.x + z.w && y < z.y + z.h;

            void Keep(int x, int y, int width, int height)
            {
                for (int j = Math.Max(0, y); j < Math.Min(h, y + height); j++)
                for (int i = Math.Max(0, x); i < Math.Min(w, x + width); i++)
                {
                    int cell = Index(i, j);
                    reserved[cell] = reserved[Mirror(cell)] = true;
                    map.classes[cell] = map.classes[Mirror(cell)] = (int)ZClass.Ground;
                    map.lava[cell] = map.lava[Mirror(cell)] = 0;
                }
            }

            bool Pair(int kind, int type, int x, int y, int width, int height, bool owned = false, int tech = 1)
            {
                if (x < 3 || y < 3 || x + width > w - 3 || y + height > h - 3 || y + height > cy) return false;
                Keep(x, y, width, height);
                bool rock = kind == 7 && type == 1;
                map.objects.Add(Item(kind, type, x, rock ? y - 2 : y, owned ? "blue" : "neutral", tech));
                map.objects.Add(Item(kind, type, w - x - width, h - y - height - (rock ? 2 : 0), owned ? "red" : "neutral", tech));
                return true;
            }

            void MakeTerrain()
            {
                int patterns = settings.advanced ? settings.wetPatterns : 1 + random.Next(7);
                bool pools = settings.advanced ? Mask(patterns, 0) || patterns == 0 && random.Next(7) == 0 : patterns == 1;
                bool channel = patterns == 0 || Mask(patterns, 1) || Mask(patterns, 2) ||
                    bridgeMode >= 2 || Mask(axes, 2);
                if (channel)
                    Ellipse(cx - .5, cy - .5, w * (0.28 + wet * .025), 3 + wet * 2,
                        volcanic ? ZClass.Impassable : ZClass.Water, volcanic ? 2 : 0);
                if (pools)
                    Ellipse(17 + random.Next(w - 34), 9 + random.Next(cy - 17), 8 + wet * 2, 5 + wet * 2,
                        volcanic ? ZClass.Impassable : ZClass.Water, volcanic ? 2 : 0);
                if (Mask(patterns, 2)) Ellipse(cx - 16, cy - 8, 11, 12, volcanic ? ZClass.Impassable : ZClass.Water, volcanic ? 2 : 0);
                for (int i = 0; i < cliffs * 2 + 1; i++)
                {
                    int x = 14 + random.Next(w - 28), y = 12 + random.Next(cy - 20);
                    int rx = Mask(formations, 0) ? 11 : 4 + cliffs * 2;
                    Ellipse(x, y, rx, Mask(formations, 1) ? 2 : 5, ZClass.Impassable);
                }
            }

            void Ellipse(double x, double y, int rx, int ry, ZClass terrain, int lava = 0) =>
                Ellipse(x, y, (double)rx, ry, terrain, lava);

            void Ellipse(double x, double y, double rx, double ry, ZClass terrain, int lava = 0)
            {
                for (int j = Math.Max(3, (int)(y - ry)); j <= Math.Min(h - 4, (int)Math.Ceiling(y + ry)); j++)
                for (int i = Math.Max(3, (int)(x - rx)); i <= Math.Min(w - 4, (int)Math.Ceiling(x + rx)); i++)
                {
                    int cell = Index(i, j);
                    if (reserved[cell] || Math.Pow((i - x) / rx, 2) + Math.Pow((j - y) / ry, 2) > 1 + .13 * Math.Sin((i - j) * .8))
                        continue;
                    map.classes[cell] = map.classes[Mirror(cell)] = (int)terrain;
                    map.lava[cell] = map.lava[Mirror(cell)] = lava;
                }
            }

            void MakeRoutes()
            {
                int gateX = fortX + 4, gateY = fortY + 12;
                int skirt = RoadGateX, crossY = Math.Min(cy - 7, gateY + 5);
                Road(gateX, gateY, gateX, crossY);
                Road(skirt, crossY, gateX, crossY);
                Road(skirt, crossY, skirt, h - 1 - crossY);
                Road(skirt, h - 1 - crossY, w - 1 - gateX, h - 1 - crossY);
                Road(gateX, crossY, w - 1 - skirt, crossY);
                if (bridgeMode == 1 && (!settings.advanced || settings.route != 2) &&
                    (roads > 0 || Mask(axes, 0) || Mask(axes, 1) || settings.advanced && settings.route == 1))
                    Road(cx - 1, crossY, cx - 1, cy + 2);
                int room = Choice(settings.center, 3);
                if (Mask(axes, 0) && bridgeMode == 1 && (!settings.advanced || settings.route != 2))
                    Keep(cx - 3 - room * 2, cy - 4 - room * 2, 6 + room * 4, 8 + room * 4);
                if (bridgeMode >= 2) MakeBridgeRoutes(gateX, crossY);
                AddRoadLinks(skirt, crossY);
            }

            void MakeBridgeRoutes(int gateX, int crossY)
            {
                int length = BridgeLength;
                int y = cy - length / 2;
                foreach (int x in CentralBridgeColumns)
                {
                    map.objects.Add(Item(2, 6, x, y));
                    var item = map.objects[map.objects.Count - 1];
                    item.extra_links = length - 5;
                    item.health_percent = bridgeMode >= 3 ? 0 : 100;
                    Road(x + 1, Math.Min(y - 1, crossY), x + 1, y - 1);
                    Road(x + 1, crossY, gateX, crossY);
                    if (item.health_percent == 0 && x < cx) TryNear(4, 6, x - 5, y - 3, 2, 2);
                }
                if (bridgeMode == 3)
                {
                    // Opposite decks have the same opening state.
                    foreach (int x in OuterBridgeColumns)
                    {
                        var bridge = Item(2, 6, x, y);
                        bridge.extra_links = length - 5;
                        map.objects.Add(bridge);
                        Road(x + 1, crossY, x + 1, y - 1);
                    }
                }
            }

            void AddRoadLinks(int skirt, int crossY)
            {
                int target = RoadFloor + roads * 10;
                var connectors = new List<int>();
                // Return each new road to the existing network. Shorter links can
                // serve one flank when a lake or ravine leaves no dry way across.
                var rows = Enumerable.Range(8, cy - 10).Where(row => Math.Abs(row - crossY) >= 8);
                foreach (int row in rows.OrderBy(row => Math.Abs(row - crossY)))
                {
                    if (RoadTiles() * 1000 >= map.classes.Length * target) break;
                    if (connectors.Any(other => Math.Abs(row - other) < 9)) continue;
                    int first = -1, a = -1, b = -1, span = Math.Min(24, w / 4) - 1;
                    for (int x = skirt + 3; x < w - skirt - 3; x++)
                    {
                        if (!CanPave(Index(x, row)) || !CanPave(Index(x, row + 1)))
                        {
                            first = -1;
                            continue;
                        }
                        if (map.ClassAt(x, crossY) != ZClass.Road || !CanLink(x, crossY, row)) continue;
                        if (first < 0) first = x;
                        if (x - first <= span) continue;
                        a = first;
                        b = x;
                        span = b - a;
                    }
                    if (a < 0) continue;
                    Road(a, crossY, a, row);
                    Road(a, row, b, row);
                    Road(b, row, b, crossY);
                    connectors.Add(row);
                }

                bool CanLink(int x, int start, int end) => RoadCells(x, start, x, end).All(CanPave);
                bool CanPave(int tile) => map.classes[tile] == (int)ZClass.Road ||
                    !reserved[tile] && map.classes[tile] == (int)ZClass.Ground;
            }

            void Road(int x, int y, int a, int b)
            {
                foreach (int i in RoadCells(x, y, a, b))
                {
                    map.classes[i] = map.classes[Mirror(i)] = (int)ZClass.Road;
                    map.lava[i] = map.lava[Mirror(i)] = 0;
                    reserved[i] = reserved[Mirror(i)] = true;
                }
            }

            IEnumerable<int> RoadCells(int x, int y, int a, int b)
            {
                int sx = Math.Sign(a - x), sy = Math.Sign(b - y);
                if (sx != 0 && sy != 0) throw new InvalidOperationException("Diagonal road.");
                for (;; x += sx, y += sy)
                {
                    for (int sw = 0; sw < 2; sw++)
                    {
                        int tx = x + (sy != 0 ? sw : 0), ty = y + (sy == 0 ? sw : 0);
                        if (tx >= 3 && ty >= 3 && tx < w - 3 && ty < h - 3) yield return Index(tx, ty);
                    }
                    if (x == a && y == b) yield break;
                }
            }

            void AddObjectives()
            {
                int neutralGuns = Choice(settings.guns, 4), neutralVehicles = Choice(settings.vehicles, 4);
                int depots = Choice(settings.depots, 4), repairs = Choice(settings.repairs, 3), factories = 2 + Choice(settings.factories, 3);
                int grenadeCount = 1 + Choice(settings.grenades, 4);
                int infantry = volcanic || !settings.advanced ? 0 : Math.Max(0, settings.infantry);
                var sectors = map.zones.Take(map.zones.Count / 2).Where(z => !Inside(z, fortX + 5, fortY + 6)).ToArray();
                int infantryTargets = infantry, shelteredFlags = 0;
                bool hasFacingFlags = false;
                for (int i = 0; i < sectors.Length; i++)
                {
                    var zone = sectors[i];
                    int dx = Math.Max(1, zone.w / 5), dy = Math.Max(1, zone.h / 5);
                    int x = zone.x + zone.w / 2 + random.Next(2 * dx + 1) - dx;
                    int y = zone.y + zone.h / 2 + random.Next(2 * dy + 1) - dy;
                    if (settings.advanced && Mask(settings.openings, 0) && zone.y + zone.h == cy)
                        y = cy - 5;
                    bool facing = !hasFacingFlags && zone.y + zone.h == cy && TryFacingFlags(zone);
                    if (!facing && !TryNear(7, 0, x, y, 1, 1, zone) && !PlaceFlagOnApproach(zone, x, y)) continue;
                    hasFacingFlags |= facing;
                    var flag = map.objects[map.objects.Count - 2];
                    if (infantryTargets > 0 && Island(flag.x, flag.y))
                        infantryTargets--;
                    else
                    {
                        ReserveClearance(flag.x, flag.y, 1, 1, 2);
                        required.Add(Index(flag.x, flag.y));
                        required.Add(Mirror(Index(flag.x, flag.y)));
                        if (Mask(formations, 2) && shelteredFlags == 0 && cy - flag.y <= 20)
                        {
                            RockRidge(flag.x, flag.y - 5, -6, 6);
                            shelteredFlags++;
                        }
                    }
                }

                var rear = sectors.OrderBy(z => z.y).ThenBy(z => Math.Abs(z.x + z.w / 2 - cx)).ToArray();
                var front = sectors.OrderByDescending(z => z.y).ThenBy(z => Math.Abs(z.x + z.w / 2 - cx)).ToArray();
                int infrastructure = settings.advanced ? settings.infrastructure : random.Next(4);
                var usedFactoryZones = new HashSet<ZMapData.Zone>();
                for (int i = 0; i < factories; i++)
                {
                    bool useRear = i == 0 || i > 1 && (infrastructure == 1 || infrastructure != 2 && i % 2 == 0);
                    int tech = 2 + random.Next(3);
                    foreach (var zone in useRear ? rear : front)
                    {
                        if (usedFactoryZones.Contains(zone) || !TryNear(2, i % 2 == 0 ? 5 : 4,
                            zone.x + zone.w / 3, zone.y + zone.h / 3, 4, 5, zone, tech)) continue;
                        usedFactoryZones.Add(zone);
                        break;
                    }
                }
                for (int i = 0; i < repairs; i++)
                {
                    var z = (infrastructure == 2 ? front : rear)[i % rear.Length];
                    TryNear(2, 3, z.x + 5, z.y + 5, 5, 4, z);
                }
                if (settings.advanced && settings.radars == 1) TryNear(2, 2, cx + 13, cy - 14, 4, 3);
                for (int i = 0; i < neutralVehicles; i++)
                {
                    bool race = i == 0 && settings.advanced && Mask(settings.openings, 1);
                    int x = depots >= 3 || race ? cx - 8 + i * 3 : depots == 1 ? cx + 13 + i * 4 :
                        depots == 2 ? 18 + i % 2 * (w - 36) + i * 3 : 14 + random.Next(w - 28);
                    int y = depots >= 3 || race ? cy - 17 : depots == 2 ? cy - 23 : 10 + random.Next(cy - 20);
                    int type = 1 + random.Next(2);
                    if (depots < 3 || !TryNear(4, type, x, y, 2, 2, roadside: true))
                        TryNear(4, type, x, y, 2, 2);
                }
                for (int i = 0; i < grenadeCount; i++) TryNear(7, 2, 13 + random.Next(w - 26), cy - 5 - i * 4, 1, 1);
                bool gates = settings.advanced && settings.gates >= 2 || settings.advanced && Mask(settings.openings, 2);
                int layers = settings.advanced && settings.gates == 3 ? 2 : 1;
                if (gates)
                {
                    if (TryRoadGate(out int gateY))
                    {
                        layers--;
                        if (neutralGuns > 0 && TryPlaceGateGun(gateY)) neutralGuns--;
                    }
                    int x = Math.Min(w - 21, cx + 16), y = cy - 12;
                    for (int barrier = 0; barrier < layers; barrier++)
                    {
                        int band = y - barrier * 9;
                        int halfGap = width / 2;
                        RockRidge(x, band, -halfGap, -7);
                        RockRidge(x, band, halfGap, 7);
                        for (int i = 1 - halfGap; i < halfGap; i++)
                        {
                            int cell = Index(x + i, band);
                            if (!reserved[cell] && map.classes[cell] == (int)ZClass.Ground && HasDryRockSite(x + i, band))
                                Pair(7, 1, x + i, band, 1, 1);
                        }
                    }
                }
                for (int i = 0; i < neutralGuns; i++) TryNear(3, random.Next(4), 16 + random.Next(w - 32), cy - 12, 2, 2);
                int rockBudget = new[] { 0, 40, 100, 145, 275 }[rockCount];
                int bands = Mask(formations, 0) ? 4 : 7;
                int span = map.planet switch { "desert" => 17, "arctic" => 17, "city" => 15, "volcanic" => 11, _ => 9 };
                for (int i = 0; i < bands && rockBudget > 0; i++)
                {
                    int x = 14 + random.Next(w - 28), y = 10 + random.Next(cy - 18);
                    bool vertical = random.Next(2) == 0;
                    int count = (rockBudget + bands - i - 1) / (bands - i);
                    for (int n = 0; n < count; n++)
                    {
                        int along = n % span - span / 2;
                        int across = n / span + (map.planet == "city" ? 0 : Math.Abs(along) / 4);
                        int tx = x + (vertical ? across : along), ty = y + (vertical ? along : across);
                        if (tx < 3 || tx >= w - 3 || ty < 3 || ty >= cy - 1) continue;
                        int cell = Index(tx, ty);
                        if (!reserved[cell] && map.classes[cell] == (int)ZClass.Ground && HasDryRockSite(tx, ty))
                            Pair(7, 1, tx, ty, 1, 1);
                    }
                    rockBudget -= count;
                }
            }

            bool TryFacingFlags(ZMapData.Zone zone)
            {
                for (int y = cy - 7; y >= Math.Max(zone.y + 2, cy - 16); y--)
                for (int x = cx - 3; x <= cx + 2; x++)
                {
                    if (!Inside(zone, x, y) || reserved[Index(x, y)] ||
                        map.ClassAt(x, y) != ZClass.Ground || !FlagHasRockClearance(x, y)) continue;
                    // This central pair has a two-tile vehicle lane between the approaches.
                    if (Enumerable.Range(y, h - 2 * y).Any(row => map.ClassAt(cx - 1, row) > ZClass.Road ||
                        map.ClassAt(cx, row) > ZClass.Road)) continue;
                    if (!Pair(7, 0, x, y, 1, 1)) continue;
                    ReserveClearance(cx - 1, y, 2, h - 2 * y, 0);
                    return true;
                }
                return false;
            }

            bool TryPlaceGateGun(int gateY)
            {
                for (int y = gateY - 2; y <= Math.Min(gateY + 2, cy - 3); y++)
                for (int x = RoadGateX + 10; x <= RoadGateX + 11; x++)
                {
                    int tile = Index(x, y);
                    var footprint = new[] { tile, tile + 1, tile + w, tile + w + 1 };
                    if (footprint.Any(i => reserved[i] || map.classes[i] != (int)ZClass.Ground)) continue;
                    if (Pair(3, 2, x, y, 2, 2)) return true;
                }
                return false;
            }

            bool TryRoadGate(out int gateCenterY)
            {
                const int depth = 3, width = 8;
                gateCenterY = 0;
                for (int y = cy - depth - 1; y >= Math.Max(12, cy - 24); y--)
                {
                    int left = RoadGateX - 1;
                    if (!Enumerable.Range(y - 3, depth + 6).All(row => map.ClassAt(RoadGateX, row) == ZClass.Road &&
                        map.ClassAt(RoadGateX + 1, row) == ZClass.Road)) continue;
                    var gate = new HashSet<int>();
                    for (int ty = y; ty < y + depth; ty++)
                    for (int tx = left; tx < left + width; tx++)
                    {
                        int tile = Index(tx, ty);
                        if (!protectedClearance.Contains(tile) && map.classes[tile] <= (int)ZClass.Road &&
                            (!reserved[tile] || map.classes[tile] == (int)ZClass.Road) && HasDryRockSite(tx, ty))
                            gate.Add(tile);
                    }
                    if (gate.Count < 16 || !gate.Contains(Index(RoadGateX, y)) || !gate.Contains(Index(RoadGateX + 1, y + depth - 1))) continue;
                    int direct = depth + 4;
                    if (VehicleDetour(gate, RoadGateX, y - 2, y + depth + 2, direct + 4)) continue;
                    foreach (int tile in gate.OrderBy(tile => tile))
                    {
                        int x = tile % w, row = tile / w;
                        map.objects.Add(Item(7, 1, x, row - 2));
                        map.objects.Add(Item(7, 1, w - x - 1, h - row - 3));
                        reserved[tile] = reserved[Mirror(tile)] = true;
                    }
                    gateCenterY = y + depth / 2;
                    return true;
                }
                return false;
            }

            bool VehicleDetour(HashSet<int> gate, int x, int startY, int endY, int maxSteps)
            {
                int start = Index(x, startY), target = Index(x, endY);
                var seen = new HashSet<int> { start };
                var queue = new Queue<(int Tile, int Steps)>();
                queue.Enqueue((start, 0));
                while (queue.TryDequeue(out var step))
                {
                    if (step.Tile == target) return true;
                    if (step.Steps == maxSteps) continue;
                    foreach (int next in new[] { step.Tile - 1, step.Tile + 1, step.Tile - w, step.Tile + w })
                    {
                        if (next % w < 2 || next % w >= w - 2 || next / w < 2 || next / w >= h - 2 ||
                            !Clear(next) || !Clear(next + 1) || !Clear(next + w) || !Clear(next + w + 1) ||
                            !seen.Add(next)) continue;
                        queue.Enqueue((next, step.Steps + 1));
                    }
                }
                return false;

                bool Clear(int tile) => map.classes[tile] <= (int)ZClass.Road && !gate.Contains(tile);
            }

            bool PlaceFlagOnApproach(ZMapData.Zone zone, int x, int y)
            {
                for (int distance = 0; distance <= zone.w + zone.h; distance++)
                for (int ty = Math.Max(5, zone.y + 1); ty < Math.Min(cy - 1, zone.y + zone.h - 1); ty++)
                for (int tx = Math.Max(5, zone.x + 1); tx < Math.Min(w - 5, zone.x + zone.w - 1); tx++)
                {
                    if (Math.Abs(x - tx) + Math.Abs(y - ty) != distance) continue;
                    int cell = Index(tx, ty);
                    if (!FlagHasRockClearance(tx, ty) || !HasDryGround(tx, ty, 2, 2) ||
                        reserved[cell] || reserved[cell + 1] || reserved[cell + w] || reserved[cell + w + 1]) continue;
                    Keep(tx, ty, 2, 2);
                    return Pair(7, 0, tx, ty, 1, 1);
                }
                return false;
            }

            bool Island(int x, int y)
            {
                const int radiusX = 7, radiusY = 6;
                if (x < 4 + radiusX || x >= w - 4 - radiusX || y < 4 + radiusY || y >= cy - radiusY) return false;
                for (int dy = -radiusY; dy <= radiusY; dy++)
                for (int dx = -radiusX; dx <= radiusX; dx++)
                    if (Shape(dx, dy) <= 1 && reserved[Index(x + dx, y + dy)] && (dx != 0 || dy != 0))
                        return false;
                for (int dy = -radiusY; dy <= radiusY; dy++)
                for (int dx = -radiusX; dx <= radiusX; dx++)
                {
                    double shape = Shape(dx, dy);
                    if (shape > 1) continue;
                    int cell = Index(x + dx, y + dy);
                    map.classes[cell] = map.classes[Mirror(cell)] = (int)(shape <= .28 ? ZClass.Ground : ZClass.Water);
                    reserved[cell] = reserved[Mirror(cell)] = true;
                }
                return true;

                double Shape(int dx, int dy) =>
                    (double)(dx * dx) / (radiusX * radiusX) + (double)(dy * dy) / (radiusY * radiusY) +
                    .1 * Math.Sin((dx - dy + x) * .8);
            }

            bool HasDryRockSite(int x, int y) => HasDryGround(x - 2, y - 2, 5, 5);

            bool FlagHasRockClearance(int x, int y)
            {
                for (int dy = -2; dy <= 2; dy++)
                for (int dx = -2; dx <= 2; dx++)
                    if (map.ClassAt(x + dx, y + dy) == ZClass.Impassable) return false;
                return true;
            }

            void ReserveClearance(int x, int y, int width, int height, int margin)
            {
                for (int dy = -margin; dy < height + margin; dy++)
                for (int dx = -margin; dx < width + margin; dx++)
                {
                    int tile = Index(x + dx, y + dy);
                    reserved[tile] = reserved[Mirror(tile)] = true;
                    protectedClearance.Add(tile);
                    protectedClearance.Add(Mirror(tile));
                }
            }

            bool HasBuildingClearance(int x, int y, int width, int height)
            {
                for (int dy = -1; dy <= height; dy++)
                for (int dx = -1; dx <= width; dx++)
                    if (map.ClassAt(x + dx, y + dy) > ZClass.Road) return false;
                return !map.objects.Any(obj => obj.ot == 2 && (Overlaps(obj, x, y) || Overlaps(obj, w - x - width, h - y - height)));

                bool Overlaps(ZMapData.Obj obj, int bx, int by)
                {
                    var (bw, bh) = ZWorld.BuildingSize(obj.Type, obj.extra_links);
                    return obj.x < bx + width + 1 && obj.x + bw > bx - 1 &&
                        obj.y < by + height + 1 && obj.y + bh > by - 1;
                }
            }

            bool HasDryGround(int x, int y, int width, int height)
            {
                for (int dy = 0; dy < height; dy++)
                for (int dx = 0; dx < width; dx++)
                {
                    int cell = Index(x + dx, y + dy);
                    if (map.classes[cell] is (int)ZClass.Water or (int)ZClass.DeepWater || map.lava[cell] != 0)
                        return false;
                }
                return true;
            }

            void RockRidge(int x, int y, int start, int end)
            {
                int step = start < end ? 1 : -1;
                for (int dx = start; dx != end + step; dx += step)
                {
                    int tx = x + dx;
                    if (!CanRaise(tx, y)) break;
                    Raise(tx, y);
                    if (dx == start || dx == end) continue;
                    int shoulder = Math.Sin(tx * .63) > 0 ? 1 : -1;
                    if (CanRaise(tx, y + shoulder)) Raise(tx, y + shoulder);
                    if (Math.Abs(dx - start) > 1 && Math.Abs(dx - end) > 1 &&
                        CanRaise(tx, y - shoulder)) Raise(tx, y - shoulder);
                }

                bool CanRaise(int tx, int ty) => tx >= 3 && tx < w - 3 && ty >= 3 && ty < cy &&
                    !reserved[Index(tx, ty)] && map.classes[Index(tx, ty)] <= (int)ZClass.Road;
                void Raise(int tx, int ty)
                {
                    int cell = Index(tx, ty);
                    map.classes[cell] = map.classes[Mirror(cell)] = (int)ZClass.Impassable;
                    reserved[cell] = reserved[Mirror(cell)] = true;
                }
            }


            bool TryNear(int kind, int type, int x, int y, int width, int height, ZMapData.Zone zone = null,
                int tech = 1, bool roadside = false)
            {
                for (int distance = 0; distance <= 13; distance++)
                for (int dy = -distance; dy <= distance; dy++)
                for (int dx = -distance; dx <= distance; dx++)
                {
                    if (Math.Abs(dx) + Math.Abs(dy) != distance) continue;
                    int tx = x + dx, ty = y + dy;
                    if (tx < 3 || ty < 3 || tx + width >= w - 3 || ty + height >= cy) continue;
                    if (zone != null && (!Inside(zone, tx, ty) || !Inside(zone, tx + width - 1, ty + height - 1))) continue;
                    if (kind == 2 && !HasBuildingClearance(tx, ty, width, height)) continue;
                    if (kind == 7 && type == 0 && !FlagHasRockClearance(tx, ty)) continue;
                    if (roadside && !RoadFrontage(tx, ty)) continue;
                    bool free = true;
                    for (int j = ty; j < ty + height; j++)
                    for (int i = tx; i < tx + width; i++)
                        free &= !reserved[Index(i, j)] && map.classes[Index(i, j)] == (int)ZClass.Ground;
                    if (!free || !Pair(kind, type, tx, ty, width, height, tech: tech)) continue;
                    if (kind == 2) ReserveClearance(tx, ty, width, height, 1);
                    return true;
                }
                return false;

                bool RoadFrontage(int tx, int ty) =>
                    RoadPair(tx, ty - 1, 1) || RoadPair(tx, ty + height, 1) ||
                    RoadPair(tx - 1, ty, w) || RoadPair(tx + width, ty, w);
                bool RoadPair(int tx, int ty, int stride) =>
                    map.classes[Index(tx, ty)] == (int)ZClass.Road &&
                    map.classes[Index(tx, ty) + stride] == (int)ZClass.Road;
            }

            void BakeTileFallback()
            {
                // Generated grids use semantic classes. No native Zod atlas indices are required for V5.
                map.tiles = Array.Empty<int>();
            }

            internal bool CanReachObjectives(bool repair)
            {
                var blocked = new bool[w * h];
                foreach (var obj in map.objects)
                {
                    if (obj.kind == "map_item:rock")
                    {
                        blocked[Index(obj.x, obj.y + 2)] = true;
                        continue;
                    }
                    if (obj.ot != 2 || obj.Type.StartsWith("bridge_", StringComparison.Ordinal)) continue;
                    var (bw, bh) = ZWorld.BuildingSize(obj.Type, obj.extra_links);
                    for (int dy = 0; dy < bh; dy++)
                    for (int dx = 0; dx < bw; dx++)
                        blocked[Index(obj.x + dx, obj.y + dy)] = true;
                }
                var seen = new bool[w * h];
                var queue = new Queue<int>();
                int start = required[0];
                Scan();
                if (repair)
                {
                    foreach (int target in required.Skip(2).Where(index => index / w < cy))
                    {
                        if (Connected(target)) continue;
                        if (!OpenAccess(target)) return false;
                        Scan();
                    }
                }
                return required.All(Connected) && HasVariedObjectives();

                bool Connected(int i) => seen[i] || seen[i - 1] || seen[i - w] || seen[i - w - 1];
                void Scan()
                {
                    Array.Clear(seen, 0, seen.Length);
                    Visit(start);
                    while (queue.Count > 0)
                    {
                        int i = queue.Dequeue();
                        var (x, y) = (i % w, i / w);
                        if (x > 0) Visit(i - 1);
                        if (x + 1 < w) Visit(i + 1);
                        if (y > 0) Visit(i - w);
                        if (y + 1 < h) Visit(i + w);
                    }
                }

                bool OpenAccess(int target)
                {
                    // Carve the shortest viable two-tile approach around protected objects and terrain.
                    const int unused = int.MaxValue;
                    var costs = Enumerable.Repeat(unused, w * cy).ToArray();
                    var parent = Enumerable.Repeat(-1, costs.Length).ToArray();
                    var search = new LinkedList<int>();
                    foreach (int cell in new[] { target, target - 1, target - w, target - w - 1 }) Offer(cell, -1, 0);
                    while (search.Count > 0)
                    {
                        int cell = search.First.Value;
                        search.RemoveFirst();
                        if (seen[cell])
                        {
                            for (int step = cell; step >= 0; step = parent[step])
                            {
                                if (Dry(step) && Dry(step + 1) && Dry(step + w) && Dry(step + w + 1)) continue;
                                for (int dy = 0; dy < 2; dy++)
                                for (int dx = 0; dx < 2; dx++)
                                {
                                    int tile = step + dx + dy * w;
                                    if (!Dry(tile)) Keep(tile % w, tile / w, 1, 1);
                                }
                            }
                            return true;
                        }
                        foreach (int next in new[] { cell - 1, cell + 1, cell - w, cell + w }) Offer(next, cell, costs[cell]);
                    }
                    return false;

                    void Offer(int cell, int from, int cost)
                    {
                        int x = cell % w, y = cell / w;
                        if (x < 5 || x >= w - 6 || y < 5 || y >= cy - 3) return;
                        var cells = new[] { cell, cell + 1, cell + w, cell + w + 1 };
                        if (cells.Any(i => blocked[i] || !Dry(i) && (reserved[i] || map.lava[i] != 0))) return;
                        bool clear = cells.All(Dry);
                        int candidate = cost + (clear ? 0 : 1);
                        if (candidate > 10 || candidate >= costs[cell]) return;
                        costs[cell] = candidate;
                        parent[cell] = from;
                        if (clear) search.AddFirst(cell);
                        else search.AddLast(cell);
                    }
                }

                void Visit(int cell)
                {
                    if (seen[cell] || cell % w == w - 1 || cell / w == h - 1 ||
                        !Dry(cell) || !Dry(cell + 1) || !Dry(cell + w) || !Dry(cell + w + 1)) return;
                    seen[cell] = true;
                    queue.Enqueue(cell);
                }
                bool Dry(int cell) => !blocked[cell] && map.classes[cell] <= (int)ZClass.Road;
            }

            bool HasVariedObjectives()
            {
                var flags = map.objects.Where(obj => obj.kind == "map_item:flag").ToArray();
                if (flags.Length != map.zones.Count - 2 ||
                    map.objects.Count(obj => obj.kind == "building:vehicle_factory") < 2 ||
                    map.objects.Count(obj => obj.kind == "building:robot_factory") < 2) return false;
                var columns = flags.GroupBy(obj => obj.x).Where(group => group.Count() > 1).Select(group => group.Key).ToHashSet();
                var rows = flags.GroupBy(obj => obj.y).Where(group => group.Count() > 1).Select(group => group.Key).ToHashSet();
                return flags.Count(obj => columns.Contains(obj.x) && rows.Contains(obj.y)) <= flags.Length / 2;
            }
        }
    }
}

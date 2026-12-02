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
                    !layout.CanReachObjectives(attempt >= 12) || !layout.HasWorkingBridges()) continue;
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
            const int FortWidth = 10, ExitDepth = 6, BridgeSetback = 4, RoadGateX = 10;
            readonly Settings settings;
            readonly RandomSeed random;
            readonly ZMapData map;
            readonly bool[] reserved;
            readonly List<int> required = new List<int>();
            readonly HashSet<int> protectedClearance = new();
            readonly int w, h, cx, cy;
            readonly bool volcanic;
            readonly int cols, rows, axes, formations, width, wet, roads, cliffs, rockCount, bridgeMode;
            int fortX, fortY, botFortX, botFortY, mainRoadY;
            int RoadFloor => map.planet switch { "arctic" => 70, "jungle" => 80, "city" => 75, _ => 60 };
            int BridgeLength => 12 + wet * 4;
            int CentralBridgeColumn => cx - Math.Min(17, w / 7 + 2);
            int OuterBridgeColumn => cx - Math.Min(33, w / 4 + 1);
            int[] BridgeColumns(int left) => new[] { left, w - left - 4 };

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
                if (!MakeRoutes()) return null;
                AddObjectives();
                if (volcanic) AddLavaCrust();
                BakeTileFallback();
                return map;
            }

            void PaintRim()
            {
                for (int y = 0; y < cy; y++)
                for (int x = 0; x < w; x++)
                {
                    double rim = map.planet switch
                    {
                        "city" => 4,
                        "arctic" => 4.7 + 1.8 * Math.Sin((x + y) * .12),
                        "jungle" => 4.4 + 1.4 * Math.Sin((x + y) * .20) + .6 * Math.Sin((x - y) * .51),
                        "volcanic" => 5 + 2.0 * Math.Sin((x + y) * .22),
                        _ => 4.8 + 1.8 * Math.Sin((x + y) * .26)
                    };
                    if (Math.Min(Math.Min(x, w - 1 - x), y) >= (int)rim) continue;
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
                    3 => BridgeColumns(CentralBridgeColumn).Concat(BridgeColumns(OuterBridgeColumn)).ToArray(),
                    _ => BridgeColumns(CentralBridgeColumn)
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
                    Ellipse(cx - .5, cy - .5, w * ((bridgeMode == 3 ? .36 : .28) + wet * .025), 3 + wet * 2,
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
                    if (Math.Min(Math.Min(i, w - 1 - i), Math.Min(j, h - 1 - j)) < RoadGateX + 1) continue;
                    int cell = Index(i, j);
                    double dx = (i - x) / rx, dy = (j - y) / ry;
                    double edge = map.planet switch
                    {
                        "city" => 1,
                        "arctic" => 1 + .16 * Math.Sin(i * .21 + j * .12),
                        "jungle" => 1 + .18 * Math.Sin((i - j) * .45) + .09 * Math.Sin((i + j) * .79),
                        "volcanic" => 1 + .10 * Math.Sin(i * .31 + j * .37),
                        _ => 1 + .13 * Math.Sin((i - j) * .8)
                    };
                    double shape = map.planet == "city" ? Math.Pow(dx, 4) + Math.Pow(dy, 4) : dx * dx + dy * dy;
                    if (reserved[cell] || shape > edge) continue;
                    map.classes[cell] = map.classes[Mirror(cell)] = (int)terrain;
                    map.lava[cell] = map.lava[Mirror(cell)] = lava;
                }
            }

            bool MakeRoutes()
            {
                var bridges = new List<ZMapData.Obj>();
                if (bridgeMode >= 2)
                {
                    foreach (var central in BridgePairs(CentralBridgeColumn, bridgeMode >= 3))
                    {
                        if (bridgeMode == 3)
                        {
                            var outer = BridgePairs(OuterBridgeColumn, false)
                                .FirstOrDefault(pair => Math.Abs(pair[0].x - central[0].x) >= 7);
                            if (outer == null) continue;
                            bridges.AddRange(outer);
                        }
                        bridges.AddRange(central);
                        break;
                    }
                    if (bridges.Count == 0) return false;
                }
                foreach (var bridge in bridges)
                    ReserveClearance(bridge.x, bridge.y - 2, 4, bridge.extra_links + 9, 0);
                int gateX = fortX + 4, gateY = fortY + 12;
                int skirt = RoadGateX, crossY = Math.Min(cy - 7, gateY + 5);
                if (bridges.Count != 0) crossY = Math.Min(crossY, bridges.Min(bridge => bridge.y) - 2);
                mainRoadY = crossY;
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
                foreach (var bridge in bridges)
                {
                    map.objects.Add(bridge);
                    PaintBridgeDeck(bridge);
                    Road(bridge.x + 1, crossY, bridge.x + 1, bridge.y - 1);
                    if (bridge.health_percent == 0 && bridge.x < cx)
                        TryNear(4, 6, bridge.x - 5, bridge.y - 3, 2, 2);
                }
                AddRoadLinks(skirt, crossY);
                return true;
            }

            IEnumerable<ZMapData.Obj[]> BridgePairs(int preferred, bool destroyed)
            {
                foreach (int shift in new[] { 0, 1, -1, 2, -2, 3, -3, 4, -4, 5, -5, 6, -6, 7, -7, 8, -8 })
                {
                    int x = preferred + shift;
                    if (x < RoadGateX || x + 6 >= cx) continue;
                    int middle = cy - 1;
                    if (!WetRow(x, middle) || !WetRow(x, middle + 1)) continue;
                    int first = middle, last = middle + 1;
                    while (first > 4 && WetRow(x, first - 1)) first--;
                    while (last < h - 5 && WetRow(x, last + 1)) last++;
                    if (Enumerable.Range(first, last - first + 1).Count(row => WetAt(x - 1, row) && WetAt(x + 4, row)) < 4 ||
                        last - first + 3 > 34 ||
                        !DryLanding(x, first - 2) || !DryLanding(x, last + 1)) continue;
                    int length = last - first + 3;
                    int y = first - 1;
                    yield return new[] { Deck(x, y), Deck(w - x - 4, h - y - length) };

                    ZMapData.Obj Deck(int column, int row)
                    {
                        var bridge = Item(2, 6, column, row);
                        bridge.extra_links = length - 5;
                        bridge.health_percent = destroyed ? 0 : 100;
                        return bridge;
                    }
                }

                bool WetRow(int x, int row) => WetAt(x + 1, row) || WetAt(x + 2, row);
                bool DryLanding(int x, int row)
                {
                    for (int dy = 0; dy < 2; dy++)
                    for (int dx = -1; dx <= 4; dx++)
                        if (map.ClassAt(x + dx, row + dy) > ZClass.Road) return false;
                    return true;
                }
            }

            bool WetAt(int x, int y) => map.LavaAt(x, y) || map.ClassAt(x, y) is ZClass.Water or ZClass.DeepWater;

            void PaintBridgeDeck(ZMapData.Obj bridge)
            {
                for (int row = 0; row < bridge.extra_links + 5; row++)
                for (int lane = 0; lane < 4; lane++)
                {
                    int tile = Index(bridge.x + lane, bridge.y + row);
                    map.classes[tile] = (int)(lane is 1 or 2 ? ZClass.Road : ZClass.Impassable);
                    map.lava[tile] = 0;
                }
            }

            internal bool HasWorkingBridges()
            {
                foreach (var bridge in map.objects.Where(obj => obj.kind == "building:bridge_vert"))
                {
                    int length = bridge.extra_links + 5;
                    if (Enumerable.Range(1, length - 2).Count(row =>
                        WetAt(bridge.x - 1, bridge.y + row) && WetAt(bridge.x + 4, bridge.y + row)) < 4) return false;
                    foreach (int row in new[] { -1, 0, length - 1, length })
                    for (int lane = 1; lane <= 2; lane++)
                        if (map.ClassAt(bridge.x + lane, bridge.y + row) > ZClass.Road) return false;
                }
                return true;
            }

            void AddLavaCrust()
            {
                var hot = (int[])map.lava.Clone();
                bool Core(int tile) => hot[tile] == 2 && hot[tile - 1] == 2 && hot[tile + 1] == 2 &&
                    hot[tile - w] == 2 && hot[tile + w] == 2;
                for (int y = 2; y < h - 2; y++)
                for (int x = 2; x < w - 2; x++)
                {
                    int tile = Index(x, y);
                    if (hot[tile] == 2 && !Core(tile) &&
                        (Core(tile - 1) || Core(tile + 1) || Core(tile - w) || Core(tile + w)))
                        map.lava[tile] = 1;
                }
            }

            void AddRoadLinks(int skirt, int crossY)
            {
                int target = RoadFloor + roads * 10;
                var connectors = new List<int>();
                // Return each new road to the existing network. Shorter links can
                // serve one flank when a lake or ravine leaves no dry way across.
                var rows = Enumerable.Range(RoadGateX, cy - RoadGateX - 2).Where(row => Math.Abs(row - crossY) >= 8);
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
                    Road(a, crossY, a, row, false);
                    Road(a, row, b, row, false);
                    Road(b, row, b, crossY, false);
                    connectors.Add(row);
                }

                bool CanLink(int x, int start, int end) => RoadCells(x, start, x, end).All(CanPave);
                bool CanPave(int tile) => map.classes[tile] == (int)ZClass.Road ||
                    !reserved[tile] && map.classes[tile] == (int)ZClass.Ground;
            }

            void Road(int x, int y, int a, int b, bool shoulder = true)
            {
                foreach (int i in RoadCells(x, y, a, b))
                {
                    map.classes[i] = map.classes[Mirror(i)] = (int)ZClass.Road;
                    map.lava[i] = map.lava[Mirror(i)] = 0;
                    reserved[i] = reserved[Mirror(i)] = true;
                    if (!shoulder) continue;
                    int across = x == a ? 1 : w;
                    ClearShoulder(i - across);
                    ClearShoulder(i + across);
                }

                void ClearShoulder(int tile)
                {
                    if (reserved[tile] || map.classes[tile] <= (int)ZClass.Road) return;
                    map.classes[tile] = map.classes[Mirror(tile)] = (int)ZClass.Ground;
                    map.lava[tile] = map.lava[Mirror(tile)] = 0;
                    reserved[tile] = reserved[Mirror(tile)] = true;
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
                        if (tx >= RoadGateX && ty >= RoadGateX && tx < w - RoadGateX && ty < h - RoadGateX)
                            yield return Index(tx, ty);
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

                var rear = sectors.OrderBy(z => z.y).ThenByDescending(z => Math.Abs(z.x + z.w / 2 - cx)).ToArray();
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
                    if (i == 0 && !race && depots == 0)
                    {
                        var corner = rear.FirstOrDefault(zone => !usedFactoryZones.Contains(zone) &&
                            Math.Abs(zone.x + zone.w / 2 - cx) >= w / 4 && zone.y < cy / 2);
                        if (corner != null && TryNear(4, 1, corner.x + corner.w / 2, corner.y + corner.h / 2, 2, 2, corner)) continue;
                    }
                    int x = depots >= 3 || race ? cx - 8 + i * 3 : depots == 1 ? cx + 13 + i * 4 :
                        depots == 2 ? 18 + i % 2 * (w - 36) + i * 3 : 14 + random.Next(w - 28);
                    int y = depots >= 3 || race ? cy - 17 : depots == 2 ? cy - 23 : 10 + random.Next(cy - 20);
                    int type = 1 + random.Next(2);
                    if (depots < 3 || !TryNear(4, type, x, y, 2, 2, roadside: true))
                        TryNear(4, type, x, y, 2, 2);
                }
                for (int i = 0; i < grenadeCount; i++) TryNear(7, 2, 13 + random.Next(w - 26), cy - 5 - i * 4, 1, 1);
                bool gates = settings.gates >= 2 || settings.advanced && Mask(settings.openings, 2) ||
                    settings.gates == 0 && rockCount >= 2 && random.Next(3) != 0;
                int layers = settings.advanced && settings.gates == 3 ? 2 : 1;
                for (int layer = 0; gates && layer < layers && TryRoadGate(out var gate); layer++)
                {
                    if (neutralGuns > 0 && TryPlaceGuardGun(gate.X, gate.Y, 10, 12, 2)) neutralGuns--;
                }
                if (neutralGuns > 0 && random.Next(2) == 0)
                    foreach (var bridge in map.objects.Where(obj => obj.kind == "building:bridge_vert" &&
                        obj.health_percent > 0 && obj.x < cx).ToArray())
                    {
                        if (!TryPlaceGuardGun(bridge.x + 2, bridge.y - 1, 5, 7, 1)) continue;
                        neutralGuns--;
                        break;
                    }
                if (neutralGuns > 0 && random.Next(2) == 0)
                    foreach (var flag in map.objects.Where(obj => obj.kind == "map_item:flag" &&
                        obj.y < cy && Math.Abs(obj.x - cx) <= w / 4 && cy - obj.y < h / 4).ToArray())
                    {
                        if (!OzPortfolioMap.HasNarrowFlagApproach(map, flag.x, flag.y) ||
                            !TryPlaceGuardGun(flag.x, flag.y, 6, 8, 2)) continue;
                        neutralGuns--;
                        break;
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

            bool TryPlaceGuardGun(int targetX, int targetY, int minRange, int maxRange, int type)
            {
                for (int range = maxRange; range >= minRange; range--)
                for (int dy = -3; dy <= 3; dy++)
                foreach (int side in new[] { 1, -1 })
                {
                    int x = targetX + side * range - 1, y = targetY + dy - 1;
                    if (x < 6 || y < 5 || x + 3 >= w - 5 || y + 3 >= cy ||
                        range * range + dy * dy > maxRange * maxRange) continue;
                    int tile = Index(x, y);
                    var footprint = new[] { tile, tile + 1, tile + w, tile + w + 1 };
                    if (footprint.Any(i => reserved[i] || map.classes[i] != (int)ZClass.Ground)) continue;
                    if (!ClearGuardLane(x + 1, y + 1, targetX, targetY)) continue;
                    if (Pair(3, type, x, y, 2, 2)) return true;
                }
                return false;
            }

            bool ClearGuardLane(int x, int y, int targetX, int targetY)
            {
                int span = Math.Max(Math.Abs(targetX - x), Math.Abs(targetY - y));
                for (int i = 1; i < span; i++)
                {
                    int tx = x + (int)Math.Round((targetX - x) * i / (double)span);
                    int ty = y + (int)Math.Round((targetY - y) * i / (double)span);
                    if (map.ClassAt(tx, ty) > ZClass.Road) return false;
                }
                return true;
            }

            bool TryRoadGate(out (int X, int Y) center)
            {
                const int depth = 3;
                int bandWidth = 7 + width / 2;
                center = default;
                int approach = fortX + 4;
                int direction = Math.Sign(cx - approach);
                var crossCandidates = Enumerable.Range(7, 23).Select(offset => (X: approach + direction * offset, Y: mainRoadY, Vertical: false));
                var sideCandidates = Enumerable.Range(Math.Max(12, cy - 24), Math.Min(cy - depth - 1, cy - 4) - Math.Max(12, cy - 24) + 1)
                    .Reverse().Select(y => (X: RoadGateX, Y: y, Vertical: true));
                bool[] obstacles = null;
                int[] before = null, targets = null;
                foreach (var (x, y, vertical) in crossCandidates.Concat(sideCandidates))
                {
                    if (!Enumerable.Range(-3, depth + 7).All(step => IsRoad(step, 0) && IsRoad(step, 1))) continue;
                    var gate = new HashSet<int>();
                    for (int along = 0; along < depth; along++)
                    for (int across = -3; across < bandWidth - 3; across++)
                    {
                        var (tx, ty) = At(along, across);
                        if (tx < 4 || ty < 4 || tx >= w - 4 || ty >= cy - 2) continue;
                        int tile = Index(tx, ty);
                        if (!protectedClearance.Contains(tile) && map.classes[tile] <= (int)ZClass.Road &&
                            (!reserved[tile] || map.classes[tile] == (int)ZClass.Road) && HasDryRockSite(tx, ty))
                            gate.Add(tile);
                    }
                    if (gate.Count < 16 || !gate.Contains(Cell(0, 0)) || !gate.Contains(Cell(depth - 1, 1))) continue;
                    if (VehicleDetour(gate, Cell(-2, 0), Cell(depth + 2, 0), depth + 8)) continue;
                    if (before == null)
                    {
                        obstacles = OpeningObstacles();
                        before = OpeningDistances(obstacles, required[0]);
                        targets = required.Skip(2).Where(tile => Math.Abs(tile / w - cy) <= h / 5 && before[tile] >= 0)
                            .OrderBy(tile => before[tile]).Take(4).Append(required[1]).Where(tile => before[tile] >= 0).ToArray();
                    }
                    if (!DelaysOpening(gate, obstacles, before, targets)) continue;
                    foreach (int tile in gate.OrderBy(tile => tile))
                    {
                        int column = tile % w, row = tile / w;
                        map.objects.Add(Item(7, 1, column, row - 2));
                        map.objects.Add(Item(7, 1, w - column - 1, h - row - 3));
                        reserved[tile] = reserved[Mirror(tile)] = true;
                        protectedClearance.Add(tile);
                        protectedClearance.Add(Mirror(tile));
                    }
                    center = At(depth / 2, 0);
                    return true;

                    (int X, int Y) At(int along, int across) => vertical ? (x + across, y + along) : (x + along, y + across);
                    int Cell(int along, int across) { var (tx, ty) = At(along, across); return Index(tx, ty); }
                    bool IsRoad(int along, int across) { var (tx, ty) = At(along, across); return map.ClassAt(tx, ty) == ZClass.Road; }
                }
                return false;
            }

            bool[] OpeningObstacles()
            {
                var blocked = new bool[w * h];
                foreach (var obj in map.objects)
                {
                    if (obj.kind == "map_item:rock") blocked[Index(obj.x, obj.y + 2)] = true;
                    if (obj.ot != 2 || obj.Type.StartsWith("bridge_", StringComparison.Ordinal) && obj.health_percent > 0) continue;
                    var (bw, bh) = ZWorld.BuildingSize(obj.Type, obj.extra_links);
                    for (int dy = 0; dy < bh; dy++)
                    for (int dx = 0; dx < bw; dx++) blocked[Index(obj.x + dx, obj.y + dy)] = true;
                }
                return blocked;
            }

            bool DelaysOpening(HashSet<int> gate, bool[] obstacles, int[] before, int[] targets)
            {
                if (targets.Length == 0) return false;
                var blocked = (bool[])obstacles.Clone();
                foreach (int tile in gate) blocked[tile] = blocked[Mirror(tile)] = true;
                var after = OpeningDistances(blocked, required[0]);
                return targets.Any(tile => after[tile] < 0 || after[tile] - before[tile] >= 5);
            }

            int[] OpeningDistances(bool[] blocked, int start)
            {
                var distances = Enumerable.Repeat(-1, w * h).ToArray();
                var queue = new Queue<int>();
                distances[start] = 0;
                queue.Enqueue(start);
                while (queue.TryDequeue(out int tile))
                {
                    Visit(tile - 1); Visit(tile + 1); Visit(tile - w); Visit(tile + w);
                    void Visit(int next)
                    {
                        if (next < w || next >= w * (h - 1) || next % w >= w - 1 || distances[next] >= 0 ||
                            !Clear(next) || !Clear(next + 1) || !Clear(next + w) || !Clear(next + w + 1)) return;
                        distances[next] = distances[tile] + 1;
                        queue.Enqueue(next);
                    }
                }
                return distances;
                bool Clear(int cell) => map.classes[cell] <= (int)ZClass.Road && !blocked[cell];
            }

            bool VehicleDetour(HashSet<int> gate, int start, int target, int maxSteps)
            {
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

            bool HasDryRockSite(int x, int y) => x >= 3 && y >= 3 && x + 3 < w && y + 3 < h &&
                !NearFort(x, y, fortX, fortY) && !NearFort(x, y, botFortX, botFortY) && HasDryGround(x - 3, y - 3, 7, 7);

            bool NearFort(int x, int y, int fx, int fy) =>
                x >= fx - 4 && x < fx + FortWidth + 4 && y >= fy - 4 && y < fy + 16;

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

            bool HasBuildingClearance(int x, int y, int width, int height, int depth)
            {
                for (int dy = -depth; dy < height + depth; dy++)
                for (int dx = -1; dx <= width; dx++)
                    if (map.ClassAt(x + dx, y + dy) > ZClass.Road) return false;
                return !map.objects.Any(obj => obj.ot == 2 && (Overlaps(obj, x, y) || Overlaps(obj, w - x - width, h - y - height)));

                bool Overlaps(ZMapData.Obj obj, int bx, int by)
                {
                    var (bw, bh) = ZWorld.BuildingSize(obj.Type, obj.extra_links);
                    return obj.x < bx + width + 1 && obj.x + bw > bx - 1 &&
                        obj.y < by + height + depth && obj.y + bh > by - depth;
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
                    int clearance = kind == 2 && type == 3 ? 3 : 1;
                    if (kind == 2 && !HasBuildingClearance(tx, ty, width, height, clearance)) continue;
                    if (kind == 7 && type == 0 && !FlagHasRockClearance(tx, ty)) continue;
                    if (roadside && !RoadFrontage(tx, ty)) continue;
                    bool free = true;
                    for (int j = ty; j < ty + height; j++)
                    for (int i = tx; i < tx + width; i++)
                        free &= !reserved[Index(i, j)] && map.classes[Index(i, j)] == (int)ZClass.Ground;
                    if (!free || !Pair(kind, type, tx, ty, width, height, tech: tech)) continue;
                    if (kind == 2) ReserveClearance(tx, ty - clearance + 1, width, height + 2 * (clearance - 1), 1);
                    if (kind == 2 && type == 3)
                    {
                        required.Add(Index(tx + 2, ty + 6));
                        required.Add(Index(w - tx - width + 2, h - ty - height + 6));
                    }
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
                var blocked = OpeningObstacles();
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

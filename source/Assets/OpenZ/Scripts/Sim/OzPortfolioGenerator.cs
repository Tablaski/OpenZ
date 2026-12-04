// OpenZ-VK (GPL-3.0).
using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading;

namespace OpenZ.Sim
{
    internal static partial class OzPortfolioGenerator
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
            internal bool advanced, randomized;
            internal bool portfolioDraw, shoreYards, referenceJunctions;
            internal MainRoutes mainRoutes;
            internal Specialty specialty;
            internal Settings Copy() => (Settings)MemberwiseClone();
        }

        internal static bool KnownObject(ZMapData.Obj obj) =>
            obj.ot >= 2 && obj.ot < Types.Length && obj.oid >= 0 && obj.oid < Types[obj.ot].Length &&
            obj.kind == Categories[obj.ot] + ":" + Types[obj.ot][obj.oid];

        internal static OzPortfolioMap Generate(string seed, Settings settings, CancellationToken stop, bool fullyRandom = false,
            bool allowFlankOnly = false)
            => Generate(seed, settings, stop, fullyRandom, allowFlankOnly, null);

        static OzPortfolioMap Generate(string seed, Settings settings, CancellationToken stop, bool fullyRandom,
            bool allowFlankOnly, DrawOptions draw)
        {
            var draws = new RandomSeed(seed);
            var rejections = new Dictionary<string, int>();
            if (fullyRandom) settings = RandomSettings(draws);
            // Dense configured layouts have more constraints on dry territory frontage.
            // Keep their explicit settings and search more candidate foundations.
            int attemptLimit = draw != null ? draw.RequiresIslands || draw.Sectors == 2 ? 4608 : 3072 : fullyRandom ? 384 :
                settings.size >= 2 && settings.sectors == 2 ? 1200 : settings.planet == 2 ? 576 : 256;
            for (int attempt = 0; attempt < attemptLimit; attempt++)
            {
                stop.ThrowIfCancellationRequested();
                if (draw != null && attempt % 4 == 0)
                    settings = DrawSettings(draws, draw, attempt);
                else if (fullyRandom && attempt > 0 && attempt % 8 == 0)
                    settings = RandomSettings(draws, settings, newFootprint: attempt % 48 == 0,
                        widerSearch: attempt >= 192);
                var layout = new Layout(settings, new RandomSeed(seed + "/foundation/" + attempt / 8),
                    new RandomSeed(seed + "/layout/" + attempt), stop);
                var grid = layout.Build(allowFlankOnly);
                if (grid == null)
                {
                    rejections.TryGetValue(layout.Failure, out int rejected);
                    rejections[layout.Failure] = rejected + 1;
                    continue;
                }
                string hash = Digest(seed);
                string id = "PM" + hash.Substring(0, 20);
                var words = MapNames[grid.planet];
                int first = Convert.ToInt32(hash.Substring(20, 4), 16) % words.First.Length;
                int second = Convert.ToInt32(hash.Substring(24, 4), 16) % words.Second.Length;
                grid.file = id;
                return new OzPortfolioMap
                {
                    grid = grid, id = id, seed = seed, authoredPickups = true, generationStyle = layout.Style,
                    generationPlan = layout.Plan, generationFeature = layout.Feature,
                    generationReference = draw?.Reference?.Id,
                    cannonGuards = layout.CannonGuards(),
                    title = words.First[first] + " " + words.Second[second]
                };
            }
            string mostCommon = rejections.OrderByDescending(entry => entry.Value).First().Key;
            throw new InvalidOperationException("No fair layout matched these settings. Most candidates failed " + mostCommon + ".");
        }

        static Settings RandomSettings(RandomSeed random, Settings foundation = null, bool newFootprint = false,
            bool widerSearch = false)
        {
            int planet = foundation?.planet ?? random.Next(Planets.Length);
            int size = foundation == null || newFootprint ? widerSearch ? 1 + random.Next(3) : random.Next(4) : foundation.size;
            int shape = foundation == null || newFootprint ? 1 + random.Next(3) : foundation.shape;
            int crossing = Planets[planet] switch
            {
                "city" => random.Next(2) == 0 ? 2 : 4,
                "jungle" => random.Next(5) switch { 0 => 1, 1 => 2, _ => 4 },
                _ => new[] { 1, 2, 4 }[random.Next(3)]
            };
            return new Settings
            {
                advanced = true, randomized = true, planet = planet, size = size, shape = shape,
                forts = widerSearch ? 2 + random.Next(2) : 1 + random.Next(4),
                sectors = random.Next(size == 0 || widerSearch ? 2 : 3), axes = 1 + random.Next(31),
                bridges = crossing, openings = random.Next(16), territoryVariety = random.Next(3),
                wet = random.Next(3), wetPatterns = RandomWetPattern(random), roads = random.Next(3),
                route = random.Next(3), center = random.Next(3), infantry = random.Next(5) == 4 ? 1 : 0,
                guns = random.Next(4), vehicles = random.Next(4),
                depots = random.Next(5), grenades = random.Next(4), radars = random.Next(2),
                repairs = random.Next(3), factories = random.Next(3), infrastructure = random.Next(4),
                rocks = 2 + random.Next(3), cliffs = random.Next(3), formations = 1 + random.Next(7),
                passage = random.Next(3), gates = random.Next(4)
            };
        }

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

        sealed partial class Layout
        {
            const int FortWidth = 10, ExitDepth = 6, BridgeSetback = 4, RoadGateX = 10;
            readonly Settings settings;
            readonly RandomSeed random;
            readonly RandomSeed foundation;
            readonly CancellationToken stop;
            readonly ZMapData map;
            readonly bool[] reserved;
            readonly List<int> required = new List<int>();
            readonly HashSet<int> protectedClearance = new();
            readonly HashSet<ZMapData.Obj> islandFlags = new();
            readonly List<HashSet<int>> rockFormations = new();
            readonly List<(int Contact, ZMapData.Obj Grenades)> rockSupplies = new();
            readonly int w, h, cx, cy;
            readonly bool volcanic;
            bool randomizedSettings => settings.randomized;
            readonly int cols, rows, axes, formations, width, wet, roads, cliffs, rockCount, bridgeMode;
            int fortX, fortY, botFortX, botFortY, mainRoadY, sideRoad;
            internal string Failure { get; private set; }
            string territoryFailure;
            string populationFailure;
            int RoadFloor => map.planet switch { "arctic" => 450, "volcanic" => 550, "city" => 650, _ => 525 };
            int CrossWidth => transverseCrossings ? h : w;
            int CentralBridgeColumn => landform == Landform.FlankRiver ? w / 5 : CrossWidth / 2 - Math.Min(17, CrossWidth / 7 + 2);
            int OuterBridgeColumn => CrossWidth / 2 - Math.Min(39, CrossWidth / 4 + 5);

            bool HasEnoughRoads() => RoadTiles() * 10000 >= map.classes.Length * RoadFloor;
            int RoadTiles() => map.classes.Count(tile => tile == (int)ZClass.Road);

            internal Layout(Settings settings, RandomSeed foundation, RandomSeed random, CancellationToken stop)
            {
                this.settings = settings;
                this.foundation = foundation;
                this.random = random;
                this.stop = stop;
                string planet = Planets[settings.planet < 0 ? foundation.Next(Planets.Length) : settings.planet];
                volcanic = planet == "volcanic";
                int shape = settings.shape == 0 ? foundation.Next(3) : settings.shape - 1;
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
                bridgeMode = settings.bridges == 0
                    ? repairOpening ? 4 : mapBridgeMode(planet)
                    : settings.bridges;
                map = new ZMapData { planet = planet, width = w, height = h, aiMap = true, skirmish = true,
                    classes = new int[w * h], lava = new int[w * h], zones = new List<ZMapData.Zone>(),
                    objects = new List<ZMapData.Obj>() };
                reserved = new bool[w * h];

                int mapBridgeMode(string biome) => biome switch
                {
                    "city" => random.Next(2) == 0 ? 2 : 4,
                    "jungle" => random.Next(4) == 0 ? 2 : 4,
                    _ => new[] { 1, 2, 4 }[random.Next(3)]
                };
            }

            int Choice(int option, int count) => settings.advanced && option >= 0 ? option : random.Next(count);
            bool Mask(int mask, int bit) => (mask & 1 << bit) != 0;
            int Index(int x, int y) => x + y * w;
            int Mirror(int i) => map.classes.Length - 1 - i;
            static ZMapData.Obj Item(int kind, int type, int x, int y, string owner = "neutral", int tech = 1) =>
                new ZMapData.Obj { kind = Categories[kind] + ":" + Types[kind][type], ot = kind, oid = type, x = x, y = y,
                    owner = owner, blevel = tech - 1, health_percent = 100 };

            internal ZMapData Build(bool allowFlankOnly = false)
            {
                int spacing = settings.forts == 0 ? 1 + foundation.Next(4) : settings.forts;
                SelectPlan();
                PaintRim();
                if (!SetForts(spacing)) return Reject("fort placement");
                SelectCrossingSites();
                ReserveCentralGround();
                MakeTerrain();
                if (!MakeRoutes()) return Reject("the crossing or primary road plan");
                if (landform == Landform.JungleShelf && !DrawJungleShelf()) return Reject("a usable jungle plateau");
                if (!KeepConnectedTerrain()) return Reject("connected biome terrain");
                if (!HasCityCanalOutlets()) return Reject("contained canal outlets");
                if (volcanic) AddLavaCrust();
                if (!HasBiomeCoverage()) return Reject("biome terrain coverage");
                if (!CreateZones()) return Reject("territory or parallel-road clearance");
                if (!CompleteRoads()) return Reject("road coverage");
                if (!HasClearFortExits()) return Reject("fort exit clearance");
                if (!AddStartingRadar()) return Reject("the starting radar and its frontage");
                if (!PopulateTerritories()) return Reject(populationFailure ?? "objective placement");
                if (!TrimUnservedRoadEnds()) return Reject("roads serving a destination");
                if (!HasBiomeCoverage() || !HasIslandObjectives()) return Reject("playable island objectives");
                if (!CanReachObjectives()) return Reject("objective access");
                if (!HasTerritoryValue()) return Reject(territoryFailure);
                if (!HasSafeFortArtillery()) return Reject("fort artillery setbacks");
                PlanRockSites();
                AddRockFormations();
                if (!HasUsefulRockFormations()) return Reject("rock density or breach routes");
                if (!HasUsefulGuardGuns()) return Reject("clear access and fire lanes for neutral cannons");
                BakeTileFallback();
                if (!OzPortfolioMap.ValidGrid(map) || !CanReachObjectives()) return Reject("final objective access");
                if (!HasWorkingBridges()) return Reject("final crossing access");
                if (!HasTerritoryValue()) return Reject(territoryFailure);
                if (!HasServedFlanks()) return Reject("useful roads or objectives in peripheral ground");
                if (!HasMeaningfulWetTerrain()) return Reject("a gameplay role for each water or lava region");
                if (jungleCliffArt.Count != 0 && !TerrainChangesApproach(jungleCliffArt.Keys.ToHashSet()))
                    return Reject("an elevated route with a consequential flank detour");
                if (!allowFlankOnly && !HasActiveCenter()) return Reject("an active centre");
                if (settings.portfolioDraw && !ValidateSpecialty()) return Reject("the selected map specialty");
                return map;
            }

            ZMapData Reject(string reason)
            {
                Failure = reason;
                return null;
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

            bool CreateZones()
            {
                for (int attempt = 0; attempt < 9; attempt++)
                {
                    map.zones.Clear();
                    DrawTerritoryBoundaries(attempt);
                    if (UsableTerritoryRectangles() && FortsStayInOwnTerritories() && AlignTerritoriesWithRoads() &&
                        HasGroundForFlags()) return true;
                }
                return false;
            }

            bool HasGroundForFlags()
            {
                var fortZone = map.zones.First(zone => Inside(zone, fortX, fortY));
                foreach (var zone in map.zones.Where(OwnsNorthCopy))
                {
                    if (zone == fortZone) continue;
                    bool found = false;
                    for (int y = Math.Max(9, zone.y + 3); !found && y < Math.Min(cy, zone.y + zone.h - 3); y++)
                    for (int x = Math.Max(9, zone.x + 3); x < Math.Min(w - 9, zone.x + zone.w - 3); x++)
                    {
                        if (map.ClassAt(x, y) != ZClass.Ground || reserved[Index(x, y)] ||
                            !FlagSite(zone, x, y) || !FlagHasRockClearance(x, y)) continue;
                        found = true;
                        break;
                    }
                    if (!found) return false;
                }
                return true;
            }

            void DrawTerritoryBoundaries(int attempt)
            {
                int variation = settings.advanced ? settings.territoryVariety : random.Next(3);
                if (attempt > 0) variation = Math.Max(variation, 1 + attempt % 3);
                int[] edges = Boundaries(h, rows, variation);
                var vertical = Enumerable.Range(0, rows / 2)
                    .Select(_ => Boundaries(w, cols, variation)).ToArray();
                for (int i = 1; i < edges.Length / 2; i++)
                {
                    if (edges[i] < fortY || edges[i] > fortY + 12) continue;
                    edges[i] = edges[i] - fortY <= fortY + 12 - edges[i] ? fortY - 1 : fortY + 13;
                    edges[rows - i] = h - edges[i];
                }
                int fortRow = Array.FindLastIndex(edges, edge => edge <= fortY);
                int[] fortEdges = vertical[fortRow];
                for (int i = 1; i < cols; i++)
                {
                    if (fortEdges[i] < fortX || fortEdges[i] > fortX + FortWidth) continue;
                    fortEdges[i] = fortEdges[i] - fortX <= fortX + FortWidth - fortEdges[i] ? fortX - 1 : fortX + FortWidth + 1;
                }
                int centreDepth = ReserveCentralSector(edges);
                for (int y = 0; y < rows; y++)
                {
                    int[] xs = y < rows / 2 ? vertical[y] : vertical[rows - 1 - y];
                    for (int x = 0; x < cols; x++)
                    {
                        int left = y < rows / 2 ? xs[x] : w - xs[cols - x];
                        int right = y < rows / 2 ? xs[x + 1] : w - xs[cols - x - 1];
                        int top = edges[y] + (y == rows / 2 ? centreDepth : 0);
                        int bottom = edges[y + 1] - (y == rows / 2 - 1 ? centreDepth : 0);
                        map.zones.Add(new ZMapData.Zone { x = left, y = top, w = right - left, h = bottom - top });
                    }
                }
                if (centreDepth == 0) return;
                int side = w / 3;
                centralSector = new ZMapData.Zone { x = side, y = cy - centreDepth, w = w - 2 * side, h = 2 * centreDepth };
                map.zones.Add(centralSector);
                map.zones.Add(new ZMapData.Zone { x = 0, y = centralSector.y, w = side, h = centralSector.h });
                map.zones.Add(new ZMapData.Zone { x = w - side, y = centralSector.y, w = side, h = centralSector.h });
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
                int chosenTech = 1 + foundation.Next(6);
                double ratio = new[] { .29, .46, .64, .79 }[spacing - 1];
                double desired = Math.Sqrt(w * w + h * h) * (ratio + (foundation.Next(9) - 4) * .006);
                bool west = foundation.Next(2) == 0;
                int targetX = spacing == 4 ? w / 8 : cx - 5 - w * foundation.Next(6) / 16;
                if (!west) targetX = w - targetX - 10;
                double best = double.MaxValue;
                for (int y = 7; y <= cy - 19; y++)
                for (int x = 8; x <= w - 18; x++)
                {
                    int dx = w - 2 * x - 10, dy = h - 2 * y - 12;
                    if (InJunction(new Footprint(x, y, FortWidth, 12))) continue;
                    if (settings.portfolioDraw && UsesIslandHubs && FortBlocksIslandApproach(x, y)) continue;
                    double score = Math.Abs(desired - Math.Sqrt(dx * dx + dy * dy)) + .85 * Math.Abs(x - targetX);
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
                    for (int dy = 0; dy < depth; dy++)
                    for (int dx = 0; dx < FortWidth; dx++)
                        if (map.ClassAt(x + dx, y + dy) == ZClass.Road) return false;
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
                if (!owned && (kind == 3 || kind == 4 && type != 6) &&
                    !EquipmentAwayFromIslandBanks(x, y, width, height)) return false;
                Keep(x, y, width, height);
                bool rock = kind == 7 && type == 1;
                map.objects.Add(Item(kind, type, x, rock ? y - 2 : y, owned ? "blue" : "neutral", tech));
                map.objects.Add(Item(kind, type, w - x - width, h - y - height - (rock ? 2 : 0), owned ? "red" : "neutral", tech));
                return true;
            }

            void MakeTerrain()
            {
                int patterns = settings.advanced ? settings.wetPatterns : 1 + random.Next(7);
                bool pools = Mask(patterns, 0);
                bool channel = patterns == 0 || Mask(patterns, 1) || Mask(patterns, 2) ||
                    bridgeMode >= 2 || Mask(axes, 2) || map.planet is "arctic" or "jungle" || volcanic;
                ZClass wetClass = volcanic ? ZClass.Impassable : ZClass.Water;
                int hot = volcanic ? 2 : 0;
                int basin = map.planet switch { "arctic" => Math.Max(5, h / 18), "jungle" => 3, "desert" => 0, _ => 2 };
                if (UsesFlankWater) DrawDesertFlankWater();
                else if (channel)
                {
                    if (UsesIslandHubs)
                        DrawIslandChain();
                    else if (landform == Landform.LavaTongues)
                        DrawLavaTongues();
                    else if (landform is Landform.InlandCanal or Landform.InlandLava)
                        DrawInlandChannel(wetClass, hot);
                    else if ((map.planet == "city" || volcanic) && bridgeMode >= 2 || landform == Landform.MarshReach)
                        DrawThroughChannel(wetClass, hot);
                    else if (map.planet == "arctic" && bridgeMode == 1)
                    {
                        if (rows == 6)
                        {
                            // Narrow lakes follow inter-sector seams, leaving usable land
                            // on either bank for flags and the routes between them.
                            Ellipse(cx + w / 6, cy - 1, w * .103, h * .36, wetClass);
                        }
                        else
                            Ellipse(cx + w * .23, cy - 6, w * .19, h * .19, wetClass);
                    }
                    else if (transverseCrossings)
                        Ellipse(cx - .5, cy - .5, 5 + wet + basin, h * (.31 + .025 * wet), wetClass, hot);
                    else
                        Ellipse(cx - .5, cy - .5, w * ((bridgeMode >= 3 ? .36 : .31) + wet * .025),
                            3 + wet * 2 + basin, wetClass, hot);
                }
                if (!volcanic && !UsesIslandHubs && !UsesFlankWater && landform != Landform.MarshReach &&
                    (pools || !channel) && (map.planet != "city" || bridgeMode == 1))
                    Ellipse(17 + random.Next(w - 34), 9 + random.Next(cy - 17),
                        8 + wet * 2 + basin, 5 + wet * 2, wetClass, hot);
                if (map.planet == "arctic" && bridgeMode >= 2 && !UsesIslandHubs)
                    Ellipse(cx + w * .18, cy * .56, w * .22, h * .11, wetClass);
                if (landform == Landform.MarshIslets)
                {
                    int side = fortX + 5 < cx ? 1 : -1;
                    Ellipse(cx + side * w * .20, cy - h * .12, 12 + wet, 8 + wet, wetClass);
                }
                bool narrowArcticLakes = map.planet == "arctic" && bridgeMode == 1 && rows == 6;
                if (!volcanic && !UsesIslandHubs && !UsesFlankWater &&
                    landform is not (Landform.InlandCanal or Landform.MarshReach) && !narrowArcticLakes &&
                    (Mask(patterns, 2) || landform == Landform.Branches))
                {
                    int branchX = cx + (random.Next(2) == 0 ? -1 : 1) * (w / 7 + random.Next(6));
                    Ellipse(branchX, cy - 7, 9 + wet, 8 + wet * 2, wetClass, hot);
                    if (map.planet is "arctic" or "city" or "volcanic")
                        Ellipse(branchX, cy - 11, 12, 4 + wet, wetClass, hot);
                }
                for (int i = 0; i < cliffs * 2 + 1; i++)
                {
                    int x = 14 + random.Next(w - 28), y = 12 + random.Next(cy - 20);
                    int rx = Mask(formations, 0) ? 11 : 4 + cliffs * 2;
                    Ellipse(x, y, rx, Mask(formations, 1) ? 2 : 5, ZClass.Impassable);
                }
                if (map.planet == "jungle" && Mask(formations, 2))
                    Ellipse(cx + w / 6, cy - 8 - random.Next(6), w / 9, 3, ZClass.Impassable);
                if (map.planet == "arctic") FreezeShore();
            }

            void DrawDesertFlankWater()
            {
                if (landform != Landform.FlankRiver)
                {
                    int x = fortX + FortWidth / 2 < cx ? w * 4 / 5 : w / 5;
                    int y = Math.Clamp(h * 3 / 10 + random.Next(9) - 4, 17, cy - 11);
                    Ellipse(x, y, 10 + 3 * wet + (landform == Landform.OasisIslets ? 3 : 0), 7 + wet, ZClass.Water);
                    return;
                }
                int left = w / 9, right = w * 4 / 9;
                int phase = random.Next(7);
                for (int x = left; x <= right; x++)
                {
                    double t = (double)(x - left) / (right - left);
                    int centre = h / 3 + (int)Math.Round(5 * Math.Sin(t * 6 + phase));
                    int radius = 3 + (int)Math.Round(Math.Sin(t * Math.PI) * (3 + wet));
                    for (int y = centre - radius; y <= centre + radius; y++)
                    {
                        int tile = Index(x, y);
                        if (!reserved[tile])
                            map.classes[tile] = map.classes[Mirror(tile)] = (int)ZClass.Water;
                    }
                }
            }

            void ReserveCentralGround()
            {
                if (bridgeMode != 1) return;
                int room = Choice(settings.center, 3);
                if (Mask(axes, 0) && (!settings.advanced || settings.route != 2))
                    Keep(cx - 3 - room * 2, cy - 4 - room * 2, 6 + room * 4, 8 + room * 4);
                if (WantsCentralSector) Keep(cx - 5, cy - 4, 10, 8);
            }

            void DrawLavaTongues()
            {
                int left = w / 7, length = w * 5 / 8;
                double phase = random.Next(20) * .3;
                for (int step = 0; step < length; step++)
                {
                    double t = (double)step / (length - 1);
                    int x = left + step;
                    double centre = cy - 8 - h * .16 * (1 - t) + 5 * Math.Sin(t * 7 + phase);
                    double radius = (.45 + .55 * Math.Sin(Math.PI * t)) *
                        (6 + wet + h * .035 + 2.2 * Math.Sin(t * 13 + phase));
                    for (int y = (int)(centre - radius); y <= centre + radius; y++) PaintLava(x, y);
                    if (t is < .22 or > .65) continue;
                    double branch = centre - (t - .22) * h * .46;
                    double branchWidth = 2.5 * (1 - (t - .22) / .43);
                    for (int y = (int)(branch - branchWidth); y <= branch + branchWidth; y++) PaintLava(x, y);
                }

                void PaintLava(int x, int y)
                {
                    int tile = Index(x, y);
                    if (reserved[tile] || reserved[Mirror(tile)]) return;
                    map.classes[tile] = map.classes[Mirror(tile)] = (int)ZClass.Impassable;
                    map.lava[tile] = map.lava[Mirror(tile)] = 2;
                }
            }

            void DrawThroughChannel(ZClass terrain, int heat)
            {
                int length = transverseCrossings ? h : w;
                int midLine = (transverseCrossings ? w : h) / 2;
                int depth = volcanic ? Math.Max(5, h / 16) : 5 + wet;
                double phase = random.Next(20) * .3;
                int amplitude = axis == Axis.Offset ? 6 + wet : 3 + wet;
                for (int along = 0; along < length / 2; along++)
                {
                    double t = (double)along / (length / 2 - 1);
                    int offset = volcanic ? (int)Math.Round(amplitude * Math.Sin(t * 7 + phase) * (1 - t)) :
                        landform == Landform.MarshReach ? (int)Math.Round((amplitude + 5) * Math.Sin(t * 6 + phase) * (1 - t)) :
                        along < length / 4 ? amplitude : 0;
                    int radius = volcanic
                        ? Math.Max(2, (int)Math.Round(Math.Min(1, .27 + along * .13) *
                            (depth + (1 - t) * (2 + 2.8 * Math.Sin(t * 12 + phase)))))
                        : Math.Min(depth + (landform == Landform.MarshReach ? (int)(3 * Math.Sin(t * Math.PI)) : 0),
                            1 + along / 2);
                    for (int across = midLine - radius + offset; across <= midLine + radius - 1 + offset; across++)
                        if (transverseCrossings) Paint(across, along);
                        else Paint(along, across);
                }

                void Paint(int x, int y)
                {
                    int tile = Index(x, y), mirror = Mirror(tile);
                    if (protectedClearance.Contains(tile) || protectedClearance.Contains(mirror)) return;
                    map.classes[tile] = map.classes[mirror] = (int)terrain;
                    map.lava[tile] = map.lava[mirror] = heat;
                    reserved[tile] = reserved[mirror] = false;
                }
            }

            void DrawInlandChannel(ZClass terrain, int heat)
            {
                int start = w / 6, end = w - start;
                int amplitude = axis == Axis.Offset ? 6 : 3;
                double phase = random.Next(20) * .3;
                for (int x = start; x < end; x++)
                {
                    double t = (double)(x - start) / (end - start - 1);
                    int centre = cy + (int)Math.Round(amplitude * Math.Sin(t * 7 + phase));
                    int depth = volcanic
                        ? Math.Max(3, (int)Math.Round((h * .105 + wet) * (.55 + .45 * Math.Sin(Math.PI * t)) + 2 * Math.Sin(t * 15 + phase)))
                        : 5 + wet + (t is > .28 and < .47 ? 3 : 0);
                    for (int y = centre - depth; y <= centre + depth; y++)
                    {
                        int tile = Index(x, y), opposite = Mirror(tile);
                        if (reserved[tile] || reserved[opposite]) continue;
                        map.classes[tile] = map.classes[opposite] = (int)terrain;
                        map.lava[tile] = map.lava[opposite] = heat;
                    }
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
                    if (reserved[cell] || shape > edge || islandHubs.Any(hub => hub.Contains(i, j)) ||
                        terrain == ZClass.Impassable && lava == 0 && IsWetTile(cell)) continue;
                    map.classes[cell] = map.classes[Mirror(cell)] = (int)terrain;
                    map.lava[cell] = map.lava[Mirror(cell)] = lava;
                }
            }

            bool MakeRoutes()
            {
                var bridges = new List<ZMapData.Obj>();
                if (UsesIslandHubs)
                {
                    if (!PlanIslandDecks(bridges)) return false;
                }
                else if (bridgeMode >= 2)
                {
                    foreach (var central in BridgePairs(CentralBridgeColumn, bridgeMode >= 3))
                    {
                        bool extraCrossing = bridgeMode == 3 || composition is Composition.Confluence or Composition.Repair ||
                            Mask(axes, 2) && Mask(axes, 4);
                        if (extraCrossing)
                        {
                            var outer = BridgePairs(OuterBridgeColumn, bridgeMode == 4)
                                .FirstOrDefault(pair => Math.Abs(transverseCrossings ? pair[0].y - central[0].y : pair[0].x - central[0].x) >= 18);
                            if (outer == null && bridgeMode == 3) continue;
                            if (outer != null) bridges.AddRange(outer);
                        }
                        bridges.AddRange(central);
                        break;
                    }
                    if (bridges.Count == 0) return false;
                }
                foreach (var bridge in bridges)
                {
                    var box = Bounds(bridge);
                    ReserveClearance(box.X, box.Y, box.W, box.H, 0);
                    foreach (var mouth in BridgeMouths(bridge))
                    {
                        Keep(mouth.X, mouth.Y, mouth.W, mouth.H);
                        ReserveClearance(mouth.X, mouth.Y, mouth.W, mouth.H, 0);
                    }
                }
                int gateX = fortX + 4, gateY = fortY + 12;
                int inset = RoadGateX + (Mask(axes, 3) ? 0 : random.Next(5));
                int skirt = random.Next(2) == 0 ? inset : w - inset - 2;
                sideRoad = skirt;
                int crossY = Math.Min(cy - 7, gateY + 4 + random.Next(5));
                if (transverseCrossings) crossY = bridges.Min(bridge => bridge.y) + 1;
                if (bridges.Count != 0 && !transverseCrossings)
                    crossY = Math.Min(crossY, bridges.Min(bridge => bridge.y) - 2);
                if (!transverseCrossings && bridgeMode >= 2 && (volcanic || map.planet == "city"))
                    while (crossY >= RoadGateX && Enumerable.Range(RoadGateX, w - 2 * RoadGateX - 1).Any(x =>
                        WetAt(x, crossY) || WetAt(x, crossY + 1))) crossY--;
                if (crossY < RoadGateX) return false;
                mainRoadY = crossY;
                int distributorX = gateX;
                if (crossY < gateY)
                {
                    distributorX = Math.Abs(fortX - skirt) < Math.Abs(fortX + FortWidth - skirt) ? fortX - 4 : fortX + FortWidth + 3;
                    if (distributorX < RoadGateX || distributorX > w - RoadGateX - 2)
                        distributorX = distributorX < RoadGateX ? fortX + FortWidth + 3 : fortX - 4;
                    int bendY = gateY + 2;
                    Road(gateX, gateY, gateX, bendY);
                    Road(gateX, bendY, distributorX, bendY);
                    Road(distributorX, bendY, distributorX, crossY);
                }
                else Road(gateX, gateY, gateX, crossY);
                Road(skirt, crossY, distributorX, crossY);
                int hinge = cy - 1;
                int flank = axis == Axis.Offset ? skirt + Math.Sign(cx - skirt) * 9 : skirt;
                if (bridges.Count == 0 || bridges.All(bridge => bridge.health_percent == 0))
                {
                    Road(skirt, crossY, skirt, hinge);
                    if (flank != skirt) Road(skirt, hinge, flank, hinge);
                    Road(flank, hinge, flank, h - 2 - crossY);
                    Road(flank, h - 2 - crossY, w - 2 - distributorX, h - 2 - crossY);
                }
                if (transverseCrossings)
                {
                    Road(skirt, crossY, skirt, h - 2 - crossY);
                    Road(Math.Clamp(w - 2 - skirt, RoadGateX, w - RoadGateX - 2), crossY,
                        Math.Clamp(w - 2 - skirt, RoadGateX, w - RoadGateX - 2), h - 2 - crossY);
                }
                if (!transverseCrossings && (composition != Composition.Flanks || bridges.Count != 0))
                {
                    int farBank = w - 2 - skirt;
                    if (links == Links.Elbows && !transverseCrossings &&
                        TryDryRoad(RoadCells(distributorX, crossY, (distributorX + farBank) / 2, crossY)
                            .Concat(RoadCells((distributorX + farBank) / 2, crossY, (distributorX + farBank) / 2, crossY - 5))
                            .Concat(RoadCells((distributorX + farBank) / 2, crossY - 5, farBank, crossY - 5))))
                        Road(farBank, crossY - 5, farBank, crossY);
                    else
                        Road(distributorX, crossY, farBank, crossY);
                }
                if (WantsCentralSector && bridgeMode == 1)
                {
                    // Opposed approaches stop before the shared capture ground.
                    Road(cx - 1, crossY, cx - 1, cy - 5);
                }
                else if (bridgeMode == 1 && (!settings.advanced || settings.route != 2) &&
                    (roads > 0 || Mask(axes, 0) || Mask(axes, 1) || settings.route == 1))
                {
                    int column = axis == Axis.Offset ? cx + (skirt < cx ? 6 : -8) : cx - 1;
                    Road(column, crossY, column, cy - 1);
                    Road(column, cy - 1, w - column - 2, cy - 1);
                }
                foreach (var bridge in bridges)
                {
                    map.objects.Add(bridge);
                    PaintBridgeDeck(bridge);
                }
                foreach (var bridge in bridges)
                {
                    if (bridge.oid == 6)
                    {
                        if (!UsesIslandHubs || bridge.y < cy)
                            Road(bridge.x + 1, crossY, bridge.x + 1, bridge.y - 1);
                    }
                    else if (bridge.y < cy && !UsesIslandHubs)
                    {
                        int y = bridge.y + 1;
                        int west = Math.Min(skirt, w - skirt - 2), east = w - west - 2;
                        Road(west, y, bridge.x, y);
                        Road(bridge.x + bridge.extra_links + 4, y, east, y);
                        if (y != crossY)
                        {
                            Road(west, crossY, west, y);
                            Road(east, crossY, east, y);
                        }
                    }
                }
                if (UsesIslandHubs) PaveIslandLinks();
                return true;
            }

            IEnumerable<ZMapData.Obj[]> BridgePairs(int preferred, bool destroyed)
            {
                int across = CrossWidth, along = transverseCrossings ? w : h;
                int centre = landform == Landform.FlankRiver ? h / 3 : along / 2;
                foreach (int shift in new[] { 0, 1, -1, 2, -2, 3, -3, 4, -4, 5, -5, 6, -6, 7, -7, 8, -8 })
                {
                    int x = preferred + shift;
                    if (x < RoadGateX || x + 6 >= across / 2) continue;
                    int middle = centre - 1;
                    if (!WetRow(x, middle) || !WetRow(x, middle + 1)) continue;
                    int first = middle, last = middle + 1;
                    while (first > 4 && WetRow(x, first - 1)) first--;
                    while (last < along - 5 && WetRow(x, last + 1)) last++;
                    if (Enumerable.Range(first, last - first + 1).Count(row => Wet(x - 1, row) && Wet(x + 4, row)) < 4 ||
                        last - first + 3 > 34 || first < LandingDepth + 4 || last + LandingDepth >= along - 3) continue;
                    int length = last - first + 3;
                    int y = first - 1;
                    int otherX = across - x - 4, otherY = along - y - length;
                    var firstDeck = Deck(x, y);
                    var secondDeck = Deck(otherX, otherY);
                    if (otherX - x < 18 || HitsFort(firstDeck) || HitsFort(secondDeck) ||
                        BridgeMouths(firstDeck).Concat(BridgeMouths(secondDeck)).Any(mouth =>
                            map.objects.Any(o => mouth.Intersects(Bounds(o))))) continue;
                    yield return new[] { firstDeck, secondDeck };

                    bool HitsFort(ZMapData.Obj bridge)
                    {
                        var box = Bounds(bridge);
                        return BridgeConflicts(box.X, box.Y, box.W, box.H, fortX, fortY, 12, fortY + 12) ||
                            BridgeConflicts(box.X, box.Y, box.W, box.H, botFortX, botFortY, 11, botFortY - ExitDepth);
                    }

                    ZMapData.Obj Deck(int column, int row)
                    {
                        var bridge = transverseCrossings ? Item(2, 7, row, column) : Item(2, 6, column, row);
                        bridge.extra_links = length - 5;
                        bridge.health_percent = destroyed ? 0 : 100;
                        return bridge;
                    }
                }

                bool Wet(int column, int row) => transverseCrossings ? WetAt(row, column) : WetAt(column, row);
                bool WetRow(int x, int row) => Wet(x + 1, row) || Wet(x + 2, row);
            }

            bool WetAt(int x, int y) => map.LavaAt(x, y) || map.ClassAt(x, y) is ZClass.Water or ZClass.DeepWater;

            void PaintBridgeDeck(ZMapData.Obj bridge)
            {
                for (int row = 0; row < bridge.extra_links + 5; row++)
                for (int lane = 0; lane < 4; lane++)
                {
                    int tile = DeckTile(bridge, lane, row);
                    map.classes[tile] = (int)(lane is 1 or 2 ? ZClass.Road : ZClass.Impassable);
                    map.lava[tile] = 0;
                }
            }

            int DeckTile(ZMapData.Obj bridge, int lane, int row) => bridge.oid == 6 ?
                Index(bridge.x + lane, bridge.y + row) : Index(bridge.x + row, bridge.y + lane);

            internal bool HasWorkingBridges()
            {
                var bridges = Bridges.ToArray();
                if (bridges.Length == 0) return true;
                var opening = OpeningObstacles();
                foreach (var bridge in bridges)
                {
                    int length = bridge.extra_links + 5;
                    if (Enumerable.Range(1, length - 2).Count(row =>
                        (map.classes[DeckTile(bridge, -1, row)] is (int)ZClass.Water or (int)ZClass.DeepWater ||
                         map.lava[DeckTile(bridge, -1, row)] > 0) &&
                        (map.classes[DeckTile(bridge, 4, row)] is (int)ZClass.Water or (int)ZClass.DeepWater ||
                         map.lava[DeckTile(bridge, 4, row)] > 0)) < 4) return false;
                    foreach (int row in new[] { -4, -3, -2, -1, 0, length - 1, length, length + 1, length + 2, length + 3 })
                    for (int lane = 1; lane <= 2; lane++)
                        if (map.classes[DeckTile(bridge, lane, row)] > (int)ZClass.Road) return false;
                    if (BridgeMouths(bridge).Any(mouth => map.objects.Any(o => o != bridge && mouth.Intersects(Bounds(o)))))
                        return false;
                    var changed = (bool[])opening.Clone();
                    bool ruined = bridge.health_percent == 0;
                    for (int row = 0; row < length; row++)
                    for (int lane = 1; lane <= 2; lane++)
                        changed[DeckTile(bridge, lane, row)] = !ruined;
                    int from = DeckTile(bridge, 1, -2);
                    int to = DeckTile(bridge, 1, length);
                    int open = OpeningDistances(ruined ? changed : opening, from)[to];
                    int closed = OpeningDistances(ruined ? opening : changed, from)[to];
                    if (open < 0 || closed >= 0 && closed - open < 8) return false;
                    if (!ruined && (OpeningDistances(changed, required[0])[required[1]] < 0 ||
                        !LateralBanksAreBalanced(bridge, changed, from, to))) return false;
                    if (ruined && !HasRepairCrane(bridge, opening, from, to)) return false;
                }
                if (bridges.All(bridge => bridge.health_percent == 0))
                {
                    int driveable = 0;
                    for (int y = 0; y < h - 1; y++)
                    for (int x = 0; x < w - 1; x++)
                    {
                        int tile = Index(x, y);
                        if (Dry(tile) && Dry(tile + 1) && Dry(tile + w) && Dry(tile + w + 1)) driveable++;
                    }
                    foreach (int start in required.Take(2))
                        if (OpeningDistances(opening, start).Count(cost => cost >= 0) * 5 < driveable * 3) return false;
                    bool Dry(int tile) => !opening[tile] && map.classes[tile] <= (int)ZClass.Road;
                }
                return true;
            }

            bool HasRepairCrane(ZMapData.Obj bridge, bool[] opening, int from, int to)
            {
                var span = Bounds(bridge);
                bool nearFort = required.Take(2).Any(tile => span.DistanceSquared(tile % w, tile / w) <= 16 * 16);
                int reach = (nearFort ? 24 : 14) * 5;
                foreach (var crane in map.objects.Where(o => o.ot == 4 && o.oid == 6 &&
                    span.DistanceSquared(o.x, o.y) <= (reach / 3) * (reach / 3)))
                {
                    var travel = TravelDistances(opening, new[] { Index(crane.x, crane.y) }, weighted: true);
                    if (travel[from] is >= 0 && travel[from] <= reach || travel[to] is >= 0 && travel[to] <= reach) return true;
                }
                return false;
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

            bool CompleteRoads()
            {
                int skirt = RoadGateX, crossY = mainRoadY;
                int target = RoadFloor + roads * 85 + (rows == 6 ? 160 : 0);
                var connectors = new List<int>();
                if (transverseCrossings)
                {
                    // The transverse decks join two banks. Give each bank its own rear distributor.
                    foreach (int side in new[] { sideRoad, w - sideRoad - 2 })
                    {
                        int direction = Math.Sign(cx - side);
                        int end = side + direction * w / 4;
                        var rearRows = Enumerable.Range(RoadGateX, Math.Max(0, crossY - RoadGateX - 9))
                            .OrderBy(row => Math.Abs(row - h / (rows == 6 ? 12 : 8)));
                        foreach (int row in rearRows)
                        {
                            var path = RoadCells(side, crossY, side, row).Concat(RoadCells(side, row, end, row)).ToArray();
                            if (path.All(CanPave) && TryRoad(path)) break;
                        }
                    }
                }
                // Return each new road to the existing network. Shorter links can
                // serve one flank when a lake or ravine leaves no dry way across.
                var linkRows = Enumerable.Range(RoadGateX, cy - RoadGateX - 2).Where(row => Math.Abs(row - crossY) >= 8);
                foreach (int row in linkRows.OrderBy(row => Math.Abs(row - crossY)))
                {
                    if (RoadTiles() * 10000 >= map.classes.Length * target && (links != Links.Junctions || connectors.Count >= 2)) break;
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
                    if (TryRoad(RoadCells(a, crossY, a, row).Concat(RoadCells(a, row, b, row))
                        .Concat(RoadCells(b, row, b, crossY)))) connectors.Add(row);
                }
                bool needsFrontage = randomizedSettings || transverseCrossings || UsesIslandHubs || UsesInfantryIsland ||
                    map.planet == "arctic" && cols == 6;
                if (HasEnoughRoads() && !needsFrontage) return true;
                int[] nearRoad = needsFrontage ? RoadDistances(OpeningObstacles()) : null;
                foreach (var zone in map.zones.Where(OwnsNorthCopy))
                {
                    if (!needsFrontage && HasEnoughRoads()) break;
                    if (nearRoad != null && ZoneHasRoadSite(zone, nearRoad)) continue;
                    int y = Math.Clamp(zone.y + zone.h / 2, RoadGateX, cy - 3);
                    int centre = zone.x + zone.w / 2;
                    foreach (int x in new[] { centre, centre - zone.w / 4, centre + zone.w / 4 })
                    {
                        if (!CanLink(x, crossY, y) || map.ClassAt(x, crossY) != ZClass.Road) continue;
                        if (!TryRoad(RoadCells(x, crossY, x, y))) continue;
                        if (nearRoad != null) nearRoad = RoadDistances(OpeningObstacles());
                        break;
                    }
                    if (nearRoad != null && !ZoneHasRoadSite(zone, nearRoad) && AddFlagFrontage(zone, nearRoad))
                        nearRoad = RoadDistances(OpeningObstacles());
                }
                if (!HasEnoughRoads()) AddBankLinks();
                return HasEnoughRoads();

                void AddBankLinks()
                {
                    // Extend reachable dry road ends into their local sectors. This also
                    // serves shore sectors when a straight distributor meets a lake.
                    var candidates = new List<(int[] Cells, int Gain)>();
                    foreach (var zone in map.zones.Where(OwnsNorthCopy))
                    {
                        int left = Math.Max(RoadGateX, zone.x + 2), right = Math.Min(w - RoadGateX - 2, zone.x + zone.w - 3);
                        int top = Math.Max(RoadGateX, zone.y + 2), bottom = Math.Min(cy - 2, zone.y + zone.h - 3);
                        for (int y = top; y <= bottom; y++)
                        for (int x = left; x <= right; x++)
                        {
                            int entrance = Index(x, y);
                            if (map.classes[entrance] != (int)ZClass.Road) continue;
                            foreach (var (a, b) in new[] { (left, y), (right, y), (x, top), (x, bottom) })
                            {
                                if (Math.Abs(a - x) + Math.Abs(b - y) < 8) continue;
                                var path = RoadCells(x, y, a, b).ToArray();
                                if (!path.All(CanPave)) continue;
                                int gain = path.Count(tile => map.classes[tile] == (int)ZClass.Ground);
                                if (gain >= 16) candidates.Add((path, gain));
                            }
                        }
                    }
                    var usedEnds = new List<int>();
                    foreach (var candidate in candidates.OrderByDescending(c => c.Gain))
                    {
                        if (HasEnoughRoads()) return;
                        int end = candidate.Cells[candidate.Cells.Length - 1];
                        if (usedEnds.Any(tile => Math.Abs(tile % w - end % w) + Math.Abs(tile / w - end / w) < 5)) continue;
                        usedEnds.Add(end);
                        TryRoad(candidate.Cells);
                        if (usedEnds.Count >= 30) return;
                    }
                }

                bool ZoneHasRoadSite(ZMapData.Zone zone, int[] distance)
                {
                    for (int y = zone.y + 2; y < Math.Min(cy, zone.y + zone.h - 2); y += 2)
                    for (int x = zone.x + 2; x < zone.x + zone.w - 2; x += 2)
                        if (map.ClassAt(x, y) == ZClass.Ground && FlagSite(zone, x, y) &&
                            AccessCost(distance, x, y) is >= 0 and <= 12) return true;
                    return false;
                }

                bool AddFlagFrontage(ZMapData.Zone zone, int[] distance)
                {
                    var sites = new List<int>();
                    for (int y = Math.Max(9, zone.y + 3); y < Math.Min(cy, zone.y + zone.h - 3); y++)
                    for (int x = Math.Max(9, zone.x + 3); x < Math.Min(w - 9, zone.x + zone.w - 3); x++)
                    {
                        int tile = Index(x, y);
                        if (distance[tile] is > 12 and <= 35 && CanPave(tile) && FlagSite(zone, x, y))
                            sites.Add(tile);
                    }
                    foreach (int site in sites.OrderBy(tile => distance[tile]).Take(8))
                    {
                        var lane = new List<int>();
                        int tile = site;
                        for (int step = 0; distance[tile] > 0; step++)
                        {
                            if (step >= 8)
                            {
                                lane.Add(tile);
                                lane.Add(tile + 1);
                                lane.Add(tile + w);
                                lane.Add(tile + w + 1);
                            }
                            int previous = tile;
                            foreach (int next in new[] { tile - w, tile + w, tile - 1, tile + 1 })
                            {
                                if (next < 0 || next >= distance.Length || Math.Abs(next % w - tile % w) > 1 ||
                                    distance[next] != distance[tile] - 1) continue;
                                tile = next;
                                break;
                            }
                            if (tile == previous) break;
                        }
                        if (distance[tile] == 0 && TryRoad(lane)) return true;
                    }
                    return false;
                }

                bool TryRoad(IEnumerable<int> path)
                {
                    if (!path.All(CanPave)) return false;
                    var added = path.SelectMany(i => new[] { i, Mirror(i) }).Distinct()
                        .Where(i => map.classes[i] == (int)ZClass.Ground).ToArray();
                    if (added.Length < 4) return false;
                    foreach (int i in added) map.classes[i] = (int)ZClass.Road;
                    bool valid = HasParallelRoadClearance();
                    foreach (int i in added)
                    {
                        if (valid) reserved[i] = true;
                        else map.classes[i] = (int)ZClass.Ground;
                    }
                    return valid;
                }

                bool CanLink(int x, int start, int end) => RoadCells(x, start, x, end).All(CanPave);
                bool CanPave(int tile) => map.classes[tile] == (int)ZClass.Road ||
                    !reserved[tile] && map.classes[tile] == (int)ZClass.Ground;
            }

            void Road(int x, int y, int a, int b)
            {
                if (TryDryRoad(RoadCells(x, y, a, b))) return;
                int left = Math.Max(RoadGateX, Math.Min(x, a) - 16), right = Math.Min(w - RoadGateX - 2, Math.Max(x, a) + 16);
                int top = Math.Max(RoadGateX, Math.Min(y, b) - 16), bottom = Math.Min(h - RoadGateX - 2, Math.Max(y, b) + 16);
                int start = Index(x, y), target = Index(a, b);
                if (!LaneFits(x, y) || !LaneFits(a, b)) return;
                var parents = Enumerable.Repeat(-1, w * h).ToArray();
                var queue = new Queue<int>();
                int across = Math.Sign(a - x), along = Math.Sign(b - y);
                int[] directions = across != 0 ? new[] { across, -w, w, -across } : new[] { along * w, -1, 1, -along * w };
                parents[start] = start;
                queue.Enqueue(start);
                while (queue.TryDequeue(out int tile))
                {
                    if (tile == target)
                    {
                        var cells = new List<int>();
                        for (int step = target;; step = parents[step])
                        {
                            cells.Add(step);
                            cells.Add(step + 1);
                            cells.Add(step + w);
                            cells.Add(step + w + 1);
                            if (step == start) break;
                        }
                        TryDryRoad(cells);
                        return;
                    }
                    foreach (int direction in directions)
                    {
                        int next = tile + direction;
                        if (parents[next] >= 0 || !LaneFits(next % w, next / w)) continue;
                        parents[next] = tile;
                        queue.Enqueue(next);
                    }
                }

                bool LaneFits(int tx, int ty) => tx >= left && tx <= right && ty >= top && ty <= bottom &&
                    CanPaveDry(Index(tx, ty)) && CanPaveDry(Index(tx + 1, ty)) &&
                    CanPaveDry(Index(tx, ty + 1)) && CanPaveDry(Index(tx + 1, ty + 1));
            }

            bool CanPaveDry(int tile) => map.classes[tile] <= (int)ZClass.Road && !IsWetTile(tile);

            bool TryDryRoad(IEnumerable<int> path)
            {
                var cells = path as int[] ?? path.ToArray();
                if (cells.Length == 0 || !cells.All(tile => CanPaveDry(tile) && CanPaveDry(Mirror(tile)))) return false;
                foreach (int tile in cells)
                {
                    map.classes[tile] = map.classes[Mirror(tile)] = (int)ZClass.Road;
                    reserved[tile] = reserved[Mirror(tile)] = true;
                }
                return true;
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

            bool PopulateTerritories()
            {
                var fortZone = map.zones.First(zone => Inside(zone, fortX, fortY));
                var sectors = map.zones.Where(zone => OwnsNorthCopy(zone) && zone != fortZone).ToArray();
                var bridges = Bridges.ToArray();
                foreach (var bridge in bridges.Where(o => o.health_percent == 0 && (o.oid == 6 ? o.x < cx : o.y < cy)))
                {
                    int landing = DeckTile(bridge, 1, -2);
                    int x = landing % w, y = landing / w;
                    if (!TryNear(4, 6, x - 3, y - 3, 2, 2,
                        acceptable: (tx, ty) => Math.Abs(tx - x) + Math.Abs(ty - y) <= 12))
                        return false;
                }

                bool[] obstacles = OpeningObstacles();
                int[] roads = RoadDistances(obstacles);
                if (centralSector != null && !PlaceCentralFlag(obstacles, roads)) return false;
                var flags = new Dictionary<ZMapData.Zone, ZMapData.Obj>();
                var valuable = new HashSet<ZMapData.Zone>();
                var production = new Dictionary<ZMapData.Zone, ZMapData.Obj>();
                int islandSlots = volcanic || !settings.advanced ? 0 : Math.Max(0, settings.infantry);
                bool naturalIslandFlag = false;
                bool hasFacingFlags = false;
                foreach (var zone in sectors.OrderByDescending(z => z.y).ThenBy(z => Math.Abs(z.x + z.w / 2 - cx)))
                {
                    int x = zone.x + zone.w / 2 + random.Next(7) - 3;
                    int y = zone.y + zone.h / 2 + random.Next(7) - 3;
                    if (settings.advanced && Mask(settings.openings, 0) && zone.y + zone.h == cy) y = cy - 6;
                    if (!naturalIslandFlag && (UsesInfantryIsland || UsesIslandHubs) &&
                        TryPlaceNaturalIslandFlag(zone, roads, out var islandFlag))
                    {
                        flags.Add(zone, islandFlag);
                        if (UsesIslandHubs)
                        {
                            if (!PlaceFactory(zone, 4, mustBeOnIsland: true) &&
                                !TryPlaceGuardGun(islandFlag.x, islandFlag.y, 2, zone))
                            {
                                populationFailure = "usable robot production or cannon frontage on an island hub";
                                return false;
                            }
                            valuable.Add(zone);
                        }
                        naturalIslandFlag = true;
                        if (islandSlots > 0) islandSlots--;
                        continue;
                    }
                    bool facing = !hasFacingFlags && zone.y + zone.h == cy && TryFacingFlags(zone);
                    if (!facing && !TryNear(7, 0, x, y, 1, 1, zone, acceptable: (tx, ty) =>
                        FlagSite(zone, tx, ty) && AccessCost(roads, tx, ty) is >= 0 and <= 12))
                    {
                        if (!PlaceFlagOnApproach(zone, x, y))
                        {
                            populationFailure = "a usable ground flag in every territory";
                            return false;
                        }
                    }
                    hasFacingFlags |= facing;
                    var flag = map.objects[map.objects.Count - 2];
                    flags.Add(zone, flag);
                    if (islandSlots > 0 && zone.w >= 20 && zone.h >= 17 && Island(flag.x, flag.y))
                    {
                        islandFlags.Add(flag);
                        islandFlags.Add(map.objects[map.objects.Count - 1]);
                        islandSlots--;
                    }
                    else
                    {
                        ReserveClearance(flag.x, flag.y, 1, 1, 2);
                        RequirePair(flag.x, flag.y, 1, 1);
                    }
                }
                if (!naturalIslandFlag && (UsesInfantryIsland || UsesIslandHubs))
                {
                    populationFailure = "an island flag with reachable production nearby";
                    return false;
                }

                int factoryType = random.Next(2);
                int factories = 2 + Choice(settings.factories, 3);
                int tanks = Choice(settings.vehicles, 4), guns = Choice(settings.guns, 4);
                int depots = Choice(settings.depots, 5), repairs = Choice(settings.repairs, 3);
                bool neutralRadar = settings.advanced && settings.radars == 1;
                int infrastructure = settings.advanced ? settings.infrastructure : random.Next(4);
                var rear = sectors.OrderBy(z => z.y).ThenByDescending(z => Math.Abs(z.x + z.w / 2 - cx)).ToArray();
                var front = rear.Reverse().ToArray();
                var scarce = composition == Composition.Flanks || links == Links.Junctions
                    ? sectors.OrderByDescending(z => Math.Abs(flags[z].x - cx)).ThenBy(z => Math.Abs(flags[z].y - cy)).ToArray()
                    : sectors.OrderBy(z => Math.Abs(flags[z].y - cy) + Math.Abs(flags[z].x - cx) / 2).ToArray();

                if (settings.portfolioDraw && settings.specialty == Specialty.CarParks)
                {
                    featuredSector = scarce.Where(zone => !islandFlags.Contains(flags[zone]) && zone.w >= 14 && zone.h >= 13)
                        .Where(zone => !CloseIslandForts || HasParkFrontage(zone))
                        .OrderByDescending(zone => settings.shoreYards && NearShore(flags[zone]))
                        .ThenByDescending(zone => zone.w * zone.h).FirstOrDefault();
                    if (featuredSector == null) return false;
                    var flag = flags[featuredSector];
                    for (int i = 0; i < 4; i++)
                        if (!PlaceAsset(featuredSector, flag, 4, 1 + random.Next(3), 2, 2)) return false;
                    tanks = Math.Max(0, tanks - 4);
                    valuable.Add(featuredSector);
                    PlaceFactory(featuredSector, 4);
                }
                else if (!settings.portfolioDraw && (depots >= 3 || composition == Composition.Depot) && tanks > 0)
                {
                    var yard = scarce.Take(Math.Max(1, (scarce.Length + 1) / 2))
                        .OrderByDescending(zone => zone.w * zone.h).First();
                    var flag = flags[yard];
                    int target = depots == 4 ? 4 : tanks;
                    for (int i = 0; i < target; i++)
                    {
                        int type = i == 0 && Mask(settings.openings, 1) ? 5 : 1 + random.Next(3);
                        if (!PlaceAsset(yard, flag, 4, type, 2, 2)) break;
                        tanks = Math.Max(0, tanks - 1);
                    }
                    if (map.objects.Count(o => o.ot == 4 && o.owner == "neutral" && o.oid != 6 && Inside(yard, o.x, o.y)) >= 4)
                        PlaceFactory(yard, 4);
                }
                if (settings.portfolioDraw && settings.specialty == Specialty.FactoryComplexes)
                {
                    featuredSector = scarce.Where(zone => !islandFlags.Contains(flags[zone]) && zone.w >= 18 && zone.h >= 16)
                        .OrderByDescending(zone => zone.w * zone.h).FirstOrDefault(zone => PlaceFactory(zone, 5));
                    if (featuredSector == null || !PlaceAsset(featuredSector, flags[featuredSector], 2, 3, 5, 4))
                        return false;
                }
                if (neutralRadar)
                    foreach (var zone in scarce.Where(z => !valuable.Contains(z)))
                    {
                        if (!PlaceAsset(zone, flags[zone], 2, 2, 4, 3)) continue;
                        valuable.Add(zone);
                        break;
                    }
                for (int i = 0; i < factories; i++)
                {
                    var order = i % 2 == 0 && infrastructure != 2 || infrastructure == 1 ? rear : front;
                    int type = i % 2 == factoryType ? 4 : 5;
                    foreach (var zone in order.OrderBy(z => !islandFlags.Contains(flags[z])).ThenBy(valuable.Contains))
                        if (PlaceFactory(zone, type)) break;
                }

                // Spend the remaining equipment on underserved land before enriching production districts.
                var underserved = sectors.OrderBy(valuable.Contains).ThenByDescending(z => z.x == 0 || z.x + z.w == w)
                    .ThenByDescending(z => z.w * z.h).ToArray();
                foreach (var zone in underserved)
                {
                    var flag = flags[zone];
                    if (tanks > 0 && PlaceAsset(zone, flag, 4,
                        tanks == 1 && Mask(settings.openings, 1) ? 5 : 1 + random.Next(3), 2, 2))
                    {
                        tanks--;
                        if (zone.w * zone.h <= SmallSectorLimit) valuable.Add(zone);
                        continue;
                    }
                    if (guns > 0 && TryPlaceGuardGun(flag.x, flag.y, random.Next(4), zone))
                    {
                        guns--;
                        valuable.Add(zone);
                    }
                }

                // Big or quiet sectors need a destination that can actually reinforce the battle.
                var opening = OpeningObstacles();
                var rushRoutes = required.Take(2).Select(start => TravelDistances(opening, new[] { start }, weighted: true)).ToArray();
                var lightSectors = new List<ZMapData.Zone>();
                foreach (var zone in sectors.Where(z => !valuable.Contains(z)).OrderByDescending(z => z.w * z.h))
                {
                    var flag = flags[zone];
                    if (lightSectors.Count < sectors.Length / 4 && !islandFlags.Contains(flag) &&
                        IsLightContest(zone, AccessCost(rushRoutes[0], flag.x, flag.y), AccessCost(rushRoutes[1], flag.x, flag.y)) &&
                        lightSectors.All(other => !Adjacent(zone, other)))
                    {
                        lightSectors.Add(zone);
                        continue;
                    }
                    if (PlaceFactory(zone, production.Count % 2 == 0 && !islandFlags.Contains(flag) ? 5 : 4)) continue;
                    if (!settings.advanced || settings.vehicles < 0 || randomizedSettings)
                    {
                        int reserves = map.objects.Count(o => o.ot == 4 && o.owner == "neutral" && o.oid != 6 && Inside(zone, o.x, o.y));
                        for (int i = reserves; i < (zone.w * zone.h <= SmallSectorLimit ? 1 : 2); i++)
                            if (!PlaceAsset(zone, flag, 4, 1 + random.Next(3), 2, 2)) break;
                    }
                }
                foreach (var zone in production.Keys.Where(zone => zone != featuredSector ||
                    settings.specialty != Specialty.FactoryComplexes).Take(repairs))
                    PlaceAsset(zone, flags[zone], 2, 3, 5, 4);

                int grenadeCount = 1 + Choice(settings.grenades, 4);
                for (int i = 0; i < grenadeCount; i++)
                    TryNear(7, 2, 13 + random.Next(w - 26), cy - 5 - i * 4, 1, 1);
                return true;

                bool NearShore(ZMapData.Obj flag)
                {
                    for (int y = Math.Max(0, flag.y - 14); y <= Math.Min(h - 1, flag.y + 14); y++)
                    for (int x = Math.Max(0, flag.x - 14); x <= Math.Min(w - 1, flag.x + 14); x++)
                        if (Math.Abs(x - flag.x) + Math.Abs(y - flag.y) <= 14 && IsWetTile(Index(x, y))) return true;
                    return false;
                }

                bool HasParkFrontage(ZMapData.Zone zone)
                {
                    var flag = flags[zone];
                    int sites = 0;
                    for (int y = Math.Max(zone.y, flag.y - 13); y + 1 < Math.Min(cy - 1, zone.y + zone.h); y += 2)
                    for (int x = Math.Max(zone.x, flag.x - 13); x + 1 < zone.x + zone.w && x <= flag.x + 13; x += 2)
                    {
                        if (Math.Abs(x - flag.x) + Math.Abs(y - flag.y) > 13 ||
                            !AssetHasRoad(roads, x, y, 2, 2) ||
                            MapSquare(x, y).Any(tile => reserved[tile] || map.classes[tile] != (int)ZClass.Ground) ||
                            !EquipmentAwayFromIslandBanks(x, y, 2, 2)) continue;
                        if (++sites == 4) return true;
                    }
                    return false;

                    IEnumerable<int> MapSquare(int x, int y)
                    {
                        int tile = Index(x, y);
                        return new[] { tile, tile + 1, tile + w, tile + w + 1 };
                    }
                }

                bool PlaceFactory(ZMapData.Zone zone, int type, bool mustBeOnIsland = false)
                {
                    var flag = flags[zone];
                    if (production.ContainsKey(zone) || islandFlags.Contains(flag) && type != 4) return false;
                    int tech = 1 + random.Next(6);
                    if (!PlaceAsset(zone, flag, 2, type, 4, 5, tech, mustBeOnIsland)) return false;
                    production.Add(zone, map.objects[map.objects.Count - 2]);
                    valuable.Add(zone);
                    return true;
                }

                bool PlaceAsset(ZMapData.Zone zone, ZMapData.Obj flag, int kind, int type, int wide, int high, int tech = 1,
                    bool mustBeOnIsland = false) =>
                    TryNear(kind, type, flag.x, flag.y, wide, high, zone, tech, acceptable: (x, y) =>
                        Math.Abs(x + wide / 2 - flag.x) + Math.Abs(y + high / 2 - flag.y) <= 18 &&
                        AssetHasRoad(roads, x, y, wide, high) &&
                        (!mustBeOnIsland || islandHubs.Any(hub => hub.Contains(x, y) && hub.Contains(x + wide - 1, y + high - 1))) &&
                        (kind != 2 || type < 4 || ProducerSafe(zone)));
            }

            readonly List<(int X, int Y, bool Vertical, RockLayout Form)> plannedRockSites = new();
            readonly HashSet<int> pickupClearance = new();
            readonly HashSet<int> rockFissures = new();

            void PlanRockSites()
            {
                if (rockCount == 0) return;
                AddOpeningRockSites();
                var territorialSites = new List<(int X, int Y, bool Vertical, RockLayout Form)>();
                foreach (var zone in map.zones.Where(OwnsNorthCopy))
                {
                    if (zone.w < 13 || zone.h < 10) continue;
                    int x = zone.x + zone.w / 2, y = Math.Min(cy - 4, zone.y + zone.h / 2);
                    if (zone.x > RoadGateX)
                        territorialSites.Add((zone.x - 2, y, false, RockLayout.Boundaries));
                    if (zone.y > RoadGateX)
                        territorialSites.Add((x, zone.y - 2, true, RockLayout.Boundaries));
                    if (zone.w >= 17 && zone.h >= 13)
                        territorialSites.Add((x, zone.y + 2, true, RockLayout.Enclosures));
                }
                plannedRockSites.AddRange(territorialSites.Where(site => site.Form == rockLayout).OrderBy(_ => random.Next(10000)).Take(12));
                int gateX = fortX + 4;
                foreach (int offset in Enumerable.Range(9, Math.Min(w / 3, 32)).OrderBy(_ => random.Next(10000)))
                    foreach (int x in new[] { gateX + offset, gateX - offset })
                        if (x >= 9 && x < w - 9 && map.ClassAt(x, mainRoadY) == ZClass.Road)
                            plannedRockSites.Add((x, settings.advanced && settings.gates == 1 ? mainRoadY + 9 : mainRoadY, false,
                                RockLayout.Passes));
                for (int y = Math.Max(12, cy - 25); y < cy - 6; y += 3)
                    if (map.ClassAt(sideRoad, y) == ZClass.Road)
                        plannedRockSites.Add((sideRoad, y, true, RockLayout.Passes));
                plannedRockSites.AddRange(territorialSites.Where(site => site.Form != rockLayout).OrderBy(_ => random.Next(10000)).Take(10));
                foreach (var zone in map.zones.Where(OwnsNorthCopy))
                {
                    if (zone.w < 14 || zone.h < 10) continue;
                    int x = zone.x + zone.w / 2, y = Math.Min(cy - 4, zone.y + zone.h / 2);
                    plannedRockSites.Add((x, y, true, RockLayout.Boundaries));
                    plannedRockSites.Add((x, y, false, RockLayout.Enclosures));
                }
            }

            void AddOpeningRockSites()
            {
                var blocked = OpeningObstacles();
                var route = TravelDistances(blocked, new[] { required[0] }, weighted: true);
                var objectives = OpeningPrizes().Where(obj => AccessCost(route, obj.x, obj.y) is >= 0 and <= 325)
                    .OrderByDescending(obj => Math.Min(44 * 5, AccessCost(route, obj.x, obj.y))).ToArray();
                foreach (var target in objectives.Take(12))
                {
                    int tile = Index(target.x, target.y);
                    tile = new[] { tile, tile - 1, tile - w, tile - w - 1 }.Where(i => route[i] >= 0)
                        .OrderBy(i => route[i]).First();
                    for (int step = 0; step < 25 && route[tile] > 45; step++)
                    {
                        int previous = tile;
                        int x = tile % w;
                        var next = new[] { tile - w, tile + w, x > 0 ? tile - 1 : -1, x < w - 1 ? tile + 1 : -1 }
                            .Where(i => i >= 0 && i < route.Length && route[i] is >= 0 && route[i] < route[previous]).DefaultIfEmpty(-1).First();
                        if (next < 0) break;
                        if (step is 5 or 12 or 19)
                        {
                            int anchor = tile / w < cy ? tile : Mirror(tile);
                            plannedRockSites.Add((anchor % w, anchor / w, Math.Abs(next - previous) == w, RockLayout.Passes));
                        }
                        tile = next;
                    }
                }
            }

            void AddRockFormations()
            {
                if (rockCount == 0 || settings.advanced && settings.gates == 1 && !RequireRockDensity) return;
                int dry = map.classes.Count(tile => tile <= (int)ZClass.Road);
                int budget = RequireRockDensity
                    ? Math.Max(32, (dry * RockDensityTarget + 19999) / 20000)
                    : new[] { 0, 20, 50, 80, 140 }[rockCount];
                int maximum = RequireRockDensity ? budget : Math.Min(budget, 24 + 24 * rockCount);
                var blocked = OpeningObstacles();
                foreach (var obj in map.objects.Where(o => o.ot == 4 && o.owner == "neutral" && o.oid != 6))
                {
                    var box = Bounds(obj).Inflate(3);
                    for (int row = Math.Max(0, box.Y); row < Math.Min(h, box.Bottom); row++)
                    for (int column = Math.Max(0, box.X); column < Math.Min(w, box.Right); column++)
                        pickupClearance.Add(Index(column, row));
                }
                foreach (var (x, y, vertical, form) in plannedRockSites.Distinct().Take(60))
                {
                    stop.ThrowIfCancellationRequested();
                    if (budget <= 0) break;
                    int widthAcross = Math.Clamp(maximum / 7 + width / 2, 8, 30);
                    int depth = Math.Clamp(maximum / widthAcross + 2, 3, 12);
                    var group = PlanMass(x, y, vertical, widthAcross, depth, form, blocked, out var fissure);
                    if (group.Count < 12 || !HasBody(group, vertical) ||
                        (form != RockLayout.Boundaries && CanDriveAroundWall(group, blocked, x, y, vertical)) ||
                        !DelaysOpening(group, blocked) ||
                        !TryBreachSupply(group, blocked)) continue;
                    foreach (int tile in group.OrderBy(tile => tile))
                    {
                        int column = tile % w, row = tile / w;
                        map.objects.Add(Item(7, 1, column, row - 2));
                        map.objects.Add(Item(7, 1, w - column - 1, h - row - 3));
                        reserved[tile] = reserved[Mirror(tile)] = true;
                        blocked[tile] = blocked[Mirror(tile)] = true;
                    }
                    rockFormations.Add(group);
                    if (fissure != null)
                        foreach (int tile in fissure)
                        {
                            rockFissures.Add(tile);
                            rockFissures.Add(Mirror(tile));
                        }
                    budget -= group.Count;
                }
            }

            HashSet<int> PlanMass(int x, int y, bool vertical, int breadth, int depth, RockLayout form, bool[] blocked,
                out HashSet<int> fissure)
            {
                fissure = null;
                var cells = new HashSet<int>();
                int phase = random.Next(4);
                for (int along = 0; along < depth; along++)
                for (int across = -breadth / 2; across <= breadth / 2; across++)
                {
                    int edge = Math.Abs(across) * 3 / Math.Max(1, breadth / 2);
                    int bend = (form == RockLayout.Passes && rockProfile == RockProfile.Masses ? 0 : 2);
                    int contour = (int)Math.Round(bend * Math.Sin((across + phase) * .28));
                    bool arm = form == RockLayout.Enclosures && Math.Abs(across) >= breadth / 2 - 3;
                    int thickness = form == RockLayout.Passes || arm ? depth : Math.Max(3, depth / 2);
                    if (rockProfile == RockProfile.Ribs)
                        thickness += Math.Abs(across + phase) % 7 is 1 or 2 or 3 ? 2 : -1;
                    if (along < edge + (Math.Abs(across + phase) % 4 == 0 ? 1 : 0) ||
                        along + edge >= thickness + 1) continue;
                    int tile = Cell(across, along + contour);
                    if (CanPlace(tile)) cells.Add(tile);
                }
                cells = LargestConnectedPocket(cells);
                for (int along = 1; along <= Math.Min(6, depth - 1); along++)
                {
                    FillShoulder(along, -1);
                    FillShoulder(along, 1);
                }
                if (rockProfile == RockProfile.Fissures && breadth >= 14 && depth >= 6)
                {
                    int across = phase % 2 == 0 ? -4 : 4;
                    var seam = new HashSet<int>();
                    int walled = 0;
                    for (int along = -2; along <= depth + 2; along++)
                    {
                        if (along is 2 or 5 or 8)
                        {
                            seam.Add(Cell(across, along));
                            across += along == 5 ? -1 : 1;
                        }
                        int tile = Cell(across, along);
                        if (tile < 0 || !CanPaveDry(tile) || blocked[tile]) { seam.Clear(); break; }
                        seam.Add(tile);
                        if (cells.Contains(Cell(across - 1, along)) && cells.Contains(Cell(across + 1, along))) walled++;
                    }
                    if (walled >= 4)
                    {
                        cells.ExceptWith(seam);
                        fissure = seam;
                    }
                }
                return cells;

                int Cell(int across, int along)
                {
                    int tx = x + (vertical ? across : along), ty = y + (vertical ? along : across);
                    return tx < 3 || tx >= w - 3 || ty < 4 || ty >= cy - 2 ? -1 : Index(tx, ty);
                }

                bool CanPlace(int tile)
                {
                    if (tile < 0 || blocked[tile] || !CanPaveDry(tile) || protectedClearance.Contains(tile) ||
                        protectedGunFrontage.Contains(tile) || pickupClearance.Contains(tile) || rockFissures.Contains(tile)) return false;
                    int tx = tile % w, ty = tile / w;
                    if (NearFort(tx, ty, fortX, fortY, fortY + 12) ||
                        NearFort(tx, ty, botFortX, botFortY, botFortY - ExitDepth)) return false;
                    return map.classes[tile] == (int)ZClass.Road ? !settings.advanced || settings.gates != 1 : !reserved[tile];
                }

                void FillShoulder(int along, int side)
                {
                    int edge = breadth / 2 + 1;
                    while (edge > 0 && !cells.Contains(Cell(edge * side, along))) edge--;
                    if (!cells.Contains(Cell(edge * side, along))) return;
                    var gap = new List<int>();
                    for (int distance = 1; distance <= 8; distance++)
                    {
                        int tile = Cell((edge + distance) * side, along);
                        if (tile < 0) return;
                        if (!CanPaveDry(tile) || blocked[tile])
                        {
                            cells.UnionWith(gap);
                            return;
                        }
                        if (!CanPlace(tile)) return;
                        gap.Add(tile);
                    }
                }
            }

            bool CanDriveAroundWall(HashSet<int> wall, bool[] blocked, int originX, int originY, bool vertical)
            {
                int minAlong = wall.Min(tile => vertical ? tile / w : tile % w);
                int maxAlong = wall.Max(tile => vertical ? tile / w : tile % w);
                int minAcross = wall.Min(tile => vertical ? tile % w : tile / w) - 5;
                int maxAcross = wall.Max(tile => vertical ? tile % w : tile / w) + 5;
                int origin = vertical ? originX : originY;
                var seen = new HashSet<(int Across, int Along)>();
                var queue = new Queue<(int Across, int Along)>();
                for (int across = origin - 3; across <= origin + 2; across++)
                    Visit(across, minAlong - 2);
                while (queue.TryDequeue(out var position))
                {
                    if (position.Along == maxAlong + 2 && Math.Abs(position.Across - origin) <= 3) return true;
                    Visit(position.Across - 1, position.Along);
                    Visit(position.Across + 1, position.Along);
                    Visit(position.Across, position.Along - 1);
                    Visit(position.Across, position.Along + 1);
                }
                return false;

                void Visit(int across, int along)
                {
                    if (across < minAcross || across > maxAcross || along < minAlong - 2 || along > maxAlong + 2)
                        return;
                    int x = vertical ? across : along, y = vertical ? along : across;
                    if (x < 0 || x + 1 >= w || y < 0 || y + 1 >= h) return;
                    int cell = Index(x, y);
                    if (new[] { cell, cell + 1, cell + w, cell + w + 1 }.Any(tile =>
                        !CanPaveDry(tile) || blocked[tile] || wall.Contains(tile)) || !seen.Add((across, along))) return;
                    queue.Enqueue((across, along));
                }
            }

            bool HasBody(HashSet<int> cells, bool vertical)
            {
                foreach (int tile in cells)
                {
                    int parallel = vertical ? 1 : w, adjacent = vertical ? w : 1;
                    if (cells.Contains(tile + parallel) && cells.Contains(tile + 2 * parallel) &&
                        cells.Contains(tile + adjacent) && cells.Contains(tile + adjacent + parallel) &&
                        cells.Contains(tile + adjacent + 2 * parallel)) return true;
                }
                return false;
            }

            HashSet<int> LargestConnectedPocket(HashSet<int> cells)
            {
                var remaining = new HashSet<int>(cells);
                var largest = new HashSet<int>();
                while (remaining.Count > 0)
                {
                    int first = remaining.Min();
                    var group = new HashSet<int> { first };
                    var queue = new Queue<int>();
                    remaining.Remove(first);
                    queue.Enqueue(first);
                    while (queue.TryDequeue(out int tile))
                        foreach (int next in new[] { tile - 1, tile + 1, tile - w, tile + w })
                            if (remaining.Remove(next)) { group.Add(next); queue.Enqueue(next); }
                    if (group.Count > largest.Count) largest = group;
                }
                return largest;
            }

            bool HasUsefulRockFormations()
            {
                if (rockFormations.Count == 0) return !RequireRockDensity;
                var blocked = OpeningObstacles();
                foreach (var formation in rockFormations)
                {
                    var cleared = (bool[])blocked.Clone();
                    foreach (int tile in formation) cleared[tile] = cleared[Mirror(tile)] = false;
                    if (!DelaysOpening(formation, cleared)) return false;
                }
                var troops = map.objects.Where(o => o.ot == 5 && o.owner == "blue")
                    .Select(o => TravelDistances(blocked, new[] { Index(o.x, o.y) }, vehicle: false, weighted: true)).ToArray();
                foreach (var (contact, grenades) in rockSupplies)
                {
                    int crate = Index(grenades.x, grenades.y);
                    var route = TravelDistances(blocked, new[] { contact }, vehicle: false, weighted: true);
                    if (!SupplyFits(troops, route, contact, crate)) return false;
                }
                return !RequireRockDensity || rockFormations.Sum(group => group.Count * 2) * 10000 >=
                    map.classes.Count(tile => tile <= (int)ZClass.Road) * RockDensityFloor;
            }

            int SmallSectorLimit => Math.Min(650, w * h / 18);

            bool FlagSite(ZMapData.Zone zone, int x, int y)
            {
                int mx = Math.Min((zone.w - 1) / 2, Math.Max(3, zone.w * 15 / 100));
                int my = Math.Min((zone.h - 1) / 2, Math.Max(3, zone.h * 15 / 100));
                int rim = map.planet == "desert" ? 12 : 9;
                if (x < Math.Max(rim, zone.x + mx) || x >= Math.Min(w - rim, zone.x + zone.w - mx) ||
                    y < Math.Max(rim, zone.y + my) || y >= Math.Min(h - rim, zone.y + zone.h - my)) return false;
                if (!FlagKeepsBridgeClearance(x, y) || !FlagKeepsBridgeClearance(w - 1 - x, h - 1 - y)) return false;
                if (zone == centralSector) return true;
                for (int dy = -2; dy <= 2; dy++)
                for (int dx = -2; dx <= 2; dx++)
                    if (WetAt(x + dx, y + dy)) return false;
                return true;
            }

            // Check both possible deployment sides of the actual, non-rotating factory exit.
            bool AssetHasRoad(int[] roads, int x, int y, int width, int height)
            {
                int a = AccessCost(roads, x + width / 2, y + height);
                int b = AccessCost(roads, w - x - width / 2 - 1, h - y);
                return a is >= 0 and <= 12 && b is >= 0 and <= 12;
            }

            void RequirePair(int x, int y, int width, int height)
            {
                required.Add(Index(x, y));
                required.Add(Index(w - x - width, h - y - height));
            }

            int AccessCost(int[] distance, int x, int y)
            {
                int tile = Index(x, y), best = int.MaxValue;
                foreach (int candidate in new[] { tile, tile - 1, tile - w, tile - w - 1 })
                    if (candidate >= 0 && candidate < distance.Length && distance[candidate] >= 0)
                        best = Math.Min(best, distance[candidate]);
                return best == int.MaxValue ? -1 : best;
            }

            int[] RoadDistances(bool[] blocked) => TravelDistances(blocked,
                Enumerable.Range(w, w * (h - 2)).Where(i => i % w < w - 1 &&
                    map.classes[i] == (int)ZClass.Road && map.classes[i + 1] == (int)ZClass.Road &&
                    map.classes[i + w] == (int)ZClass.Road && map.classes[i + w + 1] == (int)ZClass.Road));

            internal bool HasTerritoryValue()
            {
                territoryFailure = "territory road access";
                var blocked = OpeningObstacles();
                var roads = RoadDistances(blocked);
                int[][] travel = required.Take(2).Select(start => TravelDistances(blocked, new[] { start }, weighted: true)).ToArray();
                var flags = map.objects.Where(o => o.kind == "map_item:flag").ToArray();
                if (flags.Count(flag => AccessCost(roads, flag.x, flag.y) is < 0 or > 12) > flags.Length / 4) return false;
                var bridges = Bridges.ToArray();
                var cranes = map.objects.Where(o => o.ot == 4 && o.oid == 6).ToArray();
                var factoryKinds = new HashSet<int>();
                var flagOnly = new List<ZMapData.Zone>();
                int production = 0;
                foreach (var zone in map.zones)
                {
                    stop.ThrowIfCancellationRequested();
                    if (zone.w * 3 > w * 2 || zone.h * 3 > h * 2) return false;
                    var occupants = map.objects.Where(o => Inside(zone, o.x, o.y)).ToArray();
                    var flagsHere = flags.Where(o => Inside(zone, o.x, o.y)).ToArray();
                    var fortsHere = occupants.Where(o => o.ot == 2 && o.oid < 2).ToArray();
                    if (flagsHere.Length + fortsHere.Length != 1) return false;
                    if (fortsHere.Length == 1)
                    {
                        territoryFailure = "fort-sector coverage";
                        if (!FortSectorServed(zone, blocked)) return false;
                        continue;
                    }

                    territoryFailure = "distinct neutral territory roles";
                    var flag = flagsHere[0];
                    if (flag == centralFlag && CentralFlagIsFair(blocked, flag)) continue;
                    int blue = AccessCost(travel[0], flag.x, flag.y);
                    int red = AccessCost(travel[1], flag.x, flag.y);
                    var producers = occupants.Where(o => o.ot == 2 && o.oid is 4 or 5 && NearFlag(o.x + 2, o.y + 2) &&
                        AccessCost(roads, o.x + 2, o.y + 5) is >= 0 and <= 12 && Reachable(o.x + 2, o.y + 5)).ToArray();
                    if (producers.Length > 0)
                    {
                        production++;
                        foreach (var factory in producers) factoryKinds.Add(factory.oid);
                        if (!islandFlags.Contains(flag) || producers.Any(o => o.oid == 4)) continue;
                    }
                    if (islandFlags.Contains(flag)) return false;
                    int usableReserves = occupants.Count(o => o.owner == "neutral" && o.ot == 4 && o.oid != 6 &&
                        NearFlag(o.x + 1, o.y + 1) && AccessCost(roads, o.x + 1, o.y + 1) is >= 0 and <= 12 &&
                        Reachable(o.x + 1, o.y + 1));
                    if (usableReserves >= 2 || usableReserves == 1 && zone.w * zone.h <= SmallSectorLimit) continue;
                    if (occupants.Any(o => o.owner == "neutral" && o.ot == 3 &&
                        Math.Abs(o.x + 1 - flag.x) + Math.Abs(o.y + 1 - flag.y) <= 13 &&
                        IsGuardGun(o) &&
                        !OccludesFort(o.x + 1, o.y + 1))) continue;
                    if (occupants.Any(o => o.owner == "neutral" && o.kind == "building:radar" &&
                        NearFlag(o.x + 2, o.y + 1) && Reachable(o.x + 2, o.y + 3))) continue;
                    if (bridges.Any(bridge => UsefulLanding(bridge, DeckTile(bridge, 1, -2)) ||
                        UsefulLanding(bridge, DeckTile(bridge, 1, bridge.extra_links + 5)))) continue;
                    if (HasStrategicShortcut(zone, flag, roads, blocked)) continue;

                    // Light sectors are compact and contestable, with few adjacent light sectors.
                    if (!IsLightContest(zone, blue, red)) return false;
                    flagOnly.Add(zone);

                    bool NearFlag(int x, int y) => Math.Abs(x - flag.x) + Math.Abs(y - flag.y) <= 18;
                    bool Reachable(int x, int y) => travel.All(distance => AccessCost(distance, x, y) >= 0);
                    bool UsefulLanding(ZMapData.Obj bridge, int tile)
                    {
                        int x = tile % w, y = tile / w;
                        return Inside(zone, x, y) && NearFlag(x, y) && Reachable(x, y) &&
                            (bridge.health_percent != 0 || cranes.Any(crane =>
                                Math.Abs(crane.x + 1 - x) + Math.Abs(crane.y + 1 - y) <= 14 &&
                                Reachable(crane.x + 1, crane.y + 1)));
                    }
                }
                territoryFailure = "the production and light-sector mix";
                return production >= 4 && factoryKinds.Count == 2 && flagOnly.Count <= flags.Length / 4 &&
                    flagOnly.All(zone => flagOnly.Count(other => Adjacent(zone, other)) <= 1);

                bool OccludesFort(int x, int y) =>
                    Math.Abs(x - fortX - 4) + Math.Abs(y - fortY - 14) < 20 ||
                    Math.Abs(x - botFortX - 4) + Math.Abs(y - botFortY + 3) < 20;
            }

            bool IsLightContest(ZMapData.Zone zone, int blue, int red)
            {
                int longest = Math.Max(blue, red);
                return blue >= 0 && red >= 0 && zone.w * zone.h <= SmallSectorLimit &&
                    longest <= 65 * 5 && Math.Abs(blue - red) <= Math.Max(8 * 5, longest / 5);
            }

            static bool Adjacent(ZMapData.Zone a, ZMapData.Zone b) =>
                (a.x + a.w == b.x || b.x + b.w == a.x) && Math.Max(a.y, b.y) < Math.Min(a.y + a.h, b.y + b.h) ||
                (a.y + a.h == b.y || b.y + b.h == a.y) && Math.Max(a.x, b.x) < Math.Min(a.x + a.w, b.x + b.w);

            bool HasStrategicShortcut(ZMapData.Zone zone, ZMapData.Obj flag, int[] roads, bool[] blocked)
            {
                var landings = new List<int>();
                AddLanding(Enumerable.Range(zone.x, zone.w).Select(x => Index(x, zone.y - 2)), zone.y >= 2);
                AddLanding(Enumerable.Range(zone.x, zone.w).Select(x => Index(x, zone.y + zone.h)), zone.y + zone.h < h - 1);
                AddLanding(Enumerable.Range(zone.y, zone.h).Select(y => Index(zone.x - 2, y)), zone.x >= 2);
                AddLanding(Enumerable.Range(zone.y, zone.h).Select(y => Index(zone.x + zone.w, y)), zone.x + zone.w < w - 1);
                if (landings.Count < 2) return false;
                var closed = (bool[])blocked.Clone();
                for (int y = zone.y; y < zone.y + zone.h; y++)
                    Array.Fill(closed, true, Index(zone.x, y), zone.w);
                for (int i = 0; i < landings.Count - 1; i++)
                {
                    var open = OpeningDistances(blocked, landings[i]);
                    var alternate = OpeningDistances(closed, landings[i]);
                    foreach (int target in landings.Skip(i + 1))
                        if (open[target] is >= 0 and <= 42 && (alternate[target] < 0 || alternate[target] - open[target] >= 8))
                            return true;
                }
                return false;

                void AddLanding(IEnumerable<int> edge, bool exists)
                {
                    if (!exists) return;
                    int landing = edge.Where(tile => roads[tile] == 0 &&
                        Math.Abs(tile % w - flag.x) + Math.Abs(tile / w - flag.y) <= 16)
                        .OrderBy(tile => Math.Abs(tile % w - flag.x) + Math.Abs(tile / w - flag.y)).FirstOrDefault();
                    if (landing > 0) landings.Add(landing);
                }
            }

            bool FortSectorServed(ZMapData.Zone zone, bool[] blocked)
            {
                var depth = Enumerable.Repeat(-1, w * h).ToArray();
                var queue = new Queue<int>();
                int dry = 0, unserved = 0;
                bool blue = zone.y < cy;
                int exitX = blue ? fortX : botFortX, exitY = blue ? fortY + 12 : botFortY - ExitDepth;
                var services = map.objects.Where(o => o.ot == 2 && o.oid is 2 or 3 or 4 or 5 && OwnershipSector(o) == zone)
                    .Select(o => Bounds(o).Inflate(2)).ToArray();
                for (int y = zone.y; y < zone.y + zone.h; y++)
                for (int x = zone.x; x < zone.x + zone.w; x++)
                {
                    if (!Dry(x, y)) continue;
                    dry++;
                    if (map.ClassAt(x, y) != ZClass.Road && !services.Any(e => e.Contains(x, y)) &&
                        (x < exitX - 2 || x >= exitX + FortWidth + 2 || y < exitY - 2 || y >= exitY + ExitDepth + 2))
                        continue;
                    int tile = Index(x, y);
                    depth[tile] = 0;
                    queue.Enqueue(tile);
                }
                while (queue.TryDequeue(out int tile))
                {
                    int x = tile % w, y = tile / w;
                    if (depth[tile] == 12) continue;
                    Visit(x - 1, y); Visit(x + 1, y); Visit(x, y - 1); Visit(x, y + 1);
                    void Visit(int tx, int ty)
                    {
                        if (!Dry(tx, ty)) return;
                        int next = Index(tx, ty);
                        if (depth[next] >= 0) return;
                        depth[next] = depth[tile] + 1;
                        queue.Enqueue(next);
                    }
                }
                for (int y = zone.y; y < zone.y + zone.h; y++)
                for (int x = zone.x; x < zone.x + zone.w; x++)
                    if (Dry(x, y) && depth[Index(x, y)] < 0) unserved++;
                if (unserved * 4 > dry) return false;
                var remaining = new HashSet<int>();
                for (int y = zone.y; y < zone.y + zone.h; y++)
                for (int x = zone.x; x < zone.x + zone.w; x++)
                    if (Dry(x, y) && depth[Index(x, y)] < 0) remaining.Add(Index(x, y));
                return LargestConnectedPocket(remaining).Count <= 120;
                bool Dry(int x, int y) => Inside(zone, x, y) && map.ClassAt(x, y) <= ZClass.Road && !blocked[Index(x, y)];
            }

            bool TryBreachSupply(HashSet<int> formation, bool[] obstacles)
            {
                var stops = (bool[])obstacles.Clone();
                foreach (int tile in formation) stops[tile] = stops[Mirror(tile)] = true;
                var troops = map.objects.Where(o => o.ot == 5 && o.owner == "blue")
                    .Select(o => TravelDistances(stops, new[] { Index(o.x, o.y) }, vehicle: false, weighted: true)).ToArray();
                var contacts = formation.SelectMany(tile => new[] { tile - 1, tile + 1, tile - w, tile + w })
                    .Distinct().Where(tile => tile / w < cy - 1 && troops.Any(steps => steps[tile] is >= 15 and <= 325))
                    .OrderBy(tile => troops.Min(steps => steps[tile] < 0 ? int.MaxValue : steps[tile])).Take(4);
                foreach (int contact in contacts)
                {
                    var fromContact = TravelDistances(stops, new[] { contact }, vehicle: false, weighted: true);
                    var existing = map.objects.FirstOrDefault(o => o.kind == "map_item:grenades" && o.y < cy &&
                        SupplyFits(troops, fromContact, contact, Index(o.x, o.y)));
                    if (existing != null)
                    {
                        rockSupplies.Add((contact, existing));
                        return true;
                    }
                    if (TryNear(7, 2, contact % w, contact / w, 1, 1, acceptable: (x, y) =>
                        SupplyFits(troops, fromContact, contact, Index(x, y))))
                    {
                        rockSupplies.Add((contact, map.objects[map.objects.Count - 2]));
                        return true;
                    }
                }
                return false;
            }

            static bool SupplyFits(int[][] troops, int[] fromContact, int contact, int crate) =>
                fromContact[crate] is >= 1 and <= 40 && troops.Any(steps =>
                    steps[crate] >= 0 && steps[crate] < steps[contact] &&
                    steps[crate] + fromContact[crate] <= steps[contact] + 15);

            bool TryFacingFlags(ZMapData.Zone zone)
            {
                for (int y = cy - 7; y >= Math.Max(zone.y + 2, cy - 16); y--)
                for (int x = cx - 3; x <= cx + 2; x++)
                {
                    if (!FlagSite(zone, x, y) || reserved[Index(x, y)] ||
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

            bool TryPlaceGuardGun(int flagX, int flagY, int type, ZMapData.Zone zone)
            {
                if (!ProducerSafe(zone)) return false;
                var blocked = OpeningObstacles();
                int flag = Index(flagX, flagY);
                var bridgeMouths = Bridges.SelectMany(BridgeMouths).ToArray();
                var approaches = new List<(int Tile, int Protected, bool Flag)>();
                int[][] deployments = new[] { "blue", "red" }.Select(owner =>
                    TravelDistances(blocked, OpeningUnits(owner, infantry: true), vehicle: false, weighted: true, swim: true)).ToArray();
                foreach (var mouth in bridgeMouths)
                {
                    int x = mouth.X + mouth.W / 2 - 1, y = mouth.Y + mouth.H / 2 - 1;
                    if (Math.Abs(x - flagX) + Math.Abs(y - flagY) > 20) continue;
                    AddApproaches(Index(x, y), needsRoad: true, isFlag: false);
                }
                foreach (var factory in map.objects.Where(o => o.ot == 2 && o.oid is 4 or 5 && Inside(zone, o.x, o.y)))
                    AddApproaches(Index(factory.x + 2, factory.y + 5), needsRoad: true, isFlag: false);
                AddApproaches(flag, needsRoad: false, isFlag: true);

                var junctions = approaches.Where(aim => aim.Flag && IsPavedJunction(aim.Tile))
                    .Select(aim => (aim.Tile, aim.Protected, Flag: false)).ToArray();
                foreach (var aim in approaches.Where(aim => !aim.Flag).Concat(junctions)
                    .Concat(approaches.Where(aim => aim.Flag)).Distinct())
                {
                    int ax = aim.Tile % w, ay = aim.Tile / w;
                    int reach = (OzPortfolioMap.CannonAttackRadius[type] + 15) / 16;
                    for (int y = Math.Max(zone.y, ay - reach - 1); y < Math.Min(zone.y + zone.h - 1, ay + reach); y++)
                    for (int x = Math.Max(zone.x, ax - reach - 1); x < Math.Min(zone.x + zone.w - 1, ax + reach); x++)
                    {
                        if (x < 6 || y < 5 || x + 3 >= w - 5 || y + 3 >= cy ||
                            !OzPortfolioMap.WithinCannonReach(type, x + 1, y + 1, ax, ay, effectiveEdge: true)) continue;
                        int dx = x + 1 - flagX, dy = y + 1 - flagY;
                        if (aim.Flag && dx * dx + dy * dy > 20) continue;
                        if (!aim.Flag && Math.Abs(dx) + Math.Abs(dy) > 19) continue;
                        var box = new Footprint(x, y, 2, 2);
                        if (bridgeMouths.Any(mouth => mouth.Gap(box) < 5) || !CannonBelongsToSector(x, y, zone) ||
                            !KeepsObjectClearance(box, 3) ||
                            !KeepsObjectClearance(new Footprint(w - x - 2, h - y - 2, 2, 2), 3)) continue;
                        int tile = Index(x, y);
                        var footprint = new[] { tile, tile + 1, tile + w, tile + w + 1 };
                        if (footprint.Any(i => reserved[i] || map.classes[i] != (int)ZClass.Ground)) continue;
                        var shot = GuardLane(x + 1, y + 1, ax, ay).Append(aim.Tile).ToArray();
                        if (shot.Any(i => BlocksGuardFire(i, blocked)) || !Pair(3, type, x, y, 2, 2)) continue;
                        guardSites.Add((map.objects[map.objects.Count - 2], ax, ay, aim.Protected, aim.Flag));
                        foreach (int cell in shot) Protect(cell);
                        for (int iy = y - 3; iy <= y + 4; iy++)
                        for (int ix = x - 3; ix <= x + 4; ix++) Protect(Index(ix, iy));
                        return true;
                    }
                }
                return false;

                void Protect(int cell)
                {
                    protectedGunFrontage.Add(cell);
                    protectedGunFrontage.Add(Mirror(cell));
                }

                void AddApproaches(int target, bool needsRoad, bool isFlag)
                {
                    // Walk both deployment routes back from what the gun protects.
                    // The gun needs an engagement point before the attacker arrives.
                    foreach (int[] distance in deployments)
                    {
                        int tile = target;
                        for (int step = 0; step < 20 && distance[tile] > 0; step++)
                        {
                            int x = tile % w;
                            if (step >= 5 && Math.Abs(x - target % w) + Math.Abs(tile / w - target / w) >= 5 &&
                                (!needsRoad || map.classes[tile] == (int)ZClass.Road))
                                approaches.Add((tile, target, isFlag));
                            int next = new[] { tile - w, tile + w, x > 0 ? tile - 1 : -1, x < w - 1 ? tile + 1 : -1 }
                                .Where(i => i >= 0 && i < distance.Length && distance[i] >= 0 && distance[i] < distance[tile])
                                .DefaultIfEmpty(-1).First();
                            if (next < 0) break;
                            tile = next;
                        }
                    }
                }

                bool IsPavedJunction(int tile)
                {
                    if (map.classes[tile] != (int)ZClass.Road) return false;
                    int x = tile % w, y = tile / w;
                    return new[] { (-1, 0), (1, 0), (0, -1), (0, 1) }.Count(direction =>
                        Enumerable.Range(1, 3).All(step =>
                            map.ClassAt(x + step * direction.Item1, y + step * direction.Item2) == ZClass.Road)) >= 3;
                }
            }

            readonly List<(ZMapData.Obj Gun, int TargetX, int TargetY, int Protected, bool Flag)> guardSites = new();
            readonly HashSet<int> protectedGunFrontage = new();

            internal OzPortfolioMap.CannonGuard[] CannonGuards() => guardSites.Select(site => new OzPortfolioMap.CannonGuard
            {
                cannonX = site.Gun.x, cannonY = site.Gun.y, engagementX = site.TargetX, engagementY = site.TargetY,
                protectedX = site.Protected % w, protectedY = site.Protected / w, besideFlag = site.Flag
            }).ToArray();

            bool IsGuardGun(ZMapData.Obj gun) => guardSites.Any(site => site.Gun == gun ||
                gun.x == w - site.Gun.x - 2 && gun.y == h - site.Gun.y - 2);

            bool BlocksGuardFire(int tile, bool[] blocked) => blocked[tile] ||
                map.classes[tile] == (int)ZClass.Impassable && map.lava[tile] == 0 &&
                (!jungleCliffArt.TryGetValue(tile, out int art) || art != OzPortfolioMap.GeneratedJungleRavineFloor);

            IEnumerable<int> GuardLane(int x, int y, int targetX, int targetY)
            {
                int span = Math.Max(Math.Abs(targetX - x), Math.Abs(targetY - y));
                for (int i = 1; i < span; i++)
                {
                    int tx = x + (int)Math.Round((targetX - x) * i / (double)span);
                    int ty = y + (int)Math.Round((targetY - y) * i / (double)span);
                    yield return Index(tx, ty);
                }
            }

            bool HasUsefulGuardGuns()
            {
                if (guardSites.Count == 0) return true;
                var blocked = OpeningObstacles();
                int[][] infantry = new[] { "blue", "red" }.Select(owner =>
                    TravelDistances(blocked, OpeningUnits(owner, infantry: true), vehicle: false, weighted: true, swim: true)).ToArray();
                foreach (var (gun, x, y, defended, _) in guardSites)
                {
                    var lane = GuardLane(gun.x + 1, gun.y + 1, x, y);
                    if (!OzPortfolioMap.WithinCannonReach(gun.oid, gun.x + 1, gun.y + 1, x, y, effectiveEdge: true) ||
                        lane.Append(Index(x, y)).Any(tile => BlocksGuardFire(tile, blocked) ||
                            BlocksGuardFire(Mirror(tile), blocked))) return false;
                    int at = Index(gun.x, gun.y);
                    if (!infantry.All(route => route[at] >= 0 && route[Mirror(at)] >= 0)) return false;
                    int aim = Index(x, y);
                    var continuation = TravelDistances(blocked, new[] { aim }, vehicle: false, weighted: true, swim: true);
                    if (continuation[defended] < 0 || !infantry.Any(route => route[aim] >= 0 && route[defended] >= 0 &&
                        route[aim] + continuation[defended] <= route[defended] + 8 * 5)) return false;
                }
                return true;
            }

            bool[] OpeningObstacles()
            {
                var blocked = new bool[w * h];
                foreach (var obj in map.objects)
                {
                    if (obj.kind == "map_item:rock") blocked[Index(obj.x, obj.y + 2)] = true;
                    if (obj.ot != 2 || obj.Type.StartsWith("bridge_", StringComparison.Ordinal) && obj.health_percent > 0) continue;
                    var (bw, bh) = ZWorld.BuildingSize(obj.Type, obj.extra_links);
                    if (obj.kind == "building:fort_back") bh++;
                    for (int dy = 0; dy < bh; dy++)
                    for (int dx = 0; dx < bw; dx++) blocked[Index(obj.x + dx, obj.y + dy)] = true;
                }
                return blocked;
            }

            IEnumerable<ZMapData.Obj> OpeningPrizes() => map.objects.Where(o =>
                o.kind == "map_item:flag" && !islandFlags.Contains(o) ||
                o.ot == 4 && o.oid != 6 && o.owner == "neutral");

            IEnumerable<int> OpeningUnits(string owner, bool infantry)
            {
                if (!infantry) yield return required[owner == "blue" ? 0 : 1];
                foreach (var obj in map.objects)
                    if (obj.owner == owner && obj.ot == (infantry ? 5 : 4)) yield return Index(obj.x, obj.y);
            }

            bool DelaysOpening(HashSet<int> gate, bool[] obstacles)
            {
                const int openingLimit = 35 * 5, contestLimit = 65 * 5;
                var blocked = (bool[])obstacles.Clone();
                foreach (int tile in gate) blocked[tile] = blocked[Mirror(tile)] = true;
                var starts = OpeningUnits("blue", infantry: false).ToArray();
                int[] before = TravelDistances(obstacles, starts, weighted: true);
                int[] after = TravelDistances(blocked, starts, weighted: true);
                if (required.Any(tile => AccessCost(after, tile % w, tile / w) < 0)) return false;

                // A flag-to-flag detour is insufficient. The wall must impede a starting
                // army on the way to an opening prize, contested ground or the rival fort.
                var objectives = OpeningPrizes().Where(o => gate.Any(tile =>
                    Math.Abs(tile % w - o.x) + Math.Abs(tile / w - o.y) <= 23))
                    .Select(o => (o.x, o.y, Limit: Math.Abs(o.y - cy) <= h / 5 ? contestLimit : openingLimit))
                    .Append((x: required[1] % w, y: required[1] / w, Limit: contestLimit)).ToArray();
                var candidates = objectives.Where(site =>
                    AccessCost(before, site.x, site.y) <= site.Limit &&
                    Sufficient(AccessCost(before, site.x, site.y), AccessCost(after, site.x, site.y), 8, 30)).ToArray();
                if (candidates.Length == 0) return false;

                var troops = OpeningUnits("blue", infantry: true).ToArray();
                int[] footBefore = TravelDistances(obstacles, troops, vehicle: false, weighted: true, swim: true);
                int[] footAfter = TravelDistances(blocked, troops, vehicle: false, weighted: true, swim: true);
                var effective = candidates.Where(site =>
                {
                    int tile = Index(site.x, site.y);
                    return footBefore[tile] < 0 || footBefore[tile] > site.Limit && footAfter[tile] > site.Limit ||
                        Sufficient(footBefore[tile], footAfter[tile], 8, 30);
                }).ToArray();
                if (effective.Length == 0) return false;

                // Test the core after removing its outer layer. A dent or a narrow end
                // must not be doing all the work of what is presented as a thick wall.
                var core = (bool[])obstacles.Clone();
                foreach (int tile in gate)
                    if (gate.Contains(tile - 1) && gate.Contains(tile + 1) && gate.Contains(tile - w) && gate.Contains(tile + w))
                        core[tile] = core[Mirror(tile)] = true;
                int[] driveCore = TravelDistances(core, starts, weighted: true);
                return effective.Any(site => Sufficient(AccessCost(before, site.x, site.y),
                    AccessCost(driveCore, site.x, site.y), 4, 15));

                bool Sufficient(int open, int intact, int tiles, int percent) => open >= 0 && (intact < 0 ||
                    intact - open >= tiles * 5 && (intact - open) * 100 >= open * percent);
            }

            int[] OpeningDistances(bool[] blocked, int start) => TravelDistances(blocked, new[] { start });

            int[] TravelDistances(bool[] blocked, IEnumerable<int> starts, bool vehicle = true, bool weighted = false,
                bool swim = false, HashSet<int> driedTerrain = null)
            {
                var distances = Enumerable.Repeat(-1, w * h).ToArray();
                var queue = new Queue<int>();
                var queued = new bool[w * h];
                foreach (int start in starts)
                {
                    if (queued[start] || !CanEnter(start)) continue;
                    distances[start] = 0;
                    queued[start] = true;
                    queue.Enqueue(start);
                }
                while (queue.TryDequeue(out int tile))
                {
                    queued[tile] = false;
                    if (tile % w > 0) Visit(tile - 1);
                    if (tile % w < w - 1) Visit(tile + 1);
                    Visit(tile - w); Visit(tile + w);
                    void Visit(int next)
                    {
                        if (!CanEnter(next)) return;
                        int step = !weighted ? 1 : WholeRoad(next) ? 3 :
                            map.classes[next] == (int)ZClass.Water && !(driedTerrain?.Contains(next) ?? false) ? 7 : 5;
                        int cost = distances[tile] + step;
                        if (distances[next] >= 0 && distances[next] <= cost) return;
                        distances[next] = cost;
                        if (queued[next]) return;
                        queued[next] = true;
                        queue.Enqueue(next);
                    }
                }
                return distances;
                bool WholeRoad(int tile) => !vehicle ? map.classes[tile] == (int)ZClass.Road : tile + w + 1 < map.classes.Length &&
                    map.classes[tile] == (int)ZClass.Road && map.classes[tile + 1] == (int)ZClass.Road &&
                    map.classes[tile + w] == (int)ZClass.Road && map.classes[tile + w + 1] == (int)ZClass.Road;
                bool CanEnter(int tile) => tile >= 0 && tile < w * h && Clear(tile) &&
                    (!vehicle || tile < w * (h - 1) && tile % w < w - 1 && Clear(tile + 1) && Clear(tile + w) && Clear(tile + w + 1));
                bool Clear(int cell) => !blocked[cell] && (map.classes[cell] <= (int)ZClass.Road ||
                    (driedTerrain?.Contains(cell) ?? false) ||
                    !vehicle && swim && map.classes[cell] == (int)ZClass.Water);
            }

            bool PlaceFlagOnApproach(ZMapData.Zone zone, int x, int y)
            {
                for (int distance = 0; distance <= zone.w + zone.h; distance++)
                for (int ty = Math.Max(5, zone.y + 1); ty < Math.Min(cy - 1, zone.y + zone.h - 1); ty++)
                for (int tx = Math.Max(5, zone.x + 1); tx < Math.Min(w - 5, zone.x + zone.w - 1); tx++)
                {
                    if (Math.Abs(x - tx) + Math.Abs(y - ty) != distance) continue;
                    int cell = Index(tx, ty);
                    if (!FlagSite(zone, tx, ty) || !FlagHasRockClearance(tx, ty) || !HasDryGround(tx, ty, 2, 2) ||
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

            bool TryPlaceNaturalIslandFlag(ZMapData.Zone zone, int[] roads, out ZMapData.Obj flag)
            {
                flag = null;
                if (!ProducerSafe(zone)) return false;
                int marginX = Math.Max(3, zone.w * 15 / 100), marginY = Math.Max(3, zone.h * 15 / 100);
                var sites = new List<int>();
                (int X, int Y)[] factorySites = null;
                for (int y = Math.Max(12, zone.y + marginY); y < Math.Min(cy - 2, zone.y + zone.h - marginY); y++)
                for (int x = Math.Max(12, zone.x + marginX); x < Math.Min(w - 12, zone.x + zone.w - marginX); x++)
                {
                    int tile = Index(x, y);
                    if (!FlagKeepsBridgeClearance(x, y) || !FlagKeepsBridgeClearance(w - 1 - x, h - 1 - y)) continue;
                    if (UsesIslandHubs)
                    {
                        if (islandHubs.Any(hub => hub.Inflate(-2).Contains(x, y)) && !reserved[tile] &&
                            map.ClassAt(x, y) == ZClass.Ground && AccessCost(roads, x, y) is >= 0 and <= 12 &&
                            (CanHostFactory(x, y) || settings.portfolioDraw)) sites.Add(tile);
                    }
                    else if (Enumerable.Range(y - 4, 9).All(row => Enumerable.Range(x - 4, 9)
                        .All(column => map.ClassAt(column, row) == ZClass.Water))) sites.Add(tile);
                }
                foreach (int centre in sites.OrderBy(_ => random.Next(10000)))
                {
                    int x = centre % w, y = centre / w;
                    if (!UsesIslandHubs)
                    {
                        if (!CanHostFactory(x, y)) continue;
                        for (int dy = -3; dy <= 3; dy++)
                        for (int dx = -3; dx <= 3; dx++)
                            if (dx * dx + dy * dy + 1.6 * Math.Sin((dx - dy + x) * 1.25) <= 12)
                                Keep(x + dx, y + dy, 1, 1);
                    }
                    if (!Pair(7, 0, x, y, 1, 1)) return false;
                    flag = map.objects[map.objects.Count - 2];
                    ReserveClearance(x, y, 1, 1, 2);
                    if (UsesIslandHubs) RequirePair(x, y, 1, 1);
                    else
                    {
                        islandFlags.Add(flag);
                        islandFlags.Add(map.objects[map.objects.Count - 1]);
                    }
                    return true;
                }
                if (landform == Landform.MarshIslets)
                {
                    for (int y = Math.Max(12, zone.y + marginY); y < Math.Min(cy - 6, zone.y + zone.h - marginY); y++)
                    for (int x = Math.Max(12, zone.x + marginX); x < Math.Min(w - 12, zone.x + zone.w - marginX); x++)
                    {
                        if (map.ClassAt(x, y) != ZClass.Ground || reserved[Index(x, y)] ||
                            !FlagKeepsBridgeClearance(x, y) || !FlagKeepsBridgeClearance(w - 1 - x, h - 1 - y) ||
                            !Enumerable.Range(y - 5, 11).Any(row => Enumerable.Range(x - 6, 13).Any(column => WetAt(column, row))) ||
                            !CanHostFactory(x, y) || !Island(x, y) || !Pair(7, 0, x, y, 1, 1)) continue;
                        flag = map.objects[map.objects.Count - 2];
                        islandFlags.Add(flag);
                        islandFlags.Add(map.objects[map.objects.Count - 1]);
                        return true;
                    }
                }
                return false;

                bool CanHostFactory(int x, int y)
                {
                    factorySites ??= FactorySites().ToArray();
                    return factorySites.Any(site => Math.Abs(site.X - x) + Math.Abs(site.Y - y) <= 18 &&
                        !new Footprint(site.X - 2, site.Y - 2, 4, 5).Inflate(2).Contains(x, y));
                }

                IEnumerable<(int X, int Y)> FactorySites()
                {
                    for (int row = zone.y + 1; row + 5 < Math.Min(cy, zone.y + zone.h); row++)
                    for (int column = zone.x + 1; column + 4 < zone.x + zone.w; column++)
                    {
                        if (column < 7 || column + 4 > w - 7 || row < 7 ||
                            InJunction(new Footprint(column, row, 4, 5)) ||
                            !AssetHasRoad(roads, column, row, 4, 5) || !HasBuildingClearance(column, row, 4, 5, 2) ||
                            !KeepsObjectClearance(new Footprint(column, row, 4, 5), 2)) continue;
                        if (UsesIslandHubs && !islandHubs.Any(hub => hub.Contains(column, row) && hub.Contains(column + 3, row + 4)))
                            continue;
                        yield return (column + 2, row + 2);
                    }
                }
            }

            bool NearFort(int x, int y, int fx, int fy, int exit)
            {
                var body = new Footprint(fx, fy, FortWidth, 12);
                var apron = new Footprint(fx, exit, FortWidth, ExitDepth);
                return body.Inflate(9).Contains(x, y) || apron.DistanceSquared(x, y) < 14 * 14;
            }

            bool FlagHasRockClearance(int x, int y)
            {
                for (int dy = -2; dy <= 2; dy++)
                for (int dx = -2; dx <= 2; dx++)
                    if (map.ClassAt(x + dx, y + dy) == ZClass.Impassable) return false;
                return true;
            }

            void ReserveClearance(int x, int y, int width, int height, int margin)
            {
                for (int dy = Math.Max(-margin, -y); dy < Math.Min(height + margin, h - y); dy++)
                for (int dx = Math.Max(-margin, -x); dx < Math.Min(width + margin, w - x); dx++)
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
                for (int dx = -2; dx <= width + 1; dx++)
                    if (map.ClassAt(x + dx, y + dy) > ZClass.Road) return false;
                return !map.objects.Any(obj => obj.ot == 2 && (Overlaps(obj, x, y) || Overlaps(obj, w - x - width, h - y - height)));

                bool Overlaps(ZMapData.Obj obj, int bx, int by)
                {
                    var (bw, bh) = ZWorld.BuildingSize(obj.Type, obj.extra_links);
                    return obj.x < bx + width + 2 && obj.x + bw > bx - 2 &&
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


            bool TryNear(int kind, int type, int x, int y, int width, int height, ZMapData.Zone zone = null,
                int tech = 1, Func<int,int,bool> acceptable = null, bool owned = false, int maximumDistance = 13)
            {
                for (int distance = 0; distance <= maximumDistance; distance++)
                for (int dy = -distance; dy <= distance; dy++)
                for (int dx = -distance; dx <= distance; dx++)
                {
                    if (Math.Abs(dx) + Math.Abs(dy) != distance) continue;
                    int tx = x + dx, ty = y + dy;
                    if (tx < 3 || ty < 3 || tx + width >= w - 3 || ty + height >= cy) continue;
                    if (zone != null && (!Inside(zone, tx, ty) || !Inside(zone, tx + width - 1, ty + height - 1))) continue;
                    int clearance = kind == 2 && type == 3 ? 3 : 2;
                    if (kind == 2 && !HasBuildingClearance(tx, ty, width, height, clearance)) continue;
                    if (kind == 2 && (InJunction(new Footprint(tx, ty, width, height)) ||
                        tx < 7 || tx + width > w - 7 || ty < 7 || ty + height > h - 7)) continue;
                    if (kind == 7 && type == 0 && !FlagHasRockClearance(tx, ty)) continue;
                    if (acceptable != null && !acceptable(tx, ty)) continue;
                    if (kind == 2 && !KeepsObjectClearance(new Footprint(tx, ty, width, height), kind)) continue;
                    bool free = true;
                    for (int j = ty; j < ty + height; j++)
                    for (int i = tx; i < tx + width; i++)
                        free &= !reserved[Index(i, j)] && map.classes[Index(i, j)] == (int)ZClass.Ground;
                    if (!free || !Pair(kind, type, tx, ty, width, height, owned, tech)) continue;
                    if (kind == 2) ReserveClearance(tx, ty - clearance + 1, width, height + 2 * (clearance - 1), 1);
                    if (kind == 2 && type == 3)
                    {
                        required.Add(Index(tx + 2, ty + 6));
                        required.Add(Index(w - tx - width + 2, h - ty - height + 6));
                    }
                    return true;
                }
                return false;

            }

            void BakeTileFallback()
            {
                // Generated grids normally use semantic classes. Arctic ice uses existing native art.
                map.tiles = frozenShore.Count == 0 && jungleCliffArt.Count == 0 ? Array.Empty<int>() : new int[w * h];
                foreach (int tile in frozenShore)
                    if (map.classes[tile] == (int)ZClass.Ground) map.tiles[tile] = OzPortfolioMap.GeneratedIceTile;
                foreach (var (tile, art) in jungleCliffArt) map.tiles[tile] = art;
            }

            internal bool CanReachObjectives()
            {
                var blocked = OpeningObstacles();
                var seen = new bool[w * h];
                var queue = new Queue<int>();
                int start = required[0];
                Scan();
                if (!required.All(Connected) || !HasVariedObjectives()) return false;
                if (islandFlags.Count == 0) return true;
                var infantry = new[] { "blue", "red" }.Select(owner =>
                    TravelDistances(blocked, map.objects.Where(obj => obj.ot == 5 && obj.owner == owner)
                        .Select(obj => Index(obj.x, obj.y)), vehicle: false, swim: true)).ToArray();
                return islandFlags.All(flag =>
                {
                    int target = Index(flag.x, flag.y);
                    return !Connected(target) && infantry.All(route => route[target] >= 0);
                });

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

// OpenZ-VK (GPL-3.0).
using System;
using System.Collections.Generic;
using System.Linq;

namespace OpenZ.Sim
{
    internal static partial class OzPortfolioGenerator
    {
        sealed partial class Layout
        {
            const int ParallelGap = 6, ParallelLength = 8, ExitGunSetback = 20, ExitTowerSetback = 21;
            const int LandingDepth = 4;
            // These names describe the contest, and remain stable in saved maps.
            enum Composition
            {
                Spine,       // The opening follows a principal axis to the shared front.
                OffsetBanks, // Fronts meet across staggered approaches.
                Crossroads,  // Junctions split movement between valuable destinations.
                Flanks,      // Outer sectors carry the main reinforcements or prizes.
                Lagoon,      // Island landings or a circuit around a major lake shape the front.
                Confluence,  // Several banks or crossing approaches meet.
                Repair,      // Restoring a broken crossing changes the network.
                Marsh,       // Slow ground separates alternate dry approaches.
                Breach,      // Clearing a tactical rock formation changes an opening.
                Depot        // A stockpile or concentrated industrial site is an opening prize.
            }
            enum Landform { Basins, Branches, IceIslets, MarshIslets, IslandChain, IslandCrosses, MarshReach, JungleShelf,
                FlankOases, FlankRiver, OasisIslets,
                LavaTongues, LavaRiver, InlandLava, Canal, InlandCanal }
            enum Axis { Straight, Offset, Transverse }
            enum Links { Belt, Elbows, Junctions }
            enum RockLayout { Passes, Boundaries, Enclosures }
            enum RockProfile { Masses, Ribs, Fissures }
            Composition composition;
            Landform landform;
            Axis axis;
            Links links;
            RockLayout rockLayout;
            RockProfile rockProfile;
            bool transverseCrossings => axis == Axis.Transverse;
            bool UsesIslandHubs => landform is Landform.IslandChain or Landform.IslandCrosses;
            bool UsesInfantryIsland => landform is Landform.IceIslets or Landform.MarshIslets or Landform.OasisIslets;
            bool UsesFlankWater => landform is Landform.FlankOases or Landform.FlankRiver or Landform.OasisIslets;
            ZMapData.Zone centralSector;
            ZMapData.Obj centralFlag;
            internal string Style => composition.ToString();
            RockProfile RealizedRockProfile => rockProfile == RockProfile.Fissures && rockFissures.Count == 0
                ? RockProfile.Masses : rockProfile;
            internal string Plan => $"{landform}/{axis}/{links}/{rockLayout}/{RealizedRockProfile}";
            bool RequireRockDensity => settings.advanced && settings.rocks >= 2;
            int RockDensityFloor => map.planet switch
            {
                "desert" => 300, "volcanic" => 280, "arctic" => 210, "jungle" => 140, _ => 250
            };
            int RockDensityTarget => map.planet switch
            {
                "desert" => 438, "volcanic" => 427, "arctic" => 444, "jungle" => 206, _ => 334
            };

            void SelectPlan()
            {
                // The composition expresses the intended contest. Each factor below
                // chooses how that contest is laid out, subject to physical constraints.
                var compatible = new List<Composition> { Composition.Spine, Composition.OffsetBanks, Composition.Crossroads,
                    Composition.Flanks, Composition.Depot };
                if (map.planet == "arctic") compatible.Add(Composition.Lagoon);
                if (map.planet == "jungle") compatible.Add(Composition.Marsh);
                if (bridgeMode >= 2) compatible.Add(Composition.Confluence);
                if (bridgeMode >= 3) compatible.Add(Composition.Repair);
                if (rockCount > 0) compatible.Add(Composition.Breach);
                composition = settings.advanced && !randomizedSettings && settings.route == 1 ? Composition.Spine :
                    settings.advanced && !randomizedSettings && settings.route == 2 ? Composition.OffsetBanks :
                    compatible[random.Next(compatible.Count)];
                axis = bridgeMode == 2 && !volcanic && random.Next(3) == 0
                    ? Axis.Transverse : random.Next(2) == 0 ? Axis.Straight : Axis.Offset;
                if (settings.advanced && !randomizedSettings && settings.route != 0)
                    axis = settings.route == 1 ? Axis.Straight : Axis.Offset;
                links = (Links)random.Next(3);
                rockLayout = (RockLayout)random.Next(3);
                landform = map.planet switch
                {
                    "volcanic" => bridgeMode == 1 ? Landform.LavaTongues : bridgeMode >= 3 ? Landform.InlandLava : Landform.LavaRiver,
                    "arctic" or "city" or "desert" when randomizedSettings && bridgeMode == 2 && w >= 110 && h >= 104 &&
                        cols <= 4 && random.Next(map.planet == "arctic" ? 3 : 6) == 0 =>
                            random.Next(3) == 0 ? Landform.IslandCrosses : Landform.IslandChain,
                    "city" when bridgeMode >= 2 => bridgeMode >= 3 ? Landform.InlandCanal : Landform.Canal,
                    "arctic" when settings.advanced && settings.infantry > 0 ||
                        randomizedSettings && random.Next(3) != 0 => Landform.IceIslets,
                    "arctic" => Landform.Basins,
                    "desert" when randomizedSettings && bridgeMode == 1 && random.Next(3) != 0 =>
                        random.Next(3) == 0 ? Landform.OasisIslets : Landform.FlankOases,
                    "desert" when randomizedSettings && w >= 98 && h >= 90 && random.Next(3) == 0 => Landform.FlankRiver,
                    "jungle" when randomizedSettings && transverseCrossings => Landform.MarshReach,
                    "jungle" when randomizedSettings && random.Next(3) == 0 => Landform.MarshIslets,
                    "jungle" when randomizedSettings && random.Next(3) == 0 => Landform.JungleShelf,
                    _ => random.Next(2) == 0 ? Landform.Basins : Landform.Branches
                };
                if (settings.portfolioDraw)
                {
                    if (settings.mainRoutes == MainRoutes.Varied && settings.referenceJunctions)
                        links = Links.Junctions;
                    switch (settings.mainRoutes)
                    {
                        case MainRoutes.Direct:
                            composition = Composition.Spine;
                            axis = Axis.Straight;
                            if (landform == Landform.FlankRiver) landform = Landform.Branches;
                            break;
                        case MainRoutes.Crossroads:
                            composition = Composition.Crossroads;
                            links = Links.Junctions;
                            break;
                        case MainRoutes.Detours:
                            composition = Composition.OffsetBanks;
                            axis = Axis.Offset;
                            break;
                    }
                    if (settings.mainRoutes == MainRoutes.IslandLinks || settings.specialty == Specialty.IslandOutposts)
                        landform = settings.forts != 1 && random.Next(3) == 0 ? Landform.IslandCrosses : Landform.IslandChain;
                    else if (settings.mainRoutes == MainRoutes.Direct && UsesIslandHubs)
                        landform = map.planet == "city" ? Landform.Canal : Landform.Basins;
                }
                rockProfile = (RockProfile)random.Next(3);
            }

            void SelectCrossingSites()
            {
                if (UsesIslandHubs) axis = Axis.Offset;
                if (landform == Landform.FlankRiver) axis = Axis.Offset;
            }

            readonly struct Footprint
            {
                internal readonly int X, Y, W, H;
                internal int Right => X + W;
                internal int Bottom => Y + H;
                internal Footprint(int x, int y, int width, int height) => (X, Y, W, H) = (x, y, width, height);
                internal bool Contains(int x, int y) => x >= X && x < Right && y >= Y && y < Bottom;
                internal bool Intersects(Footprint other) => X < other.Right && other.X < Right && Y < other.Bottom && other.Y < Bottom;
                internal int Gap(Footprint other) => Math.Max(
                    Math.Max(X - other.Right, other.X - Right), Math.Max(Y - other.Bottom, other.Y - Bottom));
                internal Footprint Inflate(int space) => new Footprint(X - space, Y - space, W + space * 2, H + space * 2);
                internal int DistanceSquared(int x, int y)
                {
                    int dx = Math.Max(0, Math.Max(X - x, x - Right)), dy = Math.Max(0, Math.Max(Y - y, y - Bottom));
                    return dx * dx + dy * dy;
                }
            }

            static Footprint Bounds(ZMapData.Obj item)
            {
                if (item.kind == "map_item:rock") return new Footprint(item.x, item.y + 2, 1, 1);
                var (ow, oh) = item.ot == 2 ? ZWorld.BuildingSize(item.Type, item.extra_links) :
                    item.ot is 3 or 4 ? (2, 2) : (1, 1);
                return new Footprint(item.x, item.y, ow, oh);
            }

            bool InJunction(Footprint obj) => obj.Intersects(new Footprint(cx - 14, cy - 14, 28, 28));

            bool HasBiomeCoverage()
            {
                int minimum = map.planet switch { "arctic" => 17, "jungle" => 5, "volcanic" => bridgeMode >= 2 ? 9 : 6, _ => 0 };
                int area = volcanic ? map.lava.Count(tile => tile > 0) : map.classes.Count(tile =>
                    tile is (int)ZClass.Water or (int)ZClass.DeepWater);
                return area * 100 >= map.classes.Length * minimum;
            }

            bool IsWetTile(int tile) => map.lava[tile] > 0 ||
                map.classes[tile] is (int)ZClass.Water or (int)ZClass.DeepWater;

            readonly List<HashSet<int>> wetRegions = new();
            readonly List<Footprint> islandHubs = new();
            readonly HashSet<int> frozenShore = new();
            readonly Dictionary<int, int> jungleCliffArt = new();

            bool DrawJungleShelf()
            {
                var sites = new List<(int Along, int Across, int Length, bool Vertical)>();
                foreach (bool vertical in new[] { false, true })
                {
                    int acrossLimit = vertical ? w - 9 : cy - 8;
                    int alongLimit = vertical ? cy - 3 : w - 9;
                    for (int across = 9; across < acrossLimit; across++)
                    {
                        int run = 0;
                        for (int along = 9; along < alongLimit; along++)
                        {
                            int Cell(int offset) => vertical ? Index(across + offset, along) : Index(along, across + offset);
                            bool road = map.classes[Cell(0)] == (int)ZClass.Road && map.classes[Cell(1)] == (int)ZClass.Road;
                            bool clear = road && new[] { -6, -5, -4, -3, -2, 3, 4, 5, 6, 7 }.All(offset =>
                                !reserved[Cell(offset)] && map.classes[Cell(offset)] == (int)ZClass.Ground);
                            run = clear ? run + 1 : 0;
                            if (run is 11 or 15 or 19) sites.Add((along - run + 1, across, run, vertical));
                        }
                    }
                }
                if (sites.Count == 0) return false;
                var site = sites.OrderByDescending(option => option.Length).ThenBy(_ => random.Next(10000)).First();
                int down = site.Vertical ? 75 : 77, up = site.Vertical ? 70 : 74;
                for (int n = 0; n < site.Length; n++)
                {
                    int depth = n > 2 && n < site.Length - 3 ? 5 : 4;
                    DrawGully(-1 - depth);
                    DrawGully(3);

                    void DrawGully(int first)
                    {
                        for (int across = 0; across < depth; across++)
                        {
                            int side = site.Across + first + across, along = site.Along + n;
                            int tile = site.Vertical ? Index(side, along) : Index(along, side);
                            int art = across == 0 ? down : across == depth - 1 ? up : OzPortfolioMap.GeneratedJungleRavineFloor;
                            jungleCliffArt.Add(tile, art);
                            jungleCliffArt.Add(Mirror(tile), art == down ? up : art == up ? down : art);
                            reserved[tile] = reserved[Mirror(tile)] = true;
                            map.classes[tile] = map.classes[Mirror(tile)] = (int)ZClass.Impassable;
                        }
                    }
                }
                return true;
            }

            Footprint IslandFootprint()
            {
                bool openLake = map.planet == "arctic";
                bool crossroads = landform == Landform.IslandCrosses;
                int centre = cx - (CloseIslandForts ? Math.Min(26, w / 4) :
                    crossroads ? Math.Min(29, w / 5) : Math.Min(openLake ? 25 : 23, w / 6));
                int depth = (crossroads ? 17 : openLake ? 14 : 12) + wet;
                int islandWidth = crossroads ? 26 : settings.portfolioDraw ? 24 : 20;
                return new Footprint(centre - islandWidth / 2, cy - depth, islandWidth, 2 * depth);
            }

            bool CloseIslandForts => settings.portfolioDraw && UsesIslandHubs && settings.forts == 1;
            double IslandLakeDepth => map.planet == "arctic" && CloseIslandForts ? .285 :
                map.planet == "arctic" || landform == Landform.IslandCrosses ? .255 : .205;

            bool FortBlocksIslandApproach(int x, int y)
            {
                var island = IslandFootprint();
                if (CloseIslandForts)
                {
                    // Keep the fort and its dry peninsula between the two island approaches.
                    int oppositeBank = w - island.Right;
                    if (x - 6 < island.Right + 2 || x + FortWidth + 6 > oppositeBank - 2 ||
                        y + 12 + ExitDepth > cy - 6) return true;
                }
                int northBank = cy - (int)(h * IslandLakeDepth);
                if (y + 12 + ExitDepth + BridgeSetback < northBank) return false;
                int lane = island.X + island.W / 2 - 2;
                return Crosses(lane) || Crosses(w - lane - 4);

                bool Crosses(int deck) => deck - BridgeSetback < x + FortWidth && deck + 4 + BridgeSetback > x;
            }

            void DrawIslandChain()
            {
                bool openLake = map.planet == "arctic";
                bool crossroads = landform == Landform.IslandCrosses;
                if (CloseIslandForts)
                {
                    int backshore = cy - (int)(h * IslandLakeDepth) - 4;
                    int apron = fortY + 12 + ExitDepth;
                    if (apron > backshore)
                        Keep(fortX - 6, backshore, FortWidth + 12, apron - backshore);
                }
                bool wideBasin = openLake && CloseIslandForts;
                Ellipse(cx - .5, cy - .5, w * (wideBasin ? .43 : crossroads || openLake ? .41 : .34),
                    h * IslandLakeDepth, ZClass.Water);
                var island = IslandFootprint();
                islandHubs.Add(island);
                islandHubs.Add(new Footprint(w - island.Right, h - island.Bottom, island.W, island.H));
                for (int y = island.Y; y < island.Bottom; y++)
                for (int x = island.X; x < island.Right; x++)
                {
                    if ((x < island.X + 2 || x >= island.Right - 2) &&
                        (y < island.Y + 2 || y >= island.Bottom - 2)) continue;
                    int tile = Index(x, y);
                    map.classes[tile] = map.classes[Mirror(tile)] = (int)ZClass.Ground;
                }
            }

            bool PlanIslandDecks(List<ZMapData.Obj> bridges)
            {
                var left = islandHubs[0];
                int centre = left.X + left.W / 2 - 2;
                foreach (int column in new[] { centre, w - centre - 4 })
                {
                    int top = left.Y - 1;
                    while (top > 6 && WetAt(column + 1, top) && WetAt(column + 2, top)) top--;
                    int length = left.Y - top + 1;
                    if (length is < 7 or > 34) return false;
                    var north = Item(2, 6, column, top);
                    var south = Item(2, 6, w - column - 4, h - top - length);
                    north.extra_links = south.extra_links = length - 5;
                    bridges.Add(north);
                    bridges.Add(south);
                }
                int sideways = islandHubs[1].X - left.Right + 2;
                if (sideways is < 7 or > 34) return false;
                var link = Item(2, 7, left.Right - 1, cy - 2);
                link.extra_links = sideways - 5;
                bridges.Add(link);
                if (landform == Landform.IslandCrosses)
                {
                    int west = left.X - 1;
                    while (west > 6 && WetAt(west, cy - 1) && WetAt(west, cy)) west--;
                    int length = left.X - west + 1;
                    if (length is < 7 or > 34) return false;
                    var approach = Item(2, 7, west, cy - 2);
                    var opposite = Item(2, 7, w - west - length, cy - 2);
                    approach.extra_links = opposite.extra_links = length - 5;
                    bridges.Add(approach);
                    bridges.Add(opposite);
                }
                return bridges.All(bridge =>
                {
                    var box = Bounds(bridge);
                    return !BridgeConflicts(box.X, box.Y, box.W, box.H, fortX, fortY, 12, fortY + 12) &&
                        !BridgeConflicts(box.X, box.Y, box.W, box.H, botFortX, botFortY, 11, botFortY - ExitDepth) &&
                        BridgeMouths(bridge).All(mouth => !map.objects.Any(o => mouth.Intersects(Bounds(o))));
                });
            }

            void PaveIslandLinks()
            {
                var left = islandHubs[0];
                int column = left.X + left.W / 2 - 1;
                Road(column, left.Y, column, left.Bottom - 2);
                Road(column, cy - 1, left.Right - 1, cy - 1);
                if (landform == Landform.IslandCrosses)
                    Road(left.X, cy - 1, column, cy - 1);
            }

            void FreezeShore()
            {
                // This is the traversable native Arctic ice artwork, with the ground movement class.
                var shores = new List<int>();
                for (int y = 12; y < cy - 14; y++)
                for (int x = 14; x < w - 14; x++)
                {
                    int tile = Index(x, y);
                    if (map.classes[tile] == (int)ZClass.Water && !reserved[tile] &&
                        new[] { tile - 1, tile + 1, tile - w, tile + w }.Any(next =>
                            map.classes[next] == (int)ZClass.Ground && !reserved[next]))
                        shores.Add(tile);
                }
                if (shores.Count == 0) return;
                int anchor = shores[random.Next(shores.Count)], ax = anchor % w, ay = anchor / w;
                var queue = new Queue<int>();
                queue.Enqueue(anchor);
                while (queue.TryDequeue(out int tile))
                {
                    int dx = tile % w - ax, dy = tile / w - ay;
                    if (dx * dx * 2 + dy * dy * 3 > 90 || tile / w >= cy - 6 ||
                        map.classes[tile] != (int)ZClass.Water || reserved[tile]) continue;
                    int opposite = Mirror(tile);
                    map.classes[tile] = map.classes[opposite] = (int)ZClass.Ground;
                    frozenShore.Add(tile);
                    frozenShore.Add(opposite);
                    queue.Enqueue(tile - 1);
                    queue.Enqueue(tile + 1);
                    queue.Enqueue(tile - w);
                    queue.Enqueue(tile + w);
                }
            }

            bool HasIslandObjectives()
            {
                if (map.planet != "arctic" && !UsesInfantryIsland && !UsesIslandHubs) return true;
                var land = map.classes.Select(c => c <= (int)ZClass.Road).ToArray();
                foreach (var bridge in Bridges)
                {
                    var box = Bounds(bridge);
                    for (int y = box.Y; y < box.Bottom; y++)
                        Array.Fill(land, false, Index(box.X, y), box.W);
                }
                var occupied = map.objects.Where(o => o.kind == "map_item:flag" || o.ot == 2 && o.oid < 2)
                    .Select(o => Index(o.x, o.y)).ToHashSet();
                var developed = map.objects.Where(o => o.ot == 3 || o.ot == 2 && o.oid == 4)
                    .Select(o => Index(o.x, o.y)).ToHashSet();
                var queue = new Queue<int>();
                int hubs = 0;
                for (int start = 0; start < land.Length; start++)
                {
                    if (!land[start]) continue;
                    int size = 0, shore = 0;
                    bool objective = false, facility = false, mainland = false, hub = false;
                    Visit(start);
                    while (queue.TryDequeue(out int tile))
                    {
                        int x = tile % w, y = tile / w;
                        size++;
                        mainland |= x < 11 || y < 11 || x >= w - 11 || y >= h - 11;
                        objective |= occupied.Contains(tile);
                        facility |= developed.Contains(tile);
                        hub |= islandHubs.Any(box => box.Contains(x, y));
                        if (x != 0) Visit(tile - 1);
                        if (x != w - 1) Visit(tile + 1);
                        if (y != 0) Visit(tile - w);
                        if (y != h - 1) Visit(tile + w);
                    }
                    if (mainland || shore < 12 || size < 24) continue;
                    if (!objective || hub && !facility) return false;
                    if (hub) hubs++;

                    void Visit(int tile)
                    {
                        if (map.classes[tile] == (int)ZClass.Water) shore++;
                        if (!land[tile]) return;
                        land[tile] = false;
                        queue.Enqueue(tile);
                    }
                }
                return !UsesIslandHubs || hubs == 2;
            }

            bool TrimUnservedRoadEnds()
            {
                var blocked = OpeningObstacles();
                var paved = new bool[w * h];
                var cannonClearance = map.objects.Where(o => o.ot == 3 && o.owner == "neutral")
                    .Select(o => Bounds(o).Inflate(2)).ToArray();
                ReadPavement();
                // Close short, dry gaps where an axial road points at another paved lane.
                foreach (int start in Enumerable.Range(0, paved.Length).Where(tile => paved[tile]))
                {
                    if (start > OppositeSquare(start)) continue;
                    int[] neighbours = RoadNeighbours(start).Where(tile => paved[tile]).ToArray();
                    if (neighbours.Length != 1) continue;
                    int direction = start - neighbours[0];
                    for (int step = 2; step <= 5; step++)
                    {
                        int target = start + step * direction;
                        if (!ValidSquare(target) || !paved[target]) continue;
                        if (Math.Abs(direction) == 1 && start / w != target / w) break;
                        var cells = Enumerable.Range(1, step - 1).SelectMany(n => Square(start + n * direction)).Distinct();
                        if (!cells.All(tile => CanPaveDry(tile) && !blocked[tile] &&
                            !cannonClearance.Any(box => box.Contains(tile % w, tile / w)) &&
                            (!reserved[tile] || map.classes[tile] == (int)ZClass.Road))) break;
                        if (TryDryRoad(cells)) ReadPavement();
                        break;
                    }
                }

                var retained = new bool[paved.Length];
                foreach (var obj in map.objects)
                {
                    if (obj.kind == "map_item:flag" || obj.ot is 3 or 4 && obj.owner == "neutral")
                        MarkApproach(obj.x, obj.y);
                    else if (obj.ot == 2 && obj.oid < 6)
                    {
                        var box = Bounds(obj);
                        MarkApproach(box.X + box.W / 2 - 1, obj.oid == 1 ? box.Y - 2 : box.Bottom,
                            essential: obj.oid < 2);
                    }
                }
                foreach (var bridge in Bridges)
                {
                    for (int row = 0; row < bridge.extra_links + 4; row++)
                    {
                        int tile = DeckTile(bridge, 1, row);
                        retained[tile] = retained[OppositeSquare(tile)] = true;
                    }
                    foreach (var mouth in BridgeMouths(bridge))
                        MarkApproach(mouth.X + 1, mouth.Y + 1, essential: true);
                }

                var degree = new int[paved.Length];
                var leaves = new Queue<int>();
                for (int tile = 0; tile < paved.Length; tile++)
                {
                    if (!paved[tile]) continue;
                    degree[tile] = RoadNeighbours(tile).Count(next => paved[next]);
                    if (degree[tile] <= 1 && !retained[tile]) leaves.Enqueue(tile);
                }
                while (leaves.TryDequeue(out int tile))
                {
                    if (!paved[tile]) continue;
                    paved[tile] = false;
                    foreach (int next in RoadNeighbours(tile))
                        if (paved[next] && --degree[next] <= 1 && !retained[next]) leaves.Enqueue(next);
                }
                // Cycles without a destination also survive leaf trimming.
                var served = new bool[paved.Length];
                var network = new Queue<int>();
                for (int tile = 0; tile < paved.Length; tile++)
                    if (paved[tile] && retained[tile])
                    {
                        served[tile] = true;
                        network.Enqueue(tile);
                    }
                while (network.TryDequeue(out int tile))
                    foreach (int next in RoadNeighbours(tile))
                        if (paved[next] && !served[next])
                        {
                            served[next] = true;
                            network.Enqueue(next);
                        }
                var keep = new bool[paved.Length];
                for (int tile = 0; tile < paved.Length; tile++)
                    if (served[tile])
                        foreach (int cell in Square(tile)) keep[cell] = keep[Mirror(cell)] = true;
                for (int tile = 0; tile < keep.Length; tile++)
                    if (!keep[tile] && map.classes[tile] == (int)ZClass.Road)
                    {
                        map.classes[tile] = (int)ZClass.Ground;
                        if (!protectedClearance.Contains(tile)) reserved[tile] = false;
                    }
                return HasEnoughRoads() && HasParallelRoadClearance();

                void ReadPavement()
                {
                    for (int y = 0; y < h - 1; y++)
                    for (int x = 0; x < w - 1; x++)
                    {
                        int tile = Index(x, y);
                        paved[tile] = map.classes[tile] == (int)ZClass.Road && map.classes[tile + 1] == (int)ZClass.Road &&
                            map.classes[tile + w] == (int)ZClass.Road && map.classes[tile + w + 1] == (int)ZClass.Road;
                    }
                }

                bool ValidSquare(int tile) => tile >= 0 && tile < w * (h - 1) && tile % w < w - 1;
                int OppositeSquare(int tile) => Mirror(tile + w + 1);
                IEnumerable<int> Square(int tile) => new[] { tile, tile + 1, tile + w, tile + w + 1 };
                IEnumerable<int> RoadNeighbours(int tile) =>
                    new[] { tile - w, tile + w, tile % w > 0 ? tile - 1 : -1, tile % w < w - 2 ? tile + 1 : -1 }
                        .Where(ValidSquare);

                void MarkApproach(int x, int y, bool essential = false)
                {
                    int at = Index(x, y);
                    var seen = new HashSet<int>();
                    var queue = new Queue<(int Tile, int Steps)>();
                    foreach (int start in new[] { at, at - 1, at - w, at - w - 1 }) Visit(start, 0);
                    while (queue.TryDequeue(out var entry))
                    {
                        if (paved[entry.Tile] && (essential || LeadsTo(x, y, entry.Tile)))
                        {
                            retained[entry.Tile] = retained[OppositeSquare(entry.Tile)] = true;
                            return;
                        }
                        if (entry.Steps == (essential ? 12 : 8)) continue;
                        foreach (int next in RoadNeighbours(entry.Tile)) Visit(next, entry.Steps + 1);
                    }

                    void Visit(int tile, int steps)
                    {
                        if (ValidSquare(tile) && seen.Add(tile) && Square(tile).All(cell => CanPaveDry(cell) && !blocked[cell]))
                            queue.Enqueue((tile, steps));
                    }
                }

                bool LeadsTo(int x, int y, int tile)
                {
                    int[] branches = RoadNeighbours(tile).Where(next => paved[next]).ToArray();
                    if (branches.Length != 1) return branches.Length > 0;
                    int direction = tile - branches[0];
                    // A nearby target beside or behind a road tip does not require the
                    // tip itself. Leave room to approach the same target from the lane.
                    return direction switch
                    {
                        1 => x >= tile % w + 1 && Math.Abs(y - tile / w) <= 3,
                        -1 => x <= tile % w && Math.Abs(y - tile / w) <= 3,
                        _ when direction > 0 => y >= tile / w + 1 && Math.Abs(x - tile % w) <= 3,
                        _ => y <= tile / w && Math.Abs(x - tile % w) <= 3
                    };
                }
            }

            bool HasCityCanalOutlets()
            {
                if (map.planet != "city" || bridgeMode < 2) return true;
                int size = transverseCrossings ? w : h, length = transverseCrossings ? h : w;
                for (int i = 0; i < length; i++)
                    if (transverseCrossings ? WetAt(0, i) || WetAt(w - 1, i) : WetAt(i, 0) || WetAt(i, h - 1)) return false;
                int[] mouth = Enumerable.Range(1, size - 2).Where(i => transverseCrossings ? WetAt(i, 0) : WetAt(0, i)).ToArray();
                if (landform == Landform.InlandCanal || UsesIslandHubs) return mouth.Length == 0;
                return mouth.Length is >= 2 and <= 3 && mouth[mouth.Length - 1] - mouth[0] == mouth.Length - 1;
            }

            bool KeepConnectedTerrain()
            {
                int minimum = map.planet switch { "desert" => 100, "volcanic" => 110, "arctic" => 170, "jungle" => 130, _ => 150 };
                var wet = new byte[map.classes.Length];
                for (int tile = 0; tile < wet.Length; tile++)
                    if (IsWetTile(tile)) wet[tile] = 1;
                foreach (var bridge in Bridges)
                    for (int row = 0; row < bridge.extra_links + 5; row++)
                    {
                        if (wet[DeckTile(bridge, -1, row)] != 1 || wet[DeckTile(bridge, 4, row)] != 1) continue;
                        for (int lane = 0; lane < 4; lane++) wet[DeckTile(bridge, lane, row)] = 2;
                    }
                bool throughRequired = landform is Landform.Canal or Landform.LavaRiver or Landform.MarshReach;
                var region = new List<int>();
                var queue = new Queue<int>();
                bool through = false;
                for (int first = 0; first < wet.Length; first++)
                {
                    if (wet[first] == 0) continue;
                    region.Clear();
                    bool wetBridge = false, east = false, west = false;
                    Offer(first);
                    while (queue.TryDequeue(out int tile))
                    {
                        int x = tile % w;
                        west |= transverseCrossings ? tile / w == 0 : x == 0;
                        east |= transverseCrossings ? tile / w == h - 1 : x == w - 1;
                        if (x != 0) Offer(tile - 1);
                        if (x != w - 1) Offer(tile + 1);
                        Offer(tile - w);
                        Offer(tile + w);
                    }
                    if (region.Count >= minimum)
                    {
                        wetRegions.Add(new HashSet<int>(region));
                        through |= east && west;
                        continue;
                    }
                    if (wetBridge) return false;
                    foreach (int tile in region)
                    {
                        map.classes[tile] = (int)ZClass.Ground;
                        map.lava[tile] = 0;
                    }

                    void Offer(int tile)
                    {
                        if (tile < 0 || tile >= wet.Length || wet[tile] == 0) return;
                        if (wet[tile] == 1) region.Add(tile);
                        else wetBridge = true;
                        wet[tile] = 0;
                        queue.Enqueue(tile);
                    }
                }
                return wetRegions.Count > 0 && (!throughRequired || through && wetRegions.Count == 1);
            }

            bool HasMeaningfulWetTerrain()
            {
                var flags = map.objects.Where(o => o.kind == "map_item:flag" && !islandFlags.Contains(o))
                    .Select(o => Index(o.x, o.y)).ToArray();
                int[] targets = required.Take(2).Concat(flags).ToArray();
                var bridges = Bridges.ToArray();
                var blocked = OpeningObstacles();
                var pending = wetRegions.Where(region => !bridges.Any(bridge =>
                    Enumerable.Range(1, bridge.extra_links + 3).Count(row =>
                        region.Contains(DeckTile(bridge, -1, row)) && region.Contains(DeckTile(bridge, 4, row))) >= 4)).ToList();
                foreach (int start in targets)
                {
                    if (pending.Count == 0) break;
                    var entries = new[] { start, start - 1, start - w, start - w - 1 };
                    var current = TravelDistances(blocked, entries, weighted: true);
                    for (int i = pending.Count - 1; i >= 0; i--)
                    {
                        var dry = TravelDistances(blocked, entries, weighted: true, driedTerrain: pending[i]);
                        if (targets.Any(target => AccessCost(dry, target % w, target / w) >= 0 &&
                            AccessCost(current, target % w, target / w) - AccessCost(dry, target % w, target / w) >= 25))
                            pending.RemoveAt(i);
                    }
                }
                return pending.Count == 0;
            }

            internal bool HasServedFlanks()
            {
                var blocked = OpeningObstacles();
                var access = Enumerable.Repeat(-1, w * h).ToArray();
                var queue = new Queue<int>();
                foreach (var obj in map.objects)
                {
                    if (obj.kind != "map_item:flag" && obj.ot is not (2 or 3 or 4)) continue;
                    var box = Bounds(obj).Inflate(1);
                    for (int y = Math.Max(0, box.Y); y < Math.Min(h, box.Bottom); y++)
                    for (int x = Math.Max(0, box.X); x < Math.Min(w, box.Right); x++)
                        Visit(Index(x, y), 0);
                }
                for (int tile = 0; tile < access.Length; tile++)
                    if (map.classes[tile] == (int)ZClass.Road) Visit(tile, 0);
                while (queue.TryDequeue(out int tile))
                {
                    int steps = access[tile] + 1;
                    if (steps > 12) continue;
                    if (tile % w > 0) Visit(tile - 1, steps);
                    if (tile % w < w - 1) Visit(tile + 1, steps);
                    Visit(tile - w, steps);
                    Visit(tile + w, steps);
                }
                int limit = Math.Max(72, w * h / 170);
                return Covered(9, w / 4, 9, h - 9) && Covered(w * 3 / 4, w - 9, 9, h - 9) &&
                    Covered(9, w - 9, 9, h / 4) && Covered(9, w - 9, h * 3 / 4, h - 9);

                bool Covered(int left, int right, int top, int bottom)
                {
                    var unserved = new HashSet<int>();
                    for (int y = top; y < bottom; y++)
                    for (int x = left; x < right; x++)
                    {
                        int tile = Index(x, y);
                        if (access[tile] < 0 && Dry(tile)) unserved.Add(tile);
                    }
                    return LargestConnectedPocket(unserved).Count <= limit;
                }

                bool Dry(int tile) => tile >= 0 && tile < access.Length && !blocked[tile] && CanPaveDry(tile);
                void Visit(int tile, int steps)
                {
                    if (!Dry(tile) || access[tile] >= 0) return;
                    access[tile] = steps;
                    queue.Enqueue(tile);
                }
            }

            bool TerrainChangesApproach(HashSet<int> relief)
            {
                var blocked = OpeningObstacles();
                var targets = OpeningPrizes().Where(obj => relief.Any(tile =>
                    Math.Abs(tile % w - obj.x) + Math.Abs(tile / w - obj.y) <= 23)).ToArray();
                foreach (int start in required.Take(2))
                {
                    var actual = TravelDistances(blocked, new[] { start }, weighted: true);
                    var level = TravelDistances(blocked, new[] { start }, weighted: true, driedTerrain: relief);
                    if (targets.Any(obj => AccessCost(level, obj.x, obj.y) >= 0 &&
                        AccessCost(actual, obj.x, obj.y) - AccessCost(level, obj.x, obj.y) >= 25)) return true;
                }
                return false;
            }

            bool HasActiveCenter()
            {
                if (centralFlag != null) return CentralFlagIsFair(OpeningObstacles(), centralFlag);
                if (Bridges.Any(bridge => Bounds(bridge).DistanceSquared(cx, cy) <= 24 * 24)) return true;
                var blocked = OpeningObstacles();
                int[][] starts = required.Take(2).Select(start => TravelDistances(blocked, new[] { start }, weighted: true)).ToArray();
                var flags = map.objects.Where(o => o.kind == "map_item:flag" &&
                    Math.Abs(o.x - cx) <= w * .23 && Math.Abs(o.y - cy) <= h * .24).ToArray();
                foreach (var a in flags.Where(o => o.y < cy))
                foreach (var b in flags.Where(o => o.y >= cy))
                {
                    int dx = Math.Abs(a.x - b.x), dy = b.y - a.y;
                    if (Math.Max(dx, dy) is < 8 or > 34 || Math.Min(dx, dy) > 10) continue;
                    int first = AccessCost(starts[0], a.x, a.y), second = AccessCost(starts[1], b.x, b.y);
                    if (first < 0 || second < 0 || Math.Abs(first - second) > 8 * 5) continue;
                    int ia = Index(a.x, a.y);
                    var positions = new[] { ia, ia - 1, ia - w, ia - w - 1 };
                    int link = AccessCost(TravelDistances(blocked, positions, weighted: true), b.x, b.y);
                    if (link is >= 0 and <= 50 * 5) return true;
                }
                return false;
            }

            int ReserveCentralSector(int[] edges)
            {
                centralSector = null;
                const int depth = 8;
                if (!WantsCentralSector || cy - depth - edges[rows / 2 - 1] < 8) return 0;
                return depth;
            }

            bool WantsCentralSector => randomizedSettings && rows != 6 && bridgeMode == 1 &&
                composition is Composition.Spine or Composition.Lagoon && fortY + 12 < cy - 8;

            bool OwnsNorthCopy(ZMapData.Zone zone)
            {
                int mirroredY = h - zone.y - zone.h;
                return zone.y < mirroredY || zone.y == mirroredY && zone.x < w - zone.x - zone.w;
            }

            bool PlaceCentralFlag(bool[] blocked, int[] roads)
            {
                for (int distance = 0; distance <= 8; distance++)
                for (int y = cy - distance; y <= cy + distance; y++)
                for (int x = cx - distance; x <= cx + distance; x++)
                {
                    if (Math.Abs(x - cx) + Math.Abs(y - cy) != distance || !FlagSite(centralSector, x, y) ||
                        map.ClassAt(x, y) != ZClass.Ground || protectedClearance.Contains(Index(x, y)) ||
                        map.objects.Any(o => Bounds(o).Inflate(1).Contains(x, y)) ||
                        !FlagHasRockClearance(x, y) || AccessCost(roads, x, y) is < 0 or > 12) continue;
                    var flag = Item(7, 0, x, y);
                    if (!CentralFlagIsFair(blocked, flag)) continue;
                    centralFlag = flag;
                    map.objects.Add(flag);
                    required.Add(Index(x, y));
                    ReserveClearance(x, y, 1, 1, 2);
                    return true;
                }
                return false;
            }

            bool CentralFlagIsFair(bool[] blocked, ZMapData.Obj flag)
            {
                var vehicle = required.Take(2).Select(start => AccessCost(
                    TravelDistances(blocked, new[] { start }, weighted: true), flag.x, flag.y)).ToArray();
                if (vehicle.Any(distance => distance < 0) || Math.Abs(vehicle[0] - vehicle[1]) > 7) return false;
                int[] robots = new[] { "blue", "red" }.Select(owner =>
                    TravelDistances(blocked, map.objects.Where(o => o.ot == 5 && o.owner == owner).Select(o => Index(o.x, o.y)),
                        vehicle: false, weighted: true, swim: true)[Index(flag.x, flag.y)]).ToArray();
                return robots.All(distance => distance >= 0) && Math.Abs(robots[0] - robots[1]) <= 7;
            }

            ZMapData.Zone OwnershipSector(ZMapData.Obj obj) => map.zones.FirstOrDefault(zone =>
                obj.x >= zone.x && obj.x <= zone.x + zone.w && obj.y >= zone.y && obj.y <= zone.y + zone.h);

            Footprint ExitLane(ZMapData.Obj fort) => fort.oid == 0 ?
                new Footprint(fort.x + 3, fort.y + 12, 4, ExitDepth) :
                new Footprint(fort.x + 3, fort.y - ExitDepth, 4, ExitDepth);

            int SectorSetbackSquared(ZMapData.Zone zone, Footprint lane)
            {
                // In the game the complete cannon footprint must fit one tile inside the producing sector.
                int dx = Math.Max(0, Math.Max(zone.x + 2 - lane.Right, lane.X - (zone.x + zone.w - 2)));
                int dy = Math.Max(0, Math.Max(zone.y + 2 - lane.Bottom, lane.Y - (zone.y + zone.h - 2)));
                return dx * dx + dy * dy;
            }

            bool ProducerSafe(ZMapData.Zone zone) => map.objects.Where(o => o.ot == 2 && o.oid < 2)
                .All(fort => OwnershipSector(fort) == zone || SectorSetbackSquared(zone, ExitLane(fort)) >= ExitGunSetback * ExitGunSetback);

            bool HasSafeFortArtillery()
            {
                var forts = map.objects.Where(o => o.ot == 2 && o.oid < 2).ToArray();
                var producers = map.objects.Where(o => o.ot == 2 && (o.oid < 2 || o.oid is 4 or 5)).Select(OwnershipSector).Distinct().ToArray();
                if (producers.Contains(null) || producers.Any(zone => !ProducerSafe(zone))) return false;
                foreach (var fort in forts)
                {
                    var lane = ExitLane(fort);
                    if (map.objects.Any(o => o.ot == 3 && o.owner == "neutral" &&
                        lane.DistanceSquared(o.x + 1, o.y + 1) < ExitGunSetback * ExitGunSetback)) return false;
                    foreach (var other in forts.Where(o => o != fort))
                    foreach (int ox in new[] { 2, 8 })
                    foreach (int oy in new[] { 1, 4 })
                        if (lane.DistanceSquared(other.x + ox, other.y + oy) < ExitTowerSetback * ExitTowerSetback) return false;
                }
                return true;
            }

            bool AddStartingRadar()
            {
                var fort = map.objects.First(o => o.kind == "building:fort_front");
                var zone = OwnershipSector(fort);
                return TryNear(2, 2, fortX + 5, fortY - 5, 4, 3, zone, owned: true,
                    acceptable: (x, y) => x > zone.x && y > zone.y &&
                        x + 4 < zone.x + zone.w && y + 3 < zone.y + zone.h, maximumDistance: 19);
            }

            bool HasParallelRoadClearance() => HasParallelRoadClearance(out _);

            readonly struct ParallelConflict
            {
                internal readonly bool Horizontal;
                internal readonly int First, Second, Along;
                internal ParallelConflict(bool horizontal, int first, int second, int along) =>
                    (Horizontal, First, Second, Along) = (horizontal, first, second, along);
            }

            bool HasParallelRoadClearance(out ParallelConflict conflict)
            {
                var territories = new int[w * h];
                for (int id = 0; id < map.zones.Count; id++)
                {
                    var zone = map.zones[id];
                    for (int y = zone.y; y < zone.y + zone.h; y++)
                        Array.Fill(territories, id, Index(zone.x, y), zone.w);
                }
                ParallelConflict found = default;
                bool result = Scan(true, h, w) && Scan(false, w, h);
                conflict = found;
                return result;

                bool Scan(bool horizontal, int lanes, int length)
                {
                    var runs = new Dictionary<(int Left, int Right, bool Territory), (int Position, int Length)>();
                    for (int column = 0; column < length; column++)
                    {
                        int last = -1;
                        for (int row = 0; row < lanes; row++)
                        {
                            if (!Paved(row, column)) continue;
                            int start = row;
                            while (row + 1 < lanes && Paved(row + 1, column)) row++;
                            if (row == start) continue;
                            if (last >= 0)
                            {
                                int gap = start - last - 1;
                                bool same = territories[Tile(last, column)] == territories[Tile(start, column)];
                                if (gap > 0 && (gap < ParallelGap && Sustained(last, start, false, column) ||
                                    same && Sustained(last, start, true, column)))
                                {
                                    found = new ParallelConflict(horizontal, last, start, column - ParallelLength / 2);
                                    return false;
                                }
                            }
                            last = row;
                        }
                    }
                    return true;

                    bool Sustained(int left, int right, bool territory, int position)
                    {
                        var key = (left, right, territory);
                        runs.TryGetValue(key, out var previous);
                        int current = previous.Length > 0 && previous.Position == position - 1 ? previous.Length + 1 : 1;
                        runs[key] = (position, current);
                        return current >= ParallelLength;
                    }
                    int Tile(int a, int b) => horizontal ? Index(b, a) : Index(a, b);
                    bool Paved(int a, int b) => map.classes[Tile(a, b)] == (int)ZClass.Road;
                }
            }

            bool AlignTerritoriesWithRoads()
            {
                for (int attempt = 0; attempt < 4; attempt++)
                {
                    if (HasParallelRoadClearance(out var conflict)) return true;
                    if (conflict.Second - conflict.First - 1 < ParallelGap || centralSector != null ||
                        !MoveRoadBoundary(conflict) || !UsableTerritoryRectangles() || !FortsStayInOwnTerritories())
                        return false;
                }
                return HasParallelRoadClearance();
            }

            bool MoveRoadBoundary(ParallelConflict conflict)
            {
                int extent = conflict.Horizontal ? h : w;
                int split = (conflict.First + conflict.Second + 1) / 2;
                var room = map.zones.First(zone => Contains(zone, conflict.First, conflict.Along));
                if (!Contains(room, conflict.Second, conflict.Along)) return false;
                int start = conflict.Horizontal ? room.y : room.x;
                int end = start + (conflict.Horizontal ? room.h : room.w);
                int[] borders = { start, end };
                foreach (int previous in borders.Where(border => border != 0 && border != extent && border * 2 != extent)
                    .OrderBy(border => Math.Abs(split - border)))
                {
                    if (conflict.Horizontal && (previous < cy) != (split < cy)) continue;
                    var lower = map.zones.Where(zone => End(zone) == previous && SameStrip(zone, room)).ToArray();
                    var upper = map.zones.Where(zone => Start(zone) == previous && SameStrip(zone, room)).ToArray();
                    if (lower.Length == 0 || upper.Length == 0 ||
                        lower.Any(zone => split - Start(zone) < 8) || upper.Any(zone => End(zone) - split < 8)) continue;
                    var changes = new Dictionary<ZMapData.Zone, (int Start, int End)>();
                    foreach (var zone in lower) Add(zone, Start(zone), split);
                    foreach (var zone in upper) Add(zone, split, End(zone));
                    foreach (var entry in changes)
                    {
                        if (conflict.Horizontal) (entry.Key.y, entry.Key.h) = (entry.Value.Start, entry.Value.End - entry.Value.Start);
                        else (entry.Key.x, entry.Key.w) = (entry.Value.Start, entry.Value.End - entry.Value.Start);
                    }
                    return true;

                    void Add(ZMapData.Zone zone, int left, int right)
                    {
                        var opposite = map.zones.First(other => other.x == w - zone.x - zone.w && other.y == h - zone.y - zone.h &&
                            other.w == zone.w && other.h == zone.h);
                        changes[zone] = (left, right);
                        changes[opposite] = (extent - right, extent - left);
                    }
                }
                return false;

                int Start(ZMapData.Zone z) => conflict.Horizontal ? z.y : z.x;
                int End(ZMapData.Zone z) => Start(z) + (conflict.Horizontal ? z.h : z.w);
                bool Contains(ZMapData.Zone z, int across, int along) =>
                    conflict.Horizontal ? Inside(z, along, across) : Inside(z, across, along);
                bool SameStrip(ZMapData.Zone a, ZMapData.Zone b) => conflict.Horizontal || a.y == b.y && a.h == b.h;
            }

            bool UsableTerritoryRectangles() => map.zones.All(zone => zone.w >= 8 && zone.h >= 8 &&
                zone.w * 3 <= 2 * w && zone.h * 3 <= 2 * h);

            bool FortsStayInOwnTerritories() => map.objects.Where(o => o.ot == 2 && o.oid < 2).All(fort =>
            {
                var zone = OwnershipSector(fort);
                return zone != null && Inside(zone, fort.x, fort.y) && Inside(zone, fort.x + FortWidth - 1, fort.y + 11);
            });

            IEnumerable<ZMapData.Obj> Bridges => map.objects.Where(o => o.ot == 2 && o.oid is 6 or 7);

            static IEnumerable<Footprint> BridgeMouths(ZMapData.Obj bridge)
            {
                var box = Bounds(bridge);
                if (bridge.oid == 6)
                {
                    yield return new Footprint(box.X, box.Y - LandingDepth, box.W, LandingDepth);
                    yield return new Footprint(box.X, box.Bottom, box.W, LandingDepth);
                }
                else
                {
                    yield return new Footprint(box.X - LandingDepth, box.Y, LandingDepth, box.H);
                    yield return new Footprint(box.Right, box.Y, LandingDepth, box.H);
                }
            }

            bool IsLateralBridge(ZMapData.Obj bridge)
            {
                var span = Bounds(bridge);
                return bridge.oid == 6 ? Math.Abs(span.X + span.W / 2 - cx) >= w * .18 :
                    Math.Abs(span.Y + span.H / 2 - cy) >= h * .18;
            }

            bool LateralBanksAreBalanced(ZMapData.Obj bridge, bool[] withDeckClosed, int from, int to)
            {
                if (!IsLateralBridge(bridge)) return true;
                var span = Bounds(bridge);
                var combat = map.objects.Where(o => o.owner == "neutral" && (o.ot == 3 || o.ot == 4 && o.oid != 6)).ToArray();
                var first = Equipment(from, firstBank: true);
                var second = Equipment(to, firstBank: false);
                return first.Length == second.Length && first.Zip(second,
                    (a, b) => a.Kind == b.Kind && Math.Abs(a.Cost - b.Cost) <= 6 * 5).All(match => match);

                (string Kind, int Cost)[] Equipment(int landing, bool firstBank)
                {
                    var travel = TravelDistances(withDeckClosed, new[] { landing }, vehicle: false, weighted: true);
                    var ready = new List<(string Kind, int Cost)>();
                    foreach (var obj in combat)
                    {
                        var box = Bounds(obj);
                        int coordinate = bridge.oid == 6 ? box.Y + 1 : box.X + 1;
                        int edge = bridge.oid == 6 ? firstBank ? span.Y : span.Bottom : firstBank ? span.X : span.Right;
                        if (firstBank ? coordinate >= edge : coordinate < edge) continue;
                        var approach = box.Inflate(1);
                        int best = 16 * 5 + 1;
                        for (int y = approach.Y; y < approach.Bottom; y++)
                        for (int x = approach.X; x < approach.Right; x++)
                        {
                            if (x < 0 || x >= w || y < 0 || y >= h) continue;
                            int cost = travel[Index(x, y)];
                            if (cost >= 0) best = Math.Min(best, cost);
                        }
                        if (best <= 16 * 5) ready.Add((obj.kind, best));
                    }
                    return ready.OrderBy(o => o.Kind, StringComparer.Ordinal).ThenBy(o => o.Cost).ToArray();
                }
            }

            bool[] islandBankEquipmentClearance;

            bool EquipmentAwayFromIslandBanks(int x, int y, int width, int height)
            {
                if (!CloseIslandForts) return true;
                if (islandBankEquipmentClearance == null)
                {
                    // Both banks of a lateral deck should have comparable opening equipment.
                    // Reserve that approach before placing the separate vehicle parks.
                    islandBankEquipmentClearance = new bool[w * h];
                    var opening = OpeningObstacles();
                    foreach (var bridge in Bridges.Where(IsLateralBridge))
                    {
                        var closed = (bool[])opening.Clone();
                        int length = bridge.extra_links + 5;
                        for (int row = 0; row < length; row++)
                        for (int lane = 1; lane <= 2; lane++)
                            closed[DeckTile(bridge, lane, row)] = true;
                        var costs = TravelDistances(closed, new[] { DeckTile(bridge, 1, -2), DeckTile(bridge, 1, length) },
                            vehicle: false, weighted: true);
                        for (int tile = 0; tile < costs.Length; tile++)
                            if (costs[tile] is >= 0 and <= 16 * 5)
                                islandBankEquipmentClearance[tile] = islandBankEquipmentClearance[Mirror(tile)] = true;
                    }
                }
                for (int row = Math.Max(0, y - 1); row < Math.Min(h, y + height + 1); row++)
                for (int column = Math.Max(0, x - 1); column < Math.Min(w, x + width + 1); column++)
                    if (islandBankEquipmentClearance[Index(column, row)]) return false;
                return true;
            }

            bool FlagKeepsBridgeClearance(int x, int y)
            {
                var flag = new Footprint(x, y, 1, 1);
                foreach (var bridge in Bridges)
                {
                    var box = Bounds(bridge);
                    if (flag.Gap(box) < 4) return false;
                    var (ax, ay, bx, by) = bridge.oid == 6 ? (box.X + 1, box.Y - 1, box.X + 1, box.Bottom) :
                        (box.X - 1, box.Y + 1, box.Right, box.Y + 1);
                    if (Math.Max(Math.Abs(ax - x), Math.Abs(ay - y)) < 8 ||
                        Math.Max(Math.Abs(bx - x), Math.Abs(by - y)) < 8) return false;
                }
                return true;
            }

            bool CannonBelongsToSector(int x, int y, ZMapData.Zone zone)
            {
                var otherSector = OwnershipSector(Item(3, 0, w - x - 2, h - y - 2));
                return OwnershipSector(Item(3, 0, x, y)) == zone && otherSector != null && otherSector != zone &&
                    !map.objects.Any(o => o.ot == 3 && o.owner == "neutral" &&
                        (OwnershipSector(o) == zone || OwnershipSector(o) == otherSector));
            }

            bool KeepsObjectClearance(Footprint box, int kind)
            {
                if (kind == 7) return true;
                int gap = kind == 3 ? 2 : 1;
                var buffered = box.Inflate(gap);
                for (int y = buffered.Y; y < buffered.Bottom; y++)
                for (int x = buffered.X; x < buffered.Right; x++)
                    if (map.ClassAt(x, y) == ZClass.Road) return false;
                foreach (var other in map.objects)
                {
                    if (other.ot == 5 || other.kind == "map_item:grenades") continue;
                    var bounds = Bounds(other);
                    int separation = kind == 3 && other.ot == 2 && other.oid is 6 or 7 ? 3 :
                        other.ot == 3 && kind != 3 ? 2 : gap;
                    if (box.Gap(bounds) < separation) return false;
                    if (kind == 3 && other.ot == 3 &&
                        (box.X - bounds.X) * (box.X - bounds.X) + (box.Y - bounds.Y) * (box.Y - bounds.Y) < 12 * 12)
                        return false;
                }
                return true;
            }
        }
    }
}

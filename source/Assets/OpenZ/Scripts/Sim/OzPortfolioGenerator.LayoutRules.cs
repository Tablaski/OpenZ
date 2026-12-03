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
            enum Landform { Basins, Branches, IceIslets, LavaTongues, LavaRiver, LavaLoop, Canal, CanalRing }
            enum Axis { Straight, Offset, Transverse }
            enum Links { Belt, Elbows, Junctions }
            enum RockLayout { Passes, Boundaries, Enclosures }
            Composition composition;
            Landform landform;
            Axis axis;
            Links links;
            RockLayout rockLayout;
            bool transverseCrossings => axis == Axis.Transverse;
            bool lagoonIsland;
            ZMapData.Zone centralSector;
            ZMapData.Obj centralFlag;
            internal string Style => composition.ToString();
            internal string Plan => $"{landform}/{axis}/{links}/{rockLayout}";
            bool RequireRockDensity => settings.advanced && settings.rocks >= 2;
            int RockDensityFloor => map.planet switch
            {
                "desert" => 243, "volcanic" => 202, "city" => 226, _ => 90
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
                axis = bridgeMode == 2 && (map.planet is "arctic" or "desert" or "jungle") && random.Next(3) == 0
                    ? Axis.Transverse : random.Next(2) == 0 ? Axis.Straight : Axis.Offset;
                if (settings.advanced && !randomizedSettings && settings.route != 0)
                    axis = settings.route == 1 ? Axis.Straight : Axis.Offset;
                links = (Links)random.Next(3);
                rockLayout = (RockLayout)random.Next(3);
                landform = map.planet switch
                {
                    "volcanic" => bridgeMode == 1 ? Landform.LavaTongues : bridgeMode == 4 ? Landform.LavaLoop : Landform.LavaRiver,
                    "city" when bridgeMode >= 2 => bridgeMode == 4 ? Landform.CanalRing : Landform.Canal,
                    "arctic" when bridgeMode == 1 || random.Next(3) != 0 => Landform.IceIslets,
                    _ => random.Next(2) == 0 ? Landform.Basins : Landform.Branches
                };
            }

            void SelectCrossingSites()
            {
                lagoonIsland = landform == Landform.IceIslets && links == Links.Junctions &&
                    w >= 104 && h >= 104 && bridgeMode == 2 &&
                    !transverseCrossings && fortY + 12 < cy - 15 && botFortY > cy + 14;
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

            bool HasCityCanalOutlets()
            {
                if (map.planet != "city" || bridgeMode < 2) return true;
                for (int x = 0; x < w; x++)
                    if (WetAt(x, 0) || WetAt(x, h - 1)) return false;
                int[] mouth = Enumerable.Range(1, h - 2).Where(y => WetAt(0, y)).ToArray();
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
                bool throughRequired = map.planet == "city" && bridgeMode >= 2 || volcanic && bridgeMode >= 2;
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
                        west |= x == 0;
                        east |= x == w - 1;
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

            bool WantsCentralSector => randomizedSettings && rows != 6 && (bridgeMode == 1 || lagoonIsland) &&
                composition is Composition.Spine or Composition.Lagoon && fortY + 12 < cy - 8;

            IEnumerable<ZMapData.Obj> LagoonSpans()
            {
                if (!lagoonIsland) yield break;
                int x = cx - 2, first = cy - 7;
                while (first > 4 && WetAt(x + 1, first - 1) && WetAt(x + 2, first - 1)) first--;
                int y = first - 1, length = cy - 6 - y;
                if (length is < 7 or > 34 || y < 5 ||
                    Enumerable.Range(x, 4).Any(column => map.ClassAt(column, y - 4) > ZClass.Road)) yield break;
                var span = Item(2, 6, x, y);
                var opposite = Item(2, 6, x, h - y - length);
                span.extra_links = opposite.extra_links = length - 5;
                if (new[] { span, opposite }.Any(bridge => new[] { (fortX, fortY, 12, fortY + 12),
                    (botFortX, botFortY, 11, botFortY - ExitDepth) }.Any(fort =>
                        BridgeConflicts(bridge.x, bridge.y, 4, length, fort.Item1, fort.Item2, fort.Item3, fort.Item4))))
                    yield break;
                yield return span;
                yield return opposite;
            }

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

            bool LateralBanksAreBalanced(ZMapData.Obj bridge, bool[] withDeckClosed, int from, int to)
            {
                var span = Bounds(bridge);
                bool lateral = bridge.oid == 6 ? Math.Abs(span.X + span.W / 2 - cx) >= w * .18 :
                    Math.Abs(span.Y + span.H / 2 - cy) >= h * .18;
                if (!lateral) return true;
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

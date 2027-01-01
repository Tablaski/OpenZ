using System;
using System.Collections.Generic;

namespace OpenZ.Sim
{
    public sealed partial class ZPathing
    {
        // The private A/B probes can still select the reference planner.
        internal bool TravelTimeRouting { get; set; } = true;
        // The campaign's ice and cold-water costs are carried by the official path grids.
        bool UseTravelTimeRouting => TravelTimeRouting && !W.IceLive && !W.ColdSwimLive;
        const int RoadTime = 59, GroundTime = 100, WaterTime = 143;
        const int RoadDiagonalTime = RoadTime * 141 / 100;
        int travelStraightTime, travelDiagonalExtra;
        const int ClearSearchLimit = 4096, BlockedSearchLimit = 8000;
        const int AiRouteCacheCapacity = 8000;
        int[,] roadCounts;
        byte[,] terrainTime;
        byte[] robotStepTimes, vehicleStepTimes;
        int[] stepOffsets;
        readonly Dictionary<((int x, int y) Start, (int x, int y) Goal, (int tx, int ty) Footprint,
            int Grid, int Width, int Height, int Pace, bool Robot, bool FromUnit), List<(int x, int y)>> aiRoutes = new();
        int aiRouteVersion = -1;

        internal bool TryTravelTimePath(ZObject unit, bool throughRocks, out List<(int x, int y)> points)
        {
            points = null;
            if (!UseTravelTimeRouting || !Enabled || unit.IsMinion || unit.Waypoints.Count == 0) return false;
            var order = unit.Waypoints[0];
            if (order.mode != WpMode.Move || order.directMove || order.refId <= RefStepAside ||
                !order.IsPlayerMoveOrder && !W.HasModernBot(unit.Owner)) return false;
            // The travel-time graph treats rocks as walls. Keep a chosen blasting route on the explosives grid.
            if (throughRocks && ZWorld.RockRoundDeviation &&
                HasRockChoice(unit, unit.PathTargetX, unit.PathTargetY, out var rock) && !rock.round) return false;

            int profile = ZRuleProf.Enter(ZRuleProf.Path);
            try
            {
                if (!double.IsFinite(unit.AiFormationSpeedLimit) && TryGroupTravel(unit, order, out points)) return true;
                return PlanTravelTime(unit, unit.PathTargetX, unit.PathTargetY, throughRocks,
                    W.Path.ForceSearch, true, out points);
            }
            finally
            {
                ZRuleProf.Exit(profile);
            }
        }

        // Compare detours only. An unobstructed boarding order bypasses CheckPath.
        List<(int x, int y)> FasterBoardingRoute(ZObject unit, List<(int x, int y)> path)
        {
            if (!UseTravelTimeRouting || path == null || path.Count < 2 || !unit.IsRobot || unit.IsMinion ||
                unit.PathMode != WpMode.Enter || !unit.Waypoints[0].playerGiven ||
                W.Get(unit.Waypoints[0].refId) is not ZObject target || target.Kind != ZKind.Vehicle ||
                target.Owner != Team.Neutral || target.IsMoving || !target.CanBeEntered()) return path;
            var goal = path[path.Count - 1];
            if (goal != (target.CenterX, target.CenterY) ||
                !PlanTravelTime(unit, goal.x, goal.y, false, true, true, out var alternative) ||
                alternative == null || alternative.Count == 0 || alternative[alternative.Count - 1] != goal) return path;

            int pace = FormationTravelCost(unit);
            return Duration(alternative) < Duration(path) ? alternative : path;

            double Duration(List<(int x, int y)> route)
            {
                double cost = 0;
                int x = unit.CenterX, y = unit.CenterY;
                foreach (var point in route)
                {
                    cost += TravelLegTime(x, y, point.x, point.y, pace);
                    (x, y) = point;
                }
                return cost;
            }
        }

        bool PlanTravelTime(ZObject unit, int gx, int gy, bool throughRocks, bool forceSearch,
            bool applyTraffic, out List<(int x, int y)> points, (int x, int y)? origin = null, bool preview = false)
        {
            points = null;
            var finder = W.Path;
            bool robot = unit.IsRobot;
            var (x, y) = origin ?? (unit.CenterX, unit.CenterY);
            int sx = x - unit.WidthPix / 2 + 8, sy = y - unit.HeightPix / 2 + 8;
            if (x == gx && y == gy) return !forceSearch;

            bool direct = !forceSearch &&
                finder.DirectPathPossible(sx, sy, gx, gy, robot, throughRocks);
            // Rock-clearing orders retain their existing handling when the apparent shortcut crosses a barrier.
            if (throughRocks && finder.DirectPathPossible(sx, sy, gx, gy, robot, true) &&
                !finder.DirectPathPossible(sx, sy, gx, gy, robot, false))
                return false;

            EnsureTravelTerrain();
            int minimumTime = FormationTravelCost(unit);
            double directTime = double.PositiveInfinity;
            if (direct)
            {
                double distance = Math.Sqrt((double)(gx - x) * (gx - x) + (double)(gy - y) * (gy - y));
                directTime = TravelLegTime(x, y, gx, gy, minimumTime);
                if (directTime <= distance * Math.Max(RoadTime, minimumTime) / 16.0 ||
                    (directTime <= distance * GroundTime / 16.0 && !RoadCanPayForDetour(x, y, gx, gy, directTime)))
                    return true;
            }

            // The graph uses tile anchors. Leave room for the fractional first and last legs in the direct-time bound.
            int timeLimit = direct ? (int)Math.Ceiling(directTime) + 300 : int.MaxValue;
            bool found;
            var route = preview && !finder.HasKnownRockMask && !finder.HasRepairedBridgePreview
                ? PreviewTileSearch(unit, gx, gy, origin, minimumTime, timeLimit, direct, out found)
                : SearchW(unit, gx, gy, null, out found, out _, travelOrder: true,
                    timeLimit: timeLimit, expansionLimit: direct ? ClearSearchLimit : BlockedSearchLimit, startAt: origin);
            if (!found || route == null) return direct;

            double routeTime = 0;
            int px = x, py = y;
            foreach (var point in route)
            {
                if (!LegClear(px, py, point.x, point.y, robot, false, unit, origin == null && px == x && py == y)) return direct;
                routeTime += TravelLegTime(px, py, point.x, point.y, minimumTime);
                px = point.x;
                py = point.y;
            }
            if (routeTime >= directTime) return direct;

            points = applyTraffic ? ParkedPath(unit, BridgePath(unit, route)) : route;
            return true;
        }

        readonly Dictionary<((int, int) Start, (int, int) End, int Grid, bool Robot, int Pace),
            List<(int x, int y)>> previewTiles = new();
        (int left, int top, int right, int bottom) previewBounds;
        Dictionary<((int, int) Start, (int, int) End, int Grid, bool Robot, int Pace),
            (int version, (int left, int top, int right, int bottom) bounds, long work,
             List<(int x, int y)> route)> regionalPreviews = new();
        Dictionary<((int, int) Start, (int, int) End, int Grid, bool Robot, int Pace),
            (int version, (int left, int top, int right, int bottom) bounds, long work,
             List<(int x, int y)> route)> previousPreviews = new();
        readonly Dictionary<(int SX, int SY, int EX, int EY, int Grid, bool Robot),
            List<(int x, int y)>> previewDetours = new();

        // A* uses pixel / 16 for both endpoints, unlike the travel-time footprint graph.
        // Its last point is the only pixel-dependent one. Recheck LegClear for every caller.
        List<(int X, int Y)> PreviewTileDetour(int sx, int sy, int x, int y, bool robot)
        {
            if (!UseTravelTimeRouting || !Enabled || W.Path.HasKnownRockMask || W.Path.HasRepairedBridgePreview ||
                sx < 0 || sy < 0 || x < 0 || y < 0)
                return W.Path.PreviewDetour(sx, sy, x, y, robot);

            var key = (sx / 16, sy / 16, x / 16, y / 16, W.Path.GridKind, robot);
            if (!previewDetours.TryGetValue(key, out var route))
            {
                // The fallback uses pixel anchors, unlike the footprint search. Amphibious
                // vehicles may relocate lava endpoints internally, so let A* handle those.
                if (robot || W.Path.GridKind != ZPathFinder.GridAmphib)
                {
                    int component = Reach.Comp(sx / 16, sy / 16, robot, false);
                    if (component < 0 || Reach.Comp(x / 16, y / 16, robot, false) != component) return null;
                }
                route = W.Path.PreviewDetour(sx, sy, x, y, robot, W.Path.MovementEdges(robot, false));
                if (previewDetours.Count >= AiRouteCacheCapacity) previewDetours.Clear();
                previewDetours[key] = route;
            }
            if (route == null || route.Count < 2 || route[^1] == (x, y)) return route;
            var adjusted = new List<(int x, int y)>(route);
            adjusted[^1] = (x, y);
            return adjusted;
        }

        List<(int x, int y)> PreviewTileSearch(ZObject unit, int x, int y, (int x, int y)? origin,
            int minimumTime, int timeLimit, bool direct, out bool found)
        {
            // Only blocked routes have an invariant search budget. SearchW uses footprint
            // anchors until it appends the exact destination. Recheck all pixel legs above.
            var start = origin.HasValue ? ZReach.FootTileAt(origin.Value.x, origin.Value.y, unit.IsRobot)
                : ZReach.FootTile(unit.LocX, unit.LocY);
            var goal = ZReach.FootTileAt(x, y, unit.IsRobot);
            var key = (start, goal, W.Path.GridKind, unit.IsRobot, minimumTime);
            if (!direct && previewTiles.TryGetValue(key, out var cached))
            {
                layerSearches++; // Keep the command scheduler's per-tick budget identical.
                found = cached != null;
                if (!found || cached[^1] == (x, y)) return cached;
                var adjusted = new List<(int x, int y)>(cached);
                adjusted[^1] = (x, y);
                return adjusted;
            }
            // An off-grid start can still be snapped to a valid anchor inside SearchW.
            int endComponent = Reach.Comp(goal.tx, goal.ty, unit.IsRobot, false);
            int startComponent = direct ? -1 : Reach.Comp(start.tx, start.ty, unit.IsRobot, false);
            if (endComponent < 0 || startComponent >= 0 && startComponent != endComponent)
            {
                layerSearches++;
                found = false;
                return null;
            }
            // Look up only after checking current connectivity. An off-grid start can
            // snap to a different anchor, and a direct route has a pixel-specific limit.
            if (!direct && startComponent >= 0 && regionalPreviews.TryGetValue(key, out var saved) &&
                W.Path.UnchangedSince(saved.version, saved.bounds.left, saved.bounds.top,
                    saved.bounds.right, saved.bounds.bottom))
            {
                layerSearches++;
                layerWork += saved.work;
                found = saved.route != null;
                if (previewTiles.Count >= AiRouteCacheCapacity) previewTiles.Clear();
                previewTiles[key] = saved.route;
                if (!found || saved.route[^1] == (x, y)) return saved.route;
                var adjusted = new List<(int x, int y)>(saved.route);
                adjusted[^1] = (x, y);
                return adjusted;
            }
            long before = layerWork;
            List<(int x, int y)> route;
            // Keep the scheduler's logical work and both cache insertion sequences unchanged.
            if (!direct && startComponent >= 0 && previousPreviews.TryGetValue(key, out var old) &&
                old.version == W.Path.Version)
            {
                layerSearches++;
                layerWork += old.work;
                previewBounds = old.bounds;
                route = old.route;
                found = route != null;
                if (found && route[^1] != (x, y))
                {
                    route = new List<(int x, int y)>(route);
                    route[^1] = (x, y);
                }
            }
            else route = SearchW(unit, x, y, null, out found, out _, travelOrder: true, timeLimit: timeLimit,
                expansionLimit: direct ? ClearSearchLimit : BlockedSearchLimit, startAt: origin, estimateOnly: !direct);
            if (!direct)
            {
                if (previewTiles.Count >= AiRouteCacheCapacity) previewTiles.Clear();
                previewTiles[key] = found ? route : null;
                if (startComponent >= 0 && layerWork - before >= 128 * PopWork)
                {
                    if (regionalPreviews.Count >= AiRouteCacheCapacity)
                    {
                        (previousPreviews, regionalPreviews) = (regionalPreviews, previousPreviews);
                        regionalPreviews.Clear();
                    }
                    regionalPreviews[key] = (W.Path.Version, previewBounds, layerWork - before, found ? route : null);
                }
            }
            return route;
        }

        // The cheapest terrain crossing ignores blockers. If it is reachable it is
        // also the cheapest legal crossing, even after a bridge or rock changes.
        // Store offset + 5 (zero means unknown). Beyond four tiles even a road
        // costs more than water at the centre. Preserve negative-first tie order.
        byte[] terrainCrossings;

        int TerrainCrossing(int x, int y, bool horizontal)
        {
            int width = W.Path.W, height = W.Path.H;
            terrainCrossings ??= new byte[2 * width * height];
            int index = (y * width + x) * 2 + (horizontal ? 1 : 0);
            int cached = terrainCrossings[index];
            if (cached != 0) return cached - 5;
            int best = terrainTime[x, y], offset = 0;
            for (int d = 1; RoadTime + d * 18 < best; d++)
            {
                for (int delta = -d; delta <= d; delta += 2 * d)
                {
                    int cx = horizontal ? x : x + delta, cy = horizontal ? y + delta : y;
                    if ((uint)cx >= (uint)width || (uint)cy >= (uint)height) continue;
                    int score = terrainTime[cx, cy] + d * 18;
                    if (score < best) { best = score; offset = delta; }
                }
            }
            terrainCrossings[index] = (byte)(offset + 5);
            return offset;
        }

        // For strategic comparisons only. These samples must never become movement orders.
        // Use the current footprint component so bridge and rock changes invalidate reachability.
        internal List<(int x, int y)> EstimateAiRoute(ZObject unit, int x, int y, (int x, int y)? origin = null)
        {
            var (sx, sy) = origin ?? (unit.CenterX, unit.CenterY);
            int dx = x - sx, dy = y - sy;
            int span = Math.Max(Math.Abs(dx), Math.Abs(dy));
            if (span < 96 || !UseTravelTimeRouting || !Enabled || W.Path.HasKnownRockMask ||
                W.Path.HasRepairedBridgePreview)
                return PreviewAiRoute(unit, x, y, origin);

            bool robot = unit.IsRobot;
            var start = origin.HasValue ? ZReach.FootTileAt(sx, sy, robot) : ZReach.FootTile(unit.LocX, unit.LocY);
            var goal = ZReach.FootTileAt(x, y, robot);
            int component = Reach.Comp(start.tx, start.ty, robot, false);
            int destination = Reach.Comp(goal.tx, goal.ty, robot, false);
            if (component < 0 || destination < 0) return PreviewAiRoute(unit, x, y, origin);
            if (component != destination) return null;

            EnsureTravelTerrain();
            int legs = (span + 95) / 96;
            bool horizontal = Math.Abs(dx) >= Math.Abs(dy);
            var points = new List<(int x, int y)>(legs);
            for (int i = 1; i < legs; i++)
            {
                var (tx, ty) = ZReach.FootTileAt(sx + dx * i / legs, sy + dy * i / legs, robot);
                if (W.Path.TileOnMap(tx, ty))
                {
                    int delta = TerrainCrossing(tx, ty, horizontal);
                    int px = horizontal ? tx : tx + delta, py = horizontal ? ty + delta : ty;
                    if (Reach.Comp(px, py, robot, false) == component)
                    {
                        if (delta != 0) points.Add(ZReach.FootCentre(px, py, robot));
                        continue;
                    }
                }
                int best = int.MaxValue, bx = tx, by = ty;
                // A connected path must cross this row or column. Stop as soon as
                // even a road farther away could not improve the crossing estimate.
                int limit = 2 * (horizontal ? W.Path.H : W.Path.W);
                for (int step = 0; step <= limit; step++)
                {
                    int offset = (step & 1) == 0 ? step / 2 : -(step + 1) / 2;
                    int penalty = Math.Abs(offset) * 18;
                    if (RoadTime + penalty >= best) break;
                    int cx = horizontal ? tx : tx + offset, cy = horizontal ? ty + offset : ty;
                    if (Reach.Comp(cx, cy, robot, false) != component) continue;
                    int score = terrainTime[cx, cy] + penalty;
                    if (score < best) { best = score; bx = cx; by = cy; }
                }
                if (best == int.MaxValue) return PreviewAiRoute(unit, x, y, origin);
                if (bx != tx || by != ty) points.Add(ZReach.FootCentre(bx, by, robot));
            }
            points.Add((x, y));
            return points;
        }

        internal List<(int x, int y)> PreviewAiRoute(ZObject unit, int x, int y, (int x, int y)? origin = null)
        {
            if (!UseTravelTimeRouting || !Enabled || W.Path.HasKnownRockMask || W.Path.HasRepairedBridgePreview)
                return PlanAiRoute(unit, x, y, origin);

            if (aiRouteVersion != W.Path.Version)
            {
                aiRoutes.Clear();
                previewTiles.Clear();
                previewDetours.Clear();
                aiRouteVersion = W.Path.Version;
            }
            var start = origin ?? (unit.CenterX, unit.CenterY);
            var footprint = origin.HasValue ? ZReach.FootTileAt(start.x, start.y, unit.IsRobot) :
                ZReach.FootTile(unit.LocX, unit.LocY);
            var key = (start, (x, y), footprint, W.Path.GridKind, unit.WidthPix, unit.HeightPix,
                FormationTravelCost(unit), unit.IsRobot, !origin.HasValue);
            if (aiRoutes.TryGetValue(key, out var route)) return route;
            route = PlanAiRoute(unit, x, y, origin);
            if (aiRoutes.Count >= AiRouteCacheCapacity) aiRoutes.Clear();
            return aiRoutes[key] = route;
        }

        List<(int x, int y)> PlanAiRoute(ZObject unit, int x, int y, (int x, int y)? origin)
        {
            var (sx, sy) = origin ?? (unit.CenterX, unit.CenterY);
            int startX = sx - unit.WidthPix / 2 + 8, startY = sy - unit.HeightPix / 2 + 8;
            bool robot = unit.IsRobot;
            bool direct = W.Path.DirectPathPossible(startX, startY, x, y, robot, false) &&
                LegClear(sx, sy, x, y, robot, false, unit, origin == null);
            if (UseTravelTimeRouting && Enabled &&
                PlanTravelTime(unit, x, y, false, !direct, false, out var route, origin, preview: true))
                return route ?? new List<(int, int)> { (x, y) };
            if (direct) return new List<(int, int)> { (x, y) };
            var fallback = PreviewTileDetour(startX, startY, x, y, robot);
            if (fallback == null || fallback.Count < 2 || fallback[fallback.Count - 1] != (x, y)) return null;
            foreach (var point in fallback)
            {
                if (!LegClear(sx, sy, point.X, point.Y, robot, false, unit,
                    origin == null && sx == unit.CenterX && sy == unit.CenterY)) return null;
                (sx, sy) = point;
            }
            return fallback;
        }

        // Each controller sees its own set of hostile cannons. Match the actual firing
        // geometry, including the target-specific range, before sharing a tile search.
        internal sealed class CannonDetours
        {
            int pathVersion = -1, sightVersion = -1;
            readonly List<(int X, int Y, int Range, bool Direct, int Exempt)> guns = new();
            internal readonly Dictionary<((int, int) Start, int X, int Y, int Grid, bool Robot, int Pace),
                (List<(int x, int y)> Route, long Work)> routes = new();

            internal void Refresh(ZWorld world, ZObject target, List<ZObject> cannons)
            {
                int sight = world.Sight.BlockerVersion;
                bool changed = pathVersion != world.Path.Version || sightVersion != sight || guns.Count != cannons.Count;
                for (int i = 0; i < cannons.Count; i++)
                {
                    var gun = cannons[i];
                    var entry = (gun.CenterX, gun.CenterY, gun.RangeTo(target), gun.LosActive,
                        gun.LosActive ? world.Sight.ExemptOf(gun) : 0);
                    if (i == guns.Count) guns.Add(entry);
                    else if (guns[i] != entry) { guns[i] = entry; changed = true; }
                }
                if (guns.Count > cannons.Count) guns.RemoveRange(cannons.Count, guns.Count - cannons.Count);
                if (changed)
                {
                    routes.Clear();
                    pathVersion = world.Path.Version;
                    sightVersion = sight;
                }
            }
        }

        internal List<(int x, int y)> PreviewAiRouteAvoidingFire(ZObject unit, int x, int y, Func<int, int, bool> inFire,
            CannonDetours cache = null, List<ZObject> cannons = null)
        {
            if (!Enabled || inFire(unit.CenterX, unit.CenterY) || inFire(x, y)) return null;
            EnsureTravelTerrain();
            if (W.Path.HasKnownRockMask || W.Path.HasRepairedBridgePreview || cannons == null) cache = null;
            var key = (ZReach.FootTile(unit.LocX, unit.LocY), x, y, W.Path.GridKind, unit.IsRobot, FormationTravelCost(unit));
            if (cache != null)
            {
                cache.Refresh(W, unit, cannons);
                if (cache.routes.TryGetValue(key, out var saved))
                {
                    // Preserve command scheduling and revalidate the exact pixel legs.
                    layerSearches++;
                    layerWork += saved.Work;
                    return AiRouteFits(unit, saved.Route) ? saved.Route : null;
                }
            }
            long before = layerWork;
            var route = SearchW(unit, x, y, null, out bool found, out _, travelOrder: true,
                expansionLimit: BlockedSearchLimit, avoids: inFire, estimateOnly: true);
            if (cache != null)
            {
                if (cache.routes.Count >= 1024) cache.routes.Clear();
                cache.routes[key] = (found ? route : null, layerWork - before);
            }
            return found && AiRouteFits(unit, route) ? route : null;
        }

        readonly Dictionary<int, (ZWaypoint Order, int Version, List<(int x, int y)> Points)> aiSafeRoutes = new();

        internal void SaveAiSafeRoute(ZObject unit, List<(int x, int y)> points)
        {
            aiSafeRoutes[unit.Id] = (unit.Waypoints[0], W.Path.Version, points);
        }

        internal bool TakeAiSafeRoute(ZObject unit, out List<(int x, int y)> points)
        {
            points = null;
            if (!aiSafeRoutes.Remove(unit.Id, out var saved) || unit.Waypoints.Count == 0 ||
                !saved.Order.Equals(unit.Waypoints[0])) return false;
            if (saved.Points[saved.Points.Count - 1] != (unit.PathTargetX, unit.PathTargetY) ||
                saved.Version != W.Path.Version && !AiRouteFits(unit, saved.Points)) return true;
            var first = saved.Points[0];
            if (!LegClear(unit.CenterX, unit.CenterY, first.x, first.y, unit.IsRobot, false, unit, true)) return true;
            points = new List<(int, int)>(saved.Points);
            return true;
        }

        bool AiRouteFits(ZObject unit, List<(int x, int y)> route)
        {
            if (route == null || route.Count == 0) return false;
            int sx = unit.CenterX, sy = unit.CenterY;
            for (int i = 0; i < route.Count; i++)
            {
                var (x, y) = route[i];
                if (!LegClear(sx, sy, x, y, unit.IsRobot, false, unit, i == 0)) return false;
                (sx, sy) = (x, y);
            }
            return true;
        }

        internal sealed class GroupTravelRoute
        {
            internal ZObject anchor;
            internal int x, y, version;
            internal double expires;
            internal bool planned;
            internal List<(int x, int y)> points;
            internal readonly Dictionary<(int grid, bool robot), bool> compatible =
                new Dictionary<(int, bool), bool>();
        }

        internal static bool GroundRouteUnit(ZObject unit) => unit.CanMove && !unit.IsShuttle &&
            !unit.IsMinion && !unit.Destroyed && unit.KillAt < 0;

        internal static ZObject RepresentativeMoveUnit(IList<ZObject> units, Team owner)
        {
            long x = 0, y = 0;
            int count = 0;
            bool vehicles = false;
            foreach (var unit in units)
            {
                if (!GroundRouteUnit(unit) || unit.Owner != owner) continue;
                x += unit.CenterX;
                y += unit.CenterY;
                count++;
                vehicles |= !unit.IsRobot;
            }
            if (count == 0) return null;

            ZObject best = null;
            double bestDistance = double.PositiveInfinity;
            double centerX = (double)x / count, centerY = (double)y / count;
            foreach (var unit in units)
            {
                if (!GroundRouteUnit(unit) || unit.Owner != owner || (vehicles && unit.IsRobot)) continue;
                double dx = unit.CenterX - centerX, dy = unit.CenterY - centerY;
                double distance = dx * dx + dy * dy;
                if (distance < bestDistance || (distance == bestDistance && unit.Id < best.Id))
                {
                    best = unit;
                    bestDistance = distance;
                }
            }
            return best;
        }

        void AssignGroupTravel(List<ZObject> units, int x, int y)
        {
            if (!UseTravelTimeRouting || units[0].Waypoints.Count != 1 || !units[0].Waypoints[0].groupMove) return;
            Team owner = units[0].Owner;
            if (units.Exists(unit => unit.Owner != owner || unit.Waypoints.Count != 1 ||
                !unit.Waypoints[0].groupMove || !unit.Waypoints[0].IsPlayerMoveOrder ||
                unit.Waypoints[0].refId != -1 || unit.Waypoints[0].directMove))
                return;
            var anchor = RepresentativeMoveUnit(units, owner);
            if (anchor == null) return;

            var route = new GroupTravelRoute
            {
                anchor = anchor, x = x, y = y, version = W.Path.Version, expires = W.Time + 2
            };
            foreach (var unit in units)
            {
                unit.PS.groupTravel = route;
                unit.PS.groupTravelOrder = unit.Waypoints[0];
            }
        }

        bool TryGroupTravel(ZObject unit, ZWaypoint order, out List<(int x, int y)> points)
        {
            points = null;
            var group = unit.PS.groupTravel;
            unit.PS.groupTravel = null;
            if (group == null || group.anchor.Owner != unit.Owner || group.version != W.Path.Version ||
                group.expires < W.Time || !unit.PS.groupTravelOrder.Equals(order))
                return false;
            int dx = unit.CenterX - group.anchor.CenterX, dy = unit.CenterY - group.anchor.CenterY;
            const int MaxJoinDistance = 8 * 16;
            if ((long)dx * dx + (long)dy * dy > MaxJoinDistance * MaxJoinDistance) return false;

            int unitGrid = W.GridKindOf(unit);
            int anchorGrid = W.GridKindOf(group.anchor);
            if (!group.planned)
            {
                group.planned = true;
                using var grid = W.Path.Kind(anchorGrid);
                if (GroundRouteUnit(group.anchor) &&
                    PlanTravelTime(group.anchor, group.x, group.y, false, false, false, out var route))
                    group.points = route ?? new List<(int x, int y)> { (group.x, group.y) };
            }
            if (group.points == null) return false;

            int gx = unit.PathTargetX, gy = unit.PathTargetY;
            int px = unit.CenterX, py = unit.CenterY;
            var first = group.points[0];
            var last = group.points[group.points.Count - 1];
            if (!LegClear(px, py, first.x, first.y, unit.IsRobot, false, unit, false) ||
                !LegClear(last.x, last.y, gx, gy, unit.IsRobot, false, unit, false)) return false;
            if (unitGrid != anchorGrid || unit.IsRobot != group.anchor.IsRobot)
            {
                var footprint = (unitGrid, unit.IsRobot);
                if (!group.compatible.TryGetValue(footprint, out bool compatible))
                {
                    compatible = true;
                    px = first.x;
                    py = first.y;
                    foreach (var point in group.points)
                    {
                        if (!LegClear(px, py, point.x, point.y, unit.IsRobot, false, unit, false))
                        {
                            compatible = false;
                            break;
                        }
                        px = point.x;
                        py = point.y;
                    }
                    group.compatible.Add(footprint, compatible);
                }
                if (!compatible) return false;
            }

            var joined = new List<(int x, int y)>(group.points);
            if (last.x != gx || last.y != gy) joined.Add((gx, gy));
            points = ParkedPath(unit, BridgePath(unit, joined));
            return true;
        }

        internal MovePreview BeginMovePreview(ZObject unit, int gx, int gy)
        {
            if (!Enabled || !UseTravelTimeRouting || !GroundRouteUnit(unit)) return null;
            EnsureTravelTerrain();
            return new MovePreview(this, unit, gx, gy);
        }

        internal sealed class MovePreview
        {
            readonly ZPathing pathing;
            readonly ZObject unit;
            readonly bool robot, direct;
            readonly int gx, gy, goalX, goalY, start, width, gridKind;
            readonly double directTime = double.PositiveInfinity;
            readonly SortedSet<(int estimate, int node, int cost)> open = new SortedSet<(int, int, int)>();
            readonly Dictionary<int, (int cost, int parent)> visited = new Dictionary<int, (int, int)>();
            int expanded;

            internal readonly int X, Y, Version;
            internal List<(int x, int y)> Points { get; private set; }
            internal bool Finished { get; private set; }

            internal MovePreview(ZPathing pathing, ZObject unit, int gx, int gy)
            {
                this.pathing = pathing;
                this.unit = unit;
                this.gx = gx;
                this.gy = gy;
                X = unit.CenterX;
                Y = unit.CenterY;
                robot = unit.IsRobot;
                var pf = pathing.W.Path;
                Version = pf.Version;
                width = pf.W;
                gridKind = pathing.W.GridKindOf(unit);
                using var grid = pf.Kind(gridKind);
                using var rocks = pf.UseKnownRocks(pathing.W.FogRockTiles(unit.Owner));
                direct = pathing.LegClear(X, Y, gx, gy, robot, false, unit, false);
                if (direct)
                {
                    directTime = pathing.TravelLegTime(X, Y, gx, gy);
                    double dx = gx - X, dy = gy - Y;
                    double distance = Math.Sqrt(dx * dx + dy * dy);
                    if (directTime <= distance * RoadTime / 16.0 ||
                        (directTime <= distance * GroundTime / 16.0 && !pathing.RoadCanPayForDetour(X, Y, gx, gy, directTime)))
                    {
                        FinishDirect();
                        return;
                    }
                }

                var (sx, sy) = ZReach.FootTile(unit.LocX, unit.LocY);
                (goalX, goalY) = ZReach.FootTileAt(gx, gy, robot);
                if (!pf.StepOk(sx, sy, sx, sy, robot, false) || !pf.TileOnMap(goalX, goalY))
                {
                    FinishDirect();
                    return;
                }
                start = sy * width + sx;
                open.Add((pathing.TravelHeuristic(sx, sy, goalX, goalY), start, 0));
                visited.Add(start, (0, -1));
            }

            internal void Advance()
            {
                if (Finished) return;
                var pf = pathing.W.Path;
                if (pf.Version != Version || !GroundRouteUnit(unit)) { Finished = true; return; }
                using var grid = pf.Kind(gridKind);
                using var rocks = pf.UseKnownRocks(pathing.W.FogRockTiles(unit.Owner));
                long started = System.Diagnostics.Stopwatch.GetTimestamp();
                long budget = System.Diagnostics.Stopwatch.Frequency / 2500;
                int limit = direct ? ClearSearchLimit : BlockedSearchLimit;
                for (int step = 0; step < 128; step++)
                {
                    if (step > 0 && step % 8 == 0 &&
                        System.Diagnostics.Stopwatch.GetTimestamp() - started >= budget) return;
                    if (open.Count == 0 || expanded >= limit) { FinishDirect(); return; }
                    var entry = open.Min;
                    open.Remove(entry);
                    if (entry.cost != visited[entry.node].cost) continue;
                    expanded++;
                    int x = entry.node % width, y = entry.node / width;
                    if (x == goalX && y == goalY) { FinishRoute(entry.node); return; }

                    for (int dy = -1; dy <= 1; dy++)
                        for (int dx = -1; dx <= 1; dx++)
                        {
                            if (dx == 0 && dy == 0) continue;
                            int nx = x + dx, ny = y + dy;
                            if (!pf.StepOk(x, y, nx, ny, robot, false)) continue;
                            int next = ny * width + nx;
                            int cost = entry.cost + pathing.TravelStepTime(x, y, nx, ny, robot);
                            if (visited.TryGetValue(next, out var previous) && previous.cost <= cost) continue;
                            int estimate = cost + pathing.TravelHeuristic(nx, ny, goalX, goalY);
                            if (estimate >= directTime + 300) continue;
                            visited[next] = (cost, entry.node);
                            open.Add((estimate, next, cost));
                        }
                }
            }

            void FinishDirect()
            {
                Finished = true;
                if (direct) Points = new List<(int, int)> { (gx, gy) };
            }

            void FinishRoute(int goal)
            {
                var tiles = new List<int>();
                for (int node = goal; node != start; node = visited[node].parent) tiles.Add(node);
                var points = new List<(int x, int y)>();
                for (int i = tiles.Count - 1; i >= 0; i--)
                {
                    int node = tiles[i];
                    if (i > 0 && i < tiles.Count - 1 && tiles[i + 1] + tiles[i - 1] == 2 * node) continue;
                    points.Add(ZReach.FootCentre(node % width, node / width, robot));
                }
                points.Add((gx, gy));

                int x = X, y = Y;
                double cost = 0;
                foreach (var point in points)
                {
                    if (!pathing.LegClear(x, y, point.x, point.y, robot, false, unit, false))
                    {
                        FinishDirect();
                        return;
                    }
                    cost += pathing.TravelLegTime(x, y, point.x, point.y);
                    x = point.x;
                    y = point.y;
                }
                if (cost >= directTime) { FinishDirect(); return; }
                Points = points;
                Finished = true;
            }
        }

        void EnsureTravelTerrain()
        {
            if (terrainTime != null) return;
            int width = W.Map.width, height = W.Map.height;
            terrainTime = new byte[width, height];
            roadCounts = new int[width + 1, height + 1];
            for (int y = 0; y < height; y++)
            {
                int rowRoads = 0;
                for (int x = 0; x < width; x++)
                {
                    var terrain = W.Map.ClassAt(x, y);
                    if (terrain == ZClass.Road) rowRoads++;
                    terrainTime[x, y] = (byte)(terrain == ZClass.Road ? RoadTime : terrain == ZClass.Water ? WaterTime : GroundTime);
                    roadCounts[x + 1, y + 1] = roadCounts[x + 1, y] + rowRoads;
                }
            }
            // The terrain weights stay fixed across searches on this map.
            travelStraightTime = roadCounts[width, height] == 0 ? GroundTime : RoadTime;
            travelDiagonalExtra = travelStraightTime * 141 / 100 - travelStraightTime;
        }

        bool RoadCanPayForDetour(int x, int y, int gx, int gy, double directTime)
        {
            // Any faster route fits in the ellipse whose foci are the endpoints and whose length assumes all-road speed.
            double length = directTime * 16.0 / RoadTime;
            double dx = gx - x, dy = gy - y;
            double rangeX = Math.Sqrt(Math.Max(0, length * length - dy * dy)) / 2;
            double rangeY = Math.Sqrt(Math.Max(0, length * length - dx * dx)) / 2;
            double midX = (x + gx) / 2.0, midY = (y + gy) / 2.0;
            int left = Math.Clamp((int)Math.Floor((midX - rangeX) / 16), 0, W.Map.width);
            int right = Math.Clamp((int)Math.Floor((midX + rangeX) / 16) + 1, 0, W.Map.width);
            int top = Math.Clamp((int)Math.Floor((midY - rangeY) / 16), 0, W.Map.height);
            int bottom = Math.Clamp((int)Math.Floor((midY + rangeY) / 16) + 1, 0, W.Map.height);
            return roadCounts[right, bottom] - roadCounts[left, bottom] - roadCounts[right, top] + roadCounts[left, top] > 0;
        }

        int FormationTravelCost(ZObject unit) => !double.IsFinite(unit.AiFormationSpeedLimit) ? 0 :
            (int)Math.Ceiling(GroundTime * unit.UncoordinatedAiTravelSpeed /
                (Math.Max(.25, W.Map.TileWalkSpeed(unit.CenterX, unit.CenterY)) * Math.Max(1, unit.AiFormationSpeedLimit)));

        double TravelLegTime(int x, int y, int gx, int gy, int minimumTime = 0)
        {
            double dx = gx - x, dy = gy - y, distance = Math.Sqrt(dx * dx + dy * dy);
            int steps = Math.Max(1, (int)Math.Ceiling(distance / 4));
            int sum = 0;
            for (int i = 0; i < steps; i++)
            {
                double f = (i + 0.5) / steps;
                int tx = (int)(x + f * dx) >> 4, ty = (int)(y + f * dy) >> 4;
                sum += Math.Max(minimumTime, W.Path.TileOnMap(tx, ty) ? terrainTime[tx, ty] : GroundTime);
            }
            return distance * sum / (16.0 * steps);
        }

        // Terrain weights are fixed for the map. A step cost does not imply the edge is
        // open: the path grid still decides that on each revision. Use the same 3x3
        // indices as MovementEdges, including the unused centre.
        byte[] TerrainSteps(bool robot)
        {
            var cached = robot ? robotStepTimes : vehicleStepTimes;
            if (cached != null) return cached;
            int width = W.Path.W, height = W.Path.H;
            if (stepOffsets == null)
            {
                stepOffsets = new int[9];
                for (int i = 0; i < 9; i++) stepOffsets[i] = (i / 3 - 1) * width + i % 3 - 1;
            }
            int cols = robot ? width : width - 1, rows = robot ? height : height - 1;
            var steps = new byte[width * height * 9];
            for (int y = 0; y < rows; y++)
                for (int x = 0; x < cols; x++)
                    for (int i = 0; i < 9; i++)
                    {
                        int nx = x + i % 3 - 1, ny = y + i / 3 - 1;
                        if (i == 4 || nx < 0 || nx >= cols || ny < 0 || ny >= rows) continue;
                        steps[(y * width + x) * 9 + i] = checked((byte)TravelStepTime(x, y, nx, ny, robot));
                    }
            if (robot) robotStepTimes = steps;
            else vehicleStepTimes = steps;
            return steps;
        }

        int TravelStepTime(int x, int y, int nx, int ny, bool robot, int minimumTime = 0)
        {
            int length = x == nx || y == ny ? 100 : 141;
            if (robot) return length * (Math.Max(minimumTime, terrainTime[x, y]) + Math.Max(minimumTime, terrainTime[nx, ny])) / 200;
            return length * Math.Max(minimumTime, terrainTime[Math.Min(x, nx) + 1, Math.Min(y, ny) + 1]) / 100;
        }

        int TravelHeuristic(int x, int y, int gx, int gy)
        {
            int dx = Math.Abs(x - gx), dy = Math.Abs(y - gy);
            return travelStraightTime * Math.Max(dx, dy) + travelDiagonalExtra * Math.Min(dx, dy);
        }
    }
}

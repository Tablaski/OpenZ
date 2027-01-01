using System;
using System.Collections.Generic;

namespace OpenZ.Sim
{
    internal sealed partial class ZAi2026
    {
        sealed class OpeningRoute
        {
            internal readonly ZObject Unit;
            internal readonly List<ZObject> Stops = new();
            internal double Finish, ClaimTime;

            internal OpeningRoute(ZObject unit) => Unit = unit;
        }

        readonly HashSet<(int Unit, int Flag)> openingCrossings = new();
        bool openingRoutesPlanned;
        readonly HashSet<int> openingFlagRoutes = new();
        readonly HashSet<int> openingRouteStops = new(), pendingRouteStops = new();

        bool AvailableForOpeningRoute(ZObject unit)
        {
            if (!RushActor(unit) || unit.AttackObject != null) return false;
            if (unit.Waypoints.Count == 0) return true;
            // A short automatic separation step must not cost a squad its only opening assignment.
            return observedCrates.Count != 0 && unit.IsRobot && unit.Waypoints.Count == 1 &&
                unit.Waypoints[0] is { mode: WpMode.Move, refId: -1, playerGiven: false, attackTo: false } step &&
                Math.Abs(step.x - unit.CenterX) <= unit.WidthPix && Math.Abs(step.y - unit.CenterY) <= unit.HeightPix;
        }

        // A slow opening still needs crews for uncontested equipment. Leave at
        // least one independent unit for territory and keep later salvage graded.
        void AssignOpeningCrews()
        {
            if (openingRoutesPlanned || EmergencyAtHome || !world.UseAi2026InitialRush) return;
            openingRoutesPlanned = true;

            int spare = units.Count - 1;
            foreach (var kind in new[] { ZKind.Vehicle, ZKind.Cannon })
            {
                foreach (var target in objectives)
                {

                    if (spare <= 0) return;
                    if (target.Kind != kind || !RushObjective(target) || assigned.ContainsKey(target.Id) ||
                        target.Kind == ZKind.Cannon && target.Type == "gatling") continue;
                    ZObject crew = null;
                    double best = InitialRushEnd;
                    foreach (var u in units)
                    {
                        if (!u.IsRobot || !CanPlanUnit(u) || u.Waypoints.Count != 0 || u.AttackObject != null ||
                            u == sortieCrew || IsFortGuard(u) || kind == ZKind.Cannon && u.Type == "grunt") continue;
                        double eta = BoardEta(u, target, hostile: false, before: best);
                        if (eta >= best || RouteDamage(u, target.CenterX, target.CenterY, eta) >= u.Health) continue;
                        crew = u;
                        best = eta;
                    }
                    if (crew != null && !HostileCanBoardBy(target, best + SalvageMargin) &&
                        Issue(crew, target, WpMode.Enter, reason: "Crew available opening equipment")) spare--;
                }
            }
        }

        void PlanOpeningRushRoutes()
        {
            if (openingRoutesPlanned) return;
            openingRoutesPlanned = true;
            var routes = new List<OpeningRoute>();
            foreach (var unit in units)
                if (AvailableForOpeningRoute(unit))
                    routes.Add(new OpeningRoute(unit));
            if (routes.Count == 0) return;

            var legs = new Dictionary<(int Unit, int From, int To), double>();
            var firstLegLegal = new Dictionary<(int Unit, int Target), bool>();
            var targets = new List<(ZObject Target, int Priority, bool Valuable, double Eta)>();
            foreach (var target in rushObjectives)
            {
                if (assigned.ContainsKey(target.Id)) continue;
                double earliest = double.PositiveInfinity;
                foreach (var route in routes)
                    earliest = Math.Min(earliest, Leg(route.Unit, null, target));
                if (!double.IsFinite(earliest)) continue;
                int priority = OpeningClaimPriority(target);
                if (priority >= 0)
                    targets.Add((target, priority, IsPremiumRushEquipment(target), earliest));
            }
            targets.Sort((a, b) =>
            {
                int order = b.Priority.CompareTo(a.Priority);
                if (order == 0) order = b.Valuable.CompareTo(a.Valuable);
                if (order == 0) order = a.Eta.CompareTo(b.Eta);
                return order != 0 ? order : a.Target.Id.CompareTo(b.Target.Id);
            });

            foreach (var (target, _, _, _) in targets)
                Assign(target, requireEndpoint: false);

            // A second crew can finish on the equipment when a parallel route already takes the flag.
            openingFlagRoutes.Clear();
            foreach (var route in routes)
                foreach (var stop in route.Stops)
                    if (stop.Type == "flag") openingFlagRoutes.Add(stop.Id);
            var retained = new HashSet<int>();
            foreach (var route in routes)
            {
                RepairEndpoint(route);
                foreach (var stop in route.Stops) retained.Add(stop.Id);
            }
            foreach (var (target, _, _, _) in targets)
                if (!retained.Contains(target.Id)) Assign(target, requireEndpoint: true);

            // Free a craft for an isolated flag only if an unused runner can
            // still win the disputed race under the current enemy orders.
            if (world.UseAi2026Hovercraft && !sight.HasLimitedInformation && home != null &&
                home.GetCreationMovePoint(out int exitX, out int exitY))
            {
                foreach (var route in routes)
                {
                    var craft = route.Unit;
                    if (!craft.HoverCrewed || route.Stops.Count != 1) continue;
                    var first = route.Stops[0];
                    if (first.Type != "flag" || !rushTerritories.TryGetValue(first.Id, out var race) ||
                        race != RushTerritory.Disputed) continue;
                    OpeningRoute relief = null;
                    double fastest = double.PositiveInfinity;
                    foreach (var other in routes)
                    {
                        if (other.Stops.Count != 0 || other.Unit.HoverCrewed) continue;
                        other.Stops.Add(first);
                        double arrival = Finish(other, out _);
                        other.Stops.Clear();
                        if (arrival >= fastest) continue;
                        relief = other;
                        fastest = arrival;
                    }
                    if (relief == null) continue;
                    double best = double.PositiveInfinity;
                    ZObject crossing = null;
                    foreach (var flag in rushObjectives)
                    {
                        if (!HoverObjective(flag) || retained.Contains(flag.Id) || assigned.ContainsKey(flag.Id) ||
                            !rushTerritories.TryGetValue(flag.Id, out var territory) || territory != RushTerritory.Dedicated ||
                            CanLandAt(exitX, exitY, flag, ZPathFinder.GridZod) ||
                            !CanLandAt(craft.CenterX, craft.CenterY, flag, ZPathFinder.GridHover)) continue;
                        double eta = RushClaimTime(craft, flag, best, false, true);
                        if (eta >= best || rushRivals.Exists(r => RushClaimTime(r, flag, double.PositiveInfinity, false, true) <= eta + RushContestWindow) ||
                            routes.Exists(r => r != route && RushClaimTime(r.Unit, flag, double.PositiveInfinity, false, true) <= eta) ||
                            !CanFinishRushClaim(craft, flag, eta)) continue;
                        crossing = flag;
                        best = eta;
                    }
                    if (crossing == null) continue;
                    relief.Stops.Add(first);
                    route.Stops[0] = crossing;
                    openingCrossings.Add((craft.Id, crossing.Id));
                    retained.Add(crossing.Id);
                }
            }

            foreach (var route in routes)
            {
                if (route.Stops.Count == 0) continue;
                // Prefer a mobile crew before the zone flag and its gun when all
                // three remain reachable without delaying the end of the route.
                if (route.Stops.Count == 3 && route.Stops[0].Type == "flag" &&
                    route.Stops[1].Kind == ZKind.Cannon && route.Stops[2].Kind == ZKind.Vehicle &&
                    world.ZoneOf(route.Stops[2])?.Flag == route.Stops[0])
                {
                    double before = Finish(route, out _);
                    route.Stops.Reverse();
                    if (Finish(route, out _) > before)
                        route.Stops.Reverse();
                }
                // Prefer the vehicle only when boarding it first will not delay the rest of the route.
                if (route.Stops.Count > 1 && route.Stops[0].Kind == ZKind.Cannon &&
                    route.Stops[1].Kind == ZKind.Vehicle)
                {
                    var first = route.Stops[0];
                    var vehicle = route.Stops[1];
                    double prior = Finish(route, out _);
                    route.Stops[0] = vehicle;
                    route.Stops[1] = first;
                    double swapped = Finish(route, out _);
                    if (!double.IsFinite(swapped) || swapped > prior)
                    {
                        route.Stops[0] = first;
                        route.Stops[1] = vehicle;
                    }
                }
                var waypoints = new List<ZWaypoint>(route.Stops.Count);
                foreach (var target in route.Stops)
                    waypoints.Add(new ZWaypoint
                    {
                        mode = RushClaimMode(target), refId = target.Id, x = target.CenterX, y = target.CenterY
                    });
                bool accepted = waypoints.Count == 1
                    ? orders.Send(route.Unit, waypoints[0], urgent: true, reason: "Start the planned opening claim")
                    : orders.SendRushRoute(route.Unit, waypoints);
                if (!accepted) continue;
                foreach (var waypoint in route.Unit.Waypoints)
                    openingRouteStops.Add(waypoint.refId);
            }

            void Assign(ZObject target, bool requireEndpoint)
            {
                OpeningRoute best = null;
                int index = 0;
                int bestTerritory = int.MaxValue;
                double bestCost = double.PositiveInfinity, bestFinish = double.PositiveInfinity, bestClaimTime = 0;
                foreach (var route in routes)
                {
                    if (!CanRushClaim(route.Unit, target)) continue;
                    for (int position = 0; position <= route.Stops.Count; position++)
                    {
                        if (requireEndpoint && position == route.Stops.Count && !IsOpeningEndpoint(target, route.Stops.Count == 0)) continue;
                        var from = position == 0 ? route.Unit : route.Stops[position - 1];
                        int territory = TerritorySteps(from, target);
                        // Give both orders the same locality credit when boarding in the flag zone.
                        if (territory > 0 && observedCrates.Count != 0 && target.Type == "flag" &&
                            position < route.Stops.Count && route.Stops[position].CanBeEntered() &&
                            TerritorySteps(route.Stops[position], target) == 0) territory = 0;
                        if (territory > bestTerritory) continue;
                        route.Stops.Insert(position, target);
                        double finish = Finish(route, out double claimTime);
                        route.Stops.RemoveAt(position);
                        if (!double.IsFinite(finish)) continue;
                        // On supply routes charge the delay to every claim, including the first flag.
                        double cost = observedCrates.Count == 0 ? finish - route.Finish : claimTime - route.ClaimTime;
                        if (territory == bestTerritory && (cost > bestCost || cost == bestCost && finish >= bestFinish)) continue;
                        best = route;
                        index = position;
                        bestCost = cost;
                        bestFinish = finish;
                        bestClaimTime = claimTime;
                        bestTerritory = territory;
                    }
                }
                if (best == null) return;
                best.Stops.Insert(index, target);
                best.Finish = bestFinish;
                best.ClaimTime = bestClaimTime;
            }

            void RepairEndpoint(OpeningRoute route)
            {
                if (route.Stops.Count == 0 || IsOpeningEndpoint(route.Stops[^1], route.Stops.Count == 1)) return;
                int endpoint = route.Stops.FindLastIndex(stop => IsOpeningEndpoint(stop, false));
                if (endpoint >= 0)
                {
                    var target = route.Stops[endpoint];
                    route.Stops.RemoveAt(endpoint);
                    route.Stops.Add(target);
                    double finish = Finish(route, out double claimTime);
                    if (double.IsFinite(finish))
                    {
                        route.Finish = finish;
                        route.ClaimTime = claimTime;
                        return;
                    }
                    route.Stops.RemoveAt(route.Stops.Count - 1);
                    route.Stops.Insert(endpoint, target);
                }
                route.Stops.RemoveRange(endpoint + 1, route.Stops.Count - endpoint - 1);
                route.Finish = Finish(route, out route.ClaimTime);
            }

            double Leg(ZObject unit, ZObject from, ZObject to)
            {
                var key = (unit.Id, from?.Id ?? -1, to.Id);
                if (!legs.TryGetValue(key, out double eta))
                {
                    eta = from == null ? RushClaimTime(unit, to, InitialRushEnd - world.Time, useCurrentPath: false) :
                        OpeningRushLeg(unit, from, to);
                    legs.Add(key, eta);
                }
                return eta;
            }

            double Finish(OpeningRoute route, out double claimTime)
            {
                claimTime = 0;
                int crew = route.Unit.IsRobot ? 1 + route.Unit.Minions.Count : 0;
                ZObject previous = null;
                double elapsed = 0;
                for (int i = 0; i < route.Stops.Count; i++)
                {
                    var target = route.Stops[i];
                    elapsed += Leg(route.Unit, previous, target);
                    claimTime += elapsed;
                    if (!double.IsFinite(elapsed) || elapsed >= InitialRushEnd - world.Time ||
                        elapsed + RushMargin >= RushDeadline(target)) return double.PositiveInfinity;
                    if (i == 0)
                    {
                        var key = (route.Unit.Id, target.Id);
                        if (!firstLegLegal.TryGetValue(key, out bool legal))
                        {
                            legal = CanFinishRushClaim(route.Unit, target, elapsed);
                            firstLegLegal.Add(key, legal);
                        }
                        if (!legal) return double.PositiveInfinity;
                    }
                    // Boarding normally consumes one member. An APC takes the entire squad.
                    if (RushClaimMode(target) == WpMode.Enter)
                    {
                        crew = target.Type == "apc" ? 0 : crew - 1;
                        if (crew <= 0 && i < route.Stops.Count - 1) return double.PositiveInfinity;
                    }
                    previous = target;
                }
                return elapsed;
            }
        }

        // A crew change on a longer route must preserve the follow-up territory claim.
        bool IsOpeningEndpoint(ZObject target, bool singleStop) => target.Type == "flag" ||
            world.ZoneOf(target)?.Flag is ZObject flag &&
            rushTerritories.TryGetValue(flag.Id, out var territory) &&
            (territory == RushTerritory.Disputed || territory == RushTerritory.Dedicated &&
                singleStop && target.Kind == ZKind.Cannon && target.CanBeEntered() && openingFlagRoutes.Contains(flag.Id));

        double OpeningRushLeg(ZObject unit, ZObject from, ZObject target) =>
            PlanningLeg(unit, from.CenterX, from.CenterY, target.CenterX, target.CenterY);

        double PlanningLeg(ZObject unit, int x, int y, int endX, int endY) =>
            RouteTimeFrom(unit, x, y, endX, endY);

        int OpeningClaimPriority(ZObject target)
        {
            if (rushTerritories.TryGetValue(target.Id, out var territory))
            {
                if (territory == RushTerritory.Dedicated) return 3;
                if (territory == RushTerritory.Disputed) return target.Type == "flag" ? 1 : 2;
            }
            // Let shared capture rules take an enemy-dedicated flag on the way.
            return target.Type == "flag" ? -1 : 0;
        }
        static bool IsPremiumRushEquipment(ZObject target) =>
            target.Type is "heavy" or "missile_launcher" or "missile_cannon";

        static bool IsDecisiveRushForce(ZObject target) => IsPremiumRushEquipment(target) ||
            target.Type is "medium" or "mtank" or "mammoth" or "bizon";

        bool ProtectOpeningEquipment(ZObject unit)
        {
            if (!InitialRush || !unit.IsRobot) return false;
            foreach (var waypoint in unit.Waypoints)
            {
                if (waypoint.mode != WpMode.Enter || world.Get(waypoint.refId) is not ZObject target ||
                    !IsPremiumRushEquipment(target) || !RushObjective(target)) continue;
                double before = Math.Min(InitialRushEnd - world.Time, RushDeadline(target) - RushMargin);
                double eta = RushClaimTime(unit, target, before);
                if (CanFinishRushClaim(unit, target, eta)) return true;
            }
            return false;
        }
        bool CanJoinOpeningFight(ZObject unit, bool decisive)
        {
            if (!RushAvailable(unit) || ProtectOpeningEquipment(unit)) return false;
            if (!decisive || unit.Waypoints.Count == 0) return true;
            return rushTerritories.TryGetValue(unit.Waypoints[0].refId, out var territory) &&
                territory == RushTerritory.Disputed;
        }
        bool PreserveNextOpeningClaim(ZObject unit)
        {
            var next = unit.Waypoints[1];
            if (!openingRouteStops.Contains(next.refId) || world.Get(next.refId) is not ZObject target ||
                !RushObjective(target) || next.mode != RushClaimMode(target)) return false;
            double by = Math.Min(InitialRushEnd - world.Time, RushDeadline(target) - RushMargin);
            double eta = RushClaimTime(unit, target, by, useCurrentPath: false);
            return eta < by && CanFinishRushClaim(unit, target, eta);
        }

        void ObservePendingRushStops()
        {
            pendingRouteStops.Clear();
            if (openingRouteStops.Count == 0) return;
            foreach (var unit in units)
            for (int i = 1; i < unit.Waypoints.Count; i++)
            {
                var order = unit.Waypoints[i];
                if (!openingRouteStops.Contains(order.refId)) continue;
                var target = world.Get(order.refId);
                if (target != null && RushObjective(target) && order.mode == RushClaimMode(target))
                    pendingRouteStops.Add(target.Id);
            }
        }
    }
}

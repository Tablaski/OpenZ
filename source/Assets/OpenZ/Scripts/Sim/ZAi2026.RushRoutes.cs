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
            internal double Finish;

            internal OpeningRoute(ZObject unit) => Unit = unit;
        }

        bool openingRoutesPlanned;
        readonly HashSet<int> openingRouteStops = new(), pendingRouteStops = new();

        void PlanOpeningRushRoutes()
        {
            if (openingRoutesPlanned) return;
            openingRoutesPlanned = true;
            var routes = new List<OpeningRoute>();
            foreach (var unit in units)
                if (RushAvailable(unit) && unit.Waypoints.Count == 0)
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

            var retained = new HashSet<int>();
            foreach (var route in routes)
            {
                RepairEndpoint(route);
                foreach (var stop in route.Stops) retained.Add(stop.Id);
            }
            foreach (var (target, _, _, _) in targets)
                if (!retained.Contains(target.Id)) Assign(target, requireEndpoint: true);

            foreach (var route in routes)
            {
                if (route.Stops.Count == 0) continue;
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
                double bestCost = double.PositiveInfinity, bestFinish = double.PositiveInfinity;
                foreach (var route in routes)
                {
                    if (!CanRushClaim(route.Unit, target)) continue;
                    for (int position = 0; position <= route.Stops.Count; position++)
                    {
                        if (requireEndpoint && position == route.Stops.Count && !IsOpeningEndpoint(target)) continue;
                        var from = position == 0 ? route.Unit : route.Stops[position - 1];
                        int territory = TerritorySteps(from, target);
                        if (territory > bestTerritory) continue;
                        route.Stops.Insert(position, target);
                        double finish = Finish(route);
                        route.Stops.RemoveAt(position);
                        if (!double.IsFinite(finish)) continue;
                        double cost = finish - route.Finish;
                        if (territory == bestTerritory && (cost > bestCost || cost == bestCost && finish >= bestFinish)) continue;
                        best = route;
                        index = position;
                        bestCost = cost;
                        bestFinish = finish;
                        bestTerritory = territory;
                    }
                }
                if (best == null) return;
                best.Stops.Insert(index, target);
                best.Finish = bestFinish;
            }

            void RepairEndpoint(OpeningRoute route)
            {
                if (route.Stops.Count == 0 || IsOpeningEndpoint(route.Stops[^1])) return;
                int endpoint = route.Stops.FindLastIndex(IsOpeningEndpoint);
                if (endpoint >= 0)
                {
                    var target = route.Stops[endpoint];
                    route.Stops.RemoveAt(endpoint);
                    route.Stops.Add(target);
                    double finish = Finish(route);
                    if (double.IsFinite(finish)) { route.Finish = finish; return; }
                    route.Stops.RemoveAt(route.Stops.Count - 1);
                    route.Stops.Insert(endpoint, target);
                }
                route.Stops.RemoveRange(endpoint + 1, route.Stops.Count - endpoint - 1);
                route.Finish = Finish(route);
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

            double Finish(OpeningRoute route)
            {
                int crew = route.Unit.IsRobot ? 1 + route.Unit.Minions.Count : 0;
                ZObject previous = null;
                double elapsed = 0;
                for (int i = 0; i < route.Stops.Count; i++)
                {
                    var target = route.Stops[i];
                    elapsed += Leg(route.Unit, previous, target);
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

        bool IsOpeningEndpoint(ZObject target) => target.Type == "flag" ||
            world.ZoneOf(target)?.Flag is ZObject flag &&
            rushTerritories.TryGetValue(flag.Id, out var territory) && territory == RushTerritory.Disputed;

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

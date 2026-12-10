using System;
using System.Collections.Generic;

namespace OpenZ.Sim
{
    internal sealed partial class ZAi2026
    {
        const double InitialRushEnd = 120;
        const double RushMargin = .25;
        bool InitialRush => level == ZBotDifficulty.Zod && world.UseAi2026InitialRush && world.Time < InitialRushEnd;

        readonly Dictionary<int, bool> rushHomeObjectives = new();
        readonly Dictionary<int, double> rushDeadlines = new();
        readonly List<ZObject> rushObjectives = new(), rushRivals = new();
        readonly List<(ZObject Unit, ZObject Target, WpMode Mode, bool Home, double Eta, double Score)> rushChoices = new();
        readonly HashSet<int> rushReserved = new();
        readonly List<(int X, int Y, int EndX, int EndY, double Start, double Duration)> rushRoute = new();
        bool rushOpeningMeasured;

        static bool RushObjective(ZObject target) => Alive(target) && target.Owner == Team.Neutral &&
            (target.Type == "flag" || target.CanBeEntered() && !target.IsTowerGun);

        static bool CanRushClaim(ZObject unit, ZObject target) => target.Type == "flag" ||
            unit.IsRobot && !unit.IsMinion && unit.EvilMayEnter(target);

        bool RushActor(ZObject unit) => !planned.Contains(unit.Id) && !unit.Stunned && !unit.BehaviorDodging &&
            unit.CanOverwriteWP() && unit != sortieCrew && unit != diversionUnit &&
            !WithdrawalInProgress(unit) && !IsFrontCover(unit) && !OpeningIdle(unit);

        bool RushAvailable(ZObject unit) => RushActor(unit) && unit.AttackObject == null &&
            (unit.Waypoints.Count == 0 || unit.Waypoints[0].mode == WpMode.Move && unit.Waypoints[0].refId >= 0 &&
                world.Get(unit.Waypoints[0].refId)?.Type == "flag");

        void PlanInitialRush()
        {
            rushObjectives.Clear();
            rushRivals.Clear();
            rushDeadlines.Clear();
            foreach (var target in world.Objects)
                if (RushObjective(target)) rushObjectives.Add(target);
            foreach (var rival in world.UnitObjects)
                if (Alive(rival) && rival.Owner != Team.Neutral && !world.AreAllied(team, rival.Owner) &&
                    (Commandable(rival) || rival.IsMinion && rival.CanMove))
                    rushRivals.Add(rival);

            if (!rushOpeningMeasured)
            {
                foreach (var target in rushObjectives)
                {
                    double friendly = double.PositiveInfinity;
                    foreach (var ally in allies)
                        if (ally.CanMove && !ally.IsMinion && Commandable(ally))
                            friendly = Math.Min(friendly, RushClaimTime(ally, target, friendly, useCurrentPath: false));
                    bool homeSide = double.IsFinite(friendly);
                    if (homeSide)
                        foreach (var rival in rushRivals)
                            if (!rival.IsMinion && RushClaimTime(rival, target, friendly, useCurrentPath: false) < friendly)
                            {
                                homeSide = false;
                                break;
                            }
                    rushHomeObjectives[target.Id] = homeSide;
                }
                rushOpeningMeasured = true;
            }

            if (EmergencyAtHome) return;
            foreach (var rival in rushRivals)
                if (!rival.Stunned && rival.Waypoints.Count > 0) ReadRushRoute(rival);

            rushReserved.Clear();
            // Keep viable claims across cycles and release a runner whose current race is lost.
            foreach (var unit in units)
            {
                if (unit.Waypoints.Count == 0 || !RushActor(unit)) continue;
                var order = unit.Waypoints[0];
                var target = world.Get(order.refId);
                if (target == null || !RushObjective(target)) continue;
                if (order.mode == WpMode.Attack)
                {
                    double deadline = RushDeadline(target);
                    if (double.IsFinite(deadline) && CanDenySalvage(unit, target, deadline, RushEquipmentValue(target),
                        out _, out _))
                    {
                        rushReserved.Add(target.Id);
                        planned.Add(unit.Id);
                    }
                    else orders.Stop(unit, target);
                    continue;
                }
                if (order.mode != (target.Type == "flag" ? WpMode.Move : WpMode.Enter)) continue;
                double eta = RushClaimTime(unit, target, InitialRushEnd - world.Time);
                if (!rushReserved.Contains(target.Id) && CanFinishRushClaim(unit, target, eta))
                {
                    rushReserved.Add(target.Id);
                    planned.Add(unit.Id);
                }
                else orders.Stop(unit, target);
            }

            rushChoices.Clear();
            foreach (var target in rushObjectives)
            {
                if (rushReserved.Contains(target.Id) || assigned.ContainsKey(target.Id)) continue;
                bool flag = target.Type == "flag";
                bool homeSide = rushHomeObjectives.TryGetValue(target.Id, out bool homeObjective) && homeObjective;
                double value = flag ? FlagImportance(target) / 6 : RushEquipmentValue(target);
                double limit = Math.Min(InitialRushEnd - world.Time, RushDeadline(target) - RushMargin);
                foreach (var unit in units)
                {
                    if (!RushAvailable(unit)) continue;
                    double eta = RushClaimTime(unit, target, limit);
                    if (CanFinishRushClaim(unit, target, eta))
                        rushChoices.Add((unit, target, flag ? WpMode.Move : WpMode.Enter, homeSide, eta,
                            value / (1 + eta / 5)));
                    if (!flag && !homeSide && double.IsFinite(RushDeadline(target)) &&
                        CanDenySalvage(unit, target, limit, value, out double finish, out bool trade))
                        rushChoices.Add((unit, target, WpMode.Attack, false, finish,
                            value / (1 + finish / 5) * (trade ? .35 : .65)));
                }
            }
            rushChoices.Sort((a, b) =>
            {
                int order = b.Home.CompareTo(a.Home);
                if (order == 0) order = (a.Mode == WpMode.Attack).CompareTo(b.Mode == WpMode.Attack);
                if (order == 0) order = b.Score.CompareTo(a.Score);
                if (order == 0) order = a.Eta.CompareTo(b.Eta);
                if (order == 0) order = a.Target.Id.CompareTo(b.Target.Id);
                return order != 0 ? order : a.Unit.Id.CompareTo(b.Unit.Id);
            });
            foreach (var choice in rushChoices)
            {
                if (planned.Contains(choice.Unit.Id) || rushReserved.Contains(choice.Target.Id)) continue;
                var order = new ZWaypoint
                {
                    mode = choice.Mode, refId = choice.Target.Id, x = choice.Target.CenterX, y = choice.Target.CenterY,
                    attackTo = choice.Mode == WpMode.Attack
                };
                string reason = choice.Home ? "Secure nearby neutral objective in the initial rush" :
                    choice.Mode == WpMode.Attack ? "Deny neutral equipment before hostile boarding" :
                    "Take a neutral objective before the opponent";
                if (orders.Send(choice.Unit, order, planned, urgent: true, reason: reason))
                    rushReserved.Add(choice.Target.Id);
            }
        }

        double RushEquipmentValue(ZObject target) =>
            Math.Clamp(target.U == null ? 1 : Value(target.U) / 1500, .35, 5) *
            Math.Sqrt((double)target.Health / Math.Max(1, target.MaxHealth));

        double RushDeadline(ZObject target) => rushDeadlines.TryGetValue(target.Id, out double eta)
            ? eta : double.PositiveInfinity;

        bool CanFinishRushClaim(ZObject unit, ZObject target, double eta)
        {
            if (!double.IsFinite(eta) || eta + RushMargin >= RushDeadline(target) ||
                RepeatsStoppedApproach(unit, target.Id, target.CenterX, target.CenterY)) return false;
            if (target.Type == "flag")
                return world.CanCaptureFlag(team, target) && !InWithdrawalArea(unit, target.CenterX, target.CenterY) &&
                    CanCompleteFlagRun(unit, target, eta, routeChecked: true);
            return !target.AutoEnterLocked && SalvageSurvives(unit, target.CenterX, target.CenterY, eta, 0);
        }

        // Read actual path points for the active order, then preview only queued transit legs.
        // A combat or building interaction can change the route before the following order starts.
        void ReadRushRoute(ZObject rival)
        {
            int x = rival.CenterX, y = rival.CenterY;
            double elapsed = rival.PathHeld ? 2 : 0;
            double speed = RushSpeed(rival);
            rushRoute.Clear();
            for (int i = 0; i < rival.Waypoints.Count && elapsed < InitialRushEnd - world.Time; i++)
            {
                var order = rival.Waypoints[i];
                if (order.mode is not (WpMode.Move or WpMode.ForceMove or WpMode.Enter or WpMode.PickupGrenades)) break;
                bool active = i == 0 && rival.PathPlannedFor(order);
                var (endX, endY) = active ? rival.PathFinalPoint : (order.x, order.y);
                if (active)
                {
                    var (px, py) = rival.CurrentTarget;
                    AddLeg(px, py);
                    if (rival.PathPoints != null)
                        foreach (var point in rival.PathPoints) AddLeg(point.x, point.y);
                }
                else
                {
                    using var grid = world.Path.Kind(world.GridKindOf(rival));
                    if (!world.Path.DirectPathPossible(x, y, endX, endY, rival.IsRobot, false))
                    {
                        var detour = world.Path.PreviewDetour(x, y, endX, endY, rival.IsRobot);
                        if (detour == null || detour.Count == 0) break;
                        foreach (var point in detour) AddLeg(point.X, point.Y);
                    }
                    AddLeg(endX, endY);
                }
                if (order.mode == WpMode.Enter)
                {
                    var target = world.Get(order.refId);
                    if (target != null && target.CanBeEntered() && CanRushClaim(rival, target) &&
                        target.UnderCursor(x, y) && (order.playerGiven || !target.AutoEnterLocked))
                        SetRushDeadline(target, elapsed);
                    break;
                }
            }
            foreach (var target in rushObjectives)
            {
                if (target.Type != "flag" || !world.CanCaptureFlag(rival.Owner, target)) continue;
                if (target.IntersectsObject(rival)) SetRushDeadline(target, 0);
                foreach (var leg in rushRoute)
                {
                    if (leg.Start >= RushDeadline(target)) break;
                    double fraction = RushFlagIntersection(rival, target, leg.X, leg.Y, leg.EndX, leg.EndY);
                    if (!double.IsFinite(fraction)) continue;
                    SetRushDeadline(target, leg.Start + leg.Duration * fraction);
                    break;
                }
            }

            void AddLeg(int endX, int endY)
            {
                double duration = RushLegTime(x, y, endX, endY, speed);
                rushRoute.Add((x, y, endX, endY, elapsed, duration));
                elapsed += duration;
                x = endX;
                y = endY;
            }
        }

        void SetRushDeadline(ZObject target, double eta)
        {
            if (eta < RushDeadline(target)) rushDeadlines[target.Id] = eta;
        }

        double RushClaimTime(ZObject unit, ZObject target, double before, bool useCurrentPath = true)
        {
            if (!CanRushClaim(unit, target)) return double.PositiveInfinity;
            int x = unit.CenterX, y = unit.CenterY, endX = target.CenterX, endY = target.CenterY;
            bool flag = target.Type == "flag";
            if (flag ? target.IntersectsObject(unit) : target.UnderCursor(x, y)) return 0;
            double speed = RushSpeed(unit);
            double radius = Math.Max(target.WidthPix + unit.WidthPix, target.HeightPix + unit.HeightPix);
            if (Math.Max(0, ZAiGeometry.Distance(unit, target) - radius) / (speed * 1.689) >= before)
                return double.PositiveInfinity;
            bool active = useCurrentPath && SalvageOrder(unit, target, flag ? WpMode.Move : WpMode.Enter) &&
                unit.PathPlannedFor(unit.Waypoints[0]);
            double eta = active && unit.PathHeld ? 2 : 0;
            if (active)
            {
                var (px, py) = unit.CurrentTarget;
                if (AddLeg(px, py)) return eta;
                if (unit.PathPoints != null)
                    foreach (var point in unit.PathPoints)
                        if (AddLeg(point.x, point.y)) return eta;
                return double.PositiveInfinity;
            }
            using var grid = world.Path.Kind(world.GridKindOf(unit));
            if (!world.Path.DirectPathPossible(x, y, endX, endY, unit.IsRobot, false))
            {
                var path = world.Path.PreviewDetour(unit.LocX + 8, unit.LocY + 8, endX, endY, unit.IsRobot);
                if (path == null || path.Count == 0) return double.PositiveInfinity;
                foreach (var point in path)
                {
                    if (AddLeg(point.X, point.Y)) return eta;
                    if (eta >= before) return double.PositiveInfinity;
                }
            }
            return AddLeg(endX, endY) ? eta : double.PositiveInfinity;

            bool AddLeg(int px, int py)
            {
                double fraction = flag ? RushFlagIntersection(unit, target, x, y, px, py) :
                    RushIntersection(x, y, px, py, target.LocX, target.LocY,
                        target.LocX + target.WidthPix, target.LocY + target.HeightPix);
                bool reaches = double.IsFinite(fraction);
                eta += reaches
                    ? RushLegTime(x, y, x + (int)((px - x) * fraction), y + (int)((py - y) * fraction), speed)
                    : RushLegTime(x, y, px, py, speed);
                x = px;
                y = py;
                return reaches;
            }
        }

        double RushSpeed(ZObject unit) => unit.RealMoveSpeed > 0
            ? Math.Max(1, unit.RealMoveSpeed / Math.Max(.25, world.Map.TileWalkSpeed(unit.CenterX, unit.CenterY)))
            : Math.Max(1, unit.MoveSpeed);

        double RushLegTime(int x, int y, int endX, int endY, double speed)
        {
            double dx = endX - x, dy = endY - y;
            double distance = Math.Sqrt(dx * dx + dy * dy);
            int steps = Math.Max(1, (int)Math.Ceiling(distance / 16));
            double terrainTime = 0;
            for (int i = 0; i < steps; i++)
            {
                double fraction = (i + .5) / steps;
                terrainTime += 1 / Math.Max(.25, world.Map.TileWalkSpeed(x + (int)(dx * fraction), y + (int)(dy * fraction)));
            }
            return distance * terrainTime / (steps * speed);
        }

        static double RushFlagIntersection(ZObject unit, ZObject flag, int x, int y, int endX, int endY) =>
            RushIntersection(x, y, endX, endY, flag.LocX - (unit.WidthPix - unit.WidthPix / 2) + 1,
                flag.LocY - (unit.HeightPix - unit.HeightPix / 2) + 1,
                flag.LocX + flag.WidthPix + unit.WidthPix / 2 - 1, flag.LocY + flag.HeightPix + unit.HeightPix / 2 - 1);

        static double RushIntersection(int x, int y, int endX, int endY, int left, int top, int right, int bottom)
        {
            double enter = 0, exit = 1;
            return Clip(x, endX, left, right) && Clip(y, endY, top, bottom) ? enter : double.PositiveInfinity;

            bool Clip(int from, int to, int min, int max)
            {
                if (from == to) return from >= min && from <= max;
                double first = (double)(min - from) / (to - from), last = (double)(max - from) / (to - from);
                enter = Math.Max(enter, Math.Min(first, last));
                exit = Math.Min(exit, Math.Max(first, last));
                return enter <= exit;
            }
        }
    }

    public sealed partial class ZWorld
    {
        public bool UseAi2026InitialRush { get; set; } = true;
    }
}

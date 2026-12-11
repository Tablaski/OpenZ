using System;
using System.Collections.Generic;

namespace OpenZ.Sim
{
    internal sealed partial class ZAi2026
    {
        const double InitialRushEnd = 120;
        const double RushMargin = .25;
        bool InitialRush => level == ZBotDifficulty.Zod && world.UseAi2026InitialRush && world.Time < InitialRushEnd;

        const double RushContestWindow = 20;
        enum RushTerritory { Dedicated, Disputed, Hostile }
        readonly Dictionary<int, RushTerritory> rushTerritories = new();
        readonly Dictionary<int, double> rushDeadlines = new();
        readonly Dictionary<int, ZObject> rushFirstRival = new();
        readonly List<ZObject> rushObjectives = new(), rushRivals = new();
        readonly List<(ZObject Unit, ZObject Target, WpMode Mode, bool Home, double Eta, double Score)> rushChoices = new();
        readonly HashSet<int> rushReserved = new();
        readonly List<(int X, int Y, int EndX, int EndY, double Start, double Duration)> rushRoute = new();
        bool rushOpeningMeasured;

        static bool RushObjective(ZObject target) => Alive(target) && target.Owner == Team.Neutral &&
            (target.Type == "flag" || target.Type == "grenades" && target.Grenades > 0 ||
                target.CanBeEntered() && !target.IsTowerGun);

        static bool CanRushClaim(ZObject unit, ZObject target) => target.Type == "flag" ||
            (target.Type == "grenades" ? unit.CanPickupGrenades() :
                unit.IsRobot && !unit.IsMinion && unit.EvilMayEnter(target));

        static WpMode RushClaimMode(ZObject target) => target.Type switch
        {
            "flag" => WpMode.Move, "grenades" => WpMode.PickupGrenades, _ => WpMode.Enter
        };

        bool RushActor(ZObject unit) => CanPlanUnit(unit) && unit != sortieCrew && unit != diversionUnit &&
            !WithdrawalInProgress(unit) && !IsFrontCover(unit) && !OpeningIdle(unit);

        bool RushAvailable(ZObject unit) => RushActor(unit) && unit.AttackObject == null &&
            (unit.Waypoints.Count == 0 || unit.Waypoints[0].mode == WpMode.Move && unit.Waypoints[0].refId >= 0 &&
                world.Get(unit.Waypoints[0].refId)?.Type == "flag");

        void PlanRushPriorities()
        {
            rushObjectives.Clear();
            rushRivals.Clear();
            rushDeadlines.Clear();
            rushFirstRival.Clear();
            foreach (var target in world.Objects)
                if (RushObjective(target) && (target.Type != "crane" || RushCraneHasWork(target))) rushObjectives.Add(target);
            foreach (var rival in world.UnitObjects)
                if (Alive(rival) && rival.Owner != Team.Neutral && !world.AreAllied(team, rival.Owner) &&
                    (Commandable(rival) || rival.IsMinion && rival.CanMove) && enemies.Contains(rival))
                    rushRivals.Add(rival);

            if (!rushOpeningMeasured)
            {
                foreach (var target in rushObjectives)
                {
                    double friendly = double.PositiveInfinity;
                    foreach (var ally in allies)
                        if (ally.CanMove && !ally.IsMinion && Commandable(ally))
                            friendly = Math.Min(friendly, RushClaimTime(ally, target, friendly, useCurrentPath: false));
                    double hostile = double.PositiveInfinity;
                    foreach (var rival in rushRivals)
                        if (!rival.IsMinion)
                            hostile = Math.Min(hostile, RushClaimTime(rival, target, hostile, useCurrentPath: false));
                    rushTerritories[target.Id] = hostile - friendly > RushContestWindow ? RushTerritory.Dedicated :
                        friendly - hostile > RushContestWindow ? RushTerritory.Hostile : RushTerritory.Disputed;
                }
                rushOpeningMeasured = true;
            }

            if (EmergencyAtHome) return;
            foreach (var rival in rushRivals)
                if (!rival.Stunned && rival.Waypoints.Count > 0)
                {
                    if (!sight.HasLimitedInformation) ReadRushRoute(rival);
                    else ReadObservedRushIntent(rival);
                }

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
                    if (!target.CanBeEntered()) continue;
                    double deadline = RushDeadline(target);
                    if (double.IsFinite(deadline) && CanDenySalvage(unit, target, deadline, RushEquipmentValue(target),
                        out _, out _))
                    {
                        rushReserved.Add(target.Id);
                        orders.Reserve(unit.Id);
                    }
                    else orders.Stop(unit, target);
                    continue;
                }
                if (order.mode != RushClaimMode(target)) continue;
                double eta = RushClaimTime(unit, target, InitialRushEnd - world.Time);
                if (!rushReserved.Contains(target.Id) && CanFinishRushClaim(unit, target, eta))
                {
                    rushReserved.Add(target.Id);
                    orders.Reserve(unit.Id);
                }
                else orders.Stop(unit, target);
            }

            rushChoices.Clear();
            foreach (var target in rushObjectives)
            {
                if (rushReserved.Contains(target.Id) || assigned.ContainsKey(target.Id)) continue;
                bool flag = target.Type == "flag";
                bool homeSide = rushTerritories.TryGetValue(target.Id, out var territory) && territory == RushTerritory.Dedicated;
                double value = flag ? FlagImportance(target) / 6 : RushEquipmentValue(target);
                double limit = Math.Min(InitialRushEnd - world.Time, RushDeadline(target) - RushMargin);
                foreach (var unit in units)
                {
                    if (RushAvailable(unit))
                    {
                        double eta = RushClaimTime(unit, target, limit);
                        if (CanFinishRushClaim(unit, target, eta))
                            rushChoices.Add((unit, target, RushClaimMode(target), homeSide, eta,
                                ScoreRushClaim(unit, target, value, eta, homeSide)));
                    }
                    if (target.CanBeEntered() && !homeSide && double.IsFinite(RushDeadline(target)) && RushActor(unit) &&
                        !HasMissionOtherThanCombat(unit) &&
                        CanDenySalvage(unit, target, limit, value, out double finish, out bool trade))
                        rushChoices.Add((unit, target, WpMode.Attack, false, finish,
                            ScoreRushClaim(unit, target, value, finish, homeSide) * (trade ? .35 : .65)));
                }
            }
            rushChoices.Sort((a, b) =>
            {
                int order = b.Home.CompareTo(a.Home);
                if (order == 0) order = b.Score.CompareTo(a.Score);
                if (order == 0) order = a.Eta.CompareTo(b.Eta);
                if (order == 0) order = a.Target.Id.CompareTo(b.Target.Id);
                return order != 0 ? order : a.Unit.Id.CompareTo(b.Unit.Id);
            });
            foreach (var choice in rushChoices)
            {
                if (orders.IsReserved(choice.Unit.Id) || rushReserved.Contains(choice.Target.Id)) continue;
                if (choice.Target.Type == "apc" && choice.Mode == WpMode.Enter && rushChoices.Exists(other =>
                    other.Target == choice.Target && other.Mode == WpMode.Enter && !orders.IsReserved(other.Unit.Id) &&
                    ApcCrewRank(other.Unit) > ApcCrewRank(choice.Unit))) continue;
                var order = new ZWaypoint
                {
                    mode = choice.Mode, refId = choice.Target.Id, x = choice.Target.CenterX, y = choice.Target.CenterY,
                    attackTo = choice.Mode == WpMode.Attack
                };
                string reason = choice.Home ? "Secure nearby neutral objective in the initial rush" :
                    choice.Mode == WpMode.Attack ? "Deny neutral equipment before hostile boarding" :
                    "Take a neutral objective before the opponent";
                if (orders.Send(choice.Unit, order, urgent: true, reason: reason))
                    rushReserved.Add(choice.Target.Id);
            }
            PlanDisputedRushFight();
            PlanRushBridgeAccess();
        }

        void PlanDisputedRushFight()
        {
            if (!world.UseAi2026TacticalGroups) return;
            foreach (var flag in rushObjectives)
            {
                if (flag.Type != "flag" || rushReserved.Contains(flag.Id) ||
                    !rushFirstRival.TryGetValue(flag.Id, out var threat) ||
                    !rushTerritories.TryGetValue(flag.Id, out var territory) || territory != RushTerritory.Disputed ||
                    RushDeadline(flag) > 10 || tacticalGroups.Exists(group => group.Target == threat)) continue;
                foreach (var lead in units)
                {
                    if (!RushAvailable(lead) || !AvailableGroupShooter(lead, threat) ||
                        ZAiGeometry.DistanceSquared(lead, flag.CenterX, flag.CenterY) > 340L * 340) continue;
                    double first = GroupShot(lead, threat);
                    if (first > 8) continue;
                    foreach (var helper in units)
                    {
                        if (helper.Id <= lead.Id || !RushAvailable(helper) || !AvailableGroupShooter(helper, threat) ||
                            ZAiGeometry.DistanceSquared(helper, flag.CenterX, flag.CenterY) > 340L * 340) continue;
                        double second = GroupShot(helper, threat);
                        if (second > 8 || !GroupCanFight(lead, first, helper, second, threat)) continue;
                        var group = new TacticalGroup { Target = threat };
                        group.Members.Add(lead);
                        group.Members.Add(helper);
                        if (!ReviewGroupAttack(group)) continue;
                        tacticalGroups.Add(group);
                        return;
                    }
                }
            }
        }

        double ScoreRushClaim(ZObject unit, ZObject target, double value, double eta, bool dedicated)
        {
            double score = value / (1 + eta / 5);
            if (target.Type == "flag") return score;
            if (target.Type == "apc")
                score *= 1 + .4 * ApcCrewRank(unit);
            else
                score *= (unit.Type is "grunt" or "psycho" ? 1.2 : 1) /
                    (1 + MobileBuildValue(unit) / (180 + 12 * eta));
            double lead = RushDeadline(target) - eta;
            return score * (!dedicated && double.IsFinite(lead) ? 1 + Math.Clamp(lead, 0, 20) / 20 : 1);
        }

        static int ApcCrewRank(ZObject unit) => unit.Type switch
        {
            "pyro" => 4, "laser" => 3, "sniper" => 2, "tough" => 1, _ => 0
        };

        bool RushCraneHasWork(ZObject crane)
        {
            foreach (var bridge in objectives)
            {
                if (!bridge.IsBridge || !bridge.Destroyed || !bridge.CanBeRepairedByCrane(team) ||
                    !bridge.GetCraneEntrance(out int x, out int y, out int x2, out int y2) ||
                    ZAiGeometry.DistanceSquared(bridge, crane.CenterX, crane.CenterY) > 400L * 400) continue;
                bool first = world.Path.InSameRegion(crane.CenterX, crane.CenterY, x, y, false);
                bool second = world.Path.InSameRegion(crane.CenterX, crane.CenterY, x2, y2, false);
                if (first == second) continue;
                foreach (var target in objectives)
                    if (target.Type == "flag" && target.Owner == Team.Neutral &&
                        ZAiGeometry.DistanceSquared(target, bridge.CenterX, bridge.CenterY) <= 400L * 400 &&
                        world.Path.InSameRegion(target.CenterX, target.CenterY, first ? x2 : x, first ? y2 : y, true) &&
                        !world.Path.InSameRegion(target.CenterX, target.CenterY, first ? x : x2, first ? y : y2, true))
                        return true;
            }
            return false;
        }

        void PlanRushBridgeAccess()
        {
            foreach (var crane in units)
            {
                if (crane.Type != "crane" || !RushAvailable(crane)) continue;
                ZObject best = null;
                double bestArrival = Math.Min(30, InitialRushEnd - world.Time);
                foreach (var bridge in objectives)
                {
                    if (!bridge.IsBridge || !bridge.Destroyed || !bridge.CanBeRepairedByCrane(team) ||
                        !bridge.GetCraneEntrance(out int x, out int y, out int x2, out int y2) ||
                        assigned.ContainsKey(bridge.Id)) continue;
                    double first = SalvageTravel(crane, x, y, before: bestArrival);
                    double second = SalvageTravel(crane, x2, y2, before: bestArrival);
                    bool fromFirst = first <= second;
                    double arrival = Math.Min(first, second);
                    if (arrival >= bestArrival) continue;
                    int nearX = fromFirst ? x : x2, nearY = fromFirst ? y : y2;
                    int farX = fromFirst ? x2 : x, farY = fromFirst ? y2 : y;
                    foreach (var target in rushObjectives)
                    {
                        if (target.Type != "flag" || rushReserved.Contains(target.Id) ||
                            !rushTerritories.TryGetValue(target.Id, out var territory) || territory == RushTerritory.Hostile ||
                            ZAiGeometry.DistanceSquared(target, farX, farY) > 400L * 400 ||
                            !world.Path.InSameRegion(farX, farY, target.CenterX, target.CenterY, true) ||
                            world.Path.InSameRegion(nearX, nearY, target.CenterX, target.CenterY, true)) continue;
                        if (ThreatAlongMove(crane, nearX, nearY) != null) break;
                        best = bridge;
                        bestArrival = arrival;
                        break;
                    }
                }
                if (best != null) Issue(crane, best, WpMode.CraneRepair, reason: "Open a bridge to an initial rush objective");
            }
        }

        double RushEquipmentValue(ZObject target) =>
            (target.Type == "missile_launcher" ? 12 : target.Type == "gatling" ? .35 :
                target.Type == "grenades" ? Math.Clamp(target.Grenades / 8d, .25, 2) :
                Math.Clamp(target.U == null ? 1 : Value(target.U) / 1500, .35, 5)) *
            Math.Sqrt((double)target.Health / Math.Max(1, target.MaxHealth));

        double RushDeadline(ZObject target) => rushDeadlines.TryGetValue(target.Id, out double eta)
            ? eta : double.PositiveInfinity;

        bool CanFinishRushClaim(ZObject unit, ZObject target, double eta)
        {
            if (!double.IsFinite(eta) || eta + RushMargin >= RushDeadline(target) ||
                RepeatsStoppedApproach(unit, target.Id, target.CenterX, target.CenterY)) return false;
            if (target.Type == "flag")
            {
                if (rushFirstRival.TryGetValue(target.Id, out var rival) &&
                    RushDeadline(target) <= eta + RushContestWindow && rival.CanAttackObject(unit) &&
                    (!unit.CanAttackObject(rival) || Engagement(unit, rival) < 1) &&
                    !HasTimelyCoveringFire(unit, rival, eta + 3)) return false;
                return world.CanCaptureFlag(team, target) && !InWithdrawalArea(unit, target.CenterX, target.CenterY) &&
                    CanCompleteFlagRun(unit, target, eta, routeChecked: true);
            }
            return (target.Type == "grenades" || !target.AutoEnterLocked) &&
                SalvageSurvives(unit, target.CenterX, target.CenterY, eta, 0);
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
                if (order.mode is WpMode.Enter or WpMode.PickupGrenades)
                {
                    var target = world.Get(order.refId);
                    if (target != null && RushObjective(target) && CanRushClaim(rival, target) &&
                        (order.playerGiven || !target.AutoEnterLocked))
                        SetRushDeadline(target, rival, target.UnderCursor(x, y) ? elapsed :
                            i == 0 ? RushClaimTime(rival, target, InitialRushEnd - world.Time, useCurrentPath: false) :
                            double.PositiveInfinity);
                    break;
                }
            }
            foreach (var target in rushObjectives)
            {
                if (target.Type != "flag" || !world.CanCaptureFlag(rival.Owner, target)) continue;
                if (target.IntersectsObject(rival)) SetRushDeadline(target, rival, 0);
                foreach (var leg in rushRoute)
                {
                    if (leg.Start >= RushDeadline(target)) break;
                    double fraction = RushFlagIntersection(rival, target, leg.X, leg.Y, leg.EndX, leg.EndY);
                    if (!double.IsFinite(fraction)) continue;
                    SetRushDeadline(target, rival, leg.Start + leg.Duration * fraction);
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

        void ReadObservedRushIntent(ZObject rival)
        {
            foreach (var target in rushObjectives)
            {
                if (target.Type != "flag" && ObservedOrderTarget(rival, RushClaimMode(target)) != target) continue;
                double eta = target.Type == "flag"
                    ? ObservedApproachArrival(rival, target, out _, capture: true)
                    : RushClaimTime(rival, target, InitialRushEnd - world.Time, useCurrentPath: false);
                SetRushDeadline(target, rival, eta);
            }
        }

        void SetRushDeadline(ZObject target, ZObject rival, double eta)
        {
            if (eta >= RushDeadline(target)) return;
            rushDeadlines[target.Id] = eta;
            rushFirstRival[target.Id] = rival;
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
            bool active = useCurrentPath && SalvageOrder(unit, target, RushClaimMode(target)) &&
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
                double rockEta = RushRockShortcut(unit, x, y, endX, endY, speed);
                var path = world.Path.PreviewDetour(unit.LocX + 8, unit.LocY + 8, endX, endY, unit.IsRobot);
                if (path == null || path.Count == 0) return rockEta;
                foreach (var point in path)
                {
                    if (AddLeg(point.X, point.Y)) return Math.Min(eta, rockEta);
                    if (eta >= before) return rockEta;
                }
                return AddLeg(endX, endY) ? Math.Min(eta, rockEta) : rockEta;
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

        double RushRockShortcut(ZObject unit, int x, int y, int endX, int endY, double speed)
        {
            if (!unit.IsRobot || !unit.HasExplosives() ||
                !world.Path.DirectPathPossible(x, y, endX, endY, true, true)) return double.PositiveInfinity;
            double blast = 0;
            foreach (var obstacle in world.Objects)
            {
                if (!obstacle.IsDestroyableImpass || !Alive(obstacle) || !unit.CanAttackObject(obstacle) ||
                    !double.IsFinite(RushIntersection(x, y, endX, endY, obstacle.LocX - 8, obstacle.LocY - 8,
                        obstacle.LocX + obstacle.WidthPix + 8, obstacle.LocY + obstacle.HeightPix + 8))) continue;
                blast += Math.Max(unit.AiWeaponWait, .25) + obstacle.Health / Math.Max(1, ZAiCombat.Firepower(unit));
            }
            return blast > 0 ? RushLegTime(x, y, endX, endY, speed) + blast : double.PositiveInfinity;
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

using System;
using System.Collections.Generic;

namespace OpenZ.Sim
{
    internal sealed partial class ZAi2026
    {
        const double InitialRushEnd = 60;
        const double RushMargin = .25;
        bool InitialRush => level == ZBotDifficulty.Zod && world.UseAi2026InitialRush && world.Time < InitialRushEnd;

        bool IsEnemyDedicatedOpeningFlag(ZObject target) => InitialRush && target.Type == "flag" && !world.AreAllied(team, target.Owner) &&
            rushTerritories.TryGetValue(target.Id, out var territory) && territory == RushTerritory.Hostile;

        internal const double RushContestWindow = 20;
        enum RushTerritory { Dedicated, Disputed, Hostile }
        readonly Dictionary<int, RushTerritory> rushTerritories = new();
        readonly Dictionary<int, double> rushDeadlines = new();
        readonly Dictionary<int, ZObject> rushFirstRival = new();
        readonly List<ZObject> rushObjectives = new(), rushRivals = new();
        readonly List<ZObject> availableRunners = new();
        readonly List<(ZObject Unit, ZObject Target, WpMode Mode, int Priority, double Eta, double Score)> rushChoices = new();
        readonly HashSet<int> rushReserved = new();
        readonly List<(int X, int Y, int EndX, int EndY, double Start, double Duration)> rushRoute = new();
        bool rushOpeningMeasured;
        double nextRushInterception;

        static bool RushObjective(ZObject target) => Alive(target) && target.Owner == Team.Neutral &&
            (target.Type == "flag" ||
                target.CanBeEntered() && !target.IsTowerGun && target.Type != "crane");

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

        readonly List<(ZObject Unit, double Earliest, bool Friendly)> openingRacers = new();

        // Classify the race, not every runner. Once even uninterrupted road travel
        // leaves all remaining runners outside the contest window, the result is final.
        RushTerritory OpeningTerritory(ZObject target)
        {
            openingRacers.Clear();
            AddRacers(allies, true);
            AddRacers(rushRivals, false);
            openingRacers.Sort((a, b) => a.Earliest != b.Earliest ?
                a.Earliest.CompareTo(b.Earliest) : a.Unit.Id.CompareTo(b.Unit.Id));
            double friendly = double.PositiveInfinity, hostile = double.PositiveInfinity;
            foreach (var (unit, earliest, ours) in openingRacers)
            {
                if (earliest - Math.Min(friendly, hostile) > RushContestWindow) break;
                double best = ours ? friendly : hostile;
                if (earliest >= best) continue;
                double arrival = RushClaimTime(unit, target, best, useCurrentPath: false, opening: true);
                if (ours) friendly = Math.Min(friendly, arrival);
                else hostile = Math.Min(hostile, arrival);
            }
            return hostile - friendly > RushContestWindow ? RushTerritory.Dedicated :
                friendly - hostile > RushContestWindow ? RushTerritory.Hostile : RushTerritory.Disputed;

            void AddRacers(List<ZObject> candidates, bool ours)
            {
                foreach (var unit in candidates)
                {
                    if (unit.IsMinion || ours && (!unit.CanMove || !Commandable(unit)) ||
                        !CanRushClaim(unit, target)) continue;
                    openingRacers.Add((unit, EarliestClaim(unit, target, OpeningSpeed(unit)), ours));
                }
            }
        }

        double OpeningSpeed(ZObject unit) => Math.Max(1, unit.UncoordinatedAiTravelSpeed /
            TravelTerrain(unit, unit.CenterX, unit.CenterY));

        static double EarliestClaim(ZObject unit, ZObject target, double speed)
        {
            double radius = Math.Max(target.WidthPix + unit.WidthPix, target.HeightPix + unit.HeightPix);
            return Math.Max(0, ZAiGeometry.Distance(unit, target) - radius) / (speed * ZConst.ROAD_SPEED);
        }

        void PlanRushPriorities()
        {
            rushObjectives.Clear();
            rushRivals.Clear();
            rushDeadlines.Clear();
            rushFirstRival.Clear();
            foreach (var target in world.ServerActors())
                if (RushObjective(target)) rushObjectives.Add(target);
            foreach (var rival in world.UnitObjects)
                if (Alive(rival) && rival.Owner != Team.Neutral && !world.AreAllied(team, rival.Owner) &&
                    (Commandable(rival) || rival.IsMinion && rival.CanMove) && enemies.Contains(rival))
                    rushRivals.Add(rival);

            if (!rushOpeningMeasured)
            {
                foreach (var target in rushObjectives)
                    rushTerritories[target.Id] = OpeningTerritory(target);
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
            PlanOpeningRushRoutes();
            PlanDecisiveRushInterception();
            ReviewOpeningReinforcements();
            // Keep viable claims across cycles and release a runner whose current race is lost.
            foreach (var unit in units)
            {
                if (unit.Waypoints.Count == 0 || !RushActor(unit)) continue;
                var order = unit.Waypoints[0];
                var target = world.Get(order.refId);
                // The flag changes hands on contact, before the move to its centre completes.
                // Let the engine advance to the next valid stop instead of replacing the whole queue.
                if (order.mode == WpMode.Move && target?.Type == "flag" && world.AreAllied(team, target.Owner) &&
                    target.IntersectsObject(unit) && !unit.PathHeld && unit.Waypoints.Count > 1 &&
                    PreserveNextOpeningClaim(unit))
                {
                    orders.Reserve(unit.Id);
                    continue;
                }
                if (target == null || !RushObjective(target)) continue;
                if (order.mode == WpMode.Attack)
                {
                    if (!target.CanBeEntered()) continue;
                    double deadline = RushDeadline(target);
                    if (double.IsFinite(deadline) &&
                        !CanFinishRushClaim(unit, target, RushClaimTime(unit, target, deadline - RushMargin)) &&
                        CanDenySalvage(unit, target, deadline, RushEquipmentValue(target),
                        out _, out _))
                    {
                        rushReserved.Add(target.Id);
                        orders.Reserve(unit.Id);
                    }
                    else orders.Stop(unit, target);
                    continue;
                }
                if (order.mode != RushClaimMode(target)) continue;
                double eta = RushClaimTime(unit, target, world.UseAi2026Hovercraft && unit.HoverCrewed &&
                    openingCrossings.Contains((unit.Id, target.Id)) ? double.PositiveInfinity : InitialRushEnd - world.Time);
                if (!rushReserved.Contains(target.Id) && (CanFinishRushClaim(unit, target, eta) ||
                    armorRouteFlags.TryGetValue(unit, out var savedFlag) && savedFlag == target &&
                    CanKeepArmorRouteFlag(unit, target, eta)))
                {
                    rushReserved.Add(target.Id);
                    orders.Reserve(unit.Id);
                }
                else orders.Stop(unit, target);
            }

            ObservePendingRushStops();
            rushChoices.Clear();
            // Reservations stay fixed until the sorted choices are issued. Keep unit order for ties.
            availableRunners.Clear();
            foreach (var unit in units)
                if (RushAvailable(unit)) availableRunners.Add(unit);
            foreach (var target in rushObjectives)
            {
                if (rushReserved.Contains(target.Id) || pendingRouteStops.Contains(target.Id) || assigned.ContainsKey(target.Id)) continue;
                bool flag = target.Type == "flag";
                int priority = OpeningClaimPriority(target);
                if (priority < 0) continue;
                bool homeSide = priority == 3;
                double value = flag ? FlagImportance(target) / 6 : RushEquipmentValue(target);
                double deadline = RushDeadline(target);
                double limit = Math.Min(InitialRushEnd - world.Time, deadline - RushMargin);
                // Denial can also use actors that cannot claim the target themselves.
                bool considerDenial = !homeSide && double.IsFinite(deadline) && target.CanBeEntered();
                foreach (var unit in considerDenial ? units : availableRunners)
                {
                    // An unassigned formation move must not make a robot eligible to destroy equipment
                    // it can still board safely ahead of the observed opponent.
                    if (!considerDenial || RushAvailable(unit) || RushActor(unit) &&
                        unit.PathMode == WpMode.Move && unit.Waypoints[0].refId < 0 && unit.AttackObject == null)
                    {
                        // Preserve the opening race and home claims. Rotate only speculative
                        // distant flags once every unit had an initial full comparison.
                        if (flag && !homeSide && !ReviewFlagCandidate(unit, target)) continue;
                        double eta = RushClaimTime(unit, target, limit);
                        if (CanFinishRushClaim(unit, target, eta))
                            rushChoices.Add((unit, target, RushClaimMode(target), priority, eta,
                                ScoreRushClaim(unit, target, value, eta, homeSide)));
                    }
                    if (considerDenial && RushActor(unit) &&
                        !HasMissionOtherThanCombat(unit) &&
                        CanDenySalvage(unit, target, limit, value, out double finish, out bool trade))
                        rushChoices.Add((unit, target, WpMode.Attack, priority, finish,
                            ScoreRushClaim(unit, target, value, finish, homeSide) * (trade ? .35 : .65)));
                }
            }
            rushChoices.Sort((a, b) =>
            {
                int order = b.Priority.CompareTo(a.Priority);
                if (order == 0) order = TerritorySteps(a.Unit, a.Target).CompareTo(TerritorySteps(b.Unit, b.Target));
                if (order == 0) order = b.Score.CompareTo(a.Score);
                if (order == 0) order = a.Eta.CompareTo(b.Eta);
                if (order == 0) order = a.Target.Id.CompareTo(b.Target.Id);
                return order != 0 ? order : a.Unit.Id.CompareTo(b.Unit.Id);
            });
            foreach (var choice in rushChoices)
            {
                if (orders.IsReserved(choice.Unit.Id) || rushReserved.Contains(choice.Target.Id)) continue;
                if (choice.Mode == WpMode.Attack && rushChoices.Exists(other => other.Target == choice.Target &&
                    other.Mode == WpMode.Enter && !orders.IsReserved(other.Unit.Id))) continue;
                if (choice.Target.Type == "apc" && choice.Mode == WpMode.Enter && rushChoices.Exists(other =>
                    other.Target == choice.Target && other.Mode == WpMode.Enter && !orders.IsReserved(other.Unit.Id) &&
                    ApcCrewRank(other.Unit) > ApcCrewRank(choice.Unit))) continue;
                if (choice.Mode == WpMode.Enter && !UsefulBoarding(choice.Unit, choice.Target))
                {
                    // Preserve captures on the way without spending the squad on a vehicle that cannot leave.
                    var path = ObjectiveRoute(choice.Unit, choice.Target.CenterX, choice.Target.CenterY, boarding: true);
                    foreach (var flag in rushObjectives)
                    {
                        if (flag.Type != "flag" || rushReserved.Contains(flag.Id) || pendingRouteStops.Contains(flag.Id) ||
                            assigned.ContainsKey(flag.Id) || OpeningClaimPriority(flag) < 0 ||
                            !CrossesCaptureArea(choice.Unit, path, flag) && world.ZoneOf(choice.Target)?.Flag != flag) continue;
                        double eta = RushClaimTime(choice.Unit, flag, choice.Eta);
                        if (!double.IsFinite(eta) || eta >= choice.Eta) continue;
                        if (!CanFinishRushClaim(choice.Unit, flag, eta) && !CanKeepArmorRouteFlag(choice.Unit, flag, eta)) continue;
                        var capture = new ZWaypoint { mode = WpMode.Move, refId = flag.Id, x = flag.CenterX, y = flag.CenterY };
                        if (!orders.Send(choice.Unit, capture, urgent: true, reason: "Take the flag before isolated armor")) continue;
                        armorRouteFlags[choice.Unit] = flag;
                        rushReserved.Add(flag.Id);
                        break;
                    }
                    continue;
                }
                var order = new ZWaypoint
                {
                    mode = choice.Mode, refId = choice.Target.Id, x = choice.Target.CenterX, y = choice.Target.CenterY,
                    attackTo = choice.Mode == WpMode.Attack
                };
                string reason = choice.Priority == 3 ? "Secure nearby neutral objective in the initial rush" :
                    choice.Mode == WpMode.Attack ? "Deny neutral equipment before hostile boarding" :
                    "Take a neutral objective before the opponent";
                bool equipmentRush = double.IsFinite(RushDeadline(choice.Target)) &&
                    (choice.Mode == WpMode.Enter && choice.Target.Kind is ZKind.Vehicle or ZKind.Cannon ||
                    choice.Mode == WpMode.Attack && HighValueRushEquipment(choice.Target));
                if (orders.Send(choice.Unit, order, urgent: true, reason: reason, suicide: equipmentRush))
                    rushReserved.Add(choice.Target.Id);
            }
            PlanDisputedRushFight();
            PlanRushBridgeAccess();
        }

        readonly Dictionary<ZObject, ZObject> armorRouteFlags = new();

        bool CanKeepArmorRouteFlag(ZObject unit, ZObject flag, double eta) =>
            double.IsFinite(eta) && flag.Owner == Team.Neutral && double.IsPositiveInfinity(RushDeadline(flag)) &&
            TerritorySteps(unit, flag) <= 1 && world.CanCaptureFlag(team, flag) &&
            !InWithdrawalArea(unit, flag.CenterX, flag.CenterY) && CanTakeFlagAndExit(unit, flag, eta, out _);

        static bool CrossesCaptureArea(ZObject unit, List<(int X, int Y, double Time)> path, ZObject flag)
        {
            if (path == null) return false;
            for (int i = 1; i < path.Count; i++)
            {
                var a = path[i - 1];
                var b = path[i];
                double start = 0, end = 1;
                if (Clip(a.X - flag.CenterX, b.X - a.X, (unit.WidthPix + flag.WidthPix) * .5) &&
                    Clip(a.Y - flag.CenterY, b.Y - a.Y, (unit.HeightPix + flag.HeightPix) * .5)) return true;

                bool Clip(int offset, int delta, double extent)
                {
                    if (delta == 0) return Math.Abs(offset) < extent;
                    double near = (-extent - offset) / delta, far = (extent - offset) / delta;
                    start = Math.Max(start, Math.Min(near, far));
                    end = Math.Min(end, Math.Max(near, far));
                    return start < end;
                }
            }
            return false;
        }

        double nextOpeningSupport;
        readonly Dictionary<int, ZObject> openingSupport = new();

        // Keep the rear capture queued, but cover a nearby outnumbered squad first.
        void ReviewOpeningReinforcements()
        {
            if (!world.UseAi2026TacticalGroups || sight.HasLimitedInformation ||
                world.Time < nextOpeningSupport || world.Time > InitialRushEnd - RushContestWindow) return;
            nextOpeningSupport = world.Time + 1;
            foreach (var target in rushObjectives)
            {
                if (target.Type != "flag" || !double.IsFinite(RushDeadline(target))) continue;
                // A detour can become a combat order on contact. Do not send a
                // second rear squad just because the first changed waypoints.
                if (openingSupport.TryGetValue(target.Id, out var sent) && Alive(sent) && sent.Owner == team)
                    continue;
                double by = Math.Min(InitialRushEnd - world.Time, RushDeadline(target) + RushContestWindow / 2);
                int attackers = 0;
                double pressure = 0;
                foreach (var rival in rushRivals)
                {
                    if (rival.IsMinion || !rival.CanAttack() || rival.Stunned || rival.Waypoints.Count == 0) continue;
                    var move = rival.Waypoints[0];
                    if (move.mode is not (WpMode.Move or WpMode.ForceMove) ||
                        ZAiGeometry.DistanceSquared(target, move.x, move.y) > 64L * 64 ||
                        EarliestClaim(rival, target, RushSpeed(rival)) > by) continue;
                    attackers++;
                    pressure += EnemyCombatValue(rival);
                }
                if (attackers < 2) continue;

                // Stage on our side of the front, near the squad already going there.
                ZObject post = null;
                double support = 0;
                foreach (var ally in units)
                {
                    if (!ally.CanAttack() || ally.IsMinion || ally.Stunned || ally.Waypoints.Count == 0) continue;
                    var move = ally.Waypoints[0];
                    if (move.mode is not (WpMode.Move or WpMode.Enter) ||
                        ZAiGeometry.DistanceSquared(target, move.x, move.y) > 360L * 360 ||
                        ZAiGeometry.DistanceSquared(ally, move.x, move.y) >
                            Math.Pow(by * RushSpeed(ally) * ZConst.ROAD_SPEED, 2)) continue;
                    support += EnemyCombatValue(ally);
                    if (world.Get(move.refId) is ZObject stop && stop != target &&
                        stop.Owner == Team.Neutral && (stop.Type == "flag" || stop.Kind == ZKind.Cannon) &&
                        (post == null || ZAiGeometry.Distance(stop, target) < ZAiGeometry.Distance(post, target)))
                        post = stop;
                }
                if (post == null || support >= pressure) continue;
                // Leave the boarding lane open and screen the crew from the incoming squads.
                double gap = ZAiGeometry.Distance(post, target);
                if (gap <= 0) continue;
                int screenX = 0, screenY = 0;
                ZObject helper = null;
                double best = 0;
                foreach (var unit in units)
                {
                    if (!unit.IsRobot || !unit.CanAttack() || unit.Waypoints.Count != 1 ||
                        support + EnemyCombatValue(unit) < pressure ||
                        !RushAvailable(unit) || formationOf.ContainsKey(unit)) continue;
                    var flag = world.Get(unit.Waypoints[0].refId);
                    if (flag == null || flag.Owner != Team.Neutral || double.IsFinite(RushDeadline(flag)) ||
                        !rushTerritories.TryGetValue(flag.Id, out var zone) || zone != RushTerritory.Dedicated ||
                        ZAiGeometry.Distance(flag, target) < 480 || ZAiGeometry.Distance(unit, flag) < 240) continue;
                    // Approach firing range without leaving mutual support of the forward crew.
                    double offset = Math.Max(post.WidthPix + 16, gap - unit.AttackRadius + 16);
                    double fraction = Math.Min(.5, Math.Min(FormationRadius, offset) / gap);
                    int x = post.CenterX + (int)Math.Round((target.CenterX - post.CenterX) * fraction);
                    int y = post.CenterY + (int)Math.Round((target.CenterY - post.CenterY) * fraction);
                    double eta = SalvageTravel(unit, x, y, before: by);
                    if (eta > by || ThreatAlongMove(unit, x, y, considerLethalRisk: true) != null)
                        continue;
                    double returnTrip = Math.Sqrt(ZAiGeometry.DistanceSquared(flag, x, y)) /
                        (RushSpeed(unit) * ZConst.ROAD_SPEED);
                    if (RushClaimTime(unit, flag, by) + returnTrip <= by) continue;
                    double score = EnemyCombatValue(unit) / (eta + 1);
                    if (score > best) { best = score; helper = unit; screenX = x; screenY = y; }
                }
                if (helper != null && orders.SendDetour(helper, ZWaypoint.Move(screenX, screenY),
                    true, "Reinforce the front before hostile squads converge"))
                {
                    openingSupport[target.Id] = helper;
                    return;
                }
            }
        }

        void PlanDecisiveRushInterception()
        {
            if (world.Time < nextRushInterception) return;
            nextRushInterception = world.Time + 1;
            TryDecisiveVehicleInterception(rushRivals);
        }

        bool TryDecisiveVehicleInterception(List<ZObject> rivals, ZObject requiredShooter = null)
        {
            if (!world.UseAi2026TacticalGroups || EmergencyAtHome ||
                level != ZBotDifficulty.Zod && synchronizedAttacks.Count >= tuning.FrontCapacity) return false;
            attackTargets.Clear();
            foreach (var target in rivals)
            {
                if (!target.IsMobile || target.IsMinion || target.Stunned || !target.CanAttack() ||
                    !IsDecisiveRushForce(target) || synchronizedAttacks.Exists(attack => attack.Target == target) ||
                    tacticalGroups.Exists(group => group.Target == target)) continue;
                if (!confirmedApproaches.ContainsKey(target) &&
                    (sight.HasLimitedInformation || !target.IsMoving)) continue;
                attackTargets.Add((target, EnemyCombatValue(target)));
            }
            attackTargets.Sort((a, b) => b.Value != a.Value ? b.Value.CompareTo(a.Value) : a.Unit.Id.CompareTo(b.Unit.Id));
            int previews = level == ZBotDifficulty.Zod ? int.MaxValue : 4;
            for (int i = 0; i < (level == ZBotDifficulty.Zod ? attackTargets.Count : Math.Min(3, attackTargets.Count)) && previews > 0; i++)
                if (TrySynchronizedAttack(attackTargets[i].Unit, ref previews, openingInterception: InitialRush,
                    requiredShooter: requiredShooter)) return true;
            return false;
        }

        void PlanDisputedRushFight()
        {
            if (!world.UseAi2026TacticalGroups) return;
            foreach (var flag in rushObjectives)
            {
                if (flag.Type != "flag" || rushReserved.Contains(flag.Id) ||
                    !rushTerritories.TryGetValue(flag.Id, out var territory) || territory != RushTerritory.Disputed) continue;
                if (!rushFirstRival.TryGetValue(flag.Id, out var threat) || IsDecisiveRushForce(threat) ||
                    RushDeadline(flag) > 10 || tacticalGroups.Exists(group => group.Target == threat)) continue;
                foreach (var lead in units)
                {
                    if (!CanJoinOpeningFight(lead, false) || !AvailableGroupShooter(lead, threat) ||
                        ZAiGeometry.DistanceSquared(lead, flag.CenterX, flag.CenterY) > 340L * 340) continue;
                    double first = GroupShot(lead, threat);
                    if (first > 8) continue;
                    foreach (var helper in units)
                    {
                        if (helper.Id <= lead.Id || !CanJoinOpeningFight(helper, false) || !AvailableGroupShooter(helper, threat) ||
                            ZAiGeometry.DistanceSquared(helper, flag.CenterX, flag.CenterY) > 340L * 340) continue;
                        double second = GroupShot(helper, threat);
                        if (second > 8 || !GroupCanFight(lead, first, helper, second, threat)) continue;
                        var group = new TacticalGroup { Target = threat };
                        group.Members.Add(lead);
                        group.Members.Add(helper);
                        if (!ReviewGroupAttack(group)) continue;
                        RegisterTacticalGroup(group);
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

        void PlanRushBridgeAccess()
        {
            if (world.S.Unit("grunt") is not ZUnitSettings grunt) return;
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
                    var runner = ProducedRouteUnit(team, grunt, nearX, nearY);
                    foreach (var target in rushObjectives)
                    {
                        if (target.Type != "flag" || rushReserved.Contains(target.Id) ||
                            !rushTerritories.TryGetValue(target.Id, out var territory) || territory == RushTerritory.Hostile ||
                            !double.IsFinite(RouteTimeFrom(runner, farX, farY, target.CenterX, target.CenterY)) ||
                            double.IsFinite(RouteTimeFrom(runner, nearX, nearY, target.CenterX, target.CenterY))) continue;
                        if (ThreatAlongMove(crane, nearX, nearY) != null) break;
                        using var repaired = world.Path.PreviewRepairedBridge(bridge);
                        double reopened = RouteTimeFrom(runner, nearX, nearY, target.CenterX, target.CenterY);
                        if (world.Time + arrival + reopened >= InitialRushEnd) continue;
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
                Math.Clamp(target.U == null ? 1 : Value(target.U) / 1500, .35, 5)) *
            Math.Sqrt((double)target.Health / Math.Max(1, target.MaxHealth));

        double RushDeadline(ZObject target) => rushDeadlines.TryGetValue(target.Id, out double eta)
            ? eta : double.PositiveInfinity;

        bool CanFinishRushClaim(ZObject unit, ZObject target, double eta)
        {
            // The route assessment can only increase the arrival time.
            if (!double.IsFinite(eta) || eta + RushMargin >= RushDeadline(target)) return false;
            if (TerritorySteps(unit, target) >= 2)
            {
                if (!CanReachTerritory(unit, target, target.CenterX, target.CenterY, out double routed)) return false;
                eta = Math.Max(eta, routed);
            }
            if (!double.IsFinite(eta) || eta + RushMargin >= RushDeadline(target) ||
                RepeatsStoppedApproach(unit, target.Id, target.CenterX, target.CenterY)) return false;
            if (target.Type == "flag")
            {
                if (rushFirstRival.TryGetValue(target.Id, out var rival) &&
                    RushDeadline(target) <= eta + RushContestWindow && rival.CanAttackObject(unit) &&
                    (!unit.CanAttackObject(rival) || Engagement(unit, rival) < 1) &&
                    !HasTimelyCoveringFire(unit, rival, eta + 3)) return false;
                return world.CanCaptureFlag(team, target) && !InWithdrawalArea(unit, target.CenterX, target.CenterY) &&
                    CanCompleteFlagRun(unit, target, eta, routeChecked: true, rushClaim: true);
            }
            return !target.AutoEnterLocked &&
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
                    var route = world.Pathing?.PreviewAiRoute(rival, endX, endY, (x, y));
                    if (route == null) break;
                    foreach (var point in route) AddLeg(point.x, point.y);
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
                double duration = RushLegTime(rival, x, y, endX, endY, speed);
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

        double RushClaimTime(ZObject unit, ZObject target, double before, bool useCurrentPath = true, bool opening = false)
        {
            if (!CanRushClaim(unit, target)) return double.PositiveInfinity;
            int x = unit.CenterX, y = unit.CenterY, endX = target.CenterX, endY = target.CenterY;
            bool flag = target.Type == "flag";
            if (flag ? target.IntersectsObject(unit) : target.UnderCursor(x, y)) return 0;
            // Permanent territory classification must not depend on whose sprint started first.
            double speed = opening ? OpeningSpeed(unit) : RushSpeed(unit);
            if (EarliestClaim(unit, target, speed) >= before)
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
            using var rocks = world.Path.UseKnownRocks(world.FogRockTiles(team));
            var path = EstimateStrategicRoutes ? world.Pathing?.EstimateAiRoute(unit, endX, endY)
                : world.Pathing?.PreviewAiRoute(unit, endX, endY);
            if (path == null) return double.PositiveInfinity;
            foreach (var point in path)
            {
                if (AddLeg(point.x, point.y)) return eta;
                if (eta >= before) break;
            }
            return double.PositiveInfinity;

            bool AddLeg(int px, int py)
            {
                double fraction = flag ? RushFlagIntersection(unit, target, x, y, px, py) :
                    RushIntersection(x, y, px, py, target.LocX, target.LocY,
                        target.LocX + target.WidthPix, target.LocY + target.HeightPix);
                bool reaches = double.IsFinite(fraction);
                eta += reaches
                    ? RushLegTime(unit, x, y, x + (int)((px - x) * fraction), y + (int)((py - y) * fraction), speed)
                    : RushLegTime(unit, x, y, px, py, speed);
                x = px;
                y = py;
                return reaches;
            }
        }

        double NaturalRushSpeed(ZObject unit)
        {
            double tile = TravelTerrain(unit, unit.CenterX, unit.CenterY);
            if (formationOf.ContainsKey(unit) || !unit.IsMoving || unit.RealMoveSpeed <= 0)
                return Math.Max(1, tile > .25 ? unit.UncoordinatedAiTravelSpeed / tile : unit.MoveSpeed);
            return Math.Max(1, unit.RealMoveSpeed / tile);
        }

        double RushSpeed(ZObject unit) => Math.Min(NaturalRushSpeed(unit), Math.Max(1, unit.AiFormationSpeedLimit));

        double TravelTerrain(ZObject unit, int x, int y) => Math.Max(unit.IsHovercraft && world.UseAi2026Hovercraft ? 1 : .25, world.Map.TileWalkSpeed(x, y));

        double RushLegTime(ZObject unit, int x, int y, int endX, int endY, double speed, double cap = double.PositiveInfinity)
        {
            double dx = endX - x, dy = endY - y;
            double distance = Math.Sqrt(dx * dx + dy * dy);
            if (distance == 0) return 0;
            double elapsed = 0, progress = 0;
            int stepX = Math.Sign(dx), stepY = Math.Sign(dy);
            int tileX = (x - (stepX < 0 ? 1 : 0)) >> 4;
            int tileY = (y - (stepY < 0 ? 1 : 0)) >> 4;
            double nextX = stepX == 0 ? double.PositiveInfinity : ((tileX + (stepX > 0 ? 1 : 0)) * 16 - x) / dx;
            double nextY = stepY == 0 ? double.PositiveInfinity : ((tileY + (stepY > 0 ? 1 : 0)) * 16 - y) / dy;
            double intervalX = stepX == 0 ? double.PositiveInfinity : 16 / Math.Abs(dx);
            double intervalY = stepY == 0 ? double.PositiveInfinity : 16 / Math.Abs(dy);
            while (progress < 1)
            {
                double next = Math.Min(1, Math.Min(nextX, nextY));
                double terrain = TravelTerrain(unit, tileX * 16 + 8, tileY * 16 + 8);
                elapsed += distance * (next - progress) / Math.Min(cap, terrain * speed);
                progress = next;
                if (nextX <= next) { tileX += stepX; nextX += intervalX; }
                if (nextY <= next) { tileY += stepY; nextY += intervalY; }
            }
            return elapsed;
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

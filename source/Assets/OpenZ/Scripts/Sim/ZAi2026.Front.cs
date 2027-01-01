using System;
using System.Collections.Generic;

namespace OpenZ.Sim
{
    internal sealed partial class ZAi2026
    {
        const double OpeningClaimEnd = InitialRushEnd;
        readonly Dictionary<ZObject, (ZObject Flag, ZWaypoint Post)> flankFlags = new();

        sealed class FrontAssignment
        {
            internal ZObject Flag, Runner, Cover;
            internal int CoverX, CoverY;
            internal double HoldUntil, RallyUntil, NextReview;
        }

        readonly List<FrontAssignment> activeFronts = new() { new FrontAssignment(), new FrontAssignment() };
        FrontAssignment primaryFront => activeFronts[0];
        FrontAssignment secondaryFront => activeFronts[1];
        bool HasFrontRole(ZObject unit, FrontAssignment except = null)
        {
            foreach (var front in activeFronts)
                if (front != except && (front.Runner == unit || front.Cover == unit)) return true;
            return false;
        }

        bool ClaimedFront(ZObject flag, FrontAssignment except)
        {
            foreach (var front in activeFronts)
                if (front != except && front.Flag == flag) return true;
            return false;
        }
        ZObject frontFlag => primaryFront.Flag;
        ZObject frontRunner => primaryFront.Runner;
        ZObject frontCover => primaryFront.Cover;
        readonly List<(ZObject Unit, double Arrival)> frontRunners = new(3);
        readonly Dictionary<int, (double Pressure, double Earliest, ZObject Lead)> observedFrontPressure = new();

        void PlanFront()
        {
            // A contested axis needs a runner and an escort. Free captures never consume a front slot.
            int capacity = EmergencyAtHome ? 0 : units.Count / 2;
            if (level != ZBotDifficulty.Zod || !AfterOpening) capacity = Math.Min(capacity, tuning.FrontCapacity);
            for (int i = activeFronts.Count - 1; i >= capacity; i--)
            {
                ReleaseFrontOrders(activeFronts[i]);
                if (i >= 2) activeFronts.RemoveAt(i);
            }
            for (int i = 0; i < capacity; i++)
            {
                if (i == activeFronts.Count)
                {
                    if (activeFronts[i - 1].Flag == null) break;
                    activeFronts.Add(new FrontAssignment());
                }
                ReviewFront(activeFronts[i]);
            }
        }

        void ReviewFront(FrontAssignment front)
        {
            if (front.Flag != null && world.AreAllied(team, front.Flag.Owner))
            {
                if (front.HoldUntil == 0 && HasConfirmedDefenseThreat(front.Flag))
                    front.HoldUntil = world.Time + (level == ZBotDifficulty.Alright ? 4 : 7);
                if (world.Time < front.HoldUntil && front.Cover != null && Alive(front.Cover)) return;
                ReleaseSafeFlagCover(front);
                ReleaseFrontOrders(front);
            }
            if (world.Time < front.NextReview) return;
            front.NextReview = world.Time + (level == ZBotDifficulty.Zod && front == primaryFront ?
                tuning.Tactics : level >= ZBotDifficulty.Skilled ? .85 : 1.65);

            ZObject flag = null, runner = null, cover = null;
            int coverX = 0, coverY = 0;
            double best = 0, runnerArrival = 0, supportArrival = 0, enemyArrival = 0;
            int bestTerritory = int.MaxValue;
            foreach (var target in objectives)
            {
                if (target.Type != "flag" || assigned.ContainsKey(target.Id) && front.Flag != target ||
                    ClaimedFront(target, front) || IsEnemyDedicatedOpeningFlag(target) || !world.CanCaptureFlag(team, target) ||
                    world.AreAllied(team, target.Owner)) continue;
                double pressure = FrontPressure(target, out double opponentArrival, out var contact);
                if (pressure <= 0) continue;
                frontRunners.Clear();
                int runnerCount = tuning.RunnerAlternatives;
                foreach (var unit in units)
                {
                    if (!CanAssignFront(unit, target, front) || InWithdrawalArea(unit, target.CenterX, target.CenterY) ||
                        target != front.Flag && !ReviewFlagCandidate(unit, target)) continue;
                    if (!CanReachTerritory(unit, target, target.CenterX, target.CenterY, out double time)) continue;
                    if (time >= CaptureDeadline(unit)) continue;
                    if (level == ZBotDifficulty.Zod)
                    {
                        frontRunners.Add((unit, time));
                        continue;
                    }
                    int slot = 0;
                    int territory = TerritorySteps(unit, target);
                    while (slot < frontRunners.Count)
                    {
                        int current = TerritorySteps(frontRunners[slot].Unit, target);
                        if (current > territory || current == territory && frontRunners[slot].Arrival > time) break;
                        slot++;
                    }
                    if (slot >= runnerCount) continue;
                    frontRunners.Insert(slot, (unit, time));
                    if (frontRunners.Count > runnerCount) frontRunners.RemoveAt(runnerCount);
                }
                if (frontRunners.Count == 0) continue;
                if (level >= ZBotDifficulty.Skilled)
                {
                    var forecast = ReinforcementsAt(target);
                    pressure += forecast.Near * (level == ZBotDifficulty.Zod ? .45 : .25);
                    opponentArrival = Math.Min(opponentArrival, forecast.First);
                }
                if (level == ZBotDifficulty.Zod)
                    frontRunners.Sort((left, right) => left.Arrival != right.Arrival ?
                        left.Arrival.CompareTo(right.Arrival) : left.Unit.Id.CompareTo(right.Unit.Id));
                foreach (var (candidate, arrival) in frontRunners)
                {
                    int territory = TerritorySteps(candidate, target);
                    if (level != ZBotDifficulty.Zod && territory > bestTerritory) continue;
                    double minimumPower = pressure * (opponentArrival < arrival ? 1.12 : .80);
                    var escort = FindFrontCover(front, target, candidate, Math.Min(opponentArrival + 4, arrival + 5),
                        minimumPower, out int x, out int y, out double escortArrival);
                    if (escort == null) continue;
                    double power = ZAiCombat.Power(candidate) + ZAiCombat.Power(escort);
                    if (power < minimumPower) continue;
                    if (level == ZBotDifficulty.Zod)
                    {
                        escortArrival = Math.Max(escortArrival, escort.AiWeaponWait);
                        if (escort.DamageIsMissile && contact != null)
                            escortArrival += Math.Sqrt(ZAiGeometry.DistanceSquared(contact, x, y)) / Math.Max(1, escort.MissileSpeed);
                        if (contact != null && opponentArrival <= arrival + 2 &&
                            !CanTakeJointFight(candidate, escort, contact, target)) continue;
                    }
                    double score = RecoveryValue(target, arrival) / (1 + arrival * .13) *
                        Math.Clamp(power / pressure, .8, 1.45);
                    if (target == front.Flag) score *= 1.22;
                    if ((level == ZBotDifficulty.Zod || territory == bestTerritory) && score <= best) continue;
                    flag = target;
                    runner = candidate;
                    cover = escort;
                    coverX = x;
                    coverY = y;
                    best = score;
                    bestTerritory = territory;
                    runnerArrival = arrival;
                    supportArrival = escortArrival;
                    enemyArrival = opponentArrival;
                }
            }

            if (flag == null)
            {
                if (front.Flag != null)
                {
                    if (!AfterOpening && GoingToFlag(front.Runner, front.Flag) &&
                        !ConfirmedOpeningThreat(front.Runner, front.Flag, out _)) return;
                    ReleaseFrontOrders(front);
                }
                return;
            }
            if (flag != front.Flag)
            {
                if (!AfterOpening && GoingToFlag(front.Runner, front.Flag) &&
                    !ConfirmedOpeningThreat(front.Runner, front.Flag, out _)) return;
                ReleaseFrontOrders(front, runner, cover);
            }
            bool coverInPosition = ZAiGeometry.DistanceSquared(cover, coverX, coverY) <= 24L * 24;
            bool coverReady = coverInPosition && cover.AiWeaponWait <= .10;
            if (level == ZBotDifficulty.Zod && enemyArrival <= runnerArrival + 2 && !coverReady &&
                supportArrival + SupportSafetyMargin(supportArrival) > runnerArrival)
            {
                if (!coverInPosition && !MaintainsDefense(cover, ZWaypoint.Move(coverX, coverY)) &&
                    !IssueFrontCover(cover, flag, coverX, coverY, "Stage support before contesting flag")) return;
                if (GoingToFlag(runner, flag) && !orders.Stop(runner, flag)) return;
                orders.Reserve(runner.Id);
                orders.Reserve(cover.Id);
                SetFront(front, flag, runner, cover, coverX, coverY);
                return;
            }
            if (AfterOpening && level == ZBotDifficulty.Skilled && runner.Waypoints.Count == 0 &&
                enemyArrival <= runnerArrival + 2 && supportArrival > runnerArrival + 2.5)
            {
                if (front.RallyUntil == 0) front.RallyUntil = world.Time + 2.5;
                if (world.Time < front.RallyUntil)
                {
                    if (ZAiGeometry.DistanceSquared(cover, coverX, coverY) > 24L * 24)
                        IssueFrontCover(cover, flag, coverX, coverY, "Stage support before contesting flag");
                    SetFront(front, flag, runner, cover, coverX, coverY);
                    return;
                }
            }
            bool running = GoingToFlag(runner, flag) ||
                Issue(runner, flag, WpMode.Move, urgent: level == ZBotDifficulty.Zod && !AfterOpening,
                    reason: "Contested flag capture");
            if (!running) return;
            if (front.Runner != runner || front.Cover != cover) ReleaseFrontOrders(front, runner, cover);
            if (ZAiGeometry.DistanceSquared(cover, coverX, coverY) > 24L * 24)
                IssueFrontCover(cover, flag, coverX, coverY, "Cover contested flag");
            SetFront(front, flag, runner, cover, coverX, coverY);
        }

        static void SetFront(FrontAssignment front, ZObject flag, ZObject runner, ZObject cover, int x, int y)
        {
            front.Flag = flag;
            front.Runner = runner;
            front.Cover = cover;
            front.CoverX = x;
            front.CoverY = y;
        }

        bool CanTakeJointFight(ZObject runner, ZObject cover, ZObject enemy, ZObject objective)
        {
            double incoming = enemy.CanAttackObject(runner) ? ExpectedCombatFirepower(enemy, runner) : 0;
            double coveringFire = 0, cleanup = 0;
            foreach (var guard in enemies)
            {
                if (guard == enemy || guard.Stunned || !guard.CanAttackObject(runner) ||
                    !Alive(guard) || !guard.IsUnit) continue;
                int reach = guard.RangeTo(runner) + (guard.IsMobile ? 32 : 0);
                if (ZAiGeometry.DistanceSquared(guard, objective.CenterX, objective.CenterY) > (long)reach * reach ||
                    world.EngageBarrierBetween(guard.CenterX, guard.CenterY, objective.CenterX, objective.CenterY)) continue;
                coveringFire += ExpectedCombatFirepower(guard, runner);
                cleanup += guard.Health / Math.Max(1, JointFirepower(runner, cover, guard));
            }
            if (coveringFire <= 0 && (cover.IsElectroWeapon || runner.IsElectroWeapon) && enemy.CanBeStunned())
                return true;
            double first = enemy.Health / Math.Max(1, JointFirepower(runner, cover, enemy));
            double initialDamage = (incoming + coveringFire) * (first * SupportDamageMargin + SupportSafetyMargin(first));
            if (initialDamage >= runner.Health) return false;
            return initialDamage + coveringFire * cleanup * SupportDamageMargin < runner.Health + cover.Health * .75;
        }

        double JointFirepower(ZObject first, ZObject second, ZObject target) =>
            (first.CanAttackObject(target) ? ExpectedCombatFirepower(first, target) : 0) +
            (second.CanAttackObject(target) ? ExpectedCombatFirepower(second, target) : 0);

        ZObject FindFrontCover(FrontAssignment front, ZObject flag, ZObject runner, double deadline, double minimumPower,
            out int x, out int y, out double arrival)
        {
            ZObject best = null;
            x = y = 0;
            arrival = 0;
            double bestScore = 0;
            double runnerPower = ZAiCombat.Power(runner);
            foreach (var unit in units)
            {
                if (unit == runner || !unit.CanAttack() || !CanAssignFront(unit, flag, front) ||
                    InWithdrawalArea(unit, flag.CenterX, flag.CenterY)) continue;
                double power = ZAiCombat.Power(unit);
                if (level == ZBotDifficulty.Zod && runnerPower + power < minimumPower) continue;
                double distance = Math.Max(1, ZAiGeometry.Distance(unit, flag));
                double back = Math.Min(64, unit.AttackRadius * .4);
                int px = flag.CenterX + (int)((unit.CenterX - flag.CenterX) * back / distance);
                int py = flag.CenterY + (int)((unit.CenterY - flag.CenterY) * back / distance);
                double time = SalvageTravel(unit, px, py, before: deadline + ZConst.TICK);
                if (time > deadline) continue;
                double score = power / (1 + time * .12);
                if (score <= bestScore) continue;
                best = unit;
                bestScore = score;
                x = px;
                y = py;
                arrival = time;
            }
            return best;
        }

        void RedirectOpening()
        {
            foreach (var unit in units)
            {
                if (EmergencyAtHome || unit.AttackObject != null || unit.Stunned || unit.BehaviorDodging ||
                    !unit.CanOverwriteWP() || orders.IsReserved(unit.Id) || unit == fortReserve ||
                    HasFrontRole(unit) || ScreenCovers(unit) ||
                    unit.Waypoints.Count == 0) continue;
                var order = unit.Waypoints[0];
                var abandoned = order.mode == WpMode.Move ? world.Get(order.refId) : null;
                if (abandoned == null || abandoned.Type != "flag" || !objectives.Contains(abandoned) ||
                    world.AreAllied(team, abandoned.Owner)) continue;
                if (!ConfirmedOpeningThreat(unit, abandoned, out double pressure)) continue;
                ZObject alternate = null;
                double best = 0;
                foreach (var flag in objectives)
                {
                    if (flag == abandoned || flag.Type != "flag" || world.AreAllied(team, flag.Owner) ||
                        assigned.ContainsKey(flag.Id) || !world.CanCaptureFlag(team, flag) ||
                        ZAiGeometry.DistanceSquared(unit, flag.CenterX, flag.CenterY) > 400L * 400) continue;
                    double danger = FrontPressure(flag, out _);
                    if (danger > pressure * .45 || !CanApproachFlag(unit, flag)) continue;
                    double travel = SalvageTravel(unit, flag.CenterX, flag.CenterY);
                    if (travel > 16) continue;
                    double value = RecoveryValue(flag, travel) / (1 + travel * .17);
                    if (value <= best) continue;
                    alternate = flag;
                    best = value;
                }
                if (alternate != null && Issue(unit, alternate, WpMode.Move, urgent: true,
                    reason: "Redirect opening from observed enemy advance")) return;
            }
        }

        bool ConfirmedOpeningThreat(ZObject unit, ZObject flag, out double pressure)
        {
            double arrival = SalvageTravel(unit, flag.CenterX, flag.CenterY);
            pressure = 0;
            foreach (var enemy in enemies)
            {
                if (!enemy.IsUnit || !enemy.CanAttackObject(unit)) continue;
                double gap = ZAiGeometry.Distance(enemy, flag);
                double reach = enemy.RangeTo(unit);
                if (gap > reach)
                {
                    if (!enemy.IsMobile || gap > 420 || !contacts.TryGetValue(enemy.Id, out var observed)) continue;
                    double closing = ((flag.CenterX - observed.X) * observed.Vx + (flag.CenterY - observed.Y) * observed.Vy) /
                        Math.Max(1, gap);
                    if (closing < Math.Max(2, enemy.AiTravelSpeed * .55) ||
                        (gap - reach) / closing > Math.Min(8, arrival + 1)) continue;
                }
                double power = ZAiCombat.Power(enemy);
                if (enemy.Damage >= unit.Health * .95 && enemy.Health > unit.Damage * 2)
                    power *= 1.35;
                pressure += power;
            }
            double support = ZAiCombat.Power(unit);
            foreach (var ally in allies)
                if (ally != unit && ally.CanAttack() && !ally.Stunned &&
                    ZAiGeometry.DistanceSquared(ally, flag.CenterX, flag.CenterY) <=
                        (long)(ally.AttackRadius + 32) * (ally.AttackRadius + 32))
                    support += ZAiCombat.Power(ally) * .8;
            return pressure > support * 1.5;
        }

        ZObject GrenadeRunThreat(ZObject unit, ZObject box)
        {
            if (ZAiGeometry.Distance(unit, box) <= unit.WidthPix) return null;
            var route = ObjectiveExposureRoute(unit, box.CenterX, box.CenterY, boarding: true);
            if (route == null) return null;
            double travel = route[route.Count - 1].Time;
            var threat = ThreatAlongMove(unit, box.CenterX, box.CenterY, includeFixed: false, considerLethalRisk: true);
            if (threat == null || !IsTankThreat(threat)) return null;
            if (threat.AttackObject is ZObject engaged && engaged != unit &&
                ZAiGeometry.DistanceSquared(engaged, unit.CenterX, unit.CenterY) >
                    (long)(threat.DamageRadius + 24) * (threat.DamageRadius + 24)) return null;
            double horizon = Math.Min(2, travel + .5);
            int segment = 0;
            var (x, y) = SampleObjectiveRoute(route, horizon, ref segment);
            if (!threat.WithinAttackRadius(unit) && IsClosingOn(unit, threat) &&
                ZAiGeometry.Distance(threat, unit) - threat.RangeTo(unit) <= threat.AiTravelSpeed * horizon &&
                threat.AiWeaponWait <= horizon && threat.Damage >= unit.Health * .9) return threat;
            return EvaluateRouteDamage(unit, x, y, horizon, false, out _, out _, onlyThreat: threat) >=
                unit.Health * .9 ? threat : null;
        }

        // Consider supplies only after the actual objective has been assigned. A failed
        // stop must not turn into a search for another crate on the same mission leg.
        readonly HashSet<(int Unit, int Goal)> attemptedGrenadeStops = new();
        readonly HashSet<int> claimedGrenades = new();
        double nextGrenadeReview;

        void PlanGrenadeStops()
        {
            if (world.Time < nextGrenadeReview) return;
            nextGrenadeReview = world.Time + .65;
            if (attemptedGrenadeStops.Count > 0) attemptedGrenadeStops.RemoveWhere(EndedGrenadeLeg);
            if (observedCrates.Count == 0 || EmergencyAtHome) return;
            claimedGrenades.Clear();
            foreach (var unit in units)
                foreach (var wp in unit.Waypoints)
                    if (wp.mode == WpMode.PickupGrenades) claimedGrenades.Add(wp.refId);

            foreach (var unit in units)
            {
                bool guard = unit == fortReserve && standingFortReserve && fortApproaches.Count == 0;
                if (!unit.CanPickupGrenades() || unit.IsMinion || unit.Waypoints.Count == 0 ||
                    unit.Stunned || unit.BehaviorDodging || unit.AttackObject != null ||
                    IsFortGuard(unit) && !guard || unit == sortieCrew || IsFrontCover(unit) || HasCommittedFormation(unit) ||
                    WithdrawalInProgress(unit) || !unit.CanOverwriteWP()) continue;
                var leg = unit.Waypoints[0];
                if (leg.mode == WpMode.Attack && world.Get(leg.refId) is ZObject opponent &&
                    opponent.CanAttackObject(unit) && (opponent.WithinAttackRadius(unit) ||
                    unit.Minions.Exists(m => Alive(m) && opponent.WithinAttackRadius(m)))) continue;
                if (guard && (leg.mode != WpMode.Move || leg.x != fortReserveOrder.x || leg.y != fortReserveOrder.y)) continue;
                if (leg.refId < 0 && !guard || !leg.playerGiven || leg.mode is not (WpMode.Move or WpMode.Enter or WpMode.Attack) ||
                    !world.ValidateAiWaypoint(unit, ref leg) ||
                    (guard ? home : world.Get(leg.refId)) is not ZObject goal || !Alive(goal) ||
                    !guard && leg.mode == WpMode.Move && (goal.Type != "flag" || world.AreAllied(team, goal.Owner)) ||
                    leg.mode == WpMode.Attack && unit.WithinAttackRadius(goal) ||
                    attemptedGrenadeStops.Contains((unit.Id, goal.Id))) continue;

                ZObject best = null;
                double bestDelay = guard && !sight.HasLimitedInformation ? 10 : 2, direct = -1;
                foreach (var box in observedCrates)
                {
                    if (claimedGrenades.Contains(box.Id) ||
                        guard && ZAiGeometry.DistanceSquared(box, leg.x, leg.y) > 96L * 96 ||
                        ZAiGeometry.DistanceSquared(unit, box.CenterX, box.CenterY) > 160L * 160 ||
                        unit.PathUnreachable(box)) continue;
                    if (direct < 0) direct = SalvageTravel(unit, leg.x, leg.y, boarding: true);
                    if (!double.IsFinite(direct)) break;
                    double pickup = SalvageTravel(unit, box.CenterX, box.CenterY, boarding: true, before: direct + bestDelay);
                    if (!double.IsFinite(pickup) || leg.mode == WpMode.Attack && goal.Kind == ZKind.Vehicle && goal.CanAttackObject(unit) &&
                        TimeToThreatenPosition(goal, unit, box.CenterX, box.CenterY, pickup + .5) <= pickup + .5) continue;
                    double arrival = pickup + RouteTimeFrom(unit, box.CenterX, box.CenterY, leg.x, leg.y, boarding: true);
                    double delay = arrival - direct;
                    if (!double.IsFinite(arrival) || delay > bestDelay ||
                        InitialRush && leg.mode == WpMode.Enter && goal.Kind == ZKind.Vehicle && goal.Type != "jeep" && delay > 0 &&
                        unit.Waypoints.Exists(w => world.Get(w.refId)?.Type == "flag") ||
                        guard && ContactBeforeGuardReturns(arrival) ||
                        InitialRush && !KeepsRushDeadlines(unit, goal, arrival) ||
                        ExposedCrateOnLeg(unit, box.CenterX, box.CenterY, pickup + 3) != null ||
                        RouteDamage(unit, box.CenterX, box.CenterY, pickup + .5) >= unit.Health * .3) continue;
                    bestDelay = delay;
                    best = box;
                }
                if (best == null) continue;
                var stop = new ZWaypoint { mode = WpMode.PickupGrenades, refId = best.Id, x = best.CenterX, y = best.CenterY };
                if (!orders.SendDetour(unit, stop, true, "Collect grenades en route to the mission")) continue;
                attemptedGrenadeStops.Add((unit.Id, goal.Id));
                claimedGrenades.Add(best.Id);
            }
        }

        bool ContactBeforeGuardReturns(double arrival)
        {
            foreach (var enemy in enemies)
                if (enemy.IsMobile && EarliestClaim(enemy, home, NaturalRushSpeed(enemy)) <= arrival + 2) return true;
            return false;
        }

        bool EndedGrenadeLeg((int Unit, int Goal) leg)
        {
            var unit = world.Get(leg.Unit);
            if (!Alive(unit) || unit.Owner != team) return true;
            foreach (var waypoint in unit.Waypoints)
                if (waypoint.refId == leg.Goal || leg.Goal == home?.Id && unit == fortReserve) return false;
            return true;
        }

        bool KeepsRushDeadlines(ZObject unit, ZObject goal, double arrival)
        {
            if (arrival + RushMargin >= RushDeadline(goal)) return false;
            if (rushDeadlines.Count == 0) return true;
            for (int i = 1; i < unit.Waypoints.Count; i++)
            {
                var next = world.Get(unit.Waypoints[i].refId);
                if (next == null || !RushObjective(next)) break;
                arrival += OpeningRushLeg(unit, goal, next);
                if (arrival + RushMargin >= RushDeadline(next)) return false;
                goal = next;
            }
            return true;
        }

        void PlanOpeningClaims()
        {
            if (InitialRush || level < ZBotDifficulty.Skilled || world.Time >= OpeningClaimEnd || EmergencyAtHome) return;
            int limit = level == ZBotDifficulty.Zod ? units.Count : 1;
            for (int claim = 0; claim < limit; claim++)
            {
                ZObject bestUnit = null, bestFlag = null;
                double best = 0;
                int bestTerritory = int.MaxValue;
                foreach (var flag in objectives)
                {
                    if (flag.Type != "flag" || world.AreAllied(team, flag.Owner) ||
                        assigned.ContainsKey(flag.Id) || !world.CanCaptureFlag(team, flag) ||
                        FrontPressure(flag, out _) > 0) continue;
                    foreach (var unit in units)
                    {
                        if (unit.Waypoints.Count != 0 || !CanAssignFront(unit, flag) ||
                            InWithdrawalArea(unit, flag.CenterX, flag.CenterY)) continue;
                        int territory = TerritorySteps(unit, flag);
                        if (level != ZBotDifficulty.Zod && territory > bestTerritory) continue;
                        double score = OpeningFlagScore(unit, flag);
                        if (score <= 0 || (level == ZBotDifficulty.Zod || territory == bestTerritory) && score <= best) continue;
                        best = score;
                        bestTerritory = territory;
                        bestUnit = unit;
                        bestFlag = flag;
                    }
                }
                if (bestUnit == null || !Issue(bestUnit, bestFlag, WpMode.Move, reason: "Secure opening flag")) return;
            }
        }

        double OpeningFlagScore(ZObject unit, ZObject flag)
        {
            if (ZAiGeometry.DistanceSquared(unit, flag.CenterX, flag.CenterY) > 400L * 400) return 0;
            if (!AssessTerritorialRoute(unit, flag, flag.CenterX, flag.CenterY, out double eta, out double pressure)) return 0;
            if (eta > (level == ZBotDifficulty.Zod ? 18 : 12)) return 0;
            double value = FlagImportance(flag);
            if (level == ZBotDifficulty.Zod && unit.AttackRadius >= 130)
            {
                // A slow combat unit can influence its next fight sooner from a connected flag.
                double access = 0;
                foreach (var next in objectives)
                {
                    if (next == flag || next.Type != "flag" || world.AreAllied(team, next.Owner) ||
                        ZAiGeometry.DistanceSquared(next, flag.CenterX, flag.CenterY) > 320L * 320) continue;
                    double onward = RouteTimeFrom(unit, flag.CenterX, flag.CenterY, next.CenterX, next.CenterY);
                    if (double.IsFinite(onward)) access += 1 / (1 + onward * .1);
                }
                value *= 1 + .18 * Math.Min(1.5, access);
            }
            return value / ((1 + eta * .22) * (1 + pressure));
        }

        double BestOpeningFlagScore(ZObject unit)
        {
            if (world.Time >= OpeningClaimEnd || EmergencyAtHome) return 0;
            double best = 0;
            foreach (var flag in objectives)
                if (flag.Type == "flag" && !world.AreAllied(team, flag.Owner) &&
                    !assigned.ContainsKey(flag.Id) && world.CanCaptureFlag(team, flag) &&
                    FrontPressure(flag, out _) <= 0)
                    best = Math.Max(best, OpeningFlagScore(unit, flag));
            return best / 6;
        }

        readonly Dictionary<ZObject, (ZObject Flag, ZObject Holder)> blockedFollowers = new();
        readonly List<ZObject> clearedFollowers = new();
        readonly List<ZWaypoint> resumedFlagRoute = new(2);

        // A follower can reach the next flag leg before the leader boards a cannon.
        // Observe the obstruction, but never issue a command to a follower.
        internal void ObserveFlagObstruction(ZObject unit)
        {
            // Crowd arrival can end a promoted leader's move against the same
            // stationary blocker before it reaches the flag's capture area.
            if (unit.PathMode != WpMode.Move ||
                !(unit.PS.wait == ZPathWait.Held && world.Time - unit.PS.heldSince >= ZPathing.StuckWindow ||
                  unit.PS.wait == ZPathWait.Arrived && !unit.IsMinion) ||
                world.Get(unit.Waypoints[0].refId) is not { Type: "flag" } flag) return;
            var holder = unit.PS.heldBy;
            if (Alive(holder) && (holder.Kind == ZKind.Cannon || ZPathing.IdleHull(holder)) &&
                (world.AreAllied(team, holder.Owner) || holder.Owner == Team.Neutral &&
                sight.CanSee(holder.CenterX, holder.CenterY, holder.IsMobile)))
                blockedFollowers[unit] = (flag, holder);
        }

        void ClearBlockedFlagApproaches()
        {
            if (blockedFollowers.Count == 0) return;
            clearedFollowers.Clear();
            foreach (var (unit, blocked) in blockedFollowers)
            {
                var (flag, blocker) = blocked;
                if (Alive(unit) && unit.Owner == team && unit.IsMinion && Alive(blocker) &&
                    !world.AreAllied(team, flag.Owner) && unit.PathMode == WpMode.Move &&
                    unit.Waypoints[0].refId == flag.Id) continue;
                clearedFollowers.Add(unit);
                if (!Alive(unit) || unit.Owner != team || !Commandable(unit) || !CanPlanUnit(unit) ||
                    unit.AttackObject != null || IsFortGuard(unit) || !Alive(blocker) ||
                    !world.AreAllied(team, blocker.Owner) ||
                    blocker.Kind != ZKind.Cannon && !ZPathing.IdleHull(blocker) ||
                    !CanUseFlankFlag(unit, flag) || !sight.CanSee(flag.CenterX, flag.CenterY)) continue;
                bool resume = unit.Waypoints.Count != 0;
                if (resume ? unit.PathMode != WpMode.Move || unit.Waypoints[0].refId != flag.Id :
                    assigned.ContainsKey(flag.Id)) continue;
                double dx = unit.CenterX - blocker.CenterX, dy = unit.CenterY - blocker.CenterY;
                double distance = Math.Sqrt(dx * dx + dy * dy);
                double radius = ZPathing.Radius(unit) + ZPathing.Radius(blocker);
                if (distance < 1 || distance > radius + unit.WidthPix ||
                    dx * (flag.CenterX - unit.CenterX) + dy * (flag.CenterY - unit.CenterY) >= 0) continue;
                double best = CaptureDeadline(unit);
                ZWaypoint post = ZWaypoint.Cleared;
                for (int side = -1; side <= 1; side += 2)
                {
                    double step = side * (2 * radius + unit.WidthPix) / distance;
                    int x = unit.CenterX + (int)Math.Round(step * dy);
                    int y = unit.CenterY - (int)Math.Round(step * dx);
                    if (!FlankLegIsClear(unit, unit.CenterX, unit.CenterY, x, y) ||
                        !FlankLegIsClear(unit, x, y, flag.CenterX, flag.CenterY)) continue;
                    double travel = SalvageTravel(unit, x, y, before: best);
                    if (travel >= best || ExposedCrateOnLeg(unit, x, y, travel) != null) continue;
                    double eta = travel + PlanningLeg(unit, x, y, flag.CenterX, flag.CenterY);
                    if (eta >= best || !CanCompleteFlagRun(unit, flag, eta, routeChecked: true)) continue;
                    best = eta;
                    post = ZWaypoint.Move(x, y);
                }
                if (post.mode != WpMode.Move) continue;
                if (resume) orders.SendDetour(unit, post, true, "Pass a stationary ally blocking the flag route");
                else
                {
                    var capture = ZWaypoint.Move(flag.CenterX, flag.CenterY);
                    capture.refId = flag.Id;
                    resumedFlagRoute.Clear();
                    resumedFlagRoute.Add(post);
                    resumedFlagRoute.Add(capture);
                    orders.SendRushRoute(unit, resumedFlagRoute, resumeCapture: true);
                }
            }
            foreach (var unit in clearedFollowers) blockedFollowers.Remove(unit);
        }

        readonly List<(ZObject Flag, int X, int Y, double Bound, int Index)> flankChoices = new();

        bool TryAlternateFlagRoute(ZObject unit)
        {
            if (unit.Kind != ZKind.Vehicle || unit.PathMode != WpMode.None ||
                unit.AttackObject is ZObject engaged && unit.WithinAttackRadius(engaged) ||
                unit == fortReserve ||
                IsFrontCover(unit) || OpeningIdle(unit) ||
                siegeCrew.Contains(unit) && siegeTarget != null && Alive(siegeTarget) && unit.CanAttackObject(siegeTarget)) return false;
            ZObject continuation = null;
            if (flankFlags.Remove(unit, out var leg) && MaintainsDefense(unit, leg.Post) &&
                UnclaimedFlankFlag(unit, leg.Flag))
            {
                continuation = leg.Flag;
                if (FlankLegIsClear(unit, unit.CenterX, unit.CenterY, continuation.CenterX, continuation.CenterY) &&
                    SendFlankFlag(unit, continuation)) return true;
            }
            var threat = stoppedApproaches.TryGetValue(unit.Id, out var stopped)
                ? stopped.Threat : FortLaneTurret(unit);
            // A completed retreat can leave the unit idle without a stopped order.
            // Look for a new flag before sending it back through the same firing arc.
            if (threat == null && !EmergencyAtHome && !sight.HasLimitedInformation &&
                recentApproachRetreats.TryGetValue(unit.Id, out var previous) && previous.Until > world.Time &&
                !HasCommittedFormation(unit) && !HoldingFront(unit) && !UnderActiveFire(unit) &&
                world.Get(previous.Threat) is ZObject danger && Alive(danger) && enemies.Contains(danger) &&
                !danger.Stunned && danger.CanAttackObject(unit) && !unit.WithinAttackRadius(danger))
                threat = danger;
            if (threat == null) return false;

            ZObject target = null;
            int flankX = unit.CenterX, flankY = unit.CenterY;
            double best = 0;
            int first = int.MaxValue;
            double speed = NaturalRushSpeed(unit) * ZConst.ROAD_SPEED;
            flankChoices.Clear();
            foreach (var flag in objectives)
            {
                if (!UnclaimedFlankFlag(unit, flag) || !ReviewFlagCandidate(unit, flag)) continue;
                Consider(flag, unit.CenterX, unit.CenterY);
                Consider(flag, flag.CenterX, unit.CenterY);
                Consider(flag, unit.CenterX, flag.CenterY);
            }
            // A straight road on both legs is the fastest possible itinerary.
            // Reopen every alternative that can still win, preserving the original tie order.
            flankChoices.Sort((a, b) => a.Bound != b.Bound ? b.Bound.CompareTo(a.Bound) : a.Index.CompareTo(b.Index));
            foreach (var (flag, x, y, bound, index) in flankChoices)
            {
                if (bound < best) break;
                if ((x != unit.CenterX || y != unit.CenterY) && RepeatsStoppedApproach(unit, -1, x, y)) continue;
                double firstLeg = SalvageTravel(unit, x, y);
                if (!double.IsFinite(firstLeg) || RecoveryValue(flag, firstLeg) / (1 + firstLeg) < best) continue;
                double eta = firstLeg + PlanningLeg(unit, x, y, flag.CenterX, flag.CenterY);
                double score = RecoveryValue(flag, eta) / (1 + eta);
                if (score <= 0 || score < best || score == best && index >= first ||
                    !FlankLegIsClear(unit, unit.CenterX, unit.CenterY, x, y) ||
                    !FlankLegIsClear(unit, x, y, flag.CenterX, flag.CenterY) ||
                    !CanCompleteFlagRun(unit, flag, eta, routeChecked: true)) continue;
                target = flag;
                flankX = x;
                flankY = y;
                best = score;
                first = index;
            }
            if (target == null &&
                TryFlankStep(unit, threat, continuation, out var next, out flankX, out flankY)) target = next;
            if (target == null) return false;
            if (flankX == unit.CenterX && flankY == unit.CenterY)
                return SendFlankFlag(unit, target);
            if (!IssueMissionRally(unit, ZWaypoint.Move(flankX, flankY), target,
                "Move laterally toward a safe flag route")) return false;
            flankFlags[unit] = (target, unit.Waypoints[0]);
            return true;

            void Consider(ZObject flag, int x, int y)
            {
                double distance = Math.Sqrt(ZAiGeometry.DistanceSquared(unit, x, y)) +
                    Math.Sqrt(ZAiGeometry.DistanceSquared(flag, x, y));
                double lower = Math.Max(0, distance - 2) / speed;
                flankChoices.Add((flag, x, y, RecoveryValue(flag, lower) / (1 + lower), flankChoices.Count));
            }
        }

        bool SendFlankFlag(ZObject unit, ZObject flag)
        {
            double eta = SalvageTravel(unit, flag.CenterX, flag.CenterY, boarding: true);
            if (!CanCompleteFlagRun(unit, flag, eta, routeChecked: true)) return false;
            var order = ZWaypoint.Move(flag.CenterX, flag.CenterY);
            order.refId = flag.Id;
            return orders.Send(unit, order, reason: "Take the flag from the flank");
        }

        ZObject FortLaneTurret(ZObject unit)
        {
            if (unit.Kind != ZKind.Vehicle) return null;
            ZObject threat = null;
            double nearest = double.PositiveInfinity;
            foreach (var cannon in enemies)
            {
                if (cannon.Kind != ZKind.Cannon || !cannon.CanAttackObject(unit)) continue;
                double gap = ZAiGeometry.Distance(unit, cannon) - 1.5 * cannon.RangeTo(unit);
                if (gap >= nearest) continue;
                foreach (var fort in enemies)
                {
                    if (!fort.IsFort || fort.Owner != cannon.Owner || !fort.GetCreationMovePoint(out int x, out int y) ||
                        !GuardsGate(cannon, fort, x, y) || HasSiegeAdvantage(fort)) continue;
                    nearest = gap;
                    threat = cannon;
                    break;
                }
            }
            return threat;
        }

        bool CanUseFlankFlag(ZObject unit, ZObject flag) =>
            flag.Type == "flag" && !world.AreAllied(team, flag.Owner) &&
            world.CanCaptureFlag(team, flag) && !InWithdrawalArea(unit, flag.CenterX, flag.CenterY) &&
            !RepeatsStoppedApproach(unit, flag.Id, flag.CenterX, flag.CenterY);

        bool UnclaimedFlankFlag(ZObject unit, ZObject flag) =>
            !(unit.HoverCrewed && world.UseAi2026Hovercraft && IsEnemyDedicatedOpeningFlag(flag)) &&
            !assigned.ContainsKey(flag.Id) && !(InitialRush && pendingRouteStops.Contains(flag.Id)) &&
            CanUseFlankFlag(unit, flag);

        bool TryFlankStep(ZObject unit, ZObject threat, ZObject continuation, out ZObject flag, out int x, out int y)
        {
            flag = null;
            x = y = 0;
            if (!Alive(threat) || !enemies.Contains(threat)) return false;
            double direction = Math.Atan2(unit.CenterY - threat.CenterY, unit.CenterX - threat.CenterX);
            double step = unit.AiTravelSpeed * (tuning.FightHorizon + HalfTurnTime(unit));
            // A distant mount cannot justify speculative side steps. Complete safe routes
            // were already considered above, including detours around remote emplacements.
            if (ZAiGeometry.Distance(unit, threat) > 1.5 * threat.RangeTo(unit) + step) return false;
            double best = 0;
            for (int bearing = -2; bearing <= 2; bearing++)
            {
                double angle = direction + bearing * Math.PI / 4;
                int px = unit.CenterX + (int)(Math.Cos(angle) * step);
                int py = unit.CenterY + (int)(Math.Sin(angle) * step);
                if (!FlankLegIsClear(unit, unit.CenterX, unit.CenterY, px, py) ||
                    RepeatsStoppedApproach(unit, -1, px, py)) continue;
                double travel = SalvageTravel(unit, px, py);
                if (!double.IsFinite(travel) || travel <= 0) continue;
                foreach (var candidate in objectives)
                {
                    // Stick with the flag across partial moves. If no leg makes progress,
                    // return control to the normal planner instead of reversing direction.
                    if (!UnclaimedFlankFlag(unit, candidate) ||
                        (continuation != null ? candidate != continuation : !ReviewFlagCandidate(unit, candidate))) continue;
                    double eta = SalvageTravel(unit, candidate.CenterX, candidate.CenterY);
                    if (!double.IsFinite(eta) || eta >= CaptureDeadline(unit)) continue;
                    double remaining = PlanningLeg(unit, px, py, candidate.CenterX, candidate.CenterY);
                    if (!(remaining < eta) || travel + remaining >= CaptureDeadline(unit)) continue;
                    double score = RecoveryValue(candidate, travel + remaining) * (eta - remaining) /
                        (travel + remaining);
                    if (score <= best) continue;
                    best = score;
                    flag = candidate;
                    x = px;
                    y = py;
                }
            }
            return flag != null;
        }

        bool FlankLegIsClear(ZObject unit, int x, int y, int endX, int endY, ZObject duelTarget = null)
        {
            if (endX < 0 || endY < 0 || endX >= world.Map.WidthPix || endY >= world.Map.HeightPix) return false;
            if (x == endX && y == endY) return true;
            var route = TimedRouteFrom(unit, x, y, endX, endY);
            if (route == null || route.Count == 0) return false;
            foreach (var (nextX, nextY, _) in route)
            {
                if (!FlankSegmentIsClear(unit, x, y, nextX, nextY, duelTarget: duelTarget)) return false;
                (x, y) = (nextX, nextY);
            }
            return true;
        }

        bool FlankSegmentIsClear(ZObject unit, int x, int y, int endX, int endY, bool retreating = false,
            ZObject duelTarget = null)
        {
            double dx = endX - x, dy = endY - y;
            double lengthSquared = dx * dx + dy * dy;
            if (lengthSquared < 1) return true;
            foreach (var enemy in enemies)
            {
                if (enemy == duelTarget || !enemy.IsUnit || enemy.Stunned || !enemy.CanAttackObject(unit)) continue;
                double toward = ((enemy.CenterX - x) * dx + (enemy.CenterY - y) * dy) / lengthSquared;
                double step = Math.Clamp(toward, 0, 1);
                int px = x + (int)(dx * step), py = y + (int)(dy * step);
                int firingRange = enemy.RangeTo(unit);
                double reach = retreating ? firingRange : 1.5 * firingRange;
                if (toward <= 0 && ZAiGeometry.DistanceSquared(enemy, x, y) > (long)firingRange * firingRange)
                    continue;
                if (ZAiGeometry.DistanceSquared(enemy, px, py) <= reach * reach &&
                    !world.EngageBarrierBetween(enemy.CenterX, enemy.CenterY, px, py) &&
                    (!enemy.LosActive || world.Sight.Clear(enemy.CenterX, enemy.CenterY,
                        world.Sight.ExemptOf(enemy), px, py, 0)) &&
                    (!enemy.IsMobile || UnfavorableApproach(unit, enemy))) return false;
            }
            return true;
        }

        double FrontPressure(ZObject flag, out double earliest) => FrontPressure(flag, out earliest, out _);

        double FrontPressure(ZObject flag, out double earliest, out ZObject lead)
        {
            if (observedFrontPressure.TryGetValue(flag.Id, out var observed))
            {
                earliest = observed.Earliest;
                lead = observed.Lead;
                return observed.Pressure;
            }
            earliest = double.PositiveInfinity;
            lead = null;
            double pressure = 0, strongest = 0;
            foreach (var enemy in enemies)
            {
                if (!enemy.IsUnit || !enemy.CanAttack()) continue;
                double distance = ZAiGeometry.Distance(enemy, flag);
                double observedArrival = ObservedApproachArrival(enemy, flag, out double confidence);
                bool observedApproach = double.IsFinite(observedArrival);
                if (!observedApproach && distance > Math.Max(350, enemy.AttackRadius + 40)) continue;
                double speed = Math.Max(1, enemy.AiTravelSpeed);
                double arrival = observedApproach ? observedArrival :
                    TimeToThreatenPosition(enemy, flag, flag.CenterX, flag.CenterY, ApproachHorizon);
                if (!double.IsFinite(arrival)) continue;
                if (distance > enemy.AttackRadius && !enemy.IsMobile) continue;
                if (level == ZBotDifficulty.Zod && enemy.IsMobile && distance > Math.Max(75, enemy.AttackRadius) &&
                    contacts.TryGetValue(enemy.Id, out var contact))
                {
                    double closing = ((flag.CenterX - contact.X) * contact.Vx + (flag.CenterY - contact.Y) * contact.Vy) /
                        Math.Max(1, distance);
                    if (closing < -speed * .30) continue;
                }
                if (observedApproach) arrival = observedArrival;
                else if (arrival > 10) continue;
                earliest = Math.Min(earliest, arrival);
                double threat = ZAiCombat.Power(enemy) / (1 + arrival * .11) * (observedApproach ? confidence : 1);
                if (!enemy.IsMinion && threat > strongest)
                {
                    strongest = threat;
                    lead = enemy;
                }
                pressure += threat;
            }
            observedFrontPressure[flag.Id] = (pressure, earliest, lead);
            return pressure;
        }

        bool CanAssignFront(ZObject unit, ZObject flag, FrontAssignment front = null)
        {
            if (orders.IsReserved(unit.Id) || unit.Stunned || unit.BehaviorDodging || !unit.CanOverwriteWP() ||
                unit.AttackObject != null || unit == fortReserve || unit == sortieCrew || unit == diversionUnit ||
                HoldingSalvageOrder(unit) || ScreenCovers(unit) ||
                OpeningIdle(unit)) return false;
            if (HasFrontRole(unit, front)) return false;
            return unit.Waypoints.Count == 0 || GoingToFlag(unit, flag) ||
                front != null && (unit == front.Cover || level == ZBotDifficulty.Zod && unit == front.Runner) &&
                    unit.Waypoints[0].mode == WpMode.Move;
        }

        static bool GoingToFlag(ZObject unit, ZObject flag) => unit != null && flag != null &&
            unit.Waypoints.Count > 0 && unit.Waypoints[0].mode == WpMode.Move && unit.Waypoints[0].refId == flag.Id;

        bool IsFrontCover(ZObject unit)
        {
            foreach (var front in activeFronts) if (unit == front.Cover) return true;
            return ScreenCovers(unit);
        }

        bool HoldingFront(ZObject unit)
        {
            foreach (var front in activeFronts) if (HoldingFront(unit, front)) return true;
            return false;
        }

        bool HoldingFront(ZObject unit, FrontAssignment front) =>
            unit == front.Runner && front.RallyUntil > world.Time ||
            unit == front.Cover && front.Flag != null && front.HoldUntil > world.Time &&
            ZAiGeometry.DistanceSquared(unit, front.Flag.CenterX, front.Flag.CenterY) <= 112L * 112;

        void ReleaseFrontOrders(FrontAssignment front, ZObject keepRunner = null, ZObject keepCover = null)
        {
            if (CanRelease(front.Runner) && GoingToFlag(front.Runner, front.Flag))
                orders.Stop(front.Runner, null);
            if (CanRelease(front.Cover) && front.Cover.Waypoints.Count > 0)
            {
                var order = front.Cover.Waypoints[0];
                if (order.mode == WpMode.Move && order.refId < 0 && order.x == front.CoverX && order.y == front.CoverY)
                    orders.Stop(front.Cover, null);
            }
            front.Flag = front.Runner = front.Cover = null;
            front.HoldUntil = front.RallyUntil = 0;

            bool CanRelease(ZObject unit) => unit != null && unit != keepRunner && unit != keepCover &&
                unit.Owner == team && Alive(unit) && unit.CanOverwriteWP() &&
                !orders.IsReserved(unit.Id) && unit.AttackObject == null;
        }
    }
}

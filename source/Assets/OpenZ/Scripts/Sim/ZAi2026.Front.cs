using System;
using System.Collections.Generic;

namespace OpenZ.Sim
{
    internal sealed partial class ZAi2026
    {
        const double OpeningClaimEnd = 65;
        readonly Dictionary<ZObject, ZObject> flankFlags = new();

        sealed class FrontAssignment
        {
            internal ZObject Flag, Runner, Cover;
            internal int CoverX, CoverY;
            internal double HoldUntil, RallyUntil, NextReview;
        }

        readonly FrontAssignment primaryFront = new(), secondaryFront = new();
        ZObject frontFlag => primaryFront.Flag;
        ZObject frontRunner => primaryFront.Runner;
        ZObject frontCover => primaryFront.Cover;
        readonly List<(ZObject Unit, double Arrival)> frontRunners = new(3);
        readonly Dictionary<int, (double Pressure, double Earliest, ZObject Lead)> observedFrontPressure = new();
        double nextProductionFlagReview;

        void HoldProductionFlag()
        {
            if (EmergencyAtHome || world.Time < nextProductionFlagReview) return;
            nextProductionFlagReview = world.Time + .75;
            ZObject defender = null, intruder = null;
            double best = 0;
            foreach (var flag in world.Flags)
            {
                if (flag.Owner != team) continue;
                int factories = 0;
                foreach (var site in flag.LinkedObjects)
                    if (site.Owner == team && site.IsProducer && !site.IsFort && Alive(site)) factories++;
                if (factories == 0) continue;
                foreach (var enemy in enemies)
                {
                    if (!enemy.IsUnit || !enemy.IsMobile || enemy.IsShuttle || !enemy.CanMove || enemy.Stunned ||
                        !world.CanCaptureFlag(enemy.Owner, flag)) continue;
                    double gap = ZAiGeometry.Distance(enemy, flag);
                    if (gap > 225) continue;
                    if (gap > 60 && (!contacts.TryGetValue(enemy.Id, out var observed) ||
                        (flag.CenterX - observed.X) * observed.Vx + (flag.CenterY - observed.Y) * observed.Vy <= gap * 2))
                        continue;
                    double arrival = SalvageTravel(enemy, flag.CenterX, flag.CenterY, boarding: true);
                    if (arrival > 9) continue;
                    foreach (var unit in units)
                    {
                        if (planned.Contains(unit.Id) || IsFrontCover(unit) || unit == fortReserve || unit == sortieCrew ||
                            siegeCrew.Contains(unit) || unit.Stunned || unit.BehaviorDodging || !unit.CanOverwriteWP() ||
                            HasMissionOtherThanCombat(unit) || HoldingSalvageOrder(unit) ||
                            !unit.CanAttackObject(enemy) || !SafeShot(unit, enemy) ||
                            ZAiGeometry.DistanceSquared(unit, enemy.CenterX, enemy.CenterY) > 360L * 360) continue;
                        double shot = TimeToFire(unit, enemy, arrival + 1);
                        if (shot > arrival + 1 || !unit.WithinAttackRadius(enemy) && !CanCommitAttack(unit, enemy))
                            continue;
                        double value = factories * (1 + Math.Min(1, unit.Damage / (double)Math.Max(1, enemy.Health))) /
                            (1 + shot + arrival * .3);
                        if (value <= best) continue;
                        best = value;
                        defender = unit;
                        intruder = enemy;
                    }
                }
            }
            if (defender != null && !SalvageOrder(defender, intruder, WpMode.Attack))
                Issue(defender, intruder, WpMode.Attack, reason: "Defend a production flag");
        }

        void PlanFront()
        {
            if (EmergencyAtHome || units.Count < 2)
            {
                ReleaseFrontOrders(primaryFront);
                ReleaseFrontOrders(secondaryFront);
                return;
            }
            ReviewFront(primaryFront, secondaryFront);
            if (tuning.FrontCapacity > 1 && units.Count >= 5)
                ReviewFront(secondaryFront, primaryFront);
            else ReleaseFrontOrders(secondaryFront);
        }

        void ReviewFront(FrontAssignment front, FrontAssignment other)
        {
            if (front.Flag != null && world.AreAllied(team, front.Flag.Owner))
            {
                if (front.HoldUntil == 0) front.HoldUntil = world.Time + (level == ZBotDifficulty.Alright ? 4 : 7);
                if (world.Time < front.HoldUntil && front.Cover != null && Alive(front.Cover)) return;
                ReleaseFrontOrders(front);
            }
            if (world.Time < front.NextReview) return;
            front.NextReview = world.Time + (level == ZBotDifficulty.Zod && front == primaryFront ?
                tuning.Tactics : level >= ZBotDifficulty.Skilled ? .85 : 1.65);

            ZObject flag = null, runner = null, cover = null;
            int coverX = 0, coverY = 0;
            double best = 0, runnerArrival = 0, supportArrival = 0, enemyArrival = 0;
            foreach (var target in objectives)
            {
                if (target.Type != "flag" || target == other.Flag || !world.CanCaptureFlag(team, target) ||
                    world.AreAllied(team, target.Owner)) continue;
                double pressure = FrontPressure(target, out double opponentArrival, out var contact);
                if (pressure <= 0) continue;
                if (level >= ZBotDifficulty.Skilled)
                {
                    var forecast = ReinforcementsAt(target);
                    pressure += forecast.Near * (level == ZBotDifficulty.Zod ? .45 : .25);
                    opponentArrival = Math.Min(opponentArrival, forecast.First);
                }

                frontRunners.Clear();
                double limit = level == ZBotDifficulty.Alright ? 9 : 15;
                int runnerCount = tuning.RunnerAlternatives;
                foreach (var unit in units)
                {
                    if (!CanAssignFront(unit, target, front) || InWithdrawalArea(unit, target.CenterX, target.CenterY) ||
                        ZAiGeometry.DistanceSquared(unit, target.CenterX, target.CenterY) > 400L * 400) continue;
                    double time = SalvageTravel(unit, target.CenterX, target.CenterY);
                    if (time >= limit) continue;
                    if (level == ZBotDifficulty.Zod)
                    {
                        frontRunners.Add((unit, time));
                        continue;
                    }
                    int slot = 0;
                    while (slot < frontRunners.Count && frontRunners[slot].Arrival <= time) slot++;
                    if (slot >= runnerCount) continue;
                    frontRunners.Insert(slot, (unit, time));
                    if (frontRunners.Count > runnerCount) frontRunners.RemoveAt(runnerCount);
                }
                if (level == ZBotDifficulty.Zod)
                    frontRunners.Sort((left, right) => left.Arrival != right.Arrival ?
                        left.Arrival.CompareTo(right.Arrival) : left.Unit.Id.CompareTo(right.Unit.Id));
                foreach (var (candidate, arrival) in frontRunners)
                {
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
                    double score = FlagImportance(target) / (1 + arrival * .13) *
                        Math.Clamp(power / pressure, .8, 1.45);
                    if (target == front.Flag) score *= 1.22;
                    if (score <= best) continue;
                    flag = target;
                    runner = candidate;
                    cover = escort;
                    coverX = x;
                    coverY = y;
                    best = score;
                    runnerArrival = arrival;
                    supportArrival = escortArrival;
                    enemyArrival = opponentArrival;
                }
            }

            if (flag == null)
            {
                if (front.Flag != null)
                {
                    if (world.Time < 120 && GoingToFlag(front.Runner, front.Flag) &&
                        !ConfirmedOpeningThreat(front.Runner, front.Flag, out _)) return;
                    ReleaseFrontOrders(front);
                }
                return;
            }
            if (flag != front.Flag)
            {
                if (world.Time < 120 && GoingToFlag(front.Runner, front.Flag) &&
                    !ConfirmedOpeningThreat(front.Runner, front.Flag, out _)) return;
                ReleaseFrontOrders(front, runner, cover);
            }
            bool coverInPosition = ZAiGeometry.DistanceSquared(cover, coverX, coverY) <= 24L * 24;
            bool coverReady = coverInPosition && cover.AiWeaponWait <= .10;
            if (level == ZBotDifficulty.Zod && enemyArrival <= runnerArrival + 2 && !coverReady &&
                supportArrival + SupportSafetyMargin(supportArrival) > runnerArrival)
            {
                if (GoingToFlag(runner, flag)) orders.Stop(runner, flag);
                planned.Add(runner.Id);
                if (!coverInPosition) IssueMove(cover, coverX, coverY, "Stage support before contesting flag");
                SetFront(front, flag, runner, cover, coverX, coverY);
                return;
            }
            if (world.Time >= 120 && level == ZBotDifficulty.Skilled && runner.Waypoints.Count == 0 &&
                enemyArrival <= runnerArrival + 2 && supportArrival > runnerArrival + 2.5)
            {
                if (front.RallyUntil == 0) front.RallyUntil = world.Time + 2.5;
                if (world.Time < front.RallyUntil)
                {
                    if (ZAiGeometry.DistanceSquared(cover, coverX, coverY) > 24L * 24)
                        IssueMove(cover, coverX, coverY, "Stage support before contesting flag");
                    SetFront(front, flag, runner, cover, coverX, coverY);
                    return;
                }
            }
            bool running = GoingToFlag(runner, flag) ||
                Issue(runner, flag, WpMode.Move, urgent: level == ZBotDifficulty.Zod && world.Time < 120,
                    reason: "Contested flag capture");
            if (!running) return;
            if (front.Runner != runner || front.Cover != cover) ReleaseFrontOrders(front, runner, cover);
            if (ZAiGeometry.DistanceSquared(cover, coverX, coverY) > 24L * 24)
                IssueMove(cover, coverX, coverY, "Cover contested flag");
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
                    ZAiGeometry.DistanceSquared(unit, flag.CenterX, flag.CenterY) > 360L * 360 ||
                    InWithdrawalArea(unit, flag.CenterX, flag.CenterY)) continue;
                double power = ZAiCombat.Power(unit);
                if (level == ZBotDifficulty.Zod && runnerPower + power < minimumPower) continue;
                double distance = Math.Max(1, ZAiGeometry.Distance(unit, flag));
                double back = Math.Min(64, unit.AttackRadius * .4);
                int px = flag.CenterX + (int)((unit.CenterX - flag.CenterX) * back / distance);
                int py = flag.CenterY + (int)((unit.CenterY - flag.CenterY) * back / distance);
                double time = SalvageTravel(unit, px, py);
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
                    !unit.CanOverwriteWP() || planned.Contains(unit.Id) || unit == fortReserve ||
                    unit == frontRunner || unit == secondaryFront.Runner || IsFrontCover(unit) ||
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
                    double value = FlagImportance(flag) / (1 + travel * .17);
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

        double nextGrenadeClaim;

        void PlanGrenadeClaims()
        {
            if (world.Time < nextGrenadeClaim || EmergencyAtHome) return;
            nextGrenadeClaim = world.Time + .65;
            ZObject runner = null, prize = null;
            double best = 0;
            foreach (var box in objectives)
            {
                if (box.Type != "grenades" || box.Grenades <= 0 || assigned.ContainsKey(box.Id)) continue;
                double opposition = double.PositiveInfinity;
                foreach (var contender in enemies)
                    if (contender.CanPickupGrenades() && !contender.IsMinion)
                        opposition = Math.Min(opposition, BoardEta(contender, box, hostile: true));
                foreach (var unit in units)
                {
                    if (!unit.CanPickupGrenades() || unit.PathUnreachable(box) || planned.Contains(unit.Id) || IsFrontCover(unit) ||
                        unit == fortReserve || unit == sortieCrew || unit.Stunned || unit.BehaviorDodging ||
                        unit.AttackObject != null || !unit.CanOverwriteWP() || HasMissionOtherThanCombat(unit)) continue;
                    if (unit.Waypoints.Count != 0 && unit.Waypoints[0].refId >= 0 &&
                        world.Get(unit.Waypoints[0].refId) is ZObject flag && flag.Type == "flag" &&
                        ZAiGeometry.DistanceSquared(unit, flag.CenterX, flag.CenterY) <= 68L * 68) continue;
                    double eta = SalvageTravel(unit, box.CenterX, box.CenterY, boarding: true,
                        before: Math.Min(15, opposition + .25));
                    if (double.IsInfinity(eta) || RouteDamage(unit, box.CenterX, box.CenterY, eta + .5) >= unit.Health * .3)
                        continue;
                    double score = (unit.Type == "grunt" ? 1.25 : 1) *
                        Math.Min(20, box.Grenades) / (1 + eta * .22);
                    if (score <= best) continue;
                    best = score;
                    runner = unit;
                    prize = box;
                }
            }
            if (runner != null) Issue(runner, prize, WpMode.PickupGrenades, reason: "Secure grenades for the first fights");
        }

        void PlanOpeningClaims()
        {
            if (level < ZBotDifficulty.Skilled || world.Time >= OpeningClaimEnd || EmergencyAtHome) return;
            int limit = level == ZBotDifficulty.Zod ? 3 : 1;
            for (int claim = 0; claim < limit; claim++)
            {
                ZObject bestUnit = null, bestFlag = null;
                double best = 0;
                foreach (var flag in objectives)
                {
                    if (flag.Type != "flag" || world.AreAllied(team, flag.Owner) ||
                        assigned.ContainsKey(flag.Id) || !world.CanCaptureFlag(team, flag) ||
                        FrontPressure(flag, out _) > 0) continue;
                    foreach (var unit in units)
                    {
                        if (unit.Waypoints.Count != 0 || !CanAssignFront(unit, flag) ||
                            InWithdrawalArea(unit, flag.CenterX, flag.CenterY)) continue;
                        double score = OpeningFlagScore(unit, flag);
                        if (score <= best) continue;
                        best = score;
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
            double eta = SalvageTravel(unit, flag.CenterX, flag.CenterY);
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
                    using var grid = world.Path.Kind(world.GridKindOf(unit));
                    if (world.Path.DirectPathPossible(flag.CenterX, flag.CenterY, next.CenterX, next.CenterY,
                        unit.IsRobot, false)) access += 1 / (1 + ZAiGeometry.Distance(flag, next) / 160);
                }
                value *= 1 + .18 * Math.Min(1.5, access);
            }
            return value / (1 + eta * .22);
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

        bool TryAlternateFlagRoute(ZObject unit)
        {
            if (unit.Kind != ZKind.Vehicle || unit.PathMode != WpMode.None ||
                unit.AttackObject is ZObject engaged && unit.WithinAttackRadius(engaged) ||
                unit == fortReserve ||
                IsFrontCover(unit) || OpeningIdle(unit) ||
                siegeTarget != null && Alive(siegeTarget) && unit.CanAttackObject(siegeTarget)) return false;
            if (flankFlags.Remove(unit, out var continuation) &&
                CanUseFlankFlag(unit, continuation) &&
                FlankLegIsClear(unit, unit.CenterX, unit.CenterY, continuation.CenterX, continuation.CenterY,
                    allowDetour: true) &&
                SendFlankFlag(unit, continuation)) return true;
            var threat = stoppedApproaches.TryGetValue(unit.Id, out var stopped)
                ? stopped.Threat : FortLaneTurret(unit);
            if (threat == null) return false;

            ZObject target = null;
            int flankX = unit.CenterX, flankY = unit.CenterY;
            double best = 0;
            foreach (var flag in objectives)
            {
                if (!CanUseFlankFlag(unit, flag)) continue;
                Consider(flag, unit.CenterX, unit.CenterY);
                Consider(flag, flag.CenterX, unit.CenterY);
                Consider(flag, unit.CenterX, flag.CenterY);
            }
            if (target == null &&
                TryFlankStep(unit, threat, out var next, out flankX, out flankY)) target = next;
            if (target == null) return false;
            if (flankX == unit.CenterX && flankY == unit.CenterY)
                return SendFlankFlag(unit, target);
            if (!IssueMove(unit, flankX, flankY, "Move laterally toward a safe flag route")) return false;
            flankFlags[unit] = target;
            return true;

            void Consider(ZObject flag, int x, int y)
            {
                double leg = Math.Sqrt(ZAiGeometry.DistanceSquared(unit, x, y));
                double approach = leg + Math.Sqrt(ZAiGeometry.DistanceSquared(flag, x, y));
                double eta = approach / Math.Max(1, unit.AiTravelSpeed);
                double score = FlagImportance(flag) / (1 + eta);
                if (score <= best || leg > 0 && RepeatsStoppedApproach(unit, -1, x, y) ||
                    !FlankLegIsClear(unit, unit.CenterX, unit.CenterY, x, y) ||
                    !FlankLegIsClear(unit, x, y, flag.CenterX, flag.CenterY, allowDetour: true) ||
                    !CanCompleteFlagRun(unit, flag, eta, routeChecked: true)) return;
                target = flag;
                flankX = x;
                flankY = y;
                best = score;
            }
        }

        bool SendFlankFlag(ZObject unit, ZObject flag)
        {
            double eta = SalvageTravel(unit, flag.CenterX, flag.CenterY, boarding: true);
            if (!CanCompleteFlagRun(unit, flag, eta, routeChecked: true)) return false;
            var order = ZWaypoint.Move(flag.CenterX, flag.CenterY);
            order.refId = flag.Id;
            return orders.Send(unit, order, planned, reason: "Take the flag from the flank");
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
                if (gap >= nearest || gap > tuning.CaptureHorizon * unit.AiTravelSpeed) continue;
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

        bool TryFlankStep(ZObject unit, ZObject threat, out ZObject flag, out int x, out int y)
        {
            flag = null;
            x = y = 0;
            if (!Alive(threat) || !enemies.Contains(threat)) return false;
            double direction = Math.Atan2(unit.CenterY - threat.CenterY, unit.CenterX - threat.CenterX);
            double step = unit.AiTravelSpeed * (tuning.FightHorizon + HalfTurnTime(unit));
            double best = 0;
            for (int bearing = -2; bearing <= 2; bearing++)
            {
                double angle = direction + bearing * Math.PI / 4;
                int px = unit.CenterX + (int)(Math.Cos(angle) * step);
                int py = unit.CenterY + (int)(Math.Sin(angle) * step);
                if (!FlankLegIsClear(unit, unit.CenterX, unit.CenterY, px, py) ||
                    RepeatsStoppedApproach(unit, -1, px, py)) continue;
                foreach (var candidate in objectives)
                {
                    if (!CanUseFlankFlag(unit, candidate)) continue;
                    double progress = ZAiGeometry.Distance(unit, candidate) -
                        Math.Sqrt(ZAiGeometry.DistanceSquared(candidate, px, py));
                    if (progress <= 0) continue;
                    double score = FlagImportance(candidate) * progress /
                        (step + Math.Sqrt(ZAiGeometry.DistanceSquared(candidate, px, py)));
                    if (score <= best) continue;
                    best = score;
                    flag = candidate;
                    x = px;
                    y = py;
                }
            }
            return flag != null;
        }

        bool FlankLegIsClear(ZObject unit, int x, int y, int endX, int endY, bool allowDetour = false,
            ZObject duelTarget = null)
        {
            if (endX < 0 || endY < 0 || endX >= world.Map.WidthPix || endY >= world.Map.HeightPix) return false;
            if (x == endX && y == endY) return true;
            using var grid = world.Path.Kind(world.GridKindOf(unit));
            if (world.Path.DirectPathPossible(x, y, endX, endY, unit.IsRobot, false))
                return FlankSegmentIsClear(unit, x, y, endX, endY, duelTarget: duelTarget);
            if (!allowDetour) return false;
            var route = world.Path.PreviewDetour(x, y, endX, endY, unit.IsRobot);
            if (route == null || route.Count == 0) return false;
            foreach (var (nextX, nextY) in route)
            {
                if (!FlankSegmentIsClear(unit, x, y, nextX, nextY, duelTarget: duelTarget)) return false;
                (x, y) = (nextX, nextY);
            }
            return FlankSegmentIsClear(unit, x, y, endX, endY, duelTarget: duelTarget);
        }

        bool FlankSegmentIsClear(ZObject unit, int x, int y, int endX, int endY, bool retreating = false,
            ZObject duelTarget = null)
        {
            double dx = endX - x, dy = endY - y;
            double lengthSquared = dx * dx + dy * dy;
            if (lengthSquared < 1) return true;
            foreach (var enemy in enemies)
            {
                if (enemy == duelTarget || !enemy.IsUnit || enemy.Stunned || !enemy.CanAttackObject(unit) ||
                    enemy.IsMobile && !UnfavorableApproach(unit, enemy)) continue;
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
                        world.Sight.ExemptOf(enemy), px, py, 0))) return false;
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
                if (distance > Math.Max(350, enemy.AttackRadius + 40)) continue;
                double speed = Math.Max(1, enemy.AiTravelSpeed);
                double arrival = Math.Max(0, distance - Math.Max(30, enemy.AttackRadius * .7)) / speed;
                if (distance > enemy.AttackRadius && !enemy.IsMobile) continue;
                if (level == ZBotDifficulty.Zod && enemy.IsMobile && distance > Math.Max(75, enemy.AttackRadius) &&
                    contacts.TryGetValue(enemy.Id, out var contact))
                {
                    double closing = ((flag.CenterX - contact.X) * contact.Vx + (flag.CenterY - contact.Y) * contact.Vy) /
                        Math.Max(1, distance);
                    if (closing < -speed * .30) continue;
                    if (closing > speed * .30) arrival *= .75;
                }
                if (arrival > 10) continue;
                earliest = Math.Min(earliest, arrival);
                double threat = ZAiCombat.Power(enemy) / (1 + arrival * .11);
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
            if (planned.Contains(unit.Id) || unit.Stunned || unit.BehaviorDodging || !unit.CanOverwriteWP() ||
                unit.AttackObject != null || unit == fortReserve || unit == sortieCrew || unit == diversionUnit ||
                HoldingSalvageOrder(unit) || ScreenCovers(unit) ||
                OpeningIdle(unit)) return false;
            if (primaryFront != front && (unit == primaryFront.Runner || unit == primaryFront.Cover) ||
                secondaryFront != front && (unit == secondaryFront.Runner || unit == secondaryFront.Cover)) return false;
            return unit.Waypoints.Count == 0 || GoingToFlag(unit, flag) ||
                front != null && (unit == front.Cover || level == ZBotDifficulty.Zod && unit == front.Runner) &&
                    unit.Waypoints[0].mode == WpMode.Move;
        }

        static bool GoingToFlag(ZObject unit, ZObject flag) => unit != null && flag != null &&
            unit.Waypoints.Count > 0 && unit.Waypoints[0].mode == WpMode.Move && unit.Waypoints[0].refId == flag.Id;

        bool IsFrontCover(ZObject unit) => unit == primaryFront.Cover || unit == secondaryFront.Cover || ScreenCovers(unit);

        bool HoldingFront(ZObject unit) => HoldingFront(unit, primaryFront) || HoldingFront(unit, secondaryFront);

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
                !planned.Contains(unit.Id) && unit.AttackObject == null;
        }
    }
}

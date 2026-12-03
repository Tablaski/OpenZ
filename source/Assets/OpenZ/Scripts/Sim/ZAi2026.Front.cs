using System;
using System.Collections.Generic;

namespace OpenZ.Sim
{
    internal sealed partial class ZAi2026
    {
        ZObject frontFlag, frontRunner, frontCover;
        double frontHoldUntil, frontRallyUntil, nextFrontReview;
        readonly List<(ZObject Unit, double Arrival)> frontRunners = new(3);

        void PlanFront()
        {
            if (homeThreatened || units.Count < 2)
            {
                ClearFront();
                return;
            }
            if (frontFlag != null && world.AreAllied(team, frontFlag.Owner))
            {
                if (frontHoldUntil == 0) frontHoldUntil = world.Time + (level == ZBotDifficulty.Alright ? 4 : 7);
                if (world.Time < frontHoldUntil && frontCover != null && Alive(frontCover)) return;
                ClearFront();
            }
            if (level != ZBotDifficulty.Zod && world.Time < nextFrontReview) return;
            nextFrontReview = world.Time + (level == ZBotDifficulty.Skilled ? .85 : 1.65);

            ZObject flag = null, runner = null, cover = null;
            int coverX = 0, coverY = 0;
            double best = 0, runnerArrival = 0, supportArrival = 0, enemyArrival = 0;
            foreach (var target in objectives)
            {
                if (target.Type != "flag" || !world.CanCaptureFlag(team, target) ||
                    world.AreAllied(team, target.Owner)) continue;
                double pressure = FrontPressure(target, out double opponentArrival);
                if (pressure <= 0) continue;

                frontRunners.Clear();
                double limit = level == ZBotDifficulty.Alright ? 9 : 15;
                int runnerCount = level == ZBotDifficulty.Zod ? 3 : 1;
                foreach (var unit in units)
                {
                    if (!CanAssignFront(unit, target) || InWithdrawalArea(unit, target.CenterX, target.CenterY) ||
                        ZAiGeometry.DistanceSquared(unit, target.CenterX, target.CenterY) > 400L * 400) continue;
                    double time = SalvageTravel(unit, target.CenterX, target.CenterY);
                    if (time >= limit) continue;
                    int slot = 0;
                    while (slot < frontRunners.Count && frontRunners[slot].Arrival <= time) slot++;
                    if (slot >= runnerCount) continue;
                    frontRunners.Insert(slot, (unit, time));
                    if (frontRunners.Count > runnerCount) frontRunners.RemoveAt(runnerCount);
                }
                foreach (var (candidate, arrival) in frontRunners)
                {
                    double minimumPower = pressure * (opponentArrival < arrival ? 1.12 : .80);
                    var escort = FindFrontCover(target, candidate, Math.Min(opponentArrival + 4, arrival + 5),
                        minimumPower, out int x, out int y, out double escortArrival);
                    if (escort == null) continue;
                    double power = ZAiCombat.Power(candidate) + ZAiCombat.Power(escort);
                    if (power < minimumPower) continue;
                    double score = FlagImportance(target) / (1 + arrival * .13) *
                        Math.Clamp(power / pressure, .8, 1.45);
                    if (target == frontFlag) score *= 1.22;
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
                if (frontFlag != null)
                {
                    if (world.Time < 120) ClearFront();
                    else ReleaseFrontOrders();
                }
                return;
            }
            if (flag != frontFlag)
            {
                if (world.Time < 120 && frontFlag != null && GoingToFlag(frontRunner, frontFlag) &&
                    !ConfirmedOpeningThreat(frontRunner, frontFlag, out _)) return;
                ReleaseFrontOrders(runner, cover);
            }
            if (world.Time >= 120 && level >= ZBotDifficulty.Skilled && runner.Waypoints.Count == 0 &&
                enemyArrival <= runnerArrival + 2 && supportArrival > runnerArrival + 2.5)
            {
                if (frontRallyUntil == 0) frontRallyUntil = world.Time + 2.5;
                if (world.Time < frontRallyUntil)
                {
                    if (ZAiGeometry.DistanceSquared(cover, coverX, coverY) > 24L * 24)
                        IssueMove(cover, coverX, coverY, "Stage support before contesting flag");
                    frontFlag = flag;
                    frontRunner = runner;
                    frontCover = cover;
                    return;
                }
            }
            bool running = GoingToFlag(runner, flag) ||
                Issue(runner, flag, WpMode.Move, urgent: level == ZBotDifficulty.Zod && world.Time < 120,
                    reason: "Contested flag capture");
            if (!running) return;
            if (ZAiGeometry.DistanceSquared(cover, coverX, coverY) > 24L * 24)
                IssueMove(cover, coverX, coverY, "Cover contested flag");
            frontFlag = flag;
            frontRunner = runner;
            frontCover = cover;
        }

        ZObject FindFrontCover(ZObject flag, ZObject runner, double deadline, double minimumPower,
            out int x, out int y, out double arrival)
        {
            ZObject best = null;
            x = y = 0;
            arrival = 0;
            double bestScore = 0;
            double runnerPower = ZAiCombat.Power(runner);
            foreach (var unit in units)
            {
                if (unit == runner || !unit.CanAttack() || !CanAssignFront(unit, flag) ||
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
                if (homeThreatened || unit.AttackObject != null || unit.Stunned || unit.BehaviorDodging ||
                    !unit.CanOverwriteWP() || planned.Contains(unit.Id) || unit == fortReserve ||
                    unit == frontRunner || unit == frontCover || unit.Waypoints.Count == 0) continue;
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

        void PlanOpeningClaims()
        {
            if (level < ZBotDifficulty.Skilled || world.Time >= 65 || homeThreatened) return;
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
                    double importance = FlagImportance(flag);
                    foreach (var unit in units)
                    {
                        if (unit.Waypoints.Count != 0 || !CanAssignFront(unit, flag) ||
                            ZAiGeometry.DistanceSquared(unit, flag.CenterX, flag.CenterY) > 400L * 400 ||
                            InWithdrawalArea(unit, flag.CenterX, flag.CenterY)) continue;
                        double eta = SalvageTravel(unit, flag.CenterX, flag.CenterY);
                        if (eta > (level == ZBotDifficulty.Zod ? 18 : 12)) continue;
                        double score = importance / (1 + eta * .22);
                        if (score <= best) continue;
                        best = score;
                        bestUnit = unit;
                        bestFlag = flag;
                    }
                }
                if (bestUnit == null || !Issue(bestUnit, bestFlag, WpMode.Move, reason: "Secure opening flag")) return;
            }
        }

        double FrontPressure(ZObject flag, out double earliest)
        {
            earliest = double.PositiveInfinity;
            double pressure = 0;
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
                pressure += ZAiCombat.Power(enemy) / (1 + arrival * .11);
            }
            return pressure;
        }

        bool CanAssignFront(ZObject unit, ZObject flag)
        {
            if (planned.Contains(unit.Id) || unit.Stunned || unit.BehaviorDodging || !unit.CanOverwriteWP() ||
                unit.AttackObject != null || unit == fortReserve || unit == sortieCrew || unit == diversionUnit ||
                HoldingSalvageOrder(unit) ||
                OpeningIdle(unit)) return false;
            return unit.Waypoints.Count == 0 || GoingToFlag(unit, flag) ||
                unit == frontCover && unit.Waypoints[0].mode == WpMode.Move ||
                level == ZBotDifficulty.Zod && unit == frontRunner && unit.Waypoints[0].mode == WpMode.Move;
        }

        static bool GoingToFlag(ZObject unit, ZObject flag) => unit != null && flag != null &&
            unit.Waypoints.Count > 0 && unit.Waypoints[0].mode == WpMode.Move && unit.Waypoints[0].refId == flag.Id;

        bool HoldingFront(ZObject unit) =>
            unit == frontRunner && frontRallyUntil > world.Time ||
            unit == frontCover && frontFlag != null && frontHoldUntil > world.Time &&
            ZAiGeometry.DistanceSquared(unit, frontFlag.CenterX, frontFlag.CenterY) <= 112L * 112;

        void ReleaseFrontOrders(ZObject keepRunner = null, ZObject keepCover = null)
        {
            if (frontRunner != keepRunner && frontRunner != keepCover && GoingToFlag(frontRunner, frontFlag) &&
                frontRunner.Owner == team && Alive(frontRunner) && frontRunner.CanOverwriteWP() &&
                !planned.Contains(frontRunner.Id) && frontRunner.AttackObject == null)
                orders.Stop(frontRunner, null);
            ClearFront();
        }

        void ClearFront()
        {
            frontFlag = frontRunner = frontCover = null;
            frontHoldUntil = frontRallyUntil = 0;
        }
    }
}

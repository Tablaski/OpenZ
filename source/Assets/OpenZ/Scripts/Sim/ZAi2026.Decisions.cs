using System;
using System.Collections.Generic;

namespace OpenZ.Sim
{
    internal sealed partial class ZAi2026
    {
        readonly List<LocalChoice> localChoices = new(8);
        readonly List<(ZObject Unit, double Shot, double Firepower, double Score)> reliefShooters = new(8);
        readonly List<(double Impact, double Power, bool Unfavorable)> flagInterceptors = new(8);
        readonly Dictionary<ZObject, (ZObject Runner, double Arrival)> localFlagClaims = new();
        readonly Dictionary<int, (ZWaypoint Order, int X, int Y, int UnitX, int UnitY, ZObject Threat,
            int ThreatX, int ThreatY)> stoppedApproaches = new();
        const double SupportDamageMargin = 1.15;
        double nextAdvanceSupportReview;
        readonly Dictionary<ZObject, (ZObject Partner, ZObject Target, ZWaypoint Order, double Until)> coordinatedFire = new();
        readonly List<ZObject> expiredCombatOrders = new();
        readonly Dictionary<int, double> nextIdleReview = new();
        readonly Dictionary<int, double> nextTankRally = new();
        (ZObject Unit, ZObject Partner, ZObject Target, ZWaypoint Order, double Until, bool Joined) tankRally;
        (ZObject Target, ZObject First, ZObject Second, ZWaypoint FirstPost, ZWaypoint SecondPost, double Until) tankApproach;

        static double SupportSafetyMargin(double arrival) => 1.75 + Math.Min(1.75, arrival * .20);

        void CoverRetreatingVehicle()
        {
            if (EmergencyAtHome && defenseThreat?.AttackObject == home) return;
            ZObject shooter = null, target = null, withdrawing = null;
            double best = double.PositiveInfinity;
            foreach (var vehicle in units)
            {
                if (vehicle.Kind != ZKind.Vehicle || vehicle.Health > vehicle.MaxHealth * .4) continue;
                foreach (var hostile in enemies)
                {
                    if (!hostile.IsRobot || hostile.Stunned ||
                        (hostile.AttackObject ?? hostile.Leader?.AttackObject) != vehicle &&
                            (sight.HasLimitedInformation || !SalvageOrder(hostile, vehicle, WpMode.Attack)) ||
                        !AlreadyRetreating(vehicle, hostile) ||
                        ZAiGeometry.Distance(vehicle, hostile) > hostile.RangeTo(vehicle) + 60) continue;
                    foreach (var helper in units)
                    {
                        if (helper == vehicle || !AvailableSupportTank(helper) ||
                            !helper.CanAttackObject(hostile) || !SafeShot(helper, hostile) ||
                            !CanCommitAttack(helper, hostile)) continue;
                        double shot = TimeToFire(helper, hostile, Math.Min(best, 8));
                        if (shot >= best || shot >= 8) continue;
                        var (x, y) = helper.WithinAttackRadius(hostile)
                            ? (helper.CenterX, helper.CenterY) : FiringApproach(helper, hostile);
                        if (RouteDamage(helper, x, y, shot + helper.AttackSpeed) >= helper.Health * .35) continue;
                        shooter = helper;
                        target = hostile;
                        withdrawing = vehicle;
                        best = shot;
                    }
                }
            }
            if (shooter != null && Issue(shooter, target, WpMode.Attack, urgent: true,
                reason: "Cover a tank withdrawing from infantry"))
                CommitCoordinatedFire(shooter, withdrawing, target);
        }

        bool AvailableSupportTank(ZObject unit) => IsTankThreat(unit) && unit.Health >= unit.MaxHealth * .45 &&
            !orders.IsReserved(unit.Id) && !HasCommittedFormation(unit) && unit != sortieCrew && !IsFortGuard(unit) &&
            !unit.Stunned && !unit.BehaviorDodging && unit.CanOverwriteWP() && !HasMissionOtherThanCombat(unit) &&
            !ClosingOnProductionFlag(unit) && !WithdrawalInProgress(unit) && !HoldingSalvageOrder(unit) &&
            !HoldingFront(unit) && !ScreenCovers(unit);

        void PlanTankRally()
        {
            if (!AfterOpening && EmergencyAtHome)
            {
                tankRally = default;
                tankApproach = default;
                return;
            }
            if (tankRally.Unit != null)
            {
                var (unit, partner, target, order, until, _) = tankRally;
                if (world.Time < until && Alive(unit) && Alive(partner) && !IsFortGuard(unit) && !IsFortGuard(partner) && enemies.Contains(target) &&
                    unit.Owner == team && partner.Owner == team && MaintainsDefense(unit, order) &&
                    (partner.AttackObject == null || partner.AttackObject == target))
                {
                    bool available = AvailableSupportTank(unit);
                    bool retreating = TryGetActiveWithdrawal(partner, out var pursuer) && pursuer == target;
                    if (retreating)
                    {
                        // Keep the rendezvous while its anchor escapes the same threat. The anchor keeps its retreat.
                        if (available && !target.WithinAttackRadius(unit)) orders.Reserve(unit.Id);
                        return;
                    }
                    bool ready = AvailableSupportTank(partner);
                    if (!ready && !HasMissionOtherThanCombat(partner) &&
                        (partner.Waypoints.Count == 0 || partner.Waypoints[0].refId < 0 || partner.Waypoints[0].refId == target.Id))
                    {
                        // Temporary unavailability does not replace the anchor's objective or end the rendezvous.
                        return;
                    }
                    bool together = ZAiGeometry.DistanceSquared(unit, partner.CenterX, partner.CenterY) <= 100L * 100 &&
                        !world.EngageBarrierBetween(unit.CenterX, unit.CenterY, partner.CenterX, partner.CenterY);
                    if (together && available && ready && TryPairedAttack(unit, partner, target))
                    {
                        tankRally = default;
                        return;
                    }
                    if (together && available && ready &&
                        TryStagingPost(unit, target, 24, out var firstPost, out double firstEta) &&
                        TryStagingPost(partner, target, 24, out var secondPost, out double secondEta) &&
                        Math.Abs(firstEta - secondEta) <= 3 &&
                        StartTankApproach(target, partner, secondPost, unit, firstPost))
                    {
                        tankRally = default;
                        return;
                    }
                    if (ready && !target.WithinAttackRadius(unit) && (unit.Waypoints.Count != 0 || together))
                    {
                        tankRally.Joined |= together;
                        if (available)
                        {
                            orders.Reserve(unit.Id);
                            orders.Reserve(partner.Id);
                        }
                        return;
                    }
                }
                tankRally = default;
            }

            var last = LastMobileOpponent();
            if (tankApproach.Target != null)
            {
                var (target, first, second, firstPost, secondPost, until) = tankApproach;
                if (enemies.Contains(target) && Alive(first) && Alive(second) && !IsFortGuard(first) && !IsFortGuard(second))
                {
                    if (CoverContactInTankPair(first, second, target) || CoverContactInTankPair(second, first, target))
                    {
                        tankApproach = default;
                        return;
                    }
                    if (WithdrawIsolatedPartner(first, second, target) || WithdrawIsolatedPartner(second, first, target))
                    {
                        tankApproach = default;
                        return;
                    }
                }
                if (enemies.Contains(target) && AvailableSupportTank(first) && AvailableSupportTank(second))
                {
                    if ((last == target || ZAiGeometry.Distance(first, second) <= 180) &&
                        TryPairedAttack(first, second, target))
                    {
                        tankApproach = default;
                        return;
                    }
                    if (world.Time < until && MaintainsDefense(first, firstPost) && MaintainsDefense(second, secondPost) &&
                        !target.WithinAttackRadius(first) && !target.WithinAttackRadius(second) &&
                        ThreatAlongMove(first, firstPost.x, firstPost.y) == null &&
                        ThreatAlongMove(second, secondPost.x, secondPost.y) == null)
                    {
                        orders.Reserve(first.Id);
                        orders.Reserve(second.Id);
                        return;
                    }
                }
                tankApproach = default;
            }
            if (level < ZBotDifficulty.Skilled && last == null) return;
            foreach (var unit in units)
            {
                if (!AvailableSupportTank(unit)) continue;
                var target = last ?? unit.AttackObject;
                if (target == null && unit.Waypoints.Count != 0 && unit.Waypoints[0].mode == WpMode.Attack)
                    target = world.Get(unit.Waypoints[0].refId);
                if (target == null && (unit.Waypoints.Count == 0 || unit.Waypoints[0].mode == WpMode.Move))
                {
                    double bestThreat = 0;
                    foreach (var hostile in enemies)
                    {
                        if (!IsTankThreat(hostile) || ZAiGeometry.Distance(unit, hostile) > hostile.RangeTo(unit) + 145 ||
                            !unit.CanAttackObject(hostile)) continue;
                        bool threatensFlag = TankThreatensNearbyFlag(unit, hostile);
                        if (!threatensFlag && !IsClosingOn(unit, hostile)) continue;
                        double score = ZAiCombat.Power(hostile) * (threatensFlag ? 2 : 1) /
                            (1 + ZAiGeometry.Distance(unit, hostile) / 300);
                        if (score <= bestThreat) continue;
                        target = hostile;
                        bestThreat = score;
                    }
                }
                if (target == null || !enemies.Contains(target) || !IsTankThreat(target) ||
                    !unit.CanAttackObject(target) || (unit.AttackObject != null && unit.AttackObject != target) ||
                    last == null && ZAiCombat.Exchange(unit, target, true) > 1.6) continue;

                ZObject anchor = null;
                bool canRally = !nextTankRally.TryGetValue(target.Id, out double retry) || world.Time >= retry;
                double best = last == null ? 11 : 16;
                ZWaypoint rally = default;
                foreach (var partner in units)
                {
                    if (partner == unit || !AvailableSupportTank(partner) || !partner.CanAttackObject(target) ||
                        (partner.AttackObject != null && partner.AttackObject != target) ||
                        ZAiGeometry.Distance(partner, target) > (last == null ? 420 : 580) ||
                        ZAiCombat.Power(unit) + ZAiCombat.Power(partner) < ZAiCombat.Power(target) * 1.4) continue;
                    if ((last != null || ZAiGeometry.Distance(unit, partner) <= 180 ||
                        target.WithinAttackRadius(unit) || target.WithinAttackRadius(partner)) &&
                        TryPairedAttack(unit, partner, target)) return;
                    if (!canRally || target.WithinAttackRadius(unit) || target.WithinAttackRadius(partner)) continue;
                    double dx = partner.CenterX - target.CenterX, dy = partner.CenterY - target.CenterY;
                    double span = Math.Max(1, Math.Sqrt(dx * dx + dy * dy));
                    for (int side = -1; side <= 1; side += 2)
                    {
                        int x = partner.CenterX + (int)((dx * 16 - dy * side * 36) / span);
                        int y = partner.CenterY + (int)((dy * 16 + dx * side * 36) / span);
                        if (InWithdrawalArea(unit, x, y) || ThreatAlongMove(unit, x, y) != null) continue;
                        double travel = SalvageTravel(unit, x, y, before: best);
                        if (travel >= best || RouteDamage(unit, x, y, travel + 1) >= unit.Health * .25) continue;
                        rally = ZWaypoint.Move(x, y);
                        anchor = partner;
                        best = travel;
                    }
                }
                if (anchor != null && (target.Type == "heavy" && IsClosingOn(unit, target) &&
                    IsClosingOn(anchor, target) && unit.PathMode == WpMode.Move ?
                    orders.SendFormationOrder(unit, rally, "Rally before taking the tank fight") :
                    IssueMove(unit, rally.x, rally.y, "Rally before taking the tank fight")))
                {
                    tankRally = (unit, anchor, target, rally, world.Time + best + 2, false);
                    nextTankRally[target.Id] = world.Time + best + 16;
                    if (anchor.Waypoints.Count != 0 && anchor.AttackObject == null)
                        orders.Stop(anchor, null);
                    orders.Reserve(anchor.Id);
                    return;
                }
            }
            if (last != null && LastTankCanBeIntercepted(last)) StageLastTankInterception(last);
        }

        bool TankThreatensNearbyFlag(ZObject unit, ZObject enemy)
        {
            foreach (var flag in world.Flags)
                if (flag.Owner == team && ZAiGeometry.DistanceSquared(unit, flag.CenterX, flag.CenterY) <= 320L * 320 &&
                    FlagThreatArrival(enemy, flag) <= 8) return true;
            return enemy.AttackObject is ZObject ally && world.AreAllied(team, ally.Owner) &&
                ally.Kind == ZKind.Vehicle && enemy.WithinAttackRadius(ally);
        }

        bool CoverContactInTankPair(ZObject exposed, ZObject helper, ZObject target)
        {
            if (exposed.Owner != team || helper.Owner != team || !target.WithinAttackRadius(exposed) ||
                !AvailableSupportTank(helper) || !SafeShot(helper, target)) return false;
            double shot = TimedPairShot(helper, target);
            if (shot >= Math.Min(5, TimeBeforeNeutralized(exposed, target))) return false;
            return Issue(helper, target, WpMode.Attack, urgent: true, reason: "Cover the first tank making contact");
        }

        bool WithdrawIsolatedPartner(ZObject exposed, ZObject helper, ZObject target) =>
            exposed.Owner == team && !orders.IsReserved(exposed.Id) && !exposed.BehaviorDodging &&
            exposed.CanOverwriteWP() && target.WithinAttackRadius(exposed) && !helper.WithinAttackRadius(target) &&
            (target.AttackObject == exposed || ZAiCombat.Exchange(exposed, target, true) < 1) &&
            BackOut(exposed, target, requireEscape: true, anticipate: true);

        bool LastTankCanBeIntercepted(ZObject target)
        {
            if (target.AttackObject is ZObject ally && world.AreAllied(team, ally.Owner)) return true;
            int current = world.GetZoneIndex(target.CenterX, target.CenterY);
            if (current >= 0 && world.AreAllied(team, world.Zones[current].Owner)) return true;
            if (target.Waypoints.Count == 0) return false;
            var order = target.Waypoints[0];
            int destination = world.GetZoneIndex(order.x, order.y);
            return destination >= 0 && world.AreAllied(team, world.Zones[destination].Owner);
        }

        void StageLastTankInterception(ZObject target)
        {
            ZObject first = null, second = null;
            ZWaypoint firstPost = default, secondPost = default;
            double firstEta = 56, secondEta = 56;
            foreach (var unit in units)
            {
                if (!AvailableSupportTank(unit) || !unit.CanAttackObject(target) ||
                    target.WithinAttackRadius(unit) || unit.AttackObject != null ||
                    siegeMoves.TryGetValue(unit, out var siege) && siege.Target == siege.Fort &&
                        MaintainsDefense(unit, siege.Order)) continue;
                if (!TryStagingPost(unit, target, secondEta, out var post, out double eta)) continue;
                if (eta < firstEta)
                {
                    (second, secondPost, secondEta) = (first, firstPost, firstEta);
                    (first, firstPost, firstEta) = (unit, post, eta);
                }
                else (second, secondPost, secondEta) = (unit, post, eta);
            }
            if (second == null) return;
            StartTankApproach(target, first, firstPost, second, secondPost);
        }

        bool TryStagingPost(ZObject unit, ZObject target, double limit, out ZWaypoint post, out double eta)
        {
            double bearing = Math.Atan2(unit.CenterY - target.CenterY, unit.CenterX - target.CenterX);
            double radius = target.RangeTo(unit) + 52;
            post = default;
            eta = limit;
            for (int step = -2; step <= 2; step++)
            {
                double angle = bearing + step * Math.PI / 4;
                int x = target.CenterX + (int)(Math.Cos(angle) * radius);
                int y = target.CenterY + (int)(Math.Sin(angle) * radius);
                if (ThreatAlongMove(unit, x, y) != null || InWithdrawalArea(unit, x, y)) continue;
                double travel = SalvageTravel(unit, x, y, before: eta);
                if (travel >= eta || RouteDamage(unit, x, y, travel + 1) >= unit.Health * .25) continue;
                post = ZWaypoint.Move(x, y);
                eta = travel;
            }
            return eta < limit;
        }

        bool StartTankApproach(ZObject target, ZObject first, ZWaypoint firstPost, ZObject second, ZWaypoint secondPost)
        {
            const string reason = "Close on the enemy tank with support";
            if (world.UseAi2026FormationCommitment &&
                SquaredDistance(firstPost.x, firstPost.y, secondPost.x, secondPost.y) <
                Math.Pow(GroupBlastClearance(target, first, second), 2)) return false;
            if (!CanStage(first, firstPost) || !CanStage(second, secondPost)) return false;
            if (!Stage(first, firstPost) || !Stage(second, secondPost)) return false;
            tankApproach = (target, first, second, firstPost, secondPost, world.Time + 4);
            return true;

            bool CanStage(ZObject unit, ZWaypoint post) => MaintainsDefense(unit, post) ||
                (!RepeatsStoppedApproach(unit, -1, post.x, post.y) && orders.CanSendWaypoint(unit, post, reason));

            bool Stage(ZObject unit, ZWaypoint post)
            {
                if (!MaintainsDefense(unit, post) && !IssueMove(unit, post.x, post.y, reason))
                    return false;
                orders.Reserve(unit.Id);
                return true;
            }
        }

        ZObject LastMobileOpponent()
        {
            if (sight.HasLimitedInformation || world.Zones.Count < 3) return null;
            int held = 0;
            foreach (var zone in world.Zones)
                if (world.AreAllied(team, zone.Owner)) held++;
            if (held * 4 < world.Zones.Count * 3) return null;
            ZObject last = null;
            foreach (var enemy in enemies)
            {
                if (!enemy.IsMobile || !enemy.CanAttack() || enemy.IsMinion || enemy.IsFortDefender) continue;
                if (last != null) return null;
                last = enemy;
            }
            return last != null && IsTankThreat(last) ? last : null;
        }

        bool TryPairedAttack(ZObject unit, ZObject partner, ZObject target)
        {
            if (IsFortGuard(unit) || IsFortGuard(partner) || !SafeShot(unit, target) || !SafeShot(partner, target)) return false;
            double first = TimedPairShot(unit, target), second = TimedPairShot(partner, target);
            if (!double.IsFinite(first) || !double.IsFinite(second) || Math.Abs(first - second) > 3) return false;
            if (!SalvageOrder(partner, target, WpMode.Attack) &&
                !Issue(partner, target, WpMode.Attack, urgent: true, reason: "Engage the tank together")) return false;
            bool flanking = false;
            if (level >= ZBotDifficulty.Skilled && !target.WithinAttackRadius(unit))
            {
                var (anchorX, anchorY) = FiringApproach(partner, target);
                double dx = anchorX - target.CenterX, dy = anchorY - target.CenterY;
                double length = Math.Max(1, Math.Sqrt(dx * dx + dy * dy));
                double range = unit.RangeTo(target) * .85;
                for (int side = -1; side <= 1 && !flanking; side += 2)
                {
                    int x = target.CenterX + (int)(range * (.35 * dx - side * .94 * dy) / length);
                    int y = target.CenterY + (int)(range * (.35 * dy + side * .94 * dx) / length);
                    if (!unit.InPlannedReach(target, x, y, unit.RangeTo(target)) ||
                        world.EngageBarrierBetween(x, y, target.CenterX, target.CenterY) ||
                        unit.LosActive && !world.Sight.ClearFrom(x, y, world.Sight.ExemptOf(unit), target)) continue;
                    double eta = SalvageTravel(unit, x, y, before: 3.5);
                    if (eta < 3.5 && RouteDamage(unit, x, y, eta + unit.AttackSpeed) < unit.Health * .3)
                        flanking = IssueMove(unit, x, y, "Take a covered angle with the leading tank");
                }
            }
            if (flanking || Issue(unit, target, WpMode.Attack, urgent: true, reason: "Engage the tank together") ||
                SalvageOrder(unit, target, WpMode.Attack))
            {
                CommitCoordinatedFire(unit, partner, target);
                CommitCoordinatedFire(partner, unit, target);
                orders.Reserve(unit.Id);
                orders.Reserve(partner.Id);
                return true;
            }
            return false;
        }

        void SupportEngagedTank()
        {
            if (EmergencyAtHome) return;
            foreach (var tank in units)
            {
                if (!IsTankThreat(tank) || IsFortGuard(tank) || tank.Stunned || tank.Health < tank.MaxHealth * .4 ||
                    WithdrawalInProgress(tank)) continue;
                var target = tank.AttackObject;
                if (tank.Waypoints.Count != 0 && tank.Waypoints[0].mode == WpMode.Attack)
                    target = world.Get(tank.Waypoints[0].refId);
                if (target == null || !IsTankThreat(target) || !enemies.Contains(target)) continue;
                double lead = TimeToFire(tank, target, 5);
                if (lead > 5 || !SafeShot(tank, target)) continue;
                foreach (var robot in units)
                {
                    if (!robot.IsRobot || IsFortGuard(robot) || !CanRespondToContact(robot, target) || robot.Health < robot.MaxHealth * .5 ||
                        ZAiGeometry.DistanceSquared(robot, target.CenterX, target.CenterY) > 420L * 420 ||
                        coordinatedFire.ContainsKey(robot) || robot.Minions.Count == 0 &&
                            robot.Damage < target.Damage * .2) continue;
                    if (robot.WithinAttackRadius(target) && robot.AiWeaponWait <= lead + 2 &&
                        CoordinatedTankExchange(tank, robot, target, lead, robot.AiWeaponWait) &&
                        (SalvageOrder(robot, target, WpMode.Attack) ||
                            Issue(robot, target, WpMode.Attack, urgent: true, reason: "Fire with the allied tank")))
                    {
                        CommitCoordinatedFire(robot, tank, target);
                        orders.Reserve(robot.Id);
                        return;
                    }
                    if (level < ZBotDifficulty.Skilled || robot.WithinAttackRadius(target) ||
                        !TrySupportedFiringPost(tank, robot, target, lead, out var post) ||
                        !IssueMove(robot, post.x, post.y, "Advance to fire with the allied tank")) continue;
                    CommitCoordinatedFire(robot, tank, target);
                    return;
                }
            }
        }

        bool TrySupportedFiringPost(ZObject tank, ZObject robot, ZObject target, double lead, out ZWaypoint post)
        {
            post = ZWaypoint.Cleared;
            var (anchorX, anchorY) = FiringApproach(tank, target);
            double bearing = Math.Atan2(anchorY - target.CenterY, anchorX - target.CenterX);
            double radius = robot.RangeTo(target) * .85;
            double best = Math.Min(4, lead + 2.5);
            for (int side = -1; side <= 1; side += 2)
            {
                double angle = bearing + side * Math.PI * .45;
                int x = target.CenterX + (int)(Math.Cos(angle) * radius);
                int y = target.CenterY + (int)(Math.Sin(angle) * radius);
                double travel = SalvageTravel(robot, x, y, before: best);
                if (travel >= best || !robot.InPlannedReach(target, x, y, robot.RangeTo(target)) ||
                    world.EngageBarrierBetween(x, y, target.CenterX, target.CenterY) ||
                    robot.LosActive && !world.Sight.ClearFrom(x, y, world.Sight.ExemptOf(robot), target) ||
                    RouteDamage(robot, x, y, travel + robot.AttackSpeed) >= robot.Health * .35 ||
                    !CoordinatedTankExchange(tank, robot, target, lead, Math.Max(travel, robot.AiWeaponWait))) continue;
                best = travel;
                post = ZWaypoint.Move(x, y);
            }
            return post.mode == WpMode.Move;
        }

        bool CoordinatedTankExchange(ZObject tank, ZObject robot, ZObject target, double lead, double support)
        {
            double exposure = target.WithinAttackRadius(tank) ? 0 :
                Math.Max(0, ZAiGeometry.Distance(tank, target) - target.RangeTo(tank)) /
                    Math.Max(1, tank.AiTravelSpeed + target.AiTravelSpeed);
            double deadline = Math.Min(Math.Max(lead, support) + 5,
                Math.Max(exposure, target.AiWeaponWait) + TimeBeforeNeutralized(tank, target));
            double firstHit = support + ProjectileTime(robot);
            if (firstHit > deadline) return false;
            double damage = HitsBefore(tank, lead + ProjectileTime(tank)) + HitsBefore(robot, firstHit);
            foreach (var member in robot.Minions)
                if (Alive(member) && !member.Stunned && member.CanAttackObject(target) &&
                    ZAiGeometry.DistanceSquared(member, robot.CenterX, robot.CenterY) <= 64L * 64)
                    damage += HitsBefore(member, Math.Max(support, member.AiWeaponWait) + ProjectileTime(member)) * .75;
            return damage >= target.Health * .75;

            double ProjectileTime(ZObject attacker) => attacker.DamageIsMissile ?
                Math.Min(attacker.RangeTo(target), ZAiGeometry.Distance(attacker, target)) / Math.Max(1, attacker.MissileSpeed) : 0;

            double HitsBefore(ZObject attacker, double first) => first > deadline ? 0 :
                ExpectedCombatFirepower(attacker, target) * attacker.AttackSpeed *
                (1 + Math.Floor((deadline - first) / Math.Max(.2, attacker.AttackSpeed)));
        }

        double TimedPairShot(ZObject unit, ZObject target)
        {
            var (x, y) = unit.WithinAttackRadius(target) ? (unit.CenterX, unit.CenterY) : FiringApproach(unit, target);
            double time = TimeToFire(unit, target, 8);
            return time < 8 && RouteDamage(unit, x, y, time + unit.AttackSpeed) < unit.Health * .4
                ? time : double.PositiveInfinity;
        }

        void ReviewIdleUnit(ZObject unit)
        {
            if (unit == fortReserve || unit.AttackObject != null || !unit.CanAttack() || EmergencyAtHome ||
                level != ZBotDifficulty.Zod && enemies.Count == 0 ||
                nextIdleReview.TryGetValue(unit.Id, out double next) && world.Time < next) return;
            nextIdleReview[unit.Id] = world.Time + Math.Max(1, tuning.Tactics * 2);
            ZObject objective = null;
            double best = fortResponseDeadline;
            int bestTerritory = int.MaxValue;
            foreach (var flag in objectives)
            {
                if (flag.Type != "flag" || !world.CanCaptureFlag(team, flag) ||
                    world.AreAllied(team, flag.Owner) || assigned.ContainsKey(flag.Id) ||
                    InitialRush && openingRouteStops.Contains(unit.Id) && pendingRouteStops.Contains(flag.Id) &&
                    world.Flags.Exists(other => other != flag && pendingRouteStops.Contains(other.Id) &&
                        !world.AreAllied(team, other.Owner) && world.CanCaptureFlag(team, other)) ||
                    unit.PathUnreachable(flag) ||
                    InWithdrawalArea(unit, flag.CenterX, flag.CenterY) ||
                    RepeatsStoppedApproach(unit, flag.Id, flag.CenterX, flag.CenterY)) continue;
                int territory = level == ZBotDifficulty.Zod ? 0 : TerritorySteps(unit, flag);
                if (territory > bestTerritory ||
                    !CanReachTerritory(unit, flag, flag.CenterX, flag.CenterY, out double eta) ||
                    eta >= (territory == bestTerritory ? best : fortResponseDeadline) || !CanCompleteFlagRun(unit, flag, eta) ||
                    RouteDamage(unit, flag.CenterX, flag.CenterY, eta + 1) >= unit.Health * .25) continue;
                objective = flag;
                best = eta;
                bestTerritory = territory;
            }
            if (objective != null && Issue(unit, objective, WpMode.Move, reason: "Put an idle unit on a reachable flag")) return;
            TryRedeployIdle(unit);
        }

        void CommitCoordinatedFire(ZObject unit, ZObject partner, ZObject target) =>
            coordinatedFire[unit] = (partner, target, unit.Waypoints[0], world.Time + 4);

        bool HasCoordinatedOrder(ZObject unit) =>
            coordinatedFire.TryGetValue(unit, out var order) && world.Time < order.Until &&
            !IsFortGuard(unit) && !IsFortGuard(order.Partner) &&
            Alive(order.Partner) && world.AreAllied(team, order.Partner.Owner) && !order.Partner.Stunned &&
            Alive(order.Target) && enemies.Contains(order.Target) && unit.CanAttackObject(order.Target) &&
            SafeShot(unit, order.Target) && MaintainsDefense(unit, order.Order) &&
            (order.Partner.AttackObject == order.Target || order.Target.AttackObject == order.Partner ||
                order.Target.AttackObject?.Leader == order.Partner ||
                SalvageOrder(order.Partner, order.Target, WpMode.Attack));

        void ContinueCoordinatedFire()
        {
            if (EmergencyAtHome)
            {
                coordinatedFire.Clear();
                return;
            }
            expiredCombatOrders.Clear();
            foreach (var (unit, order) in coordinatedFire)
            {
                if (!Alive(unit) || unit.Owner != team || unit.Stunned || unit.BehaviorDodging ||
                    !HasCoordinatedOrder(unit))
                {
                    expiredCombatOrders.Add(unit);
                    continue;
                }
                if (order.Order.mode == WpMode.Move && (unit.Waypoints.Count == 0 ||
                    ZAiGeometry.DistanceSquared(unit, order.Order.x, order.Order.y) <= 20L * 20) &&
                    unit.WithinAttackRadius(order.Target) && CanCommitAttack(unit, order.Target) &&
                    Issue(unit, order.Target, WpMode.Attack, reason: "Fire from the crossfire position"))
                {
                    expiredCombatOrders.Add(unit);
                    continue;
                }
                if (order.Order.mode == WpMode.Move && ThreatAlongMove(unit, order.Order.x, order.Order.y) != null ||
                    order.Order.mode == WpMode.Attack && ShouldWithdraw(unit, order.Target) &&
                    !HasFireSupport(unit, order.Target))
                {
                    expiredCombatOrders.Add(unit);
                    continue;
                }
                orders.Reserve(unit.Id);
            }
            foreach (var unit in expiredCombatOrders) coordinatedFire.Remove(unit);
        }

        readonly struct LocalChoice
        {
            internal readonly ZObject Target;
            internal readonly WpMode Mode;
            internal readonly double Score;
            internal readonly string Reason;

            internal LocalChoice(ZObject target, WpMode mode, double score, string reason)
            {
                Target = target;
                Mode = mode;
                Score = score;
                Reason = reason;
            }
        }

        void PlanLocalFlagClaims()
        {
            if (EmergencyAtHome) return;
            ReviewPassingFlagClaims();
            localFlagClaims.Clear();
            foreach (var unit in units)
            {
                if (orders.IsReserved(unit.Id) || unit.Stunned || unit.BehaviorDodging || !unit.CanOverwriteWP() ||
                    HasMissionOtherThanCombat(unit) || HoldingSalvageOrder(unit) || OpeningIdle(unit)) continue;
                if (homeThreatened && defenseCommitments.TryGetValue(unit.Id, out var guard) &&
                    world.Time < guard.Until && guard.Order.mode == WpMode.Attack &&
                    guard.Order.refId == defenseThreat?.Id && MaintainsDefense(unit, guard.Order)) continue;
                int zone = world.GetZoneIndex(unit.CenterX, unit.CenterY);
                var flag = zone >= 0 ? world.Zones[zone].Flag : null;
                if (flag == null || world.AreAllied(team, flag.Owner) || !sight.CanSee(flag.CenterX, flag.CenterY) ||
                    !world.CanCaptureFlag(team, flag) || InWithdrawalArea(unit, flag.CenterX, flag.CenterY)) continue;

                // Clearing a blocking object temporarily puts the local capture second in the queue.
                bool alreadyGoing = GoingToFlag(unit, flag) ||
                    unit.Waypoints.Count > 1 && unit.Waypoints[1].refId == flag.Id &&
                    orders.ClearingFlagApproach(unit, unit.Waypoints[1]);
                if (!alreadyGoing && RepeatsStoppedApproach(unit, flag.Id, flag.CenterX, flag.CenterY)) continue;
                if (!alreadyGoing && (unit == fortReserve && gateReservePriority || unit.AttackObject?.IsUnit == true ||
                    assigned.ContainsKey(flag.Id))) continue;
                if (unit.AttackObject?.IsUnit == true && unit.AttackObject.WithinAttackRadius(unit)) continue;
                double eta = SalvageTravel(unit, flag.CenterX, flag.CenterY, boarding: true);
                if (!CanCompleteFlagRun(unit, flag, eta)) continue;
                if (alreadyGoing)
                {
                    orders.Reserve(unit.Id);
                    continue;
                }
                if (!localFlagClaims.TryGetValue(flag, out var current) || eta < current.Arrival)
                    localFlagClaims[flag] = (unit, eta);
            }

            foreach (var (flag, claim) in localFlagClaims)
            {
                var order = ZWaypoint.Move(flag.CenterX, flag.CenterY);
                order.refId = flag.Id;
                if (!orders.Send(claim.Runner, order, urgent: true, reason: "Capture an available local flag"))
                    continue;
                claim.Runner.Disengage();
                foreach (var member in claim.Runner.Minions) member.Disengage();
            }
        }

        void ReviewPassingFlagClaims()
        {
            foreach (var runner in units)
            {
                if (!AvailableFlagRunner(runner) || runner.Waypoints.Count != 1 ||
                    runner.Waypoints[0].mode != WpMode.Move ||
                    world.Get(runner.Waypoints[0].refId) is not { Type: "flag" } destination ||
                    !world.CanCaptureFlag(team, destination) || ClosingOnProductionFlag(runner)) continue;

                var route = ObjectiveRoute(runner, destination.CenterX, destination.CenterY, boarding: true);
                if (route == null) continue;
                if (TryNearbyFlagStop(runner, destination, route[route.Count - 1].Time)) continue;
                ZObject nearer = null, displaced = null;
                double bestArrival = Math.Min(route[route.Count - 1].Time, fortResponseDeadline);
                foreach (var flag in world.Flags)
                {
                    if (flag == destination || !CanUseFlankFlag(runner, flag) || !sight.CanSee(flag.CenterX, flag.CenterY) ||
                        !RouteCrossesFlag(runner, flag, route) ||
                        FlagImportance(flag) * 1.4 < FlagImportance(destination)) continue;
                    double arrival = SalvageTravel(runner, flag.CenterX, flag.CenterY, boarding: true, before: bestArrival);
                    if (arrival >= bestArrival || CaptureDetourExposesDriver(runner, flag, arrival) ||
                        !CanCompleteFlagRun(runner, flag, arrival) ||
                        RouteDamage(runner, flag.CenterX, flag.CenterY, arrival + 1) >= runner.Health * .3) continue;

                    ZObject assignedRunner = null;
                    if (assigned.TryGetValue(flag.Id, out int claims))
                    {
                        if (claims != 1) continue;
                        foreach (var unit in units)
                            if (GoingToFlag(unit, flag)) { assignedRunner = unit; break; }
                        if (assignedRunner == null || assignedRunner.Waypoints.Count != 1 || !AvailableFlagRunner(assignedRunner) ||
                            SalvageTravel(assignedRunner, flag.CenterX, flag.CenterY, boarding: true, before: arrival + 3) < arrival + 3)
                            continue;
                    }
                    nearer = flag;
                    displaced = assignedRunner;
                    bestArrival = arrival;
                }

                if (nearer == null || !Issue(runner, nearer, WpMode.Move, reason: "Capture a nearer flag on the way")) continue;
                if (displaced == null) continue;
                if (!assigned.ContainsKey(destination.Id) &&
                    CanUseFlankFlag(displaced, destination))
                {
                    double eta = SalvageTravel(displaced, destination.CenterX, destination.CenterY, boarding: true);
                    if (CanCompleteFlagRun(displaced, destination, eta) &&
                        Issue(displaced, destination, WpMode.Move, urgent: true, reason: "Take over the other flag run")) continue;
                }
                orders.Stop(displaced, null);
            }
        }

        bool TryNearbyFlagStop(ZObject runner, ZObject destination, double direct)
        {
            if (level != ZBotDifficulty.Zod || !double.IsFinite(direct)) return false;
            foreach (var flag in world.Flags)
            {
                if (flag == destination || !IsNearbyFlag(runner, flag) || assigned.ContainsKey(flag.Id) ||
                    !CanUseFlankFlag(runner, flag) || !sight.CanSee(flag.CenterX, flag.CenterY)) continue;
                double leg = ZAiGeometry.Distance(flag, destination);
                double distance = ZAiGeometry.Distance(runner, destination);
                double gap = ZAiGeometry.Distance(runner, flag);
                if (gap > 48 && (leg >= distance || gap + leg > distance + 24 ||
                    FlagImportance(flag) * 1.4 < FlagImportance(destination))) continue;
                // Keep the opening race for a factory even before its queue becomes visible.
                if (destination.LinkedObjects.Exists(site => site.IsProducer && !site.Destroyed &&
                    (!AfterOpening || sight.CanSee(site.CenterX, site.CenterY, false) &&
                        site.Building && site.ProductionTimeLeft <= direct + 3))) continue;
                double eta = SalvageTravel(runner, flag.CenterX, flag.CenterY, boarding: true);
                if (!double.IsFinite(eta) || eta >= Math.Min(direct, fortResponseDeadline) ||
                    !CanShiftTerritorialCover(runner, flag, flag.CenterX, flag.CenterY, eta) ||
                    !CanTakeFlagAndExit(runner, flag, eta, out var exit) || exit.mode != WpMode.None) continue;
                // Aim inside the capture footprint on the side facing the original route.
                double fraction = Math.Max(0, 1 - leg / Math.Max(1, distance));
                int Offset(int start, int end, int center, int size) =>
                    Math.Clamp((int)Math.Round(start + (end - start) * fraction) - center, -size / 3, size / 3);
                int x = flag.CenterX + Offset(runner.CenterX, destination.CenterX, flag.CenterX, runner.WidthPix);
                int y = flag.CenterY + Offset(runner.CenterY, destination.CenterY, flag.CenterY, runner.HeightPix);
                if (!Reachable(runner, x, y) || RouteDamage(runner, x, y, eta + .35) > 0) continue;
                var stop = ZWaypoint.Move(x, y);
                stop.refId = flag.Id;
                if (orders.SendDetour(runner, stop, resume: true, reason: "Take a free flag en route")) return true;
            }
            return false;
        }

        bool AvailableFlagRunner(ZObject unit) => CanPlanUnit(unit) && unit.AttackObject == null &&
            unit != fortReserve && unit != sortieCrew && unit != diversionUnit && !siegeCrew.Contains(unit) &&
            !IsFrontCover(unit) && !HasFrontRole(unit) &&
            !WithdrawalInProgress(unit) && !HoldingSalvageOrder(unit);

        bool CaptureDetourExposesDriver(ZObject unit, ZObject flag, double arrival, double limit = .6)
        {
            // A Jeep can lose its driver to infantry even if hull damage leaves the route open.
            if (level == ZBotDifficulty.Zod && unit.Type != "jeep" || !unit.CanBeSnipedFlag || unit.Drivers.Count == 0) return false;
            double exposure = arrival + 9;
            double damage = 0;
            foreach (var guard in enemies)
            {
                if (!guard.CanSnipe || guard.Stunned || !guard.CanAttackObject(unit)) continue;
                double contact = TimeToThreatenPosition(guard, unit, flag.CenterX, flag.CenterY, exposure);
                double duration = exposure - contact;
                damage += guard.AiDriverDamagePerSecond(unit, forecastingOpenLid: true) * Math.Max(0, duration);
                if (damage >= unit.Drivers[0] * limit) return true;
            }
            return false;
        }

        readonly List<(ZObject Flag, double Bound, bool Continuing)> pendingLocalFlags = new();

        static int CompareLocalChoices(LocalChoice left, LocalChoice right)
        {
            int score = right.Score.CompareTo(left.Score);
            return score != 0 ? score : left.Target.Id.CompareTo(right.Target.Id);
        }

        void EvaluateLocalFlag(ZObject unit, ZObject target, bool alreadyGoing)
        {
            double eta = SalvageTravel(unit, target.CenterX, target.CenterY, boarding: true);
            if (eta >= fortResponseDeadline || !CanCompleteFlagRun(unit, target, eta) ||
                level == ZBotDifficulty.Zod && unit.Type == "jeep" && !alreadyGoing &&
                CaptureDetourExposesDriver(unit, target, eta)) return;
            double damage = level >= ZBotDifficulty.Skilled ?
                RouteDamage(unit, target.CenterX, target.CenterY, eta + 1) : 0;
            if (level == ZBotDifficulty.Zod && unit.Kind == ZKind.Vehicle)
            {
                double fire = IncomingSalvageDamage(unit, target.CenterX, target.CenterY);
                double approachingFire = IncomingSalvageDamage(unit,
                    (unit.CenterX + target.CenterX) / 2, (unit.CenterY + target.CenterY) / 2);
                damage = Math.Max(damage, (fire + approachingFire) * Math.Min(6, eta + 3));
                if (damage >= unit.Health * .85) return;
            }
            double score = (2 + RecoveryValue(target, eta) * .10) / (1 + eta / 6) *
                (1 - damage / Math.Max(1, unit.Health));
            // Keep the opening planner's preference when choosing among the remaining safe claims.
            if (InitialRush && world.Time + eta < InitialRushEnd)
                score *= Math.Max(1, OpeningClaimPriority(target));
            if (ExposedFlagRoute(unit, target)) return;
            if (CanRestoreArmor(unit, target)) score *= 1.25;
            localChoices.Add(new LocalChoice(target, WpMode.Move, score * (alreadyGoing ? 1.25 : 1),
                "Capture evaluated against local threats"));
        }

        // A safe, straight road with no incoming damage is an upper bound on this flag's score.
        // Allow for the two-tile boarding adjustment and the final eight pixels of contact.
        double OptimisticFlagTime(ZObject unit, ZObject target, double speed)
        {
            double distance = ZAiGeometry.Distance(unit, target);
            double eta = Math.Max(0, (distance - 96) / (speed * ZConst.ROAD_SPEED) -
                8 / Math.Min(speed, Math.Max(1, unit.AiFormationSpeedLimit)));
            if (unit.IsMoving && unit.Waypoints.Count != 0 && unit.Waypoints[0].x == target.CenterX &&
                unit.Waypoints[0].y == target.CenterY) eta = 0;
            return eta;
        }

        double BestLocalFlagScore(ZObject unit, ZObject target, bool continuing, double speed)
        {
            double eta = OptimisticFlagTime(unit, target, speed);
            double score = (2 + RecoveryValue(target, eta) * .10) / (1 + eta / 6);
            if (InitialRush && world.Time + eta < InitialRushEnd)
                score *= Math.Max(1, OpeningClaimPriority(target));
            if (CanRestoreArmor(unit, target)) score *= 1.25;
            return score * (continuing ? 1.25 : 1);
        }

        bool ChooseLocalAction(ZObject unit, bool micro)
        {
            if (IsFrontCover(unit) || unit == fortReserve || HoldingFront(unit)) return false;
            var current = unit.Waypoints.Count == 0 ? ZWaypoint.Cleared : unit.Waypoints[0];
            if (level == ZBotDifficulty.Noob && (current.mode != WpMode.None || OpeningIdle(unit))) return false;
            localChoices.Clear();
            pendingLocalFlags.Clear();
            double speed = NaturalRushSpeed(unit);

            foreach (var target in objectives)
            {
                if (target.Type != "flag" || world.AreAllied(team, target.Owner) ||
                    !world.CanCaptureFlag(team, target) ||
                    InWithdrawalArea(unit, target.CenterX, target.CenterY)) continue;
                bool alreadyGoing = GoingToFlag(unit, target);
                if (!alreadyGoing && (!ReviewFlagCandidate(unit, target) || assigned.ContainsKey(target.Id) || InitialRush &&
                    (pendingRouteStops.Contains(target.Id) || rushReserved.Contains(target.Id)))) continue;
                pendingLocalFlags.Add((target, BestLocalFlagScore(unit, target, alreadyGoing, speed), alreadyGoing));
            }

            if (unit.CanAttack())
            {
                foreach (var enemy in enemies)
                {
                    if (!enemy.IsUnit || !unit.CanAttackObject(enemy) || !SafeShot(unit, enemy) ||
                        ZAiGeometry.DistanceSquared(unit, enemy.CenterX, enemy.CenterY) >
                            (long)(unit.AttackRadius + 96) * (unit.AttackRadius + 96)) continue;
                    double eta = TimeToFire(unit, enemy, tuning.FightHorizon);
                    if (eta > tuning.FightHorizon || !CanCommitAttack(unit, enemy)) continue;
                    double health = Math.Max(1, enemy.Health);
                    double remaining = health - (level >= ZBotDifficulty.Skilled ? CommittedFire(unit, enemy, eta + .5) : 0);
                    double shotValue = remaining > 0 ? Math.Clamp(unit.Damage / remaining, .1, 1) : 0;
                    double danger = enemy.CanAttackObject(unit) && enemy.WithinAttackRadius(unit)
                        ? Math.Min(3, ZAiCombat.Firepower(enemy) * 5 / Math.Max(1, unit.Health) * 4)
                        : 0;
                    double score = (1.1 + shotValue + danger) / (1 + eta / 3);
                    if (remaining <= 0) score *= .5;
                    else if (CanPressDuel(unit, enemy, eta)) score *= 1.25;
                    if (current.mode == WpMode.Attack && current.refId == enemy.Id) score *= 1.25;
                    localChoices.Add(new LocalChoice(enemy, WpMode.Attack, score, "Choose effective local fire"));
                }
            }

            pendingLocalFlags.Sort((a, b) => a.Bound != b.Bound ?
                b.Bound.CompareTo(a.Bound) : a.Flag.Id.CompareTo(b.Flag.Id));
            int nextFlag = 0;
            // Keep the factory-shot prerequisite: at least one viable local action.
            bool checkFactories = level != ZBotDifficulty.Zod && micro && !homeThreatened && objectives.Exists(site =>
                site.IsProducer && !site.IsFort && HostileSite(site) && unit.WithinAttackRadius(site));
            if (checkFactories)
                while (localChoices.Count == 0 && nextFlag < pendingLocalFlags.Count)
                {
                    var candidate = pendingLocalFlags[nextFlag++];
                    EvaluateLocalFlag(unit, candidate.Flag, candidate.Continuing);
                }
            if (checkFactories && localChoices.Count != 0)
            {
                foreach (var site in objectives)
                {
                    if (!site.IsProducer || site.IsFort || !HostileSite(site) ||
                        !TryFactoryShot(unit, site, out double delay) || world.UnitLimitReached(site.Owner) ||
                        !CanBombardSafely(unit, site)) continue;
                    if (delay < 2.5 && site.Health > unit.Damage) continue;
                    double score = Math.Min(3.2, 1 + delay / 3);
                    localChoices.Add(new LocalChoice(site, WpMode.Attack, score, "Delay production before capture"));
                }
            }

            bool compare = world.DebugDecision != null;
            while (true)
            {
                localChoices.Sort(CompareLocalChoices);
                // Reopen the remaining candidates after any rejected order. A tie still
                // needs an exact score because the lower target ID wins.
                int rank = compare ? 1 : 0;
                if (nextFlag < pendingLocalFlags.Count && (localChoices.Count <= rank ||
                    pendingLocalFlags[nextFlag].Bound >= localChoices[rank].Score))
                {
                    var candidate = pendingLocalFlags[nextFlag++];
                    // Keep the current waypoint and full debug comparisons. Otherwise skip
                    // captures that the same order gates would necessarily reject.
                    if (world.DebugDecision == null && !(current.mode == WpMode.Move && current.refId == candidate.Flag.Id) &&
                        (IsEnemyDedicatedOpeningFlag(candidate.Flag) || !orders.CanConsiderLocalCapture(unit, candidate.Flag)))
                        continue;
                    EvaluateLocalFlag(unit, candidate.Flag, candidate.Continuing);
                    continue;
                }
                if (localChoices.Count == 0) return false;
                var choice = localChoices[0];
                if (compare && localChoices.Count > 1)
                    world.DebugDecision.Invoke(unit, "AI 2026",
                        $"Compare {choice.Mode} #{choice.Target.Id} ({choice.Score:F2}) with " +
                        $"{localChoices[1].Mode} #{localChoices[1].Target.Id} ({localChoices[1].Score:F2})");
                compare = false;
                localChoices.RemoveAt(0);
                if (current.mode == choice.Mode && current.refId == choice.Target.Id) return true;
                if (Issue(unit, choice.Target, choice.Mode, reason: choice.Reason))
                {
                    // A building attack can retain its engagement after a new move is accepted.
                    if (choice.Mode == WpMode.Move && unit.AttackObject?.IsProducer == true)
                    {
                        unit.Disengage();
                        foreach (var member in unit.Minions) member.Disengage();
                    }
                    return true;
                }
            }
        }

        // A newly produced unit cannot break its forced exit to dodge a waiting shooter.
        void CoverImminentFactoryExits()
        {
            if (level != ZBotDifficulty.Zod || EmergencyAtHome || sight.HasLimitedInformation) return;
            foreach (var site in producers)
            {
                if (site.IsFort || !site.Building || site.ProductionTimeLeft > 10 || site.CurUnit == null ||
                    ZBuildLists.IsCannon(site.CurUnit) || !site.GetCreationMovePoint(out int x, out int y)) continue;
                foreach (var enemy in enemies)
                {
                    if (!enemy.IsMobile || !enemy.CanAttack() || enemy.Health * 4L > enemy.MaxHealth ||
                        ZAiGeometry.DistanceSquared(enemy, x, y) > (long)enemy.AttackRadius * enemy.AttackRadius ||
                        world.EngageBarrierBetween(enemy.CenterX, enemy.CenterY, x, y)) continue;
                    ZObject helper = null;
                    double first = site.ProductionTimeLeft;
                    foreach (var unit in units)
                    {
                        if (!IsFinishingTarget(unit, enemy) || !CanPlanUnit(unit) || unit == sortieCrew ||
                            IsFortGuard(unit) || unit == fortReserve || HasCommittedFormation(unit) ||
                            unit.AttackObject != null || WithdrawalInProgress(unit) || HasMissionOtherThanCombat(unit) ||
                            unit.PathMode != WpMode.None && (unit.PathMode != WpMode.Move || unit.Waypoints[0].refId >= 0) ||
                            !unit.CanAttackObject(enemy) || !SafeShot(unit, enemy)) continue;
                        double impact = FinishingImpactUnderFire(unit, enemy, first);
                        if (impact >= first || CommittedFire(unit, enemy, impact) >= enemy.Health) continue;
                        helper = unit;
                        first = impact;
                    }
                    if (helper != null && Issue(helper, enemy, WpMode.Attack, reason: "Clear a lethal threat before the factory exit"))
                        break;
                }
            }
        }

        bool TryRelieveBuildingUnderFire(ZObject unit)
        {
            if (!unit.CanAttack() || unit.PathMode is not (WpMode.None or WpMode.Attack) ||
                unit.PathMode == WpMode.None && unit.AttackObject != null ||
                unit == fortReserve && gateReservePriority) return false;
            ZObject current = unit.PathMode == WpMode.Attack ? world.Get(unit.Waypoints[0].refId) : null;
            ZObject target = null;
            double earliest = double.PositiveInfinity;
            foreach (var enemy in enemies)
            {
                if (current != null && enemy != current || !IsFinishingTarget(unit, enemy) ||
                    !unit.CanAttackObject(enemy) || !SafeShot(unit, enemy)) continue;
                var building = enemy.AttackObject ??
                    (enemy.PathMode == WpMode.Attack ? world.Get(enemy.Waypoints[0].refId) : null);
                bool continuing = current == enemy;
                bool protectingProduction = building != null && building.IsProducer &&
                    world.AreAllied(unit.Owner, building.Owner);
                if (!continuing && !protectingProduction) continue;
                double lossTime = protectingProduction
                    ? building.Health / Math.Max(1, ZAiCombat.Firepower(enemy))
                    : double.PositiveInfinity;
                double impact = FinishingImpactUnderFire(unit, enemy, Math.Min(earliest, lossTime));
                if (impact >= earliest || impact >= lossTime || CommittedFire(unit, enemy, impact) >= enemy.Health)
                    continue;
                earliest = impact;
                target = enemy;
            }
            if (target == null) return false;
            if (target == current)
            {
                orders.Reserve(unit.Id);
                return true;
            }
            var order = new ZWaypoint { mode = WpMode.Attack, refId = target.Id, x = target.CenterX,
                y = target.CenterY, attackTo = true };
            return orders.Send(unit, order, reason: "Stop a wounded attacker damaging allied production");
        }

        double FinishingImpactUnderFire(ZObject unit, ZObject enemy, double deadline)
        {
            double distance = Math.Max(1, ZAiGeometry.Distance(unit, enemy));
            int reach = unit.RangeTo(enemy);
            double approach = unit.WithinAttackRadius(enemy) ? 0 : Math.Clamp((distance - reach + 2) / distance, 0, 1);
            int x = unit.CenterX + (int)((enemy.CenterX - unit.CenterX) * approach);
            int y = unit.CenterY + (int)((enemy.CenterY - unit.CenterY) * approach);
            if (!unit.InPlannedReach(enemy, x, y, reach) ||
                world.EngageBarrierBetween(x, y, enemy.CenterX, enemy.CenterY) ||
                unit.LosActive && !world.Sight.ClearFrom(x, y, world.Sight.ExemptOf(unit), enemy))
                return double.PositiveInfinity;
            double travel = approach > 0 ? SalvageTravel(unit, x, y, before: deadline) : 0;
            if (!double.IsFinite(travel)) return double.PositiveInfinity;
            double distanceAtShot = distance * (1 - approach);
            double impact = Math.Max(travel, unit.AiWeaponWait) +
                (unit.DamageIsMissile ? distanceAtShot / Math.Max(1, unit.MissileSpeed) : 0);
            if (impact >= deadline) return double.PositiveInfinity;
            double damage = EvaluateRouteDamage(unit, x, y, impact, false, out _, out _, oneShotTarget: enemy);
            if (!enemy.Stunned && enemy.CanAttackObject(unit))
            {
                int retaliation = enemy.RangeTo(unit);
                double entry = distance <= retaliation ? 0 :
                    travel * (distance - retaliation) / Math.Max(1, distance - distanceAtShot);
                double first = Math.Max(entry, enemy.AiWeaponWait) + (enemy.DamageIsMissile ?
                    Math.Min(distance, retaliation) / Math.Max(1, enemy.MissileSpeed) : 0);
                if (first <= impact)
                    damage += enemy.Damage * (1 + Math.Floor((impact - first) / Math.Max(.2, enemy.AttackSpeed)));
            }
            return damage < unit.Health * .85 ? impact : double.PositiveInfinity;
        }

        bool TryCaptureAttackedFactory(ZObject unit)
        {
            if (EmergencyAtHome || unit == fortReserve || IsFrontCover(unit) || unit.Waypoints.Count == 0) return false;
            var order = unit.Waypoints[0];
            if (order.mode != WpMode.Attack || world.Get(order.refId) is not { IsProducer: true, IsFort: false } site ||
                world.ZoneOf(site)?.Flag is not ZObject flag || world.AreAllied(team, flag.Owner) ||
                !world.CanCaptureFlag(team, flag) || !CanSecureProductionFlag(unit, flag, out double arrival)) return false;
            if (assigned.ContainsKey(flag.Id))
                foreach (var runner in units)
                {
                    if (runner == unit || runner.Stunned || runner.BehaviorDodging) continue;
                    if (GoingToFlag(runner, flag) &&
                        SalvageTravel(runner, flag.CenterX, flag.CenterY, boarding: true, before: arrival + 1) <= arrival + 1)
                        return false;
                }
            foreach (var runner in units)
            {
                if (runner == unit || runner.Stunned || runner.BehaviorDodging || !runner.CanOverwriteWP() ||
                    orders.IsReserved(runner.Id) || runner == fortReserve || IsFrontCover(runner) ||
                    !SalvageOrder(runner, site, WpMode.Attack) ||
                    !CanSecureProductionFlag(runner, flag, out double otherArrival)) continue;
                if (otherArrival < arrival - .1 || Math.Abs(otherArrival - arrival) <= .1 && runner.Id < unit.Id)
                    return false;
            }
            if (level == ZBotDifficulty.Zod)
            {
                var move = new ZWaypoint { mode = WpMode.Move, refId = flag.Id, x = flag.CenterX, y = flag.CenterY };
                if (!CanMoveToObjective(unit, flag, move.x, move.y, urgent: true) ||
                    !orders.Send(unit, move, urgent: true, reason: "Capture the attacked factory", priorityCapture: true)) return false;
            }
            else if (!Issue(unit, flag, WpMode.Move, reason: "Capture the attacked factory")) return false;
            unit.Disengage();
            foreach (var member in unit.Minions) member.Disengage();
            return true;
        }

        bool CanSecureProductionFlag(ZObject unit, ZObject flag, out double eta)
        {
            eta = double.PositiveInfinity;
            if (InWithdrawalArea(unit, flag.CenterX, flag.CenterY)) return false;
            double horizon = fortResponseDeadline;
            eta = SalvageTravel(unit, flag.CenterX, flag.CenterY, boarding: true, before: horizon);
            return eta < horizon && CanCompleteFlagRun(unit, flag, eta);
        }

        double CaptureSupport(ZObject unit, ZObject flag)
        {
            double power = ZAiCombat.Power(unit) * 1.15;
            foreach (var ally in allies)
            {
                if (ally == unit || ally.Stunned || !ally.CanAttack()) continue;
                int range = ally.AttackRadius;
                if (ZAiGeometry.DistanceSquared(ally, flag.CenterX, flag.CenterY) <= (long)range * range &&
                    !world.EngageBarrierBetween(ally.CenterX, ally.CenterY, flag.CenterX, flag.CenterY))
                    power += ZAiCombat.Power(ally) * .65;
            }
            return power;
        }

        // Compare only like-for-like flag claims, once per tactical review.
        readonly Dictionary<int, (int From, int To, int Review, bool Ready)> pendingSwitch = new();

        bool CompareClaims(ZObject unit, ZObject from, ZObject to, double age)
        {
            if (from == null || to == null || from == to || !world.CanCaptureFlag(team, to) ||
                !sight.CanSee(to.CenterX, to.CenterY) || !sight.CanSee(from.CenterX, from.CenterY) ||
                assigned.ContainsKey(to.Id) || unit.AttackObject != null || unit.BehaviorDodging) return false;

            double Utility(ZObject flag, out double time)
            {
                time = double.PositiveInfinity;
                if (!CanReachTerritory(unit, flag, flag.CenterX, flag.CenterY, out double travel) ||
                    !AssessTerritorialRoute(unit, flag, flag.CenterX, flag.CenterY, out _, out double pressure)) return 0;
                time = Math.Max(travel, world.FlagChangedAt(flag) + world.FlagHoldSec - world.Time);
                return CaptureObjectiveValue(flag, time) / ((1 + .14 * time) * (1 + pressure));
            }

            double current = Utility(from, out double left);
            if (left <= 2 || current <= 0) return false;
            double gain = age < 10 ? 1.40 : age < 20 ? 1.20 : 1.10;
            if (Utility(to, out _) < current * gain) return false;
            pendingSwitch.TryGetValue(unit.Id, out var prior);
            if (prior.Review == flagReview)
                return prior.From == from.Id && prior.To == to.Id && prior.Ready;
            bool ready = prior.Review == flagReview - 1 && prior.From == from.Id && prior.To == to.Id;
            pendingSwitch[unit.Id] = (from.Id, to.Id, flagReview, ready);
            return ready;
        }

        // CaptureRun starts on a new flag order. Account for guaranteed stamina only.
        double ProductionClaimTime(ZObject unit, ZObject flag, double deadline)
        {
            double contact = RushClaimTime(unit, flag, deadline * Math.Max(1, world.S.run_unit_speed));
            if (!double.IsFinite(contact) || unit.ShowDamaged || unit.Behavior != null ||
                world.S.run_unit_speed <= 1 || double.IsFinite(unit.AiFormationSpeedLimit)) return contact;
            double multiplier = world.S.run_unit_speed;
            if (unit.IsRunning && unit.IsMoving)
                return contact + Math.Max(0, contact - unit.Stamina) * (multiplier - 1);
            if (!ZWorld.CaptureRunDeviation || unit.Stamina < .3 || GoingToFlag(unit, flag) && unit.IsMoving)
                return contact;
            double boosted = Math.Min(contact / multiplier, unit.Stamina);
            return contact - boosted * (multiplier - 1);
        }

        bool SafeProductionContact(ZObject unit, ZObject flag, double travel)
        {
            if (CanCompleteFlagRun(unit, flag, travel)) return true;
            if (!CanShiftTerritorialCover(unit, flag, flag.CenterX, flag.CenterY, travel) ||
                RouteDamage(unit, flag.CenterX, flag.CenterY, travel) > 0) return false;
            double contact = Math.Max(travel, world.FlagChangedAt(flag) + world.FlagHoldSec - world.Time) + tuning.Tactics;
            if (ObservedRouteInterception(unit, flag.CenterX, flag.CenterY, true, contact, out _, out _, out _) != null)
                return false;
            foreach (var enemy in enemies)
                if (enemy.IsUnit && enemy.CanAttackObject(unit) &&
                    TimeToThreatenPosition(enemy, unit, flag.CenterX, flag.CenterY, contact) <= contact) return false;
            return true;
        }

        void ReviewTimeCriticalCaptures()
        {
            if (!world.UseAi2026MissionContinuity || level != ZBotDifficulty.Zod || EmergencyAtHome) return;
            foreach (var flag in world.Flags)
            {
                if (flag.Owner == Team.Neutral || world.AreAllied(team, flag.Owner) || !world.CanCaptureFlag(team, flag) ||
                    !sight.CanSee(flag.CenterX, flag.CenterY)) continue;
                double deadline = double.PositiveInfinity;
                foreach (var f in flag.LinkedObjects)
                {
                    if (f.Type != "vehicle_factory" || f.Owner != flag.Owner || !f.Building || f.Destroyed ||
                        !sight.CanSee(f.CenterX, f.CenterY, false) || f.CurUnit is not
                        ("light" or "medium" or "heavy" or "missile_launcher" or ZMTank.Type)) continue;
                    double left = f.ProductionTimeLeft;
                    if (left > 0 && left <= 10) deadline = Math.Min(deadline, left);
                    else if (left > 10 && world.CanInheritProduction(f, team))
                    {
                        foreach (var runner in units)
                            if (GoingToFlag(runner, flag) && !runner.Stunned && !runner.BehaviorDodging &&
                                ZAiGeometry.Distance(runner, flag) < 96 &&
                                CanReachProductionBeforeLoss(runner, flag, f, out _)) orders.Reserve(runner.Id);
                    }
                }
                if (!double.IsFinite(deadline)) continue;
                double hold = world.FlagChangedAt(flag) + world.FlagHoldSec - world.Time;
                deadline = Math.Min(deadline, fortResponseDeadline);
                if (hold >= deadline) continue;
                bool covered = false;
                foreach (var u in units)
                {
                    if (!GoingToFlag(u, flag) || u.Stunned || u.BehaviorDodging) continue;
                    double travel = ProductionClaimTime(u, flag, deadline);
                    if (travel < deadline && SafeProductionContact(u, flag, travel))
                    {
                        covered = true;
                        orders.Reserve(u.Id);
                        break;
                    }
                }
                if (covered) continue;
                ZObject best = null;
                double bestTime = deadline;
                foreach (var unit in units)
                {
                    if (!CanPlanUnit(unit) || GoingToFlag(unit, flag) || HasMissionOtherThanCombat(unit) ||
                        unit == fortReserve || IsFortGuard(unit) || InEngagedFormation(unit) || unit.AttackObject != null ||
                        WithdrawalInProgress(unit) || HoldingSalvageOrder(unit) || ClosingOnProductionFlag(unit) ||
                        ProtectOpeningEquipment(unit) || unit == sortieCrew || unit == bridgeCutUnit) continue;
                    var prior = orders.FlagClaim(unit);
                    if (prior != null && ZAiGeometry.DistanceSquared(unit, prior.CenterX, prior.CenterY) < 48 * 48) continue;
                    double travel = ProductionClaimTime(unit, flag, bestTime);
                    if (travel >= bestTime || !SafeProductionContact(unit, flag, travel)) continue;
                    bestTime = travel;
                    best = unit;
                }
                if (best != null)
                {
                    var order = ZWaypoint.Move(flag.CenterX, flag.CenterY);
                    order.refId = flag.Id;
                    orders.Send(best, order, urgent: true, reason: "Reach a factory before the assigned runner misses production",
                        productionDeadline: true);
                }
            }
        }

        bool CanCompleteFlagRun(ZObject unit, ZObject flag, double travel, bool routeChecked = false,
            bool requireClearWin = false, bool rushClaim = false)
        {
            // A capture run can reach the flag before a walking route reaches its centre.
            if (!requireClearWin && AfterOpening && IsTankThreat(unit) && flag.Owner != Team.Neutral && !world.AreAllied(team, flag.Owner) &&
                double.IsFinite(travel) && flag.LinkedObjects.Exists(site => site.IsProducer && !site.IsFort && Alive(site)))
                travel = Math.Min(travel, ProductionClaimTime(unit, flag, travel));
            if (!double.IsFinite(travel) || !CanShiftTerritorialCover(unit, flag, flag.CenterX, flag.CenterY, travel)) return false;
            // Dedicated rush claims already compare rival arrival and covering fire.
            if (!rushClaim && InitialRush && unit.Type == "jeep" && CaptureDetourExposesDriver(unit, flag, travel, 1)) return false;
            double captureAt = Math.Max(travel, world.FlagChangedAt(flag) + world.FlagHoldSec - world.Time);
            if (ObservedRouteInterception(unit, flag.CenterX, flag.CenterY, true, captureAt + .35,
                    out _, out _, out _) != null) return false;
            if (AfterOpening && CanTakeFlagAndExit(unit, flag, travel, out _, interceptionChecked: true)) return true;
            if (lostTerritory.ContainsKey(flag) && !CanHoldTerritory(unit, flag, flag.CenterX, flag.CenterY, travel)) return false;
            if (ObservedCaptureContested(unit, flag, travel, out _)) return false;
            if (!routeChecked)
            {
                double damage = ObjectivePathDamage(unit, flag.CenterX, flag.CenterY, travel + .5, boarding: true);
                if (damage >= unit.Health * .85) return false;
                bool followingPath = GoingToFlag(unit, flag) && unit.IsMoving && !unit.PathPending;
                int approachX = followingPath ? unit.PathTargetX : flag.CenterX;
                int approachY = followingPath ? unit.PathTargetY : flag.CenterY;
                var routeThreat = ThreatAlongMove(unit, approachX, approachY);
                if (routeThreat != null)
                {
                    double gap = ZAiGeometry.Distance(unit, routeThreat) - routeThreat.RangeTo(unit);
                    double closing = Math.Max(0, routeThreat.AiTravelSpeed) + Math.Max(0, unit.AiTravelSpeed);
                    if (gap <= .5 * routeThreat.RangeTo(unit) + ContactLeadDistance(unit, routeThreat) &&
                        LosesImminentContact(unit, routeThreat, Math.Max(0, gap) / Math.Max(1, closing))) return false;
                }
            }
            flagInterceptors.Clear();
            double horizon = travel + 3;
            double nearPower = 0, enoughToIntercept = -1;
            // Resolve close defenders first. Once enough power can arrive before
            // capture, evaluating distant reinforcements cannot rescue the plan.
            for (int pass = 0; pass < 2; pass++)
            foreach (var guard in enemies)
            {
                if (!guard.IsUnit || guard.Stunned || !guard.CanAttackObject(unit) ||
                    (ZAiGeometry.DistanceSquared(guard, flag.CenterX, flag.CenterY) < 480L * 480) != (pass == 0)) continue;
                if (DepartureOpening(guard, unit, flag, travel) > 0) continue;
                double impact = TimeToThreatenPosition(guard, unit, flag.CenterX, flag.CenterY, horizon, requireApproach: !AfterOpening);
                if (impact >= horizon) continue;
                bool unfavorable = requireClearWin && Engagement(unit, guard, openingAttack: true) < 1.25 ||
                    ShouldWithdraw(unit, guard, ZAiCombat.Exchange(unit, guard, true));
                // No later guard or forecast can postpone this losing contact.
                if (unfavorable && (AfterOpening || impact <= travel + .5)) return false;
                double power = ZAiCombat.Power(guard);
                if (AfterOpening || impact <= travel + .5)
                {
                    if (enoughToIntercept < 0) enoughToIntercept = CaptureSupport(unit, flag);
                    nearPower += power;
                    if (nearPower > enoughToIntercept * 1.000001 + .000001) return false;
                }
                flagInterceptors.Add((impact, power, unfavorable));
            }

            double earliest = double.PositiveInfinity;
            if (ForecastCanBlockAdvance(flag))
            {
                var forecast = ReinforcementsAt(flag);
                if (forecast.LeadThreat != null && forecast.LeadAt <= travel + 7 &&
                    !ForecastAllowsAdvance(unit, flag, travel)) earliest = forecast.LeadAt;
            }
            if (flagInterceptors.Count == 0 && !double.IsFinite(earliest)) return true;
            if (flagInterceptors.Count > 1)
                flagInterceptors.Sort((left, right) => left.Impact.CompareTo(right.Impact));
            double enemyPower = 0;
            if (enoughToIntercept < 0) enoughToIntercept = CaptureSupport(unit, flag);
            foreach (var guard in flagInterceptors)
            {
                enemyPower += guard.Power;
                if (!guard.Unfavorable && enemyPower <= enoughToIntercept) continue;
                earliest = Math.Min(earliest, guard.Impact);
                break;
            }
            if (!double.IsFinite(earliest)) return true;
            if (AfterOpening || earliest <= travel + .5) return false;
            foreach (var site in flag.LinkedObjects)
                if (site.IsProducer && !site.IsFort && !site.Destroyed && HostileSite(site) &&
                    world.CanInheritProduction(site, team) && site.ProductionTimeLeft > travel + .5) return true;
            return false;
        }

        double TimeToThreatenPosition(ZObject threat, ZObject unit, int x, int y, double horizon, bool requireApproach = false) =>
            TimeToThreatenPosition(threat, unit, x, y, horizon, out _, out _, requireApproach);

        double TimeToThreatenPosition(ZObject threat, ZObject unit, int x, int y, double horizon,
            out int fireX, out int fireY, bool requireApproach = false)
        {
            fireX = threat.CenterX;
            fireY = threat.CenterY;
            int range = threat.RangeTo(unit);
            double dx = x - threat.CenterX, dy = y - threat.CenterY;
            double distance = Math.Sqrt(dx * dx + dy * dy);
            double gap = Math.Max(0, distance - range + 4);
            double fastest = Math.Min(threat.AiFormationSpeedLimit, NaturalRushSpeed(threat) * ZConst.ROAD_SPEED);
            if (!threat.IsMobile && distance > range || gap > Math.Max(1, fastest) * horizon)
                return double.PositiveInfinity;
            if (requireApproach && gap > 24)
            {
                contacts.TryGetValue(threat.Id, out var motion);
                if (Math.Max(dx * motion.Vx + dy * motion.Vy, dx * threat.Dx + dy * threat.Dy) <= 0)
                    return double.PositiveInfinity;
            }
            double fraction = threat.IsMobile ? Math.Min(1, gap / Math.Max(1, distance)) : 0;
            fireX += (int)(dx * fraction);
            fireY += (int)(dy * fraction);
            if (world.EngageBarrierBetween(fireX, fireY, x, y) ||
                threat.LosActive && !world.Sight.Clear(fireX, fireY, world.Sight.ExemptOf(threat), x, y, 0))
                return double.PositiveInfinity;
            double travel = fraction > 0 ? SalvageTravel(threat, fireX, fireY, before: horizon) : 0;
            if (requireApproach && travel < horizon && level == ZBotDifficulty.Zod &&
                !sight.HasLimitedInformation && gap > 24)
            {
                // A positive dot product is not an interception. Follow a known flag order
                // until capture unless the unit can fire on the way or has already retargeted.
                var leader = threat.Leader ?? threat;
                if (leader.Waypoints.Count != 0 && leader.Waypoints[0] is { mode: WpMode.Move } order &&
                    world.Get(order.refId) is { Type: "flag" } destination &&
                    !world.AreAllied(leader.Owner, destination.Owner) &&
                    (destination.CenterX != x || destination.CenterY != y))
                {
                    var route = ObjectiveRoute(threat, destination.CenterX, destination.CenterY, boarding: true);
                    if (route != null && !double.IsFinite(RouteTimeWithin(threat, route, x, y, range)))
                    {
                        double capture = RushClaimTime(threat, destination, horizon);
                        if (capture >= horizon) return double.PositiveInfinity;
                        double leg = RouteTimeFrom(threat, destination.CenterX, destination.CenterY, fireX, fireY);
                        if (double.IsFinite(leg))
                        {
                            double via = capture + leg;
                            if (threat.IsRunning && via > threat.Stamina)
                                via += (via - threat.Stamina) * Math.Max(0, world.S.run_unit_speed - 1);
                            travel = Math.Max(travel, via);
                        }
                    }
                }
            }
            return Math.Max(travel, threat.AiWeaponWait) + (threat.DamageIsMissile ?
                Math.Min(distance, range) / Math.Max(1, threat.MissileSpeed) : 0);
        }

        static bool IsTerritorialBuilding(ZObject site) => site.Kind == ZKind.Building && !site.IsFort;

        // Followers keep their formation offsets on approach. Test their corridor as well as the leader's.
        ZObject SquadCannonExposure(ZObject unit, int x, int y, int margin = 8)
        {
            if (unit.Minions.Count == 0) return null;
            List<(int X, int Y, double Time)> route = null;
            foreach (var gun in enemies)
            {
                if (gun.Kind != ZKind.Cannon || gun.Stunned || !Alive(gun) || !gun.CanAttackObject(unit)) continue;
                int range = gun.RangeTo(unit) + margin;
                foreach (var follower in unit.Minions)
                {
                    if (!Alive(follower)) continue;
                    int dx = follower.CenterX - unit.CenterX, dy = follower.CenterY - unit.CenterY;
                    if (dx * dx + dy * dy > 48 * 48) continue;
                    route ??= ObjectiveRoute(unit, x, y);
                    if (route == null) return gun;
                    for (int i = 0; i < route.Count; i++)
                    {
                        var a = route[Math.Max(0, i - 1)];
                        var b = route[i];
                        int steps = Math.Max(1, (Math.Abs(b.X - a.X) + Math.Abs(b.Y - a.Y) + 7) / 8);
                        for (int j = 1; j <= steps; j++)
                        {
                            int px = a.X + dx + (b.X - a.X) * j / steps;
                            int py = a.Y + dy + (b.Y - a.Y) * j / steps;
                            if (ZAiGeometry.DistanceSquared(gun, px, py) <= (long)range * range &&
                                !world.EngageBarrierBetween(gun.CenterX, gun.CenterY, px, py) &&
                                (!gun.LosActive || world.Sight.Clear(gun.CenterX, gun.CenterY,
                                    world.Sight.ExemptOf(gun), px, py, 0))) return gun;
                        }
                    }
                }
            }
            return null;
        }

        bool NeedsGrenadesForDemolition(ZObject unit, ZObject site) =>
            level == ZBotDifficulty.Zod && site.AttackedByExplosives && !unit.HasExplosivesFlag;

        double GrenadeDemolitionTime(ZObject unit, ZObject site, double first)
        {
            int damage = ZHeroBoost.Grenade(world.ThrownGrenadeDamage, unit.Hero);
            int stock = unit.Grenades + (unit.Leader?.Grenades ?? 0);
            if (damage <= 0 || (long)stock * damage < site.Health) return double.PositiveInfinity;
            int throwers = 1;
            foreach (var member in unit.Minions)
                if (Alive(member) && !member.Stunned && member.CanAttackObject(site) &&
                    ZAiGeometry.DistanceSquared(unit, member.CenterX, member.CenterY) <= 48L * 48 &&
                    member.RangeTo(site) >= unit.RangeTo(site)) throwers++;
            double volleys = Math.Ceiling(site.Health / ((double)damage * throwers));
            return first + Math.Min(unit.RangeTo(site), ZAiGeometry.Distance(unit, site)) /
                Math.Max(1, world.S.grenade_missile_speed) + (volleys - 1) * world.S.grenade_attack_speed;
        }

        bool CanBombardSafely(ZObject unit, ZObject site) => CanBombardSafely(unit, site, out _, out _);

        bool CanBombardSafely(ZObject unit, ZObject site, out int fireX, out int fireY)
        {
            bool inRange = unit.WithinAttackRadius(site);
            (fireX, fireY) = inRange ? (unit.CenterX, unit.CenterY) : FiringApproach(unit, site);
            if (!AfterOpening && !CanRaidFactoryDuringRush(unit, site)) return false;
            if (!AfterOpening && level != ZBotDifficulty.Zod) return true;
            if (site.Type == "radar" && (world.EffectiveRadarLoss == OpenZ.Multiplayer.RadarLossRule.Off ||
                !site.ProvidesRadarTo(site.Owner))) return false;
            var flag = world.ZoneOf(site)?.Flag;
            if (flag != null && (world.AreAllied(team, flag.Owner) ||
                world.CanCaptureFlag(team, flag) &&
                CanCompleteFlagRun(unit, flag, SalvageTravel(unit, flag.CenterX, flag.CenterY, boarding: true)))) return false;

            double firstShot;
            if (!inRange && unit.Minions.Count > 0 && ZWorld.ApproachDeviation && world.Pathing?.Enabled == true &&
                unit.PS.level == 0 && world.NearestInRangeSpot(unit, site,
                    Math.Max(8, unit.HeroPlanRadius() - ZObject.LosSpotSlack), out int sx, out int sy, out _))
            {
                (fireX, fireY) = (sx, sy);
                firstShot = Math.Max(unit.AiWeaponWait, SalvageTravel(unit, sx, sy, before: fortResponseDeadline));
            }
            else firstShot = TimeToFire(unit, site, fortResponseDeadline);
            if (!double.IsFinite(firstShot)) return false;
            if (unit.DamageIsMissile && !NeedsGrenadesForDemolition(unit, site))
                firstShot += Math.Min(unit.RangeTo(site), ZAiGeometry.Distance(unit, site)) / Math.Max(1, unit.MissileSpeed);
            double volley = unit.DamageIsMissile ? unit.Damage : unit.Damage * unit.DamageChance;
            foreach (var member in unit.Minions)
                if (Alive(member) && !member.Stunned && member.CanAttackObject(site) &&
                    ZAiGeometry.DistanceSquared(unit, member.CenterX, member.CenterY) <= 48L * 48 &&
                    member.RangeTo(site) >= unit.RangeTo(site))
                    volley += ZAiCombat.Firepower(member) * unit.AttackSpeed;
            double shots = Math.Ceiling(site.Health / Math.Max(1, volley));
            double window = NeedsGrenadesForDemolition(unit, site) ? GrenadeDemolitionTime(unit, site, firstShot) :
                firstShot + Math.Max(0, shots - 1) * Math.Max(.2, unit.AttackSpeed);
            if (volley <= 0 || window >= fortResponseDeadline || !AfterOpening && window > 30) return false;
            if (RouteDamage(unit, fireX, fireY, firstShot) > 0 ||
                !inRange && SquadCannonExposure(unit, fireX, fireY, margin: 0) != null) return false;
            // Distinguish immediate danger from a mobile guard actually approaching the siege.
            double immediate = firstShot + tuning.Tactics + HalfTurnTime(unit) + TurnSafetyMargin;
            bool reviewApproaches = level == ZBotDifficulty.Zod && site.IsProducer && inRange &&
                IsTankThreat(unit) && immediate < window && world.UseAi2026ObservedApproaches &&
                !sight.HasLimitedInformation;
            foreach (var guard in enemies)
            {
                if (!guard.IsUnit || guard.Stunned || !guard.CanAttackObject(unit)) continue;
                bool targeting = guard.AttackObject == unit || !sight.HasLimitedInformation &&
                    guard.PathMode is WpMode.Attack or WpMode.Agro && guard.Waypoints[0].refId == unit.Id;
                bool needsApproach = reviewApproaches && guard.IsMobile && !targeting;
                double safetyWindow = needsApproach ? immediate : window;
                if (TimeToThreatenPosition(guard, unit, fireX, fireY, safetyWindow) <= safetyWindow ||
                    level == ZBotDifficulty.Zod && targeting && guard.IsMobile &&
                    AlternativeFiringTime(guard, unit, window, out _, out _) <= window ||
                    needsApproach && ObservedApproachArrival(guard, unit, out _, includeTerritory: false) <= window)
                    return false;
            }

            if (flag != null)
                foreach (var runner in units)
                    if (GoingToFlag(runner, flag) && CanSecureProductionFlag(runner, flag, out double eta) && eta < window)
                        return false;
            return true;
        }

        bool CanRaidFactoryDuringRush(ZObject unit, ZObject site)
        {
            var flag = world.ZoneOf(site)?.Flag;
            if (flag == null) return true;
            if (world.AreAllied(team, flag.Owner) ||
                world.CanCaptureFlag(team, flag) && CanSecureProductionFlag(unit, flag, out _)) return false;

            double firstShot = TimeToFire(unit, site, 30);
            if (!double.IsFinite(firstShot)) return false;
            if (unit.DamageIsMissile && !NeedsGrenadesForDemolition(unit, site))
                firstShot += Math.Min(unit.RangeTo(site), ZAiGeometry.Distance(unit, site)) / Math.Max(1, unit.MissileSpeed);
            double shots = Math.Ceiling((level == ZBotDifficulty.Zod ? site.Health : Math.Min(site.Health, site.MaxHealth * .25)) /
                Math.Max(1, unit.DamageIsMissile ? unit.Damage : unit.Damage * unit.DamageChance));
            double window = NeedsGrenadesForDemolition(unit, site) ? GrenadeDemolitionTime(unit, site, firstShot) :
                firstShot + Math.Max(0, shots - 1) * Math.Max(.2, unit.AttackSpeed);
            if (window > 30) return false;
            var (fireX, fireY) = unit.WithinAttackRadius(site) ? (unit.CenterX, unit.CenterY) : FiringApproach(unit, site);
            if (RouteDamage(unit, fireX, fireY, firstShot) +
                IncomingSalvageDamage(unit, fireX, fireY) * (window - firstShot) >= unit.Health * .65) return false;

            foreach (var guard in enemies)
            {
                if (!guard.IsUnit || guard.Stunned || !world.AreAllied(guard.Owner, site.Owner) ||
                    !guard.CanAttackObject(unit) || guard.AiWeaponWait > window) continue;
                int range = guard.RangeTo(unit);
                if (ZAiGeometry.DistanceSquared(guard, flag.CenterX, flag.CenterY) > (long)range * range ||
                    world.EngageBarrierBetween(guard.CenterX, guard.CenterY, flag.CenterX, flag.CenterY) ||
                    guard.LosActive && !world.Sight.Clear(guard.CenterX, guard.CenterY, world.Sight.ExemptOf(guard),
                        flag.CenterX, flag.CenterY, 0) || CommittedFire(unit, guard, window) >= guard.Health) continue;
                bool viableCapture = false;
                foreach (var runner in units)
                    if (GoingToFlag(runner, flag) && CanSecureProductionFlag(runner, flag, out double eta) && eta < window)
                    {
                        viableCapture = true;
                        break;
                    }
                return !viableCapture;
            }
            return false;
        }

        double AlternativeFiringTime(ZObject shooter, ZObject target, double horizon, out int x, out int y)
        {
            x = shooter.CenterX;
            y = shooter.CenterY;
            int range = shooter.RangeTo(target) - CounterattackRangeMargin;
            if (range <= 0 || shooter.AiWeaponWait >= horizon ||
                ZAiGeometry.Distance(shooter, target) > range + horizon * NaturalRushSpeed(shooter) * ZConst.ROAD_SPEED ||
                !world.NearestInRangeSpot(shooter, target, range, out x, out y, out _) ||
                world.EngageBarrierBetween(x, y, target.CenterX, target.CenterY)) return double.PositiveInfinity;
            return Math.Max(shooter.AiWeaponWait, SalvageTravel(shooter, x, y, before: horizon));
        }

        double TimeToFire(ZObject unit, ZObject target, double horizon, bool allowFinishingApproach = false, int rangeMargin = 12)
        {
            double control = StandoffControlTime(unit, target);
            if (double.IsFinite(control)) return control;
            bool inRange = unit.WithinAttackRadius(target);
            if (!inRange && !allowFinishingApproach && UnsupportedRobotChase(unit, target)) return double.PositiveInfinity;

            var (x, y) = inRange ? (unit.CenterX, unit.CenterY) : FiringApproach(unit, target, rangeMargin);
            int tx = target.CenterX, ty = target.CenterY;
            bool Blocked() => world.EngageBarrierBetween(x, y, tx, ty) ||
                unit.LosActive && !world.Sight.Clear(x, y, world.Sight.ExemptOf(unit), tx, ty, 0);
            double arrival;
            if (level == ZBotDifficulty.Zod && target.Type == ZFlameTank.Type &&
                contacts.TryGetValue(target.Id, out var motion) &&
                (tx - unit.CenterX) * motion.Vx + (ty - unit.CenterY) * motion.Vy > 0)
            {
                // This first arrival determines the predicted target position, even beyond the horizon.
                arrival = inRange ? 0 : SalvageTravel(unit, x, y);
                double prediction = Math.Min(ApproachHorizon, horizon);
                int goalX = Math.Clamp(tx + (int)(motion.Vx * prediction), 0, world.Map.WidthPix - 1);
                int goalY = Math.Clamp(ty + (int)(motion.Vy * prediction), 0, world.Map.HeightPix - 1);
                var retreat = ObjectiveRoute(target, goalX, goalY);
                if (retreat != null)
                {
                    int segment = 0;
                    double shot = Math.Max(arrival, unit.AiWeaponWait);
                    (tx, ty) = SampleObjectiveRoute(retreat, shot, ref segment);
                    if (!inRange)
                    {
                        (x, y) = FiringApproach(unit, tx, ty, unit.RangeTo(target) - rangeMargin);
                        arrival = SalvageTravel(unit, x, y);
                        segment = 0;
                        (tx, ty) = SampleObjectiveRoute(retreat, Math.Max(arrival, unit.AiWeaponWait), ref segment);
                    }
                    double dx = tx - x, dy = ty - y;
                    int reach = unit.RangeTo(target);
                    if (dx * dx + dy * dy > (double)reach * reach) return double.PositiveInfinity;
                }
                if (inRange && tx == target.CenterX && ty == target.CenterY) return unit.AiWeaponWait;
                if (Blocked()) return double.PositiveInfinity;
            }
            else
            {
                if (inRange) return unit.AiWeaponWait;
                if (Blocked()) return double.PositiveInfinity;
                // SalvageTravel uses a strict cutoff. Preserve shots arriving exactly at the horizon.
                arrival = SalvageTravel(unit, x, y, before: horizon + ZConst.TICK);
            }
            return arrival > horizon ? double.PositiveInfinity : Math.Max(arrival, unit.AiWeaponWait);
        }

        static (int X, int Y) FiringApproach(ZObject unit, int x, int y, int range)
        {
            double dx = x - unit.CenterX, dy = y - unit.CenterY;
            double distance = Math.Max(1, Math.Sqrt(dx * dx + dy * dy));
            double approach = Math.Clamp((distance - range) / distance, 0, 1);
            return (unit.CenterX + (int)(dx * approach), unit.CenterY + (int)(dy * approach));
        }

        static (int X, int Y) FiringApproach(ZObject unit, ZObject target, int rangeMargin = 12) =>
            FiringApproach(unit, target.CenterX, target.CenterY, unit.RangeTo(target) - rangeMargin);

        double RouteDamage(ZObject unit, int x, int y, double duration) =>
            EvaluateRouteDamage(unit, x, y, duration, false, out _, out _);

        ZObject ThreatAlongMove(ZObject unit, int x, int y, bool includeFixed = true, bool considerLethalRisk = false,
            bool reviewingWithdrawal = false)
        {
            if (tuning.WithdrawalChance <= 0 || !unit.CanAttack()) return null;
            var route = ObjectiveExposureRoute(unit, x, y);
            if (route == null || route.Count < 2) return null;
            ZObject threat = null;
            double earliest = double.PositiveInfinity;
            foreach (var enemy in enemies)
            {
                if (!enemy.IsUnit || !includeFixed && !enemy.IsMobile || enemy.Stunned ||
                    !enemy.CanAttackObject(unit)) continue;
                // A fixed gun cannot chase a withdrawing unit. Overlapping approach margins
                // must not bounce a safe exit from one gun to the other.
                double range = enemy.RangeTo(unit);
                double reach = reviewingWithdrawal && enemy.Kind == ZKind.Cannon ?
                    Math.Min(1.5 * range, range + unit.WidthPix * .5 + unit.AiTravelSpeed * tuning.Tactics) :
                    1.5 * range;
                for (int i = 1; i < route.Count && route[i - 1].Time < earliest; i++)
                {
                    var from = route[i - 1];
                    var to = route[i];
                    double dx = to.X - from.X, dy = to.Y - from.Y;
                    double lengthSquared = dx * dx + dy * dy;
                    double ex = enemy.CenterX - from.X, ey = enemy.CenterY - from.Y;
                    double projection = ex * dx + ey * dy;
                    if (projection <= 0) continue;
                    double step = Math.Min(1, projection / lengthSquared);
                    double gapX = ex - dx * step, gapY = ey - dy * step;
                    if (gapX * gapX + gapY * gapY > reach * reach) continue;
                    double startGap = ex * ex + ey * ey - reach * reach;
                    double entry = startGap <= 0 ? 0 :
                        startGap / (projection + Math.Sqrt(Math.Max(0, projection * projection - lengthSquared * startGap)));
                    double contact = from.Time + entry * (to.Time - from.Time);
                    if (entry > 1 || contact >= earliest) continue;
                    int px = from.X + (int)(dx * step), py = from.Y + (int)(dy * step);
                    if (world.EngageBarrierBetween(enemy.CenterX, enemy.CenterY, px, py) ||
                        enemy.LosActive && !world.Sight.Clear(enemy.CenterX, enemy.CenterY, world.Sight.ExemptOf(enemy), px, py, 0)) continue;
                    if (!(considerLethalRisk && enemy.Damage >= unit.Health * .65) && !UnfavorableApproach(unit, enemy) &&
                        (enemy.Type != ZFlameTank.Type || HasFireSupport(unit, enemy) || !LosesImminentContact(unit, enemy, contact))) continue;
                    earliest = contact;
                    threat = enemy;
                    break;
                }
            }
            return threat;
        }

        bool UnfavorableApproach(ZObject unit, ZObject enemy)
        {
            if (ShouldWithdraw(unit, enemy, Engagement(unit, enemy, openingAttack: true))) return true;
            if (!KnowsDuel(unit, enemy)) return false;
            if (level < ZBotDifficulty.Skilled || !CanUseCombatTables || !MatchesFreshReference(unit) ||
                !MatchesFreshReference(enemy) || HasFireSupport(unit, enemy)) return false;
            // Both tested surfaces agree. A road crossing can otherwise invalidate a single-terrain reference.
            int own = DuelUnitIndex(unit), hostile = DuelUnitIndex(enemy);
            return world.Map.ClassAt(unit.CenterX >> 4, unit.CenterY >> 4) <= ZClass.Road &&
                world.Map.ClassAt(enemy.CenterX >> 4, enemy.CenterY >> 4) <= ZClass.Road &&
                LosesFrontalReference(0) && LosesFrontalReference(1);

            bool LosesFrontalReference(int terrain)
            {
                int result = ZAi2026CombatTables.Solo(terrain, own, hostile, hitAndRun: false);
                return result != ZAi2026CombatTables.Missing && (result & 15) <= 1 && (result >> 4) >= 9;
            }
        }

        bool AvoidOverrunningContact(ZObject unit)
        {
            if (!unit.CanAttack() || unit == fortReserve || HasMissionOtherThanCombat(unit) ||
                unit.PathMode == WpMode.Move && world.Get(unit.Waypoints[0].refId)?.Type == "flag") return false;
            ZObject threat = null;
            double arrival = double.PositiveInfinity;
            foreach (var enemy in enemies)
            {
                if (!enemy.IsMobile || enemy.Stunned || !IsTankThreat(enemy) || !enemy.CanAttackObject(unit)) continue;
                double gap = ZAiGeometry.Distance(unit, enemy) - enemy.RangeTo(unit);
                if (gap <= 0 || gap > Math.Min(enemy.RangeTo(unit) * .5, ContactLeadDistance(unit, enemy))) continue;
                double eta = TimeToThreatenPosition(enemy, unit, unit.CenterX, unit.CenterY, arrival);
                if (eta >= arrival || !AnticipatesContact(unit, enemy) || AlreadyRetreating(unit, enemy) ||
                    !LosesImminentContact(unit, enemy, eta) ||
                    world.EngageBarrierBetween(enemy.CenterX, enemy.CenterY, unit.CenterX, unit.CenterY)) continue;
                threat = enemy;
                arrival = eta;
            }
            if (threat == null) return false;

            double deadline = arrival + TimeBeforeNeutralized(unit, threat);
            double coveringDamage = 0;
            foreach (var ally in allies)
            {
                if (!ProvidesFireSupport(ally, unit, threat) || !ally.WithinAttackRadius(threat)) continue;
                double shot = ally.AiWeaponWait + (ally.DamageIsMissile ?
                    ZAiGeometry.Distance(ally, threat) / Math.Max(1, ally.MissileSpeed) : 0);
                coveringDamage += ReliefDamage(ally, threat, shot, ExpectedCombatFirepower(ally, threat), deadline);
                if (coveringDamage >= threat.Health * SupportDamageMargin) return false;
            }
            if (BackOut(unit, threat, requireEscape: true, anticipate: true)) return true;
            if (unit.WithinAttackRadius(threat) && CanStandAndFight(unit, threat)) return false;
            // A stationary unit is safe only while the enemy remains outside firing range.
            if (unit.PathMode == WpMode.None && IsClosingOn(unit, threat) &&
                arrival <= Math.Max(2, HalfTurnTime(unit) + TurnSafetyMargin))
                return TryRetreat(unit, threat, allowCover: true, anticipate: true, reduceExposure: true);
            if (unit.PathMode != WpMode.None && !orders.Stop(unit, unit.AttackObject)) return false;
            RecordRouteHold(unit, "blocked_fire", threat, tuning.Tactics * 2);
            orders.Reserve(unit.Id);
            world.DebugDecision?.Invoke(unit, "AI 2026", "Hold outside a stronger approaching tank's fire");
            return true;
        }

        bool IsClosingOn(ZObject unit, ZObject threat)
        {
            if (threat.AttackObject == unit || threat.AttackObject?.Leader == unit ||
                !sight.HasLimitedInformation && threat.Waypoints.Count != 0 &&
                threat.Waypoints[0].refId == unit.Id) return true;
            return ObservedClosingMotion(unit, threat);
        }

        bool ObservedClosingMotion(ZObject unit, ZObject threat)
        {
            if (!contacts.TryGetValue(threat.Id, out var contact)) return false;
            double dx = unit.CenterX - threat.CenterX, dy = unit.CenterY - threat.CenterY;
            return dx * contact.Vx + dy * contact.Vy > Math.Sqrt(dx * dx + dy * dy) * 2;
        }

        bool WithdrawalInProgress(ZObject unit) =>
            coveredRegroups.TryGetValue(unit, out var regroup) && world.Time < regroup.Until &&
            TryGetActiveWithdrawal(unit, out _) ||
            withdrawals.TryGetValue(unit.Id, out var withdrawal) && world.Time < withdrawal.Since + withdrawal.Delay &&
            world.Get(withdrawal.Enemy) is ZObject threat && Alive(threat) && enemies.Contains(threat) &&
            AlreadyRetreating(unit, threat);

        // A friendly shell aimed at one rock can also remove neighbouring cover.
        bool LosingBlastCover(ZObject unit, ZObject enemy)
        {
            bool Imminent(ZMissile shot) => shot.explodeTime <= world.Time + tuning.Tactics + ZElectro.Seconds(ZElectro.WindupTicks) &&
                shot.team != Team.Neutral && world.AreAllied(unit.Owner, shot.team);
            foreach (var shot in world.PendingMissiles)
                if (Imminent(shot)) return Opens(unit, enemy) && Opens(enemy, unit);
            return false;

            bool Opens(ZObject from, ZObject to)
            {
                foreach (var (x, y) in ZPathFinder.WalkTiles(from.CenterX >> 4, from.CenterY >> 4,
                    to.CenterX >> 4, to.CenterY >> 4, world.Map.width, world.Map.height))
                {
                    if (!world.Path.HasDestroyableBarrier(x, y)) continue;
                    bool found = false;
                    foreach (var rock in world.Objects)
                    {
                        if (rock.Destroyed || !rock.IsDestroyableImpass || !rock.CausesImpassAtCoord(x << 4, y << 4)) continue;
                        if (rock.Type != "rock" || rock.Owner != Team.Neutral) return false;
                        found = true;
                        int hp = rock.Health;
                        foreach (var shot in world.PendingMissiles)
                            if (Imminent(shot) && (shot.onlyId < 0 || shot.onlyId == rock.Id) &&
                                !world.PlatformBlastOff(shot, rock) && !world.BoxBlastOff(shot, rock))
                                hp -= world.TestingProjectileDamage(shot, rock, 0, 0);
                        if (hp > 0) return false;
                    }
                    if (!found) return false;
                }
                return true;
            }
        }

        // A charged weapon can immobilize an unsupported attacker beyond its own range.
        bool BoltBeforeReturnFire(ZObject unit, ZObject enemy)
        {
            if (!unit.CanBeStunned() || ZElectro.StunTicks <= 0 ||
                ZElectro.StunGraceTicks > 0 && unit.StunCount > 0 ||
                enemy.AttackObject != null && enemy.AttackObject != unit && enemy.WithinAttackRadius(enemy.AttackObject)) return false;
            if (world.EngageBarrierBetween(enemy.CenterX, enemy.CenterY, unit.CenterX, unit.CenterY))
            {
                // Leaving the last covered tile can start a charge before the next tactical review.
                int x = unit.CenterX + (int)Math.Round(unit.Dx * tuning.Tactics);
                int y = unit.CenterY + (int)Math.Round(unit.Dy * tuning.Tactics);
                bool leaving = IsolationPointOnMap(x, y) && !world.EngageBarrierBetween(enemy.CenterX, enemy.CenterY, x, y) &&
                    world.Path.DirectPathPossible(unit.CenterX, unit.CenterY, x, y, unit.IsRobot, false);
                if (!leaving && !LosingBlastCover(unit, enemy)) return false;
            }
            double distance = ZAiGeometry.Distance(unit, enemy);
            double sprint = Math.Max(1, unit.MoveSpeed * world.S.run_unit_speed * ZConst.ROAD_SPEED);
            double entry = Math.Max(0, distance - enemy.RangeTo(unit)) / sprint;
            double ready = enemy.ElPhase == ElectroPhase.Recharging
                ? ZElectro.Seconds(Math.Max(0, enemy.ElReadyTick - world.TickIndex)) : 0;
            double charge = enemy.ElPhase == ElectroPhase.Windup
                ? ZElectro.Seconds(Math.Max(0, enemy.ElReleaseTick - world.TickIndex)) : ZElectro.Seconds(ZElectro.WindupTicks);
            return Math.Max(ready, entry) + charge < (distance - unit.RangeTo(enemy)) / sprint;
        }

        // A follower on the same attack can reach the stun arc before the squad leader.
        bool ExposedElectroFollower(ZObject leader, ZObject enemy)
        {
            if (leader.Minions.Count == 0 || leader.PathMode is not (WpMode.Attack or WpMode.Agro) ||
                leader.Waypoints[0].refId != enemy.Id) return false;
            foreach (var mate in leader.Minions)
            {
                if (mate == null || !Alive(mate) || mate.Owner != team || mate.Stunned || !mate.CanMove ||
                    mate.SquadReturning || mate.SquadErrand != null || mate.PathMode is not (WpMode.Attack or WpMode.Agro) ||
                    mate.Waypoints[0].refId != enemy.Id || mate.Waypoints[0].humanOrder ||
                    !enemy.CanAttackObject(mate) || mate.WithinAttackRadius(enemy) ||
                    (enemy.CenterX - mate.CenterX) * mate.Dx + (enemy.CenterY - mate.CenterY) * mate.Dy <= 0) continue;
                int reach = enemy.RangeTo(mate), advantage = reach - mate.RangeTo(enemy);
                if (advantage > 0 && ZAiGeometry.DistanceSquared(mate, enemy.CenterX, enemy.CenterY) <=
                    (reach + advantage) * (reach + advantage) && BoltBeforeReturnFire(mate, enemy)) return true;
            }
            return false;
        }

        // Review ranged threats before an unsupported approach enters their firing arc.
        void ReviewLauncherApproaches()
        {
            if (level != ZBotDifficulty.Zod || EmergencyAtHome) return;
            foreach (var launcher in enemies)
            {
                bool electric = launcher.IsElectroWeapon && ZWorld.ElectrobotDeviation;
                if ((!electric && launcher.Type != "missile_launcher") || launcher.Stunned || !launcher.CanAttack() ||
                    !sight.CanSee(launcher.CenterX, launcher.CenterY)) continue;
                foreach (var unit in units)
                {
                    if ((!electric && unit.Health > launcher.Damage) || !unit.CanMove || unit.IsMinion ||
                        !unit.IsRobot && !IsTankThreat(unit) || unit.Stunned || unit.PathInBuildingStage ||
                        unit.Waypoints.Count > 0 && (unit.PathMode is not (WpMode.Attack or WpMode.Agro or WpMode.Move) ||
                            unit.Waypoints[0].humanOrder || world.Get(unit.Waypoints[0].refId)?.Type == "flag")) continue;
                    if (electric && unit.PathMode == WpMode.Move && TryGetActiveWithdrawal(unit, out var from) &&
                        from == launcher && !unit.WithinAttackRadius(launcher) && !HasFireSupport(unit, launcher) &&
                        (unit.CenterX - launcher.CenterX) * unit.Dx + (unit.CenterY - launcher.CenterY) * unit.Dy > 0 &&
                        BoltBeforeReturnFire(unit, launcher))
                    {
                        orders.Reserve(unit.Id);
                        continue;
                    }
                    int reach = launcher.RangeTo(unit), advantage = reach - unit.RangeTo(launcher);
                    bool exposedMate = electric && ExposedElectroFollower(unit, launcher);
                    if (advantage <= 0 || !launcher.CanAttackObject(unit) || unit.WithinAttackRadius(launcher) ||
                        !exposedMate && (ZAiGeometry.DistanceSquared(unit, launcher.CenterX, launcher.CenterY) >
                            (reach + advantage) * (reach + advantage) || electric && !BoltBeforeReturnFire(unit, launcher)) ||
                        !CanPlanUnit(unit) || IsFortGuard(unit) ||
                        unit == sortieCrew || approvedFortRush.Contains(unit.Id) || WithdrawalInProgress(unit) ||
                        HasFireSupport(unit, launcher) || synchronizedAttacks.Exists(a => a.Lanes.Exists(l => l.Unit == unit)) ||
                        !exposedMate && !IsClosingOn(unit, launcher) && !launcher.WithinAttackRadius(unit) &&
                        (launcher.CenterX - unit.CenterX) * unit.Dx + (launcher.CenterY - unit.CenterY) * unit.Dy <= 0) continue;
                    if (TryRetreat(unit, launcher, true, requireEscape: true, anticipate: true) ||
                        DirectLauncherExit(unit, launcher) ||
                        unit.Waypoints.Count != 0 && !launcher.WithinAttackRadius(unit) &&
                        !IsClosingOn(unit, launcher) && (launcher.CenterX - unit.CenterX) * launcher.Dx +
                            (launcher.CenterY - unit.CenterY) * launcher.Dy >= 0 &&
                        (launcher.CenterX - unit.CenterX) * unit.Dx + (launcher.CenterY - unit.CenterY) * unit.Dy > 0 &&
                        orders.Stop(unit, launcher))
                    {
                        if (electric && hitAndRunAssignments.TryGetValue(unit.Id, out var attack) && attack.Target == launcher.Id)
                        {
                            hitAndRunAssignments.Remove(unit.Id);
                            unit.SetNativeHitAndRunTarget(null);
                        }
                        orders.Reserve(unit.Id);
                    }
                }
            }
        }

        bool DirectLauncherExit(ZObject unit, ZObject launcher)
        {
            double dx = unit.CenterX - launcher.CenterX, dy = unit.CenterY - launcher.CenterY;
            double length = Math.Sqrt(dx * dx + dy * dy);
            if (length == 0) return false;
            for (int step = 92; step >= 23; step /= 2)
            {
                int x = unit.CenterX + (int)Math.Round(step * dx / length);
                int y = unit.CenterY + (int)Math.Round(step * dy / length);
                int reach = launcher.RangeTo(unit);
                if (!IsolationPointOnMap(x, y) || ZAiGeometry.DistanceSquared(launcher, x, y) <= reach * reach ||
                    !world.Path.DirectPathPossible(unit.CenterX, unit.CenterY, x, y, unit.IsRobot, false)) continue;
                bool safe = true;
                foreach (var other in enemies)
                {
                    if (other == launcher || other.Stunned || other.Damage < unit.Health || !other.CanAttackObject(unit)) continue;
                    if ((x - unit.CenterX) * (other.CenterX - unit.CenterX) +
                        (y - unit.CenterY) * (other.CenterY - unit.CenterY) > 0 &&
                        ZAiGeometry.Distance(unit, other) <= other.RangeTo(unit) + step)
                    {
                        safe = false;
                        break;
                    }
                }
                if (!safe || !orders.SendFormationOrder(unit, ZWaypoint.Move(x, y),
                    launcher.IsElectroWeapon ? "Leave the unsupported stun approach" : "Leave the unsupported launcher approach", withdrawal: true)) continue;
                unit.Disengage();
                TrackWithdrawalMove(unit, launcher);
                return true;
            }
            return false;
        }

        // Auto-aggression can start between group reviews. Check before an idle
        // formation member is reserved again and walks into a lethal first shot.
        void ReviewUnsupportedGunOrders()
        {
            if (level != ZBotDifficulty.Zod || sight.HasLimitedInformation || EmergencyAtHome ||
                world.UseAi2026TacticalGroups && WinningEndgame && AllFlagsControlled) return;
            foreach (var unit in units)
            {
                if (unit.PathMode == WpMode.Attack && unit.Waypoints.Count == 1 &&
                    !unit.Waypoints[0].humanOrder && CanPlanUnit(unit) &&
                    (IsTankThreat(unit) || world.UseAi2026Hovercraft && unit.HoverCrewed) &&
                    world.Get(unit.Waypoints[0].refId) is { Kind: ZKind.Cannon } battery &&
                    enemies.Contains(battery) && !battery.Stunned && battery.CanAttackObject(unit) &&
                    battery.Damage >= unit.Health && battery.RangeTo(unit) >= unit.RangeTo(battery) &&
                    !battery.WithinAttackRadius(unit) && !unit.WithinAttackRadius(battery) &&
                    !HasFireSupport(unit, battery) && !HasCommittedFormation(unit) &&
                    !synchronizedAttacks.Exists(a => a.Lanes.Exists(l => l.Unit == unit)) &&
                    !hitAndRunAssignments.ContainsKey(unit.Id))
                {
                    if (TryRetreat(unit, battery, true, anticipate: true) || orders.Stop(unit, battery))
                    {
                        RememberWithdrawal(unit, battery);
                        orders.Reserve(unit.Id);
                    }
                }
            }
        }

        void AvoidLethalGunPursuits()
        {
            if (level != ZBotDifficulty.Zod || sight.HasLimitedInformation || EmergencyAtHome) return;
            foreach (var unit in units)
            {
                if (unit.PathMode != WpMode.Agro || unit.Waypoints.Count != 1 || !CanPlanUnit(unit) ||
                    world.Get(unit.Waypoints[0].refId) is not { Kind: ZKind.Cannon } gun ||
                    !(IsTankThreat(unit) || unit.IsRobot && !unit.Waypoints[0].playerGiven &&
                        gun.Type == "missile_cannon" && !HasFireSupport(unit, gun)) ||
                    !enemies.Contains(gun) || gun.Stunned || !gun.CanAttackObject(unit) ||
                    gun.Damage < unit.Health || gun.RangeTo(unit) < unit.RangeTo(gun) ||
                    gun.WithinAttackRadius(unit) || unit.WithinAttackRadius(gun)) continue;
                if (TryRetreat(unit, gun, true, anticipate: true) || unit.IsRobot && orders.Stop(unit, gun))
                    orders.Reserve(unit.Id);
            }
        }

        void CheckAdvance(ZObject unit)
        {
            var order = unit.Waypoints[0];
            int x = unit.IsMoving && !unit.PathPending ? unit.PathTargetX : order.x;
            int y = unit.IsMoving && !unit.PathPending ? unit.PathTargetY : order.y;
            if (unit.Kind == ZKind.Vehicle && order.mode == WpMode.Move && order.refId < 0 &&
                WithdrawalInProgress(unit) && FortLaneTurret(unit) != null &&
                FlankSegmentIsClear(unit, unit.CenterX, unit.CenterY, x, y, retreating: true)) return;
            if (order.mode == WpMode.Move && CanContinueSiegeApproach(unit, order, x, y)) return;
            if (order.mode == WpMode.Attack && world.Get(order.refId) is ZObject target)
                (x, y) = FiringApproach(unit, target);
            if (!ReviewApproachingThreat(unit) || unit.Waypoints.Count != 0) return;
            var threat = ThreatAlongMove(unit, x, y, includeFixed: order.mode == WpMode.Move) ??
                NearTankContact(unit, out _);
            if (threat == null) return;
            stoppedApproaches[unit.Id] =
                (order, x, y, unit.CenterX, unit.CenterY, threat, threat.CenterX, threat.CenterY);
            if (level != ZBotDifficulty.Zod) return;
            orders.ReleaseReservation(unit.Id);
            if (!TryAlternateFlagRoute(unit)) orders.Reserve(unit.Id);
        }

        bool RepeatsStoppedApproach(ZObject unit, int target, int x, int y)
        {
            if (!stoppedApproaches.TryGetValue(unit.Id, out var stopped)) return false;
            if (!Alive(stopped.Threat) || !enemies.Contains(stopped.Threat))
            {
                stoppedApproaches.Remove(unit.Id);
                return false;
            }
            int clearance = Math.Max(unit.WidthPix, stopped.Threat.RangeTo(unit) / 4);
            long clearanceSquared = (long)clearance * clearance;
            if (ZAiGeometry.DistanceSquared(unit, stopped.UnitX, stopped.UnitY) > clearanceSquared ||
                ZAiGeometry.DistanceSquared(stopped.Threat, stopped.ThreatX, stopped.ThreatY) > clearanceSquared)
            {
                stoppedApproaches.Remove(unit.Id);
                return false;
            }
            if (target >= 0 && target == stopped.Order.refId) return true;
            if ((long)(stopped.Order.x - x) * (stopped.Order.x - x) +
                (long)(stopped.Order.y - y) * (stopped.Order.y - y) <= clearanceSquared) return true;
            long dx = (long)stopped.X - stopped.UnitX, dy = (long)stopped.Y - stopped.UnitY;
            long proposedX = (long)x - unit.CenterX, proposedY = (long)y - unit.CenterY;
            long dot = dx * proposedX + dy * proposedY;
            if (dot <= 0) return false;
            double cross = (double)dx * proposedY - (double)dy * proposedX;
            return cross * cross <= clearanceSquared * (dx * dx + dy * dy);
        }

        bool LosesImminentContact(ZObject unit, ZObject enemy, double contact)
        {
            if (ZAiCombat.Exchange(unit, enemy, true) < tuning.HoldRatio) return true;
            if (enemy.Type != ZFlameTank.Type) return false;
            double timeToBurn = Math.Ceiling(unit.Health / (double)Math.Max(1, enemy.Damage)) *
                enemy.FlamePulseInterval;
            double finish = Math.Max(contact, enemy.AiWeaponWait) + timeToBurn;
            if (enemy.FlameBurstDuration > 0 && enemy.FlameCooldownDuration > 0 &&
                timeToBurn > enemy.FlameBurstDuration) return false;
            double fire = TimeToFire(unit, enemy, finish);
            if (unit.DamageIsMissile)
                fire += Math.Min(unit.RangeTo(enemy), ZAiGeometry.Distance(unit, enemy)) / Math.Max(1, unit.MissileSpeed);
            double damage = ExpectedCombatFirepower(unit, enemy) * (Math.Max(0, finish - fire) +
                (fire < finish ? unit.AttackSpeed : 0));
            return damage < enemy.Health;
        }

        double EvaluateRouteDamage(ZObject unit, int x, int y, double duration, bool forecastingOpenLid,
            out double crewDamage, out ZObject crewThreat, bool crewOnly = false, ZObject oneShotTarget = null,
            ZObject onlyThreat = null, List<(int X, int Y, double Time)> route = null) =>
            EvaluateRouteDamage(unit, x, y, duration, forecastingOpenLid, out crewDamage, out crewThreat, out _,
                crewOnly, oneShotTarget, onlyThreat, route);

        double EvaluateRouteDamage(ZObject unit, int x, int y, double duration, bool forecastingOpenLid,
            out double crewDamage, out ZObject crewThreat, out ZObject hullThreat, bool crewOnly = false,
            ZObject oneShotTarget = null, ZObject onlyThreat = null,
            List<(int X, int Y, double Time)> route = null)
        {
            double damage = 0, peakCrewDamage = 0, peakHullDamage = 0;
            crewDamage = 0;
            crewThreat = hullThreat = null;
            int startX = unit.CenterX, startY = unit.CenterY;
            if (route == null && (x != startX || y != startY))
            {
                route = ObjectiveExposureRoute(unit, x, y);
                if (route == null) return double.PositiveInfinity;
            }
            int crewHealth = (crewOnly || level == ZBotDifficulty.Zod) && (forecastingOpenLid || unit.CanBeSniped())
                ? unit.Drivers[0] : 0;
            int steps = route == null ? 4 : Math.Clamp((int)Math.Ceiling(duration * 2), 4, 32);
            int left = Math.Min(startX, x), right = Math.Max(startX, x);
            int top = Math.Min(startY, y), bottom = Math.Max(startY, y);
            if (route != null) foreach (var point in route)
            {
                left = Math.Min(left, point.X); right = Math.Max(right, point.X);
                top = Math.Min(top, point.Y); bottom = Math.Max(bottom, point.Y);
            }
            Span<(int X, int Y, double Time)> samples = stackalloc (int, int, double)[steps + 1];
            int leg = 1;
            for (int step = 0; step <= steps; step++)
            {
                double time = duration * step / steps;
                if (route != null)
                {
                    while (leg < route.Count && route[leg].Time <= time) leg++;
                    var from = route[leg - 1];
                    if (leg == route.Count) samples[step] = (from.X, from.Y, time);
                    else
                    {
                        var to = route[leg];
                        double progress = (time - from.Time) / (to.Time - from.Time);
                        samples[step] = (from.X + (int)((to.X - from.X) * progress), from.Y + (int)((to.Y - from.Y) * progress), time);
                    }
                }
                else samples[step] = (startX, startY, time);
            }
            double predictionTime = Math.Min(duration, MotionProjectionSeconds);
            int cx = (left + right) / 2, cy = (top + bottom) / 2;
            int radius = Math.Max(right - cx, bottom - cy) + maxProjectedReach;
            // Keep the ordered list for wide scans and tower targets with special reach.
            // Grid results include friendlies and unseen units, never expose these to the forecast.
            bool local = observedThreats.Count > 0 && unit.IsMobile && !unit.IsFortDefender &&
                4d * radius * radius * world.Objects.Count < (double)world.Map.WidthPix * world.Map.HeightPix * enemies.Count;
            var threats = local ? world.NearUnits(cx, cy, radius, enemies) : new ZNearUnits(world, null, enemies);
            foreach (var enemy in threats)
            {
                if (local && !observedThreats.Contains(enemy)) continue;
                if (onlyThreat != null && enemy != onlyThreat || enemy == oneShotTarget || !enemy.IsUnit || enemy.Stunned ||
                    crewOnly && !enemy.CanSnipe || !enemy.CanAttackObject(unit)) continue;
                double ready = enemy.AiWeaponWait;
                double firstShot = ready;
                if (firstShot > duration) continue;
                int reach = enemy.RangeTo(unit);
                contacts.TryGetValue(enemy.Id, out var contact);
                int enemyX = enemy.CenterX, enemyY = enemy.CenterY;
                int futureX = enemyX + (int)(predictionTime * contact.Vx);
                int futureY = enemyY + (int)(predictionTime * contact.Vy);
                // Every sampled enemy position lies between its current and predicted endpoints.
                if (Math.Max(enemyX, futureX) < (long)left - reach || Math.Min(enemyX, futureX) > (long)right + reach ||
                    Math.Max(enemyY, futureY) < (long)top - reach || Math.Min(enemyY, futureY) > (long)bottom + reach)
                    continue;
                long reachSquared = (long)reach * reach;
                double driverRate = crewHealth > 0 ? enemy.AiDriverDamagePerSecond(unit, forecastingOpenLid) : 0;
                double halfStep = driverRate > 0 ? duration / (2 * steps) : 0;
                double damageToCrew = 0, previousDamage = damage;
                foreach (var (px, py, time) in samples)
                {
                    if (time + halfStep < ready || time < firstShot && driverRate <= 0) continue;
                    double lookAhead = Math.Min(time, MotionProjectionSeconds);
                    int ex = enemyX + (int)(lookAhead * contact.Vx);
                    int ey = enemyY + (int)(lookAhead * contact.Vy);
                    long dx = (long)px - ex, dy = (long)py - ey;
                    if (dx * dx + dy * dy > reachSquared ||
                        world.EngageBarrierBetween(ex, ey, px, py) ||
                        enemy.LosActive && !world.Sight.Clear(ex, ey, world.Sight.ExemptOf(enemy), px, py, 0)) continue;
                    if (driverRate > 0)
                    {
                        double exposure = Math.Max(0, Math.Min(duration, time + halfStep) -
                            Math.Max(ready, time - halfStep));
                        damageToCrew += driverRate * exposure;
                    }
                    if (!crewOnly && time >= firstShot)
                    {
                        damage += ZAiCombat.Firepower(enemy) * Math.Max(.2, enemy.AttackSpeed);
                        firstShot = time + Math.Max(.2, enemy.AttackSpeed);
                    }
                }
                crewDamage += damageToCrew;
                if (damageToCrew > peakCrewDamage)
                {
                    peakCrewDamage = damageToCrew;
                    crewThreat = enemy;
                }
                if (damage - previousDamage > peakHullDamage)
                {
                    peakHullDamage = damage - previousDamage;
                    hullThreat = enemy;
                }
            }
            // Hull damage and loss of the driver can each take a unit out of the fight.
            return crewHealth > 0 ? Math.Max(damage, crewDamage / crewHealth * unit.Health) : damage;
        }

        void CoordinateCombatSupport()
        {
            if (EmergencyAtHome) return;
            bool coordinated = level == ZBotDifficulty.Zod;
            bool anticipate = coordinated && world.Time >= 50 && world.Time >= nextAdvanceSupportReview;
            if (anticipate) nextAdvanceSupportReview = world.Time + .75;
            ZObject helper = null, partner = null, pursuer = null, supported = null;
            double best = 0;
            foreach (var unit in units)
            {
                if (IsFortGuard(unit)) continue;
                var threat = ThreatNeedingSupport(unit);
                double contact = 0;
                if (threat == null && anticipate)
                {
                    threat = ThreatOnAdvance(unit, out contact);
                    if (threat == null && unit.IsRobot && unit.Waypoints.Count == 0)
                        threat = NearTankContact(unit, out contact);
                }
                if (threat == null || !enemies.Contains(threat) || contact <= 0 && !threat.WithinAttackRadius(unit) ||
                    !threat.CanAttackObject(unit)) continue;
                double deadline = threat.AiWeaponWait + Math.Max(0, Math.Ceiling(unit.Health /
                    (double)Math.Max(1, threat.Damage)) - 1) * threat.AttackSpeed;
                if (coordinated && threat.Stunned) continue;
                if (coordinated) deadline = contact + Math.Min(12, TimeBeforeNeutralized(unit, threat));
                if (deadline <= .25 || !coordinated && deadline > 8) continue;
                reliefShooters.Clear();
                foreach (var ally in units)
                {
                    if (ally == unit || ally == sortieCrew || IsFrontCover(ally) || IsFortGuard(ally) ||
                        orders.IsReserved(ally.Id) || ally.Stunned || ally.BehaviorDodging || !ally.CanOverwriteWP() ||
                        HasMissionOtherThanCombat(ally) || HoldingSalvageOrder(ally) || ally.AttackObject != null ||
                        !ally.CanAttackObject(threat) || !SafeShot(ally, threat)) continue;
                    var allyOrder = ally.Waypoints.Count == 0 ? ZWaypoint.Cleared : ally.Waypoints[0];
                    if (allyOrder.mode == WpMode.Move && allyOrder.refId >= 0 &&
                        ZAiGeometry.DistanceSquared(ally, allyOrder.x, allyOrder.y) <=
                            Math.Pow(Math.Max(1, ally.AiTravelSpeed) * 2, 2)) continue;
                    double shot = TimeToFire(ally, threat, deadline);
                    if (ally.DamageIsMissile)
                        shot += ZAiGeometry.Distance(ally, threat) / Math.Max(1, ally.MissileSpeed);
                    if (shot >= deadline || coordinated && shot + SupportSafetyMargin(shot) >= deadline ||
                        CommittedFire(ally, threat, shot) >= threat.Health) continue;
                    if (coordinated ? !ally.WithinAttackRadius(threat) && CoveredApproach(ally, threat) :
                        !CanCommitAttack(ally, threat)) continue;
                    double score = Math.Min(1, ally.Damage / (double)Math.Max(1, threat.Health)) *
                        ZAiCombat.Power(unit) / (1 + shot);
                    if (coordinated)
                    {
                        reliefShooters.Add((ally, shot, ExpectedCombatFirepower(ally, threat), score));
                        continue;
                    }
                    if (score <= best) continue;
                    best = score;
                    helper = ally;
                    pursuer = threat;
                }
                if (!coordinated || reliefShooters.Count == 0) continue;
                reliefShooters.Sort((a, b) =>
                {
                    int score = b.Score.CompareTo(a.Score);
                    return score != 0 ? score : a.Unit.Id.CompareTo(b.Unit.Id);
                });
                double returnFire = unit.AttackObject == threat && unit.WithinAttackRadius(threat)
                    ? ExpectedCombatFirepower(unit, threat) * Math.Max(0, deadline - unit.AiWeaponWait) : 0;
                if (contact > 0)
                {
                    double firstShot = TimeToFire(unit, threat, deadline);
                    if (unit.DamageIsMissile) firstShot += ZAiGeometry.Distance(unit, threat) / Math.Max(1, unit.MissileSpeed);
                    if (firstShot < deadline && SafeShot(unit, threat))
                        returnFire = ReliefDamage(unit, threat, firstShot, ExpectedCombatFirepower(unit, threat), deadline);
                }
                double needed = Math.Max(0, threat.Health * SupportDamageMargin - returnFire);
                int limit = reliefShooters.Count;
                for (int i = 0; i < limit; i++)
                {
                    var first = reliefShooters[i];
                    double firstDamage = ReliefDamage(first.Unit, threat, first.Shot, first.Firepower, deadline);
                    if (firstDamage >= needed)
                    {
                        if (first.Score > best)
                        {
                            best = first.Score;
                            helper = first.Unit;
                            partner = null;
                            pursuer = threat;
                            supported = unit;
                        }
                        continue;
                    }
                    double coveringScore = first.Score * .45;
                    if (coveringScore > best && unit.AttackObject == threat && unit.WithinAttackRadius(threat) &&
                        unit.Health >= unit.MaxHealth * .4 && first.Shot <= 3 &&
                        returnFire + firstDamage >= threat.Health * .6 && CanCommitAttack(first.Unit, threat))
                    {
                        best = coveringScore;
                        helper = first.Unit;
                        partner = null;
                        pursuer = threat;
                        supported = unit;
                    }
                    for (int j = i + 1; j < limit; j++)
                    {
                        var second = reliefShooters[j];
                        double score = (first.Score + second.Score) * .55;
                        if (score <= best || firstDamage +
                            ReliefDamage(second.Unit, threat, second.Shot, second.Firepower, deadline) < needed) continue;
                        best = score;
                        helper = first.Unit;
                        partner = second.Unit;
                        pursuer = threat;
                        supported = unit;
                    }
                }
            }
            if (helper == null || !Issue(helper, pursuer, WpMode.Attack, urgent: true, reason: "Cover a threatened ally"))
                return;
            if (partner != null && Issue(partner, pursuer, WpMode.Attack, urgent: true, reason: "Concentrate relief fire"))
            {
                CommitCoordinatedFire(helper, partner, pursuer);
                CommitCoordinatedFire(partner, helper, pursuer);
            }
            else if (supported != null && supported.AttackObject == pursuer)
                CommitCoordinatedFire(helper, supported, pursuer);
        }

        double ExpectedCombatFirepower(ZObject attacker, ZObject target) =>
            ZAiCombat.Firepower(attacker) * GrenadeFirepowerMultiplier(attacker, target) *
            (1 - ZAiCombat.Avoidance(target, attacker));

        ZObject ThreatOnAdvance(ZObject unit, out double arrival)
        {
            arrival = 0;
            if (orders.IsReserved(unit.Id) || unit.Stunned || !unit.CanAttack() || !unit.IsMoving ||
                unit.Waypoints.Count == 0 || unit.Waypoints[0].mode is not (WpMode.Move or WpMode.Attack) ||
                withdrawals.TryGetValue(unit.Id, out var withdrawal) && world.Time < withdrawal.Since + withdrawal.Delay)
                return null;

            var order = unit.Waypoints[0];
            double horizon = Math.Min(7, Math.Sqrt(ZAiGeometry.DistanceSquared(unit, order.x, order.y)) /
                Math.Max(1, unit.AiTravelSpeed));
            ZObject next = null;
            foreach (var enemy in enemies)
            {
                if (!enemy.IsUnit || enemy.Stunned || !enemy.CanAttackObject(unit) ||
                    ZAiGeometry.DistanceSquared(unit, enemy.CenterX, enemy.CenterY) > 400L * 400) continue;
                double dx = enemy.CenterX - unit.CenterX, dy = enemy.CenterY - unit.CenterY;
                if (dx * unit.Dx + dy * unit.Dy <= 0) continue;
                contacts.TryGetValue(enemy.Id, out var motion);
                double vx = unit.Dx - motion.Vx, vy = unit.Dy - motion.Vy;
                double speed = vx * vx + vy * vy;
                double closing = dx * vx + dy * vy;
                double radius = enemy.RangeTo(unit);
                double gap = dx * dx + dy * dy - radius * radius;
                double discriminant = closing * closing - speed * gap;
                if (gap <= 0 || speed < 1 || closing <= 0 || discriminant < 0) continue;
                double entry = gap / (closing + Math.Sqrt(discriminant));
                if (entry > horizon || Engagement(unit, enemy) >= 1.10) continue;
                int x = unit.CenterX + (int)(entry * unit.Dx), y = unit.CenterY + (int)(entry * unit.Dy);
                if (!Reachable(unit, x, y) || world.EngageBarrierBetween(enemy.CenterX, enemy.CenterY, x, y)) continue;
                next = enemy;
                arrival = entry;
                horizon = entry;
            }
            return next;
        }

        double TimeBeforeNeutralized(ZObject unit, ZObject threat)
        {
            double incoming = ExpectedCombatFirepower(threat, unit);
            double crew = unit.CanBeSniped() ? threat.AiDriverDamagePerSecond(unit) : 0;
            foreach (var other in enemies)
            {
                if (other == threat || other.Stunned ||
                    (other.AttackObject != unit && other.AttackObject?.Leader != unit) ||
                    !other.WithinAttackRadius(unit) || !other.CanAttackObject(unit)) continue;
                incoming += ExpectedCombatFirepower(other, unit);
                if (unit.CanBeSniped()) crew += other.AiDriverDamagePerSecond(unit);
            }
            double life = unit.Health / Math.Max(1, incoming);
            return crew > 0 ? Math.Min(life, unit.Drivers[0] / crew) : life;
        }

        static double ReliefDamage(ZObject helper, ZObject threat, double shot, double firepower, double deadline)
        {
            double duration = deadline - shot - SupportSafetyMargin(shot);
            if (duration <= 0) return 0;
            if (helper.IsElectroWeapon && threat.CanBeStunned() &&
                ZElectro.Seconds(ZElectro.StunTicks) >= duration + SupportSafetyMargin(shot))
                return threat.Health * SupportDamageMargin;
            return firepower * duration;
        }

        ZObject ThreatNeedingSupport(ZObject unit)
        {
            if (withdrawals.TryGetValue(unit.Id, out var withdrawal) && world.Time - withdrawal.Since <= 4 &&
                unit.Waypoints.Count != 0)
            {
                var retreat = unit.Waypoints[0];
                if (retreat.mode == WpMode.Move && retreat.refId < 0 &&
                    retreat.x == withdrawal.RetreatX && retreat.y == withdrawal.RetreatY)
                    return world.Get(withdrawal.Enemy);
            }
            if (level != ZBotDifficulty.Zod) return null;
            if (unit.AttackObject is ZObject engaged && enemies.Contains(engaged) &&
                Engagement(unit, engaged) < tuning.EngageRatio) return engaged;
            foreach (var enemy in enemies)
                if ((enemy.AttackObject == unit || enemy.AttackObject?.Leader == unit) &&
                    enemy.WithinAttackRadius(unit) && Engagement(unit, enemy) < tuning.EngageRatio) return enemy;
            return null;
        }
    }
}

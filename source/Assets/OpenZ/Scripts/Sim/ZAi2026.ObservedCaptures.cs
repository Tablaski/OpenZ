using System;
using System.Collections.Generic;

namespace OpenZ.Sim
{
    internal sealed partial class ZAi2026
    {
        double nextObservedCaptureReview;
        readonly Dictionary<ZObject, (ZObject Flag, ZWaypoint Exit)> flagCaptureExits = new();
        readonly Dictionary<ZObject, (ZObject Unit, ZObject Factory, string Product, int Cycle)> productionRaids = new();
        readonly List<ZObject> reviewedProductionRaids = new();

        bool CanSwitchFromCombatToCapture(ZObject unit, ZObject flag)
        {
            if (!AfterOpening || world.AreAllied(team, flag.Owner)) return true;
            // Once the target is gone, an incidental threat must not pin a free
            // squad to a finished duel. Keep explicit fire and formation commitments.
            if (world.UseAi2026TacticalGroups && (CommittedDuelRole(unit) ||
                unit.AttackObject != null && Alive(unit.AttackObject) && DecisiveDuelRole(unit))) return false;
            var target = unit.AttackObject;
            if ((target == null || target.Owner == Team.Neutral) &&
                unit.Waypoints.Count != 0 && unit.Waypoints[0].mode is WpMode.Attack or WpMode.Agro)
                target = world.Get(unit.Waypoints[0].refId);
            bool temporarilyDisengaged = target == null;
            target ??= orders.RecentAttackTarget(unit);
            bool engaged = target != null && Alive(target) && unit.CanAttackObject(target) &&
                !world.AreAllied(team, target.Owner) && target.Owner != Team.Neutral;
            var defender = FlagFireCover(unit, flag);
            if (temporarilyDisengaged && target is { IsUnit: true } && !Alive(target) && defender == null)
            {
                foreach (var enemy in enemies)
                {
                    if (!enemy.IsUnit || !enemy.CanAttackObject(unit) ||
                        ZAiGeometry.DistanceSquared(enemy, target.CenterX, target.CenterY) > 80L * 80) continue;
                    defender = enemy;
                    break;
                }
            }
            if (!engaged && (defender == null || target == null)) return true;

            double eta = SalvageTravel(unit, flag.CenterX, flag.CenterY, boarding: true);
            if (!double.IsFinite(eta)) return false;
            if (level == ZBotDifficulty.Zod && target is { IsProducer: true, IsFort: false } &&
                world.ZoneOf(target)?.Flag == flag && CanSecureProductionFlag(unit, flag, out _)) return true;
            if (CanTakeFlagAndExit(unit, flag, eta, out _, localOpportunity: IsNearbyFlag(unit, flag))) return true;
            if (defender == null && !temporarilyDisengaged && !target.WithinAttackRadius(unit) && !unit.WithinAttackRadius(target) &&
                !double.IsFinite(TimeToFire(unit, target, Math.Max(eta, tuning.FightHorizon)))) return true;
            return false;
        }

        void ResumeInterruptedAttacks()
        {
            foreach (var unit in units)
            {
                if (orders.IsReserved(unit.Id) || unit.Waypoints.Count != 0 || unit.Stunned || unit.BehaviorDodging ||
                    orders.RecentAttackTarget(unit) is not { IsUnit: true } previous) continue;
                ZObject target = null;
                double quickest = tuning.FightHorizon;
                foreach (var enemy in enemies)
                {
                    if (enemy != previous && (!enemy.IsUnit || Alive(previous) ||
                        ZAiGeometry.DistanceSquared(enemy, previous.CenterX, previous.CenterY) > 80L * 80)) continue;
                    if (!unit.CanAttackObject(enemy) || !SafeShot(unit, enemy) || !CanCommitAttack(unit, enemy)) continue;
                    double eta = TimeToFire(unit, enemy, quickest);
                    if (eta >= quickest) continue;
                    quickest = eta;
                    target = enemy;
                }
                if (target != null)
                    Issue(unit, target, WpMode.Attack, reason: "Resume the interrupted fight before choosing a new mission");
            }
        }

        ZObject FlagFireCover(ZObject unit, ZObject flag)
        {
            foreach (var enemy in enemies)
            {
                if (!enemy.IsUnit || enemy.Stunned || !enemy.CanAttackObject(unit)) continue;
                int range = enemy.RangeTo(unit);
                long distance = ZAiGeometry.DistanceSquared(enemy, flag.CenterX, flag.CenterY);
                // A guard on the flag still contests it when the centre of the flag happens to be behind cover.
                if (distance <= 32L * 32) return enemy;
                if (distance > (long)range * range ||
                    world.EngageBarrierBetween(enemy.CenterX, enemy.CenterY, flag.CenterX, flag.CenterY) ||
                    enemy.LosActive && !world.Sight.Clear(enemy.CenterX, enemy.CenterY, world.Sight.ExemptOf(enemy),
                        flag.CenterX, flag.CenterY, 0)) continue;
                return enemy;
            }
            return null;
        }

        bool IsNearbyFlag(ZObject unit, ZObject flag) => level == ZBotDifficulty.Zod &&
            ZAiGeometry.DistanceSquared(unit, flag.CenterX, flag.CenterY) <= 112L * 112;

        bool CanTakeFlagAndExit(ZObject unit, ZObject flag, double eta, out ZWaypoint exit,
            bool interceptionChecked = false, bool localOpportunity = false)
        {
            exit = new ZWaypoint { mode = WpMode.None };
            double captureAt = Math.Max(eta, world.FlagChangedAt(flag) + world.FlagHoldSec - world.Time);
            if (!interceptionChecked && ObservedRouteInterception(unit, flag.CenterX, flag.CenterY, true, captureAt + .35,
                    out _, out _, out _) != null) return false;
            if (RouteDamage(unit, flag.CenterX, flag.CenterY, captureAt + .35) > 0) return false;
            double leaveAt = captureAt + tuning.Tactics + .35;
            foreach (var site in flag.LinkedObjects)
                if (!site.Destroyed && (site.RepairingUnit || site.IsProducer && site.Building))
                {
                    leaveAt = captureAt + tuning.Tactics + 1;
                    break;
                }

            const int exitLength = 72;
            double deadline = leaveAt + tuning.FightHorizon;
            if (!ForecastAllowsAdvance(unit, flag, leaveAt)) return false;
            ZObject firstThreat = null;
            double firstContact = deadline;
            foreach (var enemy in enemies)
            {
                if (!enemy.IsUnit || enemy.Stunned || !enemy.CanAttackObject(unit)) continue;
                double observed = ObservedApproachArrival(enemy, flag, out double confidence, capture: true);
                double contact = confidence >= .72 ? observed : double.PositiveInfinity;
                double firingContact = ObservedApproachArrival(enemy, unit, out double firingConfidence);
                if (firingConfidence >= .72) contact = Math.Min(contact, firingContact);
                if (ApproachingCapture(enemy, flag))
                    contact = Math.Min(contact, SalvageTravel(enemy, flag.CenterX, flag.CenterY,
                        boarding: true, before: deadline));
                if (contact <= leaveAt) return false;
                // Do not assume an observed retreat instantly turns into a pursuit.
                // Actual shots, guards in range and observed interceptions still veto the run.
                bool departing = localOpportunity && enemy.IsMobile && !IsClosingOn(unit, enemy) &&
                    contacts.TryGetValue(enemy.Id, out var motion) &&
                    (enemy.CenterX - flag.CenterX) * motion.Vx + (enemy.CenterY - flag.CenterY) * motion.Vy >
                        3 * ZAiGeometry.Distance(enemy, flag);
                contact = Math.Min(contact, TimeToThreatenPosition(enemy, unit, flag.CenterX, flag.CenterY, deadline,
                    requireApproach: departing));
                if (contact <= leaveAt) return false;
                if (contact >= firstContact) continue;
                firstContact = contact;
                firstThreat = enemy;
            }
            if (firstThreat == null) return true;

            double dx = flag.CenterX - firstThreat.CenterX, dy = flag.CenterY - firstThreat.CenterY;
            double length = Math.Max(1, Math.Sqrt(dx * dx + dy * dy));
            var approach = ObjectiveExposureRoute(unit, flag.CenterX, flag.CenterY, boarding: true);
            if (approach == null) return false;
            var origin = approach[approach.Count - 1];
            for (int side = 0; side < 3; side++)
            {
                int turn = side == 0 ? 0 : side == 1 ? -1 : 1;
                double forward = turn == 0 ? exitLength : exitLength * .7;
                double lateral = turn * exitLength * .7;
                int x = flag.CenterX + (int)((dx * forward - dy * lateral) / length);
                int y = flag.CenterY + (int)((dy * forward + dx * lateral) / length);
                if (InWithdrawalArea(unit, x, y)) continue;
                var route = TimedRouteFrom(unit, origin.X, origin.Y, x, y);
                if (route == null) continue;
                double finish = leaveAt + route[route.Count - 1].Time;
                if (!ForecastAllowsAdvance(unit, flag, finish)) continue;
                if (firstContact > finish) return true;
                bool clear = true;
                foreach (var enemy in enemies)
                {
                    if (!enemy.IsUnit || enemy.Stunned || !enemy.CanAttackObject(unit)) continue;
                    for (int i = 1; i < route.Count; i++)
                    {
                        var from = route[i - 1];
                        var to = route[i];
                        double middle = leaveAt + (from.Time + to.Time) / 2, arrival = leaveAt + to.Time;
                        if (TimeToThreatenPosition(enemy, unit, (from.X + to.X) / 2, (from.Y + to.Y) / 2,
                                middle) > middle && TimeToThreatenPosition(enemy, unit, to.X, to.Y, arrival) > arrival)
                            continue;
                        clear = false;
                        break;
                    }
                    if (!clear) break;
                }
                if (!clear) continue;
                exit = ZWaypoint.Move(x, y);
                return true;
            }
            return false;
        }

        enum FlagOpportunity { SafeExit, Contested }

        readonly List<(ZObject Unit, double Arrival)> duplicateFlagRunners = new();
        readonly List<ZObject> duplicateFlags = new();

        void ResolveRedundantFlagRuns()
        {
            duplicateFlags.Clear();
            foreach (var claim in assigned)
                if (claim.Value > 1 && world.Get(claim.Key) is { Type: "flag" } flag &&
                    world.CanCaptureFlag(team, flag)) duplicateFlags.Add(flag);
            foreach (var flag in duplicateFlags)
            {
                duplicateFlagRunners.Clear();
                double hold = world.FlagChangedAt(flag) + world.FlagHoldSec - world.Time;
                foreach (var unit in units)
                {
                    if (orders.FlagClaim(unit) != flag || unit.BehaviorDodging || unit.AttackObject != null) continue;
                    double eta = SalvageTravel(unit, flag.CenterX, flag.CenterY, boarding: true);
                    duplicateFlagRunners.Add((unit, Math.Max(eta, hold)));
                }
                if (duplicateFlagRunners.Count < 2) continue;
                duplicateFlagRunners.Sort((a, b) => a.Arrival != b.Arrival
                    ? a.Arrival.CompareTo(b.Arrival) : a.Unit.Id.CompareTo(b.Unit.Id));
                for (int i = 0; i + 1 < duplicateFlagRunners.Count; i++)
                {
                    var first = duplicateFlagRunners[i];
                    if (!double.IsFinite(first.Arrival) || first.Arrival >= fortResponseDeadline) break;
                    if (!CanPlanUnitForFlagRace(first.Unit) || !CanTakeFlagAndExit(first.Unit, flag, first.Arrival, out _))
                        continue;
                    for (int j = i + 1; j < duplicateFlagRunners.Count; j++)
                    {
                        var other = duplicateFlagRunners[j];
                        if (other.Arrival <= first.Arrival || !orders.StopRedundantFlagRun(other.Unit, flag)) continue;
                        flagCaptureExits.Remove(other.Unit);
                        world.DebugDecision?.Invoke(other.Unit, "AI 2026", "Cancel a flag run already covered by an earlier safe capture");
                    }
                    break;
                }
            }
        }

        static bool CanPlanUnitForFlagRace(ZObject unit) =>
            !unit.Stunned && !unit.BehaviorDodging && unit.CanOverwriteWP() && !unit.PathInBuildingStage;

        // A short, uncontested capture can beat a distant runner even when the
        // local unit has already committed to boarding or pursuing a contact.
        void PrioritizeNearbyFreeFlags()
        {
            foreach (var unit in units)
            {
                if (!CanPlanUnit(unit) || unit.Waypoints.Count != 1 || unit.PathInBuildingStage ||
                    IsFortGuard(unit) || unit == sortieCrew || approvedFortRush.Contains(unit.Id) ||
                    WithdrawalInProgress(unit) || InEngagedFormation(unit)) continue;
                var current = unit.Waypoints[0];
                if (current.mode is not (WpMode.Enter or WpMode.Attack or WpMode.Agro or WpMode.Move)) continue;
                var target = world.Get(current.refId);
                if (current.mode == WpMode.Enter && (target == null || target.Owner != Team.Neutral ||
                    HighValueRushEquipment(target) || contestedSalvage.Contains(target.Id))) continue;
                if (current.mode == WpMode.Move && target?.Type != "flag") continue;
                if (current.mode is WpMode.Attack or WpMode.Agro &&
                    (target == null || !target.IsMobile || unit.WithinAttackRadius(target))) continue;
                int zone = world.GetZoneIndex(unit.CenterX, unit.CenterY);
                var flag = zone >= 0 ? world.Zones[zone].Flag : null;
                if (flag == null || !IsNearbyFlag(unit, flag) ||
                    !world.CanCaptureFlag(team, flag) || !sight.CanSee(flag.CenterX, flag.CenterY) ||
                    InWithdrawalArea(unit, flag.CenterX, flag.CenterY)) continue;
                bool continuing = GoingToFlag(unit, flag);
                if (!continuing && (current.mode == WpMode.Move ||
                    RepeatsStoppedApproach(unit, flag.Id, flag.CenterX, flag.CenterY))) continue;
                double eta = SalvageTravel(unit, flag.CenterX, flag.CenterY, boarding: true);
                if (!double.IsFinite(eta) || eta >= fortResponseDeadline ||
                    !CanShiftTerritorialCover(unit, flag, flag.CenterX, flag.CenterY, eta) ||
                    !CanTakeFlagAndExit(unit, flag, eta, out var exit, localOpportunity: true)) continue;
                if (continuing) orders.Reserve(unit.Id);
                else
                {
                    if (assigned.ContainsKey(flag.Id) && units.Exists(other => GoingToFlag(other, flag) &&
                        SalvageTravel(other, flag.CenterX, flag.CenterY, boarding: true, before: eta + 3) <= eta + 3))
                        continue;
                    var move = ZWaypoint.Move(flag.CenterX, flag.CenterY);
                    move.refId = flag.Id;
                    if (!orders.Send(unit, move, urgent: true, priorityCapture: true,
                        reason: "Secure a nearby free flag before continuing")) continue;
                    unit.Disengage();
                    foreach (var member in unit.Minions) member.Disengage();
                }
                if (exit.mode == WpMode.Move) flagCaptureExits[unit] = (flag, exit);
            }
        }

        void CaptureFlagAlongRoutineBoarding()
        {
            foreach (var unit in units)
            {
                if (!AvailableFlagRunner(unit) || unit.Waypoints.Count != 1 ||
                    unit.Waypoints[0].mode != WpMode.Enter || unit.PathInBuildingStage ||
                    world.Get(unit.Waypoints[0].refId) is not { Owner: Team.Neutral } equipment ||
                    !equipment.CanBeEntered() || HighValueRushEquipment(equipment) || contestedSalvage.Contains(equipment.Id))
                    continue;
                var route = ObjectiveRoute(unit, equipment.CenterX, equipment.CenterY, boarding: true);
                if (route == null) continue;
                double bestArrival = Math.Min(route[route.Count - 1].Time, fortResponseDeadline);
                ZObject best = null;
                foreach (var flag in world.Flags)
                {
                    if (!CanUseFlankFlag(unit, flag) || assigned.ContainsKey(flag.Id) || !sight.CanSee(flag.CenterX, flag.CenterY) ||
                        !RouteCrossesFlag(unit, flag, route)) continue;
                    double eta = SalvageTravel(unit, flag.CenterX, flag.CenterY, boarding: true, before: bestArrival);
                    if (eta >= bestArrival || !CanShiftTerritorialCover(unit, flag, flag.CenterX, flag.CenterY, eta) ||
                        !CanTakeFlagAndExit(unit, flag, eta, out var exit) || exit.mode != WpMode.None) continue;
                    bestArrival = eta;
                    best = flag;
                }
                if (best == null) continue;
                var order = ZWaypoint.Move(best.CenterX, best.CenterY);
                order.refId = best.Id;
                orders.Send(unit, order, urgent: true, reason: "Take an unopposed flag before routine boarding",
                    priorityCapture: true);
            }
        }

        static bool RouteCrossesFlag(ZObject unit, ZObject flag, List<(int X, int Y, double Time)> route)
        {
            for (int i = 1; i < route.Count; i++)
                if (double.IsFinite(RushFlagIntersection(unit, flag, route[i - 1].X, route[i - 1].Y, route[i].X, route[i].Y)))
                    return true;
            return false;
        }

        readonly List<(ZObject Unit, ZObject Flag, double Score, double Travel)> captureOptions = new();
        readonly Dictionary<ZObject, ZObject> captureCircuit = new();
        readonly List<ZObject> endedCircuits = new();

        // Score a second capture only when a separate runner cannot arrive sooner.
        // Price the actual leg, including terrain, and never reserve its destination.
        readonly Dictionary<ZObject, (ZObject Runner, double Arrival, double Alternative)> fastestCaptures = new();
        void ScoreCaptureCircuits()
        {
            fastestCaptures.Clear();
            foreach (var (unit, flag, _, travel) in captureOptions)
                if (!fastestCaptures.TryGetValue(flag, out var contender))
                    fastestCaptures[flag] = (unit, travel, double.PositiveInfinity);
                else if (travel < contender.Arrival)
                    fastestCaptures[flag] = (unit, travel, contender.Arrival);
                else if (travel < contender.Alternative)
                    fastestCaptures[flag] = (contender.Runner, contender.Arrival, travel);
            for (int i = 0; i < captureOptions.Count; i++)
            {
                var option = captureOptions[i];
                var (unit, flag, score, travel) = option;
                if (unit.Waypoints.Count != 0 || fastestCaptures[flag].Runner != unit) continue;
                double best = 0;
                foreach (var pair in fastestCaptures)
                {
                    var next = pair.Key;
                    if (next == flag || pair.Value.Runner != unit || assigned.ContainsKey(next.Id) ||
                        !AreAdjacentTerritories(flag.ZoneIndex, next.ZoneIndex)) continue;
                    double start = Math.Max(travel, world.FlagChangedAt(flag) + world.FlagHoldSec - world.Time);
                    if (start >= pair.Value.Alternative) continue;
                    var path = TimedRouteFrom(unit, flag.CenterX, flag.CenterY, next.CenterX, next.CenterY, boarding: true);
                    if (path == null) continue;
                    double eta = start + path[^1].Time;
                    if (eta >= pair.Value.Alternative || eta >= CaptureDeadline(unit) || FlagFireCover(unit, next) != null ||
                        !ForecastAllowsAdvance(unit, next, eta)) continue;
                    double follow = CaptureObjectiveValue(next, eta) / (1 + eta * .14);
                    if (follow <= best) continue;
                    bool clear = true;
                    for (int j = 1; j < path.Count && clear; j++)
                        clear = FlankSegmentIsClear(unit, path[j-1].X, path[j-1].Y, path[j].X, path[j].Y);
                    if (clear) best = follow;
                }
                option.Score = score + best;
                captureOptions[i] = option;
            }
        }

        // Re-evaluate the next leg from the actual capture point. Never queue a blind
        // crossing after a change of ownership, a new enemy contact or a bridge loss.
        void RouteScoutAroundDuel(ZObject unit, ZObject flag, ZObject enemy)
        {
            using var grid = world.Path.Kind(world.GridKindOf(unit));
            using var rocks = world.Path.UseKnownRocks(world.FogRockTiles(team));
            int margin = enemy.RangeTo(unit) + (int)Math.Min(80, enemy.MoveSpeed * 6);
            bool Exposed(int x, int y) => ZAiGeometry.DistanceSquared(enemy, x, y) <= margin * margin;
            var path = world.Pathing?.PreviewAiRouteAvoidingFire(unit, flag.CenterX, flag.CenterY, Exposed);
            if (path == null || path.Count == 0) return;
            int x = unit.CenterX, y = unit.CenterY;
            foreach (var point in path)
            {
                if (!FlankSegmentIsClear(unit, x, y, point.x, point.y, duelTarget: enemy)) return;
                (x, y) = point;
            }
            world.Pathing.SaveAiSafeRoute(unit, path);
            duelScout = (unit, flag, world.Time + GroupAttackHorizon);
        }

        (ZObject Unit, ZObject Flag, double Until) duelScout;

        void KeepScoutBypass()
        {
            var (unit, flag, until) = duelScout;
            if (unit == null) return;
            if (!EmergencyAtHome && world.Time < until && Alive(unit) && unit.Owner == team &&
                GoingToFlag(unit, flag) && world.CanCaptureFlag(team, flag) && unit.IsMoving &&
                !UnderActiveFire(unit) && !WithdrawalInProgress(unit) &&
                !enemies.Exists(enemy => enemy.CanAttackObject(unit) && enemy.WithinAttackRadius(unit)))
            {
                orders.Reserve(unit.Id);
                return;
            }
            duelScout = default;
        }

        // Compare independent mobility with the duel and the current marching pace.
        bool FastCaptureCandidate(ZObject unit, ZObject target, ZObject anchor, ZObject shooter)
        {
            if (!unit.CanMove || unit.IsMinion || !CanPlanUnit(unit) || HasCommittedFormation(unit) ||
                unit == armorSupport.Anchor || unit == armorSupport.Shooter) return false;
            double speed = NaturalRushSpeed(unit);
            return speed > unit.AiFormationSpeedLimit * 1.20 ||
                speed > NaturalRushSpeed(target) ||
                speed >= Math.Min(NaturalRushSpeed(anchor), NaturalRushSpeed(shooter));
        }

        bool CommittedDuelRole(ZObject unit) =>
            unit == armorSupport.Anchor || unit == armorSupport.Shooter ||
                coordinatedFire.ContainsKey(unit) || groupMembers.Contains(unit.Id) ||
                synchronizedAttacks.Exists(a => a.Lanes.Exists(l => l.Unit == unit && !l.Released));

        bool DecisiveDuelRole(ZObject unit) => DecisiveDuelRole(unit, out _);

        bool DecisiveDuelRole(ZObject unit, out bool coveredShot)
        {
            coveredShot = false;
            if (CommittedDuelRole(unit)) return true;
            foreach (var enemy in enemies)
            {
                if (enemy.AttackObject is not ZObject victim || victim.Owner != team ||
                    !enemy.WithinAttackRadius(victim) || !enemy.CanAttackObject(victim)) continue;
                if ((victim.Leader ?? victim) == unit) return true;
                if (!unit.CanAttackObject(enemy)) continue;

                // Only count fire that can land before the exposed ally is lost.
                double deadline = TimeBeforeNeutralized(victim, enemy);
                double needed = enemy.Health * SupportDamageMargin;
                double contribution = DamageBeforeLoss(unit);
                foreach (var member in unit.Minions) contribution += DamageBeforeLoss(member);
                if (contribution <= 0) continue;
                foreach (var ally in allies)
                {
                    if (ally == unit || ally.Leader == unit) continue;
                    needed -= DamageBeforeLoss(ally);
                    if (needed <= 0) break;
                }
                if (needed > 0 && contribution >= needed) return true;
                if (needed <= 0 && unit.AttackObject == enemy) coveredShot = true;

                double DamageBeforeLoss(ZObject shooter)
                {
                    if (!Alive(shooter) || shooter.Stunned || !shooter.CanAttackObject(enemy) ||
                        !shooter.WithinAttackRadius(enemy) || !SafeShot(shooter, enemy) ||
                        shooter.AttackObject != null && shooter.AttackObject != enemy) return 0;
                    double shot = shooter.AiWeaponWait + (shooter.DamageIsMissile ?
                        ZAiGeometry.Distance(shooter, enemy) / Math.Max(1, shooter.MissileSpeed) : 0);
                    if (shot >= deadline) return 0;
                    double cycle = Math.Max(.2, shooter.AttackSpeed);
                    return Math.Ceiling((deadline - shot) / cycle) * cycle * ExpectedCombatFirepower(shooter, enemy);
                }
            }
            return false;
        }

        readonly HashSet<ZObject> fastCaptureCandidates = new();

        void PlanScoutCapture(ZObject target, ZObject anchor, ZObject shooter)
        {
            var paced = new List<(ZObject Unit, double Speed)>();
            fastCaptureCandidates.Clear();
            foreach (var unit in units)
                if (unit != anchor && unit != shooter && FastCaptureCandidate(unit, target, anchor, shooter) && !DecisiveDuelRole(unit, out bool coveredShot) &&
                    (unit.AttackObject == null || !unit.WithinAttackRadius(unit.AttackObject) || coveredShot))
                {
                    fastCaptureCandidates.Add(unit);
                    if (!double.IsFinite(unit.AiFormationSpeedLimit)) continue;
                    paced.Add((unit, unit.AiFormationSpeedLimit));
                    unit.AiFormationSpeedLimit = double.PositiveInfinity;
                }
            try { PlanFreeCaptures(scoutsOnly: true); }
            finally
            {
                foreach (var (unit, speed) in paced)
                    if (!captureCircuit.ContainsKey(unit)) unit.AiFormationSpeedLimit = speed;
            }
        }

        void ResumeInterruptedCaptures()
        {
            if (level != ZBotDifficulty.Zod || EmergencyAtHome) return;
            foreach (var (unit, flag) in captureCircuit)
            {
                if (!Alive(unit) || unit.Owner != team || !CanPlanUnit(unit) || !world.CanCaptureFlag(team, flag) ||
                    world.AreAllied(team, flag.Owner) || assigned.ContainsKey(flag.Id) || IsFortGuard(unit) ||
                    unit.AttackObject != null || WithdrawalInProgress(unit) || unit.Waypoints.Count != 0 ||
                    InWithdrawalArea(unit, flag.CenterX, flag.CenterY)) continue;
                var order = ZWaypoint.Move(flag.CenterX, flag.CenterY);
                order.refId = flag.Id;
                double pace = unit.AiFormationSpeedLimit;
                unit.AiFormationSpeedLimit = double.PositiveInfinity;
                double travel = SalvageTravel(unit, flag.CenterX, flag.CenterY, boarding: true);
                if (travel >= CaptureDeadline(unit) || !CanShiftTerritorialCover(unit, flag, flag.CenterX, flag.CenterY, travel) ||
                    !CanTakeFlagAndExit(unit, flag, travel, out var exit) ||
                    !orders.SendFormationOrder(unit, order, "Resume capture after combat"))
                {
                    unit.AiFormationSpeedLimit = pace;
                    continue;
                }
                formationDetachedOrders[unit] = order;
                if (exit.mode == WpMode.Move) flagCaptureExits[unit] = (flag, exit);
            }
        }

        void PlanFreeCaptures(bool scoutsOnly = false)
        {
            using var timing = ZRuleProf.ProfileAi(ZRuleProf.AiTerritory);
            captureOptions.Clear();
            endedCircuits.Clear();
            foreach (var pair in captureCircuit)
                if (!Alive(pair.Key) || pair.Key.Owner != team ||
                    !GoingToFlag(pair.Key, pair.Value) && pair.Value.Owner != team &&
                    !(level == ZBotDifficulty.Zod && pair.Key.AttackObject is ZObject threat && threat.WithinAttackRadius(pair.Key)))
                    endedCircuits.Add(pair.Key);
            foreach (var unit in endedCircuits) captureCircuit.Remove(unit);

            foreach (var unit in units)
            {
                if (scoutsOnly && !fastCaptureCandidates.Contains(unit) || unit == armorSupport.Anchor) continue;
                if (!CanPlanUnit(unit) || HasMissionOtherThanCombat(unit) || HoldingSalvageOrder(unit) ||
                    IsFortGuard(unit) || InEngagedFormation(unit) || unit == sortieCrew ||
                    WithdrawalInProgress(unit) && !coveredRegroups.ContainsKey(unit) || unit == bridgeCutUnit || approvedFortRush.Contains(unit.Id) ||
                    !scoutsOnly && unit.AttackObject != null && unit.WithinAttackRadius(unit.AttackObject)) continue;
                captureCircuit.TryGetValue(unit, out var previous);
                bool continuing = previous != null && previous.Owner == team;
                if (continuing) captureCircuit.Remove(unit);
                bool canSwitch = unit.Waypoints.Count == 0 || orders.CanConsiderNewMission(unit);
                if (!canSwitch && world.Get(unit.Waypoints[0].refId)?.Type != "flag") continue;
                double deadline = CaptureDeadline(unit);
                foreach (var flag in objectives)
                {
                    if (flag.Type != "flag" || !canSwitch && !GoingToFlag(unit, flag) ||
                        !CanUseFlankFlag(unit, flag) &&
                        !(coveredRegroups.ContainsKey(unit) && world.CanCaptureFlag(team, flag) &&
                        !RepeatsStoppedApproach(unit, flag.Id, flag.CenterX, flag.CenterY)) ||
                        assigned.ContainsKey(flag.Id) && !GoingToFlag(unit, flag) ||
                        !ReviewFlagCandidate(unit, flag) ||
                        !CanReachTerritory(unit, flag, flag.CenterX, flag.CenterY, out double travel))
                        continue;
                    double capture = Math.Max(travel, world.FlagChangedAt(flag) + world.FlagHoldSec - world.Time);
                    // A short safe claim may finish before the next moving rendezvous review.
                    if (level == ZBotDifficulty.Zod && coveredRegroups.TryGetValue(unit, out var regroup) &&
                        regroup.Moving && (world.Time + capture >= regroup.ReviewAt ||
                        RouteDamage(unit, flag.CenterX, flag.CenterY, capture) > 0)) continue;
                    if (capture >= deadline) continue;
                    // Switching an expensive siege participant costs more than sending a spare scout.
                    double cost = 1 + capture * .14;
                    if (siegeCrew.Contains(unit) && unit.HasExplosives())
                    {
                        if (siegeMoves.TryGetValue(unit, out var siege) && siege.Target != null &&
                            Alive(siege.Target) && !stalledSiegePositions.ContainsKey(unit)) continue;
                        cost += capture * ZAiCombat.Firepower(unit) / Math.Max(1, friendlyFieldPower);
                    }
                    double value = CaptureObjectiveValue(flag, capture);
                    if (continuing && AreAdjacentTerritories(previous.ZoneIndex, flag.ZoneIndex))
                        value += FlagImportance(flag) / (1 + travel);
                    if (!AssessTerritorialRoute(unit, flag, flag.CenterX, flag.CenterY, out _, out double pressure)) continue;
                    double score = value / (cost * (1 + pressure));
                    captureOptions.Add((unit, flag, score, travel));
                }
            }

            if (captureOptions.Count > 1) ScoreCaptureCircuits();
            captureOptions.Sort((a, b) =>
            {
                int order = b.Score.CompareTo(a.Score);
                if (order == 0) order = a.Travel.CompareTo(b.Travel);
                if (order == 0) order = a.Unit.Id.CompareTo(b.Unit.Id);
                return order != 0 ? order : a.Flag.Id.CompareTo(b.Flag.Id);
            });
            foreach (var (unit, flag, _, travel) in captureOptions)
            {
                if (!CanPlanUnit(unit) || assigned.ContainsKey(flag.Id) && !GoingToFlag(unit, flag) ||
                    !CanShiftTerritorialCover(unit, flag, flag.CenterX, flag.CenterY, travel) ||
                    !CanTakeFlagAndExit(unit, flag, travel, out var exit)) continue;
                if (GoingToFlag(unit, flag)) orders.Reserve(unit.Id);
                else if (!Issue(unit, flag, WpMode.Move, urgent: true,
                    reason: lostTerritory.ContainsKey(flag) ? "Recover an exposed territory" : "Take an unopposed flag")) continue;
                captureCircuit[unit] = flag;
                if (scoutsOnly && armorSupport.Target is { PathMode: WpMode.Move } enemy)
                    RouteScoutAroundDuel(unit, flag, enemy);
                if (exit.mode == WpMode.Move) flagCaptureExits[unit] = (flag, exit);
            }
        }

        double CaptureDeadline(ZObject unit)
        {
            if (!double.IsFinite(fortResponseDeadline) || level != ZBotDifficulty.Zod) return fortResponseDeadline;
            // Do not idle a remote runner that cannot influence the breach.
            if (defenseFort != home || committedFortApproach.Unit == null || IsFortGuard(unit))
                return fortResponseDeadline;
            var enemy = committedFortApproach.Unit;
            if (unit.CanAttackObject(enemy) &&
                TimeToFire(unit, enemy, homeThreat.Deadline) <= homeThreat.Deadline) return fortResponseDeadline;
            if (home.GetCreationMovePoint(out int x, out int y) &&
                TryFortApproachPost(unit, committedFortApproach, x, y, homeThreat.Deadline,
                    out _, out _, out double arrival) && arrival <= homeThreat.Deadline) return fortResponseDeadline;
            return double.PositiveInfinity;
        }

        // Do not turn toward infantry at a flag while a peer tank closes from behind.
        // Use observed pursuit, never an opponent's queued orders.
        ZObject FlagPursuer(ZObject unit, ZObject defender, double capture)
        {
            if (level != ZBotDifficulty.Zod || !IsTankThreat(unit) || !defender.IsRobot) return null;
            ZObject first = null;
            double earliest = capture;
            foreach (var foe in enemies)
            {
                if (foe.Type != unit.Type || foe.Drivers.Count == 0 || foe.Stunned || !foe.CanAttackObject(unit) ||
                    !unit.CanAttackObject(foe) || !PursuingIsolationUnit(foe, unit)) continue;
                long dot = (long)(foe.CenterX - unit.CenterX) * (defender.CenterX - unit.CenterX) +
                           (long)(foe.CenterY - unit.CenterY) * (defender.CenterY - unit.CenterY);
                if (dot >= 0) continue;
                double fire = TimeToThreatenPosition(foe, unit, unit.CenterX, unit.CenterY, earliest);
                if (fire >= earliest || !SafeShot(unit, foe)) continue;
                // Closing on the pursuer moves away from the screen. Only value the
                // duel in isolation when the screen cannot cover our firing point.
                var (x, y) = FiringApproach(unit, foe);
                bool isolated = unit.Health >= foe.Health && unit.RangeTo(foe) == foe.RangeTo(unit) &&
                    !withdrawals.ContainsKey(unit.Id) && !CoveredApproach(unit, foe);
                if (isolated)
                    foreach (var guard in enemies)
                        if (guard != foe && guard.CanAttackObject(unit) &&
                            ZAiGeometry.DistanceSquared(guard, x, y) <= (long)guard.RangeTo(unit) * guard.RangeTo(unit))
                        {
                            isolated = false;
                            break;
                        }
                double exchange = Engagement(unit, foe);
                if (isolated) exchange = Math.Max(exchange, ZAiCombat.Exchange(unit, foe, true));
                if (!CanCommitAttack(unit, foe, exchange)) continue;
                earliest = fire;
                first = foe;
            }
            return first;
        }

        void PlanFlagOpportunities(FlagOpportunity opportunity)
        {
            bool safeExit = opportunity == FlagOpportunity.SafeExit;
            if (safeExit && level == ZBotDifficulty.Zod)
            {
                PlanFreeCaptures();
                return;
            }
            foreach (var unit in units)
            {
                if (unit == armorSupport.Anchor) continue;
                if (!CanPlanUnit(unit) || HasMissionOtherThanCombat(unit) || HoldingSalvageOrder(unit) ||
                    unit == fortReserve && gateReservePriority) continue;

                double deadline = CaptureDeadline(unit);
                double bestArrival = deadline, bestScore = 0;
                int bestTerritory = int.MaxValue;
                ZObject best = null;
                ZWaypoint bestExit = new ZWaypoint { mode = WpMode.None };
                foreach (var flag in world.Flags)
                {
                    if (world.AreAllied(team, flag.Owner) || !world.CanCaptureFlag(team, flag) ||
                        assigned.ContainsKey(flag.Id) && !GoingToFlag(unit, flag) ||
                        !sight.CanSee(flag.CenterX, flag.CenterY)) continue;
                    if (!safeExit && !AreAdjacentTerritories(world.GetZoneIndex(unit.CenterX, unit.CenterY), flag.ZoneIndex))
                        continue;
                    if (SpreadReviews && !ReviewFlagCandidate(unit, flag)) continue;
                    int territory = TerritorySteps(unit, flag);
                    if (level != ZBotDifficulty.Zod && territory > bestTerritory) continue;
                    if (!CanReachTerritory(unit, flag, flag.CenterX, flag.CenterY, out double eta) || eta >= deadline)
                        continue;
                    double capture = Math.Max(eta, world.FlagChangedAt(flag) + world.FlagHoldSec - world.Time);
                    if (capture >= deadline || !CanShiftTerritorialCover(unit, flag, flag.CenterX, flag.CenterY, eta))
                        continue;
                    double score = CaptureObjectiveValue(flag, capture) / (1 + capture * .14);
                    if ((level == ZBotDifficulty.Zod || territory == bestTerritory) && score <= bestScore) continue;
                    var exit = new ZWaypoint { mode = WpMode.None };
                    if (safeExit ? !CanTakeFlagAndExit(unit, flag, eta, out exit) :
                        !CanCompleteFlagRun(unit, flag, eta, requireClearWin: true) ||
                        !CanSwitchFromCombatToCapture(unit, flag) && unit.AttackObject?.IsUnit == true)
                        continue;
                    bestArrival = eta;
                    bestTerritory = territory;
                    bestScore = score;
                    best = flag;
                    bestExit = exit;
                }
                if (best == null) continue;
                if (!safeExit && FlagFireCover(unit, best) is ZObject defender && SafeShot(unit, defender) &&
                    CanCommitAttack(unit, defender) && TimeToFire(unit, defender, bestArrival) <= bestArrival)
                {
                    var pursuer = FlagPursuer(unit, defender, bestArrival);
                    if (pursuer != null && (SalvageOrder(unit, pursuer, WpMode.Attack) ||
                        Issue(unit, pursuer, WpMode.Attack, urgent: true, reason: "Face the pursuing tank before engaging flag infantry")))
                    {
                        orders.Reserve(unit.Id);
                        continue;
                    }
                    if (SalvageOrder(unit, defender, WpMode.Attack)) orders.Reserve(unit.Id);
                    else Issue(unit, defender, WpMode.Attack, urgent: true, reason: "Fight the defender of an adjacent flag");
                    if (orders.IsReserved(unit.Id)) continue;
                }
                if (GoingToFlag(unit, best)) orders.Reserve(unit.Id);
                else if (!Issue(unit, best, WpMode.Move, urgent: true,
                    reason: safeExit ? "Take a flag with a safe exit" : "Capture an adjacent flag with a decisive combat advantage")) continue;
                if (bestExit.mode == WpMode.Move) flagCaptureExits[unit] = (best, bestExit);
            }
        }

        bool AreAdjacentTerritories(int first, int second)
        {
            if (first < 0 || second < 0) return false;
            var a = world.Zones[first];
            var b = world.Zones[second];
            int overlapX = Math.Min(a.X + a.W, b.X + b.W) - Math.Max(a.X, b.X);
            int overlapY = Math.Min(a.Y + a.H, b.Y + b.H) - Math.Max(a.Y, b.Y);
            return overlapX >= 0 && overlapY >= 0 && (overlapX > 0 || overlapY > 0);
        }

        int[,] territorySteps;

        int TerritorySteps(ZObject unit, ZObject target) => target.IsFort ? 0 :
            TerritorySteps(unit.CenterX, unit.CenterY, target.CenterX, target.CenterY);

        int TerritorySteps(int fromX, int fromY, int toX, int toY)
        {
            int count = world.Zones.Count;
            int from = world.GetZoneIndex(fromX, fromY), to = world.GetZoneIndex(toX, toY);
            if (from < 0 || to < 0) return count;
            if (from == to) return 0;
            if (territorySteps == null || territorySteps.GetLength(0) != count)
            {
                territorySteps = new int[count, count];
                var open = new Queue<int>();
                for (int origin = 0; origin < count; origin++)
                {
                    for (int i = 0; i < count; i++) territorySteps[origin, i] = count;
                    territorySteps[origin, origin] = 0;
                    open.Enqueue(origin);
                    while (open.Count != 0)
                    {
                        int current = open.Dequeue();
                        for (int next = 0; next < count; next++)
                        {
                            if (territorySteps[origin, next] != count || !AreAdjacentTerritories(current, next)) continue;
                            territorySteps[origin, next] = territorySteps[origin, current] + 1;
                            open.Enqueue(next);
                        }
                    }
                }
            }
            return territorySteps[from, to];
        }

        bool HasEarlierTerritoryCapture(ZObject unit, double deadline)
        {
            foreach (var flag in objectives)
            {
                if (flag.Type != "flag" || world.AreAllied(team, flag.Owner) || !world.CanCaptureFlag(team, flag) ||
                    assigned.ContainsKey(flag.Id) && !GoingToFlag(unit, flag)) continue;
                double eta = SalvageTravel(unit, flag.CenterX, flag.CenterY, boarding: true, before: deadline);
                double capture = Math.Max(eta, world.FlagChangedAt(flag) + world.FlagHoldSec - world.Time);
                if (capture < deadline && CanCompleteFlagRun(unit, flag, eta, requireClearWin: true)) return true;
            }
            return false;
        }

        bool TryShelteredBuildingRaid(ZObject unit, ZObject cannon, bool allowWithdrawal = false)
        {
            if (unit.Minions.Count == 0 || EmergencyAtHome || unit == fortReserve || !cannon.CanAttackObject(unit))
                return false;
            var (x, y) = FiringApproach(unit, cannon);
            if (SquadCannonExposure(unit, x, y) != cannon) return false;
            var target = PickObjective(unit, out _, nearbyBuildingsOnly: true);
            if (target != null && Issue(unit, target, WpMode.Attack,
                reason: "Attack the exposed building without crossing cannon fire")) return true;
            // A follower can enter cannon range before the leader reaches its firing position.
            return allowWithdrawal && !cannon.WithinAttackRadius(unit) && cannon.Health > unit.Damage &&
                !HasFireSupport(unit, cannon) && SquadCannonExposure(unit, x, y, margin: 0) == cannon &&
                TryRetreat(unit, cannon, allowCover: true, anticipate: true);
        }

        void PlanAdjacentBuildingRaids()
        {
            foreach (var unit in units)
            {
                if (!CanPlanUnit(unit) || !unit.CanAttack() || HasMissionOtherThanCombat(unit) ||
                    unit == fortReserve && gateReservePriority) continue;
                var target = PickObjective(unit, out _, nearbyBuildingsOnly: true);
                if (target == null) continue;
                if (SalvageOrder(unit, target, WpMode.Attack)) orders.Reserve(unit.Id);
                else Issue(unit, target, WpMode.Attack, reason: "Destroy an adjacent territorial building before hostile contact");
            }
        }

        void PlanProductionRaids()
        {
            reviewedProductionRaids.Clear();
            foreach (var (flag, raid) in productionRaids)
            {
                bool sameProduction = raid.Factory.Building && !raid.Factory.Destroyed &&
                    raid.Factory.CurUnit == raid.Product &&
                    (!world.UseAi2026MissionContinuity || raid.Factory.ProductionCycle == raid.Cycle);
                if (flag.Owner == team)
                {
                    if (raid.Factory.Owner == team && sameProduction && NoticesProductionLoss(raid.Factory))
                    {
                        orders.DenyProduction(raid.Factory);
                        suspendedProduction[raid.Factory] = world.Time + 4;
                    }
                }
                else if (Alive(raid.Unit) && raid.Unit.Owner == team && GoingToFlag(raid.Unit, flag))
                {
                    if (world.UseAi2026MissionContinuity)
                    {
                        if (sameProduction && orders.IsSuicideMission(raid.Unit, flag))
                        {
                            orders.Reserve(raid.Unit.Id);
                            continue;
                        }
                        if (!sameProduction)
                        {
                            orders.ReleaseRaid(raid.Unit, raid.Factory);
                            reviewedProductionRaids.Add(flag);
                            continue;
                        }
                    }
                    if (raid.Factory.CurUnit == raid.Product && CanReachProductionBeforeLoss(raid.Unit, flag, raid.Factory, out _))
                    {
                        orders.Reserve(raid.Unit.Id);
                        continue;
                    }
                    double eta = SalvageTravel(raid.Unit, flag.CenterX, flag.CenterY, boarding: true);
                    if (!orders.IsReserved(raid.Unit.Id) && !CanCompleteFlagRun(raid.Unit, flag, eta, requireClearWin: true))
                        orders.Stop(raid.Unit, flag);
                }
                reviewedProductionRaids.Add(flag);
            }
            foreach (var flag in reviewedProductionRaids) productionRaids.Remove(flag);

            foreach (var unit in units) TryPlanProductionRaid(unit);
        }

        bool TryPlanProductionRaid(ZObject unit)
        {
            if (!CanPlanUnit(unit) || HasMissionOtherThanCombat(unit) || HoldingSalvageOrder(unit) ||
                unit.AttackObject?.IsUnit == true || unit == fortReserve && gateReservePriority) return false;
            ZObject flag = null, factory = null;
            double fastest = double.PositiveInfinity;
            foreach (var candidate in objectives)
            {
                if (candidate.Type != "flag" || world.AreAllied(team, candidate.Owner) ||
                    assigned.ContainsKey(candidate.Id) || !world.CanCaptureFlag(team, candidate)) continue;
                foreach (var building in candidate.LinkedObjects)
                {
                    double cap = unit.AiFormationSpeedLimit;
                    unit.AiFormationSpeedLimit = double.PositiveInfinity;
                    try
                    {
                        if (!CanReachProductionBeforeLoss(unit, candidate, building, out double arrival) || arrival >= fastest)
                            continue;
                        if (CanCompleteFlagRun(unit, candidate, arrival, requireClearWin: true)) continue;
                        flag = candidate;
                        factory = building;
                        fastest = arrival;
                    }
                    finally { unit.AiFormationSpeedLimit = cap; }
                }
            }
            if (flag == null) return false;
            var move = ZWaypoint.Move(flag.CenterX, flag.CenterY);
            move.refId = flag.Id;
            if (!orders.Send(unit, move, urgent: true, reason: "Deny a more valuable vehicle before losing the raiding unit",
                suicide: true, objective: factory)) return false;
            productionRaids[flag] = (unit, factory, factory.CurUnit, factory.ProductionCycle);
            return true;
        }

        bool HasProductionRaidOrder(ZObject unit) =>
            unit.Waypoints.Count != 0 && world.Get(unit.Waypoints[0].refId) is ZObject flag &&
            productionRaids.TryGetValue(flag, out var raid) && raid.Unit == unit && GoingToFlag(unit, flag);

        bool CanReachProductionBeforeLoss(ZObject unit, ZObject flag, ZObject factory, out double arrival)
        {
            arrival = double.PositiveInfinity;
            if (factory.Destroyed || factory.Type != "vehicle_factory" || factory.Owner != flag.Owner ||
                factory.ProductionProgress < 1d / 3 ||
                !world.CanInheritProduction(factory, team) || factory.CurUnit is not
                    ("medium" or "heavy" or "missile_launcher" or ZMTank.Type)) return false;
            double value = MobileBuildValue(unit) / Math.Max(1, unit.U?.group_amount ?? 1);
            foreach (var member in unit.Minions)
                if (Alive(member)) value += MobileBuildValue(member) / Math.Max(1, member.U?.group_amount ?? 1);
            if (!(world.S.Unit(factory.CurUnit)?.build_time > value)) return false;

            double deadline = Math.Min(factory.ProductionTimeLeft, fortResponseDeadline);
            double travel = SalvageTravel(unit, flag.CenterX, flag.CenterY, boarding: true, before: deadline);
            if (!double.IsFinite(travel)) return false;
            arrival = Math.Max(travel, world.FlagChangedAt(flag) + world.FlagHoldSec - world.Time) + (level == ZBotDifficulty.Zod ? 1 : 2);
            if (arrival + tuning.Tactics >= deadline) return false;
            double damage = RouteDamage(unit, flag.CenterX, flag.CenterY, travel);
            foreach (var enemy in enemies)
            {
                if (!enemy.IsUnit || enemy.Stunned || !enemy.CanAttackObject(unit)) continue;
                double impact = Math.Max(travel, TimeToThreatenPosition(enemy, unit, flag.CenterX, flag.CenterY, arrival));
                if (impact >= arrival) continue;
                damage += enemy.Damage * (1 + Math.Floor((arrival - impact) / Math.Max(.2, enemy.AttackSpeed)));
            }
            return damage < unit.Health;
        }


        void ProtectTimelyFlagRuns()
        {
            foreach (var unit in units)
            {
                if (orders.IsReserved(unit.Id) || unit.Stunned || unit.BehaviorDodging) continue;
                if (flagCaptureExits.Remove(unit, out var saved) && saved.Flag.Owner == team)
                {
                    foreach (var factory in saved.Flag.LinkedObjects)
                    {
                        if (!factory.IsProducer || factory.Owner != team || !factory.Building) continue;
                        if (NoticesProductionLoss(factory) && orders.DenyProduction(factory)) suspendedProduction[factory] = world.Time + 4;
                    }
                    if (!unit.WithinAttackRadius(unit.AttackObject) &&
                        orders.Send(unit, saved.Exit, urgent: true, reason: "Leave a captured flag before hostile contact")) continue;
                }
                if (unit.Waypoints.Count == 0 || unit.Waypoints[0].mode != WpMode.Move) continue;

                var flag = world.Get(unit.Waypoints[0].refId);
                if (flag != null && productionRaids.TryGetValue(flag, out var raid) && raid.Unit == unit) continue;
                bool divertingWithdrawal = flag?.Type != "flag" && WithdrawalInProgress(unit);
                if (divertingWithdrawal)
                {
                    int zone = world.GetZoneIndex(unit.CenterX, unit.CenterY);
                    flag = zone >= 0 ? world.Zones[zone].Flag : null;
                }
                if (flag?.Type != "flag" || world.AreAllied(team, flag.Owner) ||
                    !world.CanCaptureFlag(team, flag) || divertingWithdrawal &&
                    ZAiGeometry.DistanceSquared(unit, flag.CenterX, flag.CenterY) > 160L * 160) continue;

                double eta = SalvageTravel(unit, flag.CenterX, flag.CenterY, boarding: true);
                if (!double.IsFinite(eta) || divertingWithdrawal && eta > 7) continue;
                if (Math.Max(eta, world.FlagChangedAt(flag) + world.FlagHoldSec - world.Time) < fortResponseDeadline &&
                    CanTakeFlagAndExit(unit, flag, eta, out var exit))
                {
                    if (!divertingWithdrawal) orders.Reserve(unit.Id);
                    else if (!assigned.ContainsKey(flag.Id) &&
                        Issue(unit, flag, WpMode.Move, urgent: true, reason: "Take an unopposed flag before withdrawing"))
                    {
                        withdrawals.Remove(unit.Id);
                        activeWithdrawalMoves.Remove(unit);
                        approachRepositions.Remove(unit);
                    }
                    if (exit.mode == WpMode.Move && GoingToFlag(unit, flag)) flagCaptureExits[unit] = (flag, exit);
                    continue;
                }
                if (!divertingWithdrawal && !CanCompleteFlagRun(unit, flag, eta) &&
                    orders.Stop(unit, null))
                    world.DebugDecision?.Invoke(unit, "AI 2026", "Reconsider a capture whose safe window closed");
            }
        }

        void ReviewObservedFlagRuns()
        {
            if (level == ZBotDifficulty.Noob || confirmedApproaches.Count == 0 || world.Time < nextObservedCaptureReview) return;
            nextObservedCaptureReview = world.Time + Math.Max(1, tuning.Tactics);
            foreach (var unit in units)
            {
                if (orders.IsReserved(unit.Id) || unit.Stunned || unit.BehaviorDodging || unit.AttackObject != null ||
                    unit == fortReserve || IsFrontCover(unit) || HoldingSalvageOrder(unit) || !unit.CanOverwriteWP() ||
                    unit.PathMode != WpMode.Move || world.Get(unit.Waypoints[0].refId) is not { Type: "flag" } current ||
                    world.AreAllied(team, current.Owner)) continue;
                double travel = SalvageTravel(unit, current.CenterX, current.CenterY, boarding: true);
                if (!double.IsFinite(travel) || travel < 1) continue;
                bool contested = ObservedCaptureContested(unit, current, travel, out var threat);
                var alternate = FindObservedFlagAlternative(unit, current, travel, contested);
                if (alternate != null && Issue(unit, alternate, WpMode.Move, urgent: contested,
                    reason: contested ? "Redirect a capture before hostile reinforcements arrive" : "Exploit a flag opening after its defenders leave")) return;
                if (!contested || alternate != null) continue;
                if (!TryRegroupUnderThreat(unit, threat) && orders.Stop(unit, null))
                {
                    orders.Reserve(unit.Id);
                    world.DebugDecision?.Invoke(unit, "AI 2026", "Stop a flag advance before an unsupported fight");
                }
                return;
            }
        }

        ZObject FindObservedFlagAlternative(ZObject unit, ZObject current, double currentTravel, bool contested)
        {
            // With no race to abandon, only an observed departure can justify a diversion.
            if (!contested && level < ZBotDifficulty.Skilled) return null;
            double currentValue = FlagImportance(current) / (1 + currentTravel * .14);
            double best = currentValue * (contested ? .30 : 1.33);
            ZObject preferred = null;
            foreach (var flag in objectives)
            {
                if (flag == current || flag.Type != "flag" || world.AreAllied(team, flag.Owner) || !world.CanCaptureFlag(team, flag) ||
                    assigned.ContainsKey(flag.Id) || InWithdrawalArea(unit, flag.CenterX, flag.CenterY)) continue;
                // DepartureOpening decreases with arrival time. Even immediate arrival
                // must offer a large enough opening before we price a distant route.
                double opportunity = OpeningBonus(0);
                if (!contested && opportunity <= 0 ||
                    FlagImportance(flag) * (1 + opportunity * .5) <= best) continue;
                if (!CanReachTerritory(unit, flag, flag.CenterX, flag.CenterY, out double eta) ||
                    eta >= fortResponseDeadline) continue;
                double opening = opportunity > 0 ? OpeningBonus(eta) : 0;
                double OpeningBonus(double arrival)
                {
                    if (level < ZBotDifficulty.Skilled) return 0;
                    double bonus = 0;
                    foreach (var guard in confirmedApproaches.Keys)
                        bonus = Math.Max(bonus, DepartureOpening(guard, unit, flag, arrival));
                    return bonus;
                }
                if (!contested && opening <= 0) continue;
                double value = FlagImportance(flag) / (1 + eta * .14) * (1 + opening * .5);
                if (value <= best || ExposedCrateOnLeg(unit, flag.CenterX, flag.CenterY, eta + 3) != null ||
                    !CanCompleteFlagRun(unit, flag, eta)) continue;
                best = value;
                preferred = flag;
            }
            return preferred;
        }

        bool ObservedCaptureContested(ZObject runner, ZObject flag, double travel, out ZObject threat)
        {
            threat = null;
            if (confirmedApproaches.Count == 0 || !double.IsFinite(travel) || travel < 1) return false;
            double earliest = double.PositiveInfinity, hostilePower = 0;
            int opposingUnits = 0;
            foreach (var (enemy, _) in confirmedApproaches)
            {
                if (!enemy.CanAttackObject(runner)) continue;
                double arrival = ObservedApproachArrival(enemy, flag, out double confidence, includeTerritory: false);
                if (!double.IsFinite(arrival) || confidence < (level == ZBotDifficulty.Noob ? .75 : .58)) continue;
                double fireAt = TimeToThreatenPosition(enemy, runner, flag.CenterX, flag.CenterY, travel + 2);
                if (fireAt > travel + 2 || DepartureOpening(enemy, runner, flag, travel) > 0) continue;
                hostilePower += ZAiCombat.Power(enemy) * confidence;
                opposingUnits++;
                if (fireAt >= earliest) continue;
                earliest = fireAt;
                threat = enemy;
            }
            if (threat == null) return false;
            double available = ZAiCombat.Power(runner);
            if (IsRobotAgainstTank(runner, threat)) available *= .65;
            if (opposingUnits == 1) available = CalibrateForecast(runner, threat, available, isolated: true);
            if (hostilePower <= available * 1.12) return false;
            foreach (var ally in allies)
            {
                if (ally == runner || ally.IsMinion || ally.Stunned || !ally.CanAttackObject(threat) || !SafeShot(ally, threat)) continue;
                int range = Math.Max(56, ally.RangeTo(threat));
                double gap = ZAiGeometry.Distance(ally, flag);
                bool alreadyCovering = gap <= range &&
                    !world.EngageBarrierBetween(ally.CenterX, ally.CenterY, flag.CenterX, flag.CenterY) &&
                    (ally.PathMode != WpMode.Move || ZAiGeometry.DistanceSquared(flag, ally.Waypoints[0].x, ally.Waypoints[0].y) <= (long)range * range);
                if (!alreadyCovering && !GoingToFlag(ally, flag) && ally.AttackObject != threat &&
                    !SalvageOrder(ally, threat, WpMode.Attack)) continue;
                double fireBy = earliest + Math.Min(2.5, Math.Max(.75, runner.Health / Math.Max(1, ExpectedCombatFirepower(threat, runner))));
                double portion = Math.Clamp((gap - range * .85) / Math.Max(1, gap), 0, 1);
                int x = ally.CenterX + (int)((flag.CenterX - ally.CenterX) * portion);
                int y = ally.CenterY + (int)((flag.CenterY - ally.CenterY) * portion);
                double eta = alreadyCovering ? ally.AiWeaponWait :
                    Math.Max(ally.AiWeaponWait, SalvageTravel(ally, x, y, before: fireBy));
                if (!alreadyCovering && world.EngageBarrierBetween(x, y, flag.CenterX, flag.CenterY)) continue;
                if (eta <= fireBy) available += ZAiCombat.Power(ally) * .85;
                if (available * 1.12 >= hostilePower) return false;
            }
            return true;
        }

        double DepartureOpening(ZObject guard, ZObject runner, ZObject flag, double captureEta)
        {
            if (!confirmedApproaches.TryGetValue(guard, out var intent) || !guard.CanAttackObject(runner) ||
                !double.IsFinite(captureEta) || !contacts.TryGetValue(guard.Id, out var motion)) return 0;
            int range = guard.RangeTo(runner);
            double startX = intent.StartX - flag.CenterX, startY = intent.StartY - flag.CenterY;
            double cover = range + 55;
            if (startX * startX + startY * startY > cover * cover) return 0;
            double dx = guard.CenterX - flag.CenterX, dy = guard.CenterY - flag.CenterY;
            double distance = Math.Sqrt(dx * dx + dy * dy);
            double outward = (dx * motion.Vx + dy * motion.Vy) / Math.Max(1, distance);
            if (outward < 3 || distance <= range || !InApproachObservationRange(guard, flag)) return 0;
            double destinationX = intent.X - flag.CenterX, destinationY = intent.Y - flag.CenterY;
            if (destinationX * destinationX + destinationY * destinationY <= cover * cover) return 0;
            // The guard can change its order. Its fastest plausible return bounds the opportunity.
            double returnToFire = TimeToThreatenPosition(guard, runner, flag.CenterX, flag.CenterY, ApproachHorizon) + 1.25;
            return Math.Clamp((returnToFire - captureEta - 1) / 5, 0, 1);
        }
    }
}

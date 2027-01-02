using System;
using System.Collections.Generic;

namespace OpenZ.Sim
{
    internal sealed partial class ZAi2026
    {
        readonly List<(ZObject Unit, ZObject Flag, ZWaypoint Post)> frontScreen = new(6);
        readonly List<(ZObject Unit, ZObject Flag, ZWaypoint Post)> nextFrontScreen = new(6);
        readonly List<(ZObject Flag, ZObject Contact, ZUnitSettings Threat, double Pressure, double Score)> defensiveAxes = new();
        readonly Dictionary<ZObject, (ZObject Enemy, double Arrival)> flagThreats = new();
        // Remember ownership changes separately from the transient danger at a flag.
        readonly Dictionary<ZObject, double> lostTerritory = new();

        double RecoveryValue(ZObject flag, double travel)
        {
            double value = FlagImportance(flag);
            if (level != ZBotDifficulty.Zod || !lostTerritory.TryGetValue(flag, out double lostAt)) return value;
            // Relative age raises the value of neglected flags without making a long journey free.
            double age = Math.Max(0, world.Time - lostAt);
            return value * (2 + Math.Log(1 + age / (tuning.Strategy + travel)));
        }
        readonly Dictionary<ZObject, Team> knownFlagOwners = new();

        void ObserveTerritoryChanges()
        {
            foreach (var flag in world.Flags)
            {
                if (!world.AreAllied(team, flag.Owner) && !sight.CanSee(flag.CenterX, flag.CenterY, false)) continue;
                if (world.AreAllied(team, flag.Owner)) lostTerritory.Remove(flag);
                else if (knownFlagOwners.TryGetValue(flag, out var previous) && world.AreAllied(team, previous))
                    lostTerritory.TryAdd(flag, world.Time);
                knownFlagOwners[flag] = flag.Owner;
            }
        }

        double nextScreenReview;
        (ZObject Unit, ZObject Flag, ZObject Enemy, ZWaypoint Order) flagDefense;
        double nextFlagDefense;

        void DefendThreatenedFlag()
        {
            if (EmergencyAtHome)
            {
                ReleaseFlagDefense();
                return;
            }
            if (world.Time < nextFlagDefense)
            {
                if (flagDefense.Unit != null && MaintainsDefense(flagDefense.Unit, flagDefense.Order))
                {
                    if (flagDefense.Unit.Kind == ZKind.Vehicle && AvoidDriverExposure(flagDefense.Unit, flagDefense.Order))
                    {
                        flagDefense = default;
                        return;
                    }
                    orders.Reserve(flagDefense.Unit.Id);
                }
                return;
            }
            nextFlagDefense = world.Time + Math.Max(.75, tuning.Tactics);
            ReviewFlagThreats();
            // Keep the accepted interception while the same runner is still on course.
            var (guard, objective, runner, route) = flagDefense;
            // A defender can be just outside the planned post after path correction.
            // Reassess the runner from the gun's actual position, even while firing at its escort.
            if (level == ZBotDifficulty.Zod && !sight.HasLimitedInformation && runner != null &&
                route.mode == WpMode.Move && Alive(guard) && guard.Owner == team &&
                (guard.Waypoints.Count == 0 || MaintainsDefense(guard, route)) &&
                AvailableTerritorialDefender(guard) && Alive(runner) && enemies.Contains(runner) &&
                flagThreats.ContainsKey(objective) && ApproachingCapture(runner, objective) &&
                guard.CanAttackObject(runner) && SafeShot(guard, runner) && !ShouldWithdraw(guard, runner) &&
                ZAiGeometry.Distance(guard, runner) <= guard.RangeTo(runner) + runner.AiTravelSpeed * guard.AttackSpeed)
            {
                double remaining = FlagThreatArrival(runner, objective);
                if (double.IsFinite(remaining) && guard.AiWeaponWait < remaining && !CanStopFlagRunner(runner, remaining) &&
                    !world.EngageBarrierBetween(guard.CenterX, guard.CenterY, runner.CenterX, runner.CenterY) &&
                    RouteDamage(guard, guard.CenterX, guard.CenterY, guard.AttackSpeed + tuning.Tactics) < guard.Health * .35)
                {
                    if (guard.WithinAttackRadius(runner) &&
                        Issue(guard, runner, WpMode.Attack, urgent: true, reason: "Cover a runner from the actual intercept position"))
                        flagDefense = (guard, objective, runner, guard.Waypoints[0]);
                    orders.Reserve(guard.Id);
                    return;
                }
            }
            // The first runner may change while this guard is already covering another approach.
            double deadlineForRunner = double.PositiveInfinity;
            if (runner != null && !sight.HasLimitedInformation && level >= ZBotDifficulty.Skilled &&
                flagThreats.TryGetValue(objective, out var current) && Alive(runner) && enemies.Contains(runner) &&
                ApproachingCapture(runner, objective) && route.mode == WpMode.Move &&
                Alive(guard) && guard.Owner == team && CanRespondToContact(guard, runner) && MaintainsDefense(guard, route))
                deadlineForRunner = current.Enemy == runner ? current.Arrival :
                    level == ZBotDifficulty.Zod ? FlagThreatArrival(runner, objective) : double.PositiveInfinity;
            if (double.IsFinite(deadlineForRunner) && !CanStopFlagRunner(runner, deadlineForRunner))
            {
                if (guard.WithinAttackRadius(runner) && !ShouldWithdraw(guard, runner) &&
                    Issue(guard, runner, WpMode.Attack, urgent: true, reason: "Fire at the approaching flag runner"))
                {
                    flagDefense = (guard, objective, runner, guard.Waypoints[0]);
                    orders.Reserve(guard.Id);
                    return;
                }
                if (guard.IsMoving && !UnderActiveFire(guard) &&
                    SalvageTravel(guard, route.x, route.y) < deadlineForRunner &&
                    RouteDamage(guard, route.x, route.y, deadlineForRunner) < guard.Health * .35)
                {
                    orders.Reserve(guard.Id);
                    return;
                }
            }
            ZObject defender = null, threatened = null, intruder = null;
            ZWaypoint defense = default;
            double best = 0;
            int bestTerritory = int.MaxValue;
            bool atCapacity = world.UnitLimitReached(team);
            foreach (var flag in world.Flags)
            {
                double importance = FlagImportance(flag);
                if (flag.Owner == team)
                {
                    if (!flagThreats.TryGetValue(flag, out var risk)) continue;
                    double output = atCapacity ? 0 : ImminentFlagOutput(flag);
                    // An earlier approach can be covered already or unreachable from this side of the front.
                    if (!ReviewRunner(risk.Enemy, risk.Arrival) && level == ZBotDifficulty.Zod && !sight.HasLimitedInformation)
                        foreach (var other in enemies)
                            if (other != risk.Enemy && ApproachingCapture(other, flag))
                            {
                                double eta = FlagThreatArrival(other, flag);
                                if (double.IsFinite(eta)) ReviewRunner(other, eta);
                            }

                    bool ReviewRunner(ZObject enemy, double arrival)
                    {
                        if (CanStopFlagRunner(enemy, arrival)) return false;
                        bool viable = false;
                        foreach (var unit in units)
                        {
                            bool emergencyRedirect = arrival <= 3 && reservedAdvanceRallies.Contains(unit.Id) &&
                                unit.WithinAttackRadius(enemy) && CanCommitAttack(unit, enemy);
                            if (!CanRespondToContact(unit, enemy, emergencyRedirect) ||
                                !TryFlagDefenseOrder(unit, enemy, flag, arrival, out var order, out double eta)) continue;
                            if (emergencyRedirect && (order.mode != WpMode.Attack || eta > arrival ||
                                ExpectedCombatFirepower(unit, enemy) * (arrival - eta + unit.AttackSpeed) < enemy.Health * .85)) continue;
                            var (x, y) = order.mode == WpMode.Move ? (order.x, order.y) : FiringApproach(unit, enemy);
                            if (!CanShiftTerritorialCover(unit, flag, x, y, eta)) continue;
                            double late = Math.Max(0, eta - arrival);
                            double value = importance * (1 + output) *
                                (1 + Math.Min(1, unit.Damage / (double)Math.Max(1, enemy.Health))) /
                                (1 + .18 * eta + .08 * arrival + .12 * late);
                            if (unit == flagDefense.Unit && flag == flagDefense.Flag) value *= 1.35;
                            if (order.mode == WpMode.Move && !EmergencyAtHome && output == 0 &&
                                !unit.WithinAttackRadius(enemy) && PreferFactoryClaim(unit, flag, eta, value)) continue;
                            viable = true;
                            Consider(unit, flag, enemy, order, value);
                        }
                        return viable;
                    }
                    continue;
                }
                if (intruder != null || !CanConsiderTerritorialCapture(flag, atCapacity, out bool recover, out bool canSteal)) continue;
                double deadline = double.PositiveInfinity;
                if (!recover)
                {
                    // With no lost territory at stake, we must arrive before at least one build completes.
                    deadline = 0;
                    foreach (var site in flag.LinkedObjects)
                        if (site.IsProducer && !site.IsFort && Alive(site) && site.Building &&
                            world.CanInheritProduction(site, team) && site.CurUnit != null)
                            deadline = Math.Max(deadline, site.ProductionTimeLeft - .5);
                    if (deadline <= Math.Max(0, world.FlagChangedAt(flag) + world.FlagHoldSec - world.Time)) continue;
                }
                foreach (var unit in units)
                {
                    if (!AvailableTerritorialDefender(unit) || unit.AttackObject != null ||
                        assigned.ContainsKey(flag.Id) && !GoingToFlag(unit, flag) || !CanUseFlankFlag(unit, flag)) continue;
                    // Reachability and production deadlines are cheaper than forecasting
                    // every possible enemy interception. Pressure can only reduce the score.
                    int territory = level == ZBotDifficulty.Zod ? 0 : TerritorySteps(unit, flag);
                    if (territory > bestTerritory || !ReviewFlagCandidate(unit, flag) ||
                        !recover && OptimisticFlagTime(unit, flag, NaturalRushSpeed(unit)) >= deadline ||
                        !CanReachTerritory(unit, flag, flag.CenterX, flag.CenterY, out double eta)) continue;
                    double output = canSteal ? ImminentFlagOutput(flag, eta, capture: true) : 0;
                    if (!recover && output <= 0) continue;
                    double benefit = RecoveryValue(flag, eta) * (recover ? 1 + 2 * output : 2 * output);
                    double continuity = unit == flagDefense.Unit && flag == flagDefense.Flag ? 1.35 : 1;
                    if (territory == bestTerritory && benefit / (1 + .18 * eta) * continuity <= best) continue;
                    if (!AssessTerritorialRoute(unit, flag, flag.CenterX, flag.CenterY, out _, out double pressure)) continue;
                    double value = benefit / ((1 + .18 * eta) * (1 + pressure)) * continuity;
                    if (territory == bestTerritory && value <= best) continue;
                    if (!CanCompleteFlagRun(unit, flag, eta) ||
                        !CanTakeFlagAndExit(unit, flag, eta, out _) &&
                        !CanHoldTerritory(unit, flag, flag.CenterX, flag.CenterY, eta)) continue;
                    var order = ZWaypoint.Move(flag.CenterX, flag.CenterY);
                    order.refId = flag.Id;
                    Consider(unit, flag, null, order, value);
                }
            }
            if (defender == null)
            {
                // Clearing a blocking object temporarily puts Attack ahead of the accepted move.
                // Keep the assignment for reassessment without reserving the unit or reissuing the move.
                if (runner != null && route.mode == WpMode.Move && Alive(guard) && guard.Owner == team &&
                    guard.Waypoints.Count > 1 && guard.Waypoints[0].mode == WpMode.Attack &&
                    world.Get(guard.Waypoints[0].refId) is { IsDestroyableImpass: true } &&
                    guard.Waypoints[1] is { mode: WpMode.Move } next && next.refId == route.refId &&
                    next.x == route.x && next.y == route.y && AvailableTerritorialDefender(guard) &&
                    flagThreats.TryGetValue(objective, out var threat) && threat.Enemy == runner &&
                    !CanStopFlagRunner(runner, threat.Arrival))
                    return;
                ReleaseFlagDefense();
                return;
            }
            if (level == ZBotDifficulty.Zod && intruder != null && defense.mode == WpMode.Move &&
                CanFireWhileWithdrawing(defender) && orders.FlagClaim(defender) is ZObject claim &&
                !world.AreAllied(team, claim.Owner) && GoingToFlag(defender, claim) &&
                intruder.Minions.Exists(member => member.AttackObject == defender && !member.GhillieHiddenFrom(team) &&
                    sight.CanSee(member.CenterX, member.CenterY, member.IsMobile) && member.WithinAttackRadius(defender) &&
                    defender.CanAttackObject(member) && defender.WithinAttackRadius(member) && SafeShot(defender, member)))
            {
                orders.Reserve(defender.Id);
                return;
            }
            string reason = intruder != null ? "Intercept a threat to an owned flag" : lostTerritory.ContainsKey(threatened)
                ? "Recover threatened territory" : "Capture a flag before valuable production completes";
            bool redirecting = reservedAdvanceRallies.Contains(defender.Id);
            if (redirecting) orders.ReleaseReservation(defender.Id);
            if (!MaintainsDefense(defender, defense) &&
                !orders.Send(defender, defense, urgent: true, reason: reason,
                    objective: intruder != null ? threatened : null, guard: intruder != null))
            {
                if (redirecting) orders.Reserve(defender.Id);
                return;
            }
            if (redirecting) advanceRallies.Remove(defender);
            if (defender != flagDefense.Unit) ReleaseFlagDefense();
            flagDefense = (defender, threatened, intruder, defense);
            if (intruder != null && defense.mode == WpMode.Move && IndependentFlagIntercept(defender, intruder, threatened))
            {
                formationDetachedOrders[defender] = defense;
                defender.AiFormationSpeedLimit = double.PositiveInfinity;
            }
            orders.Reserve(defender.Id);

            void Consider(ZObject unit, ZObject flag, ZObject enemy, ZWaypoint order, double value)
            {
                // Cover an owned territory with a confirmed threat before considering fresh capture opportunities.
                if (intruder != null && enemy == null) return;
                int territory = level == ZBotDifficulty.Zod ? 0 : TerritorySteps(unit, flag);
                if ((enemy == null || intruder != null) && (territory > bestTerritory || territory == bestTerritory && value <= best)) return;
                (defender, threatened, intruder, defense, best) = (unit, flag, enemy, order, value);
                bestTerritory = territory;
            }
        }

        void ReviewFlagThreats()
        {
            flagThreats.Clear();
            foreach (var flag in world.Flags)
            {
                if (flag.Owner != team) continue;
                double first = double.PositiveInfinity;
                ZObject capturer = null;
                foreach (var enemy in enemies)
                {
                    double eta = Math.Min(FlagThreatArrival(enemy, flag), TerritorialEquipmentThreatArrival(enemy, flag));
                    if (eta >= first) continue;
                    first = eta;
                    capturer = enemy;
                }
                if (capturer == null) continue;
                flagThreats.Add(flag, (capturer, first));
            }
        }

        double TerritorialEquipmentThreatArrival(ZObject enemy, ZObject flag)
        {
            if (!enemy.IsUnit || enemy.Stunned || enemy.IsMinion) return double.PositiveInfinity;
            var target = enemy.AttackObject;
            if (target == null && level >= ZBotDifficulty.Skilled && !sight.HasLimitedInformation &&
                enemy.Waypoints.Count != 0 && enemy.Waypoints[0] is { mode: WpMode.Attack or WpMode.Agro } order)
                target = world.Get(order.refId);
            if (target == null || !Alive(target) || !world.AreAllied(team, target.Owner) || !enemy.CanAttackObject(target) ||
                (target.Kind != ZKind.Cannon && !target.IsProducer) || target.IsFort ||
                world.GetZoneIndex(target.CenterX, target.CenterY) != flag.ZoneIndex) return double.PositiveInfinity;
            if (enemy.WithinAttackRadius(target)) return Math.Max(0, enemy.AiWeaponWait);
            if (level < ZBotDifficulty.Skilled || !enemy.CanMove) return double.PositiveInfinity;
            var (x, y) = FiringApproach(enemy, target);
            return Math.Max(enemy.AiWeaponWait, SalvageTravel(enemy, x, y, before: tuning.FortHorizon));
        }

        bool CanConsiderTerritorialCapture(ZObject flag, bool atCapacity, out bool recover, out bool canSteal)
        {
            recover = lostTerritory.ContainsKey(flag);
            canSteal = level == ZBotDifficulty.Zod && !atCapacity;
            if (world.AreAllied(team, flag.Owner) || !world.CanCaptureFlag(team, flag) || !sight.CanSee(flag.CenterX, flag.CenterY))
                return false;
            if (recover) return true;
            if (!canSteal) return false;
            foreach (var site in flag.LinkedObjects)
                if (site.Building && site.ProductionTimeLeft > 0 && world.CanInheritProduction(site, team)) return true;
            return false;
        }

        double ImminentFlagOutput(ZObject flag, double arrival = 0, bool capture = false)
        {
            if (capture) arrival = Math.Max(arrival, world.FlagChangedAt(flag) + world.FlagHoldSec - world.Time);
            double value = 0;
            double reference = Math.Max(1, world.S.Unit("jeep")?.build_time ?? 81);
            foreach (var site in flag.LinkedObjects)
            {
                if (!site.IsProducer || site.IsFort || !Alive(site) || !site.Building ||
                    (capture ? !world.CanInheritProduction(site, team) : site.Owner != team) ||
                    site.CurUnit == null || world.S.Unit(site.CurUnit) is not ZUnitSettings output) continue;
                double remaining = site.ProductionTimeLeft - arrival;
                if (capture && remaining <= .5) continue;
                // In the absence of currency, nominal production time measures the investment in the unit.
                double cost = Math.Clamp(output.build_time / reference, .5, 4);
                double horizon = (level >= ZBotDifficulty.Skilled ? 14 : 9) + 4 * cost;
                value += cost * .4 * Math.Max(0, 1 - remaining / horizon);
            }
            return Math.Min(1.75, value);
        }

        bool CanRespondToContact(ZObject unit, ZObject enemy, bool emergencyRedirect = false) => AvailableTerritorialDefender(unit, emergencyRedirect) &&
            (unit.AttackObject == null || unit.AttackObject == enemy) && unit.CanAttackObject(enemy) && SafeShot(unit, enemy);

        bool AvailableTerritorialDefender(ZObject unit, bool emergencyRedirect = false) =>
            (emergencyRedirect || !orders.IsReserved(unit.Id)) && unit != sortieCrew && unit != diversionUnit &&
            (unit != fortReserve || !gateReservePriority && !homeThreatened) && !siegeCrew.Contains(unit) &&
            !unit.Stunned && !unit.BehaviorDodging && unit.CanOverwriteWP() && !HasMissionOtherThanCombat(unit) &&
            !HoldingSalvageOrder(unit) && !WithdrawalInProgress(unit) && !ClosingOnProductionFlag(unit) &&
            !OpeningIdle(unit);

        double FlagThreatArrival(ZObject enemy, ZObject flag)
        {
            if (enemy.Kind is not (ZKind.Robot or ZKind.Vehicle) || !enemy.CanMove || enemy.IsShuttle ||
                enemy.IsFortDefender || enemy.IsMinion || enemy.Stunned || !world.CanCaptureFlag(enemy.Owner, flag))
                return double.PositiveInfinity;
            double dx = flag.CenterX - enemy.CenterX, dy = flag.CenterY - enemy.CenterY;
            if ((AfterOpening || level >= ZBotDifficulty.Skilled && !sight.HasLimitedInformation) && ApproachingCapture(enemy, flag))
                return SalvageTravel(enemy, flag.CenterX, flag.CenterY, boarding: true);
            double observed = ObservedApproachArrival(enemy, flag, out double confidence, capture: true);
            if (double.IsFinite(observed) && confidence >= .72) return observed;
            if (!AfterOpening && !world.UseAi2026ObservedApproaches && !sight.HasLimitedInformation &&
                (ApproachingCapture(enemy, flag) ||
                 enemy.Waypoints.Count != 0 && enemy.Waypoints[0] is { mode: WpMode.Move or WpMode.ForceMove } move &&
                 Math.Abs(move.x - flag.CenterX) * 2 < enemy.WidthPix + flag.WidthPix &&
                 Math.Abs(move.y - flag.CenterY) * 2 < enemy.HeightPix + flag.HeightPix))
                return SalvageTravel(enemy, flag.CenterX, flag.CenterY, boarding: true);
            if (!contacts.TryGetValue(enemy.Id, out var motion)) return double.PositiveInfinity;
            double speed = Math.Sqrt(motion.Vx * motion.Vx + motion.Vy * motion.Vy);
            if (speed < 2) return double.PositiveInfinity;
            double forward = (dx * motion.Vx + dy * motion.Vy) / speed;
            double lateral = Math.Abs(dx * motion.Vy - dy * motion.Vx) / speed;
            if (forward <= 0 || lateral > Math.Min(80, 28 + .22 * forward) ||
                world.EngageBarrierBetween(enemy.CenterX, enemy.CenterY, flag.CenterX, flag.CenterY))
                return double.PositiveInfinity;
            double visualArrival = SalvageTravel(enemy, flag.CenterX, flag.CenterY, boarding: true,
                before: world.UseAi2026ObservedApproaches ? 10 + ZConst.TICK : double.PositiveInfinity);
            return !world.UseAi2026ObservedApproaches || visualArrival <= 10 ? visualArrival : double.PositiveInfinity;
        }

        // Keep ordinary group pacing for a single advance. A second runner may need
        // an independent defender if no one can intercept the primary approach.
        bool IndependentFlagIntercept(ZObject unit, ZObject enemy, ZObject flag) =>
            level == ZBotDifficulty.Zod && !sight.HasLimitedInformation && ApproachingCapture(enemy, flag) &&
            (unit.Kind == ZKind.Vehicle && double.IsFinite(unit.AiFormationSpeedLimit) ||
                flagThreats.TryGetValue(flag, out var risk) && risk.Enemy != enemy ||
                flagDefense.Unit == unit && flagDefense.Enemy == enemy && formationDetachedOrders.ContainsKey(unit));

        bool PreferFactoryClaim(ZObject unit, ZObject defended, double timeToPost, double defenseValue)
        {
            foreach (var flag in world.Flags)
            {
                if (flag.Owner == Team.Neutral || world.AreAllied(team, flag.Owner) ||
                    FlagImportance(flag) <= FlagImportance(defended) ||
                    !flag.LinkedObjects.Exists(site => site.IsProducer && !site.IsFort && Alive(site)) ||
                    assigned.ContainsKey(flag.Id) && !GoingToFlag(unit, flag) ||
                    !CanUseFlankFlag(unit, flag) || !ReviewFlagCandidate(unit, flag) ||
                    OptimisticFlagTime(unit, flag, NaturalRushSpeed(unit)) >= timeToPost) continue;
                double capture = Math.Max(ProductionClaimTime(unit, flag, timeToPost),
                    world.FlagChangedAt(flag) + world.FlagHoldSec - world.Time);
                if (capture >= timeToPost || CaptureObjectiveValue(flag, capture) / (1 + .18 * capture) <= defenseValue ||
                    RouteDamage(unit, flag.CenterX, flag.CenterY, capture) > 0) continue;
                if (CanShiftTerritorialCover(unit, flag, flag.CenterX, flag.CenterY, capture) &&
                    CanTakeFlagAndExit(unit, flag, capture, out _)) return true;
            }
            return false;
        }
        bool TryFlagDefenseOrder(ZObject unit, ZObject enemy, ZObject flag, double arrival, out ZWaypoint order, out double eta)
        {
            bool independent = IndependentFlagIntercept(unit, enemy, flag);
            // Estimate an independent interception at the same pace that will apply on dispatch.
            double cap = unit.AiFormationSpeedLimit;
            if (independent)
                unit.AiFormationSpeedLimit = double.PositiveInfinity;
            try { return PlanFlagDefenseOrder(unit, enemy, flag, arrival, independent, out order, out eta); }
            finally { unit.AiFormationSpeedLimit = cap; }
        }

        bool CanStopAtIntercept(ZObject unit, ZObject runner, ZWaypoint post, double meet, double deadline)
        {
            double damage = ExpectedCombatFirepower(unit, runner) * (deadline - Math.Max(meet, unit.AiWeaponWait));
            if (damage >= runner.Health) return true;
            if (level != ZBotDifficulty.Zod || !unit.IsRobot) return false;
            foreach (var member in unit.Minions)
            {
                if (!Alive(member) || member.Stunned || !member.CanAttackObject(runner) ||
                    member.RangeTo(runner) < unit.RangeTo(runner) || member.AiWeaponWait >= deadline) continue;
                double travel = SalvageTravel(member, post.x, post.y, before: deadline);
                if (!double.IsFinite(travel)) continue;
                double ready = Math.Max(meet, Math.Max(travel, member.AiWeaponWait));
                damage += ExpectedCombatFirepower(member, runner) * (deadline - ready);
                if (damage >= runner.Health) return true;
            }
            return false;
        }

        bool PlanFlagDefenseOrder(ZObject unit, ZObject enemy, ZObject flag, double arrival, bool independent, out ZWaypoint order, out double eta)
        {
            order = default;
            eta = TimeToFire(unit, enemy, double.PositiveInfinity);
            if (double.IsFinite(eta) &&
                (unit.WithinAttackRadius(enemy) && !ShouldWithdraw(unit, enemy) &&
                    (!AfterOpening || CanCommitAttack(unit, enemy)) ||
                eta <= arrival && !enemy.IsMoving && (sight.HasLimitedInformation || !ApproachingCapture(enemy, flag)) && CanCommitAttack(unit, enemy)) &&
                TimeBeforeNeutralized(unit, enemy) > eta + unit.AttackSpeed)
            {
                var (x, y) = unit.WithinAttackRadius(enemy) ? (unit.CenterX, unit.CenterY) : FiringApproach(unit, enemy);
                if (CanHoldTerritory(unit, flag, x, y, eta))
                {
                    order = new ZWaypoint { mode = WpMode.Attack, refId = enemy.Id, x = enemy.CenterX,
                        y = enemy.CenterY, attackTo = true };
                    return true;
                }
            }
            // A runner can cross the firing arc long before a defender reaches the flag.
            if (level >= ZBotDifficulty.Skilled && !sight.HasLimitedInformation && enemy.IsMoving &&
                ApproachingCapture(enemy, flag) && !unit.WithinAttackRadius(enemy) &&
                TryRendezvousAlongRoute(unit, enemy, true, arrival, out var intercept, out double meet, out _, out _, checkSides: independent) &&
                Math.Max(meet, unit.AiWeaponWait) + tuning.Tactics < arrival &&
                ZAiCombat.Exchange(unit, enemy, true) >= tuning.HoldRatio &&
                CanStopAtIntercept(unit, enemy, intercept, meet, arrival) &&
                CanStageWithCover(unit, intercept.x, intercept.y, meet) &&
                RouteDamage(unit, intercept.x, intercept.y, meet) < unit.Health * .35)
            {
                order = intercept;
                eta = meet;
                return true;
            }
            int range = unit.RangeTo(enemy);
            double dx = enemy.CenterX - flag.CenterX, dy = enemy.CenterY - flag.CenterY;
            double distance = Math.Max(1, Math.Sqrt(dx * dx + dy * dy));
            if (flagDefense.Unit == unit && flagDefense.Flag == flag &&
                flagDefense.Order.mode == WpMode.Move && ViablePost(flagDefense.Order.x, flagDefense.Order.y, out eta))
            {
                order = flagDefense.Order;
                return true;
            }
            foreach (var (screen, covered, post) in frontScreen)
                if (screen == unit && covered == flag && ViablePost(post.x, post.y, out eta))
                {
                    order = post;
                    return true;
                }
            bool outRanged = UnsupportedRobotChase(unit, enemy) && range < enemy.RangeTo(unit);
            double stand = Math.Min(80, range * .55);
            double best = double.PositiveInfinity;
            double nearX = unit.CenterX - flag.CenterX, nearY = unit.CenterY - flag.CenterY;
            double nearLength = Math.Max(1, Math.Sqrt(nearX * nearX + nearY * nearY));
            int nearPostX = flag.CenterX + (int)(nearX / nearLength * range * .82);
            int nearPostY = flag.CenterY + (int)(nearY / nearLength * range * .82);
            if (ViablePost(nearPostX, nearPostY, out double nearTravel))
            {
                order = ZWaypoint.Move(nearPostX, nearPostY);
                best = nearTravel;
            }
            for (int side = -1; side <= 1; side++)
            {
                double front = side == 0 && !outRanged ? .7 : -.6;
                int x = flag.CenterX + (int)(stand * (front * dx + side * dy) / distance);
                int y = flag.CenterY + (int)(stand * (front * dy - side * dx) / distance);
                if (!ViablePost(x, y, out double travel) || travel >= best) continue;
                best = travel;
                order = ZWaypoint.Move(x, y);
            }
            eta = best;
            return double.IsFinite(eta);

            bool ViablePost(int x, int y, out double travel)
            {
                travel = double.PositiveInfinity;
                if (ZAiGeometry.DistanceSquared(flag, x, y) > (long)range * range) return false;
                travel = SalvageTravel(unit, x, y);
                return double.IsFinite(travel) && (!world.UseAi2026TacticalGroups ||
                    travel <= arrival + 2.5 && arrival <= travel + StationaryRallyLimit) &&
                    !world.EngageBarrierBetween(x, y, flag.CenterX, flag.CenterY) &&
                    (!unit.LosActive || world.Sight.Clear(x, y, world.Sight.ExemptOf(unit), flag.CenterX, flag.CenterY, 0)) &&
                    CanMeetFlagAttacker(unit, enemy, flag, x, y, travel, arrival) &&
                    CanHoldTerritory(unit, flag, x, y, travel);
            }
        }

        bool CanMeetFlagAttacker(ZObject unit, ZObject enemy, ZObject flag, int x, int y, double travel, double arrival)
        {
            if (!AfterOpening && (level < ZBotDifficulty.Skilled || sight.HasLimitedInformation || !ApproachingCapture(enemy, flag)))
            {
                if (!world.UseAi2026TacticalGroups || !IsTankThreat(enemy) || !enemy.CanAttackObject(unit)) return true;
                int rushReach = enemy.RangeTo(unit) + Math.Min(18, enemy.DamageRadius / 3);
                if (ZAiGeometry.DistanceSquared(flag, x, y) > (long)rushReach * rushReach ||
                    CalibrateForecast(unit, enemy, Engagement(unit, enemy, assessDuel: false)) >= tuning.HoldRatio) return true;
                return HasTimelyFireCover(unit, enemy, Math.Min(8, Math.Max(travel, arrival) + TimeBeforeNeutralized(unit, enemy)));
            }
            if (!unit.CanAttackObject(enemy)) return false;
            if (!CanFireAtFlagInTime(unit, enemy, flag, x, y, travel, arrival)) return false;
            if (!enemy.CanAttackObject(unit)) return true;
            int reach = enemy.RangeTo(unit) + Math.Min(18, enemy.DamageRadius / 3);
            if (ZAiGeometry.DistanceSquared(flag, x, y) > (long)reach * reach) return true;
            if (ZAiCombat.Exchange(unit, enemy, level >= ZBotDifficulty.Skilled) >= tuning.HoldRatio)
                return true;
            return HasTimelyFireCover(unit, enemy, arrival, flag, x, y, travel);
        }

        bool CanFireAtFlagInTime(ZObject unit, ZObject enemy, ZObject flag, int x, int y, double travel, double arrival)
        {
            int range = unit.RangeTo(enemy);
            return Math.Max(travel, unit.AiWeaponWait) <= arrival + ZConst.TICK &&
                ZAiGeometry.DistanceSquared(flag, x, y) <= (long)range * range &&
                !world.EngageBarrierBetween(x, y, flag.CenterX, flag.CenterY) &&
                (!unit.LosActive || world.Sight.Clear(x, y, world.Sight.ExemptOf(unit), flag.CenterX, flag.CenterY, 0));
        }

        bool CanHoldTerritory(ZObject unit, ZObject flag, int x, int y, double travel)
        {
            if ((world.UseAi2026TacticalGroups || world.UseAi2026ObservedApproaches) && !CanStageWithCover(unit, x, y, travel))
                return false;
            double until = travel + TerritorialSupportWindow(unit);
            if (EvaluateRouteDamage(unit, x, y, until, false, out _, out _) >= unit.Health * .35)
                return false;
            double opposition = TerritorialOpposition(flag, until, travel);
            return opposition <= (ZAiCombat.Power(unit) + RemainingFlagCover(flag, unit)) * 1.15;
        }

        bool CanStageWithCover(ZObject unit, int x, int y, double travel) => CanStageWithCover(unit, x, y, travel, out _);

        bool CanStageWithCover(ZObject unit, int x, int y, double travel, out ZObject blocker)
        {
            blocker = null;
            foreach (var enemy in enemies)
            {
                if (!IsTankThreat(enemy) || enemy.Stunned || !enemy.CanAttackObject(unit)) continue;
                double gap = Math.Sqrt(ZAiGeometry.DistanceSquared(enemy, x, y));
                double initialGap = ZAiGeometry.Distance(unit, enemy);
                int range = enemy.RangeTo(unit);
                double approaches = enemy.CanMove ? Math.Min(88, enemy.AiTravelSpeed * (1.25 + Math.Min(travel, 3))) : 0;
                if (gap > range + 18 + approaches || gap >= initialGap + 32 && gap > range ||
                    world.EngageBarrierBetween(enemy.CenterX, enemy.CenterY, x, y) ||
                    enemy.LosActive && !world.Sight.Clear(enemy.CenterX, enemy.CenterY, world.Sight.ExemptOf(enemy), x, y, 0)) continue;
                double contact = TimeToThreatenPosition(enemy, unit, x, y,
                    Math.Max(travel, tuning.FightHorizon));
                if (!double.IsFinite(contact)) continue;
                if (gap > range + 18 && contacts.TryGetValue(enemy.Id, out var motion) &&
                    (x - enemy.CenterX) * motion.Vx + (y - enemy.CenterY) * motion.Vy < -gap * 4) continue;
                if (CalibrateForecast(unit, enemy, Engagement(unit, enemy, assessDuel: false)) >= tuning.HoldRatio) continue;

                if (!HasTimelyFireCover(unit, enemy, Math.Min(8, Math.Max(travel, contact) + TimeBeforeNeutralized(unit, enemy))))
                {
                    blocker = enemy;
                    return false;
                }
            }
            return true;
        }

        bool HasTimelyFireCover(ZObject unit, ZObject enemy, double usefulBy, ZObject flag = null,
            int postX = 0, int postY = 0, double travel = 0)
        {
            double damagePerSecond = ExpectedCombatFirepower(unit, enemy);
            double required = ExpectedCombatFirepower(enemy, unit) * 1.25;
            if (flag != null)
            {
                required = Math.Max(required, ExpectedCombatFirepower(enemy, unit) *
                    enemy.Health / Math.Max(1, unit.Health));
                foreach (var member in unit.Minions)
                {
                    if (!Alive(member) || member.Stunned || !member.CanAttackObject(enemy)) continue;
                    double eta = travel + Math.Max(0, ZAiGeometry.Distance(member, unit) - 24) /
                        Math.Max(1, member.AiTravelSpeed);
                    if (!CanFireAtFlagInTime(member, enemy, flag, postX, postY, eta, usefulBy)) continue;
                    damagePerSecond += ExpectedCombatFirepower(member, enemy);
                }
                if (damagePerSecond >= required) return true;
            }
            foreach (var ally in allies)
            {
                if (ally.IsMinion || !ProvidesFireSupport(ally, unit, enemy) ||
                    !ally.WithinAttackRadius(enemy) && !SalvageOrder(ally, enemy, WpMode.Attack) ||
                    TimeToFire(ally, enemy, usefulBy) >= usefulBy) continue;
                damagePerSecond += ExpectedCombatFirepower(ally, enemy);
                if (damagePerSecond >= required) return true;
            }
            return false;
        }

        bool CanShiftTerritorialCover(ZObject unit, ZObject destination, int x, int y, double travel) =>
            CanShiftTerritorialCover(unit, destination, x, y, travel, out _);

        bool CanShiftTerritorialCover(ZObject unit, ZObject destination, int x, int y, double travel, out ZObject protectedFlag)
        {
            protectedFlag = null;
            double until = travel + TerritorialSupportWindow(unit);
            foreach (var flag in world.Flags)
            {
                if (flag == destination || flag.Owner != team || CoversFlagFrom(unit, flag, x, y) ||
                    !CoversFlag(unit, flag) && !AssignedFlagCover(unit, flag))
                    continue;
                double opposition = TerritorialOpposition(flag, until);
                if (opposition > 0 && RemainingFlagCover(flag, unit) < opposition / 1.15)
                {
                    protectedFlag = flag;
                    return false;
                }
            }
            return true;
        }

        bool AssignedFlagCover(ZObject unit, ZObject flag)
        {
            foreach (var (guard, covered, post) in frontScreen)
                if (guard == unit && covered == flag && MaintainsDefense(unit, post) &&
                    CoversFlagFrom(unit, flag, post.x, post.y)) return true;
            return false;
        }

        static double TerritorialSupportWindow(ZObject unit) =>
            Math.Max(2 * unit.AttackSpeed, unit.AttackRadius / Math.Max(1, unit.AiTravelSpeed));

        double TerritorialOpposition(ZObject flag, double until, double arriveAt = 0)
        {
            double pressure = 0;
            foreach (var enemy in enemies)
            {
                if (!enemy.IsUnit || enemy.Stunned || !enemy.CanAttack()) continue;
                double dx = flag.CenterX - enemy.CenterX, dy = flag.CenterY - enemy.CenterY;
                double gap = Math.Sqrt(dx * dx + dy * dy) - enemy.AttackRadius;
                if (gap > 0 && (!enemy.IsMobile || gap > until * Math.Max(1, enemy.AiTravelSpeed))) continue;
                bool committed = !sight.HasLimitedInformation && ApproachingCapture(enemy, flag);
                contacts.TryGetValue(enemy.Id, out var contact);
                double closing = dx * contact.Vx + dy * contact.Vy;
                if (gap > 0)
                {
                    if (!committed && closing <= 0) continue;
                }
                else if (!committed && closing < 0 && arriveAt > 0)
                {
                    double ahead = Math.Min(arriveAt, world.Time - contact.HeadingSince);
                    double tx = dx - ahead * contact.Vx, ty = dy - ahead * contact.Vy;
                    if (tx * tx + ty * ty > (long)enemy.AttackRadius * enemy.AttackRadius) continue;
                }
                if (world.EngageBarrierBetween(enemy.CenterX, enemy.CenterY, flag.CenterX, flag.CenterY) ||
                    enemy.LosActive && !world.Sight.Clear(enemy.CenterX, enemy.CenterY, world.Sight.ExemptOf(enemy),
                        flag.CenterX, flag.CenterY, 0)) continue;
                pressure += ZAiCombat.Power(enemy);
            }
            if (flagThreats.TryGetValue(flag, out var threat) && threat.Arrival <= until)
                pressure = Math.Max(pressure, Math.Max(1, ZAiCombat.Power(threat.Enemy)));
            foreach (var entry in reinforcements)
                if (TimeUntilReady(entry) <= until && ForecastContact(entry, flag, out double arrival, out double power) && arrival <= until)
                    pressure += power;
            return pressure;
        }

        double RemainingFlagCover(ZObject flag, ZObject leaving)
        {
            double strength = 0;
            foreach (var ally in allies)
                if (ally != leaving && !ally.Stunned && ally.CanAttack() && CoversFlag(ally, flag))
                    strength += ZAiCombat.Power(ally);
            return strength;
        }

        bool CoversFlag(ZObject unit, ZObject flag) =>
            CoversFlagFrom(unit, flag, unit.CenterX, unit.CenterY) &&
            (unit.Waypoints.Count == 0 || unit.Waypoints[0].mode != WpMode.Move ||
                CoversFlagFrom(unit, flag, unit.Waypoints[0].x, unit.Waypoints[0].y));

        bool CoversFlagFrom(ZObject unit, ZObject flag, int x, int y) =>
            ZAiGeometry.DistanceSquared(flag, x, y) <= (long)unit.AttackRadius * unit.AttackRadius &&
            !world.EngageBarrierBetween(x, y, flag.CenterX, flag.CenterY) &&
            (!unit.LosActive || world.Sight.Clear(x, y, world.Sight.ExemptOf(unit), flag.CenterX, flag.CenterY, 0));

        void ReleaseFlagDefense()
        {
            var (unit, _, enemy, order) = flagDefense;
            flagDefense = default;
            if (unit != null && Alive(unit) && unit.Owner == team && !orders.IsReserved(unit.Id) && unit.CanOverwriteWP() &&
                unit.Waypoints.Count != 0 && MaintainsDefense(unit, order) &&
                (unit.AttackObject == null || unit.AttackObject == enemy && !unit.WithinAttackRadius(enemy)))
                orders.Stop(unit, enemy);
        }

        void PlanFrontDefense()
        {
            if (EmergencyAtHome || siegeCrew.Count != 0 && observedOpposition <= 3 && AllFlagsControlled)
            {
                if (frontScreen.Count == 0) return;
                nextFrontScreen.Clear();
                ReplaceScreen();
                return;
            }

            if (world.Time >= nextScreenReview)
            {
                nextScreenReview = world.Time + tuning.Strategy;
                ReviewFrontDefense();
                if (level >= ZBotDifficulty.Skilled && world.Time >= 65) ReviewUnsupportedAdvances();
            }
            foreach (var (unit, flag, post) in frontScreen)
            {
                if (flag.Owner != team || !HasConfirmedDefenseThreat(flag) ||
                    flagDefense.Unit == unit && flagDefense.Flag != flag ||
                    !Alive(unit) || unit.Owner != team || orders.IsReserved(unit.Id) || unit.Stunned ||
                    unit.BehaviorDodging || !unit.CanOverwriteWP() || HasMissionOtherThanCombat(unit) ||
                    unit.AttackObject != null) continue;
                // Once contact is made, the normal tactics can fire, move or withdraw.
                if (DangerousFor(unit) != null) continue;
                if (ZAiGeometry.DistanceSquared(unit, post.x, post.y) <= 24L * 24)
                {
                    if (unit.Waypoints.Count != 0 && !MaintainsDefense(unit, post)) orders.Stop(unit, null);
                }
                else if (!MaintainsDefense(unit, post))
                    IssueGuardMove(unit, flag, post.x, post.y, "Screen a threatened production front");
            }
        }

        void ReviewFrontDefense()
        {
            nextFrontScreen.Clear();
            defensiveAxes.Clear();
            bool routine = level >= ZBotDifficulty.Skilled && world.Time >= 65;
            bool atCapacity = world.UnitLimitReached(team);
            foreach (var flag in world.Flags)
            {
                if (flag.Owner != team || !HasConfirmedDefenseThreat(flag)) continue;
                bool producing = false;
                foreach (var site in flag.LinkedObjects)
                    if (site.Owner == team && site.IsProducer && !site.IsFort && Alive(site))
                    {
                        producing = true;
                        break;
                    }
                double output = producing && !atCapacity ? ImminentFlagOutput(flag) : 0;
                bool directThreat = flagThreats.ContainsKey(flag);
                if (!routine && output <= 0 && !directThreat) continue;
                double value = FlagImportance(flag) * (1 + output);
                double live = FrontPressure(flag, out _, out var contact);
                if (!producing && !directThreat && (level != ZBotDifficulty.Zod || live <= 0 ||
                    ZAiGeometry.DistanceSquared(home, flag.CenterX, flag.CenterY) < 280L * 280)) continue;
                var forecast = ReinforcementsAt(flag);
                if (live <= 0 && !directThreat && (!routine || world.Time < 90 || !double.IsFinite(forecast.First))) continue;
                double forecastWeight = 1 / (1 + forecast.First / 24);
                double future = .65 * forecast.Near + .15 * (forecast.Soon - forecast.Near);
                double pressure = (live + (live > 0 || directThreat ? future : forecastWeight * future)) * (1 + output * .35);
                if (pressure <= 0) continue;
                double longTerm = Math.Min(pressure, Math.Max(0, forecast.Later - forecast.Soon));
                double score = value * (pressure + .08 * longTerm);
                defensiveAxes.Add((flag, contact, forecast.LeadThreat, pressure, score));
            }
            defensiveAxes.Sort((a, b) =>
            {
                int order = b.Score.CompareTo(a.Score);
                return order != 0 ? order : a.Flag.Id.CompareTo(b.Flag.Id);
            });

            // Keep at least half the mobile force available for other objectives and fort defense.
            int budget = level == ZBotDifficulty.Zod ? units.Count / 2 :
                Math.Min(level == ZBotDifficulty.Skilled ? 2 : 1, units.Count / 2);
            int axes = Math.Min(level == ZBotDifficulty.Zod ? defensiveAxes.Count : Math.Min(defensiveAxes.Count, tuning.FrontCapacity), budget);
            for (int i = 0; i < axes && nextFrontScreen.Count < budget; i++)
            {
                var axis = defensiveAxes[i];
                bool mainEffort = i == 0 && (axes == 1 || axis.Score > defensiveAxes[1].Score * 1.4);
                int limit = budget - nextFrontScreen.Count;
                if (level != ZBotDifficulty.Zod) limit = Math.Min(mainEffort ? 5 : 3, limit - (axes - i - 1));
                bool armor = axis.Contact?.Kind == ZKind.Vehicle && axis.Contact.DamageIsMissile;
                int minimum = armor || axis.Threat != null && axis.Threat.attack_damage_radius >= 45 ? 2 : 1;
                int first = nextFrontScreen.Count;
                double cover = 0;
                for (int slot = 0; slot < limit && (slot < minimum || cover < axis.Pressure * 1.15); slot++)
                {
                    if (!AddScreenUnit(axis.Flag, axis.Contact, axis.Threat, slot, out double power)) break;
                    cover += power;
                }
                if (AfterOpening && flagThreats.ContainsKey(axis.Flag) && cover < axis.Pressure * 1.15)
                    nextFrontScreen.RemoveRange(first, nextFrontScreen.Count - first);
            }
            ReplaceScreen();
        }

        bool AddScreenUnit(ZObject flag, ZObject contact, ZUnitSettings threat, int slot, out double power)
        {
            double dx = home.CenterX - flag.CenterX, dy = home.CenterY - flag.CenterY;
            double length = Math.Max(1, Math.Sqrt(dx * dx + dy * dy));
            double back = Math.Min(72, length * .35);
            int spread = (slot % 2 == 0 ? -slot / 2 : (slot + 1) / 2) * 44;
            int x = flag.CenterX + (int)((back * dx - spread * dy) / length);
            int y = flag.CenterY + (int)((back * dy + spread * dx) / length);
            ZObject winner = null;
            double best = 0;
            power = 0;
            foreach (var unit in units)
            {
                if (!unit.CanAttack() || unit.Health < unit.MaxHealth * .40 || orders.IsReserved(unit.Id) ||
                    unit == fortReserve || unit == sortieCrew || unit == diversionUnit || siegeCrew.Contains(unit) ||
                    HasFrontRole(unit) ||
                    unit.Stunned || unit.BehaviorDodging || !unit.CanOverwriteWP() ||
                    HasMissionOtherThanCombat(unit) || HoldingSalvageOrder(unit) ||
                    InWithdrawalArea(unit, x, y) ||
                    ScreenContains(nextFrontScreen, unit)) continue;
                if (unit.Waypoints.Count != 0 && unit.Waypoints[0].mode == WpMode.Move &&
                    unit.Waypoints[0].refId >= 0 && world.Get(unit.Waypoints[0].refId) is ZObject target &&
                    target.Type == "flag" && !world.AreAllied(team, target.Owner))
                {
                    double eta = SalvageTravel(unit, target.CenterX, target.CenterY, boarding: true);
                    if (eta <= 3 || CanApproachFlag(unit, target) && ForecastAllowsAdvance(unit, target, eta)) continue;
                }
                if (unit.AttackObject != null && ZAiGeometry.DistanceSquared(unit, x, y) > 80L * 80) continue;
                double travel = SalvageTravel(unit, x, y);
                if (!double.IsFinite(travel) || !CanShiftTerritorialCover(unit, flag, x, y, travel) ||
                    EvaluateRouteDamage(unit, x, y, travel + unit.AttackSpeed, false, out _, out _) >=
                        unit.Health * .35) continue;
                if (AfterOpening && flagThreats.TryGetValue(flag, out var interception) &&
                    (!unit.CanAttackObject(interception.Enemy) ||
                        !CanFireAtFlagInTime(unit, interception.Enemy, flag, x, y, travel, interception.Arrival))) continue;
                double strength = ZAiCombat.Power(unit) * ScreenMatchup(unit.AttackRadius, unit.MoveSpeed, threat);
                if (contact != null)
                {
                    if (!unit.CanAttackObject(contact)) continue;
                    double exchange = ZAiCombat.Exchange(unit, contact, true) *
                        GrenadeFirepowerMultiplier(unit, contact) / GrenadeFirepowerMultiplier(contact, unit);
                    strength *= Math.Sqrt(Math.Clamp(exchange, .08, 3));
                }
                double score = strength / (1 + travel * .17) * (ScreenCovers(unit) ? 1.20 : 1);
                if (score <= best) continue;
                best = score;
                winner = unit;
                power = strength;
            }
            if (winner == null) return false;
            nextFrontScreen.Add((winner, flag, ZWaypoint.Move(x, y)));
            return true;
        }

        void ReplaceScreen()
        {
            foreach (var (unit, _, order) in frontScreen)
                if (!ScreenContains(nextFrontScreen, unit) && Alive(unit) && unit.Owner == team &&
                    !orders.IsReserved(unit.Id) && unit.CanOverwriteWP() && unit.AttackObject == null &&
                    unit.Waypoints.Count != 0 && MaintainsDefense(unit, order))
                    orders.Stop(unit, null);
            frontScreen.Clear();
            frontScreen.AddRange(nextFrontScreen);
        }

        static double ScreenMatchup(int reach, int speed, ZUnitSettings threat)
        {
            if (threat == null) return 1;
            if (reach >= threat.attack_radius) return 1.22;
            double exposedApproach = threat.attack_radius - reach + threat.attack_damage_radius * .5;
            return speed >= threat.move_speed * 1.35 && exposedApproach <= speed * threat.attack_speed * .65 ? 1 : .68;
        }

        bool ScreenCovers(ZObject unit) => ScreenContains(frontScreen, unit);

        static bool ScreenContains(List<(ZObject Unit, ZObject Flag, ZWaypoint Post)> screen, ZObject unit)
        {
            foreach (var member in screen)
                if (member.Unit == unit) return true;
            return false;
        }

        bool ForecastCanBlockAdvance(ZObject flag) =>
            level == ZBotDifficulty.Zod && world.Time >= 50 && flag.Owner != team;

        bool ForecastAllowsAdvance(ZObject unit, ZObject flag, double travel)
        {
            if (!ForecastCanBlockAdvance(flag)) return true;
            FrontPressure(flag, out double contactAt, out var contact);
            if (contact != null && contactAt <= travel + 2 && IsRobotAgainstTank(unit, contact) &&
                contact.CanAttackObject(unit) && Engagement(unit, contact) < tuning.EngageRatio &&
                !HasFireSupport(unit, contact)) return false;
            var forecast = ReinforcementsAt(flag);
            var threat = forecast.LeadThreat;
            if (threat == null || forecast.LeadAt > travel + 7 ||
                ScreenMatchup(unit.AttackRadius, unit.MoveSpeed, threat) >= 1 && unit.Health >= unit.MaxHealth * .55)
                return true;
            double cover = ZAiCombat.Power(unit) * .75;
            foreach (var ally in allies)
            {
                if (ally == unit || ally.Stunned || !ally.CanAttack()) continue;
                int supportRange = Math.Max(70, ally.AttackRadius);
                if (ZAiGeometry.DistanceSquared(ally, flag.CenterX, flag.CenterY) > (long)supportRange * supportRange) continue;
                if (ally.Waypoints.Count > 0 && ally.Waypoints[0].mode == WpMode.Move &&
                    ZAiGeometry.DistanceSquared(flag, ally.Waypoints[0].x, ally.Waypoints[0].y) >
                        (long)supportRange * supportRange) continue;
                cover += ZAiCombat.Power(ally) * ScreenMatchup(ally.AttackRadius, ally.MoveSpeed, threat);
            }
            return cover >= (travel + 7 <= 30 ? forecast.Near : forecast.Soon) * .85;
        }

        void ReviewUnsupportedAdvances()
        {
            foreach (var unit in units)
            {
                if (orders.IsReserved(unit.Id) || IsFrontCover(unit) || unit == fortReserve || siegeCrew.Contains(unit) ||
                    unit.Stunned || unit.BehaviorDodging || !unit.CanOverwriteWP() || unit.AttackObject != null ||
                    unit.Waypoints.Count == 0) continue;
                var order = unit.Waypoints[0];
                if (order.mode != WpMode.Move || order.refId < 0 ||
                    world.Get(order.refId) is not ZObject flag || flag.Type != "flag" ||
                    flag.Owner != Team.Neutral && world.AreAllied(team, flag.Owner)) continue;
                double gap = ZAiGeometry.Distance(unit, flag);
                if (gap < 65 || gap > 365) continue;
                if (!CanCompleteFlagRun(unit, flag, SalvageTravel(unit, flag.CenterX, flag.CenterY, boarding: true)))
                    orders.Stop(unit, null);
            }
        }
    }
}

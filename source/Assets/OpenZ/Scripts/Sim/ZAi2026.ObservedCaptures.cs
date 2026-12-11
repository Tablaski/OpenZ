using System;
using System.Collections.Generic;

namespace OpenZ.Sim
{
    internal sealed partial class ZAi2026
    {
        double nextObservedCaptureReview;
        readonly Dictionary<ZObject, (ZObject Flag, ZWaypoint Exit)> flagCaptureExits = new();
        readonly Dictionary<ZObject, (ZObject Unit, ZObject Factory, string Product)> productionRaids = new();
        readonly List<ZObject> reviewedProductionRaids = new();

        bool CanSwitchFromCombatToCapture(ZObject unit, ZObject flag)
        {
            if (!AfterOpening || world.AreAllied(team, flag.Owner)) return true;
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
            if (CanTakeFlagAndExit(unit, flag, eta, out _)) return true;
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

        bool CanTakeFlagAndExit(ZObject unit, ZObject flag, double eta, out ZWaypoint exit)
        {
            exit = new ZWaypoint { mode = WpMode.None };
            double captureAt = Math.Max(eta, world.FlagChangedAt(flag) + world.FlagHoldSec - world.Time);
            if (RouteDamage(unit, flag.CenterX, flag.CenterY, captureAt + .35) > 0) return false;
            double leaveAt = captureAt + tuning.Tactics + .35;
            foreach (var site in flag.LinkedObjects)
                if (!site.Destroyed && (site.RepairingUnit || site.IsProducer && site.Building))
                {
                    leaveAt = captureAt + tuning.Tactics + 1;
                    break;
                }

            const int exitLength = 72;
            double exitDuration = exitLength / Math.Max(1, unit.AiTravelSpeed);
            double deadline = leaveAt + exitDuration;
            if (!ForecastAllowsAdvance(unit, flag, deadline)) return false;
            ZObject firstThreat = null;
            double firstContact = deadline;
            foreach (var enemy in enemies)
            {
                if (!enemy.IsUnit || enemy.Stunned || !enemy.CanAttackObject(unit)) continue;
                double contact = TimeToThreatenPosition(enemy, unit, flag.CenterX, flag.CenterY, deadline);
                double observed = ObservedApproachArrival(enemy, flag, out double confidence, capture: true);
                if (confidence >= .72) contact = Math.Min(contact, observed);
                double firingContact = ObservedApproachArrival(enemy, unit, out double firingConfidence);
                if (firingConfidence >= .72) contact = Math.Min(contact, firingContact);
                if (ApproachingCapture(enemy, flag))
                    contact = Math.Min(contact, SalvageTravel(enemy, flag.CenterX, flag.CenterY,
                        boarding: true, before: deadline));
                if (contact <= leaveAt) return false;
                if (contact >= firstContact) continue;
                firstContact = contact;
                firstThreat = enemy;
            }
            if (firstThreat == null) return true;

            double dx = flag.CenterX - firstThreat.CenterX, dy = flag.CenterY - firstThreat.CenterY;
            double length = Math.Max(1, Math.Sqrt(dx * dx + dy * dy));
            using var grid = world.Path.Kind(world.GridKindOf(unit));
            for (int side = 0; side < 3; side++)
            {
                int turn = side == 0 ? 0 : side == 1 ? -1 : 1;
                double forward = turn == 0 ? exitLength : exitLength * .7;
                double lateral = turn * exitLength * .7;
                int x = flag.CenterX + (int)((dx * forward - dy * lateral) / length);
                int y = flag.CenterY + (int)((dy * forward + dx * lateral) / length);
                if (x < 0 || y < 0 || x >= world.Map.WidthPix || y >= world.Map.HeightPix ||
                    InWithdrawalArea(unit, x, y) ||
                    !world.Path.DirectPathPossible(flag.CenterX, flag.CenterY, x, y, unit.IsRobot, false)) continue;
                bool clear = true;
                foreach (var enemy in enemies)
                {
                    if (!enemy.IsUnit || enemy.Stunned || !enemy.CanAttackObject(unit)) continue;
                    if (TimeToThreatenPosition(enemy, unit, (x + flag.CenterX) / 2, (y + flag.CenterY) / 2,
                            leaveAt + exitDuration / 2) <= leaveAt + exitDuration / 2 ||
                        TimeToThreatenPosition(enemy, unit, x, y, deadline) <= deadline)
                    {
                        clear = false;
                        break;
                    }
                }
                if (!clear) continue;
                exit = ZWaypoint.Move(x, y);
                return true;
            }
            return false;
        }

        enum FlagOpportunity { SafeExit, Contested }

        void PlanFlagOpportunities(FlagOpportunity opportunity)
        {
            bool safeExit = opportunity == FlagOpportunity.SafeExit;
            foreach (var unit in units)
            {
                if (!CanPlanUnit(unit) || HasMissionOtherThanCombat(unit) || HoldingSalvageOrder(unit) ||
                    unit == fortReserve && gateReservePriority) continue;

                double bestArrival = Math.Min(tuning.CaptureHorizon, fortResponseDeadline);
                ZObject best = null;
                ZWaypoint bestExit = new ZWaypoint { mode = WpMode.None };
                foreach (var flag in world.Flags)
                {
                    if (world.AreAllied(team, flag.Owner) || !world.CanCaptureFlag(team, flag) ||
                        assigned.ContainsKey(flag.Id) && !GoingToFlag(unit, flag) ||
                        !sight.CanSee(flag.CenterX, flag.CenterY)) continue;
                    if (!safeExit && !AreAdjacentTerritories(world.GetZoneIndex(unit.CenterX, unit.CenterY), flag.ZoneIndex))
                        continue;
                    double eta = SalvageTravel(unit, flag.CenterX, flag.CenterY, boarding: true, before: bestArrival);
                    if (eta >= bestArrival || world.FlagChangedAt(flag) + world.FlagHoldSec - world.Time >= fortResponseDeadline ||
                        !CanShiftTerritorialCover(unit, flag, flag.CenterX, flag.CenterY, eta))
                        continue;
                    var exit = new ZWaypoint { mode = WpMode.None };
                    if (safeExit ? !CanTakeFlagAndExit(unit, flag, eta, out exit) :
                        !CanCompleteFlagRun(unit, flag, eta, requireClearWin: true) ||
                        !CanSwitchFromCombatToCapture(unit, flag) && unit.AttackObject?.IsUnit == true)
                        continue;
                    bestArrival = eta;
                    best = flag;
                    bestExit = exit;
                }
                if (best == null) continue;
                if (!safeExit && FlagFireCover(unit, best) is ZObject defender && SafeShot(unit, defender) &&
                    CanCommitAttack(unit, defender) && TimeToFire(unit, defender, bestArrival) <= bestArrival)
                {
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
                if (flag.Owner == team)
                {
                    if (raid.Factory.Owner == team && raid.Factory.Building && raid.Factory.CurUnit == raid.Product)
                    {
                        orders.DenyProduction(raid.Factory);
                        suspendedProduction[raid.Factory] = world.Time + 4;
                    }
                }
                else if (Alive(raid.Unit) && raid.Unit.Owner == team && GoingToFlag(raid.Unit, flag))
                {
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

            foreach (var unit in units)
            {
                if (!CanPlanUnit(unit) || HasMissionOtherThanCombat(unit) || HoldingSalvageOrder(unit) ||
                    unit.AttackObject?.IsUnit == true || unit == fortReserve && gateReservePriority) continue;
                ZObject flag = null, factory = null;
                double fastest = double.PositiveInfinity;
                foreach (var candidate in objectives)
                {
                    if (candidate.Type != "flag" || world.AreAllied(team, candidate.Owner) ||
                        assigned.ContainsKey(candidate.Id) || !world.CanCaptureFlag(team, candidate)) continue;
                    foreach (var building in candidate.LinkedObjects)
                    {
                        if (!CanReachProductionBeforeLoss(unit, candidate, building, out double arrival) || arrival >= fastest)
                            continue;
                        if (CanCompleteFlagRun(unit, candidate, arrival, requireClearWin: true)) continue;
                        flag = candidate;
                        factory = building;
                        fastest = arrival;
                    }
                }
                if (flag == null) continue;
                var move = ZWaypoint.Move(flag.CenterX, flag.CenterY);
                move.refId = flag.Id;
                if (orders.Send(unit, move, urgent: true, reason: "Deny a more valuable vehicle before losing the raiding unit"))
                    productionRaids[flag] = (unit, factory, factory.CurUnit);
            }
        }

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

            double travel = SalvageTravel(unit, flag.CenterX, flag.CenterY, boarding: true, before: Math.Min(8, tuning.CaptureHorizon));
            if (!double.IsFinite(travel)) return false;
            arrival = Math.Max(travel, world.FlagChangedAt(flag) + world.FlagHoldSec - world.Time) + (level == ZBotDifficulty.Zod ? 1 : 2);
            if (arrival + tuning.Tactics >= Math.Min(factory.ProductionTimeLeft, fortResponseDeadline)) return false;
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
                        if (orders.DenyProduction(factory)) suspendedProduction[factory] = world.Time + 4;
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
            double currentValue = FlagImportance(current) / (1 + currentTravel * .14);
            double best = currentValue * (contested ? .30 : 1.33);
            ZObject preferred = null;
            foreach (var flag in objectives)
            {
                if (flag == current || flag.Type != "flag" || world.AreAllied(team, flag.Owner) || !world.CanCaptureFlag(team, flag) ||
                    assigned.ContainsKey(flag.Id) || InWithdrawalArea(unit, flag.CenterX, flag.CenterY) ||
                    ZAiGeometry.DistanceSquared(unit, flag.CenterX, flag.CenterY) > 520L * 520) continue;
                double eta = SalvageTravel(unit, flag.CenterX, flag.CenterY, boarding: true, before: Math.Min(30, ApproachHorizon + 2));
                if (!double.IsFinite(eta) || ExposedCrateOnLeg(unit, flag.CenterX, flag.CenterY, eta + 3) != null) continue;
                double opening = 0;
                if (level >= ZBotDifficulty.Skilled)
                    foreach (var (guard, _) in confirmedApproaches)
                        opening = Math.Max(opening, DepartureOpening(guard, unit, flag, eta));
                if (!contested && opening <= 0) continue;
                double value = FlagImportance(flag) / (1 + eta * .14) * (1 + opening * .5);
                if (value <= best || !CanCompleteFlagRun(unit, flag, eta)) continue;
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
                double fireAt = Math.Max(0, arrival - Math.Min(6, enemy.RangeTo(runner) / Math.Max(1, enemy.AiTravelSpeed) * .75));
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
            double returnToFire = Math.Max(0, distance - range) / Math.Max(1, Math.Max(guard.AiTravelSpeed, outward)) + 1.25;
            return Math.Clamp((returnToFire - captureEta - 1) / 5, 0, 1);
        }
    }
}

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

        static double SupportSafetyMargin(double arrival) => 1.75 + Math.Min(1.75, arrival * .20);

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
            localFlagClaims.Clear();
            foreach (var unit in units)
            {
                if (planned.Contains(unit.Id) || unit.Stunned || unit.BehaviorDodging || !unit.CanOverwriteWP() ||
                    HasMissionOtherThanCombat(unit) || HoldingSalvageOrder(unit) || OpeningIdle(unit)) continue;
                int zone = world.GetZoneIndex(unit.CenterX, unit.CenterY);
                var flag = zone >= 0 ? world.Zones[zone].Flag : null;
                if (flag == null || world.AreAllied(team, flag.Owner) || !sight.CanSee(flag.CenterX, flag.CenterY) ||
                    !world.CanCaptureFlag(team, flag) || InWithdrawalArea(unit, flag.CenterX, flag.CenterY)) continue;

                bool alreadyGoing = GoingToFlag(unit, flag);
                if (!alreadyGoing && RepeatsStoppedApproach(unit, flag.Id, flag.CenterX, flag.CenterY)) continue;
                if (!alreadyGoing && (unit == fortReserve && gateReservePriority || unit.AttackObject?.IsUnit == true ||
                    assigned.ContainsKey(flag.Id))) continue;
                if (unit.AttackObject?.IsUnit == true && unit.AttackObject.WithinAttackRadius(unit)) continue;
                double eta = SalvageTravel(unit, flag.CenterX, flag.CenterY, boarding: true);
                if (!CanCompleteFlagRun(unit, flag, eta)) continue;
                if (alreadyGoing)
                {
                    planned.Add(unit.Id);
                    continue;
                }
                if (!localFlagClaims.TryGetValue(flag, out var current) || eta < current.Arrival)
                    localFlagClaims[flag] = (unit, eta);
            }

            foreach (var (flag, claim) in localFlagClaims)
            {
                var order = ZWaypoint.Move(flag.CenterX, flag.CenterY);
                order.refId = flag.Id;
                if (!orders.Send(claim.Runner, order, planned, urgent: true, reason: "Capture an available local flag"))
                    continue;
                claim.Runner.Disengage();
                foreach (var member in claim.Runner.Minions) member.Disengage();
            }
        }

        bool ChooseLocalAction(ZObject unit, bool micro)
        {
            if (IsFrontCover(unit) || unit == fortReserve || HoldingFront(unit)) return false;
            var current = unit.Waypoints.Count == 0 ? ZWaypoint.Cleared : unit.Waypoints[0];
            if (level == ZBotDifficulty.Noob && (current.mode != WpMode.None || OpeningIdle(unit))) return false;
            localChoices.Clear();

            foreach (var target in objectives)
            {
                if (target.Type != "flag" || world.AreAllied(team, target.Owner) ||
                    !world.CanCaptureFlag(team, target) ||
                    ZAiGeometry.DistanceSquared(unit, target.CenterX, target.CenterY) > 250L * 250 ||
                    InWithdrawalArea(unit, target.CenterX, target.CenterY)) continue;
                bool alreadyGoing = GoingToFlag(unit, target);
                if (!alreadyGoing && assigned.ContainsKey(target.Id)) continue;
                double eta = SalvageTravel(unit, target.CenterX, target.CenterY, boarding: true);
                if (eta > tuning.CaptureHorizon || !CanCompleteFlagRun(unit, target, eta)) continue;
                double damage = level >= ZBotDifficulty.Skilled ?
                    RouteDamage(unit, target.CenterX, target.CenterY, eta + 1) : 0;
                if (level == ZBotDifficulty.Zod && unit.Kind == ZKind.Vehicle)
                {
                    double fire = IncomingSalvageDamage(unit, target.CenterX, target.CenterY);
                    double approachingFire = IncomingSalvageDamage(unit,
                        (unit.CenterX + target.CenterX) / 2, (unit.CenterY + target.CenterY) / 2);
                    damage = Math.Max(damage, (fire + approachingFire) * Math.Min(6, eta + 3));
                    if (damage >= unit.Health * .85) continue;
                }
                double score = (2 + FlagImportance(target) * .10) / (1 + eta / 6) *
                    (1 - damage / Math.Max(1, unit.Health));
                localChoices.Add(new LocalChoice(target, WpMode.Move, score * (alreadyGoing ? 1.25 : 1),
                    "Capture evaluated against local threats"));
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
                    if (current.mode == WpMode.Attack && current.refId == enemy.Id) score *= 1.25;
                    localChoices.Add(new LocalChoice(enemy, WpMode.Attack, score, "Choose effective local fire"));
                }
            }

            if (micro && localChoices.Count != 0 && !homeThreatened)
            {
                foreach (var site in objectives)
                {
                    if (!site.IsProducer || site.IsFort || !HostileSite(site) ||
                        !TryFactoryShot(unit, site, out double delay) || world.UnitLimitReached(site.Owner) ||
                        !CanBombardFactory(unit, site)) continue;
                    if (delay < 2.5 && site.Health > unit.Damage) continue;
                    double score = Math.Min(3.2, 1 + delay / 3);
                    localChoices.Add(new LocalChoice(site, WpMode.Attack, score, "Delay production before capture"));
                }
            }

            localChoices.Sort((left, right) =>
            {
                int score = right.Score.CompareTo(left.Score);
                return score != 0 ? score : left.Target.Id.CompareTo(right.Target.Id);
            });
            if (localChoices.Count > 1 && world.DebugDecision != null)
                world.DebugDecision.Invoke(unit, "AI 2026",
                    $"Compare {localChoices[0].Mode} #{localChoices[0].Target.Id} ({localChoices[0].Score:F2}) with " +
                    $"{localChoices[1].Mode} #{localChoices[1].Target.Id} ({localChoices[1].Score:F2})");
            foreach (var choice in localChoices)
            {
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
            return false;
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
                planned.Add(unit.Id);
                return true;
            }
            var order = new ZWaypoint { mode = WpMode.Attack, refId = target.Id, x = target.CenterX,
                y = target.CenterY, attackTo = true };
            return orders.Send(unit, order, planned, reason: "Stop a wounded attacker damaging allied production");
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
                    planned.Contains(runner.Id) || runner == fortReserve || IsFrontCover(runner) ||
                    !SalvageOrder(runner, site, WpMode.Attack) ||
                    !CanSecureProductionFlag(runner, flag, out double otherArrival)) continue;
                if (otherArrival < arrival - .1 || Math.Abs(otherArrival - arrival) <= .1 && runner.Id < unit.Id)
                    return false;
            }
            if (!Issue(unit, flag, WpMode.Move, reason: "Capture the attacked factory")) return false;
            unit.Disengage();
            foreach (var member in unit.Minions) member.Disengage();
            return true;
        }

        bool CanSecureProductionFlag(ZObject unit, ZObject flag, out double eta)
        {
            eta = double.PositiveInfinity;
            if (ZAiGeometry.DistanceSquared(unit, flag.CenterX, flag.CenterY) > 250L * 250 ||
                InWithdrawalArea(unit, flag.CenterX, flag.CenterY)) return false;
            double horizon = level >= ZBotDifficulty.Skilled ? 12 : tuning.CaptureHorizon;
            eta = SalvageTravel(unit, flag.CenterX, flag.CenterY, boarding: true, before: horizon);
            return eta < horizon && CanCompleteFlagRun(unit, flag, eta);
        }

        bool CanCompleteFlagRun(ZObject unit, ZObject flag, double travel, bool routeChecked = false)
        {
            if (!double.IsFinite(travel)) return false;
            if (!routeChecked)
            {
                double damage = RouteDamage(unit, flag.CenterX, flag.CenterY, travel + .5);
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
            foreach (var guard in enemies)
            {
                if (!guard.IsUnit || guard.Stunned || !guard.CanAttackObject(unit)) continue;
                int range = guard.RangeTo(unit);
                double dx = flag.CenterX - guard.CenterX, dy = flag.CenterY - guard.CenterY;
                double distance = Math.Sqrt(dx * dx + dy * dy);
                double gap = Math.Max(0, distance - range + 4);
                if (!guard.IsMobile && distance > range || gap > Math.Max(1, guard.AiTravelSpeed) * horizon) continue;
                if (gap > 24)
                {
                    contacts.TryGetValue(guard.Id, out var motion);
                    if (Math.Max(dx * motion.Vx + dy * motion.Vy, dx * guard.Dx + dy * guard.Dy) <= 0) continue;
                }
                double fraction = guard.IsMobile ? Math.Min(1, gap / Math.Max(1, distance)) : 0;
                int x = guard.CenterX + (int)(dx * fraction), y = guard.CenterY + (int)(dy * fraction);
                if (world.EngageBarrierBetween(x, y, flag.CenterX, flag.CenterY) ||
                    guard.LosActive && !world.Sight.Clear(x, y, world.Sight.ExemptOf(guard), flag.CenterX, flag.CenterY, 0))
                    continue;
                double approach = fraction > 0 ? SalvageTravel(guard, x, y, before: horizon) : 0;
                double impact = Math.Max(approach, guard.AiWeaponWait) + (guard.DamageIsMissile ?
                    Math.Min(distance, range) / Math.Max(1, guard.MissileSpeed) : 0);
                if (impact >= horizon) continue;
                flagInterceptors.Add((impact, ZAiCombat.Power(guard),
                    ShouldWithdraw(unit, guard, ZAiCombat.Exchange(unit, guard, true))));
            }

            double earliest = double.PositiveInfinity;
            if (level == ZBotDifficulty.Zod)
            {
                var forecast = ReinforcementsAt(flag);
                if (forecast.LeadThreat != null && forecast.LeadAt <= travel + 7 &&
                    !ForecastAllowsAdvance(unit, flag, travel)) earliest = forecast.LeadAt;
            }
            if (flagInterceptors.Count == 0 && !double.IsFinite(earliest)) return true;
            if (flagInterceptors.Count > 1)
                flagInterceptors.Sort((left, right) => left.Impact.CompareTo(right.Impact));
            double enemyPower = 0, enoughToIntercept = ZAiCombat.Power(unit) * 1.15;
            foreach (var ally in allies)
            {
                if (ally == unit || ally.Stunned || !ally.CanAttack()) continue;
                int range = ally.AttackRadius;
                if (ZAiGeometry.DistanceSquared(ally, flag.CenterX, flag.CenterY) <= (long)range * range &&
                    !world.EngageBarrierBetween(ally.CenterX, ally.CenterY, flag.CenterX, flag.CenterY))
                    enoughToIntercept += ZAiCombat.Power(ally) * .65;
            }
            foreach (var guard in flagInterceptors)
            {
                enemyPower += guard.Power;
                if (!guard.Unfavorable && enemyPower <= enoughToIntercept) continue;
                earliest = Math.Min(earliest, guard.Impact);
                break;
            }
            if (!double.IsFinite(earliest)) return true;
            if (earliest <= travel + .5) return false;
            foreach (var site in flag.LinkedObjects)
                if (site.IsProducer && !site.IsFort && !site.Destroyed && HostileSite(site) &&
                    world.CanInheritProduction(site, team) && site.ProductionTimeLeft > travel + .5) return true;
            return false;
        }

        bool CanBombardFactory(ZObject unit, ZObject site)
        {
            var flag = world.ZoneOf(site)?.Flag;
            if (flag == null) return true;
            if (world.AreAllied(team, flag.Owner) ||
                world.CanCaptureFlag(team, flag) && CanSecureProductionFlag(unit, flag, out _)) return false;

            double firstShot = TimeToFire(unit, site, 30);
            if (!double.IsFinite(firstShot)) return false;
            if (unit.DamageIsMissile)
                firstShot += Math.Min(unit.RangeTo(site), ZAiGeometry.Distance(unit, site)) / Math.Max(1, unit.MissileSpeed);
            double shots = Math.Ceiling(Math.Min(site.Health, site.MaxHealth * .25) /
                Math.Max(1, unit.DamageIsMissile ? unit.Damage : unit.Damage * unit.DamageChance));
            double window = firstShot + Math.Max(0, shots - 1) * Math.Max(.2, unit.AttackSpeed);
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

        double TimeToFire(ZObject unit, ZObject target, double horizon, bool allowFinishingApproach = false)
        {
            double control = StandoffControlTime(unit, target);
            if (double.IsFinite(control)) return control;
            double recession = FlameRecession(unit, target);
            if (unit.WithinAttackRadius(target))
                return recession > 0 && ZAiGeometry.Distance(unit, target) + recession * unit.AiWeaponWait > unit.RangeTo(target)
                    ? double.PositiveInfinity : unit.AiWeaponWait;
            if (!allowFinishingApproach && UnsupportedRobotChase(unit, target)) return double.PositiveInfinity;
            var (x, y) = FiringApproach(unit, target);
            double arrival = SalvageTravel(unit, x, y);
            if (recession > 0)
            {
                double speed = Math.Max(1, unit.AiTravelSpeed);
                if (recession >= speed) return double.PositiveInfinity;
                arrival *= speed / (speed - recession);
            }
            if (arrival > horizon || world.EngageBarrierBetween(x, y, target.CenterX, target.CenterY) ||
                unit.LosActive && !world.Sight.Clear(x, y, world.Sight.ExemptOf(unit), target.CenterX, target.CenterY, 0))
                return double.PositiveInfinity;
            return Math.Max(arrival, unit.AiWeaponWait);
        }

        double FlameRecession(ZObject unit, ZObject target)
        {
            if (level != ZBotDifficulty.Zod || target.Type != ZFlameTank.Type ||
                !contacts.TryGetValue(target.Id, out var motion)) return 0;
            double gap = Math.Max(1, ZAiGeometry.Distance(unit, target));
            return ((target.CenterX - unit.CenterX) * motion.Vx + (target.CenterY - unit.CenterY) * motion.Vy) / gap;
        }

        static (int X, int Y) FiringApproach(ZObject unit, ZObject target)
        {
            double distance = Math.Max(1, ZAiGeometry.Distance(unit, target));
            double approach = Math.Clamp((distance - unit.RangeTo(target) + 12) / distance, 0, 1);
            return (unit.CenterX + (int)((target.CenterX - unit.CenterX) * approach),
                unit.CenterY + (int)((target.CenterY - unit.CenterY) * approach));
        }

        double RouteDamage(ZObject unit, int x, int y, double duration, double? arrival = null) =>
            EvaluateRouteDamage(unit, x, y, duration, false, out _, out _, arrival: arrival);

        ZObject ThreatAlongMove(ZObject unit, int x, int y, bool includeFixed = true)
        {
            if (tuning.WithdrawalChance <= 0 || !unit.CanAttack()) return null;
            double dx = x - unit.CenterX, dy = y - unit.CenterY;
            double lengthSquared = dx * dx + dy * dy;
            if (lengthSquared < 1) return null;
            ZObject threat = null;
            double earliest = 1;
            foreach (var enemy in enemies)
            {
                if (!enemy.IsUnit || !includeFixed && !enemy.IsMobile || enemy.Stunned ||
                    !enemy.CanAttackObject(unit)) continue;
                double ex = enemy.CenterX - unit.CenterX, ey = enemy.CenterY - unit.CenterY;
                double projection = ex * dx + ey * dy;
                if (projection <= 0) continue;
                double step = Math.Min(1, projection / lengthSquared);
                double gapX = ex - dx * step, gapY = ey - dy * step;
                double reach = 1.5 * enemy.RangeTo(unit);
                if (gapX * gapX + gapY * gapY > reach * reach) continue;
                double startGap = ex * ex + ey * ey - reach * reach;
                double entry = startGap <= 0 ? 0 :
                    startGap / (projection + Math.Sqrt(Math.Max(0, projection * projection - lengthSquared * startGap)));
                if (entry >= earliest) continue;
                int px = unit.CenterX + (int)(dx * step), py = unit.CenterY + (int)(dy * step);
                if (world.EngageBarrierBetween(enemy.CenterX, enemy.CenterY, px, py) ||
                    enemy.LosActive && !world.Sight.Clear(enemy.CenterX, enemy.CenterY, world.Sight.ExemptOf(enemy), px, py, 0))
                    continue;
                double contact = Math.Max(0, Math.Sqrt(ex * ex + ey * ey) - enemy.RangeTo(unit)) /
                    Math.Max(1, enemy.AiTravelSpeed + unit.AiTravelSpeed);
                if (!UnfavorableApproach(unit, enemy) &&
                    (enemy.Type != ZFlameTank.Type || HasFireSupport(unit, enemy) ||
                    !LosesImminentContact(unit, enemy, contact))) continue;
                earliest = entry;
                threat = enemy;
            }
            return threat;
        }

        bool UnfavorableApproach(ZObject unit, ZObject enemy)
        {
            if (ShouldWithdraw(unit, enemy, Engagement(unit, enemy, openingAttack: true))) return true;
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
                double eta = gap / Math.Max(1, enemy.AiTravelSpeed);
                if (eta >= arrival || AlreadyRetreating(unit, enemy) ||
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
            if (unit.PathMode != WpMode.None && !orders.Stop(unit, unit.AttackObject)) return false;
            planned.Add(unit.Id);
            world.DebugDecision?.Invoke(unit, "AI 2026", "Hold outside a stronger approaching tank's fire");
            return true;
        }

        bool WithdrawalInProgress(ZObject unit) =>
            withdrawals.TryGetValue(unit.Id, out var withdrawal) && world.Time < withdrawal.Since + withdrawal.Delay &&
            world.Get(withdrawal.Enemy) is ZObject threat && Alive(threat) && enemies.Contains(threat) &&
            AlreadyRetreating(unit, threat);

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
            planned.Remove(unit.Id);
            if (!TryAlternateFlagRoute(unit)) planned.Add(unit.Id);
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
            double? arrival = null)
        {
            double damage = 0, peakCrewDamage = 0;
            crewDamage = 0;
            crewThreat = null;
            int crewHealth = level == ZBotDifficulty.Zod && (forecastingOpenLid || unit.CanBeSniped())
                ? unit.Drivers[0] : 0;
            const int steps = 4;
            int startX = unit.CenterX, startY = unit.CenterY;
            int left = Math.Min(startX, x), right = Math.Max(startX, x);
            int top = Math.Min(startY, y), bottom = Math.Max(startY, y);
            Span<(int X, int Y, double Time)> samples = stackalloc (int, int, double)[steps + 1];
            for (int step = 0; step <= steps; step++)
            {
                double time = duration * step / steps;
                if (arrival is double travel)
                {
                    double progress = time >= travel ? 1 : time / travel;
                    samples[step] = (startX + (int)((x - startX) * progress), startY + (int)((y - startY) * progress), time);
                }
                else samples[step] = (startX + (x - startX) * step / steps, startY + (y - startY) * step / steps, time);
            }
            double predictionTime = Math.Min(duration, 2);
            foreach (var enemy in enemies)
            {
                if (enemy == oneShotTarget || !enemy.IsUnit || enemy.Stunned ||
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
                double damageToCrew = 0;
                foreach (var (px, py, time) in samples)
                {
                    if (time + halfStep < ready || time < firstShot && driverRate <= 0) continue;
                    double lookAhead = Math.Min(time, 2);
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
            ZObject helper = null, partner = null, pursuer = null;
            double best = 0;
            foreach (var unit in units)
            {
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
                    if (ally == unit || ally == sortieCrew || IsFrontCover(ally) || ally == fortReserve ||
                        planned.Contains(ally.Id) || ally.Stunned || ally.BehaviorDodging || !ally.CanOverwriteWP() ||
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
                        }
                        continue;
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
                    }
                }
            }
            if (helper != null && Issue(helper, pursuer, WpMode.Attack, urgent: true, reason: "Cover a threatened ally") &&
                partner != null) Issue(partner, pursuer, WpMode.Attack, urgent: true, reason: "Concentrate relief fire");
        }

        double ExpectedCombatFirepower(ZObject attacker, ZObject target) =>
            ZAiCombat.Firepower(attacker) * GrenadeFirepowerMultiplier(attacker, target) *
            (1 - ZAiCombat.Avoidance(target, attacker));

        ZObject ThreatOnAdvance(ZObject unit, out double arrival)
        {
            arrival = 0;
            if (planned.Contains(unit.Id) || unit.Stunned || !unit.CanAttack() || !unit.IsMoving ||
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

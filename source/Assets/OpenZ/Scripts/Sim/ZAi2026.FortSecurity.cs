using System;
using System.Collections.Generic;
using System.Linq;

namespace OpenZ.Sim
{
    internal sealed partial class ZAi2026
    {
        ZObject fortReserve;
        string fortCannonOrder;
        double nextFortReview, nextCounterattack, exposureSince = -1;
        int reserveX, reserveY;
        bool gateReservePriority, reserveAtPerimeter;
        ZObject perimeterThreat;
        int perimeterX, perimeterY;
        double perimeterArrival;
        readonly HashSet<int> cornerDefenders = new();
        readonly List<(ZObject Unit, int X, int Y, double Travel, double Health, bool AtGate, bool Bombards)> fortForecast = new();
        readonly List<ZObject> fortForecastDefenders = new();
        readonly HashSet<int> forecastVolleys = new();
        readonly Dictionary<int, int> forecastGrenades = new();
        ZAiTeamPlay.Threat forecastHomeThreat;
        double nextHomeForecast;
        const double FortGuardBuildBudget = 15 * 60;

        static double MobileBuildValue(ZObject unit) => Math.Max(1, unit.U?.build_time ?? FortGuardBuildBudget);

        double StandingGuardBudget(int gateX, int gateY)
        {
            int missiles = CountEntranceMissiles(home);
            return FortGuardBuildBudget * (missiles >= 2 ? .25 : missiles == 1 && EntranceTurretCount(home) >= 2
                ? .55 : CannonCovers(gateX, gateY) ? .75 : 1);
        }

        static bool IsEntranceMount(ZObject fort, int x, int y) =>
            (x - fort.LocX is 16 or 112) && y - fort.LocY == (fort.Type == "fort_front" ? 48 : 0);

        int CountEntranceMissiles(ZObject fort) => CountEntranceTurrets(fort, missilesOnly: true);

        int EntranceTurretCount(ZObject fort) => CountEntranceTurrets(fort, missilesOnly: false);

        int CountEntranceTurrets(ZObject fort, bool missilesOnly)
        {
            int count = 0;
            foreach (var gun in world.UnitObjects)
                if (gun.IsTowerGun && Alive(gun) && gun.Owner == fort.Owner && IsEntranceMount(fort, gun.LocX, gun.LocY) &&
                    (world.AreAllied(team, gun.Owner) || enemies.Contains(gun)) &&
                    (!missilesOnly || gun.Type == "missile_cannon")) count++;
            return count;
        }

        ZAiTeamPlay.Threat ForecastHomeThreat()
        {
            if (world.Time < nextHomeForecast && forecastHomeThreat.Fort == home &&
                (forecastHomeThreat.Enemy == null || Alive(forecastHomeThreat.Enemy) && enemies.Contains(forecastHomeThreat.Enemy)))
                return forecastHomeThreat;
            nextHomeForecast = world.Time + (level == ZBotDifficulty.Zod ? .75 : 1.5);
            fortForecast.Clear();
            forecastGrenades.Clear();
            bool hasGate = home.GetCreationMovePoint(out int gateX, out int gateY);
            const int horizon = 28, step = 2;
            double committedBuildValue = 0;
            var homeZone = world.ZoneOf(home);
            foreach (var attacker in enemies)
            {
                if (!attacker.IsUnit || attacker.Stunned || !attacker.CanAttack() && !attacker.CanMove ||
                    ZAiGeometry.Distance(attacker, home) > attacker.AttackRadius + horizon * attacker.AiTravelSpeed + 100)
                    continue;
                int intent = attacker.PathMode == WpMode.Dodge ? 1 : 0;
                bool observe = world.UseAi2026ObservedApproaches;
                bool explicitEntry = observe ? ObservedOrderTarget(attacker, WpMode.EnterFort) == home :
                    !sight.HasLimitedInformation && attacker.Waypoints.Count > intent &&
                        attacker.Waypoints[intent].mode == WpMode.EnterFort && attacker.Waypoints[intent].refId == home.Id;
                var attackTarget = observe ? ObservedOrderTarget(attacker, WpMode.Attack) :
                    !sight.HasLimitedInformation && attacker.Waypoints.Count > intent &&
                    attacker.Waypoints[intent].mode == WpMode.Attack ? world.Get(attacker.Waypoints[intent].refId) : null;
                attackTarget ??= attacker.AttackObject;
                bool aimsAtTurret = attackTarget is { IsTowerGun: true } && attackTarget.Owner == home.Owner &&
                    (homeZone?.Contains(attackTarget.CenterX, attackTarget.CenterY) ??
                    ZAiGeometry.Distance(home, attackTarget) < 120);
                bool aimedMove = confirmedApproaches.TryGetValue(attacker, out var advance) &&
                    advance.Mode is WpMode.Move or WpMode.ForceMove &&
                    (homeZone?.Contains(advance.X, advance.Y) ??
                    ZAiGeometry.DistanceSquared(home, advance.X, advance.Y) < 160L * 160);
                bool aiming = observe ? attackTarget == home ||
                    attacker.AttackObject == home && attacker.WithinAttackRadius(home) :
                    attacker.AttackObject == home || !sight.HasLimitedInformation && SalvageOrder(attacker, home, WpMode.Attack);
                bool canEnter = hasGate && attacker.CanMove && home.CanEnterFort(attacker.Owner);
                bool canBombard = attacker.CanAttackObject(home);
                if (!canEnter && !canBombard) continue;
                int x = attacker.CenterX, y = attacker.CenterY;
                if (attacker.CanMove)
                {
                    if (explicitEntry && canEnter) (x, y) = (gateX, gateY);
                    else if (aimsAtTurret && attacker.CanAttackObject(attackTarget))
                        (x, y) = FiringApproach(attacker, attackTarget);
                    else if (aimedMove) (x, y) = (advance.X, advance.Y);
                    else if (aiming && canBombard && !attacker.WithinAttackRadius(home))
                        (x, y) = FiringApproach(attacker, home);
                    else if (contacts.TryGetValue(attacker.Id, out var motion) && world.Time - motion.HeadingSince >= 1.5 &&
                        (home.CenterX - x) * motion.Vx + (home.CenterY - y) * motion.Vy >
                            ZAiGeometry.Distance(attacker, home) * 2 &&
                        (home.CenterX - x) * motion.PreviousVx + (home.CenterY - y) * motion.PreviousVy > 0)
                    {
                        int predictedX = x + (int)(motion.Vx * 14), predictedY = y + (int)(motion.Vy * 14);
                        if (!world.EngageBarrierBetween(x, y, predictedX, predictedY))
                            (x, y) = (predictedX, predictedY);
                    }
                }
                bool advances = x != attacker.CenterX || y != attacker.CenterY;
                bool alongGate = canEnter && (explicitEntry || advances &&
                    ZAiGeometry.DistanceSquared(home, x, y) < ZAiGeometry.DistanceSquared(attacker, home.CenterX, home.CenterY) &&
                    (long)(x - gateX) * (x - gateX) + (long)(y - gateY) * (y - gateY) < 120L * 120);
                bool bombards = canBombard && (aiming || advances && !explicitEntry);
                if (!alongGate && !bombards && !aimsAtTurret && !aimedMove) continue;
                double travel = Math.Sqrt(ZAiGeometry.DistanceSquared(attacker, x, y)) /
                    Math.Max(1, attacker.AiTravelSpeed);
                if (travel > 0 && (explicitEntry || aiming || aimsAtTurret || aimedMove))
                {
                    travel = SalvageTravel(attacker, x, y, boarding: explicitEntry && canEnter, before: horizon + step);
                    if (!double.IsFinite(travel)) (x, y) = (attacker.CenterX, attacker.CenterY);
                }
                fortForecast.Add((attacker, x, y, travel, attacker.Health, alongGate, bombards));
                if (explicitEntry || aiming || aimsAtTurret || aimedMove)
                    committedBuildValue += MobileBuildValue(attacker) / (1 + travel / 8);
            }
            if (fortForecast.Count == 0)
                return forecastHomeThreat = new ZAiTeamPlay.Threat(home, null, 0);

            fortForecastDefenders.Clear();
            foreach (var ally in allies)
                if (!ally.Stunned && ally.CanAttack() && (!ally.IsMobile || ally.IsFortDefender ||
                    ally.AttackObject != null && ZAiGeometry.Distance(ally, home) <= 370))
                    fortForecastDefenders.Add(ally);
            ZObject primary = null;
            double deadline = double.PositiveInfinity, bombardment = double.PositiveInfinity, urgency = 0, damage = 0;
            for (int time = 0; time <= 240;)
            {
                // Each defender spends one volley per interval. Attackers share the damage they do to the fort.
                int interval = time < horizon ? step : 8;
                forecastVolleys.Clear();
                double firepower = 0, grenadeDamage = 0;
                double nextSuppression = double.PositiveInfinity;
                ZObject heaviest = null;
                double highest = 0;
                for (int i = 0; i < fortForecast.Count; i++)
                {
                    var threat = fortForecast[i];
                    if (threat.Health <= 0) continue;
                    var unit = threat.Unit;
                    double fraction = Math.Min(1, time / Math.Max(1, threat.Travel));
                    int px = unit.CenterX + (int)((threat.X - unit.CenterX) * fraction);
                    int py = unit.CenterY + (int)((threat.Y - unit.CenterY) * fraction);
                    double defensePower = 0;
                    foreach (var defender in fortForecastDefenders)
                    {
                        if (defender.Stunned || !defender.CanAttackObject(unit) ||
                            defender.AiWeaponWait > time || defender.IsMobile && !defender.IsFortDefender &&
                                (defender.AttackObject != unit || ZAiGeometry.Distance(defender, home) > 370)) continue;
                        if (ZAiGeometry.DistanceSquared(defender, px, py) > (long)defender.RangeTo(unit) * defender.RangeTo(unit))
                            continue;
                        if (world.EngageBarrierBetween(defender.CenterX, defender.CenterY, px, py) ||
                            defender.LosActive && !world.Sight.Clear(defender.CenterX, defender.CenterY,
                                world.Sight.ExemptOf(defender), px, py, 0)) continue;
                        // Charge the volley to the first live attacker in that defender's firing arc.
                        if (!forecastVolleys.Add(defender.Id)) continue;
                        defensePower += ExpectedCombatFirepower(defender, unit);
                    }
                    threat.Health -= defensePower * interval;
                    fortForecast[i] = threat;
                    if (threat.Health <= 0) continue;
                    if (threat.AtGate && (long)(px - gateX) * (px - gateX) + (long)(py - gateY) * (py - gateY) <= 30L * 30 &&
                        time < deadline)
                    {
                        deadline = time;
                        primary = unit;
                        urgency = Math.Max(urgency, 2);
                    }
                    if (!threat.Bombards || unit.AiWeaponWait > time ||
                        !unit.InPlannedReach(home, px, py, unit.RangeTo(home)) ||
                        world.EngageBarrierBetween(px, py, home.CenterX, home.CenterY) ||
                        unit.LosActive && !world.Sight.ClearFrom(px, py, world.Sight.ExemptOf(unit), home)) continue;
                    var grenadeCarrier = unit.Leader ?? unit;
                    double rate = ZAiCombat.Firepower(unit);
                    if (!unit.HasExplosivesFlag && grenadeCarrier.Grenades > 0)
                    {
                        forecastGrenades.TryGetValue(grenadeCarrier.Id, out int used);
                        if (used < grenadeCarrier.Grenades)
                        {
                            forecastGrenades[grenadeCarrier.Id] = used + 1;
                            grenadeDamage += world.S.grenade_damage * ZConst.MAX_UNIT_HEALTH;
                            heaviest ??= unit;
                        }
                        continue;
                    }
                    firepower += rate;
                    if (defensePower > 0) nextSuppression = Math.Min(nextSuppression, threat.Health / defensePower);
                    if (rate > highest)
                    {
                        highest = rate;
                        heaviest = unit;
                    }
                }
                double incoming = firepower * interval + grenadeDamage;
                if (heaviest != null && damage + incoming >= home.Health)
                {
                    bombardment = time + Math.Max(0, home.Health - damage - grenadeDamage) / Math.Max(1, firepower);
                }
                else if (heaviest != null && time >= horizon && firepower > 0 &&
                    (home.Health - damage - grenadeDamage) / firepower <= nextSuppression)
                {
                    // The settled attackers can finish before local fire removes the first shooter.
                    bombardment = time + Math.Max(0, home.Health - damage - grenadeDamage) / firepower;
                }
                if (double.IsFinite(bombardment))
                {
                    if (bombardment < deadline)
                    {
                        primary = heaviest;
                        deadline = bombardment;
                    }
                    urgency = Math.Max(urgency, Math.Clamp(60 / Math.Max(1, bombardment), .5, 4));
                    break;
                }
                if (time >= horizon && incoming == 0) break;
                damage += incoming;
                time += interval;
            }
            if (committedBuildValue > 0)
            {
                if (primary == null)
                    foreach (var forecast in fortForecast)
                        if (forecast.Travel < deadline)
                        {
                            primary = forecast.Unit;
                            deadline = forecast.Travel;
                        }
                urgency += committedBuildValue / 180;
            }
            forecastHomeThreat = new ZAiTeamPlay.Threat(home, primary, urgency, deadline, bombardment);
            return forecastHomeThreat;
        }

        ZAiTeamPlay.Threat WarnOfFortApproach(ZAiTeamPlay.Threat current)
        {
            bool observe = world.UseAi2026ObservedApproaches;
            if (current.Enemy == null || !observe && sight.HasLimitedInformation || !home.GetCreationMovePoint(out int x, out int y))
                return current;
            double deadline = Math.Min(30, current.BombardmentDeadline);
            ZObject runner = null;
            // Armor can open an entry route by destroying the guns before anyone moves to enter.
            foreach (var attacker in enemies)
            {
                if (attacker.Kind != ZKind.Vehicle || attacker.Stunned) continue;
                var cannon = observe ? ObservedOrderTarget(attacker, WpMode.Attack) :
                    attacker.Waypoints.Count != 0 && attacker.Waypoints[0].mode == WpMode.Attack
                        ? world.Get(attacker.Waypoints[0].refId) : null;
                if (cannon == null || cannon.Owner != team || !CannonProvidesCoverage(cannon, x, y)) continue;
                double arrival = TimeToFire(attacker, cannon, 28);
                if (arrival >= deadline) continue;
                deadline = arrival;
                runner = attacker;
            }
            bool coveredGate = CannonCovers(x, y);
            foreach (var enemy in enemies)
            {
                if (!enemy.IsUnit || enemy.IsMinion || enemy.Stunned || !enemy.CanMove ||
                    enemy.Waypoints.Count == 0 || !home.CanEnterFort(enemy.Owner) || coveredGate) continue;
                if (observe)
                {
                    if (ObservedOrderTarget(enemy, WpMode.EnterFort) != home) continue;
                }
                else
                {
                    int index = enemy.Waypoints[0].mode == WpMode.Dodge ? 1 : 0;
                    if (index >= enemy.Waypoints.Count) continue;
                    var order = enemy.Waypoints[index];
                    if (order.mode != WpMode.EnterFort || order.refId != home.Id) continue;
                }
                double arrival = SalvageTravel(enemy, x, y, boarding: true, before: deadline);
                if (arrival >= deadline) continue;
                deadline = arrival;
                runner = enemy;
            }
            if (runner == null) return current;
            return new ZAiTeamPlay.Threat(home, runner, Math.Max(1.7, current.Urgency), deadline,
                current.BombardmentDeadline);
        }

        void PlanFortSecurity()
        {
            if (!home.GetCreationMovePoint(out int gateX, out int gateY)) return;
            bool review = world.Time >= nextFortReview;
            if (review)
            {
                nextFortReview = world.Time + tuning.Strategy;
                var previous = fortReserve;
                var previousPost = ZWaypoint.Move(reserveX, reserveY);
                ReviewFortExposure(gateX, gateY);
                if (!EmergencyAtHome && previous != null &&
                    previous != fortReserve && Alive(previous) && previous.AttackObject == null &&
                    !orders.IsReserved(previous.Id) && previous.CanOverwriteWP() && MaintainsDefense(previous, previousPost))
                    orders.Stop(previous, null);
                PlanFortCannon(gateX, gateY);
            }
            if (level == ZBotDifficulty.Zod) PlanFortCounterattack(gateX, gateY);
            if (homeThreatened && !gateReservePriority && !reserveAtPerimeter || fortReserve == null || !Alive(fortReserve) ||
                fortReserve.Owner != team || !Commandable(fortReserve) || !fortReserve.CanAttack() ||
                fortReserve.Stunned || fortReserve.BehaviorDodging || fortReserve.AttackObject != null ||
                !fortReserve.CanOverwriteWP()) return;
            if (fortReserve.Waypoints.Count != 0 && HasMissionOtherThanCombat(fortReserve)) return;
            if (orders.IsReserved(fortReserve.Id)) return;
            // An immediate defense is handled separately. Let a viable driver flank take priority over a preventive post.
            if (tuning.AdvancedTacticChance > 0 && InMicroFocus(fortReserve) &&
                (driverFlanks.ContainsKey(fortReserve.Id) || TryStartDriverCrossfire(fortReserve))) return;
            if (!homeThreatened && !gateReservePriority && !reserveAtPerimeter &&
                MaintainsDefense(fortReserve, ZWaypoint.Move(reserveX, reserveY)) && fortReserve.Waypoints.Count == 0 &&
                TryReservePoint(fortReserve, gateX, gateY, out int patrolX, out int patrolY, otherSide: true))
                (reserveX, reserveY) = (patrolX, patrolY);
            if (MaintainsDefense(fortReserve, ZWaypoint.Move(reserveX, reserveY)) ||
                IssueMove(fortReserve, reserveX, reserveY))
                orders.Reserve(fortReserve.Id);
        }

        double nextCoveredFortRedeployment;
        readonly Dictionary<ZObject, (ZObject Flag, Team Owner, ZWaypoint Order, double Until)> fortRedeployments = new();
        readonly List<ZObject> completedFortRedeployments = new();

        void MaintainFortRedeployments()
        {
            if (EmergencyAtHome) { fortRedeployments.Clear(); return; }
            completedFortRedeployments.Clear();
            foreach (var (unit, mission) in fortRedeployments)
            {
                if (!Alive(unit) || unit.Owner != team || world.Time >= mission.Until || unit.AttackObject != null ||
                    mission.Flag.Owner != mission.Owner)
                {
                    completedFortRedeployments.Add(unit);
                    continue;
                }
                if (unit.BehaviorDodging || orders.IsReserved(unit.Id)) continue;
                if (!MaintainsDefense(unit, mission.Order) || WithdrawalInProgress(unit)) completedFortRedeployments.Add(unit);
                else if (mission.Order.refId < 0 && level >= ZBotDifficulty.Skilled &&
                    ZAiGeometry.DistanceSquared(unit, mission.Order.x, mission.Order.y) <= 20L * 20 &&
                    TryClaimFromFieldPost(unit)) completedFortRedeployments.Add(unit);
                else if (ThreatAlongMove(unit, mission.Order.x, mission.Order.y, considerLethalRisk: true) == null)
                    orders.Reserve(unit.Id);
            }
            foreach (var unit in completedFortRedeployments) fortRedeployments.Remove(unit);
        }

        bool TryClaimFromFieldPost(ZObject unit)
        {
            ZObject objective = null;
            double best = 0;
            foreach (var flag in objectives)
            {
                if (flag.Type != "flag" || world.AreAllied(team, flag.Owner) || !world.CanCaptureFlag(team, flag) ||
                    assigned.ContainsKey(flag.Id) || ZAiGeometry.DistanceSquared(unit, flag.CenterX, flag.CenterY) > 280L * 280) continue;
                double travel = SalvageTravel(unit, flag.CenterX, flag.CenterY, boarding: true, before: 12);
                double value = FlagImportance(flag) / (1 + travel * .17);
                if (value <= best || !CanShiftTerritorialCover(unit, flag, flag.CenterX, flag.CenterY, travel) ||
                    !CanStageWithCover(unit, flag.CenterX, flag.CenterY, travel) ||
                    ExposedCrateOnLeg(unit, flag.CenterX, flag.CenterY, travel + 3) != null ||
                    !CanCompleteFlagRun(unit, flag, travel)) continue;
                (objective, best) = (flag, value);
            }
            return objective != null && Issue(unit, objective, WpMode.Move, urgent: true,
                reason: "Advance from an outer post to a reachable flag");
        }

        void RedeploySurplusFortDefense()
        {
            if (world.Time < nextCoveredFortRedeployment || world.Time < OpeningClaimEnd ||
                !home.GetCreationMovePoint(out int gateX, out int gateY) ||
                homeThreatened && (homeThreat.Deadline <= 16 || homeThreat.Enemy.AttackObject == home)) return;
            nextCoveredFortRedeployment = world.Time + 1;
            bool covered = CannonCovers(gateX, gateY);
            int nearby = 0;
            foreach (var unit in units)
                if (ZAiGeometry.DistanceSquared(unit, gateX, gateY) <= 235L * 235 && !LeavingFort(unit)) nearby++;
            int surplus = nearby - (covered ? 2 : 3);
            if (surplus <= 0) return;
            ZObject runner = null, objective = null, screen = null, outpost = null;
            double best = double.PositiveInfinity;
            double bestScreen = double.PositiveInfinity;
            foreach (var unit in units)
            {
                if (!AvailableSurplus(unit)) continue;
                foreach (var flag in world.Flags)
                {
                    if (ZAiGeometry.DistanceSquared(flag, gateX, gateY) < 260L * 260 || assigned.ContainsKey(flag.Id)) continue;
                    if (!world.AreAllied(team, flag.Owner))
                    {
                        if (!world.CanCaptureFlag(team, flag)) continue;
                        double eta = SalvageTravel(unit, flag.CenterX, flag.CenterY, boarding: true, before: Math.Min(best, 38));
                        if (!double.IsFinite(eta) || !CanCompleteFlagRun(unit, flag, eta) ||
                            ExposedCrateOnLeg(unit, flag.CenterX, flag.CenterY, eta + 3) != null) continue;
                        best = eta;
                        runner = unit;
                        objective = flag;
                    }
                    else if (FrontPressure(flag, out _) > 0 && !OutpostAlreadyHasMobileCover(flag))
                    {
                        double eta = SalvageTravel(unit, flag.CenterX, flag.CenterY, before: Math.Min(bestScreen, 34));
                        if (!double.IsFinite(eta) || !CanHoldTerritory(unit, flag, flag.CenterX, flag.CenterY, eta) ||
                            ExposedCrateOnLeg(unit, flag.CenterX, flag.CenterY, eta + 3) != null) continue;
                        bestScreen = eta;
                        screen = unit;
                        outpost = flag;
                    }
                }
            }
            bool dispatched = runner != null && Issue(runner, objective, WpMode.Move, reason: "Redeploy surplus mobile defense from the fort");
            if (dispatched)
                RememberRedeployment(runner, objective, best);
            else if (screen != null && IssueMove(screen, outpost.CenterX, outpost.CenterY, "Screen a pressured outpost with surplus fort defense"))
            {
                RememberRedeployment(screen, outpost, bestScreen);
                dispatched = true;
            }
            if (level >= ZBotDifficulty.Skilled && (!dispatched || surplus >= 2)) StageSurplusOnAnOuterApproach();

            void StageSurplusOnAnOuterApproach()
            {
                ZObject staged = null, sector = null;
                int postX = 0, postY = 0;
                double travel = 0, lowestCost = double.PositiveInfinity;
                foreach (var flag in world.Flags)
                {
                    double dx = flag.CenterX - gateX, dy = flag.CenterY - gateY;
                    double distance = Math.Sqrt(dx * dx + dy * dy);
                    if (distance < 360 || !sight.CanSee(flag.CenterX, flag.CenterY, false) ||
                        (world.AreAllied(team, flag.Owner) ? FrontPressure(flag, out _) <= 0 : !world.CanCaptureFlag(team, flag))) continue;
                    foreach (var unit in units)
                    {
                        if (!AvailableSurplus(unit)) continue;
                        for (int side = -2; side <= 2; side++)
                        {
                            int x = gateX + (int)((dx * 292 - side * dy * 72) / distance);
                            int y = gateY + (int)((dy * 292 + side * dx * 72) / distance);
                            double eta = SalvageTravel(unit, x, y, before: Math.Min(18, lowestCost));
                            double cost = eta + distance / 180 + Math.Abs(side) * .75;
                            if (cost >= lowestCost || StageOccupied(x, y) ||
                                !CanShiftTerritorialCover(unit, flag, x, y, eta) || !CanStageWithCover(unit, x, y, eta) ||
                                ThreatAlongMove(unit, x, y, considerLethalRisk: true) != null ||
                                RouteDamage(unit, x, y, eta + 1) >= unit.Health * .25 ||
                                ExposedCrateOnLeg(unit, x, y, eta + 3) != null || !DirectEgress(unit, x, y)) continue;
                            (staged, sector, postX, postY, travel, lowestCost) = (unit, flag, x, y, eta, cost);
                        }
                    }
                }
                if (staged != null && IssueMove(staged, postX, postY, "Stage surplus fort defense on a field approach"))
                    RememberRedeployment(staged, sector, travel, watch: true);
            }

            bool DirectEgress(ZObject unit, int x, int y)
            {
                using var grid = world.Path.Kind(world.GridKindOf(unit));
                return world.Path.DirectPathPossible(unit.LocX + 8, unit.LocY + 8, x, y, unit.IsRobot, false);
            }

            bool StageOccupied(int x, int y)
            {
                foreach (var ally in units)
                    if (ZAiGeometry.DistanceSquared(ally, x, y) <= 56L * 56 || MaintainsDefense(ally, ZWaypoint.Move(x, y))) return true;
                foreach (var mission in fortRedeployments.Values)
                    if (Math.Abs(mission.Order.x - x) <= 56 && Math.Abs(mission.Order.y - y) <= 56) return true;
                return false;
            }

            bool AvailableSurplus(ZObject unit) => unit != fortReserve && unit.CanAttack() && !orders.IsReserved(unit.Id) &&
                unit.CanOverwriteWP() && !unit.Stunned && !unit.BehaviorDodging && unit.AttackObject == null && !LeavingFort(unit) &&
                !IsFrontCover(unit) && !HoldingFront(unit) && !HoldingExit(unit) && !WithdrawalInProgress(unit) &&
                !HasMissionOtherThanCombat(unit) && !HoldingSalvageOrder(unit) &&
                ZAiGeometry.DistanceSquared(unit, gateX, gateY) <= 235L * 235;

            void RememberRedeployment(ZObject unit, ZObject flag, double travel, bool watch = false) =>
                fortRedeployments[unit] = (flag, flag.Owner, unit.Waypoints[0], world.Time + travel + (watch ? 18 : 4));

            bool OutpostAlreadyHasMobileCover(ZObject flag)
            {
                foreach (var ally in units)
                {
                    if (ZAiGeometry.DistanceSquared(ally, flag.CenterX, flag.CenterY) <= 90L * 90 ||
                        ally.Waypoints.Count != 0 && MaintainsDefense(ally, ZWaypoint.Move(flag.CenterX, flag.CenterY))) return true;
                }
                return false;
            }

            bool LeavingFort(ZObject unit)
            {
                if (unit.Waypoints.Count == 0) return false;
                var order = unit.Waypoints[0];
                if (order.mode is not (WpMode.Move or WpMode.Attack or WpMode.ForceMove)) return false;
                long x = order.x - gateX, y = order.y - gateY;
                return x * x + y * y > 235L * 235;
            }
        }

        void ReviewFortExposure(int gateX, int gateY)
        {
            var previous = fortReserve;
            fortReserve = null;
            reserveAtPerimeter = false;
            if (level == ZBotDifficulty.Zod) ReviewFortPerimeter(gateX, gateY);
            double horizon = tuning.FortHorizon;
            double pressure = 0;
            foreach (var contact in contacts.Values)
            {
                if (contact.Power <= 0) continue;
                double age = world.Time - contact.SeenAt;
                if (age >= tuning.Memory) continue;
                double dx = gateX - contact.X, dy = gateY - contact.Y;
                double distance = Math.Sqrt(dx * dx + dy * dy);
                if (contact.Mobile && distance > 160 && dx * contact.Vx + dy * contact.Vy < -distance * 3)
                    continue;
                double eta = contact.Mobile ? Math.Max(0, distance - 96) / Math.Max(1, contact.Speed)
                    : distance <= contact.AttackRange ? 0 : double.PositiveInfinity;
                if (eta >= horizon) continue;
                pressure += contact.Power * (1 - .65 * eta / horizon) * (1 - age / tuning.Memory);
            }
            bool exposedFront = false;
            foreach (var flag in objectives)
            {
                if (flag.Type != "flag" || flag.Owner == Team.Neutral || world.AreAllied(team, flag.Owner) ||
                    ZAiGeometry.DistanceSquared(flag, gateX, gateY) > 420L * 420) continue;
                exposedFront = true;
                break;
            }

            double staticPower = 0;
            foreach (var ally in allies)
            {
                if (CannonProvidesCoverage(ally, gateX, gateY))
                    staticPower += ZAiCombat.Power(ally);
            }
            double needed = pressure * (.65 + .35 * (1 - home.Health / (double)Math.Max(1, home.MaxHealth)));
            if (world.Time >= 30 && (exposedFront || home.Health < home.MaxHealth * .65))
                needed = Math.Max(needed, 28);
            double gateRisk = Math.Max(0, needed - staticPower);
            bool perimeterOpen = perimeterThreat != null && !CannonCovers(perimeterX, perimeterY);
            bool preventBreach = level == ZBotDifficulty.Zod && world.Time >= 75 && units.Count >= 6 &&
                exposedFront && !CannonCovers(gateX, gateY);
            if (gateRisk <= 0 && !perimeterOpen && !preventBreach) exposureSince = -1;
            else if (exposureSince < 0) exposureSince = world.Time;

            int cornerX = 0, cornerY = 0;
            double cornerRisk = ExposedCorner(gateX, gateY, out cornerX, out cornerY);
            double gateDeadline = level == ZBotDifficulty.Zod ? GateApproachDeadline(gateX, gateY) : double.PositiveInfinity;
            bool imminentEntry = gateDeadline <= 30 && gateDeadline <= homeThreat.BombardmentDeadline;
            bool keepGateCovered = level == ZBotDifficulty.Zod && cornerRisk > 0 && staticPower == 0 &&
                units.Count >= 2 && homeThreat.BombardmentDeadline > 15;
            gateReservePriority = imminentEntry || keepGateCovered;
            if (keepGateCovered) gateRisk = Math.Max(28, gateRisk);
            bool guardCorner = !gateReservePriority && cornerRisk > 0 && cornerRisk >= gateRisk;
            if (!guardCorner && gateRisk <= 0 && !perimeterOpen) return;

            // Leave small opening armies free unless danger is already close.
            if (units.Count < 3 && !homeThreatened && pressure < 28 && cornerRisk < 28) return;
            double budget = StandingGuardBudget(gateX, gateY);
            double score = 0;
            foreach (var unit in units)
            {
                if (unit == sortieCrew || unit == diversionUnit || unit == bridgeShooter ||
                    unit.Stunned || unit.BehaviorDodging || !unit.CanAttack() || !unit.CanOverwriteWP() ||
                    orders.IsReserved(unit.Id) || HasMissionOtherThanCombat(unit) || HoldingSalvageOrder(unit) ||
                    unit.AttackObject != null || MobileBuildValue(unit) > budget) continue;
                int x, y, frontX = 0, frontY = 0;
                bool intercept = perimeterOpen && !imminentEntry && !guardCorner &&
                    CanCommitAttack(unit, perimeterThreat) &&
                    TryPerimeterPost(unit, gateX, gateY, out frontX, out frontY);
                if (intercept)
                {
                    x = frontX;
                    y = frontY;
                }
                else
                {
                    if (!guardCorner && gateRisk <= 0) continue;
                    bool post = guardCorner ? TryCornerPost(unit, home, cornerX, cornerY, out x, out y) :
                        gateReservePriority ? TryGateInterceptPost(unit, gateX, gateY, out x, out y) :
                        TryReservePoint(unit, gateX, gateY, out x, out y);
                    if (!post) continue;
                }
                double distance = Math.Sqrt(ZAiGeometry.DistanceSquared(unit, x, y));
                double eta = gateReservePriority || intercept ? SalvageTravel(unit, x, y, before: horizon * .55) :
                    distance / Math.Max(1, unit.AiTravelSpeed);
                if (eta > horizon * .55) continue;
                if (intercept && eta + Math.Max(1.75, unit.AiWeaponWait) > perimeterArrival + 5) continue;
                double value = ZAiCombat.Power(unit) / (1 + eta / 6);
                if (gateReservePriority)
                    value *= eta <= gateDeadline ? 1.35 : .65 / (1 + eta - gateDeadline);
                value *= (unit == previous ? 1.2 : 1) *
                    (1 - tuning.FortRankingError * .5 * Occasion(unit.Id, home.Id, 33));
                if (value <= score) continue;
                score = value;
                fortReserve = unit;
                reserveAtPerimeter = intercept;
                reserveX = x;
                reserveY = y;
            }
        }

        void ReviewFortPerimeter(int gateX, int gateY)
        {
            perimeterThreat = null;
            perimeterArrival = double.PositiveInfinity;
            var zone = world.ZoneOf(home);
            if (zone == null || !zone.Contains(gateX, gateY)) return;
            foreach (var enemy in enemies)
            {
                if (!enemy.IsUnit || enemy.IsMinion || !enemy.CanMove || enemy.Stunned ||
                    !enemy.CanAttack() || ZAiGeometry.DistanceSquared(enemy, gateX, gateY) > 720L * 720) continue;
                double dx = gateX - enemy.CenterX, dy = gateY - enemy.CenterY;
                double distance = Math.Max(1, Math.Sqrt(dx * dx + dy * dy));
                bool inside = zone.Contains(enemy.CenterX, enemy.CenterY);
                if (!inside && dx * enemy.Dx + dy * enemy.Dy < distance * 2 &&
                    (world.UseAi2026ObservedApproaches ? ObservedOrderTarget(enemy, WpMode.EnterFort) != home :
                        sight.HasLimitedInformation || !SalvageOrder(enemy, home, WpMode.EnterFort)))
                    continue;
                int edgeX = Math.Clamp(enemy.CenterX, zone.X, zone.X + zone.W);
                int edgeY = Math.Clamp(enemy.CenterY, zone.Y, zone.Y + zone.H);
                double boundaryX = dx == 0 ? 0 : (edgeX - enemy.CenterX) / dx;
                double boundaryY = dy == 0 ? 0 : (edgeY - enemy.CenterY) / dy;
                double entry = Math.Max(boundaryX, boundaryY);
                double seconds = entry * distance / Math.Max(1, enemy.AiTravelSpeed);
                if (seconds >= perimeterArrival || seconds > 20) continue;
                double post = Math.Min(1, entry + 24 / distance);
                int x = enemy.CenterX + (int)(dx * post), y = enemy.CenterY + (int)(dy * post);
                using var grid = world.Path.Kind(world.GridKindOf(enemy));
                if (!world.Path.InSameRegion(enemy.CenterX, enemy.CenterY, gateX, gateY, enemy.IsRobot)) continue;
                perimeterThreat = enemy;
                perimeterX = x;
                perimeterY = y;
                perimeterArrival = seconds;
            }
        }

        bool TryPerimeterPost(ZObject unit, int gateX, int gateY, out int x, out int y)
        {
            double dx = gateX - perimeterX, dy = gateY - perimeterY;
            double distance = Math.Max(1, Math.Sqrt(dx * dx + dy * dy));
            double step = Math.Min(distance, Math.Clamp(unit.RangeTo(perimeterThreat) * .55, 24, 96));
            x = perimeterX + (int)(dx * step / distance);
            y = perimeterY + (int)(dy * step / distance);
            return Reachable(unit, x, y) && !world.EngageBarrierBetween(x, y, perimeterX, perimeterY);
        }

        bool CannonCovers(int x, int y)
        {
            foreach (var ally in allies)
                if (CannonProvidesCoverage(ally, x, y)) return true;
            return false;
        }

        bool CannonProvidesCoverage(ZObject cannon, int x, int y)
        {
            if (cannon.Kind != ZKind.Cannon || !cannon.CanAttack() || cannon.AttackRadius <= 0) return false;
            if (level != ZBotDifficulty.Zod)
                return ZAiGeometry.DistanceSquared(cannon, x, y) <= (long)cannon.AttackRadius * cannon.AttackRadius &&
                    !world.EngageBarrierBetween(cannon.CenterX, cannon.CenterY, x, y);

            var site = new CannonFiringPosition(cannon.CenterX, cannon.CenterY, cannon.StandLevel,
                world.Sight.ExemptOf(cannon), cannon.IsTowerGun);
            return HasCannonFiringLine(cannon.AttackRadius, cannon.LosActive, site, x, y);
        }

        double GateApproachDeadline(int x, int y)
        {
            double deadline = double.PositiveInfinity;
            foreach (var enemy in enemies)
            {
                if (!enemy.IsUnit || !enemy.CanMove || enemy.Stunned || !home.CanEnterFort(enemy.Owner)) continue;
                long square = ZAiGeometry.DistanceSquared(enemy, x, y);
                if (square > 370L * 370) continue;
                double distance = Math.Sqrt(square);
                if (distance > 112 &&
                    (!contacts.TryGetValue(enemy.Id, out var contact) ||
                     (x - enemy.CenterX) * contact.Vx + (y - enemy.CenterY) * contact.Vy <= distance * 2))
                    continue;
                using var grid = world.Path.Kind(world.GridKindOf(enemy));
                if (!world.Path.InSameRegion(enemy.CenterX, enemy.CenterY, x, y, enemy.IsRobot)) continue;
                double arrival = Math.Max(0, distance - 20) / Math.Max(1, enemy.AiTravelSpeed);
                deadline = Math.Min(deadline, arrival);
            }
            return deadline;
        }

        bool TryGateInterceptPost(ZObject unit, int gateX, int gateY, out int x, out int y)
        {
            double dx = gateX - home.CenterX, dy = gateY - home.CenterY;
            double length = Math.Max(1, Math.Sqrt(dx * dx + dy * dy));
            int side = (unit.CenterX - gateX) * -dy + (unit.CenterY - gateY) * dx < 0 ? -1 : 1;
            for (int i = 0; i < 2; i++)
            {
                int shoulder = (i == 0 ? side : -side) * 40;
                x = gateX + (int)((dx * 24 - dy * shoulder) / length);
                y = gateY + (int)((dy * 24 + dx * shoulder) / length);
                if (Reachable(unit, x, y) && !world.EngageBarrierBetween(x, y, gateX, gateY)) return true;
            }
            return TryReservePoint(unit, gateX, gateY, out x, out y);
        }

        void PlanFortCounterattack(int gateX, int gateY)
        {
            if (!homeThreatened || units.Count < 2 || world.Time < nextCounterattack) return;
            nextCounterattack = world.Time + .75;
            // A corner sortie needs a unit left at the entrance, or an existing gun covering it.
            if (gateReservePriority && (fortReserve == null || !Alive(fortReserve) || fortReserve.Owner != team)) return;

            ZObject defender = null, target = null;
            double best = 0;
            foreach (var attacker in enemies)
            {
                if (attacker.AttackObject != home || attacker == defenseThreat || !attacker.CanAttack() ||
                    ZAiGeometry.DistanceSquared(attacker, gateX, gateY) <= 128L * 128) continue;
                bool engaged = false;
                foreach (var ally in allies)
                    if (ally.AttackObject == attacker || SalvageOrder(ally, attacker, WpMode.Attack))
                    {
                        engaged = true;
                        break;
                    }
                if (engaged) continue;

                double deadline = Math.Min(18, homeThreat.BombardmentDeadline);
                foreach (var unit in units)
                {
                    if (unit == fortReserve || unit == sortieCrew || IsFrontCover(unit) ||
                        orders.IsReserved(unit.Id) || unit.Stunned || unit.BehaviorDodging || !unit.CanOverwriteWP() ||
                        HasMissionOtherThanCombat(unit) || HoldingSalvageOrder(unit) || unit.AttackObject != null ||
                        !unit.CanAttackObject(attacker) || !SafeShot(unit, attacker) ||
                        ZAiGeometry.DistanceSquared(unit, attacker.CenterX, attacker.CenterY) > 400L * 400) continue;
                    double time = TimeToFire(unit, attacker, deadline);
                    if (time > deadline || !CanCommitAttack(unit, attacker)) continue;
                    double score = ZAiCombat.Firepower(attacker) / (1 + time);
                    if (score <= best) continue;
                    defender = unit;
                    target = attacker;
                    best = score;
                }
            }
            if (defender != null) Issue(defender, target, WpMode.Attack, reason: "Counterattack a fort bombardment");
        }

        double ExposedCorner(int gateX, int gateY, out int bestX, out int bestY)
        {
            bestX = bestY = 0;
            double worst = 0;
            for (int side = 0; side < 4; side++)
            {
                int x = home.LocX + ((side & 1) == 0 ? 0 : home.WidthPix);
                int y = home.LocY + ((side & 2) == 0 ? 0 : home.HeightPix);
                double risk = 0, coveredThreat = 0, cover = 0;
                cornerDefenders.Clear();
                foreach (var contact in contacts.Values)
                {
                    if (contact.Power <= 0 || contact.AttackRange <= 0 ||
                        (contact.X < home.CenterX) != (x < home.CenterX) ||
                        (contact.Y < home.CenterY) != (y < home.CenterY)) continue;
                    double age = world.Time - contact.SeenAt;
                    if (age >= tuning.Memory) continue;
                    double dx = contact.X - x, dy = contact.Y - y;
                    double distance = Math.Sqrt(dx * dx + dy * dy);
                    if (distance > contact.AttackRange && dx * contact.Vx + dy * contact.Vy > distance * 3)
                        continue;
                    double firingDistance = Math.Min(distance, contact.AttackRange);
                    int fireX = x + (int)(dx * firingDistance / Math.Max(1, distance));
                    int fireY = y + (int)(dy * firingDistance / Math.Max(1, distance));
                    // The entrance planner owns threats that can already be met at the gate.
                    if (Math.Abs(fireX - gateX) <= 48 && Math.Abs(fireY - gateY) <= 48) continue;
                    if (distance > contact.AttackRange && !contact.Mobile) continue;
                    double eta = (distance - firingDistance) / Math.Max(1, contact.Speed);
                    if (eta >= tuning.FortHorizon) continue;
                    bool covered = false;
                    foreach (var ally in allies)
                        if (CannonProvidesCoverage(ally, fireX, fireY))
                        {
                            covered = true;
                            if (cornerDefenders.Add(ally.Id)) cover += ZAiCombat.Power(ally);
                        }
                    double threat = contact.Power * (1 - .65 * eta / tuning.FortHorizon) *
                        (1 - age / tuning.Memory);
                    if (covered) coveredThreat += threat;
                    else risk += threat;
                }
                risk += Math.Max(0, coveredThreat - cover);
                if (risk <= worst) continue;
                worst = risk;
                bestX = x;
                bestY = y;
            }
            return worst;
        }

        bool TryCornerPost(ZObject unit, ZObject fort, int cornerX, int cornerY, out int x, out int y)
        {
            int dx = cornerX < fort.CenterX ? -1 : 1;
            int dy = cornerY < fort.CenterY ? -1 : 1;
            x = cornerX + dx * 48;
            y = cornerY + dy * 48;
            if (Reachable(unit, x, y)) return true;
            x = cornerX + dx * 64;
            y = cornerY - dy * 24;
            if (Reachable(unit, x, y)) return true;
            x = cornerX - dx * 24;
            y = cornerY + dy * 64;
            return Reachable(unit, x, y);
        }

        bool TryReservePoint(ZObject unit, int gateX, int gateY, out int x, out int y, bool otherSide = false)
        {
            double dx = gateX - home.CenterX, dy = gateY - home.CenterY;
            double length = Math.Max(1, Math.Sqrt(dx * dx + dy * dy));
            int side = (unit.CenterX - gateX) * -dy + (unit.CenterY - gateY) * dx < 0 ? -1 : 1;
            if (otherSide) side = -side;
            for (int i = 0; i < 2; i++)
            {
                int offset = (i == 0 ? side : -side) * 64;
                x = gateX + (int)((dx * 64 - dy * offset) / length);
                y = gateY + (int)((dy * 64 + dx * offset) / length);
                if (Reachable(unit, x, y)) return true;
            }
            x = y = 0;
            return false;
        }

        void PlanFortCannon(int gateX, int gateY)
        {
            for (int i = 0; i < home.StoredCannons.Count; i++)
            {
                string type = home.StoredCannons[i];
                if (type == fortCannonOrder)
                {
                    for (int index = home.Queue.Count - 1; index >= 0; index--)
                        if (home.Queue[index] == type) orders.Cancel(home, index);
                    if (home.CurUnit == type) orders.StopProductionKeepQueue(home);
                    fortCannonOrder = null;
                }
                if (world.DuelAllowsUnit(type) && FindFortCannonSpot(type, gateX, gateY, out int x, out int y, rankCoverage: true) &&
                    orders.PlaceCannon(home, x, y, i)) return;
            }

            if (fortCannonOrder != null && home.CurUnit != fortCannonOrder &&
                !home.Queue.Contains(fortCannonOrder) && !home.StoredCannons.Contains(fortCannonOrder))
                fortCannonOrder = null;
            bool opening = level == ZBotDifficulty.Zod && CanOpenWithFortCannon(gateX, gateY);
            bool improveEntrance = world.ReplaceFortTurrets && CountEntranceMissiles(home) < 2 &&
                world.ProductionUnits(home).Contains("missile_cannon") &&
                TryEntranceCannonSpot("missile_cannon", out _, out _);
            if (!opening && !improveEntrance && (exposureSince < 0 || world.Time - exposureSince < tuning.FortBuildDelay) || units.Count < 3 ||
                fortCannonOrder != null || home.StoredCannons.Count > 0 || world.UnitLimitReached(team) ||
                !improveEntrance && world.CannonsInZone(home) >= ZObject.MAX_STORED_CANNONS) return;
            bool perimeterGap = level == ZBotDifficulty.Zod && perimeterThreat != null &&
                ZAiGeometry.DistanceSquared(home, perimeterX, perimeterY) < 400L * 400 && !CannonCovers(perimeterX, perimeterY);
            if (level == ZBotDifficulty.Zod)
            {
                if (!improveEntrance && !perimeterGap && CannonCovers(gateX, gateY)) return;
            }
            else
                foreach (var ally in allies)
                    if (!improveEntrance && ally.Kind == ZKind.Cannon && ally.CanAttack() &&
                        ZAiGeometry.DistanceSquared(ally, gateX, gateY) <= (long)ally.AttackRadius * ally.AttackRadius) return;
            bool betterThanGatling = false;
            if (level == ZBotDifficulty.Zod)
                foreach (string type in world.ProductionUnits(home))
                    if (type != "gatling" && world.S.Unit(type) is ZUnitSettings alternative && alternative.Damage > 0)
                    { betterThanGatling = true; break; }
            string best = null;
            bool restart = false;
            double bestValue = 0;
            foreach (string type in world.ProductionUnits(home))
            {
                if (!ZBuildLists.IsCannon(type)) continue;
                if (improveEntrance && type != "missile_cannon") continue;
                if (type == "gatling" && betterThanGatling) continue;
                if (type == home.CurUnit || home.Queue.Contains(type)) return;
                var stats = world.S.Unit(type);
                if (stats == null || stats.Damage <= 0 ||
                    !FindFortCannonSpot(type, gateX, gateY, out int x, out int y, rankCoverage: true)) continue;
                double seconds = Math.Max(1, home.BuildTimeModified(stats.build_time));
                bool mustRestart = level == ZBotDifficulty.Zod && EmergencyAtHome &&
                    HomeCannonReadyAfter(seconds) > homeThreat.Deadline;
                if (mustRestart && (seconds + tuning.Strategy > homeThreat.Deadline || home.Queue.Count != 0)) continue;
                double value = stats.Damage * Math.Min(300, stats.attack_radius) /
                    (Math.Max(.2, stats.attack_speed) * (level == ZBotDifficulty.Zod ? seconds : Math.Sqrt(seconds)));
                if (level == ZBotDifficulty.Zod)
                {
                    var site = CannonPosition(x, y);
                    if (perimeterGap && CannonCanFire(stats, site, perimeterX, perimeterY)) value *= 1.65;
                    double nominal = cannonDirections.Length * (double)stats.attack_radius * stats.attack_radius;
                    double usable = Math.Min(1.3, CannonCoverage(stats, site) / nominal);
                    value *= .5 + .5 * usable;
                }
                if (value <= bestValue) continue;
                best = type;
                restart = mustRestart;
                bestValue = value;
            }
            if (best != null && (restart || opening ? orders.Production(home, best) : orders.QueueProduction(home, best)))
                fortCannonOrder = best;
        }

        bool CanOpenWithFortCannon(int gateX, int gateY)
        {
            if (world.Time > 12 || openingFortVehicle != null || home.BuiltCount != 0 ||
                home.Queue.Count != 0 || units.Count < 5 ||
                home.BuildLevel < 3 || EmergencyAtHome || CannonCovers(gateX, gateY)) return false;
            foreach (var flag in objectives)
            {
                if (flag.Type != "flag" || world.AreAllied(team, flag.Owner) ||
                    ZAiGeometry.DistanceSquared(flag, gateX, gateY) > 540L * 540 ||
                    ZAiGeometry.DistanceSquared(flag, gateX, gateY) < 160L * 160) continue;
                if (!world.Path.InSameRegion(gateX, gateY, flag.CenterX, flag.CenterY, true)) continue;
                return true;
            }
            return false;
        }

        double HomeCannonReadyAfter(double buildSeconds)
        {
            double time = home.ProductionTimeLeft + buildSeconds + tuning.Strategy;
            foreach (string queued in home.Queue)
                if (world.S.Unit(queued) is ZUnitSettings stats)
                    time += home.BuildTimeModified(stats.build_time);
            return time;
        }

        bool FindFortCannonSpot(string type, int gateX, int gateY, out int bestX, out int bestY, bool rankCoverage = false)
        {
            if (TryEntranceCannonSpot(type, out bestX, out bestY)) return true;
            bestX = bestY = 0;
            var stats = world.S.Unit(type);
            if (stats == null || stats.attack_radius <= 0 || world.ZoneOf(home) == null) return false;
            rankCoverage &= level == ZBotDifficulty.Zod;
            double best = double.PositiveInfinity;
            long bestCoverage = -1;
            int reach = level == ZBotDifficulty.Zod ? CannonMaxRange(stats) : stats.attack_radius;
            int centerX = gateX / 16, centerY = gateY / 16;
            double approachX = gateX - home.CenterX, approachY = gateY - home.CenterY;
            double approachLength = Math.Sqrt(approachX * approachX + approachY * approachY);
            for (int y = centerY - 8; y <= centerY + 8; y++)
            for (int x = centerX - 8; x <= centerX + 8; x++)
            {
                int px = x * 16 + 16, py = y * 16 + 16;
                int dx = px - gateX, dy = py - gateY;
                int distanceSquared = dx * dx + dy * dy;
                bool onApproach = dx * approachX + dy * approachY >= 0 &&
                    Math.Abs(dx * approachY - dy * approachX) < 32 * approachLength;
                if (onApproach || distanceSquared < 48 * 48 || distanceSquared > (long)reach * reach) continue;
                double score = distanceSquared;
                bool coversPerimeter = false;
                var position = default(CannonFiringPosition);
                if (level == ZBotDifficulty.Zod)
                {
                    position = CannonPosition(x, y);
                    if (!CannonCanFire(stats, position, gateX, gateY)) continue;
                    if (position.OnFort) score *= .72;
                    if (perimeterThreat != null)
                    {
                        coversPerimeter = CannonCanFire(stats, position, perimeterX, perimeterY);
                        if (!coversPerimeter) score += (long)stats.attack_radius * stats.attack_radius;
                    }
                }
                if (!rankCoverage && score >= best || !world.CannonPlacable(home, x, y, allowReplacement: false)) continue;
                long coverage = rankCoverage ? CannonCoverage(stats, position) : 0;
                if (rankCoverage && coversPerimeter) coverage += 2L * stats.attack_radius * stats.attack_radius;
                if (coverage < bestCoverage || coverage == bestCoverage && score >= best) continue;
                bestCoverage = coverage;
                best = score;
                bestX = x;
                bestY = y;
            }
            return best < double.PositiveInfinity;
        }

        bool TryEntranceCannonSpot(string type, out int bestX, out int bestY)
        {
            bestX = bestY = 0;
            int strength = Array.IndexOf(ZBuildLists.Cannons, type);
            int weakest = strength;
            int y = home.LocY + (home.Type == "fort_front" ? 48 : 0);
            for (int offset = 16; offset <= 112; offset += 96)
            {
                int x = home.LocX + offset;
                int existing = -1;
                foreach (var cannon in allies)
                    if (cannon.IsTowerGun && Alive(cannon) && cannon.LocX == x && cannon.LocY == y)
                    {
                        existing = Array.IndexOf(ZBuildLists.Cannons, cannon.Type);
                        break;
                    }
                if (existing >= weakest || !world.CannonPlacable(home, x / 16, y / 16)) continue;
                weakest = existing;
                (bestX, bestY) = (x / 16, y / 16);
            }
            return weakest < strength;
        }

        static readonly (int X, int Y)[] cannonDirections = {
            (100, 0), (87, 50), (50, 87), (0, 100), (-50, 87), (-87, 50),
            (-100, 0), (-87, -50), (-50, -87), (0, -100), (50, -87), (87, -50)
        };

        readonly struct CannonFiringPosition
        {
            internal readonly int X, Y, Height, SightExemption;
            internal readonly bool OnFort;

            internal CannonFiringPosition(int x, int y, int height, int exemption, bool onFort)
            {
                X = x; Y = y; Height = height; SightExemption = exemption; OnFort = onFort;
            }
        }

        static int CannonMaxRange(ZUnitSettings stats) => ZWorld.HighGroundDeviation ?
            ZWorld.HighGroundRange(stats.attack_radius) : stats.attack_radius;

        CannonFiringPosition CannonPosition(int tileX, int tileY)
        {
            int x = tileX * 16 + 16, y = tileY * 16 + 16;
            bool onFort = home != null && x >= home.LocX && x < home.LocX + home.WidthPix &&
                y >= home.LocY && y < home.LocY + home.HeightPix && world.AreaIsFortTurret(tileX, tileY);
            int platform = world.PlatformSeatIdAt(tileX + 1, tileY + 1);
            int height = onFort ? ZWorld.HighLevelTop : world.PlatformDeckLevel(tileX + 1, tileY + 1);
            return new CannonFiringPosition(x, y, height, platform != 0 ? platform : onFort ? home.Id : 0, onFort);
        }

        bool CannonCanFire(ZUnitSettings stats, CannonFiringPosition site, int targetX, int targetY) =>
            HasCannonFiringLine(stats.attack_radius, ZWorld.LosDeviation && !ZObject.CannonUsesArcingFire(stats.name),
                site, targetX, targetY);

        bool HasCannonFiringLine(int attackRadius, bool needsLineOfSight, CannonFiringPosition site, int targetX, int targetY)
        {
            int tileX = targetX >> 4, tileY = targetY >> 4;
            if (!world.Path.TileOnMap(tileX, tileY)) return false;
            int range = ZWorld.HighGroundDeviation && site.Height > world.PlatformDeckLevel(tileX, tileY)
                ? ZWorld.HighGroundRange(attackRadius) : attackRadius;
            long dx = (long)site.X - targetX, dy = (long)site.Y - targetY;
            return dx * dx + dy * dy <= (long)range * range &&
                !world.EngageBarrierBetween(site.X, site.Y, targetX, targetY) &&
                (!needsLineOfSight ||
                    world.Sight.ClearUncached(site.X, site.Y, site.SightExemption, targetX, targetY,
                        world.PlatformSeatIdAt(tileX, tileY)));
        }

        long CannonCoverage(ZUnitSettings stats, CannonFiringPosition site)
        {
            int radius = site.Height > ZWorld.HighLevelGround ? CannonMaxRange(stats) : stats.attack_radius;
            int inner = radius * 55 / 100, outer = radius * 93 / 100;
            long area = 0;
            foreach (var direction in cannonDirections)
            {
                if (CoversAt(direction, inner)) area += (long)inner * inner;
                if (CoversAt(direction, outer)) area += (long)outer * outer;
            }
            return area;

            bool CoversAt((int X, int Y) direction, int distance)
            {
                int x = site.X + direction.X * distance / 100, y = site.Y + direction.Y * distance / 100;
                return (world.Path.TilePassable(x >> 4, y >> 4, true) || world.Path.TilePassable(x >> 4, y >> 4, false)) &&
                    CannonCanFire(stats, site, x, y);
            }
        }
    }
}

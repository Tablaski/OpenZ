using System;
using System.Collections.Generic;

namespace OpenZ.Sim
{
    internal sealed partial class ZAi2026
    {
        ZObject repairCaptureSite, exitWatcher, watchedExit;
        double exitWatchUntil, nextExitWatch;

        ZObject bridgeCutUnit, bridgeCutTarget;
        double nextBridgeCutReview;
        readonly Dictionary<(int Factory, int Fort), List<(int x, int y)>> supplyRoutes = new();

        void ReviewFailingCrossings()
        {
            foreach (var bridge in objectives)
            {
                if (!bridge.IsBridge || bridge.Destroyed || bridge.Health >= bridge.MaxHealth) continue;
                double rate = 0;
                foreach (var foe in enemies)
                    if (foe.AttackObject == bridge && !foe.Stunned && foe.DamageIsMissile &&
                        foe.WithinAttackRadius(bridge) && foe.AttackSpeed > 0)
                        rate += foe.Damage / foe.AttackSpeed;
                if (rate <= 0) continue;
                double collapse = bridge.Health / rate;
                bool vertical = bridge.Type == "bridge_vert";
                foreach (var unit in units)
                {
                    if (unit.Kind != ZKind.Vehicle || !unit.IntersectsObject(bridge) || !unit.CanMove ||
                        !CanPlanUnit(unit) || unit.AiTravelSpeed <= 0) continue;
                    int size = vertical ? unit.HeightPix : unit.WidthPix;
                    int low = vertical ? bridge.LocY : bridge.LocX;
                    int high = low + (vertical ? bridge.HeightPix : bridge.WidthPix);
                    int pos = vertical ? unit.LocY : unit.LocX;
                    int back = pos + size - low, ahead = high - pos;
                    int goal = unit.Waypoints.Count == 0 ? pos :
                        vertical ? unit.Waypoints[0].y : unit.Waypoints[0].x;
                    if ((goal >= high ? ahead : goal <= low ? back : Math.Max(back, ahead)) <
                        collapse * unit.AiTravelSpeed) continue;
                    int end = back <= ahead ? low - size : high + size;
                    int x = vertical ? bridge.CenterX : end, y = vertical ? end : bridge.CenterY;
                    if (!IsolationPointOnMap(x, y) || ObjectiveExposureRoute(unit, x, y) == null) continue;
                    if (unit.PathMode == WpMode.Move && unit.Waypoints[0].x == x && unit.Waypoints[0].y == y)
                        orders.Reserve(unit.Id);
                    else orders.SendWithdrawal(unit, ZWaypoint.Move(x, y), true, "Clear the failing bridge", escapeConfirmed: true);
                }
            }
        }

        void PlanStrategicBridgeCut()
        {
            if (level < ZBotDifficulty.Skilled) return;
            // Share geometry only within this review. Fog, factories and crossings may change by the next one.
            supplyRoutes.Clear();
            if (bridgeCutUnit != null)
            {
                bool active = Alive(bridgeCutUnit) && bridgeCutUnit.Owner == team &&
                    bridgeCutUnit.PathMode == WpMode.Attack && bridgeCutUnit.Waypoints[0].refId == bridgeCutTarget.Id;
                bool validCrossing = true;
                if (active && world.Time >= nextBridgeCutReview)
                {
                    nextBridgeCutReview = world.Time + BridgeCutReviewInterval;
                    validCrossing = IsVehicleSupplyCrossing(bridgeCutTarget, out _);
                }
                if (active && !EmergencyAtHome && CanPlanUnit(bridgeCutUnit) &&
                    validCrossing && CanCutBridge(bridgeCutUnit, bridgeCutTarget, out _))
                {
                    orders.Reserve(bridgeCutUnit.Id);
                    return;
                }
                if (active && (!CanPlanUnit(bridgeCutUnit) || !orders.Stop(bridgeCutUnit, bridgeCutTarget))) return;
                var released = bridgeCutTarget.Destroyed && Alive(bridgeCutUnit) && bridgeCutUnit.Owner == team ? bridgeCutUnit : null;
                bridgeCutUnit = bridgeCutTarget = null;
                if (released != null && TryDecisiveVehicleInterception(enemies, released)) return;
            }
            if (EmergencyAtHome || world.Time < nextBridgeCutReview) return;
            nextBridgeCutReview = world.Time + BridgeCutReviewInterval;
            ZObject bestUnit = null, bestBridge = null;
            double bestFinish = double.PositiveInfinity;
            foreach (var bridge in objectives)
            {
                if (!bridge.IsBridge || bridge.Destroyed || !sight.CanSee(bridge.CenterX, bridge.CenterY, false)) continue;
                // In large matches a factory can have routes to several forts. Only trace them
                // once a potential attacker exists. Keep the standing guard eligible until
                // we know whether this crossing leads home.
                bool checkedSupply = !LargeMatch, homeApproach = false;
                if (checkedSupply && !IsVehicleSupplyCrossing(bridge, out homeApproach)) continue;
                foreach (var unit in units)
                {
                    bool guard = standingFortReserve && unit == fortReserve;
                    if (!CanPlanUnit(unit) || unit.AttackObject != null && unit.AttackObject != bridge ||
                        unit == fortReserve && !guard || !guard && unit.Waypoints.Count != 0 ||
                        HoldingSalvageOrder(unit)) continue;
                    if (!checkedSupply)
                    {
                        if (!unit.HasExplosives() || !unit.CanAttackObject(bridge)) continue;
                        if (!IsVehicleSupplyCrossing(bridge, out homeApproach)) break;
                        checkedSupply = true;
                    }
                    if (guard && !homeApproach || ProtectOpeningEquipment(unit) || WithdrawalInProgress(unit) ||
                        !CanCutBridge(unit, bridge, out double finish) || finish >= bestFinish) continue;
                    bestUnit = unit;
                    bestBridge = bridge;
                    bestFinish = finish;
                }
            }
            if (bestBridge == null) return;
            bool releaseGuard = standingFortReserve && bestUnit == fortReserve;
            if (releaseGuard) orders.ReleaseDefense(bestUnit, home);
            var attack = new ZWaypoint { mode = WpMode.Attack, refId = bestBridge.Id,
                x = bestBridge.CenterX, y = bestBridge.CenterY, attackTo = true };
            if (!orders.Send(bestUnit, attack, urgent: true, reason: "Cut a bridge used by hostile vehicle production")) return;
            if (releaseGuard)
            {
                fortReserve = null;
                standingFortReserve = false;
            }
            bridgeCutUnit = bestUnit;
            bridgeCutTarget = bestBridge;
        }

        double BridgeCutReviewInterval => level == ZBotDifficulty.Zod ? 2 : 4;

        bool IsVehicleSupplyCrossing(ZObject bridge, out bool homeApproach)
        {
            homeApproach = false;
            bool enemyApproach = false;
            if (world.S.Unit("light") is not ZUnitSettings light) return false;
            foreach (var flag in world.Flags)
            {
                bool dedicatedToEnemy = rushTerritories.TryGetValue(flag.Id, out var territory) &&
                    territory == RushTerritory.Hostile;
                if (world.AreAllied(team, flag.Owner) || flag.Owner == Team.Neutral && !dedicatedToEnemy) continue;
                foreach (var factory in flag.LinkedObjects)
                {
                    if (factory.Type != "vehicle_factory" || factory.Destroyed ||
                        !sight.CanSee(factory.CenterX, factory.CenterY, false) ||
                        !factory.GetCreationMovePoint(out int fromX, out int fromY)) continue;
                    if (EntranceTurretCount(home) < 2 && ConnectsToFort(factory, home, fromX, fromY))
                    {
                        homeApproach = true;
                        return true;
                    }
                    foreach (var enemyFort in enemies)
                        if (enemyFort.IsFort && (flag.Owner == Team.Neutral || world.AreAllied(flag.Owner, enemyFort.Owner)) &&
                            ConnectsToFort(factory, enemyFort, fromX, fromY)) enemyApproach = true;
                }
            }
            return enemyApproach;

            bool ConnectsToFort(ZObject factory, ZObject fort, int x, int y)
            {
                var key = (factory.Id, fort.Id);
                if (!supplyRoutes.TryGetValue(key, out var route))
                {
                    if (!fort.GetCreationMovePoint(out int toX, out int toY)) return false;
                    var unit = ProducedRouteUnit(factory.Owner, light, x, y);
                    supplyRoutes[key] = route = PreviewRouteFrom(unit, x, y, toX, toY);
                }
                if (route == null) return false;
                if (CrossesBridgeDeck(bridge, x, y, x, y)) return true;
                foreach (var point in route)
                {
                    if (CrossesBridgeDeck(bridge, x, y, point.x, point.y)) return true;
                    (x, y) = point;
                }
                return false;
            }
        }

        static bool CrossesBridgeDeck(ZObject bridge, int fromX, int fromY, int toX, int toY) =>
            RushIntersection(fromX, fromY, toX, toY, bridge.LocX + 8, bridge.LocY + 8,
                bridge.LocX + bridge.WidthPix - 8, bridge.LocY + bridge.HeightPix - 8) <= 1;

        bool BridgeHasFriendlyTraffic(ZObject bridge)
        {
            foreach (var ally in allies)
            {
                if (!ally.IsMobile) continue;
                if (ally.IntersectsObject(bridge) || world.Pathing?.BridgeQueuedAt(ally) == bridge) return true;
                if (!ally.IsMoving || ally.PathPending) continue;
                var (x, y) = ally.CurrentTarget;
                if (CrossesBridgeDeck(bridge, ally.CenterX, ally.CenterY, x, y)) return true;
                if (ally.PathPoints == null) continue;
                foreach (var point in ally.PathPoints)
                {
                    if (CrossesBridgeDeck(bridge, x, y, point.x, point.y)) return true;
                    (x, y) = point;
                }
            }
            return false;
        }

        bool CanCutBridge(ZObject unit, ZObject bridge, out double finish)
        {
            finish = double.PositiveInfinity;
            if (bridge.Destroyed || !unit.CanAttackObject(bridge) || !unit.HasExplosives() || !SafeShot(unit, bridge) ||
                !sight.CanSee(bridge.CenterX, bridge.CenterY, false)) return false;
            if (BridgeHasFriendlyTraffic(bridge)) return false;
            double first = TimeToFire(unit, bridge, Math.Min(18, fortResponseDeadline));
            if (!double.IsFinite(first)) return false;
            double damage = unit.Damage * (unit.DamageIsMissile ? 1 : unit.DamageChance);
            if (damage <= 0) return false;
            finish = NeedsGrenadesForDemolition(unit, bridge) ? GrenadeDemolitionTime(unit, bridge, first) :
                first + (Math.Ceiling(bridge.Health / damage) - 1) * Math.Max(.2, unit.AttackSpeed) +
                (unit.DamageIsMissile ? unit.RangeTo(bridge) / Math.Max(1, unit.MissileSpeed) : 0);
            if (finish >= fortResponseDeadline || finish > 75) return false;
            var (x, y) = unit.WithinAttackRadius(bridge) ? (unit.CenterX, unit.CenterY) : FiringApproach(unit, bridge);
            if (RouteDamage(unit, x, y, first) > 0) return false;
            foreach (var enemy in enemies)
                if (enemy.IsUnit && enemy.CanAttackObject(unit) && !enemy.Stunned &&
                    TimeToThreatenPosition(enemy, unit, x, y, Math.Min(finish, tuning.FortHorizon), requireApproach: true) <
                    Math.Min(finish, tuning.FortHorizon)) return false;
            return true;
        }

        void PlanRepairCapture()
        {
            repairCaptureSite = null;
            if (homeThreatened || !ZWorld.RepairInPlaceDeviation) return;
            ZObject winner = null, flag = null, station = null, prize = null;
            double best = 0;
            foreach (var site in objectives)
            {
                if (site.Type != "repair" || !HostileSite(site) || !site.RepairingUnit ||
                    !AllowsTactic(Tactic.InterdictInfrastructure, site.Id) ||
                    site.ZoneIndex < 0 || site.ZoneIndex >= world.Zones.Count) continue;
                var target = world.Zones[site.ZoneIndex].Flag;
                var vehicle = ObservedRepairOccupant(site);
                if (vehicle == null || target == null || !world.CanCaptureFlag(team, target)) continue;
                double deadline = site.RepairTime - world.Time;
                foreach (var unit in units)
                {
                    if (!CanAssignFront(unit, target) || !CanApproachFlag(unit, target) ||
                        ZAiGeometry.DistanceSquared(unit, target.CenterX, target.CenterY) > 250L * 250) continue;
                    double eta = SalvageTravel(unit, target.CenterX, target.CenterY, boarding: true);
                    if (eta + (level == ZBotDifficulty.Zod ? .35 : .8) >= deadline) continue;
                    double value = (FlagImportance(target) + ZAiCombat.Power(vehicle)) / (1 + eta);
                    if (value <= best) continue;
                    best = value;
                    winner = unit;
                    flag = target;
                    station = site;
                    prize = vehicle;
                }
            }
            if (winner == null) return;
            if (GoingToFlag(winner, flag) || Issue(winner, flag, WpMode.Move, urgent: true, reason: "Capture occupied repair station"))
            {
                orders.Reserve(winner.Id);
                repairCaptureSite = station;
                foreach (var unit in units)
                    if (!orders.IsReserved(unit.Id) && unit.CanOverwriteWP() && unit.Waypoints.Count > 0 &&
                        unit.Waypoints[0].mode == WpMode.Attack && unit.Waypoints[0].refId == prize.Id &&
                        orders.Stop(unit, prize)) orders.Reserve(unit.Id);
            }
        }

        bool HostileSite(ZObject site) => site.Owner != Team.Neutral && !world.AreAllied(team, site.Owner) &&
            sight.CanSee(site.CenterX, site.CenterY);

        ZObject ObservedRepairOccupant(ZObject site)
        {
            foreach (var enemy in enemies)
                if (enemy.Kind == ZKind.Vehicle && enemy.OnRepairPad(site.Id)) return enemy;
            return null;
        }

        bool TryInterdictInfrastructure(ZObject unit)
        {
            if (EmergencyAtHome || unit.AttackObject != null && unit.AttackObject.IsUnit ||
                IsFrontCover(unit) || unit.Stunned || unit.BehaviorDodging) return false;
            if (unit.Waypoints.Count > 0 && unit.Waypoints[0].mode == WpMode.Move &&
                unit.Waypoints[0].refId >= 0) return false;

            ZObject target = null;
            double best = 0;
            int aimX = 0, aimY = 0;
            bool fireAtExit = false, destroyDangerousFactory = false;
            ZObject watch = null;
            int watchX = 0, watchY = 0;
            double watchTime = 0;
            foreach (var site in objectives)
            {
                bool repair = site.Type == "repair";
                if ((!repair && (!site.IsProducer || site.IsFort)) || site == repairCaptureSite ||
                    ZAiGeometry.DistanceSquared(unit, site.CenterX, site.CenterY) > 480L * 480 ||
                    !HostileSite(site) || !AllowsTactic(Tactic.InterdictInfrastructure, unit.Id, site.Id)) continue;
                double seconds;
                int x, y;
                if (repair)
                {
                    if (!site.RepairingUnit || !site.GetRepairEntrance(out x, out y)) continue;
                    seconds = Math.Max(0, site.RepairTime - world.Time);
                    var occupant = ObservedRepairOccupant(site);
                    if (occupant != null && unit.CanAttackObject(occupant) && unit.WithinAttackRadius(occupant) &&
                        SafeShot(unit, occupant) && unit.AiWeaponWait < seconds + 1)
                    {
                        double value = 2.2 + Math.Min(1, unit.Damage / (double)Math.Max(1, occupant.Health));
                        if (value > best)
                        {
                            best = value;
                            target = occupant;
                            fireAtExit = destroyDangerousFactory = false;
                        }
                    }
                }
                else
                {
                    if (!site.Building || !site.GetCreationMovePoint(out x, out y) || world.UnitLimitReached(site.Owner)) continue;
                    seconds = site.ProductionTimeLeft;
                    if (TryFactoryShot(unit, site, out double delay))
                    {
                        if (level == ZBotDifficulty.Zod && CaptureBeforeOutput(unit, site, seconds)) continue;
                        bool demolition = level == ZBotDifficulty.Zod;
                        bool highImpact = demolition && DangerousBuild(site) && DangerousFor(unit) == null;
                        double value = demolition ? (highImpact ? 2.4 : 0) : Math.Min(2.4, delay / 2.5);
                        if (site.Health <= unit.Damage) value += 1;
                        if (value > best && value >= 1 && (!demolition || CanBombardSafely(unit, site)))
                        {
                            best = value;
                            target = site;
                            fireAtExit = false;
                            destroyDangerousFactory = highImpact;
                        }
                    }
                    if (site.GetCreationPoint(out int startX, out int startY))
                    {
                        x = (2 * x + startX) / 3;
                        y = (2 * y + startY) / 3;
                    }
                }
                if (level >= ZBotDifficulty.Skilled && exitWatchUntil <= world.Time && world.Time >= nextExitWatch &&
                    unit.Waypoints.Count == 0 && seconds > 2 && seconds < 9 && DangerousFor(unit) == null &&
                    unit.SupportsExitShot && unit.AttackRadius >= 95)
                {
                    double distance = Math.Max(1, Math.Sqrt(ZAiGeometry.DistanceSquared(unit, x, y)));
                    double stand = unit.AttackRadius * .72;
                    int px = distance <= stand ? unit.CenterX : x + (int)((unit.CenterX - x) * stand / distance);
                    int py = distance <= stand ? unit.CenterY : y + (int)((unit.CenterY - y) * stand / distance);
                    double eta = SalvageTravel(unit, px, py);
                    if (eta + .9 < seconds && !world.EngageBarrierBetween(px, py, x, y) &&
                        (!unit.LosActive || world.Sight.Clear(px, py, world.Sight.ExemptOf(unit), x, y, 0)) &&
                        (watch == null || seconds < watchTime))
                    {
                        watch = site;
                        watchX = px;
                        watchY = py;
                        watchTime = seconds;
                    }
                }
                if (level < ZBotDifficulty.Skilled || world.EngageBarrierBetween(unit.CenterX, unit.CenterY, x, y) ||
                    !sight.CanSee(x, y) || !unit.CanFireAtExit(x, y) ||
                    !SafeShot(unit, x, y, world.ShellScatter(unit.Type))) continue;
                double flight = Math.Sqrt(ZAiGeometry.DistanceSquared(unit, x, y)) / Math.Max(1, unit.MissileSpeed);
                double traffic = seconds + (repair ? 1.2 : .95);
                double error = Math.Abs(flight - traffic);
                if (error > .85) continue;
                double shotValue = (repair || site.Type == "vehicle_factory" ? 2.6 : 1.8) - error;
                if (shotValue <= best) continue;
                best = shotValue;
                target = null;
                aimX = x;
                aimY = y;
                fireAtExit = true;
            }
            if (fireAtExit) return orders.FireAtExit(unit, aimX, aimY);
            if (target == null)
            {
                if (watch == null || (ZAiGeometry.DistanceSquared(unit, watchX, watchY) > 24L * 24 &&
                    !IssueMove(unit, watchX, watchY, "Cover imminent enemy exit"))) return false;
                exitWatcher = unit;
                watchedExit = watch;
                exitWatchUntil = world.Time + watchTime + 1.5;
                nextExitWatch = exitWatchUntil + 2;
                return true;
            }
            if (unit.Waypoints.Count > 0 && unit.Waypoints[0].mode == WpMode.Attack && unit.Waypoints[0].refId == target.Id)
                return true;
            return Issue(unit, target, WpMode.Attack, reason: destroyDangerousFactory ?
                "Destroy a dangerous enemy factory" : "Interdict production or repair");
        }

        bool DangerousBuild(ZObject site)
        {
            if (site.CurUnit == null || world.S.Unit(site.CurUnit) is not ZUnitSettings stats ||
                stats.move_speed <= 0 || stats.attack_radius < 128 || stats.attack_missile_speed <= 0)
                return false;
            return Value(stats) >= Value(world.S.Unit("heavy")) * .8;
        }

        bool CaptureBeforeOutput(ZObject unit, ZObject site, double deadline)
        {
            var flag = world.ZoneOf(site)?.Flag;
            if (flag == null || !world.CanCaptureFlag(team, flag) ||
                assigned.TryGetValue(flag.Id, out int sent) && sent > 0 && !GoingToFlag(unit, flag)) return false;
            double arrival = SalvageTravel(unit, flag.CenterX, flag.CenterY, boarding: true, before: deadline - .5);
            return arrival + .5 < deadline && ForecastAllowsAdvance(unit, flag, arrival) && CanApproachFlag(unit, flag);
        }

        bool TryFactoryShot(ZObject unit, ZObject site, out double delay)
        {
            delay = 0;
            double seconds = site.ProductionTimeLeft;
            if (!site.Building || seconds <= 0 || seconds > 18 || !unit.CanAttackObject(site) ||
                !unit.WithinAttackRadius(site) || !SafeShot(unit, site)) return false;
            double hitAt = unit.AiWeaponWait + (unit.DamageIsMissile
                ? ZAiGeometry.Distance(unit, site) / Math.Max(1, unit.MissileSpeed) : 0);
            if (hitAt >= seconds) return false;
            double duration = seconds / Math.Max(.07, 1 - site.ProductionProgress);
            delay = 1.25 * duration * Math.Min(unit.Damage, site.Health) /
                Math.Max(1, site.MaxHealth + 1.25 * (site.MaxHealth - site.Health));
            return true;
        }

        bool HoldingExit(ZObject unit) => unit == exitWatcher && world.Time < exitWatchUntil &&
            !homeThreatened && Alive(watchedExit) && HostileSite(watchedExit) && watchedExit != repairCaptureSite &&
            (watchedExit.Type == "repair" ? watchedExit.RepairingUnit :
                watchedExit.Building && !world.UnitLimitReached(watchedExit.Owner));
    }

    public sealed partial class ZObject
    {
        internal bool SupportsExitShot => CanAttack() && DamageIsMissile && MissileSpeed > 0 && DamageRadius > 0 &&
            Kind == ZKind.Vehicle && (Type == "light" || Type == "medium" || Type == ZMTank.Type ||
                Type == "missile_launcher" && !UsesClassicMissileLauncher);

        internal bool CanFireAtExit(int x, int y) =>
            SupportsExitShot && !Stunned && !BehaviorDodging && !BehaviorHoldFire() && !RepairWeaponsLocked &&
            World.Time >= nextDamageTime &&
            Within(CenterX, CenterY, x, y, AttackRadius) &&
            (!LosActive || World.Sight.Clear(CenterX, CenterY, World.Sight.ExemptOf(this), x, y, 0));

        internal bool TryFireAtExit(int x, int y)
        {
            if (!CanFireAtExit(x, y)) return false;
            int scatter = World.ShellScatter(Type);
            x += BehaviorScatter(AimScatter(World.Rng.Next(scatter * 2) - scatter));
            y += BehaviorScatter(AimScatter(World.Rng.Next(scatter * 2) - scatter));
            return FireAtPoint(x, y, playerGiven: false);
        }
    }
}

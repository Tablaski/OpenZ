using System;
using System.Collections.Generic;

namespace OpenZ.Sim
{
    internal sealed partial class ZAi2026
    {
        readonly Dictionary<ZObject, (ZWaypoint Order, ZObject Target, double Until)> rangeMoves = new();
        readonly List<ZObject> finishedRangeMoves = new();

        bool RangeTacticsEnabled => level == ZBotDifficulty.Zod && AfterOpening && !EmergencyAtHome &&
            world.UseAi2026TacticalGroups && world.UseAi2026ObservedApproaches;

        bool AvailableForSpacing(ZObject unit) => HitAndRunEligible(unit) && !WithdrawalInProgress(unit) &&
            !IsFortGuard(unit) && !HasCommittedFormation(unit) && !ClosingOnProductionFlag(unit) &&
            !HoldingSalvageOrder(unit) && unit.Waypoints.Count <= 1;

        bool OtherFireCovers(ZObject unit, ZObject target)
        {
            foreach (var other in enemies)
            {
                if (other == target || other.Leader == target || !Alive(other) || !other.CanAttackObject(unit)) continue;
                double reach = other.RangeTo(unit) + other.AiTravelSpeed * target.ReloadSeconds;
                if (ZAiGeometry.DistanceSquared(other, unit.CenterX, unit.CenterY) <= reach * reach ||
                    ZAiGeometry.DistanceSquared(other, target.CenterX, target.CenterY) <= reach * reach) return true;
            }
            return false;
        }

        // React to the actual volley. Keep the existing duel policy for faster and heavier guns.
        bool ReverseAfterMediumVolley(ZObject unit, ZObject target)
        {
            if (unit.Type != ZMTank.Type || target.Type != unit.Type || !RangeTacticsEnabled ||
                !Alive(target) || !enemies.Contains(target) || !sight.CanSee(target.CenterX, target.CenterY) ||
                !AvailableForSpacing(unit) || unit.Waypoints.Count != 1 || unit.Waypoints[0].refId != target.Id ||
                !target.CanAttackObject(unit) || unit.RangeTo(target) != target.RangeTo(unit) ||
                OtherFireCovers(unit, target)) return false;
            double leg = unit.AiTravelSpeed * (unit.ReloadSeconds + tuning.Tactics);
            double distance = Math.Max(1, ZAiGeometry.Distance(unit, target));
            int x = (int)(unit.CenterX + (unit.CenterX - target.CenterX) / distance * leg);
            int y = (int)(unit.CenterY + (unit.CenterY - target.CenterY) / distance * leg);
            using var rocks = world.Path.UseKnownRocks(world.FogRockTiles(team));
            if (!Reachable(unit, x, y) || world.EngageBarrierBetween(unit.CenterX, unit.CenterY, x, y) ||
                !SendHitAndRunMove(unit, target, ZWaypoint.Move(x, y), "Reverse after the Medium volley")) return false;
            hitAndRunAssignments.Remove(unit.Id);
            rangeMoves[unit] = (unit.Waypoints[0], target, world.Time + unit.ReloadSeconds);
            return true;
        }

        // A visible target can fire while passing. Never inspect hidden attack orders.
        bool InfantryPursuit(ZObject tank, ZObject robot) =>
            robot.AttackObject == tank || !sight.HasLimitedInformation && robot.Waypoints.Count != 0 &&
            robot.Waypoints[0].mode == WpMode.Attack && robot.Waypoints[0].refId == tank.Id;

        bool ConfirmedInfantryPursuit(ZObject tank, ZObject robot)
        {
            if (tank.MoveSpeed < robot.MoveSpeed) return InfantryPursuit(tank, robot);
            if (sight.HasLimitedInformation)
                return robot.AttackObject == tank && (tank.CenterX - robot.CenterX) * robot.Dx +
                    (tank.CenterY - robot.CenterY) * robot.Dy > 0;
            return robot.Waypoints.Count != 0 && robot.Waypoints[0].mode == WpMode.Attack &&
                robot.Waypoints[0].refId == tank.Id;
        }

        void MeetClosingInfantry(ZObject tank)
        {
            if (!IsTankThreat(tank) || !CanPlanUnit(tank) || !AvailableForSpacing(tank) ||
                tank.AiWeaponWait > tuning.Tactics || tank.Waypoints.Count == 1 &&
                tank.Waypoints[0].refId >= 0 && world.Get(tank.Waypoints[0].refId) is not { IsRobot: true }) return;
            ZObject pick = null;
            double best = double.MaxValue;
            foreach (var robot in enemies)
            {
                if (!robot.IsRobot || robot.DamageIsMissile || !Alive(robot) || !robot.CanAttackObject(tank) ||
                    !tank.CanAttackObject(robot) || !sight.CanSee(robot.CenterX, robot.CenterY) ||
                    tank.RangeTo(robot) < robot.RangeTo(tank)) continue;
                double distance = ZAiGeometry.Distance(tank, robot);
                if (distance >= best || distance > tank.RangeTo(robot) + tank.AiTravelSpeed * tank.ReloadSeconds ||
                    !ConfirmedInfantryPursuit(tank, robot) ||
                    !SafeShot(tank, robot)) continue;
                pick = robot;
                best = distance;
            }
            // A passing squad can fire without pursuing. Keep a target already in range
            // when the next candidate would only save a turn, not an approach.
            bool passing = pick == null;
            if (passing && ReturningFromHunt(tank)) return;
            if (passing)
                foreach (var robot in enemies)
                {
                    if (!robot.IsRobot || !Alive(robot) || robot.DamageIsMissile || !robot.IsMoving ||
                        !sight.CanSee(robot.CenterX, robot.CenterY) || !tank.CanAttackObject(robot) ||
                        !robot.CanAttackObject(tank) || tank.RangeTo(robot) < robot.RangeTo(tank)) continue;
                    double distance = ZAiGeometry.Distance(tank, robot);
                    if (distance > tank.RangeTo(robot) + 84 || !SafeShot(tank, robot) || InfantryCovered(tank, robot) ||
                        world.EngageBarrierBetween(tank.CenterX, tank.CenterY, robot.CenterX, robot.CenterY)) continue;
                    distance = Math.Max(0, distance - tank.RangeTo(robot));
                    if (pick != null)
                    {
                        bool lethal = robot.Health <= tank.Damage;
                        bool currentLethal = pick.Health <= tank.Damage;
                        if (currentLethal != lethal ? currentLethal : best <= distance) continue;
                    }
                    pick = robot;
                    best = distance;
                }
            if (pick == null || InfantryCovered(tank, pick) ||
                !CanAttackObjective(tank, pick, pick.CenterX, pick.CenterY, true)) return;
            // Keep the next shot for a tank already closing on us if a diversion costs that shot.
            if (passing && ProactiveCombat)
                foreach (var (foe, victim) in closingArmor)
                {
                    if (victim != tank || !foe.CanAttackObject(tank)) continue;
                    double ready = Math.Min(4, TimeToFire(tank, pick, 4) + tank.ReloadSeconds);
                    if (TimeToFire(foe, tank, ready) <= ready) return;
                }
            var attack = new ZWaypoint { mode = WpMode.Attack, refId = pick.Id, x = pick.CenterX, y = pick.CenterY, attackTo = true };
            if (!orders.Send(tank, attack, urgent: true, reason: passing ? "Intercept passing infantry" : "Intercept approaching infantry", objective: pick)) return;
            if (passing) rangeMoves[tank] = (tank.Waypoints[0], pick, world.Time + 4);
            hitAndRunAssignments.Remove(tank.Id);
            tank.SetNativeHitAndRunTarget(null);
            orders.Reserve(tank.Id);
        }

        // Ordinary gunfire alone should never veto an attack.
        bool InfantryCovered(ZObject tank, ZObject target, bool withdrawingFromToughs = false)
        {
            foreach (var other in enemies)
            {
                if (other.IsRobot && (!other.DamageIsMissile || withdrawingFromToughs && other.Type == "tough") || !Alive(other) || !other.CanAttackObject(tank)) continue;
                double reach = other.RangeTo(tank) + other.AiTravelSpeed * tank.ReloadSeconds;
                if (ZAiGeometry.DistanceSquared(other, tank.CenterX, tank.CenterY) <= reach * reach ||
                    ZAiGeometry.DistanceSquared(other, target.CenterX, target.CenterY) <= reach * reach) return true;
            }
            return false;
        }

        bool MakeRoomDuringReload(ZObject tank, ZObject target)
        {
            // A launcher can still be raised when the faster reload finishes.
            if (target.Type == "tough" && tank.RangeTo(target) > target.RangeTo(tank) &&
                ZWorld.ToughPrepareDeviation && target.Grenades == 0 &&
                (target.Leader?.Grenades ?? 0) == 0 && IsTankThreat(tank) && RangeTacticsEnabled &&
                AvailableForSpacing(tank) && Alive(target) && enemies.Contains(target) &&
                sight.CanSee(target.CenterX, target.CenterY) && tank.Waypoints.Count == 1 &&
                (tank.Waypoints[0].refId == target.Id || tank.Waypoints[0].refId == (target.Leader ?? target).Id) &&
                InfantryPursuit(tank, target) && tank.AiWeaponWait > 0 &&
                !InfantryCovered(tank, target, withdrawingFromToughs: true))
            {
                double wait = Math.Max(tank.AiWeaponWait, ZWorld.ToughCarrySeconds);
                using var rocks = world.Path.UseKnownRocks(world.FogRockTiles(team));
                double leg = Math.Max(tank.WidthPix, tank.AiTravelSpeed * (wait + tuning.Tactics));
                if (tank.TryHitAndRunWaypoint(target, leg, out var back) &&
                    SendHitAndRunMove(tank, target, back, "Clear the ready launcher"))
                {
                    rangeMoves[tank] = (tank.Waypoints[0], target, world.Time + wait);
                    hitAndRunAssignments.Remove(tank.Id);
                    tank.Disengage();
                    return true;
                }
            }
            if (!target.IsRobot || !IsTankThreat(tank) || !RangeTacticsEnabled ||
                !AvailableForSpacing(tank) || !Alive(target) || !enemies.Contains(target) ||
                !sight.CanSee(target.CenterX, target.CenterY) || tank.Waypoints.Count != 1 ||
                (tank.Waypoints[0].refId != target.Id && tank.Waypoints[0].refId != (target.Leader ?? target).Id) ||
                target.DamageIsMissile ||
                tank.RangeTo(target) < target.RangeTo(tank) || tank.AiWeaponWait <= 0 || InfantryCovered(tank, target)) return false;
            bool pass = !ConfirmedInfantryPursuit(tank, target);
            if (pass && !target.IsMoving) return false;
            if (pass && tank.RangeTo(target) <= target.RangeTo(tank) + 8)
                return BackOff(target);
            foreach (var robot in enemies)
            {
                if (!robot.IsRobot || !Alive(robot) || !robot.CanAttackObject(tank) ||
                    !sight.CanSee(robot.CenterX, robot.CenterY)) continue;
                double distance = Math.Max(1, ZAiGeometry.Distance(tank, robot));
                double approach = ((tank.CenterX - robot.CenterX) * robot.Dx +
                    (tank.CenterY - robot.CenterY) * robot.Dy) / distance;
                if (distance > robot.RangeTo(tank) + (pass ? 4 : 0) + Math.Max(0, approach) * tank.AiWeaponWait) continue;
                return BackOff(pass ? target : robot);
            }
            return false;

            bool BackOff(ZObject robot)
            {
                using var rocks = world.Path.UseKnownRocks(world.FogRockTiles(team));
                double leg = Math.Max(tank.WidthPix, tank.AiTravelSpeed * (tank.AiWeaponWait + (pass ? .3 : tuning.Tactics)));
                if (!tank.TryHitAndRunWaypoint(robot, leg, out var back) ||
                    !orders.SendCombatReaction(tank, back, "Keep approaching robots out during reload", target)) return false;
                rangeMoves[tank] = (tank.Waypoints[0], target, world.Time + tank.AiWeaponWait);
                tank.SetNativeHitAndRunTarget(null);
                hitAndRunAssignments.Remove(tank.Id);
                return true;
            }
        }

        void ReviewRangeControl()
        {
            if (!RangeTacticsEnabled) { rangeMoves.Clear(); return; }
            // Never reserve a replacement mission or continue a flank after losing sight.
            finishedRangeMoves.Clear();
            foreach (var pair in rangeMoves)
            {
                var unit = pair.Key;
                var (order, target, until) = pair.Value;
                // A kill must not cancel the escape from the rest of the squad.
                if (order.mode == WpMode.Move && target.IsRobot && IsTankThreat(unit) && until > world.Time &&
                    !Alive(target) && AvailableForSpacing(unit) && unit.Waypoints.Count == 1 &&
                    unit.Waypoints[0].Equals(order) && !unit.PathHeld && !InfantryCovered(unit, target, target.Type == "tough"))
                {
                    orders.Reserve(unit.Id);
                    continue;
                }
                if (until <= world.Time || !Alive(target) || !enemies.Contains(target) ||
                    !sight.CanSee(target.CenterX, target.CenterY) || !AvailableForSpacing(unit) ||
                    unit.Waypoints.Count != 1 || !unit.Waypoints[0].Equals(order) || unit.PathHeld ||
                    (target.IsRobot && IsTankThreat(unit) ? InfantryCovered(unit, target, target.Type == "tough") :
                    unit.WithinAttackRadius(target) && !unit.FiresOnMove &&
                    ReadyToEndRangeMove(unit, target) || OtherFireCovers(unit, target)))
                    finishedRangeMoves.Add(unit);
                else orders.Reserve(unit.Id);
            }
            foreach (var unit in finishedRangeMoves) rangeMoves.Remove(unit);
            foreach (var tank in units) MeetClosingInfantry(tank);
            foreach (var target in enemies)
            {
                if (!Alive(target) || !target.IsUnit || target.IsMinion || !target.CanAttack() ||
                    !sight.CanSee(target.CenterX, target.CenterY)) continue;
                ReviewRangeContact(target);
            }
        }

        // Keep a flanking tank moving until it can fire with support.
        bool ReadyToEndRangeMove(ZObject unit, ZObject target)
        {
            if (!IsTankThreat(unit)) return true;
            if (unit.Type == target.Type) return unit.AiWeaponWait <= tuning.Tactics;
            foreach (var ally in units)
                if (ally != unit && ally.Type == unit.Type && Alive(ally) && ally.WithinAttackRadius(target)) return true;
            return false;
        }

        bool CanSpaceAgainst(ZObject unit, ZObject target) =>
            CanPlanUnit(unit) && AvailableForSpacing(unit) && !CommittedToCounterfire(unit) &&
            unit.CanAttackObject(target) && target.CanAttackObject(unit) &&
            (unit.Waypoints.Count == 0 || unit.Waypoints[0].refId < 0 || unit.Waypoints[0].refId == target.Id) &&
            !world.EngageBarrierBetween(unit.CenterX, unit.CenterY, target.CenterX, target.CenterY);

        void ReviewRangeContact(ZObject target)
        {
            bool armor = IsTankThreat(target);
            ZObject center = null;
            double best = double.MaxValue;
            foreach (var unit in units)
            {
                if (!unit.IsRobot && (!armor || !IsTankThreat(unit))) continue;
                double squared = ZAiGeometry.DistanceSquared(unit, target.CenterX, target.CenterY);
                if (squared >= best) continue;
                double range = unit.RangeTo(target);
                double horizon = Math.Max(target.RangeTo(unit), range) + (armor ? range :
                    (target.AiTravelSpeed + unit.AiTravelSpeed) * target.ReloadSeconds);
                if (squared > horizon * horizon || !CanSpaceAgainst(unit, target)) continue;
                center = unit;
                best = squared;
            }
            if (center == null || OtherFireCovers(center, target)) return;
            double distance = Math.Sqrt(best);
            double dx = (target.CenterX - center.CenterX) / Math.Max(1, distance);
            double dy = (target.CenterY - center.CenterY) / Math.Max(1, distance);
            int reach = target.RangeTo(center);
            if (IsTankThreat(center))
            {
                if (armor && center.AiTravelSpeed > target.AiTravelSpeed && center.RangeTo(target) >= reach &&
                    IsClosingOn(center, target)) TryRangePincer(center, target, distance, dx, dy);
                return;
            }
            if (center.Type == "tough" && !HasFireSupport(center, target) && center.Grenades == 0 && armor && ZWorld.ToughPrepareDeviation &&
                center.AttackObject == null && !center.WithinAttackRadius(target) && distance > reach &&
                IsClosingOn(center, target) && target.AiWeaponWait < ZWorld.ToughPrepareSeconds &&
                distance - reach < ZWorld.ToughPrepareSeconds * (center.AiTravelSpeed + target.AiTravelSpeed))
            {
                if (!AlreadyRetreating(center, target)) OpenRange(center, target);
                else orders.Reserve(center.Id);
                return;
            }
            if (!center.FiresOnMove || center.RangeTo(target) <= reach || target.DamageIsMissile && !armor) return;
            double closing = (center.Dx - target.Dx) * dx + (center.Dy - target.Dy) * dy;
            double approach = Math.Max(0, closing) * tuning.Tactics + (armor ? target.AiTravelSpeed * target.ReloadSeconds : 0);
            if (distance > reach + approach) return;
            if (armor)
                foreach (var ally in units)
                    if (ally != center && ally.IsRobot && !ally.IsMinion &&
                        ZAiGeometry.Distance(ally, center) < center.RangeTo(target)) return;
            OpenRange(center, target);
        }

        void OpenRange(ZObject unit, ZObject target)
        {
            using var rocks = world.Path.UseKnownRocks(world.FogRockTiles(team));
            double leg = unit.AiTravelSpeed * (target.ReloadSeconds + tuning.Tactics);
            if (!unit.TryHitAndRunWaypoint(target, leg, out var back) ||
                !SendHitAndRunMove(unit, target, back, "Keep firing distance")) return;
            rangeMoves[unit] = (unit.Waypoints[0], target, world.Time + target.ReloadSeconds);
            orders.Reserve(unit.Id);
        }

        void TryRangePincer(ZObject center, ZObject target, double distance, double dx, double dy)
        {
            double contact = Math.Max(0, distance - target.RangeTo(center)) / Math.Max(1, target.AiTravelSpeed);
            double window = Math.Max(contact, target.AiWeaponWait) + target.ReloadSeconds;
            ZObject left = null, right = null;
            foreach (var unit in units)
            {
                if (unit == center || ZAiGeometry.Distance(unit, target) <= distance || unit.Type != center.Type || unit.Health <= target.Damage ||
                    ZAiGeometry.Distance(unit, center) > unit.RangeTo(target) ||
                    ZAiGeometry.Distance(unit, target) > unit.RangeTo(target) + unit.AiTravelSpeed * window ||
                    !CanSpaceAgainst(unit, target) || OtherFireCovers(unit, target)) continue;
                double cross = (unit.CenterY - center.CenterY) * dx - (unit.CenterX - center.CenterX) * dy;
                if (cross > 0) left = unit;
                if (cross < 0) right = unit;
            }
            if (left == null || right == null) return;
            using var rocks = world.Path.UseKnownRocks(world.FogRockTiles(team));
            bool Assign(ZObject unit, bool check)
            {
                if (unit == center || unit.WithinAttackRadius(target) && target.AiWeaponWait <= tuning.Tactics)
                {
                    var attack = new ZWaypoint { mode = WpMode.Attack, refId = target.Id, x = target.CenterX,
                        y = target.CenterY, attackTo = true };
                    if (!EngagingGroupTarget(unit, target) && (!SafeShot(unit, target) ||
                        !orders.SendFormationOrder(unit, attack, "Close both flanks", validateOnly: check, objective: target))) return false;
                }
                else
                {
                    double offset = (unit == left ? 1 : -1) * ZAiGeometry.Distance(center, unit);
                    double lead = target.AiTravelSpeed * target.ReloadSeconds;
                    int x = (int)(target.CenterX + dx * lead - dy * offset);
                    int y = (int)(target.CenterY + dy * lead + dx * offset);
                    if (check && (!Reachable(unit, x, y) || world.Pathing.PreviewAiRoute(unit, x, y) is not { Count: > 0 })) return false;
                    if (!orders.SendFormationOrder(unit, ZWaypoint.Move(x, y), "Cut off the raider",
                        validateOnly: check, objective: target)) return false;
                    if (!check) rangeMoves[unit] = (unit.Waypoints[0], target, world.Time +
                        Math.Sqrt(ZAiGeometry.DistanceSquared(unit, x, y)) / Math.Max(1, unit.AiTravelSpeed));
                }
                if (!check) orders.Reserve(unit.Id);
                return true;
            }
            if (!Assign(left, true) || !Assign(right, true) || !Assign(center, true)) return;
            if (Assign(left, false) && Assign(right, false)) Assign(center, false);
        }
    }
}

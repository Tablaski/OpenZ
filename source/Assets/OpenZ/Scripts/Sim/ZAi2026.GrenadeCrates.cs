using System;
using System.Collections.Generic;

namespace OpenZ.Sim
{
    internal sealed partial class ZAi2026
    {
        // Debris can scatter farther. This radius marks the central part of the danger area.
        const int CrateRouteRadius = 104;
        readonly List<ZObject> observedCrates = new();
        readonly Dictionary<int, (ZWaypoint Post, double Until)> crateDetours = new();
        readonly List<ZMissile> fallingGrenades = new();
        readonly Dictionary<int, (ZWaypoint Post, double Until)> falloutDetours = new();
        double nextCrateAttack;

        // A destroyed crate leaves the map several seconds before its grenades land.
        // Check the actual landing times, including the time spent at the end of a route.
        void ReviewFallingGrenades()
        {
            fallingGrenades.Clear();
            Collect(world.PendingMissiles);
            Collect(world.QueuedMissiles);
            if (fallingGrenades.Count == 0)
            {
                if (falloutDetours.Count > 0) falloutDetours.Clear();
                return;
            }
            foreach (var unit in units)
            {
                if (!unit.CanMove || unit.Stunned || unit.BehaviorDodging || orders.IsReserved(unit.Id) ||
                    !unit.CanOverwriteWP()) continue;
                var order = unit.Waypoints.Count == 0 ? ZWaypoint.Cleared : unit.Waypoints[0];
                if (order.mode is not (WpMode.None or WpMode.Move or WpMode.Attack or WpMode.PickupGrenades) ||
                    world.Get(order.refId)?.IsFort == true) continue;
                if (falloutDetours.TryGetValue(unit.Id, out var detour))
                {
                    if (world.Time < detour.Until && order.mode == WpMode.Move && order.refId < 0 &&
                        order.x == detour.Post.x && order.y == detour.Post.y &&
                        ThreatAlongMove(unit, order.x, order.y, considerLethalRisk: true) == null)
                    {
                        orders.Reserve(unit.Id);
                        continue;
                    }
                    falloutDetours.Remove(unit.Id);
                }
                double until = world.Time;
                double speed = NaturalRushSpeed(unit) * ZConst.ROAD_SPEED;
                foreach (var shot in fallingGrenades)
                {
                    double reach = shot.radius + (shot.explodeTime - world.Time) * speed;
                    if (ZAiGeometry.DistanceSquared(unit, shot.x, shot.y) <= reach * reach)
                        until = Math.Max(until, shot.explodeTime);
                }
                if (until <= world.Time) continue;
                int x = order.mode == WpMode.None ? unit.CenterX : order.x;
                int y = order.mode == WpMode.None ? unit.CenterY : order.y;
                if (order.mode == WpMode.Attack && world.Get(order.refId) is ZObject target)
                    (x, y) = unit.WithinAttackRadius(target) ? (unit.CenterX, unit.CenterY) : FiringApproach(unit, target);
                var route = ObjectiveExposureRoute(unit, x, y);
                if (route == null) continue;
                double risk = FalloutDamage(route);
                if (risk <= 0) continue;
                double best = risk, bestTime = double.PositiveInfinity;
                var post = ZWaypoint.Cleared;
                for (int step = 0; step < 8; step++)
                {
                    double angle = step * Math.PI / 4;
                    int px = unit.CenterX + (int)Math.Round(64 * Math.Cos(angle));
                    int py = unit.CenterY + (int)Math.Round(64 * Math.Sin(angle));
                    var escape = ObjectiveExposureRoute(unit, px, py);
                    if (escape == null) continue;
                    double eta = escape[^1].Time, damage = FalloutDamage(escape);
                    if (damage >= risk || damage > best || !CanStageWithCover(unit, px, py, eta) ||
                        ExposedCrateOnRoute(unit, escape, eta + .5) != null) continue;
                    double fire = RouteDamage(unit, px, py, eta);
                    if (fire >= unit.Health * .4 || damage + fire >= risk || damage + fire > best ||
                        damage + fire == best && eta >= bestTime) continue;
                    post = ZWaypoint.Move(px, py);
                    best = damage + fire;
                    bestTime = eta;
                }
                if (double.IsFinite(bestTime) && orders.SendDetour(unit, post, true, "Avoid falling crate grenades"))
                    falloutDetours[unit.Id] = (post, until);
            }

            void Collect(IReadOnlyList<ZMissile> shots)
            {
                foreach (var shot in shots)
                    if (shot.debris && shot.explodeTime >= world.Time && shot.radius > 0 && shot.damage > 0 &&
                        world.GetAny(shot.attackerId)?.Type == "grenades" && sight.CanSee(shot.x, shot.y))
                        fallingGrenades.Add(shot);
            }
        }

        double FalloutDamage(List<(int X, int Y, double Time)> route)
        {
            double damage = 0;
            foreach (var shot in fallingGrenades)
            {
                double time = shot.explodeTime - world.Time;
                int i = 0;
                while (i + 1 < route.Count && route[i + 1].Time <= time) i++;
                var a = route[i];
                var b = i + 1 < route.Count ? route[i + 1] : a;
                double part = b.Time > a.Time ? (time - a.Time) / (b.Time - a.Time) : 0;
                double dx = a.X + part * (b.X - a.X) - shot.x, dy = a.Y + part * (b.Y - a.Y) - shot.y;
                damage += shot.damage * Math.Max(0, 1 - Math.Sqrt(dx * dx + dy * dy) / shot.radius);
            }
            return damage;
        }

        // A cloned pickup can leave a follower standing on the crate. Only the
        // leader can collect it. A short MOVE restores formation and keeps the
        // pickup queued even when automatic walk-over collection is disabled.
        void RecoverStalledPickups()
        {
            foreach (var unit in units)
            {
                if (unit.PathMode != WpMode.PickupGrenades || !CanPlanUnit(unit) ||
                    unit.Minions.Count == 0 || unit.AttackObject != null || unit.PathPending ||
                    !unit.CanPickupGrenades() || !unit.PS.tracked.Equals(unit.Waypoints[0]) ||
                    world.Time - unit.PS.lastProgress < 2 * ZPathing.StuckWindow ||
                    world.Get(unit.Waypoints[0].refId) is not { Type: "grenades", Grenades: > 0 } pickup ||
                    ZAiGeometry.Distance(unit, pickup) > ZFormation.RowBack + pickup.WidthPix / 2 ||
                    pickup.UnderCursor(unit.CenterX, unit.CenterY) || !observedCrates.Contains(pickup) ||
                    GrenadeRunThreat(unit, pickup) != null || CrateUnderAttack(pickup)) continue;

                foreach (var member in unit.Minions)
                {
                    if (!Alive(member) || member.Leader != unit || member.Waypoints.Count != 0 ||
                        !pickup.UnderCursor(member.CenterX, member.CenterY)) continue;
                    orders.SendDetour(unit, ZWaypoint.Move(pickup.CenterX, pickup.CenterY), true,
                        "Regroup for a stalled grenade pickup");
                    break;
                }
            }
        }

        void ReviewGrenadeCrates()
        {
            if (EmergencyAtHome || enemies.Count == 0 || observedCrates.Count == 0)
            {
                crateDetours.Clear();
                return;
            }
            foreach (var unit in units)
            {
                if (orders.IsReserved(unit.Id) || unit.Stunned || unit.BehaviorDodging || !unit.CanOverwriteWP()) continue;
                var order = unit.Waypoints.Count == 0 ? ZWaypoint.Cleared : unit.Waypoints[0];
                if (crateDetours.TryGetValue(unit.Id, out var detour))
                {
                    if (world.Time < detour.Until && order.mode == WpMode.Move && order.refId < 0 &&
                        order.x == detour.Post.x && order.y == detour.Post.y &&
                        ThreatAlongMove(unit, order.x, order.y, considerLethalRisk: true) == null)
                    {
                        orders.Reserve(unit.Id);
                        continue;
                    }
                    crateDetours.Remove(unit.Id);
                }
                if (order.mode is not (WpMode.None or WpMode.Move or WpMode.Attack or WpMode.PickupGrenades)) continue;
                int x = unit.IsMoving && !unit.PathPending ? unit.PathTargetX : order.mode == WpMode.None ? unit.CenterX : order.x;
                int y = unit.IsMoving && !unit.PathPending ? unit.PathTargetY : order.mode == WpMode.None ? unit.CenterY : order.y;
                if (order.mode == WpMode.Attack && world.Get(order.refId) is ZObject target)
                    (x, y) = unit.WithinAttackRadius(target) ? (unit.CenterX, unit.CenterY) : FiringApproach(unit, target);
                var route = ObjectiveExposureRoute(unit, x, y);
                if (route == null) continue;
                double travel = route[route.Count - 1].Time;
                var box = ExposedCrateOnRoute(unit, route, travel + 3);
                if (box == null || order.mode == WpMode.PickupGrenades && order.refId == box.Id &&
                    ValuableGrenadeRush(unit, box)) continue;
                // Standing under a possible shot does not interrupt useful fire or a defensive post.
                if (travel < .25 && !CrateUnderAttack(box)) continue;
                int goalX = order.mode == WpMode.Move ? order.x : x;
                int goalY = order.mode == WpMode.Move ? order.y : y;
                TryCrateDetour(unit, box, order.mode is WpMode.Move or WpMode.Attack, goalX, goalY);
            }
            if (level != ZBotDifficulty.Noob && world.Time >= nextCrateAttack)
            {
                nextCrateAttack = world.Time + Math.Max(.75, tuning.Tactics);
                TryShootGrenadeCrate();
            }
        }

        ZObject ExposedCrateOnLeg(ZObject unit, int x, int y, double before) =>
            !world.UseAi2026GrenadeTactics || observedCrates.Count == 0 ? null :
                ExposedCrateOnRoute(unit, ObjectiveExposureRoute(unit, x, y), before);

        ZObject ExposedCrateOnRoute(ZObject unit, List<(int X, int Y, double Time)> route, double before)
        {
            if (!world.UseAi2026GrenadeTactics || route == null) return null;
            foreach (var box in observedCrates)
            {
                double contact = RouteTimeWithin(unit, route, box.CenterX, box.CenterY, CrateRouteRadius);
                if (contact >= before || contact == 0 && route.Count > 1 &&
                    RouteTimeWithin(unit, route, box.CenterX, box.CenterY,
                        Math.Max(0, ZAiGeometry.Distance(unit, box) - 1)) >= before) continue;
                foreach (var enemy in enemies)
                {
                    if (enemy.Stunned || !enemy.CanAttackObject(box) || enemy.AiWeaponWait >= before ||
                        TimeToThreatenPosition(enemy, box, box.CenterX, box.CenterY,
                            Math.Min(before, contact + 3)) >= before) continue;
                    return box;
                }
            }
            return null;
        }

        bool ValuableGrenadeRush(ZObject unit, ZObject box)
        {
            if (!unit.CanPickupGrenades() || box.Grenades < 2) return false;
            double eta = SalvageTravel(unit, box.CenterX, box.CenterY, boarding: true, before: 5);
            if (!double.IsFinite(eta) || RouteDamage(unit, box.CenterX, box.CenterY, eta + .35) >= unit.Health * .45 ||
                GrenadeRunThreat(unit, box) != null) return false;
            foreach (var enemy in enemies)
            {
                if (!enemy.IsUnit || ZAiGeometry.Distance(enemy, box) > 230 ||
                    enemy.CanPickupGrenades() && BoardEta(enemy, box, hostile: true) < eta) continue;
                double gain = Math.Min(box.Grenades, 3) * world.S.grenade_damage * ZConst.MAX_UNIT_HEALTH * .42;
                if (gain >= enemy.Health * .5 && gain >= unit.Damage * 1.5) return true;
            }
            return false;
        }

        bool TryCrateDetour(ZObject unit, ZObject box, bool resume, int destinationX, int destinationY)
        {
            double best = double.PositiveInfinity;
            int bestX = 0, bestY = 0;
            double bestArrival = 0;
            bool continueOrder = false;
            for (int step = 0; step < 8; step++)
            {
                double angle = step * Math.PI / 4;
                int x = box.CenterX + (int)(Math.Cos(angle) * (CrateRouteRadius + 40));
                int y = box.CenterY + (int)(Math.Sin(angle) * (CrateRouteRadius + 40));
                double eta = SalvageTravel(unit, x, y);
                if (!double.IsFinite(eta) || RouteDamage(unit, x, y, eta + .5) >= unit.Health * .40 ||
                    ExposedCrateOnLeg(unit, x, y, eta + .5) != null ||
                    !CanStageWithCover(unit, x, y, eta)) continue;
                var continuation = resume ? TimedRouteFrom(unit, x, y, destinationX, destinationY) : null;
                bool clearContinuation = continuation != null && !double.IsFinite(
                    RouteTimeWithin(unit, continuation, box.CenterX, box.CenterY, CrateRouteRadius));
                double cost = eta + (clearContinuation ? continuation[continuation.Count - 1].Time : 0);
                if (resume && clearContinuation != continueOrder && double.IsFinite(best))
                {
                    if (!clearContinuation) continue;
                    best = double.PositiveInfinity;
                }
                if (cost >= best) continue;
                best = cost;
                bestX = x;
                bestY = y;
                bestArrival = eta;
                continueOrder = clearContinuation;
            }
            if (!double.IsFinite(best)) return false;
            var post = ZWaypoint.Move(bestX, bestY);
            if (!orders.SendDetour(unit, post, continueOrder, "Avoid an exposed grenade crate")) return false;
            crateDetours[unit.Id] = (post, world.Time + bestArrival + .75);
            return true;
        }

        bool CrateUnderAttack(ZObject box)
        {
            foreach (var enemy in enemies)
                if (enemy.AttackObject == box && enemy.WithinAttackRadius(box)) return true;
            return false;
        }

        void TryShootGrenadeCrate()
        {
            ZObject shooter = null, target = null;
            double best = 0;
            foreach (var box in observedCrates)
            {
                if (assigned.ContainsKey(box.Id) || CrateAlreadyTargeted(box)) continue;
                foreach (var unit in units)
                {
                    if (orders.IsReserved(unit.Id) || unit == fortReserve || IsFrontCover(unit) || unit.Stunned ||
                        unit.BehaviorDodging || !unit.CanOverwriteWP() || HasMissionOtherThanCombat(unit) ||
                        ClosingOnProductionFlag(unit) || !unit.CanAttackObject(box) || !unit.WithinAttackRadius(box) ||
                        !SafeShot(unit, box) || world.EngageBarrierBetween(unit.CenterX, unit.CenterY, box.CenterX, box.CenterY) ||
                        unit.LosActive && !world.Sight.ClearFrom(unit.CenterX, unit.CenterY, world.Sight.ExemptOf(unit), box)) continue;
                    double shot = unit.AiWeaponWait + Math.Max(0, Math.Ceiling(box.Health / (double)Math.Max(1, unit.Damage)) - 1) * unit.AttackSpeed;
                    if (unit.DamageIsMissile) shot += ZAiGeometry.Distance(unit, box) / Math.Max(1, unit.MissileSpeed);
                    if (shot > 3) continue;
                    double hostileDamage = 0, ownDamage = 0;
                    bool noEscape = false;
                    foreach (var enemy in enemies)
                    {
                        if (!enemy.IsUnit || ZAiGeometry.Distance(enemy, box) > 175) continue;
                        hostileDamage += ExpectedCrateDamage(box, enemy, shot + 3.5);
                        if (enemy.CanAttackObject(unit) && enemy.WithinAttackRadius(unit) &&
                            TimeBeforeNeutralized(unit, enemy) <= shot + 1 && !CanOpenGap(unit, enemy)) noEscape = true;
                    }
                    if (hostileDamage <= unit.Damage * .8) continue;
                    foreach (var ally in allies)
                    {
                        if (!ally.IsUnit || ZAiGeometry.Distance(ally, box) > 185 || ally == unit && noEscape) continue;
                        ownDamage += ExpectedCrateDamage(box, ally, shot + 3.5);
                    }
                    double value = hostileDamage - ownDamage * 1.8 - Math.Max(100, unit.Damage * (noEscape ? .45 : 1));
                    if (value <= best) continue;
                    best = value;
                    shooter = unit;
                    target = box;
                }
            }
            if (shooter != null) Issue(shooter, target, WpMode.Attack, urgent: true, reason: "Break a grenade crate beside vulnerable enemies");
        }

        bool CrateAlreadyTargeted(ZObject box)
        {
            foreach (var unit in units)
                if (SalvageOrder(unit, box, WpMode.Attack)) return true;
            return false;
        }

        double ExpectedCrateDamage(ZObject box, ZObject unit, double time)
        {
            double x = unit.CenterX, y = unit.CenterY;
            if (unit.Owner != team && contacts.TryGetValue(unit.Id, out var contact))
            {
                x += Math.Clamp(contact.Vx * time, -160, 160);
                y += Math.Clamp(contact.Vy * time, -160, 160);
            }
            double dx = Math.Abs(x - box.LocX - 16), dy = Math.Abs(y - box.LocY - 16);
            double probability = Math.PI * 40 * 40 / (260 * 260) *
                Math.Clamp((170 - dx) / 80, 0, 1) * Math.Clamp((170 - dy) / 80, 0, 1);
            return Math.Min(unit.Health, box.Grenades * probability * world.S.grenade_damage * ZConst.MAX_UNIT_HEALTH);
        }

    }

    public sealed partial class ZWorld
    {
        public bool UseAi2026GrenadeTactics { get; set; } = true;
    }
}

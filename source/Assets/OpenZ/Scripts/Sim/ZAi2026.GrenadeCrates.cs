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
        double nextCrateAttack;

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
                double travel = Math.Min(8, Math.Sqrt(ZAiGeometry.DistanceSquared(unit, x, y)) / Math.Max(1, unit.AiTravelSpeed));
                var box = ExposedCrateOnLeg(unit, x, y, travel + 3);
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

        ZObject ExposedCrateOnLeg(ZObject unit, int x, int y, double before)
        {
            if (!world.UseAi2026GrenadeTactics) return null;
            foreach (var box in observedCrates)
            {
                if (CrateDistanceOnLeg(box, unit.CenterX, unit.CenterY, x, y) > CrateRouteRadius ||
                    ZAiGeometry.DistanceSquared(box, x, y) > ZAiGeometry.DistanceSquared(box, unit.CenterX, unit.CenterY) &&
                    CrateDistanceOnLeg(box, unit.CenterX, unit.CenterY, x, y) >= ZAiGeometry.Distance(unit, box) - 1) continue;
                foreach (var enemy in enemies)
                {
                    if (enemy.Stunned || !enemy.CanAttackObject(box) || enemy.AiWeaponWait >= before ||
                        ZAiGeometry.Distance(enemy, box) > enemy.RangeTo(box) + Math.Min(before, 3) * enemy.AiTravelSpeed ||
                        world.EngageBarrierBetween(enemy.CenterX, enemy.CenterY, box.CenterX, box.CenterY) ||
                        enemy.LosActive && !world.Sight.ClearFrom(enemy.CenterX, enemy.CenterY, world.Sight.ExemptOf(enemy), box)) continue;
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
            bool continueOrder = false;
            for (int step = 0; step < 8; step++)
            {
                double angle = step * Math.PI / 4;
                int x = box.CenterX + (int)(Math.Cos(angle) * (CrateRouteRadius + 40));
                int y = box.CenterY + (int)(Math.Sin(angle) * (CrateRouteRadius + 40));
                if (!FlankSegmentIsClear(unit, unit.CenterX, unit.CenterY, x, y) ||
                    ExposedCrateOnLeg(unit, x, y, 4) != null) continue;
                double eta = SalvageTravel(unit, x, y, before: 9);
                if (!double.IsFinite(eta) || RouteDamage(unit, x, y, eta + .5) >= unit.Health * .40 ||
                    !CanStageWithCover(unit, x, y, eta)) continue;
                bool clearContinuation = resume && CrateDistanceOnLeg(box, x, y, destinationX, destinationY) > CrateRouteRadius;
                double cost = eta + (resume ? Math.Sqrt((double)(x - destinationX) * (x - destinationX) +
                    (double)(y - destinationY) * (y - destinationY)) / Math.Max(1, unit.AiTravelSpeed) : 0) +
                    (resume && !clearContinuation ? 8 : 0);
                if (cost >= best) continue;
                best = cost;
                bestX = x;
                bestY = y;
                continueOrder = clearContinuation;
            }
            if (!double.IsFinite(best)) return false;
            var post = ZWaypoint.Move(bestX, bestY);
            if (!orders.SendDetour(unit, post, continueOrder, "Avoid an exposed grenade crate")) return false;
            double detourTime = Math.Sqrt(ZAiGeometry.DistanceSquared(unit, bestX, bestY)) / Math.Max(1, unit.AiTravelSpeed);
            crateDetours[unit.Id] = (post, world.Time + Math.Clamp(detourTime + .75, 1, 8));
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

        static double CrateDistanceOnLeg(ZObject box, int fromX, int fromY, int toX, int toY)
        {
            double dx = toX - fromX, dy = toY - fromY;
            double along = Math.Clamp(((box.CenterX - fromX) * dx + (box.CenterY - fromY) * dy) /
                Math.Max(1, dx * dx + dy * dy), 0, 1);
            double x = fromX + along * dx - box.CenterX, y = fromY + along * dy - box.CenterY;
            return Math.Sqrt(x * x + y * y);
        }
    }

    public sealed partial class ZWorld
    {
        public bool UseAi2026GrenadeTactics { get; set; } = true;
    }
}

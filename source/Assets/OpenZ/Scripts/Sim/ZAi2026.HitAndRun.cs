using System;
using System.Collections.Generic;

namespace OpenZ.Sim
{
    internal sealed partial class ZAi2026
    {
        readonly Dictionary<int, (int Target, bool Withdrawing)> hitAndRunAssignments = new();
        readonly List<int> expiredHitAndRun = new();

        void PlanHitAndRun()
        {
            if (level != ZBotDifficulty.Zod && level != ZBotDifficulty.Skilled) return;
            expiredHitAndRun.Clear();
            foreach (var assignment in hitAndRunAssignments)
            {
                var unit = world.Get(assignment.Key);
                if (!HitAndRunEligible(unit) || planned.Contains(assignment.Key)) expiredHitAndRun.Add(assignment.Key);
            }
            foreach (int id in expiredHitAndRun) hitAndRunAssignments.Remove(id);

            if (level != ZBotDifficulty.Skilled || hitAndRunAssignments.Count != 0) return;
            ZObject attacker = null, target = null;
            double best = 0;
            foreach (var unit in units)
            {
                if (!HitAndRunEligible(unit) || planned.Contains(unit.Id)) continue;
                var engaged = unit.AttackObject;
                if (engaged == null && unit.Waypoints.Count > 0 && unit.Waypoints[0].mode == WpMode.Attack)
                    engaged = world.Get(unit.Waypoints[0].refId);
                if (engaged == null || !enemies.Contains(engaged) ||
                    !CanIsolateForHitAndRun(unit, DuelUnitIndex(unit), engaged, HitAndRunReload(unit), out var candidate)) continue;
                double score = (ZAiCombat.Power(unit) + LocalSupport(unit, engaged)) * candidate.Advantage;
                if (score <= best) continue;
                attacker = unit;
                target = engaged;
                best = score;
            }
            if (attacker != null) hitAndRunAssignments.Add(attacker.Id, (target.Id, false));
        }

        bool HitAndRunEligible(ZObject unit) => unit != null && Alive(unit) && unit.Owner == team &&
            unit.CanMove && unit.CanAttack() && !unit.Stunned && !unit.BehaviorDodging && !unit.IsShuttle &&
            !HasMissionOtherThanCombat(unit) && unit.Health >= unit.MaxHealth * .35 && InMicroFocus(unit);

        bool TryHitAndRun(ZObject unit)
        {
            bool expert = level == ZBotDifficulty.Zod;
            if ((!expert && level != ZBotDifficulty.Skilled) || !HitAndRunEligible(unit)) return false;
            bool continuing = hitAndRunAssignments.TryGetValue(unit.Id, out var assignment);
            if (!continuing && (!expert || (unit.Waypoints.Count > 0 && unit.Waypoints[0].mode == WpMode.Move))) return false;
            double reload = HitAndRunReload(unit);
            if (assignment.Withdrawing && reload > tuning.Tactics * .5 &&
                unit.Waypoints.Count > 0 && unit.Waypoints[0].mode == WpMode.Move) return true;
            var target = continuing ? world.Get(assignment.Target) : null;
            bool firing = !assignment.Withdrawing && target != null && Alive(target) && FiringAtGroup(unit, target) &&
                unit.CanAttackObject(target) && unit.WithinAttackRadius(target) && SafeShot(unit, target);
            if (!firing)
            {
                int own = DuelUnitIndex(unit);
                if (target == null || !enemies.Contains(target) ||
                    !CanIsolateForHitAndRun(unit, own, target, reload, out _, reengaging: assignment.Withdrawing))
                {
                    target = own < 0 ? null : PickIsolatedDuel(unit, own, reload);
                    if (target == null)
                    {
                        if (continuing) hitAndRunAssignments.Remove(unit.Id);
                        return false;
                    }
                    assignment = (target.Id, false);
                }
            }

            if (reload > tuning.Tactics * .5 && FiringAtGroup(unit, target) &&
                ZAiGeometry.Distance(unit, target) <= target.RangeTo(unit) + 12 &&
                TryRetreat(unit, target, false, requireEscape: true))
            {
                hitAndRunAssignments[unit.Id] = (target.Id, true);
                return true;
            }
            bool alreadyAttacking = unit.Waypoints.Count > 0 && unit.Waypoints[0].mode == WpMode.Attack &&
                unit.Waypoints[0].refId == target.Id;
            if (!alreadyAttacking && !Issue(unit, target, WpMode.Attack, urgent: assignment.Withdrawing,
                reason: "Engage an isolated opponent for hit and run")) return false;
            hitAndRunAssignments[unit.Id] = (target.Id, false);
            return true;
        }

        ZObject PickIsolatedDuel(ZObject unit, int own, double reload)
        {
            ZObject selected = null;
            double best = double.NegativeInfinity;
            foreach (var enemy in enemies)
            {
                if (enemy.Leader != null && Alive(enemy.Leader)) continue;
                if (!CanIsolateForHitAndRun(unit, own, enemy, reload, out var candidate, minimumRank: best)) continue;
                selected = enemy;
                best = candidate.Rank;
            }
            return selected;
        }

        bool CanIsolateForHitAndRun(ZObject unit, int own, ZObject target, double reload,
            out (int Advantage, double Rank) candidate, double minimumRank = double.NegativeInfinity, bool reengaging = false)
        {
            candidate = default;
            if (own < 0 || !target.IsUnit || !Alive(target)) return false;
            bool expert = level == ZBotDifficulty.Zod;
            int reach = unit.RangeTo(target);
            int approachMargin = reengaging ? 112 : expert ? 48 : 24;
            long approachLimit = (long)reach + approachMargin;
            long distanceSquared = ZAiGeometry.DistanceSquared(unit, target.CenterX, target.CenterY);
            if (approachLimit < 0 || distanceSquared > approachLimit * approachLimit) return false;
            int enemyReach = target.RangeTo(unit);
            if (!expert && reach < enemyReach + 24) return false;
            int matchup = HitAndRunMatchup(own, target);
            int winChance = matchup >> 8;
            if (winChance < (expert ? 45 : 60)) return false;
            double distance = Math.Sqrt(distanceSquared);
            int maxHealth = Math.Max(1, unit.MaxHealth);
            double distancePenalty = distance / 8;
            if (minimumRank > double.NegativeInfinity &&
                winChance + (int)(100d * unit.Health / maxHealth) - distancePenalty <= minimumRank) return false;
            if (!unit.CanAttackObject(target) || !target.CanAttackObject(unit)) return false;
            double approach = Math.Max(0, distance - Math.Max(0, reach - 8));
            double incoming = HitAndRunDamage(unit, target, reload, enemyReach, distance, approach, matchup & byte.MaxValue);
            if (unit.Health <= incoming) return false;
            int advantage = winChance + (int)(100 * (unit.Health - incoming) / maxHealth);
            double rank = advantage - distancePenalty;
            if (rank <= minimumRank) return false;

            var group = target.Leader ?? target;
            foreach (var pairing in hitAndRunAssignments)
            {
                if (pairing.Key == unit.Id) continue;
                var otherTarget = world.Get(pairing.Value.Target);
                if (otherTarget != null && (otherTarget.Leader ?? otherTarget) == group) return false;
            }

            // Check fire coverage where the unit would stop to shoot, including the approach from its current position.
            double intoRange = approach / Math.Max(1, distance);
            int firingX = unit.CenterX + (int)((target.CenterX - unit.CenterX) * intoRange);
            int firingY = unit.CenterY + (int)((target.CenterY - unit.CenterY) * intoRange);
            foreach (var enemy in enemies)
            {
                if ((enemy.Leader ?? enemy) == group) continue;
                int danger = enemy.RangeTo(unit) + (expert ? 16 : 32);
                long dangerSquared = (long)danger * danger;
                if ((ZAiGeometry.DistanceSquared(enemy, firingX, firingY) <= dangerSquared ||
                    ZAiGeometry.DistanceSquared(enemy, unit.CenterX, unit.CenterY) <= dangerSquared) &&
                    enemy.CanAttackObject(unit)) return false;
            }
            if (((reach <= enemyReach + 16 || !expert) && !CanOpenGap(unit, target)) ||
                !SafeShot(unit, target) || (distance > reach && !Reachable(unit, target.CenterX, target.CenterY, 6))) return false;
            candidate = (advantage, rank);
            return true;
        }

        double HitAndRunDamage(ZObject unit, ZObject target, double reload, int enemyReach, double distance, double approach,
            int lossPercent)
        {
            double speed = unit.AiTravelSpeed, pursuerSpeed = target.AiTravelSpeed;
            double fireWindow = Math.Max(approach / Math.Max(1, speed), reload) + tuning.Tactics;
            double gap = distance - approach - pursuerSpeed * fireWindow;
            // A firing window outside return fire can be evaluated on its own. Check again before the next order.
            if (gap > enemyReach + 12 && speed > pursuerSpeed * 1.05) return 0;

            double liveTargetFraction = target.Health / (double)Math.Max(1, target.MaxHealth);
            double damage = unit.MaxHealth * (lossPercent / 100d) * liveTargetFraction;
            if (gap <= enemyReach && HitAndRunReload(target) <= fireWindow)
                damage = Math.Max(damage, target.Damage);
            return damage;
        }

        double HitAndRunReload(ZObject unit)
        {
            if (unit.IsElectroWeapon)
                return unit.ElPhase == ElectroPhase.Recharging ? (unit.ElReadyTick - world.TickIndex) * ZConst.TICK : 0;
            if (unit.Type == ZFlameTank.Type)
            {
                double elapsed = world.Time - unit.FlameBurstStartedAt;
                return unit.FlameBurstDuration > 0 && elapsed >= unit.FlameBurstDuration
                    ? Math.Max(0, unit.FlameBurstDuration + unit.FlameCooldownDuration - elapsed) : 0;
            }
            return unit.AiWeaponWait;
        }
    }
}

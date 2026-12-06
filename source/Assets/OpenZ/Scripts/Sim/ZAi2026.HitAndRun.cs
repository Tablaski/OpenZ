using System;
using System.Collections.Generic;

namespace OpenZ.Sim
{
    internal sealed partial class ZAi2026
    {
        readonly Dictionary<int, (int Target, int Matchup, bool Withdrawing)> hitAndRunAssignments = new();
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
            int matchup = 0;
            double best = 0;
            foreach (var unit in units)
            {
                if (!HitAndRunEligible(unit) || planned.Contains(unit.Id)) continue;
                var engaged = unit.AttackObject;
                if (engaged == null && unit.Waypoints.Count > 0 && unit.Waypoints[0].mode == WpMode.Attack)
                    engaged = world.Get(unit.Waypoints[0].refId);
                if (engaged == null || !enemies.Contains(engaged) ||
                    !CanIsolateForHitAndRun(unit, DuelUnitIndex(unit), engaged, HitAndRunReload(unit), out var candidate)) continue;
                double score = ZAiCombat.Power(unit) * candidate.Advantage;
                if (score <= best) continue;
                attacker = unit;
                target = engaged;
                matchup = candidate.Matchup;
                best = score;
            }
            if (attacker != null) hitAndRunAssignments.Add(attacker.Id, (target.Id, matchup, false));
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
                    !CanIsolateForHitAndRun(unit, own, target, reload, out _, knownMatchup: assignment.Matchup,
                        reengaging: assignment.Withdrawing))
                {
                    target = own < 0 ? null : PickIsolatedDuel(unit, own, reload, out assignment.Matchup);
                    if (target == null)
                    {
                        if (continuing) hitAndRunAssignments.Remove(unit.Id);
                        return false;
                    }
                    assignment = (target.Id, assignment.Matchup, false);
                }
            }

            bool alreadyAttacking = unit.Waypoints.Count > 0 && unit.Waypoints[0].mode == WpMode.Attack &&
                unit.Waypoints[0].refId == target.Id;
            bool dodgeOnReload = reload > tuning.Tactics * .5 && FiringAtGroup(unit, target) &&
                ZAiGeometry.Distance(unit, target) <= target.RangeTo(unit) + 12;
            if (firing && (!alreadyAttacking || dodgeOnReload) &&
                !IsIsolatedDuel(unit, target, unit.CenterX, unit.CenterY, expert ? 16 : 32))
            {
                hitAndRunAssignments.Remove(unit.Id);
                return false;
            }
            if (dodgeOnReload && TryRetreat(unit, target, false, requireEscape: true))
            {
                hitAndRunAssignments[unit.Id] = (target.Id, assignment.Matchup, true);
                return true;
            }
            if (!alreadyAttacking && !Issue(unit, target, WpMode.Attack, urgent: assignment.Withdrawing,
                reason: "Engage an isolated opponent for hit and run")) return false;
            hitAndRunAssignments[unit.Id] = (target.Id, assignment.Matchup, false);
            return true;
        }

        ZObject PickIsolatedDuel(ZObject unit, int own, double reload, out int matchup)
        {
            ZObject selected = null;
            matchup = 0;
            double best = double.NegativeInfinity;
            if (DuelAlreadyInProgress(unit, null)) return null;
            foreach (var enemy in enemies)
            {
                if (enemy.Leader != null && Alive(enemy.Leader)) continue;
                if (!CanIsolateForHitAndRun(unit, own, enemy, reload, out var candidate, minimumRank: best)) continue;
                selected = enemy;
                matchup = candidate.Matchup;
                best = candidate.Rank;
            }
            return selected;
        }

        bool CanIsolateForHitAndRun(ZObject unit, int own, ZObject target, double reload,
            out (int Advantage, double Rank, int Matchup) candidate, double minimumRank = double.NegativeInfinity,
            int knownMatchup = 0, bool reengaging = false)
        {
            candidate = default;
            if (own < 0 || !target.IsUnit || !Alive(target) ||
                knownMatchup == 0 && DuelAlreadyInProgress(unit, target)) return false;
            bool expert = level == ZBotDifficulty.Zod;
            int reach = unit.RangeTo(target);
            int approachMargin = reengaging ? 112 : expert ? 48 : 24;
            long approachLimit = (long)reach + approachMargin;
            long distanceSquared = ZAiGeometry.DistanceSquared(unit, target.CenterX, target.CenterY);
            if (approachLimit < 0 || distanceSquared > approachLimit * approachLimit) return false;
            int enemyReach = target.RangeTo(unit);
            if (!expert && reach < enemyReach + 24) return false;
            double distance = Math.Sqrt(distanceSquared);
            double approach = Math.Max(0, distance - Math.Max(0, reach - 8));
            double intoRange = approach / Math.Max(1, distance);
            int firingX = unit.CenterX + (int)((target.CenterX - unit.CenterX) * intoRange);
            int firingY = unit.CenterY + (int)((target.CenterY - unit.CenterY) * intoRange);
            if (approach > 0 && (stoppedApproaches.ContainsKey(unit.Id) || FortLaneTurret(unit) != null) &&
                (RepeatsStoppedApproach(unit, target.Id, firingX, firingY) ||
                    !FlankLegIsClear(unit, unit.CenterX, unit.CenterY, firingX, firingY, allowDetour: true,
                        duelTarget: target))) return false;
            if (!IsIsolatedDuel(unit, target, firingX, firingY, expert ? 16 : 32)) return false;

            int matchup = knownMatchup != 0 ? knownMatchup : HitAndRunMatchup(own, target);
            int winChance = matchup >> 8;
            int minimumWin = expert ? 45 : 60;
            // Keep the rank of an existing favorable opening. A new measurement can admit a borderline option.
            if (winChance < minimumWin && winChance >= minimumWin - 10 && CanUseCombatTables && knownMatchup == 0 &&
                MatchesFreshReference(unit) && MatchesFreshReference(target))
            {
                int terrain = ReferenceTerrain(unit, target, firingX, firingY);
                if (terrain >= 0)
                {
                    int result = ZAi2026CombatTables.Solo(terrain, own, DuelUnitIndex(target), true);
                    if (result != ZAi2026CombatTables.Missing)
                    {
                        int band = result & 15;
                        if (band < CombatReferenceBand) return false;
                        winChance = band * 10;
                        matchup = winChance << 8 | matchup & byte.MaxValue;
                    }
                }
            }
            if (winChance < minimumWin) return false;
            int maxHealth = Math.Max(1, unit.MaxHealth);
            double distancePenalty = distance / 8;
            if (minimumRank > double.NegativeInfinity &&
                winChance + (int)(100d * unit.Health / maxHealth) - distancePenalty <= minimumRank) return false;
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

            if (((reach <= enemyReach + 16 || !expert) && !CanOpenGap(unit, target)) ||
                !SafeShot(unit, target) || (distance > reach && !Reachable(unit, target.CenterX, target.CenterY, 6))) return false;
            candidate = (advantage, rank, matchup);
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

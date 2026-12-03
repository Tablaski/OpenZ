using System;
using System.Collections.Generic;

namespace OpenZ.Sim
{
    internal sealed partial class ZAi2026
    {
        readonly List<(ZObject Unit, double FirstHit, double Damage, double Firepower)> siegeFire = new(8);

        bool PlanEndgame(double horizon)
        {
            double deadline = homeThreatened ? Math.Min(horizon, homeThreat.Deadline - 2) : horizon;
            if (deadline <= 0) return false;
            ZObject target = null, entrant = null, screenedFort = null;
            double best = deadline;
            foreach (var fort in enemies)
            {
                if (!fort.IsFort || !fort.GetCreationMovePoint(out int x, out int y) ||
                    !sight.CanSee(fort.CenterX, fort.CenterY)) continue;
                if (fort.CanEnterFort(team) && sight.CanSee(x, y) && !GateIsDefended(fort, x, y))
                {
                    var runner = FastestFortEntrant(fort, x, y, best, out double arrival);
                    if (runner != null)
                    {
                        target = fort;
                        entrant = runner;
                        screenedFort = null;
                        best = arrival;
                    }
                }

                double finish = EstimateSiegeFire(fort, fort, best);
                if (finish < best && siegeFire.Count >= 2)
                {
                    target = fort;
                    entrant = null;
                    screenedFort = fort;
                    best = finish;
                }
                if (!fort.CanEnterFort(team) || !sight.CanSee(x, y)) continue;
                foreach (var guard in enemies)
                {
                    if (guard.Kind != ZKind.Cannon || !world.AreAllied(fort.Owner, guard.Owner) ||
                        !GuardsGate(guard, fort, x, y)) continue;
                    double suppression = EstimateSiegeFire(guard, fort, best);
                    if (suppression >= best || siegeFire.Count < 2) continue;
                    var runner = FastestFortEntrant(fort, x, y, best - suppression, out double arrival, guard);
                    if (runner == null) continue;
                    target = guard;
                    entrant = null;
                    screenedFort = fort;
                    best = suppression + arrival;
                }
            }

            if (target == null) return false;
            if (entrant != null)
            {
                if (entrant.Waypoints.Count != 0 && entrant.Waypoints[0].mode == WpMode.EnterFort &&
                    entrant.Waypoints[0].refId == target.Id) return true;
                return Issue(entrant, target, WpMode.EnterFort, urgent: true, reason: "Take the winning fort route");
            }

            EstimateSiegeFire(target, screenedFort, best + 1);
            int committed = 0;
            foreach (var shooter in siegeFire)
            {
                var unit = shooter.Unit;
                bool alreadyFiring = unit.Waypoints.Count != 0 && unit.Waypoints[0].mode == WpMode.Attack &&
                    unit.Waypoints[0].refId == target.Id;
                if (!alreadyFiring && !Issue(unit, target, WpMode.Attack, reason: target == screenedFort ?
                    "Concentrate fire on the fort" : "Suppress the gate together")) continue;
                planned.Add(unit.Id);
                if (++committed == 4) break;
            }
            return committed > 0;
        }

        ZObject FastestFortEntrant(ZObject fort, int x, int y, double limit, out double arrival,
            ZObject suppressed = null)
        {
            arrival = limit;
            ZObject best = null;
            foreach (var unit in units)
            {
                bool entering = unit.Waypoints.Count > 0 && unit.Waypoints[0].mode == WpMode.EnterFort &&
                    unit.Waypoints[0].refId == fort.Id;
                if (planned.Contains(unit.Id) || unit == sortieCrew || unit.Stunned || unit.BehaviorDodging ||
                    !entering && (!unit.CanOverwriteWP() || HasMissionOtherThanCombat(unit)) ||
                    !EligibleAssault(unit) || InWithdrawalArea(unit, x, y) ||
                    ZAiGeometry.DistanceSquared(unit, x, y) > 420L * 420) continue;
                double eta = SalvageTravel(unit, x, y, boarding: true);
                if (eta >= (entering ? limit : arrival) ||
                    !CanSurviveFortApproach(unit, fort, x, y, eta, entering ? .9 : .55, suppressed))
                    continue;
                if (suppressed != null && GateStillCovered(fort, suppressed, unit, x, y, eta)) continue;
                arrival = eta;
                best = unit;
                if (entering) return best;
            }
            return best;
        }

        bool GateStillCovered(ZObject fort, ZObject suppressed, ZObject entrant, int x, int y, double arrival)
        {
            foreach (var guard in enemies)
            {
                if (guard == suppressed || !world.AreAllied(guard.Owner, fort.Owner) || !GuardsGate(guard, fort, x, y) ||
                    !guard.CanAttackObject(entrant) || guard.AiWeaponWait > arrival) continue;
                int range = guard.RangeTo(entrant);
                if (ZAiGeometry.DistanceSquared(guard, x, y) <= (long)range * range &&
                    !world.EngageBarrierBetween(guard.CenterX, guard.CenterY, x, y)) return true;
            }
            return false;
        }

        double EstimateSiegeFire(ZObject target, ZObject fort, double horizon)
        {
            siegeFire.Clear();
            if (horizon <= 0) return double.PositiveInfinity;
            foreach (var unit in units)
            {
                if (planned.Contains(unit.Id) || unit == sortieCrew || unit.Stunned || unit.BehaviorDodging ||
                    !unit.CanOverwriteWP() || HasMissionOtherThanCombat(unit) ||
                    !unit.CanAttackObject(target) || !unit.WithinAttackRadius(target) || !SafeShot(unit, target)) continue;
                double impact = unit.AiWeaponWait + (unit.DamageIsMissile ?
                    ZAiGeometry.Distance(unit, target) / Math.Max(1, unit.MissileSpeed) : 0);
                if (impact >= horizon) continue;
                double damage = FortWeaponExposure(unit, fort, unit.CenterX, unit.CenterY, horizon);
                foreach (var guard in enemies)
                    if (guard.IsUnit && world.AreAllied(fort.Owner, guard.Owner) && guard.CanAttackObject(unit) &&
                        guard.WithinAttackRadius(unit))
                        damage += ZAiCombat.Firepower(guard) * horizon;
                if (damage >= unit.Health * .8) continue;
                double firepower = ZAiCombat.Firepower(unit);
                siegeFire.Add((unit, impact, firepower * unit.AttackSpeed, firepower));
            }
            siegeFire.Sort((left, right) =>
            {
                int order = left.FirstHit.CompareTo(right.FirstHit);
                return order != 0 ? order : left.Unit.Id.CompareTo(right.Unit.Id);
            });
            double remaining = target.Health, last = 0, rate = 0;
            for (int i = 0; i < Math.Min(4, siegeFire.Count); i++)
            {
                var shooter = siegeFire[i];
                if (rate > 0 && last + remaining / rate < shooter.FirstHit) return last + remaining / rate;
                remaining -= rate * (shooter.FirstHit - last) + shooter.Damage;
                if (remaining <= 0) return shooter.FirstHit;
                last = shooter.FirstHit;
                rate += shooter.Firepower;
            }
            return rate > 0 ? last + remaining / rate : double.PositiveInfinity;
        }

        bool TryFinishOpposition(ZObject unit, bool immediateFortOnly = false)
        {
            bool skilled = level >= ZBotDifficulty.Skilled;
            ZObject best = null;
            double quickest = immediateFortOnly ? 8 : 60;
            double firepower = Math.Max(1, ZAiCombat.Firepower(unit));

            // Only units seen at this observation are candidates. The world still decides who has been eliminated.
            int finishThreshold = skilled ? 3 : level == ZBotDifficulty.Alright ? 2 : 1;
            if (!immediateFortOnly && observedOpposition > 0 && observedOpposition <= finishThreshold)
            {
                foreach (var target in enemies)
                {
                    if (!ZWorld.CountsForElimination(target) || !unit.CanAttackObject(target) || !SafeShot(unit, target)) continue;
                    double distance = ZAiGeometry.Distance(unit, target);
                    bool inRange = unit.WithinAttackRadius(target);
                    double arrival = inRange ? 0 : Math.Max(0, distance - unit.AttackRadius) / Math.Max(1, unit.MoveSpeed);
                    double time = arrival + target.Health / firepower;
                    double exchange = ZAiCombat.Exchange(unit, target, skilled) * LocalSupport(unit, target);
                    if (time >= quickest || exchange < .85 || !CanCommitAttack(unit, target, exchange) ||
                        !inRange && !Reachable(unit, target.CenterX, target.CenterY, 6)) continue;
                    best = target;
                    quickest = time;
                }
            }

            if (tuning.AdvancedTacticChance > 0 && unit.HasExplosives())
            {
                foreach (var fort in enemies)
                {
                    if (!fort.IsFort || !AllowsTactic(Tactic.FortBombardment, unit.Id, fort.Id) ||
                        !unit.CanAttackObject(fort) || !fort.GetCreationMovePoint(out int x, out int y) ||
                        ZAiGeometry.DistanceSquared(unit, fort.CenterX, fort.CenterY) > 360L * 360) continue;

                    double killTime = Math.Max(unit.AttackSpeed, fort.Health / firepower);
                    double incoming = 0;
                    foreach (var guard in enemies)
                    {
                        if (!world.AreAllied(guard.Owner, fort.Owner) || !GuardsGate(guard, fort, x, y)) continue;
                        bool returnsFire = guard.CanAttackObject(unit) && guard.WithinAttackRadius(unit);
                        if (returnsFire) incoming += ZAiCombat.Firepower(guard);
                        if (immediateFortOnly || !unit.CanAttackObject(guard) ||
                            !SafeShot(unit, guard) || !unit.WithinAttackRadius(guard)) continue;
                        double suppression = Math.Max(unit.AttackSpeed, guard.Health / firepower);
                        double exchange = Engagement(unit, guard);
                        if (suppression >= quickest || !CanCommitAttack(unit, guard, exchange) ||
                            returnsFire && exchange < 1.05) continue;
                        best = guard;
                        quickest = suppression;
                    }
                    if (killTime >= quickest || InWithdrawalArea(unit, fort.CenterX, fort.CenterY) ||
                        !unit.WithinAttackRadius(fort) || !SafeShot(unit, fort) ||
                        incoming * killTime + FortWeaponExposure(unit, fort, unit.CenterX, unit.CenterY, killTime) >=
                            unit.Health * .65) continue;
                    best = fort;
                    quickest = killTime;
                }
            }

            if (best == null) return false;
            if (unit.Waypoints.Count > 0 && unit.Waypoints[0].mode == WpMode.Attack &&
                unit.Waypoints[0].refId == best.Id) return true;
            return Issue(unit, best, WpMode.Attack);
        }
    }
}

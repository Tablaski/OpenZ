using System;

namespace OpenZ.Sim
{
    internal sealed partial class ZAi2026
    {
        ZObject repairCaptureSite, exitWatcher, watchedExit;
        double exitWatchUntil, nextExitWatch;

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
                planned.Add(winner.Id);
                repairCaptureSite = station;
                foreach (var unit in units)
                    if (!planned.Contains(unit.Id) && unit.CanOverwriteWP() && unit.Waypoints.Count > 0 &&
                        unit.Waypoints[0].mode == WpMode.Attack && unit.Waypoints[0].refId == prize.Id &&
                        orders.Stop(unit, prize)) planned.Add(unit.Id);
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
            bool fireAtExit = false, delayDangerousBuild = false;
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
                            fireAtExit = delayDangerousBuild = false;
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
                        bool highImpact = level == ZBotDifficulty.Zod && delay >= 3 &&
                            DangerousBuild(site) && DangerousFor(unit) == null;
                        double value = Math.Min(2.4, delay / 2.5);
                        if (site.Health <= unit.Damage) value += 1;
                        if (highImpact) value += .55;
                        if (value > best && value >= 1)
                        {
                            best = value;
                            target = site;
                            fireAtExit = false;
                            delayDangerousBuild = highImpact;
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
                if (world.EngageBarrierBetween(unit.CenterX, unit.CenterY, x, y) ||
                    !sight.CanSee(x, y) || !unit.CanFireAtExit(x, y) ||
                    !SafeShot(unit, x, y, world.ShellScatter(unit.Type))) continue;
                double flight = Math.Sqrt(ZAiGeometry.DistanceSquared(unit, x, y)) / Math.Max(1, unit.MissileSpeed);
                double traffic = seconds + (repair ? 1.2 : .95);
                double error = Math.Abs(flight - traffic);
                if (error > (level == ZBotDifficulty.Zod ? .85 : .6)) continue;
                double shotValue = (repair || site.Type == "vehicle_factory" ? 2.6 : 1.8) - error;
                if (shotValue <= best) continue;
                best = shotValue;
                target = null;
                aimX = x;
                aimY = y;
                fireAtExit = true;
            }
            if (fireAtExit) return orders.FireAtExit(unit, aimX, aimY, planned);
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
            return Issue(unit, target, WpMode.Attack, reason: delayDangerousBuild ?
                "Delay a dangerous enemy reinforcement" : "Interdict production or repair");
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

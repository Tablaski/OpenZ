using System;

namespace OpenZ.Sim
{
    internal sealed partial class ZAi2026
    {
        void ReviewCommittedAssaults()
        {
            if (level < ZBotDifficulty.Skilled) return;
            foreach (var unit in units)
            {
                if (planned.Contains(unit.Id) || !unit.CanOverwriteWP() || unit.Waypoints.Count == 0) continue;
                var order = unit.Waypoints[0];
                if (order.mode != WpMode.EnterFort) continue;
                var fort = world.Get(order.refId);
                if (fort == null || !sight.CanSee(fort.CenterX, fort.CenterY, false)) continue;
                double arrival = SalvageTravel(unit, order.x, order.y);
                if (arrival <= homeThreat.Deadline - 2 || !homeThreatened)
                {
                    if (level != ZBotDifficulty.Zod && arrival <= 2 ||
                        CanSurviveFortApproach(unit, fort, order.x, order.y, arrival, .9)) continue;
                }
                if (orders.Stop(unit, fort)) planned.Add(unit.Id);
            }
        }

        bool CanSurviveFortApproach(ZObject unit, ZObject fort, int x, int y, double arrival, double limit = .7,
            ZObject suppressed = null)
        {
            if (double.IsInfinity(arrival)) return false;
            double duration = Math.Max(arrival, Math.Min(arrival * 1.65, SalvageTravel(unit, x, y)));
            double damage = FortWeaponExposure(unit, fort, x, y, duration);
            foreach (var guard in enemies)
            {
                if (guard == suppressed || !guard.IsUnit || !world.AreAllied(guard.Owner, fort.Owner) ||
                    !guard.CanAttackObject(unit)) continue;
                double exposure = 0;
                double range = guard.RangeTo(unit);
                double intercept = 0;
                if (level == ZBotDifficulty.Zod && guard.IsMobile &&
                    contacts.TryGetValue(guard.Id, out var contact) && ZAiGeometry.DistanceSquared(guard, x, y) < 450L * 450)
                {
                    double gap = Math.Max(1, Math.Sqrt(ZAiGeometry.DistanceSquared(guard, x, y)));
                    double closing = ((x - contact.X) * contact.Vx + (y - contact.Y) * contact.Vy) / gap;
                    intercept = Math.Clamp(closing, 0, guard.MoveSpeed) * Math.Min(duration, 5);
                }
                for (int step = 1; step <= 6; step++)
                {
                    int px = unit.CenterX + (x - unit.CenterX) * step / 6;
                    int py = unit.CenterY + (y - unit.CenterY) * step / 6;
                    double reach = range + intercept * step / 6;
                    if (ZAiGeometry.DistanceSquared(guard, px, py) <= reach * reach &&
                        (!guard.LosActive || world.Sight.Clear(guard.CenterX, guard.CenterY, world.Sight.ExemptOf(guard), px, py, 0)))
                        exposure += Math.Max(.15, duration / 6);
                }
                if (exposure == 0) continue;
                double shots = Math.Max(1, exposure / Math.Max(.25, guard.AttackSpeed));
                if (guard.AttackObject != null && guard.AttackObject != unit &&
                    world.AreAllied(team, guard.AttackObject.Owner)) shots *= .75;
                damage += ZAiCombat.Firepower(guard) * Math.Max(.25, guard.AttackSpeed) * shots;
                if (damage > unit.Health * limit) return false;
            }
            return damage <= unit.Health * limit;
        }

        double FortWeaponExposure(ZObject unit, ZObject fort, int x, int y, double duration)
        {
            if (!world.FortGunEnabled) return 0;
            bool observed = sight.CanSee(fort.CenterX, fort.CenterY);
            if (observed && fort.FortGunDestroyed) return 0;
            var shell = world.S.Unit("howitzer");
            if (shell == null || shell.Damage <= 0) return 0;
            bool mortar = world.FortMortarEnabled;
            double reload = mortar ? ZObject.FortMortarReload : Math.Max(.1, shell.attack_speed);
            double sinceShot = observed && fort.FortGunLastShot >= 0
                ? world.Time - fort.FortGunLastShot : double.PositiveInfinity;
            double ready = Math.Max(0, reload - sinceShot);
            int range = ZObject.FortGunRange(shell);
            double damage = 0;
            if (mortar && sinceShot >= 0 && sinceShot < 5)
            {
                double flight = ZObject.FortMortarFlight(Math.Sqrt(ZAiGeometry.DistanceSquared(fort, fort.FortGunAimX, fort.FortGunAimY)));
                if (sinceShot < flight)
                {
                    double step = Math.Clamp((flight - sinceShot) / Math.Max(.1, duration), 0, 1);
                    double dx = unit.CenterX + (x - unit.CenterX) * step - fort.FortGunAimX;
                    double dy = unit.CenterY + (y - unit.CenterY) * step - fort.FortGunAimY;
                    int splash = shell.attack_damage_radius + ZObject.FortGunSplashBonusPx + 16;
                    if (dx * dx + dy * dy < (long)splash * splash) damage += shell.Damage;
                }
            }
            for (int step = 0; step <= 8; step++)
            {
                double time = duration * step / 8;
                if (time < ready) continue;
                int px = unit.CenterX + (x - unit.CenterX) * step / 8;
                int py = unit.CenterY + (y - unit.CenterY) * step / 8;
                if (ZAiGeometry.DistanceSquared(fort, px, py) > (long)range * range || !fort.FortGunCanReach(px, py)) continue;
                damage += shell.Damage * (mortar && duration > 0 && (x != unit.CenterX || y != unit.CenterY) ? .65 : 1);
                ready = time + reload;
            }
            return damage;
        }

        bool TrySuppressFortGuard(ZObject unit, ZObject fort, int x, int y)
        {
            if (level < ZBotDifficulty.Skilled || !unit.HasExplosives()) return false;
            ZObject target = null;
            double best = 0;
            foreach (var guard in enemies)
            {
                if (guard.Kind != ZKind.Cannon || !world.AreAllied(guard.Owner, fort.Owner) ||
                    !GuardsGate(guard, fort, x, y) || !unit.CanAttackObject(guard) ||
                    !unit.WithinAttackRadius(guard) || !SafeShot(unit, guard)) continue;
                double score = Engagement(unit, guard, assessDuel: false);
                if (score <= Math.Max(1, best)) continue;
                best = score;
                target = guard;
            }
            return target != null && Issue(unit, target, WpMode.Attack, reason: "Suppress fort turret");
        }
    }
}

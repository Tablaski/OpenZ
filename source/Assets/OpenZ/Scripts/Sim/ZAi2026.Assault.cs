using System;
using System.Collections.Generic;

namespace OpenZ.Sim
{
    internal sealed partial class ZAi2026
    {
        bool WinningEndgame { get; set; }
        double friendlyFieldPower, hostileFieldPower;
        readonly List<(ZObject Unit, double Arrival)> fortRushColumn = new();
        readonly HashSet<int> approvedFortRush = new();
        readonly HashSet<int> stagedFortRush = new();
        ZObject fortRushTarget;
        double fortRushUntil, nextFortRushLaunch, nextFortRushReview, nextFortRushBoost;
        int fortRushStageX, fortRushStageY;

        void AssessWinningEndgame()
        {
            double own = 0, enemy = 0;
            int owned = 0, outside = 0;
            foreach (var unit in allies)
                if (unit.IsMobile && unit.CanAttack()) own += ZAiCombat.Power(unit);
            foreach (var unit in enemies)
                if (unit.IsMobile && unit.CanAttack()) enemy += ZAiCombat.Power(unit);
            double remembered = 0;
            foreach (var contact in contacts.Values)
                if (contact.Mobile)
                    remembered += contact.Power * Math.Max(0, 1 - (world.Time - contact.SeenAt) / tuning.Memory);
            friendlyFieldPower = own;
            hostileFieldPower = Math.Max(enemy, remembered);
            foreach (var flag in world.Flags)
                if (world.AreAllied(team, flag.Owner)) owned++;
                else outside++;
            // Fort territories have no capturable flag. An opposing fort alone is a valid territorial end state.
            bool onlyEnemyForts = outside == 0 && enemies.Exists(unit => unit.IsFort);
            bool dominant = onlyEnemyForts || outside <= 2 && owned >= 2 && owned >= 2 * outside - 1;
            bool overwhelming = own >= Math.Max(onlyEnemyForts ? 1 : 30,
                hostileFieldPower * (sight.HasLimitedInformation ? 3 : 2.25));
            WinningEndgame = (!InitialRush || onlyEnemyForts) && overwhelming &&
                (dominant || !sight.HasLimitedInformation && hostileFieldPower == 0 && observedOpposition <= 3);
        }

        bool CanOrderFortEntry(ZObject unit, ZObject fort)
        {
            if (!fort.CanEnterFort(team) || !fort.GetCreationMovePoint(out int x, out int y) ||
                !fort.GetCreationPoint(out int insideX, out int insideY) || !sight.CanSee(x, y)) return false;
            bool uncovered = !HasOperationalFortGun(fort) && !HasMountedFortTurret(fort);
            bool approvedColumn = fort == fortRushTarget && world.Time < fortRushUntil && approvedFortRush.Contains(unit.Id);
            if (!AfterOpening)
            {
                if (WinningEndgame) return uncovered && !GateIsDefended(fort, x, y);
                if (approvedColumn) return true;
            }
            double arrival = SalvageTravel(unit, x, y, boarding: true, before: Math.Min(24, fortResponseDeadline));
            double inside = Math.Sqrt((double)(insideX - x) * (insideX - x) + (double)(insideY - y) * (insideY - y));
            double untilEntry = arrival + inside / Math.Max(1, unit.AiTravelSpeed);
            if (untilEntry >= fortResponseDeadline) return false;
            if (WinningEndgame)
                return uncovered && !GateIsDefended(fort, x, y);
            if (approvedColumn) return true;
            bool adjacent = ZAiGeometry.DistanceSquared(unit, x, y) <= 64L * 64;
            if (!double.IsFinite(untilEntry) || !adjacent && !uncovered)
                return false;
            if (sight.HasLimitedInformation && !sight.CanSee(x, y, mobile: true)) return false;
            return EarliestFortIntervention(unit, fort, x, y, insideX, insideY, untilEntry) > untilEntry;
        }

        bool HasOperationalFortGun(ZObject fort) => world.FortGunEnabled && !fort.FortGunDestroyed;

        bool HasMountedFortTurret(ZObject fort)
        {
            if (fort.FortDefenderMan is ZObject roof && Alive(roof) && enemies.Contains(roof)) return true;
            foreach (var gun in enemies)
                if (gun.IsTowerGun && gun.Owner == fort.Owner && gun.LocX - fort.LocX is 16 or 112 &&
                    gun.LocY - fort.LocY is 0 or 48) return true;
            return false;
        }

        double EarliestFortIntervention(ZObject unit, ZObject fort, int x, int y, int insideX, int insideY, double duration)
        {
            double earliest = FortWeaponExposure(unit, fort, x, y, duration) > 0 ||
                HasOperationalFortGun(fort) && fort.FortGunCanReach(insideX, insideY) ? 0 : double.PositiveInfinity;
            foreach (var guard in enemies)
            {
                if (!world.AreAllied(fort.Owner, guard.Owner) || !guard.CanAttackObject(unit)) continue;
                double gap = Math.Min(DistanceToLeg(guard, unit.CenterX, unit.CenterY, x, y),
                    DistanceToLeg(guard, x, y, insideX, insideY)) - guard.RangeTo(unit);
                double time = gap <= 0 ? 0 : guard.CanMove && !guard.Stunned ? gap / Math.Max(1, guard.AiTravelSpeed) :
                    double.PositiveInfinity;
                earliest = Math.Min(earliest, Math.Max(time, guard.AiWeaponWait));
            }
            return earliest;
        }

        static double DistanceToLeg(ZObject unit, int x, int y, int endX, int endY)
        {
            double dx = endX - x, dy = endY - y;
            double ox = unit.CenterX - x, oy = unit.CenterY - y;
            double along = Math.Clamp((ox * dx + oy * dy) / Math.Max(1, dx * dx + dy * dy), 0, 1);
            double px = ox - along * dx, py = oy - along * dy;
            return Math.Sqrt(px * px + py * py);
        }

        void TakeImmediateFortOpening()
        {
            if (!AfterOpening && level != ZBotDifficulty.Zod) return;
            foreach (var fort in enemies)
            {
                if (!fort.IsFort || !fort.GetCreationMovePoint(out int x, out int y)) continue;
                ZObject entrant = null;
                double quickest = Math.Min(tuning.CaptureHorizon, fortResponseDeadline);
                if (AfterOpening && units.Exists(unit => SalvageOrder(unit, fort, WpMode.EnterFort))) continue;
                foreach (var unit in units)
                {
                    if (!CanPlanUnit(unit) || !unit.CanMove || unit == sortieCrew) continue;
                    if (!AfterOpening)
                    {
                        if (ZAiGeometry.DistanceSquared(unit, x, y) <= 64L * 64 &&
                            !SalvageOrder(unit, fort, WpMode.EnterFort) && CanOrderFortEntry(unit, fort) &&
                            Issue(unit, fort, WpMode.EnterFort, urgent: true, reason: "Enter the uncovered fort immediately")) return;
                        continue;
                    }
                    double eta = SalvageTravel(unit, x, y, boarding: true, before: quickest);
                    if (eta >= quickest || !CanOrderFortEntry(unit, fort)) continue;
                    entrant = unit;
                    quickest = eta;
                }
                if (entrant != null)
                    Issue(entrant, fort, WpMode.EnterFort, urgent: true, reason: "Enter the uncovered fort immediately");
            }
        }

        void PlanFortRush()
        {
            if (level != ZBotDifficulty.Zod || WinningEndgame || EmergencyAtHome) return;
            if (fortRushTarget == null || !Alive(fortRushTarget) || world.Time >= fortRushUntil)
            {
                approvedFortRush.Clear();
                stagedFortRush.Clear();
                fortRushTarget = null;
                if (world.Time < nextFortRushReview) return;
                nextFortRushReview = world.Time + 1.5;
                foreach (var fort in enemies)
                {
                    if (!fort.IsFort || !fort.CanEnterFort(team) || (!HasMountedFortTurret(fort) && !HasOperationalFortGun(fort)) ||
                        CountEntranceMissiles(fort) >= 2 || !fort.GetCreationMovePoint(out int gateX, out int gateY) ||
                        !sight.CanSee(gateX, gateY, mobile: true)) continue;
                    if (!ForecastFortRush(fort, gateX, gateY)) continue;
                    fortRushTarget = fort;
                    fortRushUntil = world.Time + 16;
                    nextFortRushLaunch = world.Time;
                    foreach (var entry in fortRushColumn) approvedFortRush.Add(entry.Unit.Id);
                    break;
                }
            }
            if (fortRushTarget == null) return;
            int ready = 0, alreadyEntering = 0;
            foreach (var entry in fortRushColumn)
            {
                var unit = entry.Unit;
                if (!Alive(unit) || unit.Owner != team) continue;
                if (SalvageOrder(unit, fortRushTarget, WpMode.EnterFort)) { alreadyEntering++; continue; }
                if (ZAiGeometry.DistanceSquared(unit, fortRushStageX, fortRushStageY) <= 68L * 68)
                {
                    if (!stagedFortRush.Contains(unit.Id)) ready++;
                    continue;
                }
                if (alreadyEntering == 0 && !stagedFortRush.Contains(unit.Id) && CanPlanUnit(unit) &&
                    (unit.Waypoints.Count == 0 || unit.Waypoints[0].mode != WpMode.ForceMove))
                    orders.Send(unit, new ZWaypoint { mode = WpMode.ForceMove, refId = -1,
                        x = fortRushStageX, y = fortRushStageY }, reason: "Form a column for the fort rush");
            }
            if (ready + stagedFortRush.Count < 2 || world.Time < nextFortRushLaunch) return;
            foreach (var entry in fortRushColumn)
            {
                var unit = entry.Unit;
                if (!Alive(unit) || unit.Owner != team || !CanPlanUnit(unit) ||
                    stagedFortRush.Contains(unit.Id) ||
                    ZAiGeometry.DistanceSquared(unit, fortRushStageX, fortRushStageY) > 68L * 68) continue;
                if (Issue(unit, fortRushTarget, WpMode.EnterFort, urgent: true, reason: "Enter in the approved fort rush column"))
                {
                    stagedFortRush.Add(unit.Id);
                    if (fortRushTarget.GetCreationMovePoint(out int x, out int y)) unit.AttemptStartRun(x, y);
                    nextFortRushLaunch = world.Time + .8;
                }
                break;
            }
        }

        void RefreshFortRushBoost()
        {
            if (fortRushTarget == null || !Alive(fortRushTarget) || world.Time >= fortRushUntil ||
                world.Time < nextFortRushBoost || EmergencyAtHome) return;
            nextFortRushBoost = world.Time + .6;
            foreach (var entry in fortRushColumn)
            {
                var unit = entry.Unit;
                if (Alive(unit) && unit.Owner == team && stagedFortRush.Contains(unit.Id) &&
                    SalvageOrder(unit, fortRushTarget, WpMode.EnterFort) && !unit.IsRunning)
                    unit.AttemptStartRun();
            }
        }

        bool CanBombardFortFrom(ZObject unit, ZObject fort, int x, int y)
        {
            if (!WinningEndgame && friendlyFieldPower < hostileFieldPower) return false;
            bool centralGun = HasOperationalFortGun(fort) && world.S.Unit("howitzer") is { Damage: > 0 };
            if (!centralGun && !HasMountedFortTurret(fort)) return true;
            int centralRange = centralGun ? ZObject.FortGunRange(world.S.Unit("howitzer")) + 4 : 0;
            int sx = unit.CenterX, sy = unit.CenterY;
            if (sx == x && sy == y) return FortFireClear(sx, sy, x, y);
            using var grid = world.Path.Kind(world.GridKindOf(unit));
            if (world.Path.DirectPathPossible(sx, sy, x, y, unit.IsRobot, false)) return FortFireClear(sx, sy, x, y);
            var path = world.Path.PreviewDetour(sx, sy, x, y, unit.IsRobot);
            if (path == null || path.Count == 0) return false;
            foreach (var point in path)
            {
                if (!FortFireClear(sx, sy, point.X, point.Y)) return false;
                (sx, sy) = (point.X, point.Y);
            }
            return FortFireClear(sx, sy, x, y);

            bool FortFireClear(int fromX, int fromY, int toX, int toY)
            {
                int steps = Math.Max(1, (int)Math.Ceiling(Math.Sqrt(
                    (double)(toX - fromX) * (toX - fromX) + (double)(toY - fromY) * (toY - fromY)) / 8));
                foreach (var gun in enemies)
                {
                    if (!gun.IsTowerGun || !world.AreAllied(gun.Owner, fort.Owner) || !gun.CanAttackObject(unit)) continue;
                    double range = gun.RangeTo(unit) + 4;
                    for (int step = 0; step <= steps; step++)
                    {
                        int px = fromX + (toX - fromX) * step / steps, py = fromY + (toY - fromY) * step / steps;
                        if (ZAiGeometry.DistanceSquared(gun, px, py) <= range * range &&
                            (!gun.LosActive || world.Sight.Clear(gun.CenterX, gun.CenterY, world.Sight.ExemptOf(gun), px, py, 0)))
                            return false;
                    }
                }
                if (centralGun)
                    for (int step = 0; step <= steps; step++)
                    {
                        int px = fromX + (toX - fromX) * step / steps, py = fromY + (toY - fromY) * step / steps;
                        if (ZAiGeometry.DistanceSquared(fort, px, py) <= (long)centralRange * centralRange &&
                            fort.FortGunCanReach(px, py)) return false;
                    }
                return true;
            }
        }

        bool ForecastFortRush(ZObject fort, int x, int y)
        {
            fortRushColumn.Clear();
            if (!fort.GetCreationPoint(out int insideX, out int insideY)) return false;
            foreach (var unit in units)
            {
                if (!CanPlanUnit(unit) || !unit.IsRobot || unit.AiTravelSpeed < 16 || unit.Health < unit.MaxHealth * .7 ||
                    ZAiGeometry.DistanceSquared(unit, x, y) > 220L * 220 ||
                    ThreatAlongMove(unit, x, y, includeFixed: false) != null) continue;
                using var grid = world.Path.Kind(world.GridKindOf(unit));
                if (!world.Path.DirectPathPossible(unit.CenterX, unit.CenterY, x, y, true, false)) continue;
                double eta = SalvageTravel(unit, x, y, boarding: true, before: 8);
                if (double.IsFinite(eta) && eta < 8) fortRushColumn.Add((unit, eta));
            }
            if (fortRushColumn.Count < 2) return false;
            fortRushColumn.Sort((a, b) => a.Arrival != b.Arrival
                ? a.Arrival.CompareTo(b.Arrival) : a.Unit.Id.CompareTo(b.Unit.Id));
            if (fortRushColumn.Count > 4) fortRushColumn.RemoveRange(4, fortRushColumn.Count - 4);
            if (fortRushColumn[^1].Arrival - fortRushColumn[0].Arrival > 3) return false;
            var anchor = fortRushColumn[^1].Unit;
            (fortRushStageX, fortRushStageY) = (anchor.CenterX, anchor.CenterY);
            foreach (var entry in fortRushColumn)
                if (SalvageTravel(entry.Unit, fortRushStageX, fortRushStageY, before: 4) >= 4) return false;
            int successes = 0;
            Span<double> damage = stackalloc double[4];
            Span<double> finishes = stackalloc double[4];
            for (int sample = 0; sample < 10; sample++)
            {
                for (int i = 0; i < fortRushColumn.Count; i++)
                {
                    var (unit, travel) = fortRushColumn[i];
                    double formation = Math.Max(0, fortRushColumn[^1].Arrival - travel);
                    finishes[i] = i * .8 + travel + formation + 80 / Math.Max(1, unit.AiTravelSpeed);
                    damage[i] = FortWeaponExposure(unit, fort, x, y, finishes[i]);
                }
                foreach (var gun in enemies)
                {
                    if (!world.AreAllied(gun.Owner, fort.Owner) || !gun.CanAttack() || gun.IsMobile) continue;
                    double reload = Math.Max(.25, gun.ReloadSeconds);
                    double nextShot = gun.AiWeaponWait + sample * reload / 10;
                    for (double time = nextShot; time <= 16; time += .2)
                    {
                        if (time < nextShot) continue;
                        for (int i = 0; i < fortRushColumn.Count; i++)
                        {
                            var unit = fortRushColumn[i].Unit;
                            if (time > finishes[i] || damage[i] >= unit.Health || !gun.CanAttackObject(unit)) continue;
                            double fraction = Math.Clamp((time - i * .8) / Math.Max(.1, finishes[i] - i * .8), 0, 1);
                            var (px, py) = Position(fraction);
                            int range = gun.RangeTo(unit);
                            if (ZAiGeometry.DistanceSquared(gun, px, py) > (long)range * range ||
                                gun.LosActive && !world.Sight.Clear(gun.CenterX, gun.CenterY, world.Sight.ExemptOf(gun), px, py, 0)) continue;
                            damage[i] += gun.Damage;
                            if (gun.DamageRadius > 0)
                                for (int j = 0; j < fortRushColumn.Count; j++)
                                {
                                    if (j == i || time > finishes[j]) continue;
                                    var (otherX, otherY) = Position(Math.Clamp((time - j * .8) /
                                        Math.Max(.1, finishes[j] - j * .8), 0, 1));
                                    double dx = otherX - px, dy = otherY - py;
                                    if (dx * dx + dy * dy <= (long)gun.DamageRadius * gun.DamageRadius)
                                        damage[j] += gun.Damage;
                                }
                            nextShot = time + reload;
                            break;
                        }
                    }
                }
                for (int i = 0; i < fortRushColumn.Count; i++)
                    if (damage[i] < fortRushColumn[i].Unit.Health) { successes++; break; }
            }
            return successes >= 6;

            (int X, int Y) Position(double fraction) => fraction < .8
                ? Interpolate(fortRushStageX, fortRushStageY, x, y, fraction / .8)
                : Interpolate(x, y, insideX, insideY, (fraction - .8) / .2);

            static (int X, int Y) Interpolate(int sx, int sy, int tx, int ty, double fraction) =>
                (sx + (int)((tx - sx) * fraction), sy + (int)((ty - sy) * fraction));
        }

        void ReviewCommittedAssaults()
        {
            foreach (var unit in units)
            {
                if (orders.IsReserved(unit.Id) || !unit.CanOverwriteWP() || unit.Waypoints.Count == 0) continue;
                var order = unit.Waypoints[0];
                if (order.mode != WpMode.EnterFort) continue;
                var fort = world.Get(order.refId);
                if (fort == null || !sight.CanSee(fort.CenterX, fort.CenterY, false)) continue;
                if (!CanOrderFortEntry(unit, fort))
                {
                    if (orders.Stop(unit, fort) && !AfterOpening) orders.Reserve(unit.Id);
                    continue;
                }
                if (!AfterOpening)
                {
                    if (!EmergencyAtHome && fort == fortRushTarget && world.Time < fortRushUntil && stagedFortRush.Contains(unit.Id))
                        continue;
                    double arrival = SalvageTravel(unit, order.x, order.y);
                    if ((arrival <= homeThreat.Deadline - 2 || !homeThreatened) &&
                        (level != ZBotDifficulty.Zod && arrival <= 2 ||
                        CanSurviveFortApproach(unit, fort, order.x, order.y, arrival, .9))) continue;
                    if (orders.Stop(unit, fort)) orders.Reserve(unit.Id);
                    continue;
                }
                orders.Reserve(unit.Id);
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

using System;
using System.Collections.Generic;
using OpenZ.Multiplayer;

namespace OpenZ.Sim
{
    internal sealed partial class ZAi2026
    {
        readonly Dictionary<int, (int Target, double Time)> flanks = new Dictionary<int, (int, double)>();
        readonly Dictionary<int, (int Tank, int Partner, int X, int Y, double Until)> driverFlanks = new();

        readonly List<(ZObject Unit, ZWaypoint Order, double Score)> defenseCandidates =
            new List<(ZObject Unit, ZWaypoint Order, double Score)>();
        readonly Dictionary<int, (ZWaypoint Order, double Until)> defenseCommitments = new();
        ZObject bridgeShooter, preparedBridge;
        double bridgeShotBefore, bridgePlanExpires;
        ZObject sortieCrew, sortieCannon, sortieFlag, diversionUnit;
        double nextSortie = 120, sortieDeadline;

        void ChooseInfrastructureDefense()
        {
            int activeRadars = 0;
            if (world.EffectiveRadarLoss != RadarLossRule.Off)
                foreach (var o in infrastructure) if (o.ProvidesRadarTo(team)) activeRadars++;
            double priority = 0;
            foreach (var site in infrastructure)
            {
                bool radarWorthDefending = activeRadars == 1 && site.ProvidesRadarTo(team);
                bool repairWorthDefending = site.Type == "repair" && site.CanRepairUnit(team) && site.RepairingUnit &&
                    AllowsTactic(Tactic.DefendRepair, site.Id);
                if (!radarWorthDefending && !repairWorthDefending) continue;

                var threat = ZAiTeamPlay.FortThreat(site, enemies);
                if (threat.Enemy == null || threat.Urgency <= priority ||
                    ZAiGeometry.DistanceSquared(threat.Enemy, site.CenterX, site.CenterY) > 160L * 160) continue;
                if (site.Owner != team && Occasion(site.Id, threat.Enemy.Id, 12) >= tuning.Help) continue;
                priority = threat.Urgency;
                defenseFort = site;
                defenseThreat = threat.Enemy;
            }
        }

        void RespondToDefense()
        {
            if (defenseThreat == null || defenseFort == home || AfterOpening && defenseFort.IsFort && !ZAiTeamPlay.OrderThreatensFort(defenseThreat, defenseFort))
            {
                respondingTo = null;
                defenseCommitments.Clear();
                return;
            }
            bool fort = defenseFort.IsFort;
            if (fort && !HasConfirmedDefenseThreat(defenseFort)) return;
            bool emergency = EmergencyAtHome || fort &&
                (defenseThreat.AttackObject == defenseFort ||
                    !sight.HasLimitedInformation && SalvageOrder(defenseThreat, defenseFort, WpMode.EnterFort));
            if (respondingTo != defenseFort)
            {
                respondingTo = defenseFort;
                respondAt = world.Time + (fort ? tuning.FortReaction : 0);
                defenseCommitments.Clear();
            }
            if (world.Time + 1e-6 < respondAt) return;

            int gateX = defenseFort.CenterX, gateY = defenseFort.CenterY;
            if (fort && defenseFort.GetCreationMovePoint(out int entranceX, out int entranceY))
            {
                gateX = entranceX;
                gateY = entranceY;
            }
            if (fort && level == ZBotDifficulty.Zod && !emergency &&
                TurretsCanStopIncursion(gateX, gateY)) return;
            defenseCandidates.Clear();
            foreach (var unit in units)
            {
                if (unit == sortieCrew || !CanPlanUnit(unit) || !unit.CanAttackObject(defenseThreat) || ZAiGeometry.DistanceSquared(unit, gateX, gateY) > 600L * 600 ||
                    !teamPlay.CanRelease(unit, home, defenseFort, homeThreatened) ||
                    HasMissionOtherThanCombat(unit)) continue;

                if (!TryDefenseOrder(unit, fort, gateX, gateY, out var order, out double eta)) continue;
                if (level == ZBotDifficulty.Zod && fort)
                    KeepEffectiveDefense(unit, gateX, gateY, ref order, ref eta);
                if (!emergency && HasCoordinatedOrder(unit) && !MaintainsDefense(unit, order)) continue;
                if (fort && level >= ZBotDifficulty.Skilled && !emergency &&
                    order.mode == WpMode.Move && unit.AttackObject == defenseThreat &&
                    unit.WithinAttackRadius(defenseThreat) && SafeShot(unit, defenseThreat) &&
                    !ShouldWithdraw(unit, defenseThreat))
                {
                    order = new ZWaypoint { mode = WpMode.Attack, refId = defenseThreat.Id,
                        x = defenseThreat.CenterX, y = defenseThreat.CenterY, attackTo = true };
                    eta = unit.AiWeaponWait;
                }
                // Lower profiles can overestimate the usefulness of a slower defender.
                double error = (fort ? tuning.FortRankingError : 0) * Occasion(unit.Id, defenseFort.Id, 31);
                double score = eta * (1 + error) + error * 4 - (MaintainsDefense(unit, order) ? .75 : 0);
                defenseCandidates.Add((unit, order, score));
            }
            defenseCandidates.Sort((a, b) =>
            {
                int order = a.Score.CompareTo(b.Score);
                return order != 0 ? order : a.Unit.Id.CompareTo(b.Unit.Id);
            });
            int committed = 0;
            bool standbyAssigned = false;
            foreach (var candidate in defenseCandidates)
            {
                var unit = candidate.Unit;
                var order = candidate.Order;
                bool standby = fort && level == ZBotDifficulty.Zod && !emergency && order.mode == WpMode.Move;
                if (standby && standbyAssigned) continue;
                if (!MaintainsDefense(unit, order))
                {
                    if (!orders.Send(unit, order, urgent: fort,
                        reason: fort ? "Defend fort approach" : nameof(RespondToDefense),
                        objective: fort ? defenseFort : null, guard: fort)) continue;
                    if (level == ZBotDifficulty.Zod && fort)
                        defenseCommitments[unit.Id] = (order, world.Time + 1.5);
                }
                else if (fort)
                {
                    orders.RetainFortGuard(unit, defenseFort, order);
                    if (formationOf.TryGetValue(unit, out var formation)) RefreshFormationPace(formation);
                }
                orders.Reserve(unit.Id);
                withdrawals.Remove(unit.Id);
                standbyAssigned |= standby;
                if (++committed >= defenseCommitment) break;
            }
        }

        bool TurretsCanStopIncursion(int gateX, int gateY)
        {
            const double deadline = 5;
            if (defenseThreat.AttackObject == defenseFort) return false;
            double damage = 0;
            foreach (var cannon in allies)
            {
                if (cannon.Kind != ZKind.Cannon || cannon.Stunned || !cannon.CanAttackObject(defenseThreat) ||
                    !cannon.WithinAttackRadius(defenseThreat) || !CannonProvidesCoverage(cannon, gateX, gateY) ||
                    !SafeShot(cannon, defenseThreat) ||
                    cannon.AttackObject != null && cannon.AttackObject != defenseThreat) continue;
                double hit = cannon.AiWeaponWait + (cannon.DamageIsMissile ?
                    ZAiGeometry.Distance(cannon, defenseThreat) / Math.Max(1, cannon.MissileSpeed) : 0);
                damage += ReliefDamage(cannon, defenseThreat, hit, ExpectedCombatFirepower(cannon, defenseThreat), deadline);
                if (damage >= defenseThreat.Health * SupportDamageMargin) return true;
            }
            return false;
        }

        void KeepEffectiveDefense(ZObject unit, int gateX, int gateY, ref ZWaypoint order, ref double eta)
        {
            if (!defenseCommitments.TryGetValue(unit.Id, out var previous) || MaintainsDefense(unit, order) ||
                !MaintainsDefense(unit, previous.Order)) return;

            bool immediateStop = order.mode == WpMode.Attack && unit.WithinAttackRadius(defenseThreat) &&
                unit.AiWeaponWait <= .5 && unit.Damage >= defenseThreat.Health;
            if (immediateStop) return;

            var old = previous.Order;
            double before;
            if (old.mode == WpMode.Attack)
            {
                var target = world.Get(old.refId);
                if (target == null || !enemies.Contains(target) || !unit.CanAttackObject(target) ||
                    !SafeShot(unit, target) || target != defenseThreat &&
                        ZAiGeometry.DistanceSquared(target, gateX, gateY) > 160L * 160) return;
                before = TimeToFire(unit, target, Math.Max(eta + 1.5, 3));
            }
            else
            {
                before = MaintainsDefense(unit, old) && unit.Waypoints.Count == 0 ? 0 :
                    SalvageTravel(unit, old.x, old.y);
                if (ZAiGeometry.DistanceSquared(defenseThreat, gateX, gateY) > 100L * 100 &&
                    !unit.InPlannedReach(defenseThreat, old.x, old.y, unit.RangeTo(defenseThreat)))
                    before += 1;
            }
            double tolerance = world.Time < previous.Until ? 1.5 : .6;
            if (double.IsInfinity(before) || before > eta + tolerance) return;
            order = old;
            eta = before;
        }

        bool TryDefenseOrder(ZObject unit, bool fort, int gateX, int gateY, out ZWaypoint order, out double eta)
        {
            order = ZWaypoint.Cleared;
            bool inRange = unit.WithinAttackRadius(defenseThreat);
            if (SafeShot(unit, defenseThreat) &&
                (fort && inRange ||
                    !UnsupportedRobotChase(unit, defenseThreat) &&
                    (Occasion(unit.Id, defenseThreat.Id, 21) >= tuning.DefenseCheckChance ||
                        CanCommitAttack(unit, defenseThreat)) &&
                    (inRange || Reachable(unit, defenseThreat.CenterX, defenseThreat.CenterY, 6))))
            {
                order = new ZWaypoint { mode = WpMode.Attack, refId = defenseThreat.Id,
                    x = defenseThreat.CenterX, y = defenseThreat.CenterY, attackTo = true };
                eta = TimeToFire(unit, defenseThreat, double.PositiveInfinity);
                if (double.IsFinite(eta)) return true;
            }

            eta = double.PositiveInfinity;
            if (!fort) return false;
            if (defenseThreat.AttackObject == defenseFort &&
                ZAiGeometry.DistanceSquared(defenseThreat, gateX, gateY) > 96L * 96)
            {
                int cornerX = defenseFort.LocX + (defenseThreat.CenterX < defenseFort.CenterX ? 0 : defenseFort.WidthPix);
                int cornerY = defenseFort.LocY + (defenseThreat.CenterY < defenseFort.CenterY ? 0 : defenseFort.HeightPix);
                if (TryCornerPost(unit, defenseFort, cornerX, cornerY, out int postX, out int postY))
                {
                    order = ZWaypoint.Move(postX, postY);
                    eta = SalvageTravel(unit, postX, postY) + unit.AiWeaponWait;
                    if (double.IsFinite(eta)) return true;
                }
            }
            // Cover the approach from the side of the gate, where defenders can fire without pursuing.
            double dx = gateX - defenseFort.CenterX, dy = gateY - defenseFort.CenterY;
            double length = Math.Sqrt(dx * dx + dy * dy);
            if (length < 1) return false;
            int side = (unit.CenterX - gateX) * -dy + (unit.CenterY - gateY) * dx < 0 ? -1 : 1;
            for (int i = 0; i < 3; i++)
            {
                int offset = i == 2 ? 0 : (i == 0 ? side : -side) * 32;
                int x = gateX + (int)((dx * 20 - dy * offset) / length);
                int y = gateY + (int)((dy * 20 + dx * offset) / length);
                eta = SalvageTravel(unit, x, y) + unit.AiWeaponWait;
                if (!double.IsFinite(eta)) continue;
                order = ZWaypoint.Move(x, y);
                return true;
            }
            return false;
        }

        static bool MaintainsDefense(ZObject unit, ZWaypoint order)
        {
            if (unit.Waypoints.Count == 0)
                return order.mode == WpMode.Move &&
                    ZAiGeometry.DistanceSquared(unit, order.x, order.y) <= 20L * 20;
            var current = unit.Waypoints[0];
            return current.mode == order.mode && current.refId == order.refId &&
                (order.refId >= 0 || current.x == order.x && current.y == order.y);
        }

        bool TrySupportFront(ZObject unit)
        {
            if (supportFront.Enemy == null || unit.Waypoints.Count != 0 ||
                !teamPlay.CanRelease(unit, home, supportFront.Fort, homeThreatened) ||
                !unit.CanAttackObject(supportFront.Enemy) || !SafeShot(unit, supportFront.Enemy)) return false;
            int limit = level == ZBotDifficulty.Alright ? 320 : 430;
            var enemy = supportFront.Enemy;
            if (ZAiGeometry.DistanceSquared(unit, enemy.CenterX, enemy.CenterY) > (long)limit * limit ||
                !Reachable(unit, enemy.CenterX, enemy.CenterY, 5)) return false;
            double exchange = ZAiCombat.Exchange(unit, enemy, level >= ZBotDifficulty.Skilled) * LocalSupport(unit, enemy);
            if (exchange < .9 || !CanCommitAttack(unit, enemy, exchange)) return false;
            return TryCrossfire(unit, enemy) || Issue(unit, enemy, WpMode.Attack);
        }

        bool TryCrossfire(ZObject unit, ZObject enemy)
        {
            if (IsFortGuard(unit)) return false;
            if (IsRobotAgainstTank(unit, enemy)) return TryDriverCrossfire(unit, enemy);
            if (!AllowsTactic(Tactic.Crossfire, unit.Id, enemy.Id) || unit.Waypoints.Count != 0 || unit.MoveSpeed < 12 ||
                flanks.TryGetValue(unit.Id, out var last) && last.Target == enemy.Id && world.Time - last.Time < 25) return false;
            ZObject engaged = null;
            foreach (var ally in allies)
                if (ally != unit && !IsFortGuard(ally) && ally.AttackObject == enemy) { engaged = ally; break; }
            if (engaged == null) return false;

            double dx = enemy.CenterX - unit.CenterX, dy = enemy.CenterY - unit.CenterY;
            double distance = Math.Max(1, Math.Sqrt(dx * dx + dy * dy));
            double step = Math.Min(96, distance / 2), side = (unit.Id % 2 == 0 ? 1 : -1) * Math.Min(110, unit.AttackRadius * .7);
            int x = unit.CenterX + (int)((dx * step - dy * side) / distance);
            int y = unit.CenterY + (int)((dy * step + dx * side) / distance);
            if (ZAiGeometry.DistanceSquared(enemy, x, y) < (long)enemy.AttackRadius * enemy.AttackRadius * .65 ||
                !unit.InPlannedReach(enemy, x, y, unit.RangeTo(enemy)) ||
                world.EngageBarrierBetween(x, y, enemy.CenterX, enemy.CenterY) ||
                unit.LosActive && !world.Sight.ClearFrom(x, y, world.Sight.ExemptOf(unit), enemy) ||
                !Reachable(unit, x, y)) return false;
            double travel = SalvageTravel(unit, x, y, before: 4);
            if (travel >= 4 || RouteDamage(unit, x, y, travel + unit.AiWeaponWait) >= unit.Health * .4 ||
                !IssueMove(unit, x, y)) return false;
            flanks[unit.Id] = (enemy.Id, world.Time);
            CommitCoordinatedFire(unit, engaged, enemy);
            return true;
        }

        static bool CanSnipeFromFlank(ZObject unit) =>
            unit.IsRobot && unit.Type is "sniper" or "psycho" && unit.CanSnipe && unit.SnipeChance > 0;

        bool CanFlankDriver(ZObject unit, ZObject tank) => CanSnipeFromFlank(unit) &&
            IsRobotAgainstTank(unit, tank) && tank.AttackObject != unit && tank.CanBeSniped() &&
            !world.SnipeSafeSpot(tank) && unit.CanAttackObject(tank) && InMicroFocus(unit) && SafeShot(unit, tank);

        bool HoldsTankFire(ZObject partner, ZObject tank) => partner != null && Alive(partner) &&
            world.AreAllied(team, partner.Owner) && CanSnipeFromFlank(partner) &&
            !partner.Stunned && partner.CanAttackObject(tank) && partner.WithinAttackRadius(tank) &&
            partner.AttackObject == tank && tank.AttackObject != null &&
            (tank.AttackObject == partner || tank.AttackObject.Leader == partner);

        static bool SeparateFiringAngle(ZObject partner, ZObject tank, int x, int y)
        {
            double ax = partner.CenterX - tank.CenterX, ay = partner.CenterY - tank.CenterY;
            double bx = x - tank.CenterX, by = y - tank.CenterY;
            return ax * bx + ay * by < .3 * Math.Sqrt((ax * ax + ay * ay) * (bx * bx + by * by));
        }

        bool TryStartDriverCrossfire(ZObject unit)
        {
            if (!CanSnipeFromFlank(unit)) return false;
            foreach (var enemy in enemies)
                if ((unit.Waypoints.Count == 0 || unit.Waypoints[0].mode == WpMode.Attack &&
                    unit.Waypoints[0].refId == enemy.Id) && TryDriverCrossfire(unit, enemy)) return true;
            return false;
        }

        bool TryDriverCrossfire(ZObject unit, ZObject tank)
        {
            if (!CanFlankDriver(unit, tank) || !AllowsTactic(Tactic.DriverFlank, unit.Id, tank.Id) ||
                flanks.TryGetValue(unit.Id, out var last) && last.Target == tank.Id && world.Time - last.Time < 12)
                return false;
            var partner = tank.AttackObject?.Leader ?? tank.AttackObject;
            if (!HoldsTankFire(partner, tank) || partner == unit) return false;
            if (unit.WithinAttackRadius(tank) && SeparateFiringAngle(partner, tank, unit.CenterX, unit.CenterY))
            {
                if (FlankCoveredByEnemy(unit, tank, unit.CenterX, unit.CenterY) ||
                    !Issue(unit, tank, WpMode.Attack)) return false;
                flanks[unit.Id] = (tank.Id, world.Time);
                driverFlanks[unit.Id] = (tank.Id, partner.Id, unit.CenterX, unit.CenterY, world.Time + 6);
                return true;
            }

            double dx = partner.CenterX - tank.CenterX, dy = partner.CenterY - tank.CenterY;
            double length = Math.Max(1, Math.Sqrt(dx * dx + dy * dy));
            double radius = unit.RangeTo(tank) * .85;
            double travel = Math.Min(128, unit.AiTravelSpeed * 5);
            int bestX = 0, bestY = 0;
            long best = long.MaxValue;
            for (int side = -1; side <= 1; side += 2)
            {
                int x = tank.CenterX + (int)((-.5 * dx - side * .866 * dy) * radius / length);
                int y = tank.CenterY + (int)((-.5 * dy + side * .866 * dx) * radius / length);
                long distance = ZAiGeometry.DistanceSquared(unit, x, y);
                if (distance >= best || distance > travel * travel || FlankCoveredByEnemy(unit, tank, x, y) ||
                    !unit.AiSalvageLine(x, y, tank) || !Reachable(unit, x, y)) continue;
                best = distance;
                bestX = x;
                bestY = y;
            }
            if (best == long.MaxValue || !IssueMove(unit, bestX, bestY, objective: tank)) return false;
            flanks[unit.Id] = (tank.Id, world.Time);
            var waypoint = unit.Waypoints[0];
            driverFlanks[unit.Id] = (tank.Id, partner.Id, waypoint.x, waypoint.y, world.Time + 6);
            return true;
        }

        bool FlankCoveredByEnemy(ZObject unit, ZObject tank, int x, int y)
        {
            foreach (var enemy in enemies)
            {
                if (enemy == tank || !enemy.IsUnit || !enemy.CanAttackObject(unit)) continue;
                int range = enemy.RangeTo(unit) + 16;
                if (ZAiGeometry.DistanceSquared(enemy, x, y) <= (long)range * range ||
                    ZAiGeometry.DistanceSquared(enemy, (x + unit.CenterX) / 2, (y + unit.CenterY) / 2) <= (long)range * range)
                    return true;
            }
            return false;
        }

        bool HandleDriverCrossfire(ZObject unit)
        {
            if (!driverFlanks.TryGetValue(unit.Id, out var plan)) return false;
            var tank = world.Get(plan.Tank);
            var partner = world.Get(plan.Partner);
            var waypoint = unit.Waypoints.Count > 0 ? unit.Waypoints[0] : ZWaypoint.Cleared;
            bool moving = waypoint.mode == WpMode.Move && waypoint.refId < 0 && waypoint.x == plan.X && waypoint.y == plan.Y;
            bool firing = waypoint.mode == WpMode.Attack && waypoint.refId == plan.Tank;
            if (tank != null && enemies.Contains(tank) && world.Time < plan.Until &&
                CanFlankDriver(unit, tank) && HoldsTankFire(partner, tank))
            {
                if (unit.WithinAttackRadius(tank) && SeparateFiringAngle(partner, tank, unit.CenterX, unit.CenterY) &&
                    !FlankCoveredByEnemy(unit, tank, unit.CenterX, unit.CenterY))
                {
                    if (firing) return true;
                    if ((moving || unit.Waypoints.Count == 0) && Issue(unit, tank, WpMode.Attack, urgent: true))
                    {
                        driverFlanks[unit.Id] = (plan.Tank, plan.Partner, unit.CenterX, unit.CenterY, world.Time + 6);
                        return true;
                    }
                }
                if (moving && !FlankCoveredByEnemy(unit, tank, plan.X, plan.Y) &&
                    ZAiGeometry.DistanceSquared(tank, plan.X, plan.Y) <=
                    (long)unit.RangeTo(tank) * unit.RangeTo(tank)) return true;
            }
            driverFlanks.Remove(unit.Id);
            if (!moving || !orders.Stop(unit, unit.AttackObject)) return false;
            orders.Reserve(unit.Id);
            return true;
        }

        bool TryRoadPosition(ZObject unit, ZObject enemy)
        {
            if (!ZBehaviorSchema.IsTank(unit.Type) || unit.Waypoints.Count != 0 ||
                world.Map.TileWalkSpeed(unit.CenterX, unit.CenterY) > 1) return false;
            double range = Math.Max(1, Math.Sqrt(ZAiGeometry.DistanceSquared(enemy, unit.CenterX, unit.CenterY)));
            if (range > unit.AttackRadius + 45) return false;
            int x = unit.CenterX, y = unit.CenterY;
            for (int i = 0; i < 8; i++)
            {
                int px = x + ScoutX[i] * 24, py = y + ScoutY[i] * 24;
                long distance = ZAiGeometry.DistanceSquared(enemy, px, py);
                if (distance <= (long)(enemy.AttackRadius + 20) * (enemy.AttackRadius + 20) ||
                    distance > (long)(unit.AttackRadius + 20) * (unit.AttackRadius + 20) ||
                    world.Map.TileWalkSpeed(px, py) <= 1 || !Reachable(unit, px, py)) continue;
                return IssueMove(unit, px, py);
            }
            return false;
        }

        bool TryExploreFlag(ZObject unit)
        {
            if (!sight.HasLimitedInformation) return false;
            ZObject nearest = null;
            long best = long.MaxValue;
            foreach (var flag in world.Flags)
            {
                int x = flag.CenterX, y = flag.CenterY;
                long distance = ZAiGeometry.DistanceSquared(unit, x, y);
                if (distance >= best || sight.CanSee(x, y, false) || InWithdrawalArea(unit, x, y) ||
                    !Reachable(unit, x, y, 2)) continue;
                bool alreadyScouting = false;
                foreach (var other in units)
                {
                    if (other == unit || other.Waypoints.Count == 0) continue;
                    var waypoint = other.Waypoints[0];
                    if (waypoint.mode == WpMode.Move && Math.Abs(waypoint.x - x) <= 16 && Math.Abs(waypoint.y - y) <= 16)
                    {
                        alreadyScouting = true;
                        break;
                    }
                }
                if (alreadyScouting) continue;
                nearest = flag;
                best = distance;
            }
            return nearest != null && IssueMove(unit, nearest.CenterX, nearest.CenterY);
        }

        bool TryScout(ZObject unit)
        {
            if (!sight.HasLimitedInformation || !InMicroFocus(unit) || unit.MoveSpeed < 15 || unit.Health < unit.MaxHealth * .6)
                return false;
            int range = Math.Min(420, Math.Max(240, unit.MoveSpeed * 12));
            int x = unit.CenterX, y = unit.CenterY;
            double best = double.NegativeInfinity;
            int targetX = 0, targetY = 0;
            for (int i = 0; i < 8; i++)
            {
                int direction = (i + unit.Id) % 8;
                int px = x + ScoutX[direction] * range, py = y + ScoutY[direction] * range;
                if (sight.CanSee(px, py) || InWithdrawalArea(unit, px, py)) continue;
                double travel = SalvageTravel(unit, px, py);
                if (!double.IsFinite(travel)) continue;
                double value = -travel * .35 + 2 * world.Map.TileWalkSpeed(px, py);
                foreach (var contact in contacts.Values)
                {
                    double age = world.Time - contact.SeenAt;
                    if (!contact.Mobile || age < 1 || age > tuning.Memory) continue;
                    double look = Math.Min(level == ZBotDifficulty.Zod ? 5 : level == ZBotDifficulty.Skilled ? 2.5 : 1.5, age);
                    double dx = px - (contact.X + contact.Vx * look), dy = py - (contact.Y + contact.Vy * look);
                    double uncertainty = 128 + age * Math.Max(1, contact.Speed);
                    if (dx * dx + dy * dy < uncertainty * uncertainty) value += 3 * (1 - age / tuning.Memory);
                }
                if (value <= best) continue;
                best = value; targetX = px; targetY = py;
            }
            return best > double.NegativeInfinity && IssueMove(unit, targetX, targetY);
        }

        static readonly int[] ScoutX = { 1, 1, 0, -1, -1, -1, 0, 1 }, ScoutY = { 0, 1, 1, 1, 0, -1, -1, -1 };

        bool TryPrepareBridge(ZObject unit, ZObject bridge)
        {
            if (bridgeShooter != null || !unit.DamageIsMissile || unit.AiWeaponReloading ||
                bridge.Health <= unit.Damage || bridge.Health > 2 * unit.Damage ||
                ZAiGeometry.DistanceSquared(home, bridge.CenterX, bridge.CenterY) > 650L * 650 ||
                unit.Waypoints.Count != 0) return false;
            int approaching = 0;
            foreach (var enemy in enemies)
                if (enemy.IsMobile && ZAiGeometry.DistanceSquared(enemy, bridge.CenterX, bridge.CenterY) <= 250L * 250)
                    approaching++;
            if (approaching < 2) return false;
            if (level == ZBotDifficulty.Zod)
                return Issue(unit, bridge, WpMode.Attack, reason: "Destroy the threatened crossing");
            double reloadBefore = unit.AiReloadUntil;
            if (!Issue(unit, bridge, WpMode.Attack)) return false;
            bridgeShooter = unit;
            preparedBridge = bridge;
            bridgeShotBefore = reloadBefore;
            bridgePlanExpires = world.Time + 2.5;
            return true;
        }

        void MaintainBridgeTrap()
        {
            if (bridgeShooter == null) return;
            if (bridgeShooter.Owner != team || !Alive(bridgeShooter))
            {
                bridgeShooter = preparedBridge = null;
                return;
            }
            bool cancel = world.Time >= bridgePlanExpires || !Alive(preparedBridge) ||
                bridgeShooter.AiReloadUntil > bridgeShotBefore;
            if (!cancel) return;
            if (bridgeShooter.Waypoints.Count > 0 && bridgeShooter.Waypoints[0].refId == preparedBridge.Id &&
                !orders.Stop(bridgeShooter, preparedBridge)) return;
            bridgeShooter = preparedBridge = null;
        }

        bool returningCrew;
        double sortieMargin;

        static bool CrewUpgrade(ZObject gun, ZObject target) =>
            target.Kind == ZKind.Vehicle && target.CanBeEntered() &&
            (target.Type == "missile_launcher" && 10L * target.Health >= 3L * target.MaxHealth ||
             gun.Type != "missile_cannon" && target.Type == "heavy");

        // Bound every point of the walk, including both ends and the empty gun.
        bool SafeCrewWalk(ZObject crew, ZObject gun, ZObject target, out double duration)
        {
            duration = 0;
            var outward = TimedRouteFrom(crew, crew.CenterX, crew.CenterY, target.CenterX, target.CenterY,
                target.Type != "flag");
            if (outward == null) return false;
            var end = outward[outward.Count - 1];
            var back = TimedRouteFrom(crew, end.X, end.Y, gun.CenterX, gun.CenterY, true);
            if (back == null) return false;
            double radius = ZAiGeometry.Distance(gun, target);
            foreach (var point in outward) radius = Math.Max(radius, Math.Sqrt(ZAiGeometry.DistanceSquared(gun, point.X, point.Y)));
            foreach (var point in back) radius = Math.Max(radius, Math.Sqrt(ZAiGeometry.DistanceSquared(gun, point.X, point.Y)));
            duration = end.Time + back[back.Count - 1].Time + 2 * tuning.Tactics * ReviewStride;
            double remaining = target.Type == "flag" && crew == sortieCrew ? duration : Math.Max(duration, sortieDeadline - world.Time);
            double horizon = remaining + Math.Max(sortieMargin, Math.Max(5, duration / 2));
            foreach (var enemy in enemies)
            {
                if (!enemy.IsMobile && !enemy.CanAttack()) continue;
                double travel = enemy.IsMobile ? Math.Max(enemy.MoveSpeed, NaturalRushSpeed(enemy)) * ZConst.ROAD_SPEED * horizon : 0;
                double reach = radius + travel + Math.Max(enemy.AttackRadius, enemy.RangeTo(crew)) + gun.WidthPix;
                if (ZAiGeometry.DistanceSquared(enemy, gun.CenterX, gun.CenterY) > reach * reach) continue;
                // Before dismounting, allow for an infantry rush. Once on foot, check the remaining route below.
                if (crew != sortieCrew && enemy.IsRobot && ZAiGeometry.Distance(enemy, target) <= travel + Math.Max(enemy.AttackRadius, enemy.RangeTo(crew)))
                    return false;
                double margin = horizon - remaining;
                double turnAtFlag = end.Time + tuning.Tactics * ReviewStride;
                if (target.Type != "flag" || !enemy.IsMobile || !enemy.CanAttackObject(crew) ||
                    TimeToThreatenPosition(enemy, crew, target.CenterX, target.CenterY, turnAtFlag + margin) <= turnAtFlag + margin ||
                    TimeToThreatenPosition(enemy, crew, gun.CenterX, gun.CenterY, horizon) <= horizon ||
                    enemy.IsRobot && SalvageTravel(enemy, gun.CenterX, gun.CenterY, boarding: true, before: horizon) <= horizon)
                    return false;
                foreach (var point in outward)
                    if (TimeToThreatenPosition(enemy, crew, point.X, point.Y, point.Time + margin) <= point.Time + margin) return false;
                foreach (var point in back)
                    if (TimeToThreatenPosition(enemy, crew, point.X, point.Y, turnAtFlag + point.Time + margin) <= turnAtFlag + point.Time + margin) return false;
            }
            return Clear(world.PendingMissiles) && Clear(world.QueuedMissiles);

            bool Clear(IReadOnlyList<ZMissile> shots)
            {
                foreach (var shot in shots)
                    if (shot.explodeTime >= world.Time && shot.explodeTime <= world.Time + horizon &&
                        ZAiGeometry.DistanceSquared(gun, shot.x, shot.y) <= (radius + shot.radius) * (radius + shot.radius))
                        return false;
                return true;
            }
        }

        bool FreeCrewFor(ZObject gun, ZObject target)
        {
            foreach (var robot in units)
                if (robot != sortieCrew && robot.IsRobot && CanPlanUnit(robot) && !IsFortGuard(robot) &&
                    robot.Waypoints.Count == 0 && CanBoard(robot, target) &&
                    ZAiGeometry.DistanceSquared(robot, target.CenterX, target.CenterY) <= 104L * 104 &&
                    SafeCrewWalk(robot, gun, target, out _) && Issue(robot, target, WpMode.Enter)) return true;
            return false;
        }

        void ReviewCannonCrew()
        {
            if (sortieCrew != null)
            {
                var gun = sortieCannon;
                var target = sortieFlag;
                bool flag = target.Type == "flag";
                if (Alive(gun) && gun.CanBeEntered() && Alive(sortieCrew) && sortieCrew.Owner == team)
                {
                    if (!returningCrew && (world.Time >= sortieDeadline ||
                        (flag ? world.AreAllied(team, target.Owner) || !world.CanCaptureFlag(team, target) :
                         !CrewUpgrade(gun, target)) || !SafeCrewWalk(sortieCrew, gun, target, out _)))
                        returningCrew = true;
                    var goal = returningCrew ? gun : target;
                    var mode = returningCrew || !flag ? WpMode.Enter : WpMode.Move;
                    if (sortieCrew.Waypoints.Count == 0 || sortieCrew.Waypoints[0].refId != goal.Id)
                    {
                        if (returningCrew)
                            orders.SendWithdrawal(sortieCrew, new ZWaypoint { mode = WpMode.Enter, refId = gun.Id,
                                x = gun.CenterX, y = gun.CenterY }, true, "Return the crew to its cannon", escapeConfirmed: true);
                        else Issue(sortieCrew, goal, mode, urgent: true);
                    }
                    if (!flag && !returningCrew && !assigned.ContainsKey(gun.Id)) FreeCrewFor(gun, gun);
                    orders.Reserve(sortieCrew.Id);
                    return;
                }
                if (!flag && Alive(target) && target.Owner == team && Alive(gun) && gun.CanBeEntered() &&
                    !FreeCrewFor(gun, gun) && !assigned.ContainsKey(gun.Id) && target.CanAttackObject(gun))
                    Issue(target, gun, WpMode.Attack, urgent: true);
                sortieCrew = sortieCannon = sortieFlag = null;
                sortieMargin = sortieDeadline = 0;
                return;
            }
            if (homeThreatened || sight.HasLimitedInformation) return;
            foreach (var gun in allies)
            {
                if (gun.Owner != team || gun.Kind != ZKind.Cannon || !gun.CanEjectDrivers() ||
                    gun.AttackObject != null || gun.Drivers.Count == 0 ||
                    ZAiGeometry.DistanceSquared(gun, home.CenterX, home.CenterY) < 260L * 260) continue;
                foreach (var target in objectives)
                {
                    bool flag = target.Type == "flag";
                    if (assigned.ContainsKey(target.Id) ||
                        ZAiGeometry.DistanceSquared(gun, target.CenterX, target.CenterY) > 104L * 104 ||
                        (flag ? world.AreAllied(team, target.Owner) || !world.CanCaptureFlag(team, target)
                              : !CrewUpgrade(gun, target) || StrandedArmor(target))) continue;
                    if (flag && units.Exists(u => u.Waypoints.Exists(wp => wp.refId == target.Id) ||
                        (u.IsRobot && u.Waypoints.Count == 0 || !u.IsRobot && u.PathMode == WpMode.Move && u.AttackObject == null) &&
                        CanPlanUnit(u) && !IsFortGuard(u) &&
                        ZAiGeometry.DistanceSquared(u, target.CenterX, target.CenterY) <= 104L * 104 &&
                        Reachable(u, target.CenterX, target.CenterY, 1))) continue;
                    var driver = ProducedRouteUnit(team, world.S.Unit(gun.DriverType), gun.LocX + 8, gun.LocY + 8);
                    if (!SafeCrewWalk(driver, gun, target, out double duration) ||
                        !flag && FreeCrewFor(gun, target)) continue;
                    var crew = orders.Eject(gun);
                    if (crew == null) return;
                    sortieCannon = gun;
                    sortieCrew = crew;
                    sortieFlag = target;
                    returningCrew = false;
                    sortieMargin = Math.Max(5, duration / 2);
                    sortieDeadline = world.Time + duration;
                    Issue(crew, target, flag ? WpMode.Move : WpMode.Enter, urgent: true);
                    return;
                }
            }
        }

        void ManageCrewSortie()
        {
            if (sortieCrew != null)
            {
                if (sortieCrew.Owner != team || !Alive(sortieCrew) || !sortieCannon.CanBeEntered())
                {
                    sortieCrew = sortieCannon = sortieFlag = null;
                    return;
                }
                if (world.Time >= sortieDeadline || world.AreAllied(team, sortieFlag.Owner) ||
                    !world.CanCaptureFlag(team, sortieFlag) ||
                    DangerousFor(sortieCannon) != null || DangerousFor(sortieFlag) != null)
                {
                    Issue(sortieCrew, sortieCannon, WpMode.Enter);
                    return;
                }
                if (sortieCrew.Waypoints.Count == 0) Issue(sortieCrew, sortieFlag, WpMode.Move);
                return;
            }
            if (world.Time < nextSortie) return;
            nextSortie = world.Time + 20;
            if (homeThreatened || sight.HasLimitedInformation) return;

            foreach (var gun in allies)
            {
                if (gun.Owner != team || gun.Kind != ZKind.Cannon || !gun.CanEjectDrivers() ||
                    gun.AttackObject != null || gun.Drivers.Count == 0 || DangerousFor(gun) != null ||
                    ZAiGeometry.DistanceSquared(gun, home.CenterX, home.CenterY) < 260L * 260) continue;
                foreach (var flag in objectives)
                {
                    if (flag.Type != "flag" || world.AreAllied(team, flag.Owner) ||
                        !world.CanCaptureFlag(team, flag) || assigned.ContainsKey(flag.Id) ||
                        !AllowsTactic(Tactic.CannonSortie, gun.Id, flag.Id) ||
                        ZAiGeometry.DistanceSquared(gun, flag.CenterX, flag.CenterY) > 104L * 104 ||
                        DangerousFor(flag) != null) continue;
                    var crew = orders.Eject(gun);
                    if (crew == null) return;
                    sortieCannon = gun;
                    sortieCrew = crew;
                    sortieFlag = flag;
                    sortieDeadline = world.Time + 13;
                    if (Reachable(crew, flag.CenterX, flag.CenterY, 1)) Issue(crew, flag, WpMode.Move);
                    else sortieDeadline = world.Time;
                    return;
                }
            }
        }

        void TryDiversion()
        {
            if ((level != ZBotDifficulty.Zod && world.Time < 120) || !AssaultReady || diversionUnit != null || homeThreatened ||
                world.Time < assaultArrival - 10 || world.Time > assaultArrival - 4 ||
                !assaultFort.GetCreationMovePoint(out int gateX, out int gateY)) return;

            var defender = DangerousFor(assaultFort);
            if (defender == null || defender.AttackRadius <= 0) return;
            int partners = 0;
            foreach (var unit in units)
                if (EligibleAssault(unit) && ZAiGeometry.DistanceSquared(unit, gateX, gateY) < 500L * 500) partners++;
            if (partners < 3) return;
            foreach (var unit in units)
            {
                if (unit.Type != "crane") continue;
                if (unit == sortieCrew || orders.IsReserved(unit.Id) || !InMicroFocus(unit) || unit.Health < unit.MaxHealth * .66 ||
                    !AllowsTactic(Tactic.Diversion, unit.Id, assaultFort.Id) ||
                    HasMissionOtherThanCombat(unit) ||
                    ZAiGeometry.DistanceSquared(unit, defender.CenterX, defender.CenterY) > 320L * 320) continue;
                double dx = gateX - assaultFort.CenterX, dy = gateY - assaultFort.CenterY;
                double length = Math.Max(1, Math.Sqrt(dx * dx + dy * dy));
                for (int side = -1; side <= 1; side += 2)
                {
                    int x = gateX + (int)(-dy * side * 120 / length);
                    int y = gateY + (int)(dx * side * 120 / length);
                    if (ZAiGeometry.DistanceSquared(defender, x, y) > (long)defender.AttackRadius * defender.AttackRadius ||
                        !Reachable(unit, x, y) || !IssueMove(unit, x, y)) continue;
                    diversionUnit = unit;
                    return;
                }
            }
        }
    }

    public sealed partial class ZWorld
    {
        internal bool UsesMissionGrenadeStops(Team owner)
        {
            foreach (var bot in Bots)
                if (bot.Team == owner && !bot.Ignored && bot.Difficulty == ZBotDifficulty.Zod) return true;
            return false;
        }

        internal bool HasModernBot(Team owner)
        {
            foreach (var bot in Bots)
                if (bot.Team == owner && !bot.Ignored && ZAiDifficulty.IsModern(bot.Difficulty)) return true;
            return false;
        }
    }
}

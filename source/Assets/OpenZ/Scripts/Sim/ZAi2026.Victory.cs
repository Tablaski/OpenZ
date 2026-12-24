using System;
using System.Collections.Generic;

namespace OpenZ.Sim
{
    internal sealed partial class ZAi2026
    {
        readonly struct SiegeShooter
        {
            public readonly ZObject Unit;
            public readonly double FirstHit, Damage, Firepower;
            public readonly int X, Y;

            public SiegeShooter(ZObject unit, double firstHit, double damage, double firepower, int x, int y)
            {
                Unit = unit;
                FirstHit = firstHit;
                Damage = damage;
                Firepower = firepower;
                X = x;
                Y = y;
            }
        }

        List<SiegeShooter> siegeFire = new(16), bestSiegeFire = new(16);
        readonly List<(ZObject Unit, double EarliestArrival)> siegeCandidates = new();
        readonly Dictionary<ZObject, (ZWaypoint Order, ZObject Target, ZObject Fort, int X, int Y, double CheckedAt)> siegeMoves = new();
        readonly Dictionary<ZObject, (int X, int Y, double Until)> stalledSiegePositions = new();
        readonly HashSet<ZObject> siegeCrew = new();
        readonly List<ZObject> releasedSiegeUnits = new();
        ZObject siegeTarget;
        double nextSiegeReview;

        void PlanRangedFinish()
        {
            if (world.Time < nextSiegeReview && !EmergencyAtHome)
            {
                foreach (var unit in siegeCrew)
                    if (Alive(unit) && unit.Owner == team) orders.Reserve(unit.Id);
                return;
            }
            nextSiegeReview = world.Time + 1;
            siegeCrew.Clear();
            ReviewSiegeProgress();
            // A routine regroup must not displace a live suppression order on the next review.
            if (world.UseAi2026TacticalGroups && WinningEndgame && AllFlagsControlled && !EmergencyAtHome)
                foreach (var unit in units)
                    if (unit.PathMode == WpMode.Attack && unit.Waypoints.Count != 0 &&
                        world.Get(unit.Waypoints[0].refId) is { Kind: ZKind.Cannon } gun && Alive(gun) &&
                        enemies.Contains(gun) && !WithdrawalInProgress(unit) && unit.CanAttackObject(gun) &&
                        SafeShot(unit, gun) && !unit.PathUnreachable(gun))
                    {
                        orders.Reserve(unit.Id);
                        siegeCrew.Add(unit);
                    }

            ZObject target = null, targetFort = null, assemblyFort = null;
            double best = double.PositiveInfinity;
            long closestFort = long.MaxValue;
            if (!EmergencyAtHome)
                foreach (var fort in enemies)
                {
                    if (!fort.IsFort || !sight.CanSee(fort.CenterX, fort.CenterY)) continue;
                    bool onlyFortLeft = WinningEndgame && AllFlagsControlled;
                    if (!onlyFortLeft && friendlyFieldPower < hostileFieldPower) continue;
                    bool advantage = onlyFortLeft || HasSiegeAdvantage(fort);
                    if (!advantage && HasFortEntrant(fort)) continue;
                    bool flank = !advantage && world.Time >= 120 && strategicRatio >= 1.6 &&
                        CanPressIsolatedFort(fort) && CanSpreadAroundFort(fort);
                    long distance = ZAiGeometry.DistanceSquared(home, fort.CenterX, fort.CenterY);
                    if (advantage && distance < closestFort)
                    {
                        assemblyFort = fort;
                        closestFort = distance;
                    }
                    bool encircle = onlyFortLeft || advantage && world.Time >= 120 && CanSpreadAroundFort(fort);
                    if (encircle) AssignReadyTurretFire(fort);
                    Consider(fort, fort, advantage || flank ? 240 : 42, advantage || flank,
                        extendedApproach: encircle || flank, wholeArmy: onlyFortLeft);
                    if (!fort.GetCreationMovePoint(out int gx, out int gy)) continue;
                    foreach (var guard in enemies)
                        if (guard.IsUnit && world.AreAllied(guard.Owner, fort.Owner) && GuardsGate(guard, fort, gx, gy))
                            Consider(guard, fort, encircle ? 110 : 45, true, extendedApproach: encircle,
                                wholeArmy: onlyFortLeft);
                }

            if (target != null) AssignSiegeFire(target, targetFort, bestSiegeFire);
            bestSiegeFire.Clear();
            if (assemblyFort != null && (targetFort == null || targetFort == assemblyFort))
            {
                bool wholeArmy = WinningEndgame && AllFlagsControlled;
                if (target != assemblyFort && (wholeArmy || CanSpreadAroundFort(assemblyFort)))
                {
                    // A gun controlling one side need not hold up the teams that can attack from another side.
                    EstimateSiegeFire(assemblyFort, assemblyFort, 240, advance: true, sustained: true,
                        extendedApproach: true, wholeArmy: wholeArmy);
                    AssignSiegeFire(assemblyFort, assemblyFort, siegeFire);
                }
                // Controlling the last flag should not remove a safe way to silence a gate turret.
                if (siegeCrew.Count != 0 || wholeArmy) AssignCoveredTurretApproach(assemblyFort);
                if (wholeArmy && world.UseAi2026TacticalGroups && !sight.HasLimitedInformation)
                    TryGateVolley(assemblyFort);
                AssembleSiege(assemblyFort);
            }
            siegeTarget = siegeCrew.Count != 0 ? target : null;

            releasedSiegeUnits.Clear();
            foreach (var (unit, position) in siegeMoves)
            {
                if (siegeCrew.Contains(unit) && MaintainsDefense(unit, position.Order)) continue;
                if (!orders.IsReserved(unit.Id) && Alive(unit) && unit.Owner == team && unit.CanOverwriteWP() &&
                    MaintainsDefense(unit, position.Order))
                {
                    if (KeepFortBombardment(unit, position.Target, position.Order)) continue;
                    if (unit.Waypoints.Count != 0 && unit.AttackObject == null) orders.Stop(unit, null);
                }
                releasedSiegeUnits.Add(unit);
            }
            foreach (var unit in releasedSiegeUnits) siegeMoves.Remove(unit);

            void Consider(ZObject option, ZObject fort, double horizon, bool advantage, bool extendedApproach = false,
                bool wholeArmy = false)
            {
                double finish = EstimateSiegeFire(option, fort, horizon, advance: true,
                    sustained: advantage, extendedApproach: extendedApproach, wholeArmy: wholeArmy);
                if (siegeFire.Count == 0 || !advantage && finish >= horizon) return;
                // Estimate the follow-up from the gate instead of vetoing missile suppression.
                double entry = 0;
                if (option != fort && fort.GetCreationMovePoint(out int gx, out int gy))
                {
                    entry = double.PositiveInfinity;
                    foreach (var runner in units)
                        if (runner.CanMove && !IsFortGuard(runner) && !orders.IsReserved(runner.Id))
                            entry = Math.Min(entry, Math.Sqrt(ZAiGeometry.DistanceSquared(runner, gx, gy)) /
                                Math.Max(1, runner.UncoordinatedAiTravelSpeed));
                }
                double score = (finish + (option == fort ? 0 : entry)) * (option == siegeTarget ? .85 : 1);
                if (score >= best) return;
                best = score;
                target = option;
                targetFort = fort;
                // Retain every eligible shooter in case the first orders cannot be issued.
                (bestSiegeFire, siegeFire) = (siegeFire, bestSiegeFire);
            }
        }

        bool CanPressIsolatedFort(ZObject fort)
        {
            if (sight.HasLimitedInformation) return false;
            int mobileDefenders = 0;
            foreach (var enemy in enemies)
            {
                if (enemy != fort && enemy.IsFort) return false;
                if (enemy.IsMobile && !enemy.IsMinion && !enemy.IsFortDefender && !enemy.Stunned &&
                    enemy.CanAttack() && ZAiGeometry.DistanceSquared(enemy, fort.CenterX, fort.CenterY) <= 460L * 460 &&
                    ++mobileDefenders > 1) return false;
            }
            return true;
        }

        // Against an isolated fort, commit a group when no lone shooter can
        // finish a turret. This estimates firepower, not simultaneous arrival.
        void TryGateVolley(ZObject fort)
        {
            if (!fort.GetCreationMovePoint(out int gx, out int gy)) return;
            foreach (var gun in enemies)
            {
                if (gun.Kind != ZKind.Cannon || !world.AreAllied(gun.Owner, fort.Owner) ||
                    !GuardsGate(gun, fort, gx, gy) || synchronizedAttacks.Exists(a => a.Target == gun)) continue;
                formationOrders.Clear();
                double volley = 0, largest = 0;
                foreach (var unit in units)
                {
                    if (unit.IsMinion || !unit.CanMove || !AvailableGroupShooter(unit, gun) ||
                        hitAndRunAssignments.ContainsKey(unit.Id) ||
                        synchronizedAttacks.Exists(a => a.Lanes.Exists(l => l.Unit == unit)) ||
                        ZAiGeometry.Distance(unit, gun) > unit.RangeTo(gun) + GroupAttackHorizon * unit.AiTravelSpeed) continue;
                    var (x, y) = unit.WithinAttackRadius(gun) ? (unit.CenterX, unit.CenterY) : FiringApproach(unit, gun);
                    var route = ObjectiveRoute(unit, x, y);
                    if (route == null || route.Count == 0 || route[route.Count - 1].Time > GroupAttackHorizon ||
                        world.EngageBarrierBetween(x, y, gun.CenterX, gun.CenterY) ||
                        unit.LosActive && !world.Sight.Clear(x, y, 0, gun.CenterX, gun.CenterY, world.Sight.ExemptOf(gun))) continue;
                    formationOrders.Add((unit, new ZWaypoint { mode = WpMode.Attack, refId = gun.Id,
                        x = gun.CenterX, y = gun.CenterY, attackTo = true }));
                    double shot = ExpectedCombatFirepower(unit, gun) * unit.AttackSpeed;
                    volley += shot;
                    largest = Math.Max(largest, shot);
                    if (formationOrders.Count >= 2 * MaxGroupUnits) break;
                }
                // Retain a reserve and enough fire to finish even if the strongest lane is lost.
                if (formationOrders.Count < MaxGroupUnits || units.Count < 2 * formationOrders.Count ||
                    volley - largest < gun.Health) continue;
                if (!SendFormationOrders("Focus siege fire on a gate turret", objective: gun)) continue;
                foreach (var (member, _) in formationOrders) siegeCrew.Add(member);
                return;
            }
        }

        void AssignCoveredTurretApproach(ZObject fort)
        {
            if (sight.HasLimitedInformation || !fort.GetCreationMovePoint(out int gx, out int gy)) return;
            foreach (var enemy in enemies)
                if (enemy.Owner == fort.Owner && ZWorld.CountsForElimination(enemy) &&
                    !GuardsGate(enemy, fort, gx, gy)) return;

            foreach (var gun in enemies)
            {
                if (gun.Owner != fort.Owner || gun.Kind != ZKind.Cannon || !GuardsGate(gun, fort, gx, gy)) continue;
                ZObject best = null;
                double finish = double.PositiveInfinity;
                foreach (var unit in units)
                {
                    if (orders.IsReserved(unit.Id) || unit == fortReserve || unit == sortieCrew || unit.Stunned ||
                        unit.BehaviorDodging || !unit.CanOverwriteWP() || HasMissionOtherThanCombat(unit) ||
                        HoldingSalvageOrder(unit) || ClosingOnProductionFlag(unit) || WithdrawalInProgress(unit) ||
                        !unit.CanAttackObject(gun) || !SafeShot(unit, gun) || !CanCommitAttack(unit, gun)) continue;

                    double distance = ZAiGeometry.Distance(unit, gun);
                    int reach = unit.RangeTo(gun);
                    double step = distance > reach ? (distance - reach + 2) / distance : 0;
                    int x = unit.CenterX + (int)Math.Round((gun.CenterX - unit.CenterX) * step);
                    int y = unit.CenterY + (int)Math.Round((gun.CenterY - unit.CenterY) * step);
                    if (ThreatAlongMove(unit, x, y, includeFixed: false) != null ||
                        world.EngageBarrierBetween(x, y, gun.CenterX, gun.CenterY) ||
                        unit.LosActive && !world.Sight.ClearFrom(x, y, world.Sight.ExemptOf(unit), gun)) continue;
                    double arrival = step > 0 ? SalvageTravel(unit, x, y, before: finish) : 0;
                    if (!double.IsFinite(arrival)) continue;

                    double flight = unit.DamageIsMissile ?
                        Math.Sqrt(ZAiGeometry.DistanceSquared(gun, x, y)) / Math.Max(1, unit.MissileSpeed) : 0;
                    double hit = Math.Max(arrival, unit.AiWeaponWait) + flight;
                    double shot = ZAiCombat.Firepower(unit) * unit.AttackSpeed;
                    double kill = hit + Math.Max(0, Math.Ceiling(gun.Health / Math.Max(1, shot)) - 1) * unit.AttackSpeed;
                    if (kill >= finish || CommittedFire(unit, gun, kill) >= gun.Health) continue;
                    double returnFire = EvaluateRouteDamage(unit, x, y, kill, false, out _, out _);
                    if (returnFire + FortWeaponExposure(unit, fort, x, y, kill) >= unit.Health) continue;
                    best = unit;
                    finish = kill;
                }

                if (best != null && (SalvageOrder(best, gun, WpMode.Attack) ||
                    Issue(best, gun, WpMode.Attack, reason: "Suppress a fort turret while allied units bombard")))
                {
                    orders.Reserve(best.Id);
                    siegeCrew.Add(best);
                }
            }
        }

        bool KeepFortBombardment(ZObject unit, ZObject fort, ZWaypoint position)
        {
            if (EmergencyAtHome || unit == fortReserve || unit == sortieCrew || unit.Stunned || unit.BehaviorDodging ||
                fort == null || !fort.IsFort || !Alive(fort) || !enemies.Contains(fort) ||
                !unit.CanAttackObject(fort) || !SafeShot(unit, fort) || WithdrawalInProgress(unit) ||
                stalledSiegePositions.ContainsKey(unit)) return false;

            bool inRange = unit.WithinAttackRadius(fort);
            if (!inRange && unit.Waypoints.Count == 0) return false;
            int x = inRange ? unit.CenterX : position.x, y = inRange ? unit.CenterY : position.y;
            double travel = inRange ? 0 : SalvageTravel(unit, x, y);
            if (!CanSurviveFirstSiegeVolley(unit, fort, fort, x, y, travel) ||
                inRange && !Issue(unit, fort, WpMode.Attack, reason: "Continue a viable fort bombardment")) return false;

            orders.Reserve(unit.Id);
            siegeCrew.Add(unit);
            return true;
        }

        bool CanContinueSiegeApproach(ZObject unit, ZWaypoint order, int x, int y)
        {
            if (!siegeMoves.TryGetValue(unit, out var move) || move.Target == null || !Alive(move.Target) ||
                move.Order.x != order.x || move.Order.y != order.y || !Alive(move.Fort) ||
                EmergencyAtHome || stalledSiegePositions.ContainsKey(unit) ||
                ThreatAlongMove(unit, x, y) is not { IsMobile: false } gun ||
                ZAiGeometry.Distance(unit, gun) > 1.5 * gun.RangeTo(unit) + ContactLeadDistance(unit, gun)) return false;

            var mobile = NearTankContact(unit, out _);
            if (mobile != null && UnfavorableApproach(unit, mobile) ||
                ThreatAlongMove(unit, x, y, includeFixed: false) != null) return false;

            // The ring triggers a review. An assigned firing position can be useful with limited exposure.
            double leg = SalvageTravel(unit, x, y);
            return double.IsFinite(leg) && RouteDamage(unit, x, y, leg) < unit.Health * .4 &&
                CanSurviveFirstSiegeVolley(unit, move.Fort, move.Target, order.x, order.y,
                    SalvageTravel(unit, order.x, order.y));
        }

        bool CanSurviveFirstSiegeVolley(ZObject unit, ZObject fort, ZObject target, int x, int y, double travel)
        {
            if (!double.IsFinite(travel)) return false;
            double firstHit = Math.Max(travel, unit.AiWeaponWait) + (unit.DamageIsMissile ?
                Math.Sqrt(ZAiGeometry.DistanceSquared(target, x, y)) / Math.Max(1, unit.MissileSpeed) : 0);
            return CanHoldSiegePosition(unit, fort, target, x, y, travel, firstHit + unit.AttackSpeed, sustained: true);
        }

        void AssignSiegeFire(ZObject target, ZObject fort, List<SiegeShooter> shooters)
        {
            double volley = target.Health, damageRate = 0, lastHit = 0;
            foreach (var shooter in shooters)
            {
                // A late reinforcement cannot shorten a siege already resolved by committed shooters.
                volley -= (shooter.FirstHit - lastHit) * damageRate;
                lastHit = shooter.FirstHit;
                if (volley <= 0) break;
                var unit = shooter.Unit;
                if (unit.WithinAttackRadius(target))
                {
                    if (!SalvageOrder(unit, target, WpMode.Attack) &&
                        !Issue(unit, target, WpMode.Attack, reason: target.IsFort ?
                            "Concentrate fire on the fort" : "Suppress a fort defender")) continue;
                }
                else
                {
                    var move = ZWaypoint.Move(shooter.X, shooter.Y);
                    if ((unit.Waypoints.Count == 0 || !MaintainsDefense(unit, move)) &&
                        !IssueMove(unit, move.x, move.y, "Take a covered position for fort fire")) continue;
                    if (!siegeMoves.TryGetValue(unit, out var previous) || previous.Target != target ||
                        !previous.Order.Equals(move))
                        siegeMoves[unit] = (move, target, fort, unit.CenterX, unit.CenterY, world.Time);
                }
                orders.Reserve(unit.Id);
                siegeCrew.Add(unit);
                volley -= shooter.Damage;
                damageRate += shooter.Firepower;
            }
        }

        bool CanSpreadAroundFort(ZObject fort)
        {
            double nearbyDefense = 0, offensivePower = 0;
            foreach (var enemy in enemies)
            {
                if (!enemy.IsMobile || !world.AreAllied(fort.Owner, enemy.Owner)) continue;
                int range = Math.Max(360, enemy.AttackRadius + enemy.MoveSpeed * 8);
                if (ZAiGeometry.DistanceSquared(enemy, fort.CenterX, fort.CenterY) <= (long)range * range)
                    nearbyDefense += ZAiCombat.Power(enemy);
            }
            foreach (var unit in units)
                if (unit.HasExplosives() && !unit.Stunned &&
                    ZAiGeometry.DistanceSquared(unit, fort.CenterX, fort.CenterY) <= 900L * 900)
                    offensivePower += ZAiCombat.Power(unit);
            return offensivePower > Math.Max(1, nearbyDefense) * (sight.HasLimitedInformation ? 4 : 3);
        }

        // Once the last territory is secured, avoid cycling between assembly and
        // reload positions at the edge of a lone gun's range.
        void PressFortGuns()
        {
            foreach (var fort in enemies)
            {
                if (!fort.IsFort || !CanPressIsolatedFort(fort) ||
                    !fort.GetCreationMovePoint(out int gx, out int gy)) continue;
                foreach (var gun in enemies)
                {
                    if (gun.Kind != ZKind.Cannon || gun.Owner != fort.Owner || !GuardsGate(gun, fort, gx, gy) ||
                        gun.Stunned || !Alive(gun)) continue;
                    ZObject lead = null, flank = null;
                    foreach (var unit in units)
                    {
                        if (!IsTankThreat(unit) || unit.Health <= gun.Damage || !AvailableGroupShooter(unit, gun) ||
                            unit.PathUnreachable(gun) || approvedFortRush.Contains(unit.Id) ||
                            ZAiGeometry.Distance(unit, gun) > unit.RangeTo(gun) + FormationSeparationRadius) continue;
                        var (x, y) = FiringApproach(unit, gun);
                        if (world.EngageBarrierBetween(x, y, gun.CenterX, gun.CenterY) ||
                            enemies.Exists(other => other != gun && other.IsUnit && other.CanAttackObject(unit) &&
                                (other.Kind == ZKind.Cannon ? CannonProvidesCoverage(other, x, y) :
                                    ZAiGeometry.DistanceSquared(other, x, y) <= (long)other.RangeTo(unit) * other.RangeTo(unit)))) continue;
                        if (lead == null || unit.Health > lead.Health) { flank = lead; lead = unit; }
                        else if (flank == null || unit.Health > flank.Health) flank = unit;
                    }
                    if (lead == null || ZAiGeometry.Distance(lead, gun) > gun.RangeTo(lead) + 48) continue;
                    double damage = lead.Damage + (flank?.Damage ?? 0);
                    if (damage < gun.Health && lead.Health <= gun.Damage * Math.Ceiling(gun.Health / damage)) continue;
                    formationOrders.Clear();
                    var attack = new ZWaypoint { mode = WpMode.Attack, refId = gun.Id, x = gun.CenterX,
                        y = gun.CenterY, attackTo = true };
                    formationOrders.Add((lead, attack));
                    if (flank != null)
                    {
                        var flankOrder = attack;
                        // A damaged lead needs immediate supporting fire instead of a longer flank.
                        if (lead.Health > 2 * gun.Damage && gun.AttackObject == null &&
                            !flank.WithinAttackRadius(gun) && !gun.WithinAttackRadius(flank) &&
                            !EngagingGroupTarget(flank, gun) && !orders.HasMission(flank, gun))
                        {
                            var (lx, ly) = FiringApproach(lead, gun);
                            var (fx, fy) = FiringApproach(flank, gun);
                            int separation = GroupBlastClearance(gun, lead, flank);
                            // Approach on the partner's side, outside the lead tank's splash footprint.
                            if (SquaredDistance(lx, ly, fx, fy) < separation * separation)
                            {
                                double angle = Math.Atan2(ly - gun.CenterY, lx - gun.CenterX);
                                int side = (lx - gun.CenterX) * (fy - gun.CenterY) >=
                                    (ly - gun.CenterY) * (fx - gun.CenterX) ? 1 : -1;
                                int radius = flank.RangeTo(gun) - 8;
                                for (int step = 1; step <= 3; step++)
                                {
                                    double bearing = angle + side * step * Math.PI / 12;
                                    int x = gun.CenterX + (int)(radius * Math.Cos(bearing));
                                    int y = gun.CenterY + (int)(radius * Math.Sin(bearing));
                                    if (SquaredDistance(lx, ly, x, y) < separation * separation ||
                                        !Reachable(flank, x, y) ||
                                        world.EngageBarrierBetween(x, y, gun.CenterX, gun.CenterY) ||
                                        enemies.Exists(other => other != gun && CannonProvidesCoverage(other, x, y))) continue;
                                    flankOrder = ZWaypoint.Move(x, y);
                                    break;
                                }
                            }
                        }
                        formationOrders.Add((flank, flankOrder));
                    }
                    SendFormationOrders("Suppress the exposed fort gun together", objective: gun);
                }
            }
        }

        void AssignReadyTurretFire(ZObject fort)
        {
            if (!fort.GetCreationMovePoint(out int gateX, out int gateY)) return;
            foreach (var unit in units)
            {
                if (orders.IsReserved(unit.Id) || unit == fortReserve || unit == sortieCrew || unit.Stunned ||
                    !unit.CanOverwriteWP() || HasMissionOtherThanCombat(unit) || HoldingSalvageOrder(unit) ||
                    ClosingOnProductionFlag(unit) || WithdrawalInProgress(unit)) continue;
                ZObject target = null;
                double best = double.PositiveInfinity;
                foreach (var turret in enemies)
                {
                    if (turret.Kind != ZKind.Cannon || !world.AreAllied(turret.Owner, fort.Owner) ||
                        !GuardsGate(turret, fort, gateX, gateY) || !unit.CanAttackObject(turret) ||
                        !unit.WithinAttackRadius(turret) || !SafeShot(unit, turret)) continue;
                    double impact = unit.AiWeaponWait + (unit.DamageIsMissile ?
                        ZAiGeometry.Distance(unit, turret) / Math.Max(1, unit.MissileSpeed) : 0);
                    double remaining = turret.Health - CommittedFire(unit, turret, impact + unit.AttackSpeed);
                    double kill = impact + Math.Max(0, remaining - unit.Damage) / Math.Max(1, ZAiCombat.Firepower(unit));
                    if (remaining <= 0 || kill >= best ||
                        !CanHoldSiegePosition(unit, fort, turret, unit.CenterX, unit.CenterY, 0, kill + .5,
                            sustained: true)) continue;
                    target = turret;
                    best = kill;
                }
                if (target != null && (SalvageOrder(unit, target, WpMode.Attack) ||
                    Issue(unit, target, WpMode.Attack, reason: "Suppress a reachable fort turret")))
                {
                    orders.Reserve(unit.Id);
                    siegeCrew.Add(unit);
                }
            }
        }

        void AssembleSiege(ZObject fort)
        {
            bool onlyFortLeft = WinningEndgame && AllFlagsControlled;
            foreach (var unit in units)
            {
                if (orders.IsReserved(unit.Id) || unit == fortReserve || unit == sortieCrew || unit.Stunned ||
                    unit.BehaviorDodging || !unit.CanOverwriteWP() || HasMissionOtherThanCombat(unit) ||
                    HoldingSalvageOrder(unit) || ClosingOnProductionFlag(unit) || WithdrawalInProgress(unit) ||
                    unit.AttackObject != null ||
                    !unit.CanAttack() || !onlyFortLeft && (!unit.HasExplosives() || !unit.CanAttackObject(fort) ||
                    unit.Health < unit.MaxHealth * .55)) continue;

                if (siegeMoves.TryGetValue(unit, out var previous) && unit.Waypoints.Count != 0 &&
                    MaintainsDefense(unit, previous.Order) && !stalledSiegePositions.ContainsKey(unit))
                {
                    orders.Reserve(unit.Id);
                    siegeCrew.Add(unit);
                    continue;
                }

                if (!onlyFortLeft && siegeCrew.Count != 0 && captureOptions.Exists(option =>
                    option.Unit == unit && !assigned.ContainsKey(option.Flag.Id) &&
                    CanTakeFlagAndExit(unit, option.Flag, option.Travel, out _))) continue;
                bool assembly = FindAssemblyPoint(unit, fort, out var move);
                if (!assembly && (!onlyFortLeft || !FindSafeSiegeRally(unit, fort, out move))) continue;
                if (!IssueMove(unit, move.x, move.y, assembly ? "Assemble the siege" : "Bring the reserve to the remaining fort"))
                    continue;
                siegeMoves[unit] = (move, null, fort, unit.CenterX, unit.CenterY, world.Time);
                siegeCrew.Add(unit);
            }
        }

        bool FindSafeSiegeRally(ZObject unit, ZObject fort, out ZWaypoint order)
        {
            order = default;
            int radius = Math.Max(390, unit.AttackRadius + 110);
            foreach (var guard in enemies)
                if (guard.Kind == ZKind.Cannon && world.AreAllied(guard.Owner, fort.Owner))
                {
                    int reach = guard.RangeTo(unit);
                    double offset = ZAiGeometry.Distance(guard, fort);
                    if (offset <= Math.Max(180, reach))
                        radius = Math.Max(radius, (int)Math.Ceiling(offset) + reach + 32);
                }
            if (ZAiGeometry.DistanceSquared(unit, fort.CenterX, fort.CenterY) <= (long)(radius + 70) * (radius + 70))
                return false;
            double bearing = Math.Atan2(unit.CenterY - fort.CenterY, unit.CenterX - fort.CenterX);
            double best = double.PositiveInfinity;
            for (int step = 0; step < 16; step++)
            {
                int offset = step % 2 == 0 ? -step / 2 : (step + 1) / 2;
                double angle = bearing + offset * Math.PI / 8;
                int x = fort.CenterX + (int)(Math.Cos(angle) * radius);
                int y = fort.CenterY + (int)(Math.Sin(angle) * radius);
                if (InWithdrawalArea(unit, x, y) || SiegePositionInUse(x, y)) continue;
                bool claimed = false;
                foreach (var other in siegeCrew)
                    if (siegeMoves.TryGetValue(other, out var move) &&
                        Math.Abs(move.Order.x - x) + Math.Abs(move.Order.y - y) < 40)
                    {
                        claimed = true;
                        break;
                    }
                if (claimed) continue;
                double eta = SalvageTravel(unit, x, y, before: best);
                if (eta >= best || !CanSurviveFortApproach(unit, fort, x, y, eta, .40)) continue;
                best = eta;
                order = ZWaypoint.Move(x, y);
            }
            return double.IsFinite(best);
        }

        bool FindAssemblyPoint(ZObject unit, ZObject fort, out ZWaypoint order)
        {
            order = default;
            double distance = ZAiGeometry.Distance(unit, fort);
            int ring = Math.Max(unit.AttackRadius + 110, 340);
            if (distance < ring + 100) return false;
            double approach = Math.Max(ring, distance - 300);
            double angle = Math.Atan2(unit.CenterY - fort.CenterY, unit.CenterX - fort.CenterX);
            for (int bearing = 0; bearing < 5; bearing++)
            {
                int offset = bearing % 2 == 0 ? -bearing / 2 : (bearing + 1) / 2;
                double direction = angle + offset * .16;
                int x = fort.CenterX + (int)(Math.Cos(direction) * approach);
                int y = fort.CenterY + (int)(Math.Sin(direction) * approach);
                if (InWithdrawalArea(unit, x, y) || stalledSiegePositions.TryGetValue(unit, out var blocked) &&
                    Math.Abs(blocked.X - x) + Math.Abs(blocked.Y - y) <= 48) continue;
                bool occupied = false;
                foreach (var other in siegeCrew)
                    if (siegeMoves.TryGetValue(other, out var move) &&
                        Math.Abs(move.Order.x - x) + Math.Abs(move.Order.y - y) < 40)
                    {
                        occupied = true;
                        break;
                    }
                if (occupied) continue;
                if (ThreatAlongMove(unit, x, y, includeFixed: false) != null) continue;
                double arrival = SalvageTravel(unit, x, y, before: 38);
                if (!CanSurviveFortApproach(unit, fort, x, y, arrival, .33)) continue;
                order = ZWaypoint.Move(x, y);
                return true;
            }
            return false;
        }

        bool HasSiegeAdvantage(ZObject fort)
        {
            if (strategicRatio < 1.55 || friendlyFieldPower <= hostileFieldPower) return false;
            double attack = 0, defense = 0;
            foreach (var unit in units)
                if (unit.CanAttack() && !unit.Stunned && !IsFortGuard(unit)) attack += ZAiCombat.Power(unit);
            foreach (var guard in enemies)
                if (guard.IsUnit && world.AreAllied(guard.Owner, fort.Owner))
                    defense += ZAiCombat.Power(guard);
            return attack > Math.Max(1, defense) * (sight.HasLimitedInformation ? 3 : 2);
        }

        bool ClosingOnProductionFlag(ZObject unit)
        {
            if (unit.Waypoints.Count == 0 || unit.Waypoints[0].mode != WpMode.Move ||
                world.Get(unit.Waypoints[0].refId) is not { Type: "flag" } flag ||
                world.AreAllied(team, flag.Owner) || !world.CanCaptureFlag(team, flag) ||
                ZAiGeometry.DistanceSquared(unit, flag.CenterX, flag.CenterY) > 250L * 250) return false;
            foreach (var site in flag.LinkedObjects)
                if (site.IsProducer && !site.IsFort && !site.Destroyed)
                {
                    return CanSecureProductionFlag(unit, flag, out _);
                }
            return false;
        }

        void ReviewSiegeProgress()
        {
            releasedSiegeUnits.Clear();
            foreach (var (unit, move) in siegeMoves)
            {
                if (world.Time - move.CheckedAt >= 6) releasedSiegeUnits.Add(unit);
            }
            foreach (var unit in releasedSiegeUnits)
            {
                var move = siegeMoves[unit];
                bool stoppedShort = move.Target != null && Alive(move.Target) && unit.Waypoints.Count == 0 &&
                    !unit.WithinAttackRadius(move.Target);
                bool held = unit.Waypoints.Count != 0 && MaintainsDefense(unit, move.Order) &&
                    (move.Target == null ? unit.AttackObject == null : !unit.WithinAttackRadius(move.Target));
                if (stoppedShort || held && Math.Abs(unit.CenterX - move.X) + Math.Abs(unit.CenterY - move.Y) < 12)
                    stalledSiegePositions[unit] = (move.Order.x, move.Order.y, world.Time + 14);
                siegeMoves[unit] = (move.Order, move.Target, move.Fort, unit.CenterX, unit.CenterY, world.Time);
            }
            releasedSiegeUnits.Clear();
            foreach (var (unit, blocked) in stalledSiegePositions)
                if (world.Time >= blocked.Until || !Alive(unit) || unit.Owner != team) releasedSiegeUnits.Add(unit);
            foreach (var unit in releasedSiegeUnits) stalledSiegePositions.Remove(unit);
        }

        bool HasFortEntrant(ZObject fort)
        {
            foreach (var unit in units)
                if (SalvageOrder(unit, fort, WpMode.EnterFort)) return true;
            return false;
        }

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
                if (finish < best)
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
                    if (suppression >= best) continue;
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
            double committedDamage = 0;
            foreach (var shooter in siegeFire)
            {
                var unit = shooter.Unit;
                bool alreadyFiring = unit.Waypoints.Count != 0 && unit.Waypoints[0].mode == WpMode.Attack &&
                    unit.Waypoints[0].refId == target.Id;
                if (!alreadyFiring && !Issue(unit, target, WpMode.Attack, reason: target == screenedFort ?
                    "Concentrate fire on the fort" : "Suppress the gate together")) continue;
                orders.Reserve(unit.Id);
                committedDamage += shooter.Damage + shooter.Firepower * Math.Max(0, best + 1 - shooter.FirstHit);
                if (committedDamage >= target.Health) break;
            }
            return committedDamage >= target.Health;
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
                if (orders.IsReserved(unit.Id) || unit == sortieCrew || unit.Stunned || unit.BehaviorDodging ||
                    !entering && (!unit.CanOverwriteWP() || HasMissionOtherThanCombat(unit)) ||
                    !EligibleAssault(unit) || suppressed == null && !CanOrderFortEntry(unit, fort) || InWithdrawalArea(unit, x, y)) continue;
                double deadline = entering ? limit : arrival;
                double eta = SalvageTravel(unit, x, y, boarding: true, before: deadline);
                if (eta >= deadline ||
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

        double EstimateSiegeFire(ZObject target, ZObject fort, double horizon, bool advance = false,
            bool sustained = false, bool extendedApproach = false, bool wholeArmy = false)
        {
            siegeFire.Clear();
            if (horizon <= 0) return double.PositiveInfinity;
            siegeCandidates.Clear();
            foreach (var unit in units)
            {
                if (orders.IsReserved(unit.Id) || unit == sortieCrew || unit.Stunned || unit.BehaviorDodging ||
                    !unit.CanOverwriteWP() || HasMissionOtherThanCombat(unit) ||
                    advance && (ClosingOnProductionFlag(unit) || WithdrawalInProgress(unit)) ||
                    !unit.CanAttackObject(target) || !SafeShot(unit, target)) continue;
                var (x, y) = unit.WithinAttackRadius(target) ? (unit.CenterX, unit.CenterY) : FiringApproach(unit, target);
                double arrival = SalvageTravel(unit, x, y, before: horizon);
                if (!double.IsFinite(arrival)) continue;
                siegeCandidates.Add((unit, arrival));
            }
            if (advance)
                siegeCandidates.Sort((left, right) =>
                {
                    int order = left.EarliestArrival.CompareTo(right.EarliestArrival);
                    return order != 0 ? order : left.Unit.Id.CompareTo(right.Unit.Id);
                });
            foreach (var (unit, _) in siegeCandidates)
            {
                int x = unit.CenterX, y = unit.CenterY;
                double travel = 0;
                if (!unit.WithinAttackRadius(target) &&
                    (!advance || !FindSiegePosition(unit, target, fort, horizon, sustained, extendedApproach, wholeArmy,
                        out x, out y, out travel))) continue;
                double distance = Math.Sqrt(ZAiGeometry.DistanceSquared(target, x, y));
                double impact = Math.Max(travel, unit.AiWeaponWait) +
                    (unit.DamageIsMissile ? distance / Math.Max(1, unit.MissileSpeed) : 0);
                if (impact >= horizon) continue;
                if (target == fort && !CanBombardFortFrom(unit, fort, x, y)) continue;
                if ((!extendedApproach || travel == 0) &&
                    !CanHoldSiegePosition(unit, fort, target, x, y, travel, horizon, sustained)) continue;
                double firepower = ZAiCombat.Firepower(unit);
                siegeFire.Add(new SiegeShooter(unit, impact, firepower * unit.AttackSpeed, firepower, x, y));
            }
            siegeFire.Sort((left, right) =>
            {
                int order = left.FirstHit.CompareTo(right.FirstHit);
                return order != 0 ? order : left.Unit.Id.CompareTo(right.Unit.Id);
            });
            double remaining = target.Health, last = 0, rate = 0;
            foreach (var shooter in siegeFire)
            {
                if (rate > 0 && last + remaining / rate < shooter.FirstHit) return last + remaining / rate;
                remaining -= rate * (shooter.FirstHit - last) + shooter.Damage;
                if (remaining <= 0) return shooter.FirstHit;
                last = shooter.FirstHit;
                rate += shooter.Firepower;
            }
            return rate > 0 ? last + remaining / rate : double.PositiveInfinity;
        }

        bool CanHoldSiegePosition(ZObject unit, ZObject fort, ZObject target, int x, int y, double travel,
            double horizon, bool sustained) =>
            SiegePositionDamage(unit, fort, target, x, y, travel, horizon, sustained) <
                unit.Health * (sustained && target == fort ? 1 : .8);

        double SiegePositionDamage(ZObject unit, ZObject fort, ZObject target, int x, int y, double travel,
            double horizon, bool sustained)
        {
            if (travel > 0 && ThreatAlongMove(unit, x, y, includeFixed: false) != null)
                return double.PositiveInfinity;
            double firingWindow = sustained ? Math.Min(12, horizon - travel) : horizon - travel;
            if (target.Kind == ZKind.Cannon)
            {
                double flight = unit.DamageIsMissile
                    ? Math.Sqrt(ZAiGeometry.DistanceSquared(target, x, y)) / Math.Max(1, unit.MissileSpeed) : 0;
                double expectedShot = ZAiCombat.Firepower(unit) * unit.AttackSpeed;
                double bursts = Math.Ceiling(target.Health / Math.Max(1, expectedShot));
                double suppression = Math.Max(0, unit.AiWeaponWait - travel) +
                    Math.Max(0, bursts - 1) * unit.AttackSpeed + flight;
                firingWindow = Math.Min(firingWindow, suppression + .5);
            }
            double damage = FortWeaponExposure(unit, fort, x, y, travel + firingWindow) +
                (travel > 0 ? RouteDamage(unit, x, y, travel) : 0);
            foreach (var guard in enemies)
            {
                if (guard.IsUnit && world.AreAllied(fort.Owner, guard.Owner) && guard.CanAttackObject(unit) &&
                    ZAiGeometry.DistanceSquared(guard, x, y) <= (long)guard.RangeTo(unit) * guard.RangeTo(unit) &&
                    !world.EngageBarrierBetween(guard.CenterX, guard.CenterY, x, y))
                    damage += ZAiCombat.Firepower(guard) * firingWindow;
            }
            return damage;
        }

        bool FindSiegePosition(ZObject unit, ZObject target, ZObject fort, double finishHorizon, bool sustained,
            bool extendedApproach, bool wholeArmy, out int x, out int y, out double arrival)
        {
            x = y = 0;
            double horizon = wholeArmy ? finishHorizon : extendedApproach ? 80 : sustained ? 32 : 12;
            arrival = horizon;
            int approach = unit.AttackRadius + (sustained ? 650 : 250);
            if (target.IsFort && !unit.HasExplosives() ||
                !wholeArmy &&
                ZAiGeometry.DistanceSquared(unit, target.CenterX, target.CenterY) > (long)approach * approach) return false;
            double angle = Math.Atan2(unit.CenterY - target.CenterY, unit.CenterX - target.CenterX);
            int reach = unit.RangeTo(target);
            int range = Math.Max(1, reach - 16);
            int wallOffset = target.ReachToWalls ? Math.Min(target.WidthPix, target.HeightPix) / 2 : 0;
            if (extendedApproach && unit.Waypoints.Count != 0 && siegeMoves.TryGetValue(unit, out var current) &&
                current.Target == target && MaintainsDefense(unit, current.Order) &&
                CanUsePosition(current.Order.x, current.Order.y))
            {
                double time = SalvageTravel(unit, current.Order.x, current.Order.y, before: horizon);
                if (time < horizon && time < finishHorizon &&
                    CanHoldSiegePosition(unit, fort, target, current.Order.x, current.Order.y, time, finishHorizon,
                        sustained))
                {
                    x = current.Order.x;
                    y = current.Order.y;
                    arrival = time;
                    return true;
                }
            }
            double best = horizon;
            int bearingCount = extendedApproach ? 16 : sustained ? 5 : 3;
            double angleStep = extendedApproach ? Math.PI / 8 : Math.PI / 5;
            for (int bearing = 0; bearing < bearingCount; bearing++)
            {
                int offset = bearing % 2 == 0 ? -bearing / 2 : (bearing + 1) / 2;
                double direction = angle + offset * angleStep;
                int px = target.CenterX + (int)(Math.Cos(direction) * (range + wallOffset));
                int py = target.CenterY + (int)(Math.Sin(direction) * (range + wallOffset));
                if (!CanUsePosition(px, py)) continue;
                double time = SalvageTravel(unit, px, py, before: Math.Min(best, finishHorizon));
                if (!double.IsFinite(time) || target == fort && !CanBombardFortFrom(unit, fort, px, py)) continue;
                double score = time;
                if (extendedApproach)
                {
                    double damage = SiegePositionDamage(unit, fort, target, px, py, time, finishHorizon, sustained);
                    if (damage >= unit.Health * (sustained && target == fort ? 1 : .8)) continue;
                    score += 12 * damage / Math.Max(1, unit.Health);
                }
                if (score >= best) continue;
                best = score;
                arrival = time;
                x = px;
                y = py;
            }
            return arrival < horizon;

            bool CanUsePosition(int px, int py) => unit.InPlannedReach(target, px, py, reach) &&
                !world.EngageBarrierBetween(px, py, target.CenterX, target.CenterY) &&
                (!unit.LosActive || world.Sight.ClearFrom(px, py, world.Sight.ExemptOf(unit), target)) &&
                (!stalledSiegePositions.TryGetValue(unit, out var blocked) ||
                    Math.Abs(blocked.X - px) + Math.Abs(blocked.Y - py) > 48) &&
                !SiegePositionInUse(px, py) && !AssignedSiegePositionInUse(px, py);
        }

        bool AssignedSiegePositionInUse(int x, int y)
        {
            foreach (var unit in siegeCrew)
            {
                int px = unit.CenterX, py = unit.CenterY;
                if (siegeMoves.TryGetValue(unit, out var move) && MaintainsDefense(unit, move.Order))
                    (px, py) = (move.Order.x, move.Order.y);
                if (Math.Abs(px - x) + Math.Abs(py - y) < 40) return true;
            }
            return false;
        }

        bool SiegePositionInUse(int x, int y)
        {
            foreach (var assigned in siegeFire)
                if (Math.Abs(assigned.X - x) + Math.Abs(assigned.Y - y) < 40) return true;
            return false;
        }

        enum VictoryTarget { Any, Fort, LastEnemy }

        bool TryFinishOpposition(ZObject unit, VictoryTarget objective = VictoryTarget.Any, double fortHorizon = 8)
        {
            bool skilled = level >= ZBotDifficulty.Skilled;
            bool fortOnly = objective == VictoryTarget.Fort;
            bool urgent = AfterOpening && objective != VictoryTarget.Any;
            ZObject best = null;
            double quickest = fortOnly ? fortHorizon : 60;
            if (objective != VictoryTarget.Any) quickest = Math.Min(quickest, fortResponseDeadline);
            double firepower = Math.Max(1, ZAiCombat.Firepower(unit));

            // Only units seen at this observation are candidates. The world still decides who has been eliminated.
            int finishThreshold = skilled ? 3 : level == ZBotDifficulty.Alright ? 2 : 1;
            if (level == ZBotDifficulty.Skilled && strategicRatio >= 1.75 && !EmergencyAtHome) finishThreshold = 6;
            if (!fortOnly && observedOpposition > 0 && observedOpposition <= finishThreshold)
            {
                foreach (var target in enemies)
                {
                    if (!ZWorld.CountsForElimination(target) || !unit.CanAttackObject(target) || !SafeShot(unit, target)) continue;
                    double distance = ZAiGeometry.Distance(unit, target);
                    bool inRange = unit.WithinAttackRadius(target);
                    double arrival = inRange ? 0 : Math.Max(0, distance - unit.AttackRadius) /
                        Math.Max(1, Math.Min(unit.MoveSpeed, unit.AiFormationSpeedLimit));
                    double time = arrival + target.Health / firepower;
                    double exchange = level == ZBotDifficulty.Zod ? Engagement(unit, target) :
                        ZAiCombat.Exchange(unit, target, skilled) * LocalSupport(unit, target);
                    if (time >= quickest || exchange < .85 || !CanCommitAttack(unit, target, exchange) ||
                        !inRange && !Reachable(unit, target.CenterX, target.CenterY, 6)) continue;
                    if (!inRange && level >= ZBotDifficulty.Skilled)
                    {
                        double firstShot = TimeToFire(unit, target, quickest);
                        var (x, y) = FiringApproach(unit, target);
                        if (firstShot >= quickest) continue;
                        double incoming = RouteDamage(unit, x, y, firstShot) / Math.Max(1, unit.Health);
                        if (incoming >= .65 || target.Kind == ZKind.Cannon && incoming >= .40 &&
                            !HasTimelyCoveringFire(unit, target, firstShot)) continue;
                        time = firstShot + target.Health / firepower;
                        if (time >= quickest) continue;
                    }
                    best = target;
                    quickest = time;
                }
            }

            bool prioritizeFort = AfterOpening && fortOnly;
            if (objective != VictoryTarget.LastEnemy && (prioritizeFort || tuning.AdvancedTacticChance > 0) && unit.HasExplosives())
            {
                foreach (var fort in enemies)
                {
                    if (!fort.IsFort || !prioritizeFort && !AllowsTactic(Tactic.FortBombardment, unit.Id, fort.Id) ||
                        !unit.CanAttackObject(fort) || !fort.GetCreationMovePoint(out int x, out int y) ||
                        ZAiGeometry.DistanceSquared(unit, fort.CenterX, fort.CenterY) > 360L * 360) continue;

                    double killTime = Math.Max(unit.AttackSpeed, fort.Health / firepower);
                    double incoming = 0;
                    foreach (var guard in enemies)
                    {
                        if (!world.AreAllied(guard.Owner, fort.Owner) || !GuardsGate(guard, fort, x, y)) continue;
                        bool returnsFire = guard.CanAttackObject(unit) && guard.WithinAttackRadius(unit);
                        if (returnsFire) incoming += ZAiCombat.Firepower(guard);
                        if (fortOnly || !unit.CanAttackObject(guard) ||
                            !SafeShot(unit, guard) || !unit.WithinAttackRadius(guard)) continue;
                        double suppression = Math.Max(unit.AttackSpeed, guard.Health / firepower);
                        double exchange = Engagement(unit, guard);
                        if (suppression >= quickest || !CanCommitAttack(unit, guard, exchange) ||
                            returnsFire && exchange < 1.05) continue;
                        best = guard;
                        quickest = suppression;
                    }
                    if (killTime >= quickest || !CanBombardFortFrom(unit, fort, unit.CenterX, unit.CenterY) ||
                        InWithdrawalArea(unit, fort.CenterX, fort.CenterY) ||
                        !unit.WithinAttackRadius(fort) || !SafeShot(unit, fort) ||
                        incoming * killTime + FortWeaponExposure(unit, fort, unit.CenterX, unit.CenterY, killTime) >=
                            unit.Health * .65) continue;
                    best = fort;
                    quickest = killTime;
                }
            }

            if (best == null) return false;
            // Leave a damaged survivor available for the safe capture pass instead of a remote chase.
            bool preserveRunner = level == ZBotDifficulty.Zod && AfterOpening && !EmergencyAtHome &&
                best.IsMobile && !unit.WithinAttackRadius(best) && !best.WithinAttackRadius(unit) &&
                DamagedWithoutRepair(unit) && !IsFortGuard(unit);
            if (level == ZBotDifficulty.Zod && !EmergencyAtHome && best.IsMobile &&
                !unit.WithinAttackRadius(best) && !best.WithinAttackRadius(unit) &&
                captureCircuit.TryGetValue(unit, out var flag) && GoingToFlag(unit, flag) &&
                CanUseFlankFlag(unit, flag))
            {
                double travel = SalvageTravel(unit, flag.CenterX, flag.CenterY, boarding: true, before: quickest);
                if (Math.Max(travel, world.FlagChangedAt(flag) + world.FlagHoldSec - world.Time) < quickest &&
                    CanCompleteFlagRun(unit, flag, travel, requireClearWin: true))
                {
                    orders.Reserve(unit.Id);
                    return true;
                }
            }
            if ((prioritizeFort || preserveRunner) && HasEarlierTerritoryCapture(unit, quickest)) return false;
            if (unit.Waypoints.Count > 0 && unit.Waypoints[0].mode == WpMode.Attack &&
                unit.Waypoints[0].refId == best.Id)
            {
                if (urgent) orders.Reserve(unit.Id);
                return true;
            }
            return Issue(unit, best, WpMode.Attack, urgent: urgent);
        }

        bool HasTimelyCoveringFire(ZObject unit, ZObject target, double firstShot)
        {
            if (EmergencyAtHome) return false;
            foreach (var ally in units)
            {
                if (ally == unit || ally.Stunned || HasMissionOtherThanCombat(ally) ||
                    !ally.CanAttackObject(target) || !SafeShot(ally, target) ||
                    ally.AttackObject != null && ally.AttackObject != target ||
                    ZAiGeometry.DistanceSquared(ally, unit.CenterX, unit.CenterY) > 180L * 180) continue;
                double eta = TimeToFire(ally, target, firstShot);
                if (eta >= firstShot) continue;
                var (x, y) = FiringApproach(ally, target);
                if (RouteDamage(ally, x, y, eta) < ally.Health * .40) return true;
            }
            return false;
        }

    }
}

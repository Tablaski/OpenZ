using System;

namespace OpenZ.Sim
{
    public sealed partial class ZWorld
    {
        internal bool UseAi2026FormationCommitment { get; set; } = true;
    }

    internal sealed partial class ZAi2026
    {
        const double FormationContactGrace = 2;

        void CommitFormationCombat(NearbyFormation formation, ZObject target)
        {
            if (!world.UseAi2026FormationCommitment) return;
            if (formation.CombatTarget == null) formation.CommittedUntil = world.Time + ZAiOrders.FormationSeconds;
            formation.CombatTarget = target;
            formation.CombatQuietAt = world.Time + FormationContactGrace;
        }

        bool IsCommittedFormation(NearbyFormation formation) => world.UseAi2026FormationCommitment &&
            (world.Time < formation.CommittedUntil || formation.CombatTarget != null);

        bool HasCommittedFormation(ZObject unit) => world.UseAi2026FormationCommitment &&
            formationOf.TryGetValue(unit, out var formation) && IsCommittedFormation(formation) && !DetachedFromFormation(unit);

        bool InEngagedFormation(ZObject unit) => world.UseAi2026FormationCommitment &&
            formationOf.TryGetValue(unit, out var formation) && formation.CombatStarted && !DetachedFromFormation(unit);

        (ZObject Target, ZObject Member) FindFormationCombatContact(NearbyFormation formation, ZObject required)
        {
            ZObject target = null, nearest = null;
            double bestValue = 0;
            long bestDistance = long.MaxValue;
            foreach (var enemy in enemies)
            {
                if (required != null && enemy != required || !Alive(enemy) || !enemy.IsUnit || enemy.IsMinion) continue;
                double value = MobileBuildValue(enemy);
                if (value < bestValue) continue;
                foreach (var member in formation.Members)
                {
                    if (DetachedFromFormation(member) || !member.CanAttackObject(enemy)) continue;
                    long distance = ZAiGeometry.DistanceSquared(enemy, member.CenterX, member.CenterY);
                    double reach = enemy.Kind == ZKind.Cannon && enemy.CanAttackObject(member)
                        ? Math.Max(FormationThreatRadius, enemy.RangeTo(member) + ContactLeadDistance(member, enemy))
                        : FormationThreatRadius;
                    if (distance > reach * reach || value == bestValue && distance >= bestDistance ||
                        world.EngageBarrierBetween(enemy.CenterX, enemy.CenterY, member.CenterX, member.CenterY)) continue;
                    (target, nearest, bestValue, bestDistance) = (enemy, member, value, distance);
                }
            }
            return (target, nearest);
        }

        void ReviewFormationCommitment(NearbyFormation formation)
        {
            if (!world.UseAi2026FormationCommitment) return;
            ZObject contact = null;
            bool pursuing = false;
            double value = 0;
            foreach (var enemy in enemies)
            {
                if (!Alive(enemy) || !enemy.IsUnit || enemy.IsMinion || enemy.Stunned) continue;
                foreach (var member in formation.Members)
                {
                    if (!Alive(member) || member.Owner != team || DetachedFromFormation(member) ||
                        ZAiGeometry.DistanceSquared(enemy, member.CenterX, member.CenterY) > FormationThreatRadius * FormationThreatRadius ||
                        world.EngageBarrierBetween(enemy.CenterX, enemy.CenterY, member.CenterX, member.CenterY)) continue;
                    if (enemy == formation.CombatTarget && (IsClosingOn(member, enemy) ||
                        EngagingGroupTarget(member, enemy) || enemy.WithinAttackRadius(member))) pursuing = true;
                    bool exchanging = member.AttackObject == enemy && member.WithinAttackRadius(enemy) ||
                        enemy.CanAttackObject(member) && enemy.WithinAttackRadius(member) && IsClosingOn(member, enemy);
                    if (!exchanging) continue;
                    double enemyValue = EnemyCombatValue(enemy);
                    if (enemyValue > value) (contact, value) = (enemy, enemyValue);
                    break;
                }
            }
            if (contact != null)
            {
                if (!pursuing) CommitFormationCombat(formation, contact);
                formation.CombatQuietAt = world.Time + FormationContactGrace;
                formation.CombatStarted |= formation.Members.Exists(member => Alive(member) && !DetachedFromFormation(member) &&
                    (member.AttackObject == contact && member.WithinAttackRadius(contact) || UnderActiveFire(member)));
            }
            else if (pursuing)
                formation.CombatQuietAt = world.Time + FormationContactGrace;
            else if (world.Time >= formation.CombatQuietAt && formation.CombatTarget != null &&
                (!Alive(formation.CombatTarget) || world.Time >= formation.CommittedUntil))
            {
                formation.CombatTarget = null;
                formation.CombatStarted = false;
                formation.CommittedUntil = 0;
            }
        }

        void ReviewCommittedFormationAttacks()
        {
            if (!world.UseAi2026FormationCommitment) return;
            ClaimFreeHeavyEquipment();
            foreach (var formation in nearbyFormations)
                if (formation.CombatStarted) TryFormationCombatException(formation);
            for (int i = synchronizedAttacks.Count - 1; i >= 0; i--)
            {
                var attack = synchronizedAttacks[i];
                if (!attack.FormationOpportunity || !world.UseAi2026TacticalGroups) continue;
                if (ContinueCommittedFormationAttack(attack)) continue;
                CancelSynchronizedAttack(attack);
                synchronizedAttacks.RemoveAt(i);
            }
        }

        double FormationExceptionRadius(double productionValue)
        {
            double grunt = world.S.Unit("grunt")?.build_time ?? 72;
            double launcher = world.S.Unit("missile_launcher")?.build_time ?? 373;
            return 48 * Math.Sqrt(Math.Clamp((productionValue - grunt) / Math.Max(1, launcher - grunt), 0, 1));
        }

        double FormationExceptionValue(ZObject unit, ZObject target, WpMode mode, out ZObject producer)
        {
            producer = null;
            if (target == null || !Alive(target) ||
                !sight.CanSee(target.CenterX, target.CenterY, target.IsMobile)) return 0;
            bool flag = mode == WpMode.Move && target.Type == "flag";
            if (!flag && (!unit.IsRobot || target.Owner != Team.Neutral)) return 0;
            if (flag && (world.AreAllied(team, target.Owner) || !world.CanCaptureFlag(team, target))) return 0;
            double value = 0;
            if (mode == WpMode.Enter && target.CanBeEntered()) value = MobileBuildValue(target);
            if (mode == WpMode.PickupGrenades && target.Type == "grenades" && target.Grenades > 0 && unit.CanPickupGrenades())
                value = world.S.Unit("grunt")?.build_time ?? 72;
            if (!flag && value <= 0) return 0;

            double distance = Math.Sqrt(ZAiGeometry.DistanceSquared(unit, target.CenterX, target.CenterY));
            int reach = Math.Min(target.WidthPix, target.HeightPix) / 2;
            if (flag) reach += Math.Min(unit.WidthPix, unit.HeightPix) / 2;
            double extra = Math.Max(0, distance - reach);
            bool valuableEquipment = mode == WpMode.Enter && HighValueRushEquipment(target);
            double radius = flag ? 48 : valuableEquipment ? FormationThreatRadius : 2 * FormationExceptionRadius(value);
            if (!valuableEquipment && extra > radius) return 0;
            if (valuableEquipment) return FreeHeavyEquipmentArrival(unit, target) < double.PositiveInfinity ? value : 0;
            double arrival = RushClaimTime(unit, target, 4, useCurrentPath: false);
            if (!double.IsFinite(arrival) || arrival * Math.Max(1, unit.UncoordinatedAiTravelSpeed) > radius + reach ||
                RouteDamage(unit, target.CenterX, target.CenterY, arrival) >= unit.Health) return 0;
            if (!flag) return value;
            double captureAt = Math.Max(arrival, world.FlagChangedAt(target) + world.FlagHoldSec - world.Time);
            foreach (var building in target.LinkedObjects)
            {
                if (!building.IsProducer || building.IsFort || building.Owner != target.Owner || !building.Building ||
                    building.ProductionProgress <= 1d / 3 || building.ProductionTimeLeft <= captureAt ||
                    !sight.CanSee(building.CenterX, building.CenterY, false)) continue;
                double cost = world.S.Unit(building.CurUnit)?.build_time ?? 0;
                if (cost <= value || extra > FormationExceptionRadius(cost)) continue;
                (value, producer) = (cost, building);
            }
            return value;
        }

        double FreeHeavyEquipmentArrival(ZObject unit, ZObject equipment)
        {
            if (!unit.IsRobot || !equipment.CanBeEntered() || !HighValueRushEquipment(equipment) ||
                !sight.CanSee(equipment.CenterX, equipment.CenterY, true))
                return double.PositiveInfinity;
            // Recover the time spent diverting this runner before the equipment could be replaced.
            double gain = MobileBuildValue(equipment) - MobileBuildValue(unit);
            double deadline = Math.Min(CaptureDeadline(unit), gain / 2);
            if (formationOf.TryGetValue(unit, out var group) && IsCommittedFormation(group))
                deadline = Math.Min(deadline, group.CommittedUntil - world.Time);
            if (deadline <= 0 || !double.IsFinite(SalvageTravel(unit, equipment.CenterX, equipment.CenterY,
                true, deadline))) return double.PositiveInfinity;
            double arrival = RushClaimTime(unit, equipment, deadline, useCurrentPath: false);
            if (!double.IsFinite(arrival) ||
                RouteDamage(unit, equipment.CenterX, equipment.CenterY, arrival + tuning.Tactics) > 0 ||
                IncomingEscapeBlast(world.PendingMissiles, unit, equipment.CenterX, equipment.CenterY, arrival) > 0 ||
                IncomingEscapeBlast(world.QueuedMissiles, unit, equipment.CenterX, equipment.CenterY, arrival) > 0)
                return double.PositiveInfinity;
            // A distant pickup is not free when a local flag could be secured on the way.
            if (level == ZBotDifficulty.Zod && AfterOpening)
                foreach (var flag in objectives)
                {
                    if (flag.Type != "flag" || assigned.ContainsKey(flag.Id) || !CanUseFlankFlag(unit, flag)) continue;
                    double detour = SalvageTravel(unit, flag.CenterX, flag.CenterY, true, arrival);
                    if (detour >= arrival || !CanTakeFlagAndExit(unit, flag, detour, out _)) continue;
                    double onward = RouteTimeFrom(unit, flag.CenterX, flag.CenterY,
                        equipment.CenterX, equipment.CenterY, boarding: true);
                    if (detour + onward <= arrival + tuning.Tactics || lostTerritory.ContainsKey(flag) ||
                        flag.LinkedObjects.Exists(site => site.IsProducer && !site.IsFort && !site.Destroyed))
                        return double.PositiveInfinity;
                }
            foreach (var enemy in enemies)
                if (!enemy.IsMinion && (enemy.IsRobot && BoardEta(enemy, equipment, hostile: true) <= arrival + tuning.Tactics ||
                    enemy.CanAttackObject(unit) &&
                    TimeToThreatenPosition(enemy, unit, equipment.CenterX, equipment.CenterY, arrival + tuning.Tactics) <=
                        arrival + tuning.Tactics)) return double.PositiveInfinity;
            return arrival;
        }

        readonly System.Collections.Generic.List<(ZObject Unit, ZObject Equipment, double Arrival)> equipmentOptions = new();

        void ClaimFreeHeavyEquipment()
        {
            equipmentOptions.Clear();
            foreach (var candidate in objectives)
            {
                if (!HighValueRushEquipment(candidate) || !candidate.CanBeEntered() || assigned.ContainsKey(candidate.Id)) continue;
                foreach (var unit in units)
                {
                    if (!CanPlanUnit(unit) || unit == fortReserve || unit == sortieCrew ||
                        HasProductionRaidOrder(unit) || ClosingOnProductionFlag(unit)) continue;
                    double arrival = FreeHeavyEquipmentArrival(unit, candidate);
                    if (double.IsFinite(arrival)) equipmentOptions.Add((unit, candidate, arrival));
                }
            }
            equipmentOptions.Sort((a, b) =>
            {
                int order = a.Arrival.CompareTo(b.Arrival);
                if (order == 0) order = a.Unit.Id.CompareTo(b.Unit.Id);
                return order != 0 ? order : a.Equipment.Id.CompareTo(b.Equipment.Id);
            });
            foreach (var (runner, equipment, _) in equipmentOptions)
            {
                if (!CanPlanUnit(runner) || assigned.ContainsKey(equipment.Id)) continue;
                var waypoint = new ZWaypoint { mode = WpMode.Enter, refId = equipment.Id,
                    x = equipment.CenterX, y = equipment.CenterY };
                if (!orders.SendFormationException(runner, waypoint, "Secure a free Heavy Tank or MSLR", equipment)) continue;
                if (formationOf.TryGetValue(runner, out var formation))
                {
                    formationDetachedOrders[runner] = runner.Waypoints[0];
                    RefreshFormationPace(formation);
                }
                orders.Reserve(runner.Id);
                break;
            }
        }

        void TryFormationCombatException(NearbyFormation formation)
        {
            if (formation.Members.Exists(member => formationDetachedOrders.ContainsKey(member))) return;
            ZObject runner = null, choice = null, producer = null;
            WpMode choiceMode = WpMode.None;
            double best = 0;
            foreach (var target in objectives)
            {
                var mode = RushClaimMode(target);
                if (mode is not (WpMode.Move or WpMode.Enter or WpMode.PickupGrenades)) continue;
                foreach (var member in formation.Members)
                {
                    if (!CanPlanUnit(member) || DetachedFromFormation(member) ||
                        mode != WpMode.Enter && ZAiGeometry.DistanceSquared(member, target.CenterX, target.CenterY) >
                            FormationThreatRadius * FormationThreatRadius ||
                        assigned.TryGetValue(target.Id, out int claims) && claims > 0) continue;
                    double value = FormationExceptionValue(member, target, mode, out var factory);
                    if (value <= 0) continue;
                    double score = value / (1 + ZAiGeometry.Distance(member, target) / 48);
                    if (score <= best) continue;
                    (runner, choice, producer, choiceMode, best) = (member, target, factory, mode, score);
                }
            }
            if (runner == null) return;
            var waypoint = new ZWaypoint { mode = choiceMode, refId = choice.Id, x = choice.CenterX, y = choice.CenterY };
            if (!orders.SendFormationException(runner, waypoint, producer != null
                ? "Deny nearby production while the formation holds" : "Secure nearby equipment while the formation holds", producer ?? choice)) return;
            if (producer != null) productionRaids[choice] = (runner, producer, producer.CurUnit, producer.ProductionCycle);
            formationDetachedOrders[runner] = runner.Waypoints[0];
            RefreshFormationPace(formation);
            orders.Reserve(runner.Id);
        }

        // A stationary ally short of a firing lane is not an arrival if the volley still needs this shooter.
        internal bool NeedsFiringPost(ZObject unit, ZWaypoint order)
        {
            if (level != ZBotDifficulty.Zod || !order.aiPlanned || order.mode != WpMode.Move || order.refId >= 0)
                return false;
            foreach (var attack in synchronizedAttacks)
            {
                if (attack.Formation == null || !Alive(attack.Target) || !enemies.Contains(attack.Target) ||
                    unit.WithinAttackRadius(attack.Target)) continue;
                foreach (var lane in attack.Lanes)
                {
                    if (lane.Unit != unit || lane.Released || lane.Route.Count == 0 ||
                        lane.Post.x != order.x || lane.Post.y != order.y) continue;
                    int tolerance = lane.Screen || attack.MobileScreen ? FormationScreenPostTolerance : 16;
                    return ZAiGeometry.DistanceSquared(unit, order.x, order.y) > tolerance * tolerance;
                }
            }
            return false;
        }

        bool ContinueCommittedFormationAttack(SynchronizedAttack attack)
        {
            var formation = attack.Formation;
            var target = attack.Target;
            if (formation == null || !nearbyFormations.Contains(formation) || EmergencyAtHome && !formation.CombatStarted ||
                !Alive(target) || !enemies.Contains(target) ||
                formation.CombatTarget != null && formation.CombatTarget != target ||
                !attack.FormationVolleyStarted && world.Time >= attack.Deadline &&
                !attack.Lanes.Exists(l => BelongsToAttack(l.Unit) &&
                    (l.Unit.WithinAttackRadius(target) || UnderActiveFire(l.Unit))) ||
                world.Time >= attack.StartedAt + ZAiOrders.FormationSeconds) return false;

            if (attack.FormationVolleyStarted && attack.Lanes.TrueForAll(lane =>
                !BelongsToAttack(lane.Unit) || !lane.Unit.CanAttackObject(target) ||
                EngagingGroupTarget(lane.Unit, target))) return false;

            int shooters = 0, ready = 0;
            AttackLane screen = null;
            foreach (var lane in attack.Lanes)
            {
                var unit = lane.Unit;
                if (!BelongsToAttack(unit))
                {
                    unit.AiWaitingForFormationVolley = false;
                    continue;
                }
                if (lane.Screen)
                {
                    screen ??= lane;
                    continue;
                }
                if (!unit.CanAttackObject(target)) continue;
                shooters++;
                if (!unit.Stunned && !unit.BehaviorDodging && unit.WithinAttackRadius(target) &&
                    unit.AiWeaponWait <= tuning.Tactics && SafeShot(unit, target)) ready++;
            }
            if (shooters < (screen != null || attack.FormationVolleyStarted ? 1 : 2)) return false;
            if (!attack.FormationVolleyStarted && attack.Lanes.Exists(l => !BelongsToAttack(l.Unit) &&
                (!l.Screen || !l.Started))) return false;
            bool screenReady = screen == null || UnderActiveFire(screen.Unit) || target.WithinAttackRadius(screen.Unit);
            if (attack.MobileScreen && !attack.ScreenDrewFire)
            {
                if (screen == null) return false;
                attack.ScreenDrewFire = target.AiWeaponWait > 0 &&
                    world.Time - attack.StartedAt >= target.AttackSpeed - target.AiWeaponWait - ZConst.TICK;
            }
            bool incoming = attack.Lanes.Exists(lane => BelongsToAttack(lane.Unit) &&
                (target.AttackObject == lane.Unit && target.WithinAttackRadius(lane.Unit) || UnderActiveFire(lane.Unit)));
            // A moving tank can leave every planned arc while the relief group is still crossing.
            // Only abandon a post once its lane has started. An unassigned waiting
            // member can already be at its initial position when the plan is adopted.
            if (!incoming && !attack.FormationVolleyStarted && !attack.MobileScreen &&
                level >= ZBotDifficulty.Skilled && IsTankThreat(target) && ready < shooters &&
                world.Time >= attack.StartedAt + tuning.Tactics &&
                attack.Lanes.Exists(l => l.Started && IsTankThreat(l.Unit) && BelongsToAttack(l.Unit) &&
                    !l.Unit.WithinAttackRadius(target) && MaintainsDefense(l.Unit, l.Post) &&
                    !l.Unit.IsMoving && !l.Unit.InPlannedReach(target, l.Post.x, l.Post.y, l.Unit.RangeTo(target)) &&
                    !PursuerEnteringLane(l)))
                return false;

            // A waiting interceptor can reach its post before the pursuer enters the planned arc.
            bool PursuerEnteringLane(AttackLane lane)
            {
                if (attack.HostileRoute == null || world.Time >= attack.Deadline) return false;
                // Waiting for a predicted crossing cannot cover an exposed partner
                // when nobody can fire and no screen protects the approach.
                if (ready == 0 && screen == null) return false;
                int range = lane.Unit.RangeTo(target);
                double dx = lane.Post.x - target.CenterX, dy = lane.Post.y - target.CenterY;
                return SquaredDistance(lane.Post.x, lane.Post.y, attack.TargetX, attack.TargetY) <= range * range &&
                    dx * target.Dx + dy * target.Dy > 0 &&
                    Math.Sqrt(dx * dx + dy * dy) <= range + target.AiTravelSpeed * (attack.Deadline - world.Time);
            }

            bool volley = screenReady && (ready == shooters || screen != null && ScreenHasFollowUp(attack, screen)) ||
                attack.FormationVolleyStarted || incoming;
            formationOrders.Clear();
            foreach (var lane in attack.Lanes)
            {
                var unit = lane.Unit;
                if (!BelongsToAttack(unit)) continue;
                if (!CanPlanUnit(unit))
                {
                    if (!volley && !unit.BehaviorDodging && !EngagingGroupTarget(unit, target) &&
                        !MaintainsDefense(unit, lane.Post)) return false;
                    continue;
                }
                unit.AiWaitingForFormationVolley = !volley && (!lane.Screen || world.Time < attack.StartedAt + lane.Delay);
                int postTolerance = lane.Screen || attack.MobileScreen ? FormationScreenPostTolerance : 16;
                bool keepLane = target.Kind == ZKind.Cannon && target.DamageRadius > 0 && !unit.WithinAttackRadius(target);
                if (attack.MobileScreen && !lane.Screen && !attack.ScreenDrewFire && lane.Assembly is ZWaypoint post)
                    formationOrders.Add((unit, post));
                else if ((!keepLane || volley && unit.Waypoints.Count == 0 &&
                    ZAiGeometry.DistanceSquared(unit, lane.Post.x, lane.Post.y) <= 16L * 16) &&
                    (volley || lane.Screen && target.WithinAttackRadius(unit) && unit.WithinAttackRadius(target)) &&
                    unit.CanAttackObject(target) && SafeShot(unit, target))
                    formationOrders.Add((unit, new ZWaypoint { mode = WpMode.Attack, refId = target.Id,
                        x = target.CenterX, y = target.CenterY, attackTo = true }));
                else if ((!attack.MobileScreen || lane.Screen || attack.ScreenDrewFire || lane.Entry > screen.Entry) &&
                    world.Time >= attack.StartedAt + lane.Delay &&
                    (!lane.Screen || attack.MobileScreen || ready == shooters ||
                        !target.WithinAttackRadius(unit) && ScreenHasFollowUp(attack, lane)) &&
                    ZAiGeometry.DistanceSquared(unit, lane.Post.x, lane.Post.y) > postTolerance * postTolerance)
                    formationOrders.Add((unit, lane.Post));
                else if (unit.Waypoints.Count != 0 && !MaintainsDefense(unit, lane.Post) &&
                    (keepLane || !EngagingGroupTarget(unit, target)) && !orders.StopForFormation(unit, target)) return false;
            }
            if (formationOrders.Count != 0 && !SendFormationOrders(volley ? "Fire together at the committed target" :
                "Take a firing lane against the common target", objective: target, screen: screen?.Unit)) return false;
            attack.FormationVolleyStarted |= volley;
            formation.CombatStarted |= volley;
            foreach (var lane in attack.Lanes)
                if (BelongsToAttack(lane.Unit))
                {
                    if (attack.MobileScreen) lane.Unit.AiFormationSpeedLimit = double.PositiveInfinity;
                    lane.Started |= MaintainsDefense(lane.Unit, lane.Post);
                    orders.Reserve(lane.Unit.Id);
                }
            return true;

            bool BelongsToAttack(ZObject unit) => Alive(unit) && unit.Owner == team &&
                formationOf.TryGetValue(unit, out var group) && group == formation && !DetachedFromFormation(unit);
        }
    }
}

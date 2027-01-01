using System;
using System.Collections.Generic;

namespace OpenZ.Sim
{
    internal sealed partial class ZAi2026
    {
        readonly struct ObservedApproach
        {
            internal readonly WpMode Mode;
            internal readonly int Target, X, Y, StartX, StartY;
            internal readonly double Since;
            internal ObservedApproach(ZWaypoint order, int x, int y, double since, int startX, int startY)
            {
                Mode = order.mode;
                Target = order.refId;
                X = x;
                Y = y;
                Since = since;
                StartX = startX;
                StartY = startY;
            }
        }

        readonly Dictionary<int, ObservedApproach> seenApproaches = new();
        readonly Dictionary<ZObject, ObservedApproach> confirmedApproaches = new();
        // Fast local protection must not change the evidence used to replan the entire front.
        readonly Dictionary<ZObject, ZObject> closingArmor = new();
        readonly Dictionary<(int Enemy, int Zone), double> observedRouteZones = new();
        readonly List<int> forgottenApproaches = new();
        sealed class ApproachReposition
        {
            internal ZObject Threat;
            internal ZWaypoint Post;
            internal TacticalGroup ReceivingGroup;
            internal double EvidenceUntil;
        }

        readonly Dictionary<ZObject, ApproachReposition> approachRepositions = new();
        readonly List<ZObject> finishedApproachRepositions = new();

        double ApproachObservationDelay => level switch
        {
            ZBotDifficulty.Noob => 4.8, ZBotDifficulty.Alright => 3.2, ZBotDifficulty.Skilled => 1.5, _ => 1.5
        };

        double ApproachHorizon => level switch
        {
            ZBotDifficulty.Noob => 13, ZBotDifficulty.Alright => 18, ZBotDifficulty.Skilled => 22, _ => 28
        };

        double ApproachEvidenceGrace => level == ZBotDifficulty.Zod ? 1.5 : 2;

        int ApproachObservationRange => level switch
        {
            ZBotDifficulty.Noob => 360, ZBotDifficulty.Alright => 450, ZBotDifficulty.Skilled => 540, _ => 640
        };

        void ObserveHostileApproaches()
        {
            confirmedApproaches.Clear();
            closingArmor.Clear();
            observedRouteZones.Clear();
            if (!world.UseAi2026ObservedApproaches)
            {
                seenApproaches.Clear();
                return;
            }
            forgottenApproaches.Clear();
            foreach (var id in seenApproaches.Keys) forgottenApproaches.Add(id);
            foreach (var enemy in enemies)
            {
                if (!enemy.IsMobile || !enemy.CanMove || enemy.Stunned || enemy.BehaviorDodging ||
                    enemy.Waypoints.Count == 0) continue;
                var order = enemy.Waypoints[0];
                // A visible follower can still be running for our gate after its leader engages.
                // Apply the same movement evidence and observation delay as for the leader.
                if (enemy.IsMinion && (!sight.HasLimitedInformation || order.mode != WpMode.EnterFort ||
                    home == null || order.refId != home.Id)) continue;
                if (order.mode is WpMode.None or WpMode.Dodge) continue;
                if (order.mode == WpMode.Agro) order.mode = WpMode.Attack;
                int x = order.x, y = order.y;
                if (order.mode == WpMode.Attack)
                {
                    var target = world.Get(order.refId);
                    if (target == null || !world.AreAllied(team, target.Owner) || !Alive(target) ||
                        enemy.WithinAttackRadius(target) || !InApproachObservationRange(enemy, target)) continue;
                    x = target.CenterX;
                    y = target.CenterY;
                }
                else if (sight.HasLimitedInformation && order.mode == WpMode.EnterFort && home != null && order.refId == home.Id)
                {
                    // Entry paths end at the gate. The building centre can be impassable.
                    if (!InApproachObservationRange(enemy, home) || !home.GetCreationMovePoint(out x, out y)) continue;
                }
                else if (!NearApproachObservationArea(enemy)) continue;
                if (x < 0 || y < 0 || x >= world.Map.WidthPix || y >= world.Map.HeightPix) continue;
                forgottenApproaches.Remove(enemy.Id);
                bool consistent = seenApproaches.TryGetValue(enemy.Id, out var previous) && previous.Mode == order.mode &&
                    previous.Target == order.refId && (order.mode == WpMode.Attack ||
                        Math.Abs(previous.X - x) <= 24 && Math.Abs(previous.Y - y) <= 24);
                var intent = new ObservedApproach(order, x, y, consistent ? previous.Since : world.Time,
                    consistent ? previous.StartX : enemy.CenterX, consistent ? previous.StartY : enemy.CenterY);
                seenApproaches[enemy.Id] = intent;
                if (!contacts.TryGetValue(enemy.Id, out var motion) ||
                    motion.Vx * motion.Vx + motion.Vy * motion.Vy < 9) continue;
                if (level == ZBotDifficulty.Zod && enemy.Waypoints[0].mode == WpMode.Attack &&
                    IsTankThreat(enemy) && world.Get(intent.Target) is ZObject victim &&
                    (enemy.CenterX - intent.StartX) * (double)(x - intent.StartX) +
                    (enemy.CenterY - intent.StartY) * (double)(y - intent.StartY) > 0 &&
                    ObservedClosingMotion(victim, enemy))
                    closingArmor[enemy] = victim;
                if (world.Time - intent.Since < ApproachObservationDelay ||
                    ZAiGeometry.DistanceSquared(enemy, intent.StartX, intent.StartY) < 14L * 14 ||
                    motion.Vx * motion.PreviousVx + motion.Vy * motion.PreviousVy <= 0 &&
                    !enemy.PathPlannedFor(enemy.Waypoints[0])) continue;
                confirmedApproaches[enemy] = intent;
                ObserveRouteTerritories(enemy, enemy.Waypoints[0]);
            }
            foreach (int id in forgottenApproaches) seenApproaches.Remove(id);
        }

        void ObserveRouteTerritories(ZObject enemy, ZWaypoint order)
        {
            if (world.Map.zones.Count == 0 || !enemy.PathPlannedFor(order)) return;
            // Only keep territory crossings and coarse time bands, never prospective firing positions.
            int currentZone = world.GetZoneIndex(enemy.CenterX, enemy.CenterY);
            int x = enemy.CenterX, y = enemy.CenterY;
            double elapsed = 0;
            var (nextX, nextY) = enemy.CurrentTarget;
            if (!ReadLeg(nextX, nextY)) return;
            if (enemy.PathPoints is not { } points) return;
            foreach (var point in points)
                if (!ReadLeg(point.x, point.y)) break;

            bool ReadLeg(int endX, int endY)
            {
                double dx = endX - x, dy = endY - y;
                double length = Math.Sqrt(dx * dx + dy * dy);
                if (length < 1) return true;
                double speed = NaturalRushSpeed(enemy), pace = enemy.AiFormationSpeedLimit;
                int samples = Math.Max(1, (int)Math.Ceiling(length / 32));
                for (int step = 1; step <= samples; step++)
                {
                    double fraction = step / (double)samples;
                    int px = x + (int)(dx * fraction), py = y + (int)(dy * fraction);
                    double eta = elapsed + RushLegTime(enemy, x, y, px, py, speed, pace);
                    if (eta > ApproachHorizon) return false;
                    int zone = world.GetZoneIndex(px, py);
                    if (zone >= 0 && zone != currentZone)
                        observedRouteZones.TryAdd((enemy.Id, zone), Math.Max(3, Math.Ceiling(eta / 3) * 3));
                }
                elapsed += RushLegTime(enemy, x, y, endX, endY, speed, pace);
                x = endX;
                y = endY;
                return true;
            }
        }

        bool InApproachObservationRange(ZObject enemy, ZObject subject) =>
            ZAiGeometry.DistanceSquared(enemy, subject.CenterX, subject.CenterY) <=
                (long)ApproachObservationRange * ApproachObservationRange;

        bool NearApproachObservationArea(ZObject enemy)
        {
            foreach (var flag in world.Flags)
                if (world.AreAllied(team, flag.Owner) && InApproachObservationRange(enemy, flag)) return true;
            foreach (var unit in units)
                if (InApproachObservationRange(enemy, unit)) return true;
            return false;
        }

        double ObservedApproachArrival(ZObject enemy, ZObject subject, out double confidence, bool capture = false,
            bool includeTerritory = true)
        {
            confidence = 0;
            if (!confirmedApproaches.TryGetValue(enemy, out var intent) ||
                !InApproachObservationRange(enemy, subject)) return double.PositiveInfinity;
            bool destinationHint = intent.Mode is WpMode.Move or WpMode.ForceMove or WpMode.Attack or WpMode.EnterFort;
            bool direct = destinationHint && intent.Target == subject.Id;
            if (capture && intent.Mode is not (WpMode.Move or WpMode.ForceMove)) return double.PositiveInfinity;
            bool flag = subject.Type == "flag";
            double reach = capture ? 20 : flag ? 96 : enemy.RangeTo(subject);
            var motion = contacts[enemy.Id];
            double speed = Math.Sqrt(motion.Vx * motion.Vx + motion.Vy * motion.Vy);
            double subjectX = subject.CenterX - enemy.CenterX, subjectY = subject.CenterY - enemy.CenterY;
            double ahead = (subjectX * motion.Vx + subjectY * motion.Vy) / speed;
            double across = Math.Abs(subjectX * motion.Vy - subjectY * motion.Vx) / speed;
            bool onAxis = ahead > 0 && across <= (capture ? 36 : 76) &&
                !world.EngageBarrierBetween(enemy.CenterX, enemy.CenterY, subject.CenterX, subject.CenterY);
            double eta = double.PositiveInfinity;
            bool projectedOnly = false;
            bool routeTerritoryOnly = false;
            if (!direct)
            {
                double dx = intent.X - subject.CenterX, dy = intent.Y - subject.CenterY;
                int subjectZone = flag && !capture && includeTerritory ? world.GetZoneIndex(subject.CenterX, subject.CenterY) : -1;
                bool sameTerritory = subjectZone >= 0 && world.GetZoneIndex(intent.X, intent.Y) == subjectZone;
                if (!destinationHint || !sameTerritory && dx * dx + dy * dy > reach * reach ||
                    !capture && world.EngageBarrierBetween(intent.X, intent.Y, subject.CenterX, subject.CenterY))
                {
                    // Track the visible approach to the nearer sector. The destination may be a feint.
                    if (capture) return double.PositiveInfinity;
                    var route = ObjectiveRoute(enemy, intent.X, intent.Y);
                    if (onAxis) eta = RouteTimeWithin(enemy, route, subject.CenterX, subject.CenterY, reach);
                    if (!double.IsFinite(eta) && subjectZone >= 0 && observedRouteZones.TryGetValue((enemy.Id, subjectZone), out double routeBand))
                    {
                        eta = routeBand;
                        routeTerritoryOnly = true;
                    }
                    if (!double.IsFinite(eta)) return double.PositiveInfinity;
                    projectedOnly = true;
                    onAxis = true;
                }
            }
            if (!projectedOnly)
            {
                var (x, y) = intent.Mode == WpMode.Attack && direct
                    ? FiringApproach(enemy, subject) : (intent.X, intent.Y);
                eta = SalvageTravel(enemy, x, y, boarding: capture, before: ApproachHorizon);
            }
            if (eta >= ApproachHorizon) return double.PositiveInfinity;
            double stable = Math.Min(world.Time - motion.HeadingSince, world.Time - intent.Since - ApproachObservationDelay);
            double persistence = Math.Clamp(stable / 7, 0, 1);
            double proximity = Math.Clamp(1 - eta / ApproachHorizon, 0, 1);
            confidence = Math.Min(1, .30 + .46 * proximity + .21 * persistence + (onAxis ? .18 : 0));
            if (onAxis && eta <= 6 && !projectedOnly) confidence = Math.Max(confidence, .96 - .10 * eta / 6);
            if (projectedOnly) confidence *= .85;
            if (routeTerritoryOnly) confidence = Math.Min(.70, confidence);
            return eta;
        }

        ZObject ObservedOrderTarget(ZObject enemy, WpMode mode)
        {
            if (!confirmedApproaches.TryGetValue(enemy, out var intent) || intent.Mode != mode ||
                world.Get(intent.Target) is not ZObject target || !Alive(target) || !world.AreAllied(team, target.Owner)) return null;
            return double.IsFinite(ObservedApproachArrival(enemy, target, out double confidence)) && confidence >= .72 ? target : null;
        }

        ZObject ObservedUnitThreat(ZObject unit, out double arrival, double threshold = .50)
        {
            arrival = double.PositiveInfinity;
            ZObject threat = null;
            foreach (var (enemy, _) in confirmedApproaches)
            {
                if (!enemy.CanAttackObject(unit)) continue;
                double eta = ObservedApproachArrival(enemy, unit, out double confidence);
                if (eta >= arrival || confidence < threshold) continue;
                threat = enemy;
                arrival = eta;
            }
            return threat;
        }

        double VisibleArmorArrival(ZObject enemy, ZObject unit)
        {
            if (!IsTankThreat(enemy) || enemy.Stunned || !enemy.CanAttackObject(unit) ||
                !contacts.TryGetValue(enemy.Id, out var motion) ||
                world.Time - motion.HeadingSince < Math.Min(1.6, ApproachObservationDelay)) return double.PositiveInfinity;
            double dx = unit.CenterX - enemy.CenterX, dy = unit.CenterY - enemy.CenterY;
            double distance = Math.Sqrt(dx * dx + dy * dy);
            double range = ApproachFiringReach(enemy, unit);
            double closing = (dx * motion.Vx + dy * motion.Vy) / Math.Max(1, distance);
            if (closing < 4 || distance > range + 170 ||
                world.EngageBarrierBetween(enemy.CenterX, enemy.CenterY, unit.CenterX, unit.CenterY)) return double.PositiveInfinity;
            if (confirmedApproaches.TryGetValue(enemy, out var intent) &&
                intent.Mode is WpMode.Move or WpMode.ForceMove)
            {
                var route = ObjectiveRoute(enemy, intent.X, intent.Y);
                double contact = RouteTimeWithin(enemy, route, unit.CenterX, unit.CenterY, range);
                return contact <= 10 ? contact : double.PositiveInfinity;
            }
            return TimeToThreatenPosition(enemy, unit, unit.CenterX, unit.CenterY, 10, requireApproach: true);
        }

        static double ApproachFiringReach(ZObject enemy, ZObject unit) =>
            enemy.RangeTo(unit) + Math.Min(18, enemy.DamageRadius * .4);

        ZObject ObservedRouteInterception(ZObject unit, int x, int y, bool boarding, double limit,
            out double arrival, out int fireX, out int fireY)
        {
            // A confirmed visible order supports a longer projection than motion alone.
            bool knownOrders = level == ZBotDifficulty.Zod && !sight.HasLimitedInformation;
            arrival = Math.Min(limit, knownOrders ? ApproachHorizon : ApproachHorizon * .4);
            fireX = fireY = 0;
            if (confirmedApproaches.Count == 0 || arrival <= 0) return null;

            List<(int X, int Y, double Time)> route = null;
            ZObject threat = null;
            foreach (var (enemy, intent) in confirmedApproaches)
            {
                if (!enemy.CanAttackObject(unit) || !InApproachObservationRange(enemy, unit)) continue;
                double range = ApproachFiringReach(enemy, unit);
                var motion = contacts[enemy.Id];
                double speed = Math.Sqrt(motion.Vx * motion.Vx + motion.Vy * motion.Vy);
                double reach = range + 2 * arrival * (Math.Max(speed, RushSpeed(enemy)) + RushSpeed(unit));
                if (ZAiGeometry.DistanceSquared(enemy, unit.CenterX, unit.CenterY) > reach * reach) continue;
                route ??= ObjectiveExposureRoute(unit, x, y, boarding);
                if (route == null || route.Count < 2) return null;
                bool knowsOrder = level >= ZBotDifficulty.Skilled && !sight.HasLimitedInformation &&
                    intent.Mode != WpMode.Attack;
                double lookAhead = knowsOrder ? arrival : Math.Min(arrival, ApproachHorizon * .4);
                int goalX = knowsOrder ? intent.X : Math.Clamp(enemy.CenterX + (int)(motion.Vx * lookAhead), 0, world.Map.WidthPix - 1);
                int goalY = knowsOrder ? intent.Y : Math.Clamp(enemy.CenterY + (int)(motion.Vy * lookAhead), 0, world.Map.HeightPix - 1);
                var hostileRoute = ObjectiveRoute(enemy, goalX, goalY,
                    boarding: knowsOrder && intent.Mode is WpMode.Enter or WpMode.EnterFort);
                int segment = 1, hostileSegment = 1;
                for (double time = 0; time < lookAhead && time <= route[route.Count - 1].Time; time += .75)
                {
                    var (px, py) = SampleObjectiveRoute(route, time, ref segment);
                    var (ex, ey) = hostileRoute == null ? (enemy.CenterX, enemy.CenterY) :
                        SampleObjectiveRoute(hostileRoute, time, ref hostileSegment);
                    if (time < enemy.AiWeaponWait) continue;
                    double dx = px - ex, dy = py - ey;
                    bool canFire = dx * dx + dy * dy <= range * range &&
                        !world.EngageBarrierBetween(ex, ey, px, py) &&
                        (!enemy.LosActive || world.Sight.Clear(ex, ey, world.Sight.ExemptOf(enemy), px, py, 0));
                    // A unit already heading toward the corridor can turn off its current route to fire.
                    if (!canFire && level >= ZBotDifficulty.Skilled &&
                        (px - enemy.CenterX) * motion.Vx + (py - enemy.CenterY) * motion.Vy > 0)
                        canFire = TimeToThreatenPosition(enemy, unit, px, py, time + tuning.Tactics,
                            out ex, out ey, requireApproach: true) <= time + tuning.Tactics;
                    if (!canFire || !UnfavorableApproach(unit, enemy) && !LosesImminentContact(unit, enemy, time)) continue;
                    arrival = time;
                    (fireX, fireY) = (ex, ey);
                    threat = enemy;
                    break;
                }
            }
            return threat;
        }

        static (int X, int Y) SampleObjectiveRoute(List<(int X, int Y, double Time)> route, double time, ref int segment)
        {
            if (route.Count == 1) return (route[0].X, route[0].Y);
            segment = Math.Max(1, segment);
            while (segment + 1 < route.Count && route[segment].Time < time) segment++;
            var start = route[segment - 1];
            var end = route[segment];
            double progress = Math.Clamp((time - start.Time) / Math.Max(ZConst.TICK, end.Time - start.Time), 0, 1);
            return (start.X + (int)((end.X - start.X) * progress), start.Y + (int)((end.Y - start.Y) * progress));
        }

        void ReviewInterceptableObjectiveRoutes()
        {
            // A distant pickup does not protect a squad already under fire.
            if (level == ZBotDifficulty.Zod && AfterOpening)
                foreach (var unit in units)
                {
                    if (!unit.IsRobot || IsFortGuard(unit) || unit.PathMode != WpMode.Enter || !CanPlanUnit(unit) ||
                        world.Get(unit.Waypoints[0].refId) is not ZObject seat ||
                        orders.IsSuicideMission(unit, seat) || !UnderActiveFire(unit) ||
                        BoardEta(unit, seat, hostile: false, before: 3) < 3) continue;
                    foreach (var shooter in enemies)
                    {
                        if (shooter.AttackObject == null || (shooter.AttackObject.Leader ?? shooter.AttackObject) != unit ||
                            IsTankThreat(shooter) && !unit.HasExplosives() ||
                            !unit.CanAttackObject(shooter) || !unit.WithinAttackRadius(shooter) || !SafeShot(unit, shooter)) continue;
                        if (StandAndFight(unit, shooter, urgent: true)) break;
                    }
                }
            if (confirmedApproaches.Count == 0 || tuning.WithdrawalChance <= 0 || EmergencyAtHome) return;
            foreach (var unit in units)
            {
                if (!CanPlanUnit(unit) || unit == fortReserve || unit.Waypoints.Count == 0 ||
                    approachRepositions.ContainsKey(unit) || WithdrawalInProgress(unit)) continue;
                var order = unit.Waypoints[0];
                var target = world.Get(order.refId);
                if (target == null) continue;
                bool capture = order.mode == WpMode.Move && target.Type == "flag" && !world.AreAllied(team, target.Owner);
                if ((!capture && order.mode != WpMode.Enter) || orders.IsSuicideMission(unit, target) ||
                    capture && ClosingOnProductionFlag(unit)) continue;
                if (ObservedRouteInterception(unit, order.x, order.y, true, double.PositiveInfinity,
                        out double contact, out int fireX, out int fireY) is not ZObject threat || contact <= 0 ||
                    threat.WithinAttackRadius(unit) || AlreadyRetreating(unit, threat) || UnderActiveFire(unit)) continue;
                if (ReviewApproachFallback(unit, threat, fireX, fireY, contact) || orders.Stop(unit, target))
                    orders.Reserve(unit.Id);
            }
        }

        void ReviewConvergingArmor()
        {
            if (!ProactiveCombat || EmergencyAtHome || closingArmor.Count < 2) return;
            foreach (var unit in units)
            {
                if (!IsTankThreat(unit) || !unit.CanMove || !CanPlanUnit(unit) || IsFortGuard(unit) ||
                    unit.HumanDirectOrder || HoldingSalvageOrder(unit) || ClosingOnProductionFlag(unit)) continue;
                ZObject first = null, second = null;
                double arrival = double.PositiveInfinity, next = double.PositiveInfinity;
                foreach (var (foe, target) in closingArmor)
                {
                    if (target != unit || !foe.CanAttackObject(unit)) continue;
                    double eta = TimeToThreatenPosition(foe, unit, unit.CenterX, unit.CenterY, ApproachHorizon);
                    if (eta < arrival) { second = first; next = arrival; first = foe; arrival = eta; }
                    else if (eta < next) { second = foe; next = eta; }
                }
                if (second == null || arrival > 10 || next - arrival > 3 || first.WithinAttackRadius(unit) ||
                    HasFireSupport(unit, first) || HasFireSupport(unit, second)) continue;
                if (WithdrawalInProgress(unit)) { orders.Reserve(unit.Id); continue; }
                double fire = TimeToFire(unit, first, next);
                double impact = fire + Math.Max(0, Math.Ceiling((double)first.Health / Math.Max(1, unit.Damage)) - 1) *
                    unit.ReloadSeconds + (unit.DamageIsMissile ? unit.RangeTo(first) / Math.Max(1.0, unit.MissileSpeed) : 0);
                if (impact < next)
                {
                    var (postX, postY) = unit.WithinAttackRadius(first) ? (unit.CenterX, unit.CenterY) : FiringApproach(unit, first);
                    if (TimeToThreatenPosition(second, unit, postX, postY, impact) > impact) continue;
                }
                var (x, y) = FiringApproach(first, unit);
                if (ReviewApproachFallback(unit, first, x, y, arrival) ||
                    TryRetreat(unit, first, allowCover: true, requireEscape: true, anticipate: true, urgentExit: true))
                    orders.Reserve(unit.Id);
            }
        }

        void PrepareForHostileApproaches()
        {
            finishedApproachRepositions.Clear();
            foreach (var (unit, order) in approachRepositions)
            {
                if (!Alive(unit) || unit.Owner != team || !MaintainsDefense(unit, order.Post))
                    finishedApproachRepositions.Add(unit);
                else if (ZAiGeometry.DistanceSquared(unit, order.Post.x, order.Post.y) <= 24L * 24)
                {
                    var group = order.ReceivingGroup;
                    if (group != null && tacticalGroups.Contains(group) && Alive(group.Target) && enemies.Contains(group.Target))
                        AttachCoveredUnit(group, unit);
                    withdrawals.Remove(unit.Id);
                    activeWithdrawalMoves.Remove(unit);
                    finishedApproachRepositions.Add(unit);
                }
                else if (double.IsFinite(ObservedApproachArrival(order.Threat, unit, out double confidence)) && confidence >= .5 ||
                    enemies.Contains(order.Threat) && double.IsFinite(VisibleArmorArrival(order.Threat, unit)))
                    order.EvidenceUntil = world.Time + ApproachEvidenceGrace;
                else if (world.Time >= order.EvidenceUntil &&
                    (!enemies.Contains(order.Threat) || !order.Threat.WithinAttackRadius(unit)) && !orders.IsReserved(unit.Id) &&
                    !unit.BehaviorDodging && unit.CanOverwriteWP() && orders.Stop(unit, null))
                {
                    withdrawals.Remove(unit.Id);
                    activeWithdrawalMoves.Remove(unit);
                    finishedApproachRepositions.Add(unit);
                }
            }
            foreach (var unit in finishedApproachRepositions) approachRepositions.Remove(unit);
            if (tuning.WithdrawalChance <= 0) return;
            foreach (var unit in units)
            {
                if (orders.IsReserved(unit.Id) || unit.Stunned || unit.BehaviorDodging ||
                    !unit.CanOverwriteWP() || HasMissionOtherThanCombat(unit) || HoldingSalvageOrder(unit) ||
                    ClosingOnProductionFlag(unit) || WithdrawalInProgress(unit) || approachRepositions.ContainsKey(unit)) continue;
                var threat = ObservedUnitThreat(unit, out double arrival, threshold: .62);
                foreach (var enemy in enemies)
                {
                    if (enemy == threat) continue;
                    double visible = VisibleArmorArrival(enemy, unit);
                    if (visible >= arrival || enemy.WithinAttackRadius(unit)) continue;
                    threat = enemy;
                    arrival = visible;
                }
                if (threat == null || threat.WithinAttackRadius(unit) ||
                    CalibrateForecast(unit, threat, Engagement(unit, threat, assessDuel: false)) >= tuning.HoldRatio) continue;
                if (TryStartOrderedDuel(unit, minimumPursuers: 2)) continue;
                if (!AnticipatesContact(unit, threat)) continue;
                var (fireX, fireY) = confirmedApproaches.TryGetValue(threat, out var intent) &&
                    (intent.Mode != WpMode.Attack || intent.Target != unit.Id)
                    ? (intent.X, intent.Y) : FiringApproach(threat, unit);
                ReviewApproachFallback(unit, threat, fireX, fireY, arrival);
            }
        }

        bool ReviewApproachFallback(ZObject unit, ZObject threat, int enemyFireX, int enemyFireY, double arrival)
        {
            if (UnderActiveFire(unit)) return false;
            if (LastResortWithdrawal(unit, threat)) return BackOut(unit, threat, requireEscape: true, anticipate: true);
            double dx = unit.CenterX - threat.CenterX, dy = unit.CenterY - threat.CenterY;
            double length = Math.Max(1, Math.Sqrt(dx * dx + dy * dy));
            double best = double.NegativeInfinity;
            double timeToSafety = double.PositiveInfinity;
            int blocked = 0, late = 0, exposed = 0, tooClose = 0;
            ZWaypoint fallback = default;
            TacticalGroup receiving = null;
            foreach (var group in tacticalGroups)
            {
                if (group.Members.Count >= 3 || group.Members.Contains(unit)) continue;
                foreach (var cover in group.Members)
                {
                    if (!ProvidesFireSupport(cover, unit, threat) || cover.Health < cover.MaxHealth * .40 ||
                        ZAiGeometry.DistanceSquared(unit, cover.CenterX, cover.CenterY) > 310L * 310) continue;
                    int x = cover.CenterX + (int)(dx * 44 / length), y = cover.CenterY + (int)(dy * 44 / length);
                    ConsiderFallback(x, y, group);
                }
            }
            for (int step = 50; step <= 160; step += step < 100 ? 25 : 60)
            for (int side = -1; side <= 1; side++)
            {
                double lateral = step * .60;
                int x = unit.CenterX + (int)((dx * step - side * dy * lateral) / length);
                int y = unit.CenterY + (int)((dy * step + side * dx * lateral) / length);
                ConsiderFallback(x, y, null, requireCover: step < 100);
            }

            // Until this window, keep the current mission and only weigh the need for optional support.
            double margin = tuning.Tactics + (level == ZBotDifficulty.Zod ? 8 : level == ZBotDifficulty.Skilled ? 4 : 1.5);
            world.DebugDecision?.Invoke(unit, "AI 2026", $"Observed approach window: contact {arrival:F1}s, safe movement {timeToSafety:F1}s, margin {margin:F1}s; rejected {blocked}/{late}/{exposed}/{tooClose}");
            if (!double.IsFinite(best) || arrival > timeToSafety + margin ||
                !orders.SendWithdrawal(unit, fallback, urgent: false, reason: "Withdraw before the observed approach closes the safe route",
                    escapeConfirmed: (arrival <= timeToSafety + tuning.Tactics ||
                        unit.IsRobot && IsTankThreat(threat) && HasCommittedFormation(unit) && !InEngagedFormation(unit) &&
                        unit.Waypoints.Count > 0 && ZAiGeometry.DistanceSquared(threat, unit.Waypoints[0].x, unit.Waypoints[0].y) <
                            ZAiGeometry.DistanceSquared(threat, unit.CenterX, unit.CenterY)) && !HasImmediateFinishingShot(unit, threat))) return false;
            activeWithdrawalMoves[unit] = (threat, fallback);
            approachRepositions[unit] = new ApproachReposition
            {
                Threat = threat, Post = fallback, ReceivingGroup = receiving, EvidenceUntil = world.Time + ApproachEvidenceGrace
            };
            withdrawals[unit.Id] = (threat.Id, threat.CenterX, threat.CenterY, fallback.x, fallback.y, world.Time,
                Math.Min(8, arrival), ZAiGeometry.Distance(unit, threat), world.Time);
            return true;

            void ConsiderFallback(int x, int y, TacticalGroup group, bool requireCover = false)
            {
                bool cover = world.EngageBarrierBetween(enemyFireX, enemyFireY, x, y) ||
                    threat.LosActive && !world.Sight.Clear(enemyFireX, enemyFireY, world.Sight.ExemptOf(threat), x, y, 0);
                if (requireCover && !cover) return;
                if (!HasRetreatExit(unit, threat, x, y) || InWithdrawalArea(unit, x, y) ||
                    ThreatAlongMove(unit, x, y, considerLethalRisk: true) != null ||
                    ExposedCrateOnLeg(unit, x, y, arrival) != null) { blocked++; return; }
                double turn = RetreatTurnTime(unit, x, y);
                double eta = SalvageTravel(unit, x, y, before: arrival - turn) + turn;
                if (!double.IsFinite(eta)) { late++; return; }
                if (RouteDamage(unit, x, y, eta) > unit.Health * .30) { exposed++; return; }
                double gap = Math.Sqrt((double)(x - enemyFireX) * (x - enemyFireX) + (double)(y - enemyFireY) * (y - enemyFireY));
                if (gap < threat.RangeTo(unit) + 32 && !cover) { tooClose++; return; }
                double value = Math.Min(4, gap / 40) - eta * .65 + (group == null ? 0 : 2);
                foreach (var ally in allies)
                    if (ProvidesFireSupport(ally, unit, threat) && ZAiGeometry.DistanceSquared(ally, x, y) < 130L * 130)
                        value += Math.Min(1.5, ZAiCombat.Power(ally) / Math.Max(1, ZAiCombat.Power(threat)));
                if (value <= best) return;
                best = value;
                timeToSafety = eta;
                fallback = ZWaypoint.Move(x, y);
                receiving = group;
            }
        }
    }

    public sealed partial class ZWorld
    {
        public bool UseAi2026ObservedApproaches { get; set; } = true;
    }
}

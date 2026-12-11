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
            ZBotDifficulty.Noob => 4.8, ZBotDifficulty.Alright => 3.2, ZBotDifficulty.Skilled => 2.2, _ => 1.5
        };

        double ApproachHorizon => level switch
        {
            ZBotDifficulty.Noob => 13, ZBotDifficulty.Alright => 18, ZBotDifficulty.Skilled => 22, _ => 28
        };

        double ApproachEvidenceGrace => Math.Min(2, ApproachObservationDelay);

        int ApproachObservationRange => level switch
        {
            ZBotDifficulty.Noob => 360, ZBotDifficulty.Alright => 450, ZBotDifficulty.Skilled => 540, _ => 640
        };

        void ObserveHostileApproaches()
        {
            confirmedApproaches.Clear();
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
                if (!enemy.IsMobile || !enemy.CanMove || enemy.IsMinion || enemy.Stunned || enemy.BehaviorDodging ||
                    enemy.Waypoints.Count == 0) continue;
                var order = enemy.Waypoints[0];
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
                else if (!NearApproachObservationArea(enemy)) continue;
                if (x < 0 || y < 0 || x >= world.Map.WidthPix || y >= world.Map.HeightPix) continue;
                forgottenApproaches.Remove(enemy.Id);
                bool consistent = seenApproaches.TryGetValue(enemy.Id, out var previous) && previous.Mode == order.mode &&
                    previous.Target == order.refId && (order.mode == WpMode.Attack ||
                        Math.Abs(previous.X - x) <= 24 && Math.Abs(previous.Y - y) <= 24);
                var intent = new ObservedApproach(order, x, y, consistent ? previous.Since : world.Time,
                    consistent ? previous.StartX : enemy.CenterX, consistent ? previous.StartY : enemy.CenterY);
                seenApproaches[enemy.Id] = intent;
                if (world.Time - intent.Since < ApproachObservationDelay ||
                    ZAiGeometry.DistanceSquared(enemy, intent.StartX, intent.StartY) < 14L * 14 ||
                    !contacts.TryGetValue(enemy.Id, out var motion)) continue;
                if (motion.Vx * motion.Vx + motion.Vy * motion.Vy < 9 ||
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
            if (!ReadLeg(enemy.PathTargetX, enemy.PathTargetY)) return;
            if (enemy.PathPoints is not { } points) return;
            foreach (var point in points)
                if (!ReadLeg(point.x, point.y)) break;

            bool ReadLeg(int endX, int endY)
            {
                double dx = endX - x, dy = endY - y;
                double length = Math.Sqrt(dx * dx + dy * dy);
                if (length < 1) return true;
                double speed = Math.Max(1, enemy.AiTravelSpeed * world.Map.TileWalkSpeed((x + endX) / 2, (y + endY) / 2));
                int samples = Math.Max(1, (int)Math.Ceiling(length / 32));
                for (int step = 1; step <= samples; step++)
                {
                    double fraction = step / (double)samples;
                    double eta = elapsed + length * fraction / speed;
                    if (eta > ApproachHorizon) return false;
                    int zone = world.GetZoneIndex(x + (int)(dx * fraction), y + (int)(dy * fraction));
                    if (zone >= 0 && zone != currentZone)
                        observedRouteZones.TryAdd((enemy.Id, zone), Math.Max(3, Math.Ceiling(eta / 3) * 3));
                }
                elapsed += length / speed;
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
                    eta = onAxis && ahead / speed <= 16 ? Math.Max(0, ahead - reach * .65) / speed :
                        subjectZone >= 0 ? ObservedTerritoryArrival(enemy, motion, subjectZone, speed) : double.PositiveInfinity;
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

        double ObservedTerritoryArrival(ZObject enemy, Contact motion, int territory, double speed)
        {
            for (double step = 32; step <= Math.Min(240, speed * 16); step += 32)
            {
                double eta = step / speed;
                int x = enemy.CenterX + (int)(motion.Vx * eta), y = enemy.CenterY + (int)(motion.Vy * eta);
                if (world.EngageBarrierBetween(enemy.CenterX, enemy.CenterY, x, y)) break;
                if (world.GetZoneIndex(x, y) == territory) return eta;
            }
            return double.PositiveInfinity;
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
            double range = enemy.RangeTo(unit) + Math.Min(18, enemy.DamageRadius * .4);
            double closing = (dx * motion.Vx + dy * motion.Vy) / Math.Max(1, distance);
            if (closing < 4 || distance > range + 170 ||
                world.EngageBarrierBetween(enemy.CenterX, enemy.CenterY, unit.CenterX, unit.CenterY)) return double.PositiveInfinity;
            double eta = Math.Max(0, distance - range) / closing;
            return eta <= 10 ? eta : double.PositiveInfinity;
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
                !orders.Send(unit, fallback, reason: "Withdraw before the observed approach closes the safe route")) return false;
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

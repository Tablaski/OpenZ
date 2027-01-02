using System;
using System.Collections.Generic;

namespace OpenZ.Sim
{
    internal sealed partial class ZAi2026
    {
        bool ProactiveCombat => level == ZBotDifficulty.Zod && world.UseAi2026TacticalGroups &&
            world.UseAi2026ObservedApproaches;

        sealed class Hunt
        {
            public int X, Y;
            public double Until;
            public ZWaypoint? Transit;
            public ZObject Target;
            public ZWaypoint Order;
            public ZWaypoint? Reload;
        }

        readonly Dictionary<ZObject, Hunt> hunts = new();
        readonly List<ZObject> endedHunts = new();

        static double HuntValue(ZObject unit) => MobileBuildValue(unit) /
            (unit.IsRobot ? Math.Max(1, unit.World.S.Unit(unit.Type)?.group_amount ?? 1) : 1);

        bool HuntAvailable(ZObject unit) => CanPlanUnit(unit) && AvailableForSpacing(unit) &&
            !unit.ShowsCriticalTankDamage && !unit.PathInBuildingStage && !CommittedToCounterfire(unit) &&
            unit != sortieCrew && unit != diversionUnit && unit != flagDefense.Unit &&
            !rangeMoves.ContainsKey(unit) && (!hitAndRunAssignments.ContainsKey(unit.Id) || hunts.ContainsKey(unit));

        readonly List<(int X, int Y, double Time)> huntJourney = new();

        // Use the existing two-lane counterattack owner. Both first shots must be useful.
        void ReviewHuntVolley()
        {
            foreach (var target in enemies)
            {
                if (!target.IsMobile || target.IsMinion || !Alive(target) || !sight.CanSee(target.CenterX, target.CenterY) ||
                    CounterattackInProgress(target)) continue;
                counterfire.Clear();
                foreach (var unit in units)
                {
                    if (unit.IsMinion || hunts.ContainsKey(unit) || unit.Waypoints.Count > 1 ||
                        unit.Waypoints.Count == 1 && (unit.PathMode != WpMode.Move || unit.Waypoints[0].refId >= 0 ||
                            !unit.Waypoints[0].aiPlanned || unit.Waypoints[0].combatMove || unit.Waypoints[0].humanOrder) ||
                        !HuntAvailable(unit) || IsFrontCover(unit) || HoldingFront(unit) ||
                        !AfterOpening && ProtectOpeningEquipment(unit)) continue;
                    int radius = unit.RangeTo(target) + FormationThreatRadius;
                    if (ZAiGeometry.DistanceSquared(unit, target.CenterX, target.CenterY) > (long)radius * radius ||
                        !LocalCounterfire(unit, target, out var post) || post.Burst >= target.Health) continue;
                    counterfire.Add(post);
                }
                if (counterfire.Count < 2) continue;
                double best = double.PositiveInfinity;
                Counterfire lead = default, wing = default;
                for (int i = 0; i < counterfire.Count; i++)
                    for (int j = i + 1; j < counterfire.Count; j++)
                    {
                        var a = counterfire[i];
                        var b = counterfire[j];
                        double hit = Math.Max(a.Hit, b.Hit);
                        if (hit >= best || Math.Abs(a.Hit - b.Hit) > 3 || a.Burst + b.Burst < target.Health ||
                            CommittedFire(a.Unit, target, hit) >= target.Health ||
                            !CounterfireCanWin(target, a, b) ||
                            Cost(a, hit) + Cost(b, hit) > HuntValue(target) / 4) continue;
                        lead = a;
                        wing = b;
                        best = hit;
                    }
                if (!double.IsFinite(best)) continue;
                counterfire.Clear();
                counterfire.Add(lead);
                counterfire.Add(wing);
                var pair = new[] { lead.Unit, wing.Unit };
                if (TryCommitLocalCounterattack(target, out var members, pair))
                    localCounterattacks.Add((target, members, world.Time + best));

                double Cost(Counterfire post, double hit)
                {
                    var unit = post.Unit;
                    double duration = hit + HalfTurnTime(unit) + post.Exposure;
                    double loss = EvaluateRouteDamage(unit, post.X, post.Y, duration, false, out double crew, out _);
                    if (crew > 0 || loss >= unit.Health ||
                        IsTankThreat(unit) && unit.Health - loss <= .30 * unit.MaxHealth) return double.PositiveInfinity;
                    foreach (var enemy in enemies)
                        if (enemy != target && enemy.DamageIsMissile && enemy.CanAttackObject(unit) && Alive(enemy) &&
                            TimeToThreatenPosition(enemy, unit, post.X, post.Y, duration, true) <= duration)
                            return double.PositiveInfinity;
                    return HuntValue(unit) * loss / Math.Max(1, unit.Health);
                }
            }
        }

        // Avoid losing a ready first reply to a dodge that closes on impact.
        internal bool KeepPeerApproach(ZObject unit, ZObject peer, int x, int y, int tx, int ty) =>
            (x - tx) * (x - tx) + (y - ty) * (y - ty) <= ZAiGeometry.DistanceSquared(unit, tx, ty) &&
            IsTankThreat(unit) && unit.AiLastVolley.Target != peer.Id &&
            sight.CanSee(peer.CenterX, peer.CenterY, peer.IsMobile) &&
            !unit.PathUnreachable(peer) && !WithdrawalInProgress(unit);

        // Keep the native dodge roll and distance. Prefer a clear lane
        // that reduces blast exposure or formation overlap without worsening either.
        internal void SeparateArmorDodge(ZObject u, int attacker, int tx, int ty, int radius,
            double delay, int distance, ref int x, ref int y, bool escape = false)
        {
            if (level != ZBotDifficulty.Zod || u.Owner != team || !IsTankThreat(u) || radius <= 0 ||
                distance <= 0 || delay <= 0 || u.HumanDirectOrder || u.PathInBuildingStage ||
                world.Get(attacker) is not ZObject source || source.Owner == Team.Neutral ||
                world.AreAllied(source.Owner, team) || !sight.CanSee(source.CenterX, source.CenterY, source.IsMobile) ||
                !sight.CanSee(tx, ty)) return;
            double limit = (double)radius * radius;
            double bestGap = Clearance(x, y);
            if (escape)
            {
                var route = u.Waypoints[1];
                if (route.humanOrder || !IsTankThreat(source) || u.WithinAttackRadius(source) ||
                    source.RangeTo(u) <= u.RangeTo(source)) return;
                double startGap = ZAiGeometry.DistanceSquared(u, source.CenterX, source.CenterY);
                if (SquaredDistance(x, y, source.CenterX, source.CenterY) >= startGap ||
                    SquaredDistance(route.x, route.y, source.CenterX, source.CenterY) <= startGap) return;
                double risk = 0;
                foreach (var m in world.PendingMissiles)
                    if (sight.CanSee(m.x, m.y) && ZAiGeometry.DistanceSquared(u, m.x, m.y) <=
                        (double)(distance + m.radius) * (distance + m.radius))
                        risk += Math.Max(m.damage, m.areaDamage);
                if (risk >= u.Health) return;
                double remaining = double.PositiveInfinity, clearance = -1;
                for (int i = 0; i < 8; i++)
                {
                    double angle = i * Math.PI / 4;
                    int px = u.CenterX + (int)Math.Round(distance * Math.Cos(angle));
                    int py = u.CenterY + (int)Math.Round(distance * Math.Sin(angle));
                    double gap = SquaredDistance(px, py, source.CenterX, source.CenterY);
                    double next = SquaredDistance(px, py, route.x, route.y);
                    double score = Safety(px, py);
                    if (score < clearance || score == clearance && next >= remaining ||
                        gap <= Math.Max(startGap, (double)source.RangeTo(u) * source.RangeTo(u)) ||
                        Clearance(px, py) < bestGap || !IsolationPointOnMap(px, py) ||
                        !world.Path.DirectPathPossible(u.CenterX, u.CenterY, px, py, false, false)) continue;
                    x = px;
                    y = py;
                    remaining = next;
                    clearance = score;
                }
                return;
            }
            if (bestGap >= limit && Safety(x, y) >= limit) return;
            double currentRange = SquaredDistance(u.CenterX, u.CenterY, source.CenterX, source.CenterY);
            bool reversing = hitAndRunAssignments.ContainsKey(u.Id) &&
                SquaredDistance(x, y, source.CenterX, source.CenterY) > currentRange;
            double originalGap = bestGap, bestSafety = Safety(x, y);
            for (int i = 0; i < 8; i++)
            {
                double angle = i * Math.PI / 4;
                int px = u.CenterX + (int)Math.Round(distance * Math.Cos(angle));
                int py = u.CenterY + (int)Math.Round(distance * Math.Sin(angle));
                double gap = Clearance(px, py);
                if (u.AiWeaponWait <= 0 && SquaredDistance(px, py, source.CenterX, source.CenterY) > (double)u.RangeTo(source) * u.RangeTo(source)) continue;
                if (reversing && SquaredDistance(px, py, source.CenterX, source.CenterY) < currentRange) continue;
                if (gap < originalGap || !IsolationPointOnMap(px, py) ||
                    !world.Path.DirectPathPossible(u.CenterX, u.CenterY, px, py, false, false)) continue;
                double safety = Safety(px, py);
                if (safety < bestSafety || safety == bestSafety && gap <= bestGap || OtherBlast(px, py)) continue;
                bestSafety = safety;
                bestGap = gap;
                x = px;
                y = py;
            }

            double Clearance(int px, int py)
            {
                double gap = limit;
                foreach (var mate in allies)
                {
                    if (mate == u || !mate.IsMobile || !Alive(mate)) continue;
                    double dx = px - mate.CenterX - mate.Dx * delay;
                    double dy = py - mate.CenterY - mate.Dy * delay;
                    gap = Math.Min(gap, dx * dx + dy * dy);
                }
                return gap;
            }
            double Safety(int px, int py)
            {
                double dx = px - u.CenterX, dy = py - u.CenterY;
                double travel = u.AiTravelSpeed * (escape ? delay : Math.Max(0, delay - BlastTurnTime(u, px, py)));
                if (u.CenterX == tx && u.CenterY == ty)
                    return Math.Min(limit, Math.Min(travel * travel, dx * dx + dy * dy));
                double fraction = Math.Min(1, travel / Math.Max(1, Math.Sqrt(dx * dx + dy * dy)));
                double ax = u.CenterX + dx * fraction - tx, ay = u.CenterY + dy * fraction - ty;
                return Math.Min(limit, ax * ax + ay * ay);
            }
            bool OtherBlast(int px, int py)
            {
                foreach (var m in world.PendingMissiles)
                    if (m.team != team && m.radius > 0 && !(m.attackerId == attacker && m.x == tx && m.y == ty) &&
                        sight.CanSee(m.x, m.y) && SquaredDistance(px, py, m.x, m.y) < (double)m.radius * m.radius) return true;
                return false;
            }
        }

        static double BlastTurnTime(ZObject unit, int x, int y)
        {
            if (!IsTankThreat(unit) || !unit.BehaviorSteersHull) return 0;
            if (unit.BehaviorHeadingSet || unit.IsMoving) return RetreatTurnTime(unit, x, y);
            // Match the initial heading in ZObject.BehaviorVelocity before the first movement.
            if (unit.Behavior == null || !unit.Behavior.On(ZBehaviorKey.TurnFirst)) return 0;
            double facing = unit.FaceX != 0 || unit.FaceY != 0 ? Math.Atan2(unit.FaceY, unit.FaceX) : -Math.PI / 2;
            double diff = Math.Atan2(y - unit.CenterY, x - unit.CenterX) - facing;
            return Math.Acos(Math.Cos(diff)) * (HalfTurnTime(unit) / Math.PI) + TurnSafetyMargin;
        }

        // A unit firing on another target can still be inside a visible shell's blast.
        // Use the ordinary detour queue, without changing weapon or movement rules.
        void ReviewIncomingFire()
        {
            if (world.PendingMissiles.Count == 0) return;
            foreach (var unit in units)
            {
                if (unit.IsMinion || unit.IsRobot && !unit.HasExplosivesFlag || unit.Waypoints.Count > 1 || !unit.CanMove || !CanPlanUnit(unit) ||
                    unit.IsShuttle || IsFortGuard(unit) || unit.PathInBuildingStage ||
                    unit == sortieCrew || approvedFortRush.Contains(unit.Id) || ClosingOnProductionFlag(unit) ||
                    CommittedToCounterfire(unit) || siegeCrew.Contains(unit) ||
                    hitAndRunAssignments.ContainsKey(unit.Id) || rangeMoves.ContainsKey(unit) || hunts.ContainsKey(unit) ||
                    WithdrawalInProgress(unit) || unit.Waypoints.Count != 0 &&
                    (unit.PathMode is not (WpMode.Attack or WpMode.Move or WpMode.Agro) ||
                        unit.Waypoints[0].humanOrder || world.Get(unit.Waypoints[0].refId) is { IsFort: true } or { Type: "flag" })) continue;
                ZObject deck = null;
                if (level == ZBotDifficulty.Zod && unit.Kind == ZKind.Vehicle && unit.PathMode == WpMode.Move)
                    foreach (var site in objectives)
                        if (site.IsBridge && unit.IntersectsObject(site)) { deck = site; break; }
                double risk = 0, impact = double.PositiveInfinity;
                foreach (var shot in world.PendingMissiles)
                {
                    if (!VisibleBlast(shot)) continue;
                    double delay = shot.explodeTime - world.Time;
                    double dx = unit.CenterX + unit.Dx * delay - shot.x;
                    double dy = unit.CenterY + unit.Dy * delay - shot.y;
                    double distance = Math.Sqrt(dx * dx + dy * dy);
                    if (distance >= shot.radius) continue;
                    risk += shot.damage * (1 - distance / shot.radius);
                    impact = Math.Min(impact, delay);
                }
                if (risk <= 0 || formationOf.ContainsKey(unit) && (risk < unit.Health || HasCommittedFormation(unit)) ||
                    !unit.FiresOnMove && unit.AiWeaponWait < impact && risk < unit.Health &&
                    unit.AttackObject != null && unit.WithinAttackRadius(unit.AttackObject)) continue;
                int leg = (int)Math.Ceiling(unit.AiTravelSpeed * impact);
                if (leg < 1) continue;
                double best = risk, bestTime = double.PositiveInfinity;
                ZWaypoint move = default;
                for (int i = 0; i < 8; i++)
                {
                    double angle = i * Math.PI / 4;
                    int x = unit.CenterX + (int)Math.Round(leg * Math.Cos(angle));
                    int y = unit.CenterY + (int)Math.Round(leg * Math.Sin(angle));
                    if (deck != null && deck.Contains(x, y))
                    {
                        var goal = unit.Waypoints[0];
                        if (deck.Type == "bridge_vert" ? (goal.y - unit.CenterY) * (y - unit.CenterY) <= 0 :
                            (goal.x - unit.CenterX) * (x - unit.CenterX) <= 0) continue;
                    }
                    if (!IsolationPointOnMap(x, y) || world.EngageBarrierBetween(unit.CenterX, unit.CenterY, x, y)) continue;
                    var route = ObjectiveExposureRoute(unit, x, y);
                    if (route == null) continue;
                    double turn = BlastTurnTime(unit, x, y);
                    if (turn >= impact) continue;
                    double eta = turn + route[^1].Time;
                    double damage = 0;
                    foreach (var shot in world.PendingMissiles)
                    {
                        if (!VisibleBlast(shot)) continue;
                        int index = 0;
                        var (px, py) = SampleObjectiveRoute(route, Math.Max(0, shot.explodeTime - world.Time - turn), ref index);
                        double dx = px - shot.x, dy = py - shot.y;
                        damage += shot.damage * Math.Max(0, 1 - Math.Sqrt(dx * dx + dy * dy) / shot.radius);
                    }
                    if (damage >= risk || damage > best || !CanStageWithCover(unit, x, y, eta)) continue;
                    double cost = damage + RouteDamage(unit, x, y, eta);
                    if (cost >= risk || cost > best || cost == best && eta >= bestTime) continue;
                    move = ZWaypoint.Move(x, y);
                    bestTime = eta;
                    best = cost;
                }
                if (double.IsFinite(bestTime)) orders.SendDetour(unit, move, true, "Step clear of visible incoming fire");

                bool VisibleBlast(ZMissile shot) => shot.radius > 0 && shot.damage > 0 && !shot.debris &&
                    shot.onlyId < 0 && shot.explodeTime > world.Time && shot.team != Team.Neutral &&
                    !world.AreAllied(team, shot.team) && sight.CanSee(shot.x, shot.y) &&
                    world.Get(shot.attackerId) is ZObject source && (source.IsMobile || source.Kind == ZKind.Cannon && source.Type is "gun" or "howitzer") &&
                    enemies.Contains(source) &&
                    sight.CanSee(source.CenterX, source.CenterY);
            }
        }

        // Keep the original route through a chain of native reloads and local interceptions.
        readonly Dictionary<ZObject, Hunt> huntRoutes = new();

        bool ReturningFromHunt(ZObject unit) => huntRoutes.TryGetValue(unit, out var route) && world.Time >= route.Until;

        void ReviewHuntRoutes()
        {
            endedHunts.Clear();
            foreach (var (unit, plan) in huntRoutes)
            {
                if (!Alive(unit) || unit.Owner != team || plan.Transit is not ZWaypoint goal)
                {
                    endedHunts.Add(unit);
                    continue;
                }
                if (unit.BehaviorDodging || unit.Stunned) continue;
                if (ZAiGeometry.DistanceSquared(unit, goal.x, goal.y) <= unit.WidthPix * unit.WidthPix)
                {
                    endedHunts.Add(unit);
                    continue;
                }
                if (unit.Waypoints.Count != 0)
                {
                    var current = unit.Waypoints[0];
                    if (current.Equals(goal)) continue;
                    if (current.mode == WpMode.Move && (rangeMoves.ContainsKey(unit) ||
                        hitAndRunAssignments.TryGetValue(unit.Id, out var assignment) && assignment.Withdrawing))
                        plan.Reload = current;
                    if (current.humanOrder || unit.Waypoints.Count > 1 || HasMissionOtherThanCombat(unit) ||
                        current.mode == WpMode.Move && current.refId >= 0 ||
                        current.mode == WpMode.Attack && world.Get(current.refId) is not { IsUnit: true })
                    {
                        endedHunts.Add(unit);
                        continue;
                    }
                    if (current.mode == WpMode.Move && !rangeMoves.ContainsKey(unit) &&
                        !hitAndRunAssignments.ContainsKey(unit.Id) && !current.combatMove &&
                        !unit.PathHeld && !hunts.ContainsKey(unit) &&
                        !(plan.Reload is ZWaypoint leg && current.Equals(leg)))
                    {
                        endedHunts.Add(unit);
                        continue;
                    }
                }
                if (hunts.ContainsKey(unit) || !CanPlanUnit(unit) || unit.Waypoints.Count != 0 ||
                    unit.AttackObject != null && unit.WithinAttackRadius(unit.AttackObject) && world.Time < plan.Until ||
                    !AvailableForSpacing(unit) || IsFrontCover(unit) || HoldingFront(unit)) continue;
                if (!Reachable(unit, goal.x, goal.y) || ThreatAlongMove(unit, goal.x, goal.y) != null)
                {
                    endedHunts.Add(unit);
                    continue;
                }
                orders.Send(unit, goal, reason: "Resume safe transit after hunting");
            }
            foreach (var unit in endedHunts) huntRoutes.Remove(unit);
        }

        // A single-shot forecast for one runner cannot resolve a siege without anti-armour weapons.
        readonly List<ZObject> gateLine = new();

        readonly Dictionary<ZObject, ZWaypoint> gateSteps = new();
        readonly Dictionary<ZObject, (int X, int Y, int GoalX, int GoalY, double Retry)> gateAttempts = new();
        double columnUntil;
        void ProtectGateColumn()
        {
            if (gateSteps.Count != 0)
            {
                endedHunts.Clear();
                foreach (var (unit, order) in gateSteps)
                    if (!Alive(unit) || unit.Owner != team || unit.Waypoints.Count != 1 ||
                        !unit.Waypoints[0].Equals(order) || unit.PathHeld) endedHunts.Add(unit);
                foreach (var unit in endedHunts) gateSteps.Remove(unit);
            }
            if (gateAttempts.Count > 0)
            {
                endedHunts.Clear();
                foreach (var (unit, attempt) in gateAttempts)
                    if (!Alive(unit) || unit.Owner != team || world.Time >= attempt.Retry) endedHunts.Add(unit);
                foreach (var unit in endedHunts) gateAttempts.Remove(unit);
            }
            if (columnUntil <= world.Time) return;
            if (fortRushTarget == null || !Alive(fortRushTarget) || !WinningEndgame || !AllFlagsControlled ||
                !ProactiveCombat || sight.HasLimitedInformation || EmergencyAtHome || homeThreatened ||
                enemies.Exists(u => Alive(u) && (u.IsMobile && !u.IsFortDefender ||
                    u.Kind == ZKind.Cannon && u.CanAttack() && u.Type is not ("gun" or "howitzer"))))
            {
                columnUntil = 0;
                return;
            }
            foreach (var unit in units)
                if (approvedFortRush.Contains(unit.Id) && SalvageOrder(unit, fortRushTarget, WpMode.EnterFort) &&
                    !unit.PathHeld) orders.ProtectEntry(unit.Id);
        }

        bool TryInfantryBreakthrough()
        {
            if (!WinningEndgame || !AllFlagsControlled || sight.HasLimitedInformation ||
                fortRushTarget != null || diversionFort != null) return false;
            ZObject fort = null;
            var guns = new List<ZObject>();
            foreach (var enemy in enemies)
            {
                if (!Alive(enemy)) continue;
                if (enemy.IsFort)
                {
                    if (fort != null) return false;
                    fort = enemy;
                }
                else if (enemy.IsMobile && !enemy.IsFortDefender) return false;
                else if (enemy.Kind == ZKind.Cannon && enemy.CanAttack())
                {
                    if (enemy.Type is not ("gun" or "howitzer") || enemy.AttackSpeed <= 0) return false;
                    guns.Add(enemy);
                }
            }
            if (fort == null || guns.Count == 0 || !fort.CanEnterFort(team) || !world.DefeatingFortEndsMatch(team, fort.Owner) ||
                !fort.GetCreationPoint(out int ix, out int iy) || !fort.GetCreationMovePoint(out int x, out int y) ||
                !sight.CanSee(x, y) || HasFortEntrant(fort)) return false;
            foreach (var gun in guns)
                if (!GuardsGate(gun, fort, x, y) || units.Exists(u => u.HasExplosives() && u.CanAttackObject(gun) &&
                    (u.HasExplosivesFlag || u.AttackObject == gun && u.WithinAttackRadius(gun)) &&
                    ZAiGeometry.Distance(u, gun) <= u.RangeTo(gun) + FormationThreatRadius)) return false;
            double limit = Math.Min(ApproachHorizon, fortResponseDeadline);
            if (fort.Building) limit = Math.Min(limit, fort.ProductionTimeLeft);
            var order = new ZWaypoint { mode = WpMode.EnterFort, refId = fort.Id, x = x, y = y };
            const string reason = "Enter the isolated fort together under limited fire";
            double LethalRadius(ZObject unit)
            {
                double clearance = 0;
                foreach (var gun in guns)
                    if (gun.Damage > unit.Health)
                        clearance = Math.Max(clearance, gun.DamageRadius * (1 - (double)unit.Health / gun.Damage));
                return clearance;
            }
            var runners = new List<(ZObject Unit, double Arrival, List<(int X, int Y, double Time)> Path)>();
            foreach (var unit in units)
            {
                if (!unit.IsRobot || unit.IsMinion || unit.HasExplosives() || !CanPlanUnit(unit) ||
                    IsFortGuard(unit) || HasMissionOtherThanCombat(unit) || WithdrawalInProgress(unit) ||
                    HasCommittedFormation(unit) || unit.PathHeld || unit.PathInBuildingStage) continue;
                var route = ObjectiveRoute(unit, x, y);
                if (route == null) continue;
                var path = new List<(int X, int Y, double Time)>(route);
                AppendFortInterior(unit, path, ix, iy);
                if (path[^1].Time < limit && orders.SendFormationOrder(unit, order, reason, validateOnly: true))
                    runners.Add((unit, path[^1].Time, path));
            }
            runners.Sort((a, b) => a.Arrival != b.Arrival ? a.Arrival.CompareTo(b.Arrival) : a.Unit.Id.CompareTo(b.Unit.Id));
            var exposure = new double[guns.Count];
            for (int i = 0; i < exposure.Length; i++) exposure[i] = double.PositiveInfinity;
            for (int count = 1; count <= runners.Count && count < units.Count; count++)
            {
                double arrival = runners[count - 1].Arrival;
                double shots = 0, splash = 0;
                var runner = runners[count - 1];
                double clearance = LethalRadius(runner.Unit);
                for (int i = 0; i < guns.Count; i++)
                {
                    var gun = guns[i];
                    int range = gun.RangeTo(runner.Unit);
                    for (int k = 1; k < runner.Path.Count; k++)
                    {
                        var from = runner.Path[k - 1];
                        var to = runner.Path[k];
                        if (from.Time >= exposure[i]) break;
                        double dx = to.X - from.X, dy = to.Y - from.Y;
                        // Count shots only from the first point actually within the weapon circle.
                        double px = from.X - gun.CenterX, py = from.Y - gun.CenterY;
                        double outside = px * px + py * py - (double)range * range;
                        double fraction = 0;
                        if (outside > 0)
                        {
                            double approach = -(px * dx + py * dy);
                            double length2 = dx * dx + dy * dy;
                            double disc = approach * approach - length2 * outside;
                            if (approach <= 0 || disc < 0) continue;
                            fraction = outside / (approach + Math.Sqrt(disc));
                            if (fraction > 1) continue;
                        }
                        exposure[i] = Math.Min(exposure[i], from.Time + fraction * (to.Time - from.Time));
                        break;
                    }
                    if (exposure[i] <= arrival)
                    {
                        double volleys = 1 + Math.Floor((arrival - exposure[i]) / gun.AttackSpeed);
                        shots += volleys;
                        if (clearance >= runner.Unit.WidthPix) splash = Math.Max(splash, 2 * volleys);
                    }
                }
                // Allow for a blast taking two groups. The two spare leaders need independent starts.
                if (count < 2 + Math.Max(shots, splash)) continue;
                int independent = 0;
                for (int j = 0; j < count && independent < 2; j++)
                {
                    var lead = runners[j].Unit;
                    double radius = LethalRadius(lead);
                    bool clear = true;
                    for (int k = 0; k < count && clear; k++)
                        if (j != k && ZAiGeometry.Distance(lead, runners[k].Unit) <= radius) clear = false;
                    if (clear) independent++;
                }
                if (independent < 2) continue;
                fortRushTarget = fort;
                columnUntil = fortRushUntil = world.Time + arrival + 2 * tuning.Tactics;
                approvedFortRush.Clear();
                for (int i = 0; i < count; i++)
                {
                    var unit = runners[i].Unit;
                    if (!orders.SendFormationOrder(unit, order, reason)) continue;
                    approvedFortRush.Add(unit.Id);
                    orders.ProtectEntry(unit.Id);
                    unit.AttemptStartRun(x, y);
                }
                return true;
            }
            // No safe column is in range yet. Assemble outside all fixed firing circles.
            if (units.Count < guns.Count + 2) return false;
            gateLine.Clear();
            foreach (var actor in units)
                if (actor.IsRobot && !actor.IsMinion && !actor.HasExplosives() && Alive(actor)) gateLine.Add(actor);
            if (gateLine.Count < guns.Count + 2) return false;
            gateLine.Sort((a, b) => a.Id.CompareTo(b.Id));
            foreach (var unit in units)
            {
                if (!unit.IsRobot || unit.IsMinion || unit.HasExplosives() || !CanPlanUnit(unit) ||
                    IsFortGuard(unit) || HasMissionOtherThanCombat(unit) || WithdrawalInProgress(unit) ||
                    HasCommittedFormation(unit) || unit.PathHeld || unit.PathInBuildingStage) continue;
                if (gateSteps.ContainsKey(unit))
                {
                    orders.Reserve(unit.Id);
                    continue;
                }
                int width = Math.Max(1, unit.WidthPix);
                int slot = gateLine.IndexOf(unit);
                if (slot < 0) continue;
                int offset = ((slot + 1) / 2) * (slot % 2 == 0 ? 1 : -1);
                int sx = x + offset * Math.Max(width, 1 + (int)LethalRadius(unit)), sy = y;

                int direction = y >= iy ? 1 : -1;
                foreach (var gun in guns)
                {
                    int safeY = gun.CenterY + direction * (gun.RangeTo(unit) + width);
                    if (direction * (safeY - sy) > 0) sy = safeY;
                }
                if (!IsolationPointOnMap(sx, sy)) continue;
                var attempt = (unit.CenterX, unit.CenterY, sx, sy);
                if (gateAttempts.TryGetValue(unit, out var previous) && (previous.X, previous.Y, previous.GoalX, previous.GoalY) == attempt &&
                    world.Time < previous.Retry && unit.Waypoints.Count == 0)
                {
                    orders.Reserve(unit.Id);
                    continue;
                }
                if (!Reachable(unit, sx, sy)) continue;
                if (ZAiGeometry.DistanceSquared(unit, sx, sy) <= width * width ||
                    unit.Waypoints.Count == 1 && unit.Waypoints[0].mode == WpMode.Move &&
                    unit.Waypoints[0].x == sx && unit.Waypoints[0].y == sy)
                {
                    orders.Reserve(unit.Id);
                    continue;
                }
                double eta = SalvageTravel(unit, sx, sy);
                if (!double.IsFinite(eta) || RouteDamage(unit, sx, sy, eta) > 0) continue;
                if (orders.Send(unit, ZWaypoint.Move(sx, sy), reason: "Assemble outside the isolated fort guns"))
                {
                    if (unit.Waypoints.Count == 1)
                    {
                        gateSteps[unit] = unit.Waypoints[0];
                        gateAttempts[unit] = (unit.CenterX, unit.CenterY, sx, sy, world.Time + eta);
                    }
                    orders.Reserve(unit.Id);
                }
            }
            return false;
        }

        bool CaptureOnHuntLine(ZObject unit, ZObject target)
        {
            if (unit.IsRobot || !AvailableFlagRunner(unit) || unit.WithinAttackRadius(target) ||
                !units.Exists(ally => ally != unit && hunts.TryGetValue(ally, out var hunt) &&
                    hunt.Target == target && ally.PathMode == WpMode.Attack && ally.Waypoints[0].refId == target.Id)) return false;
            foreach (var flag in world.Flags)
            {
                int x = flag.CenterX, y = flag.CenterY;
                if (Math.Abs(target.CenterX - unit.CenterX) >= Math.Abs(target.CenterY - unit.CenterY)) y = unit.CenterY;
                else x = unit.CenterX;
                if (!double.IsFinite(RushFlagIntersection(unit, flag, unit.CenterX, unit.CenterY, x, y)) ||
                    !UnclaimedFlankFlag(unit, flag) || !sight.CanSee(flag.CenterX, flag.CenterY) ||
                    !double.IsFinite(RushFlagIntersection(unit, flag, unit.CenterX, unit.CenterY, target.CenterX, target.CenterY)) ||
                    !world.Path.DirectPathPossible(unit.CenterX, unit.CenterY, x, y, false, false)) continue;
                double travel = SalvageTravel(unit, flag.CenterX, flag.CenterY, boarding: true, before: CaptureDeadline(unit));
                if (!CanCompleteFlagRun(unit, flag, travel, requireClearWin: true)) continue;
                var order = ZWaypoint.Move(x, y);
                order.refId = flag.Id;
                if (orders.Send(unit, order, urgent: true, reason: "Take the flag under cover of a parallel attack", priorityCapture: true)) return true;
            }
            return false;
        }

        void ReviewHunting()
        {
            if (!ProactiveCombat || EmergencyAtHome)
            {
                hunts.Clear();
                huntRoutes.Clear();
                return;
            }
            if (TryInfantryBreakthrough()) return;
            ReviewHuntRoutes();
            ReviewIncomingFire();
            ReviewHuntVolley();
            endedHunts.Clear();
            foreach (var (unit, plan) in hunts)
                if (!Alive(unit) || unit.Owner != team) endedHunts.Add(unit);
            foreach (var unit in endedHunts) hunts.Remove(unit);
            foreach (var unit in units)
            {
                if (unit.IsMinion || !unit.CanMove || !unit.CanAttack()) continue;
                hunts.TryGetValue(unit, out var plan);
                bool live = plan != null && unit.Waypoints.Count == 1 && unit.PathMode == WpMode.Attack &&
                    unit.Waypoints[0].refId == plan.Target.Id && unit.Waypoints[0].aiPlanned;
                if (plan != null && unit.Waypoints.Count == 1 && unit.Waypoints[0].aiPlanned &&
                    (rangeMoves.ContainsKey(unit) || hitAndRunAssignments.TryGetValue(unit.Id, out var shot) && shot.Withdrawing && world.Time < plan.Until))
                {
                    if (unit.PathMode == WpMode.Move) plan.Reload = unit.Waypoints[0];
                    continue;
                }
                bool reload = plan?.Reload is ZWaypoint leg && unit.Waypoints.Count == 1 && unit.Waypoints[0].Equals(leg);
                if (plan != null && !live && !reload && unit.Waypoints.Count != 0)
                {
                    hunts.Remove(unit);
                    plan = null;
                }
                if (!HuntAvailable(unit) || unit == bridgeShooter || siegeCrew.Contains(unit) ||
                    HoldingFront(unit) || IsFrontCover(unit)) continue;
                if (plan == null && (unit.AttackObject != null && unit.WithinAttackRadius(unit.AttackObject) || unit.Waypoints.Count != 0 &&
                    (unit.PathMode != WpMode.Move || unit.Waypoints[0].refId >= 0 ||
                    unit.Waypoints[0].humanOrder || !unit.Waypoints[0].aiPlanned || unit.Waypoints[0].combatMove ||
                    !AfterOpening && ProtectOpeningEquipment(unit)))) continue;

                huntRoutes.TryGetValue(unit, out var original);
                if (plan == null && original != null && world.Time >= original.Until) continue;
                ZWaypoint? transit = (plan ?? original) != null ? (plan ?? original).Transit : (unit.Waypoints.Count == 1 && unit.PathMode == WpMode.Move
                    ? unit.Waypoints[0] : (ZWaypoint?)null);
                int ox = (plan ?? original)?.X ?? unit.CenterX, oy = (plan ?? original)?.Y ?? unit.CenterY;
                double left = plan == null && original == null ? ApproachHorizon : (plan ?? original).Until - world.Time;
                if (live && !unit.PathHeld && left > 0 && Alive(plan.Target) && enemies.Contains(plan.Target) &&
                    HuntScore(unit, plan.Target, ox, oy, transit, left, true) > 0)
                {
                    orders.Reserve(unit.Id);
                    continue;
                }
                ZObject best = null;
                double high = 0;
                if (left > 0 && (!live || !Alive(plan.Target)))
                    foreach (var enemy in enemies)
                    {
                        if (!enemy.IsUnit || !Alive(enemy)) continue;
                        double score = HuntScore(unit, enemy, ox, oy, transit, left, false);
                        if (score <= high) continue;
                        high = score;
                        best = enemy;
                    }
                if (best != null)
                {
                    if (plan == null && !transit.HasValue && CaptureOnHuntLine(unit, best)) continue;
                    var attack = new ZWaypoint { mode = WpMode.Attack, refId = best.Id, x = best.CenterX,
                        y = best.CenterY, attackTo = true };
                    if (orders.Send(unit, attack, urgent: true, reason: "Hunt a vulnerable unit", objective: best))
                    {
                        plan ??= new Hunt { X = ox, Y = oy, Transit = transit, Until = world.Time + left };
                        plan.Target = best;
                        plan.Order = unit.Waypoints[0];
                        plan.Reload = null;
                        hunts[unit] = plan;
                        if (transit.HasValue) huntRoutes[unit] = plan;
                        continue;
                    }
                }
                if (plan == null) continue;
                hunts.Remove(unit);
                if (hitAndRunAssignments.TryGetValue(unit.Id, out var assignment) && assignment.Target == plan.Target.Id)
                {
                    hitAndRunAssignments.Remove(unit.Id);
                    unit.SetNativeHitAndRunTarget(null);
                }
                if (live)
                {
                    orders.EndRally(unit, plan.Target, plan.Order);
                    if (unit.Waypoints.Count != 0 && !orders.Stop(unit, plan.Target))
                    {
                        hunts[unit] = plan;
                        continue;
                    }
                }
                if (live && Alive(plan.Target) && enemies.Contains(plan.Target) &&
                    TryRetreat(unit, plan.Target, true, requireEscape: true, anticipate: true)) continue;
                if (plan.Transit is ZWaypoint move && !unit.PathHeld &&
                    Reachable(unit, move.x, move.y) && ThreatAlongMove(unit, move.x, move.y) == null &&
                    orders.Send(unit, move, reason: "Resume safe transit after hunting")) continue;
                if (ZAiGeometry.DistanceSquared(unit, ox, oy) > unit.WidthPix * unit.WidthPix &&
                    Reachable(unit, ox, oy) && ThreatAlongMove(unit, ox, oy) == null)
                    orders.Send(unit, ZWaypoint.Move(ox, oy), reason: "Return to the hunting origin");
            }
        }

        // Project both centers to impact and reuse the world's damage calculation without
        // applying damage, counting cover events or consuming the scatter random stream.
        readonly ZMissile huntBlast = new();

        int HuntSplashDamage(ZObject shooter, ZObject target, ZObject other, double impact)
        {
            double lead = Math.Min(impact, MotionProjectionSeconds);
            huntBlast.damage = shooter.Damage;
            huntBlast.radius = shooter.DamageRadius;
            huntBlast.x = target.CenterX + (int)(target.Dx * lead);
            huntBlast.y = target.CenterY + (int)(target.Dy * lead);
            return world.TestingProjectileDamage(huntBlast, other, -(int)(other.Dx * lead),
                -(int)(other.Dy * lead));
        }

        double HuntScore(ZObject unit, ZObject target, int ox, int oy, ZWaypoint? transit, double left, bool continuing)
        {
            int range = unit.RangeTo(target);
            int radius = range + FormationThreatRadius;
            if (range <= 0 || target.Owner == Team.Neutral || world.AreAllied(unit.Owner, target.Owner) || ZAiGeometry.DistanceSquared(target, ox, oy) > (long)radius * radius ||
                !sight.CanSee(target.CenterX, target.CenterY) || !unit.CanAttackObject(target) ||
                !SafeShot(unit, target) || !CanAttackObjective(unit, target, target.CenterX, target.CenterY, true))
                return 0;
            if (!continuing && (RepeatsStoppedApproach(unit, target.Id, target.CenterX, target.CenterY) ||
                unit.WithinAttackRadius(target))) return 0;
            double speed = unit.AiTravelSpeed;
            if (speed <= 0) return 0;
            double distance = ZAiGeometry.Distance(unit, target);
            double closing = ((unit.CenterX - target.CenterX) * target.Dx +
                (unit.CenterY - target.CenterY) * target.Dy) / Math.Max(1, distance);
            if (distance > range && speed + closing <= 0) return 0;
            double lead = distance <= range ? 0 : Math.Min(MotionProjectionSeconds, (distance-range)/(speed+closing));
            int tx = target.CenterX + (int)(target.Dx * lead), ty = target.CenterY + (int)(target.Dy * lead);
            if (!IsolationPointOnMap(tx, ty)) return 0;
            var (x, y) = unit.WithinAttackRadius(target) ? (unit.CenterX, unit.CenterY) :
                FiringApproach(unit, tx, ty, Math.Max(1, range-12));
            if (world.EngageBarrierBetween(x, y, tx, ty) ||
                unit.LosActive && !world.Sight.Clear(x, y, world.Sight.ExemptOf(unit), tx, ty, 0)) return 0;

            double damage = ExpectedCombatFirepower(unit, target);
            foreach (var friend in unit.Minions)
                if (Alive(friend) && friend.CanAttackObject(target)) damage += ExpectedCombatFirepower(friend, target);
            double support = 0;
            foreach (var friend in units)
                if (friend != unit && friend.AttackObject == target && friend.WithinAttackRadius(target) &&
                    Alive(friend)) support += ExpectedCombatFirepower(friend, target);
            if (!continuing && range <= target.RangeTo(unit) && support == 0 &&
                target.Health > unit.Damage && target.CanAttackObject(unit)) return 0;
            damage += support;
            if (damage <= 0) return 0;
            double fire = Math.Max(0, target.Health-unit.Damage)/damage;
            if (fire + unit.AiWeaponWait >= left) return 0;
            double arrival = unit.CenterX == x && unit.CenterY == y ? 0 :
                SalvageTravel(unit, x, y, before:left) + RetreatTurnTime(unit, x, y);
            double kill = Math.Max(arrival, unit.AiWeaponWait) + fire + tuning.Tactics +
                (unit.DamageIsMissile ? range/Math.Max(1, unit.MissileSpeed) : 0);
            if (kill >= left) return 0;
            if (!continuing && transit.HasValue && range <= target.RangeTo(unit) && target.CanAttackObject(unit) &&
                target.Health > unit.Damage && support > 0)
            {
                double impact = kill - fire;
                if (impact > CounterattackHorizon || !units.Exists(ally => ally != unit && Alive(ally) &&
                    ally.AttackObject == target && ally.WithinAttackRadius(target) &&
                    Math.Abs(ally.AiWeaponWait - impact) <= 3)) return 0;
            }
            if (support * arrival >= target.Health || CommittedFire(unit, target, kill - fire) >= target.Health) return 0;
            var back = x == ox && y == oy ? new List<(int X, int Y, double Time)> { (x, y, 0) } :
                TimedRouteFrom(unit, x, y, ox, oy);
            if (back == null) return 0;
            double returnTime = back[back.Count - 1].Time;
            double departure = kill + (returnTime > 0 ? HalfTurnTime(unit) : 0);
            double total = departure + returnTime;
            if (total > left) return 0;
            double detour = total;
            if (transit is ZWaypoint move)
            {
                double direct = SalvageTravel(unit, move.x, move.y);
                double onward = RouteTimeFrom(unit, x, y, move.x, move.y);
                if (!double.IsFinite(direct) || !double.IsFinite(onward)) return 0;
                detour = Math.Max(kill, kill + onward - direct);
                if (detour > left) return 0;
            }

            double value = HuntValue(target);
            if (unit.DamageRadius > 0)
                foreach (var other in enemies)
                {
                    if (other == target || !Alive(other) || !other.IsUnit || !sight.CanSee(other.CenterX, other.CenterY) ||
                        !unit.CanAttackObject(other) || other.Health <= 0) continue;
                    int dealt = HuntSplashDamage(unit, target, other, kill);
                    if (dealt > 0) value += HuntValue(other) * Math.Min(1, (double)dealt / other.Health);
                }
            double cost = HuntValue(unit);
            huntJourney.Clear();
            if (arrival > 0)
            {
                var approach = ObjectiveExposureRoute(unit, x, y);
                if (approach == null) return 0;
                huntJourney.AddRange(approach);
            }
            else huntJourney.Add((x, y, 0));
            foreach (var point in back) huntJourney.Add((point.X, point.Y, departure+point.Time));
            double incoming = EvaluateRouteDamage(unit, ox, oy, total, false, out double crewDamage, out _,
                route:huntJourney);
            if (crewDamage > 0 || incoming >= unit.Health) return 0;
            double potential = 0;
            foreach (var enemy in enemies)
            {
                if (!Alive(enemy) || !enemy.CanAttackObject(unit) || !sight.CanSee(enemy.CenterX, enemy.CenterY)) continue;
                bool cover = enemy != target && enemy.DamageIsMissile;
                bool moving = enemy.IsMoving;
                if (cover)
                {
                    bool nearby = ZAiGeometry.DistanceSquared(enemy, tx, ty) <= FormationThreatRadius * FormationThreatRadius;
                    double exitBy = total + unit.ReloadSeconds;
                    bool approaching = !moving || (tx - enemy.CenterX)*enemy.Dx + (ty - enemy.CenterY)*enemy.Dy > 0;
                    if (approaching && (nearby || moving) &&
                        TimeToThreatenPosition(enemy, unit, tx, ty, exitBy, false) <= exitBy) return 0;
                    foreach (var point in huntJourney)
                    {
                        if (moving && (point.X - enemy.CenterX)*enemy.Dx + (point.Y - enemy.CenterY)*enemy.Dy <= 0 &&
                            ZAiGeometry.DistanceSquared(enemy, point.X, point.Y) > enemy.RangeTo(unit)*enemy.RangeTo(unit)) continue;
                        bool local = nearby || ZAiGeometry.DistanceSquared(enemy, point.X, point.Y) <= FormationThreatRadius * FormationThreatRadius;
                        if (TimeToThreatenPosition(enemy, unit, point.X, point.Y, point.Time, moving || !local) <= point.Time)
                            return 0;
                    }
                }
                double hit = TimeToThreatenPosition(enemy, unit, x, y, kill, true);
                if (hit > kill) continue;
                double exposure = Math.Max(0, kill-Math.Max(arrival, hit));
                if (enemy.Damage >= unit.Health || enemy.HasExplosives() && enemy.IsRobot && enemy.Grenades > 0) return 0;
                potential += ExpectedCombatFirepower(enemy, unit) * (exposure+enemy.AttackSpeed);
            }
            incoming = Math.Max(incoming, potential) +
                IncomingEscapeBlast(world.PendingMissiles, unit, x, y, kill) +
                IncomingEscapeBlast(world.QueuedMissiles, unit, x, y, kill);
            if (IsTankThreat(unit) && unit.Health - incoming <= .30 * unit.MaxHealth) return 0;
            double expense = cost * incoming / Math.Max(1, unit.Health);
            if (incoming >= unit.Health || expense > value/4) return 0;
            double merit = CalibrateForecast(unit, target, value - expense);
            if (CanUseCombatTables && MatchesFreshReference(unit) && MatchesFreshReference(target) &&
                !DuelAlreadyInProgress(unit, target) && PrefersHitAndRun(unit, target))
            {
                int terrain = ReferenceTerrain(unit, target, x, y);
                if (terrain >= 0 && ReferenceSides(unit, target, x, y, 0, true, out var a, out var b) &&
                    a == null && b == null)
                    merit = Math.Max(merit, CalibrateEngagement(value - expense, ZAi2026CombatTables.Solo(terrain,
                        DuelUnitIndex(unit), DuelUnitIndex(target), true), inverted: false, group: false));
            }
            return merit / detour;
        }
    }
}

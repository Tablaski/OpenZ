using System;
using System.Collections.Generic;
using System.Linq;

namespace OpenZ.Sim
{
    internal sealed partial class ZAi2026
    {
        ZObject fortReserve;
        ZObject preferredFortGuard;
        string fortCannonOrder;
        double nextFortReview, exposureSince = -1;
        bool gateReservePriority => fortReserve != null;
        bool standingFortReserve;
        ZObject perimeterThreat;
        int perimeterX, perimeterY;
        double perimeterArrival;
        const double FortGuardBuildBudget = 15 * 60;

        static double MobileBuildValue(ZObject unit) => Math.Max(1, unit.U?.build_time ?? FortGuardBuildBudget);

        static bool IsEntranceMount(ZObject fort, int x, int y) =>
            (x - fort.LocX is 16 or 112) && y - fort.LocY == (fort.Type == "fort_front" ? 48 : 0);

        int CountEntranceMissiles(ZObject fort) => CountEntranceTurrets(fort, missilesOnly: true);

        int EntranceTurretCount(ZObject fort) => CountEntranceTurrets(fort, missilesOnly: false);

        int CountEntranceTurrets(ZObject fort, bool missilesOnly)
        {
            int count = 0;
            foreach (var gun in world.UnitObjects)
                if (gun.IsTowerGun && Alive(gun) && gun.Owner == fort.Owner && IsEntranceMount(fort, gun.LocX, gun.LocY) &&
                    (world.AreAllied(team, gun.Owner) || enemies.Contains(gun)) &&
                    (!missilesOnly || gun.Type == "missile_cannon")) count++;
            return count;
        }

        const double FortReviewInterval = 2;
        const double FirstIntermediateTerritoryDelay = 10;
        const double AdditionalTerritoryDelay = 15;
        const double FortApproachHorizon = 42;
        const double FortProductionWarning = 20;
        const int LocalFortDefenseRadius = 240;
        readonly List<FortApproach> fortApproaches = new();
        readonly List<ZObject> fortCover = new();
        readonly int[] fortRaiders = new int[(int)Team.Black + 1];
        readonly List<(ZObject Unit, int X, int Y, double Arrival, double Power, double Health)> fortBombardment = new();
        FortApproach fortApproach;
        FortApproach committedFortApproach;
        ZWaypoint fortReserveOrder;
        double nextFortAssessment;
        bool fortAssessmentChanged;
        int fortIntentSignature;
        readonly HashSet<(int Attacker, int Target)> fortAttackEvents = new();
        readonly Dictionary<ZObject, double> fortIntentSince = new();
        readonly Dictionary<ZObject, int> fortRouteCrossings = new();
        readonly HashSet<ZObject> fortIntents = new();
        readonly List<ZObject> endedFortIntents = new();

        readonly struct FortApproach
        {
            internal readonly ZObject Unit;
            internal readonly ZUnitSettings Stats;
            internal readonly int X, Y;
            internal readonly double Ready, Breach, RemainingHealth;
            internal readonly bool Committed, AtGate, Bombardment;

            internal FortApproach(ZObject unit, ZUnitSettings stats, int x, int y, double ready,
                double breach, double remainingHealth, bool committed, bool atGate = false, bool bombardment = false)
            {
                Unit = unit;
                Stats = stats;
                X = x;
                Y = y;
                Ready = ready;
                Breach = breach;
                RemainingHealth = remainingHealth;
                Committed = committed;
                AtGate = atGate;
                Bombardment = bombardment;
            }
        }

        void ObserveFortEvents(int firstEvent)
        {
            if (home == null) return;
            for (int i = firstEvent; i < world.Events.Count; i++)
            {
                var evt = world.Events[i];
                if (evt.type == ZEventType.Hitscan && world.Get(evt.objId)?.GhillieHiddenFrom(team) == true) continue;
                var target = evt.type switch
                {
                    ZEventType.ProductionChanged => world.Get(evt.objId),
                    ZEventType.CannonPlaced => world.Get(evt.objId),
                    ZEventType.Death => world.GetAny(evt.objId),
                    ZEventType.UnitBuilt or ZEventType.ElectroCharge or
                        ZEventType.ElectroBolt or ZEventType.Hitscan or ZEventType.MissileFired => world.Get(evt.otherId),
                    _ => null
                };
                if (level == ZBotDifficulty.Zod &&
                    (evt.type == ZEventType.FlagCaptured ||
                     evt.type is ZEventType.ProductionChanged or ZEventType.UnitBuilt or ZEventType.Death &&
                     target is { IsProducer: true } && !world.AreAllied(team, target.Owner)))
                    productionObservationChanged = true;
                bool shot = evt.type is ZEventType.ElectroCharge or ZEventType.ElectroBolt or
                    ZEventType.Hitscan or ZEventType.MissileFired;
                if (target != null && (target == home ||
                    ZAiGeometry.DistanceSquared(target, home.CenterX, home.CenterY) <= 560L * 560 &&
                    (target.IsProducer && sight.CanSee(target.CenterX, target.CenterY, false) ||
                     target.Kind == ZKind.Cannon && world.AreAllied(team, target.Owner))) &&
                    (!shot || fortAttackEvents.Add((evt.objId, evt.otherId))))
                {
                    fortAssessmentChanged = true;
                    if (LargeMatch && shot && (target == home || target.Owner == team))
                        nextTactics = Math.Min(nextTactics, nextFortReaction);
                }
            }
        }

        ZAiTeamPlay.Threat AssessHomeDefense()
        {
            if (!home.GetCreationMovePoint(out int gateX, out int gateY)) return default;
            int signature = ObserveFortIntents(gateX, gateY);
            if (fortAssessmentChanged || signature != fortIntentSignature || world.Time + 1e-6 >= nextFortAssessment ||
                fortApproach.Unit != null && !enemies.Contains(fortApproach.Unit) ||
                fortReserve != null && (!Alive(fortReserve) || fortReserve.Owner != team || fortReserve.Stunned))
            {
                fortAssessmentChanged = false;
                fortIntentSignature = signature;
                nextFortAssessment = world.Time + FortReviewInterval;
                nextFortInterception = world.Time;
                ReviewHomeApproaches(gateX, gateY);
            }

            ProtectWinningEntry(gateX, gateY);
            bool intercepting = PlanFortInterception();
            if (!intercepting && !standingFortReserve) OrderFortReserve();

            if (level == ZBotDifficulty.Zod && enemies.Exists(e => IsTankThreat(e) && e.CanMove &&
                ZAiGeometry.DistanceSquared(e, gateX, gateY) <= 176L * 176)) RecallGateArmor(gateX, gateY);
            if (level == ZBotDifficulty.Zod && !intercepting && fortIntents.Count > 0) SupportGateDefense(gateX, gateY);
            var threat = committedFortApproach.Unit != null ? committedFortApproach : fortApproach;
            var attacker = threat.Unit;
            if (attacker == null) return default;
            double deadline = Math.Max(0, threat.Breach - world.Time);
            return new ZAiTeamPlay.Threat(home, attacker, 2, deadline, threat.Bombardment ? deadline : double.PositiveInfinity);
        }

        void RecallGateArmor(int gateX, int gateY)
        {
            const int radius = LocalFortDefenseRadius + 120;
            long best = radius * radius + 1;
            ZObject guard = null;
            foreach (var unit in units)
            {
                if (!IsTankThreat(unit) || !unit.CanMove || !unit.CanAttack()) continue;
                long distance = ZAiGeometry.DistanceSquared(unit, gateX, gateY);
                if (distance <= (long)unit.AttackRadius * unit.AttackRadius) return;
                if (distance >= best || unit == fortReserve || !CanPlanUnit(unit) ||
                    unit.AttackObject != null || InEngagedFormation(unit) || WithdrawalInProgress(unit) ||
                    unit.PathMode is not (WpMode.Move or WpMode.None)) continue;
                (guard, best) = (unit, distance);
            }
            if (guard == null) return;
            var order = ZWaypoint.Move(gateX, gateY);
            if (MaintainsDefense(guard, order) || orders.Send(guard, order, urgent: true,
                reason: "Reinforce the entrance against nearby armor", objective: home, guard: true))
                orders.Reserve(guard.Id);
        }

        // Back up the gate gun before it falls, even if its predicted fire
        // alone would stop a runner that never fired back.
        void SupportGateDefense(int gateX, int gateY)
        {
            const int radius = LocalFortDefenseRadius + 120;
            ZObject threat = null;
            long nearest = radius * radius + 1;
            foreach (var enemy in enemies)
            {
                if (!fortIntents.Contains(enemy) || !enemy.IsMobile) continue;
                long distance = ZAiGeometry.DistanceSquared(enemy, gateX, gateY);
                if (distance >= nearest) continue;
                var target = FortAttackTarget(enemy);
                if (!HasFortOrder(enemy) && !(target != null && fortCover.Contains(target) &&
                    ZAiGeometry.DistanceSquared(target, gateX, gateY) <= 176L * 176)) continue;
                nearest = distance;
                threat = enemy;
            }
            if (threat == null) return;

            ZObject support = null;
            double first = FortApproachHorizon;
            foreach (var unit in units)
            {
                if (unit == fortReserve || !unit.CanMove || !unit.CanAttackObject(threat) ||
                    ZAiGeometry.DistanceSquared(unit, gateX, gateY) > radius * radius) continue;
                // A reload leg is still an engagement. Do not recall it on every review.
                if (unit.PathMode == WpMode.Attack && unit.Waypoints[0].refId == threat.Id ||
                    unit.PathMode == WpMode.Move && hitAndRunAssignments.TryGetValue(unit.Id, out var leg) &&
                    leg.Withdrawing && leg.Target == threat.Id) return;
                if (unit.AttackObject != null || !CanPlanUnit(unit) || InEngagedFormation(unit) ||
                    unit.PathMode != WpMode.None && (unit.PathMode != WpMode.Move || unit.Waypoints[0].refId >= 0) ||
                    WithdrawalInProgress(unit) || HasMissionOtherThanCombat(unit) ||
                    !SafeShot(unit, threat) || !CanCommitAttack(unit, threat)) continue;
                double ready = TimeToFire(unit, threat, first);
                if (ready >= first) continue;
                first = ready;
                support = unit;
            }
            // Meet a distant attacker at the gate instead of chasing its current position.
            if (level == ZBotDifficulty.Zod && support != null && IsTankThreat(support) &&
                !support.WithinAttackRadius(threat) && ZAiGeometry.DistanceSquared(support, gateX, gateY) < nearest)
            {
                var post = ZWaypoint.Move(gateX, gateY);
                if (MaintainsDefense(support, post) || orders.Send(support, post, urgent: true,
                    reason: "Cover the gate ahead of a distant attacker", objective: home, guard: true))
                {
                    orders.Reserve(support.Id);
                    return;
                }
            }
            if (support != null && orders.Send(support, new ZWaypoint { mode = WpMode.Attack, refId = threat.Id,
                x = threat.CenterX, y = threat.CenterY, attackTo = true }, urgent: true,
                reason: "Support the fort entrance under attack", objective: home, guard: true))
                orders.Reserve(support.Id);
        }

        void OrderFortReserve()
        {
            const int pursuit = LocalFortDefenseRadius + 120;
            if (standingFortReserve && fortReserve?.Kind == ZKind.Vehicle && fortReserve.PathMode == WpMode.None &&
                fortReserve.AttackObject == null && CanPlanUnit(fortReserve) &&
                home.GetCreationMovePoint(out int postX, out int postY))
            {
                foreach (var foe in enemies)
                {
                    if (!foe.IsMobile || foe.IsMinion || !fortReserve.CanAttackObject(foe) ||
                        ZAiGeometry.DistanceSquared(foe, postX, postY) > pursuit * pursuit) continue;
                    var (x, y) = FiringApproach(fortReserve, foe);
                    if ((long)(x-postX)*(x-postX) + (long)(y-postY)*(y-postY) >
                        LocalFortDefenseRadius * LocalFortDefenseRadius ||
                        !SafeShot(fortReserve, foe) || !CanCommitAttack(fortReserve, foe) ||
                        ThreatAlongMove(fortReserve, x, y, considerLethalRisk: true) != null) continue;
                    if (orders.Send(fortReserve, new ZWaypoint { mode = WpMode.Attack, refId = foe.Id,
                        x = foe.CenterX, y = foe.CenterY, attackTo = true }, urgent: false,
                        reason: "Fire from inside the fort perimeter", objective: home, guard: true))
                    {
                        orders.Reserve(fortReserve.Id);
                        return;
                    }
                }
            }
            // Avoid pulling a mobile guard back between the approach and its first shot.
            if (level == ZBotDifficulty.Zod && fortReserve?.PathMode == WpMode.Attack &&
                world.Get(fortReserve.Waypoints[0].refId) is ZObject threat && enemies.Contains(threat) &&
                (standingFortReserve || fortApproach.Unit == threat && !fortApproach.Committed &&
                    committedFortApproach.Unit == null && fortReserveOrder.mode == WpMode.Move) &&
                home.GetCreationMovePoint(out int gx, out int gy) &&
                ZAiGeometry.DistanceSquared(threat, gx, gy) <= pursuit * pursuit &&
                fortReserve.CanAttackObject(threat) && SafeShot(fortReserve, threat) &&
                CanCommitAttack(fortReserve, threat))
            {
                orders.Reserve(fortReserve.Id);
                return;
            }
            // Use a Grunt as mobile support when a committed approach needs it at another post.
            if (standingFortReserve && fortReserve?.Type == "grunt" && CanPlanUnit(fortReserve) &&
                TryEmergencyFortSupport(fortReserve))
            {
                standingFortReserve = false;
                fortApproach = committedFortApproach;
                fortReserveOrder = fortReserve.Waypoints[0];
                orders.Reserve(fortReserve.Id);
                return;
            }
            if (fortReserve != null && standingFortReserve && fortApproaches.Count == 0 &&
                fortReserve.Waypoints.Count > 1 && fortReserve.PathMode == WpMode.PickupGrenades &&
                fortReserve.Waypoints[1].mode == WpMode.Move && fortReserve.Waypoints[1].x == fortReserveOrder.x &&
                fortReserve.Waypoints[1].y == fortReserveOrder.y)
            {
                orders.Reserve(fortReserve.Id);
                return;
            }
            if (fortReserve != null && CanPlanUnit(fortReserve) && (MaintainsDefense(fortReserve, fortReserveOrder) ||
                orders.Send(fortReserve, fortReserveOrder, urgent: fortApproach.Committed,
                    reason: standingFortReserve ? "Guard the vulnerable fort entrance" : "Intercept a fort approach",
                    objective: home, guard: true))) orders.Reserve(fortReserve.Id);
        }

        ZObject FortAttackTarget(ZObject enemy) =>
            (!sight.HasLimitedInformation && enemy.Waypoints.Count > 0 &&
                enemy.Waypoints[0].mode is WpMode.Attack or WpMode.Agro
                ? world.Get(enemy.Waypoints[0].refId) : ObservedOrderTarget(enemy, WpMode.Attack)) ?? enemy.AttackObject;

        bool HasFortOrder(ZObject enemy) => ObservedOrderTarget(enemy, WpMode.EnterFort) == home ||
            !sight.HasLimitedInformation && ZAiTeamPlay.OrderThreatensFort(enemy, home);

        bool HasHomeTerritoryOrder(ZObject enemy, ZObject target)
        {
            if (!enemy.CanMove || !enemy.CanAttack() || home.ZoneIndex < 0) return false;
            if (target != null && world.AreAllied(team, target.Owner) &&
                world.GetZoneIndex(target.CenterX, target.CenterY) == home.ZoneIndex) return true;
            if (!sight.HasLimitedInformation && enemy.Waypoints.Count > 0 &&
                enemy.Waypoints[0] is { mode: WpMode.Move or WpMode.ForceMove } order)
                return world.GetZoneIndex(order.x, order.y) == home.ZoneIndex;
            return confirmedApproaches.TryGetValue(enemy, out var intent) &&
                intent.Mode is WpMode.Move or WpMode.ForceMove &&
                world.GetZoneIndex(intent.X, intent.Y) == home.ZoneIndex;
        }

        int ObserveFortIntents(int gateX, int gateY)
        {
            int signature = 0;
            fortIntents.Clear();
            foreach (var enemy in enemies)
            {
                if (!enemy.IsUnit || enemy.Stunned) continue;
                var target = FortAttackTarget(enemy);
                bool atFort = HasFortOrder(enemy) || target == home || HasHomeTerritoryOrder(enemy, target);
                bool atGun = target != null && target.Kind == ZKind.Cannon && world.AreAllied(team, target.Owner) &&
                    ZAiGeometry.DistanceSquared(target, gateX, gateY) <= 176L * 176;
                if (!atFort && !atGun) continue;
                fortIntents.Add(enemy);
                if (!fortIntentSince.ContainsKey(enemy)) fortIntentSince.Add(enemy, world.Time);
                int zone = world.GetZoneIndex(enemy.CenterX, enemy.CenterY);
                signature = unchecked(signature * 31 + (enemy.Id * 7 + (target?.Id ?? 0)) * 31 + zone);
            }
            endedFortIntents.Clear();
            foreach (var enemy in fortIntentSince.Keys)
                if (!fortIntents.Contains(enemy)) endedFortIntents.Add(enemy);
            foreach (var enemy in endedFortIntents) fortIntentSince.Remove(enemy);
            return signature;
        }

        double FortResponseTime(FortApproach approach)
        {
            var enemy = approach.Unit;
            if (enemy == null || level == ZBotDifficulty.Zod ||
                !fortIntentSince.TryGetValue(enemy, out double since)) return world.Time;
            int from = world.GetZoneIndex(enemy.CenterX, enemy.CenterY);
            if (from < 0 || home.ZoneIndex < 0 || from == home.ZoneIndex ||
                AreAdjacentTerritories(from, home.ZoneIndex)) return world.Time;
            int crossings = fortRouteCrossings.TryGetValue(enemy, out var routeCrossings) ? routeCrossings :
                TerritorySteps(enemy.CenterX, enemy.CenterY, home.CenterX, home.CenterY);
            if (crossings <= 1) return world.Time;
            int profileDelay = level switch
            {
                ZBotDifficulty.Noob => 4,
                ZBotDifficulty.Alright => 2,
                _ => 0
            };
            return since + FirstIntermediateTerritoryDelay + profileDelay +
                (crossings - 2) * (AdditionalTerritoryDelay + profileDelay);
        }

        int CountFortRouteCrossings(List<(int X, int Y, double Time)> route)
        {
            int previous = world.GetZoneIndex(route[0].X, route[0].Y);
            int crossings = 0;
            for (int i = 1; i < route.Count; i++)
            {
                var start = route[i - 1];
                var end = route[i];
                int samples = Math.Max(1, (Math.Max(Math.Abs(end.X - start.X), Math.Abs(end.Y - start.Y)) + 15) / 16);
                for (int step = 1; step <= samples; step++)
                {
                    int zone = world.GetZoneIndex(start.X + (end.X - start.X) * step / samples,
                        start.Y + (end.Y - start.Y) * step / samples);
                    if (zone < 0 || zone == previous) continue;
                    if (previous >= 0) crossings++;
                    if (zone == home.ZoneIndex) return crossings;
                    previous = zone;
                }
            }
            return crossings;
        }

        bool PlanFortInterception()
        {
            for (int i = synchronizedAttacks.Count - 1; i >= 0; i--)
            {
                var attack = synchronizedAttacks[i];
                if (attack.Fort != home) continue;
                if (world.UseAi2026TacticalGroups && ContinueSynchronizedAttack(attack)) return true;
                CancelSynchronizedAttack(attack);
                synchronizedAttacks.RemoveAt(i);
            }
            if (!world.UseAi2026TacticalGroups || committedFortApproach.Unit is not { IsUnit: true } target ||
                world.Time + 1e-6 < nextFortInterception) return false;
            double responseAt = FortResponseTime(committedFortApproach);
            if (world.Time < responseAt && committedFortApproach.Breach > responseAt + GroupAttackHorizon)
                return false;
            nextFortInterception = world.Time + FortReviewInterval;
            int previews = level == ZBotDifficulty.Zod ? int.MaxValue : 4;
            double deadline = committedFortApproach.Breach;
            // After a cannon is lost, the approach can still be stopped before the enemy reaches the entrance.
            foreach (var approach in fortApproaches)
                if (approach.Unit == target && approach.AtGate) deadline = Math.Max(deadline, approach.Breach);
            return TrySynchronizedAttack(target, ref previews, home, deadline);
        }

        double nextFortInterception;

        void ReviewHomeApproaches(int gateX, int gateY)
        {
            fortAttackEvents.RemoveWhere(pair => world.Get(pair.Attacker)?.AttackObject?.Id != pair.Target);
            if (level == ZBotDifficulty.Zod) ReviewFortPerimeter(gateX, gateY);
            fortCover.Clear();
            foreach (var ally in allies)
                if (ally.Kind == ZKind.Cannon && !ally.Stunned && ally.CanAttack() &&
                    ZAiGeometry.DistanceSquared(ally, gateX, gateY) <= 560L * 560)
                    fortCover.Add(ally);

            fortApproaches.Clear();
            fortRouteCrossings.Clear();
            fortBombardment.Clear();
            Array.Clear(fortRaiders, 0, fortRaiders.Length);
            foreach (var enemy in enemies)
            {
                if (!enemy.IsUnit || enemy.IsMinion || enemy.Stunned ||
                    ZAiGeometry.DistanceSquared(enemy, gateX, gateY) > 560L * 560) continue;
                var target = FortAttackTarget(enemy);
                if (fortIntents.Contains(enemy) || target != null && fortCover.Contains(target))
                    fortRaiders[(int)enemy.Owner]++;
            }
            foreach (var enemy in enemies)
            {
                if (!enemy.IsUnit || enemy.Stunned || enemy.U == null) continue;
                var target = FortAttackTarget(enemy);
                bool entering = HasFortOrder(enemy);
                bool territoryApproach = HasHomeTerritoryOrder(enemy, target);
                bool committed = entering || territoryApproach || target == home || target != null && fortCover.Contains(target);
                if (!committed && ZAiGeometry.DistanceSquared(enemy, gateX, gateY) > 560L * 560) continue;
                // A follower can finish its inherited entry while the leader stops to fight.
                // Count only confirmed entry orders for followers, never nearby movement.
                bool canEnter = enemy.CanMove && home.CanEnterFort(enemy.Owner) &&
                    (!enemy.IsMinion || entering && (sight.HasLimitedInformation ||
                     enemy.PathMode == WpMode.EnterFort && enemy.Waypoints[0].refId == home.Id));
                if (canEnter)
                    ReviewGateApproach(enemy, enemy.U, enemy.CenterX, enemy.CenterY, 0, enemy.Health,
                        committed, gateX, gateY);
                if (target == home || target != null && fortCover.Contains(target) ||
                    canEnter && enemy.CanAttack() && (entering || territoryApproach || enemy.IsRobot))
                    ReviewFireApproach(enemy, enemy.U, enemy.CenterX, enemy.CenterY, 0, enemy.Health,
                        target, committed, gateX, gateY);
            }

            if (level == ZBotDifficulty.Zod)
                foreach (var producer in objectives)
                {
                    if (!producer.IsProducer || !producer.Building || !HostileSite(producer) ||
                        !producer.GetCreationMovePoint(out int x, out int y) ||
                        world.S.Unit(producer.CurUnit) is not ZUnitSettings stats) continue;
                    ReviewFortProduction(producer.Owner, stats, x, y, producer.ProductionTimeLeft, gateX, gateY);
                }
            else if (level == ZBotDifficulty.Skilled)
                foreach (var entry in reinforcements)
                    ReviewFortProduction(entry.Owner, entry.Stats, entry.X, entry.Y,
                        TimeUntilReady(entry), gateX, gateY);

            ReviewCombinedFortFire();
            var previous = fortReserve;
            fortReserve = null;
            standingFortReserve = false;
            fortApproach = default;
            committedFortApproach = default;
            double earliest = double.PositiveInfinity;
            double protectedBreach = double.PositiveInfinity;
            foreach (var approach in fortApproaches)
            {
                if (approach.Committed && approach.Unit != null &&
                    (committedFortApproach.Unit == null || approach.Breach < committedFortApproach.Breach))
                    committedFortApproach = approach;
                if (approach.Breach < earliest && fortReserve == null)
                {
                    earliest = approach.Breach;
                    fortApproach = approach;
                }
                if (approach.Breach >= protectedBreach ||
                    !FindHomeInterceptor(approach, previous, gateX, gateY, out var guard, out var order)) continue;
                protectedBreach = approach.Breach;
                fortApproach = approach;
                fortReserve = guard;
                fortReserveOrder = order;
            }
            if (level == ZBotDifficulty.Zod && fortReserve == null &&
                NeedsStandingGuard(gateX, gateY) && !HasStrongEntranceCover(gateX, gateY) && !CanEndWithLocalCounterattack())
                AssignStandingFortGuard(previous, gateX, gateY);
            if (previous != null && previous != fortReserve && Alive(previous) && previous.Owner == team)
                orders.ReleaseDefense(previous, home);
            if (committedFortApproach.Unit != null && world.DebugDecision != null)
                world.DebugDecision(home, "Fort defense", $"{committedFortApproach.Unit.Type} #{committedFortApproach.Unit.Id} " +
                    $"threatens the fort in {committedFortApproach.Breach - world.Time:F1}s; local guard #{fortReserve?.Id ?? -1}");
            if (fortApproaches.Count == 0) exposureSince = -1;
            else if (exposureSince < 0) exposureSince = world.Time;
        }

        bool HasStrongEntranceCover(int gateX, int gateY)
        {
            int howitzers = 0;
            foreach (var cannon in fortCover)
            {
                if (cannon.Owner != team ||
                    !IsEntranceMount(home, cannon.LocX, cannon.LocY) &&
                    ZAiGeometry.DistanceSquared(cannon, gateX, gateY) > 176L * 176 ||
                    !CannonProvidesCoverage(cannon, gateX, gateY)) continue;
                if (cannon.Type == "missile_cannon" || cannon.Type == "howitzer" && ++howitzers >= 2) return true;
            }
            return false;
        }

        // A permanent post ties up a large share of a small opening capture force.
        // Keep cover under fog when another unit can scout, and against known threats.
        bool NeedsStandingGuard(int gateX, int gateY)
        {
            // A lone scout cannot discover the first flag while permanently guarding the gate.
            if (!InitialRush || (sight.HasLimitedInformation && units.Count > 1) ||
                fortApproaches.Count != 0)
                return true;
            if (units.Count > 3 && (!ProactiveCombat || !units.Exists(u => IsTankThreat(u) &&
                u.CanMove && u.CanAttack() && !u.Stunned && !u.ShowsCriticalTankDamage)))
            {
                int guns = 0;
                foreach (var cannon in fortCover)
                    if (cannon.IsTowerGun && cannon.Owner == team && Alive(cannon) && !cannon.Stunned &&
                        IsEntranceMount(home, cannon.LocX, cannon.LocY) && cannon.CanAttack()) guns++;
                if (guns < 2) return true;
            }
            foreach (var enemy in enemies)
            {
                if (!enemy.IsMobile || enemy.IsMinion) continue;
                double reach = LocalFortDefenseRadius + 8 * NaturalRushSpeed(enemy) * ZConst.ROAD_SPEED;
                if (ZAiGeometry.DistanceSquared(enemy, gateX, gateY) <= reach * reach) return true;
            }
            return false;
        }

        void AssignStandingFortGuard(ZObject previous, int gateX, int gateY)
        {
            previous ??= preferredFortGuard;
            double best = double.PositiveInfinity;
            foreach (var unit in units)
            {
                int radius = unit == previous ? LocalFortDefenseRadius + 120 : LocalFortDefenseRadius;
                if (!unit.CanMove || !unit.CanAttack() || !CanPlanUnit(unit) || InEngagedFormation(unit) ||
                    unit == sortieCrew || unit == bridgeCutUnit ||
                    unit.AttackObject != null || WithdrawalInProgress(unit) ||
                    unit != previous && (IsFrontCover(unit) || siegeCrew.Contains(unit) || unit.Waypoints.Count != 0) ||
                    ZAiGeometry.DistanceSquared(unit, gateX, gateY) > (long)radius * radius)
                    continue;

                int x = fortReserveOrder.x, y = fortReserveOrder.y;
                if (!(unit == previous && fortReserveOrder.mode == WpMode.Move &&
                    ZAiGeometry.DistanceSquared(home, x, y) <= LocalFortDefenseRadius * LocalFortDefenseRadius &&
                    MaintainsDefense(unit, fortReserveOrder)) &&
                    !TryGateInterceptPost(unit, gateX, gateY, out x, out y)) continue;
                double eta = SalvageTravel(unit, x, y, before: tuning.FortHorizon);
                if (!double.IsFinite(eta) || ThreatAlongMove(unit, x, y, considerLethalRisk: true) != null ||
                    RouteDamage(unit, x, y, eta + 1) >= unit.Health * .25) continue;
                // Keep a useful guard in place while the entrance still needs one.
                double score = unit == previous ? -1 : eta;
                if (score >= best) continue;
                best = score;
                fortReserve = unit;
                fortReserveOrder = ZWaypoint.Move(x, y);
                standingFortReserve = true;
            }
            if (standingFortReserve) preferredFortGuard = fortReserve;
        }

        void ReviewFortProduction(Team owner, ZUnitSettings stats, int x, int y, double ready, int gateX, int gateY)
        {
            if (ready < 0 || ready > FortProductionWarning || stats.move_speed <= 0 ||
                ZAiGeometry.DistanceSquared(home, x, y) > 560L * 560) return;
            var produced = ProducedRouteUnit(owner, stats, x, y);
            ReviewGateApproach(null, stats, x, y, ready, stats.MaxHealth, false, gateX, gateY, produced);
            if (stats.Damage > 0) ReviewFireApproach(null, stats, x, y, ready, stats.MaxHealth, null, false,
                gateX, gateY, produced);
        }

        void ReviewGateApproach(ZObject enemy, ZUnitSettings stats, int x, int y, double ready,
            double health, bool committed, int gateX, int gateY, ZObject produced = null)
        {
            double distance = Math.Sqrt(ZAiGeometry.DistanceSquared(home, x, y));
            if (!committed && enemy != null && distance > 260 &&
                (gateX - x) * enemy.Dx + (gateY - y) * enemy.Dy <= distance * 2) return;
            // An explicit entry order can follow a long detour without becoming harmless.
            double horizon = committed ? double.PositiveInfinity : FortApproachHorizon;
            var route = enemy == null ? TimedRouteFrom(produced, x, y, gateX, gateY) :
                ObjectiveRoute(enemy, gateX, gateY);
            double travel = route == null ? double.PositiveInfinity : route[route.Count - 1].Time;
            if (!double.IsFinite(travel) || ready + travel > horizon)
            {
                if (committed && world.DebugDecision != null)
                    world.DebugDecision(home, "Fort defense", $"{enemy.Type} #{enemy.Id} has a gate route of {travel:F1}s");
                return;
            }
            if (committed && route != null)
                fortRouteCrossings[enemy] = CountFortRouteCrossings(route);
            double damage = FortCoverDamage(enemy, gateX, gateY, ready, travel, 0, route);
            if (committed && world.DebugDecision != null)
                world.DebugDecision(home, "Fort defense", $"{enemy.Type} #{enemy.Id} can reach the gate in {travel:F1}s; " +
                    $"fixed guns forecast {damage:F0} damage against {health:F0} health");
            if (damage < health)
                fortApproaches.Add(new FortApproach(enemy, stats, gateX, gateY, world.Time + ready,
                    world.Time + ready + travel, health - damage, committed, atGate: true));
        }

        void ReviewFireApproach(ZObject enemy, ZUnitSettings stats, int x, int y, double ready, double health,
            ZObject target, bool committed, int gateX, int gateY, ZObject produced = null)
        {
            if (stats.Damage <= 0) return;
            if (target == home)
                ReviewFortTarget(enemy, stats, x, y, ready, health, home, committed);
            foreach (var gun in fortCover)
                if ((target == gun || IsEntranceMount(home, gun.LocX, gun.LocY) || CannonProvidesCoverage(gun, gateX, gateY)) &&
                    (enemy == null || enemy.CanAttackObject(gun)))
                    ReviewFortTarget(enemy, stats, x, y, ready, health, gun, committed && target == gun, produced);
        }

        void ReviewFortTarget(ZObject enemy, ZUnitSettings stats, int x, int y, double ready, double health,
            ZObject target, bool committed, ZObject produced = null)
        {
            int range = enemy?.RangeTo(target) ?? stats.attack_radius;
            double distance = Math.Sqrt(ZAiGeometry.DistanceSquared(target, x, y));
            if (range <= 0 || !committed && enemy != null && distance > range + 80) return;
            double fraction = Math.Min(1, Math.Max(0, range - 8) / Math.Max(1, distance));
            int fireX = target.CenterX + (int)((x - target.CenterX) * fraction);
            int fireY = target.CenterY + (int)((y - target.CenterY) * fraction);
            if (world.EngageBarrierBetween(fireX, fireY, target.CenterX, target.CenterY) ||
                enemy != null && enemy.LosActive &&
                !world.Sight.ClearFrom(fireX, fireY, world.Sight.ExemptOf(enemy), target)) return;
            if (fraction < 1 && enemy != null && !enemy.CanMove) return;
            var route = enemy != null ? ObjectiveRoute(enemy, fireX, fireY) : TimedRouteFrom(produced, x, y, fireX, fireY);
            if (route == null) return;
            double travel = route[route.Count - 1].Time;
            double power = enemy == null ? FortWeaponPower(stats) : ExpectedCombatFirepower(enemy, target);
            if (power <= 0) return;
            if (target == home)
            {
                double firingStarts = Math.Max(travel, enemy.AiWeaponWait);
                if (!double.IsFinite(firingStarts)) return;
                double fireFlight = enemy.DamageIsMissile
                    ? Math.Sqrt(ZAiGeometry.DistanceSquared(home, fireX, fireY)) / Math.Max(1, enemy.MissileSpeed) : 0;
                double arrivingHealth = health - FortCoverDamage(enemy, fireX, fireY, 0, travel, firingStarts - travel, route);
                if (arrivingHealth > 0)
                    fortBombardment.Add((enemy, fireX, fireY, firingStarts + fireFlight, power, arrivingHealth));
                return;
            }
            double fireTime = Math.Max(0, (enemy?.AiWeaponWait ?? 0) - travel) + target.Health / power;
            if (ready + travel + fireTime > FortApproachHorizon) return;
            double damage = FortCoverDamage(enemy, fireX, fireY, ready, travel, fireTime, route);
            if (damage < health)
                fortApproaches.Add(new FortApproach(enemy, stats, fireX, fireY, world.Time + ready,
                    world.Time + ready + travel + fireTime, health - damage, committed));
        }

        void ReviewCombinedFortFire()
        {
            if (fortBombardment.Count == 0) return;
            fortBombardment.Sort((a, b) => a.Arrival != b.Arrival
                ? a.Arrival.CompareTo(b.Arrival) : a.Unit.Id.CompareTo(b.Unit.Id));
            for (int camp = (int)Team.Red; camp <= (int)Team.Black; camp++)
            {
                var lead = fortBombardment.FindIndex(entry => (int)entry.Unit.Owner == camp);
                if (lead < 0) continue;
                double hp = home.Health, firepower = 0, time = fortBombardment[lead].Arrival;
                for (int i = lead; i < fortBombardment.Count; i++)
                {
                    var attacker = fortBombardment[i];
                    if ((int)attacker.Unit.Owner != camp) continue;
                    double gap = attacker.Arrival - time;
                    if (gap * firepower >= hp) break;
                    hp -= gap * firepower;
                    time = attacker.Arrival;
                    firepower += attacker.Power;
                }
                double deadline = world.Time + time + hp / firepower;
                foreach (var attacker in fortBombardment)
                {
                    if ((int)attacker.Unit.Owner != camp || world.Time + attacker.Arrival >= deadline) continue;
                    fortApproaches.Add(new FortApproach(attacker.Unit, attacker.Unit.U, attacker.X, attacker.Y,
                        world.Time, deadline, attacker.Health, committed: true, bombardment: true));
                }
            }
        }

        double FortCoverDamage(ZObject enemy, int endX, int endY, double ready, double travel, double firing,
            List<(int X, int Y, double Time)> route)
        {
            double damage = 0;
            foreach (var gun in fortCover)
            {
                if (enemy != null && !gun.CanAttackObject(enemy)) continue;
                double available = Math.Max(0, gun.AiWeaponWait - ready);
                double power = enemy == null ? FortWeaponPower(gun.U) : ExpectedCombatFirepower(gun, enemy);
                double gunLoss = double.PositiveInfinity;
                int stepCount = Math.Min(16, 2 * route.Count);
                int routeIndex = 0;
                for (int step = 0; step < stepCount; step++)
                {
                    double start = travel * step / stepCount, end = travel * (step + 1) / stepCount;
                    double sample = (start + end) / 2;
                    var (px, py) = SampleObjectiveRoute(route, sample, ref routeIndex);
                    if (enemy != null && enemy.CanAttackObject(gun) &&
                        ZAiGeometry.DistanceSquared(gun, px, py) <= (long)enemy.RangeTo(gun) * enemy.RangeTo(gun) &&
                        !world.EngageBarrierBetween(px, py, gun.CenterX, gun.CenterY) &&
                        (!enemy.LosActive || world.Sight.ClearFrom(px, py, world.Sight.ExemptOf(enemy), gun)))
                        gunLoss = Math.Min(gunLoss, Math.Max(start, enemy.AiWeaponWait) +
                            gun.Health / Math.Max(1, ExpectedCombatFirepower(enemy, gun)));
                    if (CannonProvidesCoverage(gun, px, py))
                        damage += power * Math.Max(0, Math.Min(end, gunLoss) - Math.Max(available, start));
                }
                if (CannonProvidesCoverage(gun, endX, endY))
                    damage += power * Math.Max(0, Math.Min(travel + firing, gunLoss) - Math.Max(travel, available));
            }
            // A gun cannot spend the same firing window on every simultaneous attacker.
            int attackers = enemy == null ? 1 : Math.Max(1, fortRaiders[(int)enemy.Owner]);
            return damage / (1.25 + .25 * (attackers - 1));
        }

        static double FortWeaponPower(ZUnitSettings stats) => stats == null ? 0 :
            stats.Damage * (stats.attack_missile_speed > 0 || stats.name == ZElectro.Type ? 1 : stats.attack_damage_chance) /
            Math.Max(.2, stats.attack_speed);

        bool FindHomeInterceptor(FortApproach approach, ZObject previous, int gateX, int gateY,
            out ZObject guard, out ZWaypoint order)
        {
            guard = null;
            order = default;
            double deadline = approach.Breach - world.Time;
            double best = double.PositiveInfinity;
            var enemy = approach.Unit;
            double responseAt = FortResponseTime(approach);
            bool immediateLocalDefense = approach.Committed && responseAt <= world.Time &&
                (world.GetZoneIndex(enemy.CenterX, enemy.CenterY) == home.ZoneIndex ||
                 AreAdjacentTerritories(world.GetZoneIndex(enemy.CenterX, enemy.CenterY), home.ZoneIndex));
            foreach (var unit in units)
            {
                if (!unit.CanMove || !unit.CanAttack() || !CanPlanUnit(unit) || InEngagedFormation(unit) || unit == sortieCrew ||
                    unit != previous && (IsFrontCover(unit) && !immediateLocalDefense ||
                        unit.AttackObject != null && unit.AttackObject != enemy &&
                        (!immediateLocalDefense || unit.WithinAttackRadius(unit.AttackObject))) ||
                    WithdrawalInProgress(unit) || HasMissionOtherThanCombat(unit)) continue;
                var distance = ZAiGeometry.DistanceSquared(unit, gateX, gateY);
                // A planned or idle attacker can hold a local guard. Only a confirmed approach can divert a unit farther out.
                int directRadius = approach.Committed ? LocalFortDefenseRadius + 120 : LocalFortDefenseRadius;
                if (distance > directRadius * directRadius) continue;
                double power = enemy == null ? FortWeaponPower(unit.U) : ExpectedCombatFirepower(unit, enemy);
                if (power <= 0) continue;
                double damageTime = Math.Max(0, approach.RemainingHealth / power - unit.AttackSpeed);
                ZWaypoint candidate;
                double arrival;
                if (approach.Committed && deadline <= FortApproachHorizon && enemy != null && SafeShot(unit, enemy) &&
                    unit.CanAttackObject(enemy) && CanCommitAttack(unit, enemy) &&
                    (arrival = TimeToFire(unit, enemy, deadline)) + damageTime <= deadline)
                {
                    candidate = new ZWaypoint { mode = WpMode.Attack, refId = enemy.Id,
                        x = enemy.CenterX, y = enemy.CenterY, attackTo = true };
                }
                else
                {
                    if (distance > LocalFortDefenseRadius * LocalFortDefenseRadius ||
                        !TryFortApproachPost(unit, approach, gateX, gateY, deadline, out int x, out int y, out arrival) ||
                        Math.Max(arrival, approach.Ready - world.Time) + damageTime > deadline) continue;
                    candidate = ZWaypoint.Move(x, y);
                }
                if (unit != previous && world.Time < responseAt && responseAt + arrival + damageTime < approach.Breach)
                    continue;
                double score = arrival + damageTime - (unit == previous ? FortReviewInterval : 0);
                if (score >= best) continue;
                best = score;
                guard = unit;
                order = candidate;
            }
            return guard != null;
        }

        bool TryFortApproachPost(ZObject unit, FortApproach approach, int gateX, int gateY, double deadline,
            out int x, out int y, out double arrival)
        {
            x = unit.CenterX;
            y = unit.CenterY;
            arrival = unit.AiWeaponWait;
            if (CanCoverFortApproach(unit, approach, x, y)) return true;

            if (TryGateInterceptPost(unit, gateX, gateY, out x, out y) && CanCoverFortApproach(unit, approach, x, y))
            {
                arrival = Math.Max(unit.AiWeaponWait, SalvageTravel(unit, x, y, before: deadline));
                if (arrival < deadline) return true;
            }

            // A gun can be attacked from a lane that the entrance post cannot see.
            double dx = gateX - approach.X, dy = gateY - approach.Y;
            double distance = Math.Max(1, Math.Sqrt(dx * dx + dy * dy));
            double range = Math.Max(1, unit.AttackRadius - 16);
            x = approach.X + (int)(dx * range / distance);
            y = approach.Y + (int)(dy * range / distance);
            arrival = double.PositiveInfinity;
            if ((long)(x - gateX) * (x - gateX) + (long)(y - gateY) * (y - gateY) >
                LocalFortDefenseRadius * LocalFortDefenseRadius || !CanCoverFortApproach(unit, approach, x, y)) return false;
            arrival = Math.Max(unit.AiWeaponWait, SalvageTravel(unit, x, y, before: deadline));
            return arrival < deadline;
        }

        bool CanCoverFortApproach(ZObject unit, FortApproach approach, int x, int y)
        {
            int range = approach.Unit == null ? unit.AttackRadius : unit.RangeTo(approach.Unit);
            long distance = (long)(x - approach.X) * (x - approach.X) + (long)(y - approach.Y) * (y - approach.Y);
            if (distance > (long)range * range || world.EngageBarrierBetween(x, y, approach.X, approach.Y) ||
                unit.LosActive && !world.Sight.Clear(x, y, 0, approach.X, approach.Y, 0)) return false;
            int enemyRange = approach.Unit?.RangeTo(unit) ?? approach.Stats.attack_radius;
            if (distance > (long)enemyRange * enemyRange) return true;
            if (approach.Stats.name == ZElectro.Type && unit.CanBeStunned() && !unit.IsElectroWeapon) return false;
            double enemyPower = approach.Unit == null ? FortWeaponPower(approach.Stats) :
                ExpectedCombatFirepower(approach.Unit, unit);
            double ownPower = approach.Unit == null ? FortWeaponPower(unit.U) : ExpectedCombatFirepower(unit, approach.Unit);
            return unit.Health * ownPower >= approach.RemainingHealth * enemyPower;
        }
        void PlanFortSecurity()
        {
            if (world.Time + 1e-6 < nextFortReview || !home.GetCreationMovePoint(out int gateX, out int gateY)) return;
            nextFortReview = world.Time + tuning.Strategy;
            PlanFortCannon(gateX, gateY);
        }
        double nextCoveredFortRedeployment;
        readonly Dictionary<ZObject, (ZObject Flag, Team Owner, ZWaypoint Order, double Until)> fortRedeployments = new();
        readonly List<ZObject> completedFortRedeployments = new();

        void MaintainFortRedeployments()
        {
            if (EmergencyAtHome) { fortRedeployments.Clear(); return; }
            completedFortRedeployments.Clear();
            foreach (var (unit, mission) in fortRedeployments)
            {
                if (!Alive(unit) || unit.Owner != team || world.Time >= mission.Until || unit.AttackObject != null ||
                    mission.Flag.Owner != mission.Owner)
                {
                    completedFortRedeployments.Add(unit);
                    continue;
                }
                if (unit.BehaviorDodging || orders.IsReserved(unit.Id)) continue;
                if (!MaintainsDefense(unit, mission.Order) || WithdrawalInProgress(unit)) completedFortRedeployments.Add(unit);
                else if (mission.Order.refId < 0 && level >= ZBotDifficulty.Skilled &&
                    ZAiGeometry.DistanceSquared(unit, mission.Order.x, mission.Order.y) <= 20L * 20 &&
                    TryClaimFromFieldPost(unit)) completedFortRedeployments.Add(unit);
                else if (ThreatAlongMove(unit, mission.Order.x, mission.Order.y, considerLethalRisk: true) == null)
                    orders.Reserve(unit.Id);
            }
            foreach (var unit in completedFortRedeployments) fortRedeployments.Remove(unit);
        }

        bool TryClaimFromFieldPost(ZObject unit)
        {
            ZObject objective = null;
            double best = 0;
            foreach (var flag in objectives)
            {
                if (flag.Type != "flag" || world.AreAllied(team, flag.Owner) || !world.CanCaptureFlag(team, flag) ||
                    assigned.ContainsKey(flag.Id)) continue;
                if (!CanReachTerritory(unit, flag, flag.CenterX, flag.CenterY, out double travel) ||
                    travel >= fortResponseDeadline) continue;
                double value = FlagImportance(flag) / (1 + travel * .17);
                if (value <= best || !CanShiftTerritorialCover(unit, flag, flag.CenterX, flag.CenterY, travel) ||
                    !CanStageWithCover(unit, flag.CenterX, flag.CenterY, travel) ||
                    ExposedCrateOnLeg(unit, flag.CenterX, flag.CenterY, travel + 3) != null ||
                    !CanCompleteFlagRun(unit, flag, travel)) continue;
                (objective, best) = (flag, value);
            }
            return objective != null && Issue(unit, objective, WpMode.Move, urgent: true,
                reason: "Advance from an outer post to a reachable flag");
        }

        void RedeploySurplusFortDefense()
        {
            if (world.Time < nextCoveredFortRedeployment || world.Time < OpeningClaimEnd ||
                !home.GetCreationMovePoint(out int gateX, out int gateY) ||
                homeThreatened && (homeThreat.Deadline <= 16 || homeThreat.Enemy.AttackObject == home)) return;
            nextCoveredFortRedeployment = world.Time + 1;
            bool covered = level == ZBotDifficulty.Zod ? HasStrongEntranceCover(gateX, gateY) : CannonCovers(gateX, gateY);
            int nearby = 0;
            foreach (var unit in units)
                if (ZAiGeometry.DistanceSquared(unit, gateX, gateY) <= 235L * 235 && !LeavingFort(unit)) nearby++;
            int surplus = nearby - (covered ? 2 : 3);
            if (surplus <= 0) return;
            ZObject runner = null, objective = null, screen = null, outpost = null;
            double best = double.PositiveInfinity;
            double bestScreen = double.PositiveInfinity;
            foreach (var unit in units)
            {
                if (!AvailableSurplus(unit)) continue;
                foreach (var flag in world.Flags)
                {
                    if (ZAiGeometry.DistanceSquared(flag, gateX, gateY) < 260L * 260 || assigned.ContainsKey(flag.Id)) continue;
                    if (!world.AreAllied(team, flag.Owner))
                    {
                        if (!world.CanCaptureFlag(team, flag)) continue;
                        double eta = SalvageTravel(unit, flag.CenterX, flag.CenterY, boarding: true, before: Math.Min(best, 38));
                        if (!double.IsFinite(eta) || !CanCompleteFlagRun(unit, flag, eta) ||
                            ExposedCrateOnLeg(unit, flag.CenterX, flag.CenterY, eta + 3) != null) continue;
                        best = eta;
                        runner = unit;
                        objective = flag;
                    }
                    else if (FrontPressure(flag, out _) > 0 && !OutpostAlreadyHasMobileCover(flag))
                    {
                        double eta = SalvageTravel(unit, flag.CenterX, flag.CenterY, before: Math.Min(bestScreen, 34));
                        if (!double.IsFinite(eta) || !CanHoldTerritory(unit, flag, flag.CenterX, flag.CenterY, eta) ||
                            ExposedCrateOnLeg(unit, flag.CenterX, flag.CenterY, eta + 3) != null) continue;
                        bestScreen = eta;
                        screen = unit;
                        outpost = flag;
                    }
                }
            }
            bool dispatched = runner != null && Issue(runner, objective, WpMode.Move, reason: "Redeploy surplus mobile defense from the fort");
            if (dispatched)
                RememberRedeployment(runner, objective, best);
            else if (screen != null && IssueMove(screen, outpost.CenterX, outpost.CenterY, "Screen a pressured outpost with surplus fort defense"))
            {
                RememberRedeployment(screen, outpost, bestScreen);
                dispatched = true;
            }
            if (level >= ZBotDifficulty.Skilled && !WinningEndgame && (!dispatched || surplus >= 2))
                StageSurplusOnAnOuterApproach();

            void StageSurplusOnAnOuterApproach()
            {
                ZObject staged = null, sector = null;
                int postX = 0, postY = 0;
                double travel = 0, lowestCost = double.PositiveInfinity;
                foreach (var flag in world.Flags)
                {
                    double dx = flag.CenterX - gateX, dy = flag.CenterY - gateY;
                    double distance = Math.Sqrt(dx * dx + dy * dy);
                    if (distance < 360 || !sight.CanSee(flag.CenterX, flag.CenterY, false) ||
                        (world.AreAllied(team, flag.Owner) ? FrontPressure(flag, out _) <= 0 : !world.CanCaptureFlag(team, flag))) continue;
                    foreach (var unit in units)
                    {
                        if (!AvailableSurplus(unit)) continue;
                        for (int side = -2; side <= 2; side++)
                        {
                            int x = gateX + (int)((dx * 292 - side * dy * 72) / distance);
                            int y = gateY + (int)((dy * 292 + side * dx * 72) / distance);
                            double eta = SalvageTravel(unit, x, y, before: Math.Min(18, lowestCost));
                            double cost = eta + distance / 180 + Math.Abs(side) * .75;
                            if (cost >= lowestCost || StageOccupied(x, y) ||
                                !CanShiftTerritorialCover(unit, flag, x, y, eta) || !CanStageWithCover(unit, x, y, eta) ||
                                ThreatAlongMove(unit, x, y, considerLethalRisk: true) != null ||
                                RouteDamage(unit, x, y, eta + 1) >= unit.Health * .25 ||
                                ExposedCrateOnLeg(unit, x, y, eta + 3) != null) continue;
                            (staged, sector, postX, postY, travel, lowestCost) = (unit, flag, x, y, eta, cost);
                        }
                    }
                }
                if (staged != null && IssueMove(staged, postX, postY, "Stage surplus fort defense on a field approach"))
                    RememberRedeployment(staged, sector, travel, watch: true);
            }

            bool StageOccupied(int x, int y)
            {
                foreach (var ally in units)
                    if (ZAiGeometry.DistanceSquared(ally, x, y) <= 56L * 56 || MaintainsDefense(ally, ZWaypoint.Move(x, y))) return true;
                foreach (var mission in fortRedeployments.Values)
                    if (Math.Abs(mission.Order.x - x) <= 56 && Math.Abs(mission.Order.y - y) <= 56) return true;
                return false;
            }

            bool AvailableSurplus(ZObject unit) => unit != fortReserve && unit.CanAttack() && !orders.IsReserved(unit.Id) &&
                unit.CanOverwriteWP() && !unit.Stunned && !unit.BehaviorDodging && unit.AttackObject == null && !LeavingFort(unit) &&
                !IsFrontCover(unit) && !siegeCrew.Contains(unit) && !HoldingFront(unit) && !HoldingExit(unit) &&
                !WithdrawalInProgress(unit) &&
                !HasMissionOtherThanCombat(unit) && !HoldingSalvageOrder(unit) &&
                ZAiGeometry.DistanceSquared(unit, gateX, gateY) <= 235L * 235;

            void RememberRedeployment(ZObject unit, ZObject flag, double travel, bool watch = false) =>
                fortRedeployments[unit] = (flag, flag.Owner, unit.Waypoints[0], world.Time + travel + (watch ? 18 : 4));

            bool OutpostAlreadyHasMobileCover(ZObject flag)
            {
                foreach (var ally in units)
                {
                    if (ZAiGeometry.DistanceSquared(ally, flag.CenterX, flag.CenterY) <= 90L * 90 ||
                        ally.Waypoints.Count != 0 && MaintainsDefense(ally, ZWaypoint.Move(flag.CenterX, flag.CenterY))) return true;
                }
                return false;
            }

            bool LeavingFort(ZObject unit)
            {
                if (unit.Waypoints.Count == 0) return false;
                var order = unit.Waypoints[0];
                if (order.mode is not (WpMode.Move or WpMode.Attack or WpMode.ForceMove)) return false;
                long x = order.x - gateX, y = order.y - gateY;
                return x * x + y * y > 235L * 235;
            }
        }

        void ReviewFortPerimeter(int gateX, int gateY)
        {
            perimeterThreat = null;
            perimeterArrival = double.PositiveInfinity;
            var zone = world.ZoneOf(home);
            if (zone == null || !zone.Contains(gateX, gateY)) return;
            foreach (var enemy in enemies)
            {
                if (!enemy.IsUnit || enemy.IsMinion || !enemy.CanMove || enemy.Stunned ||
                    !enemy.CanAttack() || ZAiGeometry.DistanceSquared(enemy, gateX, gateY) > 720L * 720) continue;
                double dx = gateX - enemy.CenterX, dy = gateY - enemy.CenterY;
                double distance = Math.Max(1, Math.Sqrt(dx * dx + dy * dy));
                bool inside = zone.Contains(enemy.CenterX, enemy.CenterY);
                if (!inside && dx * enemy.Dx + dy * enemy.Dy < distance * 2 &&
                    (world.UseAi2026ObservedApproaches ? ObservedOrderTarget(enemy, WpMode.EnterFort) != home :
                        sight.HasLimitedInformation || !SalvageOrder(enemy, home, WpMode.EnterFort)))
                    continue;
                var route = ObjectiveRoute(enemy, gateX, gateY);
                if (route == null) continue;
                double seconds = inside ? 0 : double.PositiveInfinity;
                for (int i = 1; i < route.Count && !double.IsFinite(seconds); i++)
                {
                    var from = route[i - 1];
                    var to = route[i];
                    double entry = RushIntersection(from.X, from.Y, to.X, to.Y, zone.X, zone.Y,
                        zone.X + zone.W - 1, zone.Y + zone.H - 1);
                    if (!double.IsFinite(entry)) continue;
                    int px = from.X + (int)((to.X - from.X) * entry), py = from.Y + (int)((to.Y - from.Y) * entry);
                    seconds = from.Time + RushLegTime(enemy, from.X, from.Y, px, py,
                        NaturalRushSpeed(enemy), enemy.AiFormationSpeedLimit);
                }
                if (seconds >= perimeterArrival || seconds > 20) continue;
                int segment = 0;
                var (x, y) = SampleObjectiveRoute(route, seconds, ref segment);
                perimeterThreat = enemy;
                perimeterX = x;
                perimeterY = y;
                perimeterArrival = seconds;
            }
        }

        bool CannonCovers(int x, int y)
        {
            foreach (var ally in allies)
                if (CannonProvidesCoverage(ally, x, y)) return true;
            return false;
        }

        bool CannonProvidesCoverage(ZObject cannon, int x, int y)
        {
            if (cannon.Kind != ZKind.Cannon || !cannon.CanAttack() || cannon.AttackRadius <= 0) return false;
            if (level != ZBotDifficulty.Zod)
                return ZAiGeometry.DistanceSquared(cannon, x, y) <= (long)cannon.AttackRadius * cannon.AttackRadius &&
                    !world.EngageBarrierBetween(cannon.CenterX, cannon.CenterY, x, y);

            var site = new CannonFiringPosition(cannon.CenterX, cannon.CenterY, cannon.StandLevel,
                world.Sight.ExemptOf(cannon), cannon.IsTowerGun);
            return HasCannonFiringLine(cannon.AttackRadius, cannon.LosActive, site, x, y);
        }

        bool TryGateInterceptPost(ZObject unit, int gateX, int gateY, out int x, out int y)
        {
            double dx = gateX - home.CenterX, dy = gateY - home.CenterY;
            double length = Math.Max(1, Math.Sqrt(dx * dx + dy * dy));
            int side = (unit.CenterX - gateX) * -dy + (unit.CenterY - gateY) * dx < 0 ? -1 : 1;
            for (int i = 0; i < 2; i++)
            {
                int shoulder = (i == 0 ? side : -side) * 40;
                x = gateX + (int)((dx * 24 - dy * shoulder) / length);
                y = gateY + (int)((dy * 24 + dx * shoulder) / length);
                if (Reachable(unit, x, y) && !world.EngageBarrierBetween(x, y, gateX, gateY)) return true;
            }
            return TryReservePoint(unit, gateX, gateY, out x, out y);
        }

        bool TryCornerPost(ZObject unit, ZObject fort, int cornerX, int cornerY, out int x, out int y)
        {
            int dx = cornerX < fort.CenterX ? -1 : 1;
            int dy = cornerY < fort.CenterY ? -1 : 1;
            x = cornerX + dx * 48;
            y = cornerY + dy * 48;
            if (Reachable(unit, x, y)) return true;
            x = cornerX + dx * 64;
            y = cornerY - dy * 24;
            if (Reachable(unit, x, y)) return true;
            x = cornerX - dx * 24;
            y = cornerY + dy * 64;
            return Reachable(unit, x, y);
        }

        bool TryReservePoint(ZObject unit, int gateX, int gateY, out int x, out int y)
        {
            double dx = gateX - home.CenterX, dy = gateY - home.CenterY;
            double length = Math.Max(1, Math.Sqrt(dx * dx + dy * dy));
            int side = (unit.CenterX - gateX) * -dy + (unit.CenterY - gateY) * dx < 0 ? -1 : 1;
            for (int i = 0; i < 2; i++)
            {
                int offset = (i == 0 ? side : -side) * 64;
                x = gateX + (int)((dx * 64 - dy * offset) / length);
                y = gateY + (int)((dy * 64 + dx * offset) / length);
                if (Reachable(unit, x, y)) return true;
            }
            x = y = 0;
            return false;
        }

        void PlanFortCannon(int gateX, int gateY)
        {
            for (int i = 0; i < home.StoredCannons.Count; i++)
            {
                string type = home.StoredCannons[i];
                if (type == fortCannonOrder)
                {
                    for (int index = home.Queue.Count - 1; index >= 0; index--)
                        if (home.Queue[index] == type) orders.Cancel(home, index);
                    if (home.CurUnit == type) orders.StopProductionKeepQueue(home);
                    fortCannonOrder = null;
                }
                if (world.DuelAllowsUnit(type) && FindFortCannonSpot(type, gateX, gateY, out int x, out int y, rankCoverage: true) &&
                    orders.PlaceCannon(home, x, y, i)) return;
            }

            if (fortCannonOrder != null && home.CurUnit != fortCannonOrder &&
                !home.Queue.Contains(fortCannonOrder) && !home.StoredCannons.Contains(fortCannonOrder))
                fortCannonOrder = null;
            bool opening = level == ZBotDifficulty.Zod && CanOpenWithFortCannon(gateX, gateY);
            bool hasLightCover = false, hasHeavyCover = false;
            foreach (var gun in allies)
            {
                if (gun.Owner != team || gun.Kind != ZKind.Cannon ||
                    !IsEntranceMount(home, gun.LocX, gun.LocY) &&
                    (ZAiGeometry.DistanceSquared(gun, gateX, gateY) > 176L * 176 ||
                     !CannonProvidesCoverage(gun, gateX, gateY))) continue;
                if (gun.Type is "gatling" or "gun") hasLightCover = true;
                else if (gun.Type is "howitzer" or "missile_cannon") hasHeavyCover = true;
            }
            bool missingEntranceMissile = hasLightCover && !hasHeavyCover;
            // Let the regular opening pick its first mobile unit before reserving the next build for a turret.
            if (missingEntranceMissile && home.BuiltCount == 0 &&
                (home.CurUnit == "grunt" || level == ZBotDifficulty.Zod && home.CurUnit == null) &&
                home.ProductionProgress <= .10 && home.Queue.Count == 0) return;
            const string missile = "missile_cannon";
            var buildable = world.ProductionUnits(home);
            bool improveEntrance = buildable.Contains(missile) &&
                ((missingEntranceMissile || world.ReplaceFortTurrets && CountEntranceMissiles(home) < 2) &&
                 TryEntranceCannonSpot(missile, out _, out _) ||
                 missingEntranceMissile && world.CannonsInZone(home) < ZObject.MAX_STORED_CANNONS &&
                 FindFortCannonSpot(missile, gateX, gateY, out _, out _));
            if (!opening && !improveEntrance && (exposureSince < 0 || world.Time - exposureSince < tuning.FortBuildDelay) || !improveEntrance && units.Count < 3 ||
                fortCannonOrder != null || home.StoredCannons.Count > 0 || world.UnitLimitReached(team) ||
                !improveEntrance && world.CannonsInZone(home) >= ZObject.MAX_STORED_CANNONS) return;
            bool perimeterGap = level == ZBotDifficulty.Zod && perimeterThreat != null &&
                ZAiGeometry.DistanceSquared(home, perimeterX, perimeterY) < 400L * 400 && !CannonCovers(perimeterX, perimeterY);
            if (level == ZBotDifficulty.Zod)
            {
                if (!improveEntrance && !perimeterGap && CannonCovers(gateX, gateY)) return;
            }
            else
                foreach (var ally in allies)
                    if (!improveEntrance && ally.Kind == ZKind.Cannon && ally.CanAttack() &&
                        ZAiGeometry.DistanceSquared(ally, gateX, gateY) <= (long)ally.AttackRadius * ally.AttackRadius) return;
            bool betterThanGatling = false;
            if (level == ZBotDifficulty.Zod)
                foreach (string type in buildable)
                    if (type != "gatling" && ZBuildLists.IsCannon(type) &&
                        world.S.Unit(type) is ZUnitSettings alternative && alternative.Damage > 0)
                    { betterThanGatling = true; break; }
            string best = null;
            bool restart = false;
            double bestValue = 0;
            foreach (string type in buildable)
            {
                if (!ZBuildLists.IsCannon(type)) continue;
                if (improveEntrance && type != "missile_cannon") continue;
                if (type == "gatling" && betterThanGatling) continue;
                if (type == home.CurUnit || home.Queue.Contains(type))
                {
                    if (improveEntrance) fortCannonOrder = type;
                    return;
                }
                var stats = world.S.Unit(type);
                if (stats == null || stats.Damage <= 0 ||
                    !FindFortCannonSpot(type, gateX, gateY, out int x, out int y, rankCoverage: true)) continue;
                double seconds = Math.Max(1, home.BuildTimeModified(stats.build_time));
                bool mustRestart = level == ZBotDifficulty.Zod && EmergencyAtHome &&
                    HomeCannonReadyAfter(seconds) > homeThreat.Deadline;
                if (mustRestart && (seconds + tuning.Strategy > homeThreat.Deadline || home.Queue.Count != 0)) continue;
                double value = stats.Damage * Math.Min(300, stats.attack_radius) /
                    (Math.Max(.2, stats.attack_speed) * (level == ZBotDifficulty.Zod ? seconds : Math.Sqrt(seconds)));
                if (level == ZBotDifficulty.Zod)
                {
                    var site = CannonPosition(x, y);
                    if (perimeterGap && CannonCanFire(stats, site, perimeterX, perimeterY)) value *= 1.65;
                    double nominal = cannonDirections.Length * (double)stats.attack_radius * stats.attack_radius;
                    double usable = Math.Min(1.3, CannonCoverage(stats, site) / nominal);
                    value *= .5 + .5 * usable;
                }
                if (value <= bestValue) continue;
                best = type;
                restart = mustRestart;
                bestValue = value;
            }
            if (best != null && (restart || opening || !home.Building
                ? orders.Production(home, best) : orders.QueueProduction(home, best)))
                fortCannonOrder = best;
        }

        bool CanOpenWithFortCannon(int gateX, int gateY)
        {
            if (world.Time > 12 || openingFortVehicle != null || home.BuiltCount != 0 ||
                home.Queue.Count != 0 || units.Count < 3 ||
                EmergencyAtHome || CannonCovers(gateX, gateY)) return false;
            if (world.S.Unit("grunt") is not ZUnitSettings grunt) return false;
            var runner = ProducedRouteUnit(team, grunt, gateX, gateY);
            foreach (var flag in objectives)
            {
                if (flag.Type != "flag" || world.AreAllied(team, flag.Owner) ||
                    ZAiGeometry.DistanceSquared(flag, gateX, gateY) > 540L * 540 ||
                    ZAiGeometry.DistanceSquared(flag, gateX, gateY) < 160L * 160) continue;
                if (!double.IsFinite(RouteTimeFrom(runner, gateX, gateY, flag.CenterX, flag.CenterY))) continue;
                return true;
            }
            return false;
        }

        double HomeCannonReadyAfter(double buildSeconds)
        {
            double time = home.ProductionTimeLeft + buildSeconds + tuning.Strategy;
            foreach (string queued in home.Queue)
                if (world.S.Unit(queued) is ZUnitSettings stats)
                    time += home.BuildTimeModified(stats.build_time);
            return time;
        }

        bool FindFortCannonSpot(string type, int gateX, int gateY, out int bestX, out int bestY, bool rankCoverage = false)
        {
            var stats = world.S.Unit(type);
            if (stats == null || stats.attack_radius <= 0 || world.ZoneOf(home) == null)
            {
                bestX = bestY = 0;
                return false;
            }
            if (TryEntranceCannonSpot(type, out bestX, out bestY) &&
                CannonCanFire(stats, CannonPosition(bestX, bestY), gateX, gateY)) return true;
            bestX = bestY = 0;
            rankCoverage &= level == ZBotDifficulty.Zod;
            double best = double.PositiveInfinity;
            long bestCoverage = -1;
            int reach = level == ZBotDifficulty.Zod ? CannonMaxRange(stats) : stats.attack_radius;
            int centerX = gateX / 16, centerY = gateY / 16;
            double approachX = gateX - home.CenterX, approachY = gateY - home.CenterY;
            double approachLength = Math.Sqrt(approachX * approachX + approachY * approachY);
            for (int y = centerY - 8; y <= centerY + 8; y++)
            for (int x = centerX - 8; x <= centerX + 8; x++)
            {
                int px = x * 16 + 16, py = y * 16 + 16;
                int dx = px - gateX, dy = py - gateY;
                int distanceSquared = dx * dx + dy * dy;
                bool onApproach = dx * approachX + dy * approachY >= 0 &&
                    Math.Abs(dx * approachY - dy * approachX) < 32 * approachLength;
                if (onApproach || distanceSquared < 48 * 48 || distanceSquared > (long)reach * reach) continue;
                double score = distanceSquared;
                bool coversPerimeter = false;
                var position = default(CannonFiringPosition);
                if (level == ZBotDifficulty.Zod)
                {
                    position = CannonPosition(x, y);
                    if (!CannonCanFire(stats, position, gateX, gateY)) continue;
                    if (position.OnFort) score *= .72;
                    if (perimeterThreat != null)
                    {
                        coversPerimeter = CannonCanFire(stats, position, perimeterX, perimeterY);
                        if (!coversPerimeter) score += (long)stats.attack_radius * stats.attack_radius;
                    }
                }
                if (!rankCoverage && score >= best || !world.CannonPlacable(home, x, y, allowReplacement: false)) continue;
                long coverage = rankCoverage ? CannonCoverage(stats, position) : 0;
                if (rankCoverage && coversPerimeter) coverage += 2L * stats.attack_radius * stats.attack_radius;
                if (coverage < bestCoverage || coverage == bestCoverage && score >= best) continue;
                bestCoverage = coverage;
                best = score;
                bestX = x;
                bestY = y;
            }
            return best < double.PositiveInfinity;
        }

        bool TryEntranceCannonSpot(string type, out int bestX, out int bestY)
        {
            bestX = bestY = 0;
            int strength = Array.IndexOf(ZBuildLists.Cannons, type);
            int weakest = strength;
            int y = home.LocY + (home.Type == "fort_front" ? 48 : 0);
            for (int offset = 16; offset <= 112; offset += 96)
            {
                int x = home.LocX + offset;
                int existing = -1;
                foreach (var cannon in allies)
                    if (cannon.IsTowerGun && Alive(cannon) && cannon.LocX == x && cannon.LocY == y)
                    {
                        existing = Array.IndexOf(ZBuildLists.Cannons, cannon.Type);
                        break;
                    }
                if (existing >= weakest || !world.CannonPlacable(home, x / 16, y / 16)) continue;
                weakest = existing;
                (bestX, bestY) = (x / 16, y / 16);
            }
            return weakest < strength;
        }

        static readonly (int X, int Y)[] cannonDirections = {
            (100, 0), (87, 50), (50, 87), (0, 100), (-50, 87), (-87, 50),
            (-100, 0), (-87, -50), (-50, -87), (0, -100), (50, -87), (87, -50)
        };

        readonly struct CannonFiringPosition
        {
            internal readonly int X, Y, Height, SightExemption;
            internal readonly bool OnFort;

            internal CannonFiringPosition(int x, int y, int height, int exemption, bool onFort)
            {
                X = x; Y = y; Height = height; SightExemption = exemption; OnFort = onFort;
            }
        }

        static int CannonMaxRange(ZUnitSettings stats) => ZWorld.HighGroundDeviation ?
            ZWorld.HighGroundRange(stats.attack_radius) : stats.attack_radius;

        CannonFiringPosition CannonPosition(int tileX, int tileY)
        {
            int x = tileX * 16 + 16, y = tileY * 16 + 16;
            bool onFort = home != null && x >= home.LocX && x < home.LocX + home.WidthPix &&
                y >= home.LocY && y < home.LocY + home.HeightPix && world.AreaIsFortTurret(tileX, tileY);
            int platform = world.PlatformSeatIdAt(tileX + 1, tileY + 1);
            int height = onFort ? ZWorld.HighLevelTop : world.PlatformDeckLevel(tileX + 1, tileY + 1);
            return new CannonFiringPosition(x, y, height, platform != 0 ? platform : onFort ? home.Id : 0, onFort);
        }

        bool CannonCanFire(ZUnitSettings stats, CannonFiringPosition site, int targetX, int targetY) =>
            HasCannonFiringLine(stats.attack_radius, ZWorld.LosDeviation && !ZObject.CannonUsesArcingFire(stats.name),
                site, targetX, targetY);

        bool HasCannonFiringLine(int attackRadius, bool needsLineOfSight, CannonFiringPosition site, int targetX, int targetY)
        {
            int tileX = targetX >> 4, tileY = targetY >> 4;
            if (!world.Path.TileOnMap(tileX, tileY)) return false;
            int range = ZWorld.HighGroundDeviation && site.Height > world.PlatformDeckLevel(tileX, tileY)
                ? ZWorld.HighGroundRange(attackRadius) : attackRadius;
            long dx = (long)site.X - targetX, dy = (long)site.Y - targetY;
            return dx * dx + dy * dy <= (long)range * range &&
                !world.EngageBarrierBetween(site.X, site.Y, targetX, targetY) &&
                (!needsLineOfSight ||
                    world.Sight.ClearUncached(site.X, site.Y, site.SightExemption, targetX, targetY,
                        world.PlatformSeatIdAt(tileX, tileY)));
        }

        long CannonCoverage(ZUnitSettings stats, CannonFiringPosition site)
        {
            int radius = site.Height > ZWorld.HighLevelGround ? CannonMaxRange(stats) : stats.attack_radius;
            int inner = radius * 55 / 100, outer = radius * 93 / 100;
            long area = 0;
            foreach (var direction in cannonDirections)
            {
                if (CoversAt(direction, inner)) area += (long)inner * inner;
                if (CoversAt(direction, outer)) area += (long)outer * outer;
            }
            return area;

            bool CoversAt((int X, int Y) direction, int distance)
            {
                int x = site.X + direction.X * distance / 100, y = site.Y + direction.Y * distance / 100;
                return (world.Path.TilePassable(x >> 4, y >> 4, true) || world.Path.TilePassable(x >> 4, y >> 4, false)) &&
                    CannonCanFire(stats, site, x, y);
            }
        }
    }
}

using System;
using System.Collections.Generic;

namespace OpenZ.Sim
{
    public sealed partial class ZWorld
    {
        internal bool UseAi2026GroupOpportunities { get; set; } = true;
    }

    internal sealed partial class ZAi2026
    {
        readonly List<ZObject> opportunityShooters = new();

        static double GroupScreenCost(ZObject unit) => unit.Type == "crane" ? 0 : MobileBuildValue(unit);

        int GroupOpportunityReference(ZObject first, ZObject second, ZObject target, ZObject hostile,
            int x, int y, int secondX, int secondY, int targetX, int targetY)
        {
            if (!CanUseCombatTables) return -1;
            bool inverted = false;
            int result = hostile != null || targetX == target.CenterX && targetY == target.CenterY
                ? GroupReference(first, target, second, hostile, x, y, out inverted) : ZAi2026CombatTables.Missing;
            if (result != ZAi2026CombatTables.Missing) return inverted ? result >> 4 : result & 15;
            if (hostile != null || world.SkirmishFriendlyFire || !MatchesFreshReference(first) ||
                !MatchesFreshReference(second) || !MatchesFreshReference(target)) return -1;

            var map = world.Map;
            int terrain = (int)map.ClassAt(targetX >> 4, targetY >> 4);
            if (terrain > (int)ZClass.Water || terrain == 1 ||
                (int)map.ClassAt(x >> 4, y >> 4) != terrain ||
                (int)map.ClassAt(secondX >> 4, secondY >> 4) != terrain) return -1;
            int a = DuelUnitIndex(first), b = DuelUnitIndex(second), enemy = DuelUnitIndex(target);
            if (Math.Max(enemy, Math.Max(a, b)) >= ZAi2026CombatTables.GroupRoster) return -1;
            int placement = FormationPlacement(x, y, secondX, secondY, targetX, targetY);
            if (placement < 0) return -1;
            result = ZAi2026CombatTables.Group(terrain, enemy,
                ZAi2026CombatTables.PairIndex(a, b, ZAi2026CombatTables.GroupRoster), true, placement);
            return result == ZAi2026CombatTables.Missing ? -1 : result >> 4;
        }

        bool GroupOpportunityCanFight(ZObject first, ZObject second, ZObject extra, ZObject target,
            int x, int y, int secondX, int secondY, int targetX, int targetY, double window, double minimumBalance,
            ZObject screen = null)
        {
            double enemyPower = Math.Max(ExpectedCombatFirepower(target, first), ExpectedCombatFirepower(target, second));
            ZObject reinforcement = null;
            int reinforcements = 0;
            foreach (var enemy in enemies)
            {
                if (enemy == target || !enemy.IsUnit || enemy.IsMinion || FightingElsewhere(enemy, first) ||
                    !CanInterveneInDuel(enemy, first, x, y, window, 0) &&
                    !CanInterveneInDuel(enemy, second, secondX, secondY, window, 0)) continue;
                reinforcements++;
                reinforcement = enemy;
                enemyPower += Math.Max(ExpectedCombatFirepower(enemy, first), ExpectedCombatFirepower(enemy, second));
            }

            int reference = reinforcements <= 1
                ? GroupOpportunityReference(first, second, target, reinforcement, x, y, secondX, secondY, targetX, targetY)
                : -1;
            double power = ExpectedCombatFirepower(first, target) + ExpectedCombatFirepower(second, target)
                + (extra == null ? 0 : ExpectedCombatFirepower(extra, target));
            if (reference >= CombatReferenceBand) return true;
            if (reference >= 0 && reference <= 2 && extra == null && screen == null) return false;
            if (power >= minimumBalance * Math.Max(1, enemyPower) &&
                (!IsTankThreat(target) || !first.IsRobot || !second.IsRobot || extra is { Kind: ZKind.Vehicle }))
                return true;

            // A short firing window can justify a trade against a valuable hull even when the exchange is unfavorable.
            if (target.Kind != ZKind.Vehicle || reinforcements > 1 || first.Type == "grunt" && second.Type == "grunt" &&
                (extra == null || extra.Type == "grunt")) return false;
            double exposedHealth = Math.Min(first.Health, second.Health);
            if (screen != null) exposedHealth = Math.Max(exposedHealth, screen.Health);
            double firingTime = Math.Min(window, Math.Max(0, exposedHealth / Math.Max(1, enemyPower)));
            double damage = power * firingTime;
            double damageValue = Math.Min(1, damage / Math.Max(1, target.MaxHealth)) * MobileBuildValue(target);
            double riskValue = screen == null ? Math.Min(MobileBuildValue(first), MobileBuildValue(second)) : MobileBuildValue(screen);
            return damage >= target.MaxHealth / 3.0 && damageValue >= riskValue;
        }

        bool TryFormationOpportunity(NearbyFormation formation, ZObject threatened, ZObject threat)
        {
            if (!world.UseAi2026GroupOpportunities || EmergencyAtHome || formationActors.Count < 2 ||
                world.Time < formation.NextOpportunityReview || !threat.IsMobile ||
                !IsClosingOn(threatened, threat)) return false;
            formation.NextOpportunityReview = world.Time + Math.Max(1, tuning.Tactics);

            double targetValue = EnemyCombatValue(threat);
            foreach (var candidate in formation.NearbyThreats)
            {
                if (candidate == threat || !candidate.IsMobile) continue;
                double value = EnemyCombatValue(candidate);
                if (value <= targetValue) continue;
                foreach (var member in formationActors)
                {
                    if (!candidate.CanAttackObject(member) || !IsClosingOn(member, candidate)) continue;
                    threat = candidate;
                    threatened = member;
                    targetValue = value;
                    break;
                }
            }

            // A pursuer can close into a firing lane that is too far from its current position.
            var bait = threatened.Waypoints.Count != 0 && threatened.Waypoints[0].mode == WpMode.Move
                ? threatened.Waypoints[0] : ZWaypoint.Move(threatened.CenterX, threatened.CenterY);
            bool retreating = ZAiGeometry.DistanceSquared(threat, bait.x, bait.y) >
                ZAiGeometry.DistanceSquared(threat, threatened.CenterX, threatened.CenterY);
            if (!retreating) bait = ZWaypoint.Move(threatened.CenterX, threatened.CenterY);
            double dx = bait.x - threat.CenterX, dy = bait.y - threat.CenterY;
            double gap = Math.Sqrt(dx * dx + dy * dy);
            if (gap - threat.RangeTo(threatened) < 24) return false;
            var route = ObjectiveRoute(threat, threatened.CenterX, threatened.CenterY, boarding: true);
            if (route == null) return false;
            double contactTime = RouteTimeWithin(threat, route, bait.x, bait.y, threat.RangeTo(threatened));
            if (!double.IsFinite(contactTime))
            {
                route = ObjectiveRoute(threat, bait.x, bait.y, boarding: true);
                if (route == null) return false;
                contactTime = RouteTimeWithin(threat, route, bait.x, bait.y, threat.RangeTo(threatened));
            }
            if (!double.IsFinite(contactTime) || contactTime > GroupAttackHorizon) return false;
            int segment = 0;
            var (x, y) = SampleObjectiveRoute(route, contactTime, ref segment);
            if (ZAiGeometry.DistanceSquared(threat, x, y) < 24L * 24) return false;

            opportunityShooters.Clear();
            foreach (var member in formationActors)
                if (!IsFortGuard(member) && !member.Stunned && !member.BehaviorDodging &&
                    (!WithdrawalInProgress(member) || TryGetActiveWithdrawal(member, out var from) && from == threat) &&
                    member.CanAttackObject(threat) &&
                    !synchronizedAttacks.Exists(attack => attack.Lanes.Exists(lane => lane.Unit == member)))
                    opportunityShooters.Add(member);
            if (opportunityShooters.Count < 2) return false;
            opportunityShooters.Sort((a, b) =>
            {
                int power = ExpectedCombatFirepower(b, threat).CompareTo(ExpectedCombatFirepower(a, threat));
                return power != 0 ? power : a.Id.CompareTo(b.Id);
            });

            var attack = new SynchronizedAttack
            {
                Target = threat, FormationOpportunity = true, Formation = formation, StartedAt = world.Time,
                TargetX = x, TargetY = y, TargetArrival = contactTime,
                Deadline = world.Time + contactTime + InterceptionWaitLimit, HostileRoute = route,
                GoalX = threat.PathTargetX, GoalY = threat.PathTargetY
            };
            int previews = level == ZBotDifficulty.Zod ? int.MaxValue : level >= ZBotDifficulty.Skilled ? 4 : 2;
            // Allocate the most constrained role first. A cheap unit often has only one
            // usable angle, while the other two can reach several separated posts.
            if (level == ZBotDifficulty.Zod && formationActors.Count >= 3)
            {
                attack.PursuitLanes = new();
                bool screened = TryScreenedPursuit(attack, ref previews);
                attack.PursuitLanes = null;
                if (screened) return StartFormationOpportunity(formation, attack);
            }
            attack.Lanes.Clear();
            for (int i = 0; i < opportunityShooters.Count && attack.Lanes.Count < 2; i++)
            {
                var lane = FindAttackLane(attack, opportunityShooters[i], ref previews);
                if (lane != null && (!WithdrawalInProgress(lane.Unit) || !lane.ExposedAtStart && lane.Entry >= contactTime - tuning.Tactics) &&
                    Math.Max(lane.Ready, lane.Unit.AiWeaponWait) <= contactTime + tuning.Tactics * 2 &&
                    attack.Lanes.TrueForAll(other => SeparatedFrom(lane, other))) attack.Lanes.Add(lane);
            }
            if (attack.Lanes.Count != 2) return false;
            var lead = attack.Lanes[0];
            var support = attack.Lanes[1];
            if (SquaredDistance(lead.Post.x, lead.Post.y, support.Post.x, support.Post.y) <
                Math.Pow(GroupBlastClearance(threat, lead.Unit, support.Unit), 2) ||
                Math.Max(lead.Ready, support.Ready) > attack.TargetArrival + tuning.Tactics * 2) return false;

            AttackLane screen = null;
            AttackLane originalScreenLane = null;
            ZObject cheapest = null;
            double cost = Math.Max(GroupScreenCost(lead.Unit), GroupScreenCost(support.Unit));
            foreach (var member in formationActors)
            {
                if (retreating && member == threatened || IsFortGuard(member) || member.Stunned ||
                    member.BehaviorDodging || WithdrawalInProgress(member) || !threat.CanAttackObject(member) ||
                    !member.CanAttackObject(threat) && member.Type != "crane") continue;
                double value = GroupScreenCost(member);
                if (value >= cost) continue;
                cheapest = member;
                cost = value;
            }
            if (cheapest != null)
            {
                var previous = attack.Lanes.Find(lane => lane.Unit == cheapest);
                if (previous != null) attack.Lanes.Remove(previous);
                var lane = FindFormationScreenLane(attack, cheapest, ref previews);
                if (lane != null && double.IsFinite(lane.Entry) && lane.Ready <= attack.TargetArrival + tuning.Tactics &&
                    attack.Lanes.TrueForAll(shooter => SeparatedFrom(lane, shooter)) && ScreenHasFollowUp(attack, lane))
                {
                    lane.Screen = true;
                    screen = lane;
                    originalScreenLane = previous;
                }
                else if (previous != null) attack.Lanes.Add(previous);
            }
            if (screen != null) attack.Lanes.Add(screen);
            // A reassigned screen has its own arrival, aim and lifetime in the shot-by-shot forecast.
            bool coordinated = ScheduleGroupEntry(attack) && (screen != null
                ? ForecastSynchronizedAttack(attack)
                : GroupOpportunityCanFight(lead.Unit, support.Unit, null, threat, lead.Post.x, lead.Post.y,
                    support.Post.x, support.Post.y, x, y, 3, 1.15));
            if (!coordinated)
            {
                if (screen == null) return false;
                attack.Lanes.Remove(screen);
                if (originalScreenLane != null) attack.Lanes.Add(originalScreenLane);
                if (!ScheduleGroupEntry(attack) || !GroupOpportunityCanFight(lead.Unit, support.Unit, null, threat,
                    lead.Post.x, lead.Post.y, support.Post.x, support.Post.y, x, y, 3, 1.15)) return false;
            }
            return StartFormationOpportunity(formation, attack);

            bool SeparatedFrom(AttackLane screenLane, AttackLane shooter)
            {
                int clearance = GroupBlastClearance(threat, screenLane.Unit, shooter.Unit);
                return SquaredDistance(screenLane.Post.x, screenLane.Post.y, shooter.Post.x, shooter.Post.y) >= clearance * clearance;
            }
        }

        bool TryScreenedPursuit(SynchronizedAttack attack, ref int previews)
        {
            if (formationActors.Count < 3) return false;
            ZObject screen = null;
            foreach (var member in formationActors)
            {
                if (WithdrawalInProgress(member) || IsFortGuard(member) || !attack.Target.CanAttackObject(member) ||
                    !member.CanAttackObject(attack.Target) && member.Type != "crane" ||
                    screen != null && GroupScreenCost(member) >= GroupScreenCost(screen)) continue;
                screen = member;
            }
            if (screen == null) return false;
            int reach = attack.Target.RangeTo(screen);
            double distance = Math.Sqrt(ZAiGeometry.DistanceSquared(screen, attack.TargetX, attack.TargetY));
            double advance = NaturalRushSpeed(screen) * ZConst.ROAD_SPEED * attack.TargetArrival;
            int step = Math.Max(1, screen.WidthPix / 2);
            // Search positions no more than a tile apart on the accessible part of each ring.
            // Start near maximum range so that the screen can also return fire.
            int preferred = Math.Min(reach, screen.CanAttackObject(attack.Target) ? screen.RangeTo(attack.Target) : reach);
            for (int pass = 0; pass < 2; pass++)
            for (int radius = pass == 0 ? preferred : reach; radius > (pass == 0 ? 0 : preferred); radius -= step)
            {
                if (Math.Abs(distance - radius) > advance) continue;
                int angles = Math.Max(8, (int)Math.Ceiling(2 * Math.PI * radius / 16));
                for (int i = 0; i < angles; i++)
                {
                    double angle = 2 * Math.PI * i / angles;
                    int x = attack.TargetX + (int)(Math.Cos(angle) * radius);
                    int y = attack.TargetY + (int)(Math.Sin(angle) * radius);
                    if (ZAiGeometry.DistanceSquared(screen, x, y) > advance * advance ||
                        world.EngageBarrierBetween(x, y, attack.TargetX, attack.TargetY)) continue;
                    var first = TraceAttackLane(attack, screen, x, y, ref previews);
                    if (first == null || !double.IsFinite(first.Entry) || first.Ready > attack.TargetArrival ||
                        OpportunityRouteDrawsOtherFire(attack, first)) continue;
                    first.Screen = true;
                    attack.Lanes.Clear();
                    attack.Lanes.Add(first);
                    foreach (var shooter in opportunityShooters)
                    {
                        if (shooter == screen || GroupScreenCost(shooter) <= GroupScreenCost(screen)) continue;
                        var lane = FindAttackLane(attack, shooter, ref previews);
                        if (lane == null) break;
                        attack.Lanes.Add(lane);
                    }
                    if (attack.Lanes.Count < 3 || !ScheduleGroupEntry(attack)) continue;
                    if (ForecastSynchronizedAttack(attack)) return true;
                }
            }
            return false;
        }

        bool StartFormationOpportunity(NearbyFormation formation, SynchronizedAttack attack)
        {
            if (!ContinueSynchronizedAttack(attack))
            {
                CancelSynchronizedAttack(attack);
                return false;
            }
            foreach (var lane in attack.Lanes)
            {
                withdrawals.Remove(lane.Unit.Id);
                activeWithdrawalMoves.Remove(lane.Unit);
            }
            attack.ReportId = world.AllocateAiDecisionGroupId();
            synchronizedAttacks.Add(attack);
            CommitFormationCombat(formation, attack.Target);
            if (attack.MobileScreen)
                foreach (var member in formation.Members)
                    if (EngagingGroupTarget(member, attack.Target) && !member.WithinAttackRadius(attack.Target) &&
                        !attack.Lanes.Exists(l => l.Unit == member) && CanPlanUnit(member))
                        orders.StopForFormation(member, attack.Target);
            return true;
        }

        bool ScreenHasFollowUp(SynchronizedAttack attack, AttackLane screen)
        {
            double enemyShot = Math.Max(screen.Entry + screen.Delay, attack.Target.AiWeaponWait);
            double followThrough = Math.Max(.75, tuning.Tactics * 2);
            bool supported = false;
            foreach (var lane in attack.Lanes)
            {
                if (lane == screen || lane.Screen || !lane.Unit.CanAttackObject(attack.Target) ||
                    GroupScreenCost(lane.Unit) <= GroupScreenCost(screen.Unit)) continue;
                double ready = Math.Max(attack.TargetArrival, Math.Max(lane.Ready + lane.Delay, lane.Unit.AiWeaponWait));
                if (double.IsFinite(lane.Entry) && lane.Entry + lane.Delay < screen.Entry + screen.Delay) return false;
                if (ready > enemyShot + followThrough)
                {
                    // Against longer range, allow a covered advance only while the enemy is occupied.
                    if (attack.Target.RangeTo(lane.Unit) <= lane.Unit.RangeTo(attack.Target) ||
                        ready + tuning.Tactics >= enemyShot + ScreenCoverTime(attack, screen)) return false;
                }
                supported = true;
            }
            return supported;
        }

        double ScreenCoverTime(SynchronizedAttack attack, AttackLane first)
        {
            double cover = 0;
            foreach (var lane in attack.Lanes)
            {
                if (lane != first && !lane.Screen) continue;
                double cycle = Math.Max(GroupForecastStep, attack.Target.AttackSpeed);
                double hit = ExpectedCombatFirepower(attack.Target, lane.Unit) * cycle;
                if (hit > 0) cover += Math.Ceiling(lane.Unit.Health / hit) * cycle;
            }
            return cover;
        }

        bool OpportunityRouteDrawsOtherFire(SynchronizedAttack attack, AttackLane lane)
        {
            foreach (var enemy in enemies)
            {
                if (enemy == attack.Target || !enemy.IsUnit || enemy.Stunned ||
                    !enemy.CanAttackObject(lane.Unit) || FightingElsewhere(enemy, lane.Unit) ||
                    enemy.AiWeaponWait > lane.Ready) continue;
                int range = enemy.RangeTo(lane.Unit);
                for (int i = 0; i < lane.Route.Count; i++)
                {
                    var end = lane.Route[i];
                    var start = lane.Route[Math.Max(0, i - 1)];
                    double dx = end.X - start.X, dy = end.Y - start.Y;
                    double onLeg = Math.Clamp(((enemy.CenterX - start.X) * dx + (enemy.CenterY - start.Y) * dy)
                        / Math.Max(1, dx * dx + dy * dy), 0, 1);
                    int x = start.X + (int)(dx * onLeg), y = start.Y + (int)(dy * onLeg);
                    if (ZAiGeometry.DistanceSquared(enemy, x, y) <= (long)range * range &&
                        !world.EngageBarrierBetween(enemy.CenterX, enemy.CenterY, x, y)) return true;
                }
            }
            return false;
        }

        AttackLane FindFormationScreenLane(SynchronizedAttack attack, ZObject unit, ref int previews)
        {
            double dx = unit.CenterX - attack.TargetX, dy = unit.CenterY - attack.TargetY;
            double distance = Math.Max(1, Math.Sqrt(dx * dx + dy * dy));
            int reach = attack.Target.RangeTo(unit);
            if (unit.CanAttackObject(attack.Target)) reach = Math.Min(reach, unit.RangeTo(attack.Target));
            // Give the screen a full tile of lead over an ally waiting near the edge of enemy range.
            double radius = Math.Min(distance, Math.Max(12, reach - 24));
            double facing = Math.Atan2(dy, dx);
            AttackLane best = null;
            double bestTime = double.PositiveInfinity;
            // A straight approach can end behind a wall or in another shooter's blast radius.
            for (int i = 0; i < 16; i++)
            {
                int turn = (i + 1) / 2 * (i % 2 == 0 ? 1 : -1);
                double angle = facing + turn * Math.PI / 8;
                int x = attack.TargetX + (int)(Math.Cos(angle) * radius);
                int y = attack.TargetY + (int)(Math.Sin(angle) * radius);
                if (world.EngageBarrierBetween(x, y, attack.TargetX, attack.TargetY)) continue;
                bool overlaps = false;
                foreach (var other in attack.Lanes)
                {
                    if (other.Unit == unit) continue;
                    int clearance = GroupBlastClearance(attack.Target, unit, other.Unit);
                    if (SquaredDistance(x, y, other.Post.x, other.Post.y) < (double)clearance * clearance)
                    {
                        overlaps = true;
                        break;
                    }
                }
                if (overlaps) continue;
                var lane = TraceAttackLane(attack, unit, x, y, ref previews);
                if (lane == null || !double.IsFinite(lane.Entry) || lane.Ready > attack.TargetArrival + tuning.Tactics ||
                    OpportunityRouteDrawsOtherFire(attack, lane) || attack.Lanes.Count != 0 && !ScreenHasFollowUp(attack, lane)) continue;
                double time = lane.Ready + Math.Abs(attack.TargetArrival - lane.Entry);
                if (time >= bestTime) continue;
                best = lane;
                bestTime = time;
            }
            return best;
        }
    }
}

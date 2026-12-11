using System;
using System.Collections.Generic;

namespace OpenZ.Sim
{
    internal sealed partial class ZAi2026
    {
        const double GroupAttackHorizon = 8;
        const double GroupForecastStep = .2;
        const int MaxGroupAttackLanes = 4;

        sealed class SynchronizedAttack
        {
            internal ZObject Target;
            internal readonly List<AttackLane> Lanes = new(MaxGroupAttackLanes);
            internal double StartedAt;
            internal int TargetX, TargetY;
        }

        sealed class AttackLane
        {
            internal ZObject Unit;
            internal readonly List<(double Time, int X, int Y)> Route = new(5);
            internal double Entry, Ready, Delay;
            internal bool ExposedAtStart, Started, Released, Independent;

            internal (double X, double Y) Position(double time)
            {
                time -= Delay;
                for (int i = 1; i < Route.Count; i++)
                {
                    var end = Route[i];
                    if (end.Time < time) continue;
                    var start = Route[i - 1];
                    double fraction = Math.Clamp((time - start.Time) / Math.Max(.001, end.Time - start.Time), 0, 1);
                    return (start.X + (end.X - start.X) * fraction, start.Y + (end.Y - start.Y) * fraction);
                }
                return (Route[Route.Count - 1].X, Route[Route.Count - 1].Y);
            }

            internal ZWaypoint Post => ZWaypoint.Move(Route[Route.Count - 1].X, Route[Route.Count - 1].Y);
        }

        readonly List<SynchronizedAttack> synchronizedAttacks = new(2);
        readonly List<(ZObject Unit, double Score)> attackCandidates = new(8);
        readonly List<(ZObject Unit, double Value)> attackTargets = new(12);
        double nextSynchronizedAttack;

        // Replacement cost and intact weapon capability remain relevant even on a damaged hull.
        double EnemyCombatValue(ZObject unit)
        {
            double cost = world.S.Unit(unit.Type)?.build_time ?? 1;
            return Math.Max(1, cost) * (1 + ZAiCombat.Firepower(unit) / 30) * (1 + unit.AttackRadius / 300d);
        }

        bool IndependentGroupFire(ZObject unit, ZObject target) =>
            hitAndRunAssignments.TryGetValue(unit.Id, out var hnr) && hnr.Target == target.Id && !hnr.Withdrawing &&
            unit.WithinAttackRadius(target) && SafeShot(unit, target);

        bool CanJoinSynchronizedAttack(ZObject unit, ZObject target)
        {
            if (synchronizedAttacks.Exists(attack => attack.Lanes.Exists(lane => lane.Unit == unit))) return false;
            if (hitAndRunAssignments.ContainsKey(unit.Id)) return IndependentGroupFire(unit, target);
            var engaged = unit.PathMode is WpMode.Attack or WpMode.Agro
                ? world.Get(unit.Waypoints[0].refId) : unit.AttackObject;
            bool retarget = engaged != null && engaged != target && enemies.Contains(engaged) &&
                PreferCoArrivingTarget(unit, target, engaged);
            return (unit.PathMode == WpMode.None || EngagingGroupTarget(unit, target) || retarget) &&
                AvailableGroupShooter(unit, target, retarget);
        }

        static bool EngagingGroupTarget(ZObject unit, ZObject target) =>
            unit.AttackObject == target || unit.Waypoints.Count != 0 &&
            unit.PathMode is WpMode.Attack or WpMode.Agro && unit.Waypoints[0].refId == target.Id;

        void ReviewSynchronizedAttacks()
        {
            for (int i = synchronizedAttacks.Count - 1; i >= 0; i--)
            {
                var attack = synchronizedAttacks[i];
                if (world.UseAi2026TacticalGroups && ContinueSynchronizedAttack(attack)) continue;
                CancelSynchronizedAttack(attack);
                synchronizedAttacks.RemoveAt(i);
            }
            if (!world.UseAi2026TacticalGroups || EmergencyAtHome || world.Time < nextSynchronizedAttack ||
                synchronizedAttacks.Count >= tuning.FrontCapacity || units.Count < 2) return;

            nextSynchronizedAttack = world.Time + Math.Max(1, tuning.Tactics);
            attackTargets.Clear();
            foreach (var target in enemies)
            {
                if (!target.IsUnit || target.IsMinion || !target.CanAttack() ||
                    synchronizedAttacks.Exists(attack => attack.Target == target)) continue;
                int nearby = 0;
                foreach (var unit in units)
                {
                    if (ZAiGeometry.Distance(unit, target) > unit.RangeTo(target) + 115 ||
                        !CanJoinSynchronizedAttack(unit, target)) continue;
                    if (++nearby == 2) break;
                }
                if (nearby == 2) attackTargets.Add((target, EnemyCombatValue(target)));
            }
            attackTargets.Sort((a, b) => b.Value != a.Value ? b.Value.CompareTo(a.Value) : a.Unit.Id.CompareTo(b.Unit.Id));
            // Bound expensive path previews on a planning cycle.
            int previews = level == ZBotDifficulty.Zod ? 8 : 4;
            int attempts = Math.Min(3, attackTargets.Count);
            for (int i = 0; i < attempts; i++)
                if (TrySynchronizedAttack(attackTargets[i].Unit, ref previews)) break;
        }

        bool TrySynchronizedAttack(ZObject target, ref int previews)
        {
            attackCandidates.Clear();
            bool engaged = false;
            foreach (var unit in units)
            {
                double gap = Math.Max(0, ZAiGeometry.Distance(unit, target) - unit.RangeTo(target));
                if (gap > 115 || !CanJoinSynchronizedAttack(unit, target)) continue;
                bool committed = EngagingGroupTarget(unit, target) || IndependentGroupFire(unit, target);
                engaged |= committed;
                double travel = gap / Math.Max(1, unit.AiTravelSpeed);
                double score = Math.Sqrt(EnemyCombatValue(unit)) / (1 + travel * .35) + (committed ? 2 : 0);
                attackCandidates.Add((unit, score));
            }
            if (attackCandidates.Count < 2 || level == ZBotDifficulty.Noob && !engaged) return false;
            attackCandidates.Sort((a, b) => b.Score != a.Score ? b.Score.CompareTo(a.Score) : a.Unit.Id.CompareTo(b.Unit.Id));
            int tx = target.CenterX, ty = target.CenterY;
            if (level >= ZBotDifficulty.Skilled && contacts.TryGetValue(target.Id, out var motion))
            {
                tx += (int)Math.Clamp(motion.Vx, -32, 32);
                ty += (int)Math.Clamp(motion.Vy, -32, 32);
            }

            var attack = new SynchronizedAttack { Target = target, StartedAt = world.Time, TargetX = tx, TargetY = ty };
            // Pick the armor's position first, so that screening units approach on a separate lane.
            int limit = level == ZBotDifficulty.Zod ? MaxGroupAttackLanes : 3;
            for (int i = 0; i < Math.Min(5, attackCandidates.Count) && attack.Lanes.Count < limit; i++)
            {
                var unit = attackCandidates[i].Unit;
                if (attack.Lanes.Count == 3 && (!unit.IsRobot || !attack.Lanes.Exists(lane => lane.Unit.IsRobot))) continue;
                var lane = FindAttackLane(attack, unit, ref previews);
                if (lane != null) attack.Lanes.Add(lane);
            }
            if (attack.Lanes.Count < 2 || !attack.Lanes.Exists(lane => lane.Post.x != lane.Unit.CenterX ||
                lane.Post.y != lane.Unit.CenterY || !EngagingGroupTarget(lane.Unit, target))) return false;
            if (attack.Lanes.Count == MaxGroupAttackLanes)
            {
                var extraScreen = attack.Lanes[MaxGroupAttackLanes - 1];
                if (!ScheduleGroupEntry(attack) || !ForecastSynchronizedAttack(attack))
                {
                    attack.Lanes.Remove(extraScreen);
                    if (!ScheduleGroupEntry(attack) || !ForecastSynchronizedAttack(attack)) return false;
                }
            }
            else if (!ScheduleGroupEntry(attack) || !ForecastSynchronizedAttack(attack)) return false;
            if (!ContinueSynchronizedAttack(attack))
            {
                CancelSynchronizedAttack(attack);
                return false;
            }
            synchronizedAttacks.Add(attack);
            world.DebugDecision?.Invoke(attack.Lanes[0].Unit, "AI 2026",
                $"Coordinate a spread attack against {target.Type} {target.Id} with staggered entry");
            return true;
        }

        AttackLane FindAttackLane(SynchronizedAttack attack, ZObject unit, ref int previews)
        {
            var target = attack.Target;
            int range = unit.RangeTo(target);
            int tx = attack.TargetX, ty = attack.TargetY;
            bool independent = IndependentGroupFire(unit, target);
            double best = double.PositiveInfinity;
            AttackLane result = null;
            double facing = Math.Atan2(unit.CenterY - ty, unit.CenterX - tx);
            int angles = independent ? 1 : level >= ZBotDifficulty.Skilled ? 8 : 6;
            for (int i = 0; i < angles; i++)
            {
                int turn = i % 2 == 0 ? i / 2 : -(i / 2);
                double angle = facing + turn * Math.PI / 8;
                double stayRange = Math.Max(12, range - 12);
                int x = i == 0 ? unit.CenterX : tx + (int)(Math.Cos(angle) * stayRange);
                int y = i == 0 ? unit.CenterY : ty + (int)(Math.Sin(angle) * stayRange);
                if (!unit.InPlannedReach(target, x, y, range) ||
                    SquaredDistance(x, y, tx, ty) > (double)range * range ||
                    world.EngageBarrierBetween(x, y, target.CenterX, target.CenterY) ||
                    unit.LosActive && !world.Sight.ClearFrom(x, y, world.Sight.ExemptOf(unit), target) ||
                    !SafeShot(unit, target)) continue;

                var lane = TraceAttackLane(attack, unit, x, y, ref previews);
                if (lane == null) continue;
                lane.Independent = independent;
                double score = lane.Ready;
                foreach (var other in attack.Lanes)
                {
                    int clearance = GroupBlastClearance(target, unit, other.Unit);
                    var end = other.Post;
                    double separation = Math.Sqrt(SquaredDistance(x, y, end.x, end.y));
                    if (separation < clearance) score += 12 + (clearance - separation) * .1;
                    else score -= Math.Min(1.5, (separation - clearance) / 55);
                    for (int sample = 1; sample <= 3; sample++)
                    {
                        double time = Math.Max(lane.Entry, other.Entry) + sample * .25;
                        var a = lane.Position(time);
                        var b = other.Position(time);
                        if (SquaredDistance(a.X, a.Y, b.X, b.Y) < (double)clearance * clearance) score += 1.5;
                    }
                }
                if (score >= best) continue;
                best = score;
                result = lane;
            }
            return result;
        }

        AttackLane TraceAttackLane(SynchronizedAttack attack, ZObject unit, int x, int y, ref int previews)
        {
            int sx = unit.CenterX, sy = unit.CenterY;
            if (x != sx || y != sy)
            {
                if (!Reachable(unit, x, y) || SquaredDistance(sx, sy, x, y) >
                    Math.Pow(GroupAttackHorizon * Math.Max(1, unit.AiTravelSpeed), 2)) return null;
            }
            var lane = new AttackLane { Unit = unit, Entry = double.PositiveInfinity };
            lane.Route.Add((0, sx, sy));
            using var knownRocks = world.Path.UseKnownRocks(world.FogRockTiles(team));
            using var grid = world.Path.Kind(world.GridKindOf(unit));
            if (!world.Path.DirectPathPossible(sx, sy, x, y, unit.IsRobot, false))
            {
                if (previews <= 0) return null;
                previews--;
                var points = world.Path.PreviewDetour(sx, sy, x, y, unit.IsRobot);
                if (points == null || points.Count <= 1) return null;
                foreach (var point in points) AppendPoint(point.X, point.Y);
            }
            AppendPoint(x, y);

            double travel = lane.Route[lane.Route.Count - 1].Time;
            if (travel > GroupAttackHorizon || ExposedCrateOnLeg(unit, x, y, travel + tuning.Tactics) != null)
                return null;
            int enemyRange = attack.Target.RangeTo(unit);
            lane.ExposedAtStart = attack.Target.WithinAttackRadius(unit);
            if (lane.ExposedAtStart) lane.Entry = 0;
            else for (double t = 0; t <= travel + GroupForecastStep; t += GroupForecastStep)
            {
                var p = lane.Position(t);
                if (SquaredDistance(attack.TargetX, attack.TargetY, p.X, p.Y) > (double)enemyRange * enemyRange) continue;
                lane.Entry = t;
                break;
            }
            lane.Ready = travel + (travel > 0 ? tuning.Tactics : 0);
            return lane;

            void AppendPoint(int px, int py)
            {
                var previous = lane.Route[lane.Route.Count - 1];
                if (previous.X == px && previous.Y == py) return;
                double speed = Math.Max(1, Math.Min(unit.AiTravelSpeed, unit.MoveSpeed *
                    world.Map.TileWalkSpeed((previous.X + px) / 2, (previous.Y + py) / 2)));
                double time = previous.Time + Math.Sqrt(SquaredDistance(previous.X, previous.Y, px, py)) / speed;
                lane.Route.Add((time, px, py));
            }
        }

        static double SquaredDistance(double x, double y, double tx, double ty) =>
            (x - tx) * (x - tx) + (y - ty) * (y - ty);

        int GroupBlastClearance(ZObject target, ZObject a, ZObject b) =>
            Math.Max(24, target.DamageRadius + world.HowitzerScatterRadius(target.Type) +
                Math.Max(a.WidthPix, b.WidthPix) / 2 + 8);

        bool ScheduleGroupEntry(SynchronizedAttack attack)
        {
            var target = attack.Target;
            attack.Lanes.Sort((a, b) =>
            {
                if (a.Unit.IsRobot != b.Unit.IsRobot) return a.Unit.IsRobot ? -1 : 1;
                double aCost = world.S.Unit(a.Unit.Type)?.build_time ?? 0;
                double bCost = world.S.Unit(b.Unit.Type)?.build_time ?? 0;
                return aCost != bCost ? aCost.CompareTo(bCost) : a.Unit.Id.CompareTo(b.Unit.Id);
            });
            double entry = 0;
            int index = 0;
            foreach (var lane in attack.Lanes)
            {
                if (!EntersGroupDanger(lane, target)) continue;
                entry = Math.Max(entry, lane.Entry - index * tuning.Tactics);
                index++;
            }
            index = 0;
            foreach (var lane in attack.Lanes)
            {
                if (!EntersGroupDanger(lane, target)) continue;
                double desired = entry + index++ * tuning.Tactics;
                if (lane.ExposedAtStart || lane.Independent)
                {
                    if (desired > Math.Max(1, tuning.Tactics * 2)) return false;
                    continue;
                }
                lane.Delay = Math.Max(0, desired - lane.Entry);
                if (lane.Delay + lane.Ready > GroupAttackHorizon + tuning.Tactics) return false;
            }
            return true;
        }

        static bool EntersGroupDanger(AttackLane lane, ZObject target) =>
            double.IsFinite(lane.Entry) && lane.Unit.RangeTo(target) <= target.RangeTo(lane.Unit);

        bool ForecastSynchronizedAttack(SynchronizedAttack attack)
        {
            const int steps = 75;
            const int stride = MaxGroupAttackLanes + 1;
            Span<double> impacts = stackalloc double[steps * stride];
            Span<double> health = stackalloc double[MaxGroupAttackLanes];
            Span<double> reload = stackalloc double[MaxGroupAttackLanes];
            impacts.Clear();
            var target = attack.Target;
            int count = attack.Lanes.Count;
            double targetHealth = target.Health;
            double hostileReady = target.AiWeaponWait;
            int focus = -1;
            for (int i = 0; i < count; i++)
            {
                var lane = attack.Lanes[i];
                health[i] = lane.Unit.Health;
                reload[i] = Math.Max(lane.Ready + lane.Delay, lane.Unit.AiWeaponWait);
                if (target.AttackObject == lane.Unit) focus = i;
                var post = lane.Post;
                foreach (var guard in enemies)
                    if (guard != target && guard.IsUnit && !guard.Stunned && guard.AiWeaponWait < reload[i] + 1 &&
                        CanInterveneInDuel(guard, lane.Unit, post.x, post.y, Math.Min(3, reload[i] + 1), 0))
                        health[i] -= ExpectedCombatFirepower(guard, lane.Unit) * Math.Max(.2, guard.AttackSpeed);
            }

            for (int step = 0; step < steps; step++)
            {
                double time = step * GroupForecastStep;
                targetHealth -= impacts[step * stride + MaxGroupAttackLanes];
                for (int i = 0; i < count; i++) health[i] -= impacts[step * stride + i];
                if (targetHealth <= 0)
                {
                    for (int i = 0; i < count; i++)
                        if (health[i] > 0 && !attack.Lanes[i].Unit.IsRobot) return true;
                    return false;
                }

                if (time >= hostileReady)
                {
                    if (focus < 0 || health[focus] <= 0 || !CanHit(focus, time, out _))
                    {
                        for (focus = 0; focus < count && (health[focus] <= 0 || !CanHit(focus, time, out _)); focus++) { }
                        if (focus == count) focus = -1;
                    }
                    if (focus >= 0 && CanHit(focus, time, out var aim))
                    {
                        var victim = attack.Lanes[focus].Unit;
                        int impact = HitStep(step, target, aim);
                        if (impact < steps)
                        {
                            impacts[impact * stride + focus] += ExpectedCombatFirepower(target, victim) *
                                Math.Max(.2, target.AttackSpeed);
                            for (int j = 0; j < count && target.DamageRadius > 0; j++)
                            {
                                if (j == focus || health[j] <= 0) continue;
                                var pos = attack.Lanes[j].Position(impact * GroupForecastStep);
                                int splash = GroupBlastClearance(target, victim, attack.Lanes[j].Unit);
                                if (SquaredDistance(aim.X, aim.Y, pos.X, pos.Y) < (double)splash * splash)
                                    impacts[impact * stride + j] += target.Damage;
                            }
                        }
                        hostileReady = time + Math.Max(GroupForecastStep, target.AttackSpeed);
                    }
                }

                for (int i = 0; i < count; i++)
                {
                    var lane = attack.Lanes[i];
                    if (health[i] <= 0 || lane.Unit.IsRobot || time < reload[i]) continue;
                    var pos = lane.Position(time);
                    int impact = HitStep(step, lane.Unit, pos);
                    if (impact < steps)
                        impacts[impact * stride + MaxGroupAttackLanes] += ExpectedCombatFirepower(lane.Unit, target) *
                            Math.Max(.2, lane.Unit.AttackSpeed) * 1.10;
                    reload[i] = lane.Independent ? double.PositiveInfinity : time + Math.Max(GroupForecastStep, lane.Unit.AttackSpeed);
                }
            }
            return false;

            bool CanHit(int i, double time, out (double X, double Y) point)
            {
                var lane = attack.Lanes[i];
                point = lane.Position(time);
                int reach = target.RangeTo(lane.Unit);
                return target.CanAttackObject(lane.Unit) &&
                    SquaredDistance(point.X, point.Y, attack.TargetX, attack.TargetY) <= (double)reach * reach &&
                    (!target.LosActive || world.Sight.Clear(target.CenterX, target.CenterY, world.Sight.ExemptOf(target),
                        (int)point.X, (int)point.Y, 0));
            }

            int HitStep(int step, ZObject shooter, (double X, double Y) point)
            {
                double distance = Math.Sqrt(SquaredDistance(attack.TargetX, attack.TargetY, point.X, point.Y));
                return step + Math.Max(1, shooter.DamageIsMissile ?
                    (int)Math.Ceiling(distance / Math.Max(1, shooter.MissileSpeed) / GroupForecastStep) : 1);
            }
        }

        bool ContinueSynchronizedAttack(SynchronizedAttack attack)
        {
            var target = attack.Target;
            if (EmergencyAtHome || !Alive(target) || !enemies.Contains(target) ||
                world.Time > attack.StartedAt + GroupAttackHorizon + 2 ||
                SquaredDistance(target.CenterX, target.CenterY, attack.TargetX, attack.TargetY) > 58 * 58) return false;
            bool pending = false;
            foreach (var lane in attack.Lanes)
            {
                var unit = lane.Unit;
                if (lane.Independent || lane.Released) continue;
                if (!Alive(unit) && unit.IsRobot && lane.Started)
                {
                    lane.Released = true;
                    continue;
                }
                if (!Alive(unit) || unit.Owner != team) return false;
                if (lane.Started && unit.BehaviorDodging)
                {
                    // A projectile aimed at a screen does not invalidate the other firing lanes.
                    orders.Reserve(unit.Id);
                    pending = true;
                    continue;
                }
                if (IndependentGroupFire(unit, target))
                {
                    lane.Independent = true;
                    continue;
                }
                if (hitAndRunAssignments.ContainsKey(unit.Id)) return false;
                if (!CanPlanUnit(unit) || WithdrawalInProgress(unit) || HasMissionOtherThanCombat(unit)) return false;
                var post = lane.Post;
                bool arrived = ZAiGeometry.DistanceSquared(unit, post.x, post.y) <= 16 * 16;
                if (world.Time + ZConst.TICK * .5 < attack.StartedAt + lane.Delay && !target.WithinAttackRadius(unit))
                {
                    if (unit.Waypoints.Count != 0 && !orders.Stop(unit, target)) return false;
                    orders.Reserve(unit.Id);
                    pending = true;
                    continue;
                }
                if (arrived && unit.WithinAttackRadius(target) && SafeShot(unit, target))
                {
                    if (!TryHitAndRunFromGroupLane(unit, target) && !ApplyGroupAttack(unit, target)) return false;
                    // The tactical planner can take over on its next review, including a reload retreat.
                    lane.Released = true;
                    continue;
                }
                if (!lane.Started)
                {
                    if (arrived || !orders.Send(unit, post, urgent: true, reason: "Take a separated firing lane")) return false;
                    lane.Started = true;
                }
                else if (!MaintainsDefense(unit, post))
                {
                    if (!unit.IsRobot) return false;
                    lane.Released = true;
                }
                else orders.Reserve(unit.Id);
                pending = true;
            }
            return pending || world.Time == attack.StartedAt;
        }

        void CancelSynchronizedAttack(SynchronizedAttack attack)
        {
            foreach (var lane in attack.Lanes)
            {
                var unit = lane.Unit;
                if (!lane.Started || lane.Released || !Alive(unit) || !unit.CanOverwriteWP() ||
                    unit.Owner != team || unit.BehaviorDodging || !MaintainsDefense(unit, lane.Post)) continue;
                orders.Stop(unit, attack.Target);
            }
        }
    }
}

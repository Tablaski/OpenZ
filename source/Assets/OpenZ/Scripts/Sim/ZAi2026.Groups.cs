using System;
using System.Collections.Generic;

namespace OpenZ.Sim
{
    internal sealed partial class ZAi2026
    {
        sealed class TacticalGroup
        {
            internal ZObject Target;
            internal readonly List<ZObject> Members = new(4);
            internal ZObject Joining;
            internal ZWaypoint Rendezvous;
            internal double JoinBy;
            internal double ReviewAt;
            internal ZObject Withdrawing;
            internal ZObject LastJoined;
            internal double JoinedAt;
            internal ZObject ObservedBeneficiary;
            internal double ObservedReliefUntil;
        }

        readonly List<TacticalGroup> tacticalGroups = new(2);
        readonly HashSet<int> groupMembers = new();
        readonly List<(ZObject Unit, double Shot)> groupShots = new(4);
        readonly Dictionary<ZObject, (ZObject Anchor, ZObject Threat, ZWaypoint Post, double Until)> coveredRegroups = new();
        readonly Dictionary<ZObject, (ZObject Anchor, ZObject Objective, ZWaypoint Post, double Until)> advanceRallies = new();
        readonly HashSet<int> reservedAdvanceRallies = new();
        readonly List<ZObject> completedRallies = new();
        double nextGroupSearch;

        void MaintainAdvanceRallies()
        {
            reservedAdvanceRallies.Clear();
            if (EmergencyAtHome) { advanceRallies.Clear(); return; }
            completedRallies.Clear();
            foreach (var (unit, rally) in advanceRallies)
            {
                if (!Alive(unit) || unit.Owner != team || world.Time >= rally.Until || !Alive(rally.Anchor) ||
                    !Alive(rally.Objective) || world.AreAllied(team, rally.Objective.Owner))
                {
                    completedRallies.Add(unit);
                    continue;
                }
                if (orders.IsReserved(unit.Id) || unit.BehaviorDodging || unit.Stunned) continue;
                double gap = Math.Sqrt(ZAiGeometry.DistanceSquared(unit, rally.Post.x, rally.Post.y));
                if (gap <= 24)
                {
                    JoinCoveringGroup(unit, rally.Anchor, rally.Objective);
                    completedRallies.Add(unit);
                    continue;
                }
                double eta = gap / Math.Max(1, unit.AiTravelSpeed);
                if (!MaintainsDefense(unit, rally.Post) || WithdrawalInProgress(unit) ||
                    !AnchorContinues(rally.Anchor, rally.Objective, rally.Post) ||
                    ThreatAlongMove(unit, rally.Post.x, rally.Post.y, considerLethalRisk: true) != null ||
                    !CanStageWithCover(unit, rally.Post.x, rally.Post.y, eta) || TakeFlagOnRallyRoute(unit, rally.Post, eta))
                    completedRallies.Add(unit);
                else
                {
                    orders.Reserve(unit.Id);
                    reservedAdvanceRallies.Add(unit.Id);
                }
            }
            foreach (var unit in completedRallies) advanceRallies.Remove(unit);
        }

        static bool AnchorContinues(ZObject anchor, ZObject objective, ZWaypoint post)
        {
            if (anchor.BehaviorDodging || anchor.AttackObject == objective ||
                ZAiGeometry.DistanceSquared(anchor, post.x, post.y) <= 85L * 85) return true;
            foreach (var order in anchor.Waypoints)
                if (order.refId == objective.Id) return true;
            return false;
        }

        bool AwaitingAdvanceSupport(ZObject anchor)
        {
            foreach (var rally in advanceRallies.Values)
                if (rally.Anchor == anchor) return true;
            return false;
        }

        void MaintainCoveredRegroups()
        {
            if (EmergencyAtHome) { coveredRegroups.Clear(); return; }
            completedRallies.Clear();
            foreach (var (unit, rally) in coveredRegroups)
            {
                if (!Alive(unit) || unit.Owner != team || world.Time >= rally.Until || !Alive(rally.Anchor))
                {
                    completedRallies.Add(unit);
                    continue;
                }
                if (orders.IsReserved(unit.Id) || unit.BehaviorDodging || unit.Stunned) continue;
                if (!MaintainsDefense(unit, rally.Post) || !Alive(rally.Threat) || !enemies.Contains(rally.Threat))
                {
                    completedRallies.Add(unit);
                    continue;
                }
                double gap = Math.Sqrt(ZAiGeometry.DistanceSquared(unit, rally.Post.x, rally.Post.y));
                if (gap <= 20)
                {
                    JoinCoveringGroup(unit, rally.Anchor, rally.Threat);
                    if (rally.Anchor.Owner == team && world.AreAllied(unit.Owner, rally.Anchor.Owner) &&
                        !orders.IsReserved(rally.Anchor.Id) && AvailableGroupShooter(rally.Anchor, rally.Threat) &&
                        AvailableGroupShooter(unit, rally.Threat) &&
                        GroupCanFight(unit, GroupShot(unit, rally.Threat), rally.Anchor, GroupShot(rally.Anchor, rally.Threat),
                            rally.Threat) && ApplyGroupAttack(rally.Anchor, rally.Threat))
                        ApplyGroupAttack(unit, rally.Threat);
                    completedRallies.Add(unit);
                    continue;
                }
                double eta = gap / Math.Max(1, unit.AiTravelSpeed);
                if (!HasRetreatExit(unit, rally.Threat, rally.Post.x, rally.Post.y) ||
                    ZAiGeometry.DistanceSquared(rally.Anchor, rally.Post.x, rally.Post.y) > 160L * 160 ||
                    ThreatAlongMove(unit, rally.Post.x, rally.Post.y, considerLethalRisk: true) != null ||
                    RouteDamage(unit, rally.Post.x, rally.Post.y, eta + .35) >= unit.Health * .65)
                    completedRallies.Add(unit);
                else orders.Reserve(unit.Id);
            }
            foreach (var unit in completedRallies) coveredRegroups.Remove(unit);
        }

        void JoinCoveringGroup(ZObject unit, ZObject anchor, ZObject objective)
        {
            foreach (var group in tacticalGroups)
                if (Alive(group.Target) && group.Members.Contains(anchor) && (group.Target == objective || objective.Type == "flag" &&
                    ZAiGeometry.DistanceSquared(group.Target, objective.CenterX, objective.CenterY) <= 165L * 165))
                {
                    AttachCoveredUnit(group, unit);
                    break;
                }
        }

        void AttachCoveredUnit(TacticalGroup group, ZObject unit)
        {
            if (group.Members.Count >= 3 || group.Joining != null || group.Members.Contains(unit)) return;
            foreach (var other in tacticalGroups)
            {
                if (other == group) continue;
                other.Members.Remove(unit);
                if (other.Joining == unit) other.Joining = null;
                if (other.Withdrawing == unit) other.Withdrawing = null;
            }
            group.Members.Add(unit);
            group.LastJoined = unit;
            group.JoinedAt = world.Time;
            withdrawals.Remove(unit.Id);
            world.DebugDecision?.Invoke(unit, "AI 2026", "Join the tactical group after reaching its support position");
        }

        void ReviewTacticalGroups()
        {
            groupMembers.Clear();
            if (!AfterOpening && EmergencyAtHome || level == ZBotDifficulty.Noob)
            {
                foreach (var group in tacticalGroups) ReleaseGroupRally(group);
                tacticalGroups.Clear();
                return;
            }

            // Revalidate membership before assessing alternatives on either front.
            foreach (var group in tacticalGroups)
            {
                foreach (var member in group.Members)
                    groupMembers.Add(member.Id);
                if (group.Joining != null) groupMembers.Add(group.Joining.Id);
                if (group.Withdrawing != null) groupMembers.Add(group.Withdrawing.Id);
            }
            TryMergeTacticalGroups();

            for (int i = tacticalGroups.Count - 1; i >= 0; i--)
            {
                var group = tacticalGroups[i];
                bool targetKnown = Alive(group.Target) && enemies.Contains(group.Target);
                if (targetKnown) ContinueGroupRally(group);
                if (targetKnown && CounterattackInProgress(group.Target)) continue;
                if (targetKnown && (CoverGroupDisengagement(group) || ReviewGroupAttack(group) ||
                    group.Joining != null || GroupHasTemporaryMovement(group))) continue;
                ReleaseGroupRally(group);
                if (!TryMoveGroupToRelieve(group))
                {
                    foreach (var member in group.Members) groupMembers.Remove(member.Id);
                    if (group.Withdrawing != null) groupMembers.Remove(group.Withdrawing.Id);
                    tacticalGroups.RemoveAt(i);
                }
            }

            if (tacticalGroups.Count >= tuning.FrontCapacity || world.Time < nextGroupSearch) return;
            nextGroupSearch = world.Time + Math.Max(.75, tuning.Tactics);
            var candidate = FindTacticalGroup();
            if (candidate == null || candidate.Joining == null && !ReviewGroupAttack(candidate)) return;
            tacticalGroups.Add(candidate);
            foreach (var member in candidate.Members) groupMembers.Add(member.Id);
            world.DebugDecision?.Invoke(candidate.Members[0], "AI 2026", "Form a tactical group for a shared engagement");
        }

        void TryMergeTacticalGroups()
        {
            if (level != ZBotDifficulty.Zod || tacticalGroups.Count != 2) return;
            var first = tacticalGroups[0];
            var second = tacticalGroups[1];
            if (CounterattackInProgress(first.Target) || CounterattackInProgress(second.Target)) return;
            if (first.Joining != null || second.Joining != null || first.Withdrawing != null || second.Withdrawing != null ||
                first.Members.Count == 0 || second.Members.Count == 0) return;
            bool firstValid = Alive(first.Target) && enemies.Contains(first.Target);
            bool secondValid = Alive(second.Target) && enemies.Contains(second.Target);
            if (!firstValid && secondValid) (first, second) = (second, first);
            if (!Alive(first.Target) || !enemies.Contains(first.Target) ||
                second.Target != first.Target && Alive(second.Target) && enemies.Contains(second.Target) ||
                first.Members.Count >= 3 || ZAiGeometry.Distance(first.Members[0], second.Members[0]) > 200) return;
            var lead = first.Members[0];
            double leadShot = GroupShot(lead, first.Target);
            if (!double.IsFinite(leadShot)) return;
            var helper = first.Members.Count == 2 ? first.Members[1] : null;
            double helperShot = helper == null ? 0 : GroupShot(helper, first.Target);
            if (helper != null && double.IsFinite(helperShot) && GroupCanFight(lead, leadShot, helper, helperShot, first.Target)) return;
            foreach (var member in second.Members)
            {
                if (!AvailableGroupShooter(member, first.Target)) continue;
                double shot = GroupShot(member, first.Target);
                if (!double.IsFinite(shot) || !GroupCanFight(lead, leadShot, member, shot, first.Target,
                    double.IsFinite(helperShot) ? helper : null, double.IsFinite(helperShot) ? helperShot : 0)) continue;
                first.Members.Add(member);
                foreach (var released in second.Members)
                    if (released != member) groupMembers.Remove(released.Id);
                tacticalGroups.Remove(second);
                world.DebugDecision?.Invoke(member, "AI 2026", "Merge local groups to make a viable engagement");
                return;
            }
        }

        bool GroupHasTemporaryMovement(TacticalGroup group)
        {
            foreach (var unit in group.Members)
                if (Alive(unit) && unit.Owner == team && (unit.BehaviorDodging ||
                    crateDetours.TryGetValue(unit.Id, out var detour) && world.Time < detour.Until &&
                    unit.Waypoints.Count > 1 && MaintainsDefense(unit, detour.Post))) return true;
            return false;
        }

        bool CoverGroupDisengagement(TacticalGroup group)
        {
            var target = group.Target;
            var damaged = group.Withdrawing;
            if (damaged != null && (!Alive(damaged) || !WithdrawalInProgress(damaged)))
            {
                groupMembers.Remove(damaged.Id);
                group.Withdrawing = damaged = null;
            }
            if (damaged == null)
            {
                foreach (var member in group.Members)
                {
                    if (Alive(member) && member.Owner == team && member.Health <= member.MaxHealth * .4 &&
                        target.WithinAttackRadius(member) && (WithdrawalInProgress(member) || ShouldWithdraw(member, target)))
                    {
                        damaged = member;
                        break;
                    }
                }
            }
            if (damaged == null) return false;
            foreach (var cover in group.Members)
            {
                if (cover == damaged || !AvailableGroupShooter(cover, target) ||
                    !cover.WithinAttackRadius(target) || GroupShot(cover, target) >= Math.Min(3, TimeBeforeNeutralized(damaged, target))) continue;
                if (!WithdrawalInProgress(damaged) &&
                    (orders.IsReserved(damaged.Id) || !TryRetreat(damaged, target, allowCover: true, requireEscape: true))) return false;
                if (!ApplyGroupAttack(cover, target)) return false;
                group.Withdrawing = damaged;
                group.Members.Remove(damaged);
                orders.Reserve(damaged.Id);
                return true;
            }
            return false;
        }

        TacticalGroup FindTacticalGroup()
        {
            foreach (var lead in units)
            {
                if (groupMembers.Contains(lead.Id)) continue;
                var observedThreat = level >= ZBotDifficulty.Skilled ? ObservedUnitThreat(lead, out _) : null;
                var target = lead.AttackObject;
                if (target == null && lead.PathMode == WpMode.Attack)
                    target = world.Get(lead.Waypoints[0].refId);
                if (target == null && level >= ZBotDifficulty.Skilled)
                    target = ThreatNeedingSupport(lead) ?? NearTankContact(lead, out _) ??
                        (level == ZBotDifficulty.Zod ? ThreatOnAdvance(lead, out _) : null) ??
                        observedThreat;
                if (target != null && target == observedThreat &&
                    ZAiGeometry.Distance(lead, target) > target.RangeTo(lead) + 72 &&
                    AvailableGroupShooter(lead, target) &&
                    CalibrateForecast(lead, target, Engagement(lead, target, assessDuel: false)) < tuning.HoldRatio)
                {
                    var relief = new TacticalGroup { Target = target, ObservedBeneficiary = lead, ReviewAt = world.Time };
                    relief.Members.Add(lead);
                    if (TryRallyNearObservedAlly(relief, lead)) return relief;
                }
                if (target == null || !target.IsMobile || !enemies.Contains(target) || CounterattackInProgress(target) ||
                    !AvailableGroupShooter(lead, target) || !target.CanAttackObject(lead) ||
                    ZAiGeometry.Distance(lead, target) > target.RangeTo(lead) + 72) continue;
                // Leave clearly favorable individual fights to the individual controller.
                if (Engagement(lead, target, assessDuel: false) >= 1.25) continue;
                double leadShot = GroupShot(lead, target);
                if (!double.IsFinite(leadShot)) continue;
                ZObject support = FindGroupSupport(lead, target, leadShot);
                var group = new TacticalGroup { Target = target, ReviewAt = world.Time };
                group.Members.Add(lead);
                if (support != null && GroupCanFight(lead, leadShot, support, GroupShot(support, target), target))
                {
                    group.Members.Add(support);
                    return group;
                }
                if (!target.WithinAttackRadius(lead) && TryStartGroupRally(group, lead)) return group;
            }
            return null;
        }

        bool TryRallyNearObservedAlly(TacticalGroup group, ZObject ally)
        {
            var threat = group.Target;
            double deadline = ObservedApproachArrival(threat, ally, out _);
            double dx = ally.CenterX - threat.CenterX, dy = ally.CenterY - threat.CenterY;
            double span = Math.Max(1, Math.Sqrt(dx * dx + dy * dy));
            ZObject helper = null;
            ZWaypoint bestPost = default;
            double best = Math.Min(12, deadline - 2);
            foreach (var unit in units)
            {
                if (unit == ally || groupMembers.Contains(unit.Id) || !AvailableGroupShooter(unit, threat) ||
                    unit.PathMode == WpMode.Move && unit.Waypoints[0].refId >= 0 ||
                    ZAiGeometry.DistanceSquared(unit, ally.CenterX, ally.CenterY) > 320L * 320 ||
                    ExpectedCombatFirepower(unit, threat) + ExpectedCombatFirepower(ally, threat) <
                        ExpectedCombatFirepower(threat, ally) * .85) continue;
                for (int side = -1; side <= 1; side += 2)
                {
                    int x = ally.CenterX + (int)((dx * 12 - side * dy * 56) / span);
                    int y = ally.CenterY + (int)((dy * 12 + side * dx * 56) / span);
                    double eta = SalvageTravel(unit, x, y, before: best);
                    if (!double.IsFinite(eta) || ThreatAlongMove(unit, x, y, considerLethalRisk: true) != null ||
                        ExposedCrateOnLeg(unit, x, y, eta + 3) != null ||
                        world.EngageBarrierBetween(x, y, ally.CenterX, ally.CenterY)) continue;
                    best = eta;
                    helper = unit;
                    bestPost = ZWaypoint.Move(x, y);
                }
            }
            if (helper == null || !IssueMove(helper, bestPost.x, bestPost.y, "Reinforce an exposed ally before a confirmed approach")) return false;
            group.Joining = helper;
            group.Rendezvous = bestPost;
            group.JoinBy = world.Time + best + 3;
            group.ObservedReliefUntil = world.Time + ApproachEvidenceGrace;
            groupMembers.Add(helper.Id);
            return true;
        }

        bool TryStartGroupRally(TacticalGroup group, ZObject anchor)
        {
            var target = group.Target;
            ZObject recruit = null;
            ZWaypoint rendezvous = default;
            double best = level == ZBotDifficulty.Alright ? 5 : 10;
            foreach (var unit in units)
            {
                if (unit == anchor || group.Members.Contains(unit) || groupMembers.Contains(unit.Id) ||
                    !AvailableGroupShooter(unit, target) ||
                    ZAiGeometry.DistanceSquared(unit, anchor.CenterX, anchor.CenterY) > 320L * 320 ||
                    ExpectedCombatFirepower(unit, target) + ExpectedCombatFirepower(anchor, target) <
                        ExpectedCombatFirepower(target, anchor) * 1.15 ||
                    !TryStagingPost(unit, target, best, out var post, out double eta) ||
                    ZAiGeometry.DistanceSquared(anchor, post.x, post.y) > 180L * 180 ||
                    ExposedCrateOnLeg(unit, post.x, post.y, eta + 3) != null) continue;
                best = eta;
                recruit = unit;
                rendezvous = post;
            }
            if (recruit == null || !IssueMove(recruit, rendezvous.x, rendezvous.y, "Rally to a tactical group")) return false;
            group.Joining = recruit;
            group.Rendezvous = rendezvous;
            group.JoinBy = world.Time + best + 3;
            groupMembers.Add(recruit.Id);
            return true;
        }

        void ContinueGroupRally(TacticalGroup group)
        {
            if (group.ObservedBeneficiary is ZObject beneficiary)
            {
                if (double.IsFinite(ObservedApproachArrival(group.Target, beneficiary, out double confidence)) && confidence >= .45)
                    group.ObservedReliefUntil = world.Time + ApproachEvidenceGrace;
                else if (world.Time >= group.ObservedReliefUntil || !Alive(beneficiary))
                {
                    group.ObservedBeneficiary = null;
                    if (!Alive(beneficiary) || ZAiGeometry.Distance(beneficiary, group.Target) > group.Target.RangeTo(beneficiary) + 52)
                    {
                        ReleaseGroupRally(group);
                        return;
                    }
                }
            }
            var unit = group.Joining;
            if (unit == null || unit.BehaviorDodging && world.Time < group.JoinBy) return;
            var post = group.Rendezvous;
            double distance = Math.Sqrt(ZAiGeometry.DistanceSquared(unit, post.x, post.y));
            bool reachable = Alive(unit) && unit.Owner == team && !unit.Stunned &&
                world.Time < group.JoinBy && !WithdrawalInProgress(unit) &&
                unit.CanOverwriteWP() && !HasMissionOtherThanCombat(unit);
            if (reachable && orders.IsReserved(unit.Id) && unit.Waypoints.Count > 1 &&
                unit.Waypoints[1].mode == WpMode.Move && unit.Waypoints[1].x == post.x && unit.Waypoints[1].y == post.y) return;
            reachable &= !orders.IsReserved(unit.Id);
            if (reachable && distance <= 24)
            {
                group.Members.Add(unit);
                group.Joining = null;
                group.LastJoined = unit;
                group.JoinedAt = world.Time;
                world.DebugDecision?.Invoke(unit, "AI 2026", "Complete the rally and join the tactical group");
                return;
            }
            if (reachable && MaintainsDefense(unit, post))
            {
                double eta = Math.Min(8, distance / Math.Max(1, unit.AiTravelSpeed));
                if (ExposedCrateOnLeg(unit, post.x, post.y, eta + 3) == null &&
                    RouteDamage(unit, post.x, post.y, eta + .5) < unit.Health * .65 &&
                    !TakeFlagOnRallyRoute(unit, post, eta))
                {
                    if (TryTransferRally(group, unit, eta)) return;
                    orders.Reserve(unit.Id);
                    return;
                }
            }
            ReleaseGroupRally(group);
        }

        bool TryTransferRally(TacticalGroup source, ZObject unit, double originalArrival)
        {
            if (level != ZBotDifficulty.Zod || source.Members.Count < 2 || originalArrival <= 2 ||
                !GroupCanKeepFightingWithoutRecruit(source)) return false;
            foreach (var group in tacticalGroups)
            {
                if (group == source || group.Joining != null || group.Members.Count >= 3 ||
                    !Alive(group.Target) || !enemies.Contains(group.Target) || !AvailableGroupShooter(unit, group.Target)) continue;
                foreach (var anchor in group.Members)
                {
                    if (!group.Target.WithinAttackRadius(anchor) ||
                        ZAiGeometry.DistanceSquared(unit, anchor.CenterX, anchor.CenterY) > 250L * 250 ||
                        !TryStagingPost(unit, group.Target, Math.Min(originalArrival - 1, TimeBeforeNeutralized(anchor, group.Target)),
                            out var post, out double eta) || ExposedCrateOnLeg(unit, post.x, post.y, eta + 3) != null ||
                        !orders.Send(unit, post, urgent: true, reason: "Redirect a rally to a more urgent group")) continue;
                    source.Joining = null;
                    group.Joining = unit;
                    group.Rendezvous = post;
                    group.JoinBy = world.Time + eta + 3;
                    return true;
                }
            }
            return false;
        }

        bool GroupCanKeepFightingWithoutRecruit(TacticalGroup group)
        {
            var first = group.Members[0];
            var second = group.Members[1];
            return AvailableGroupShooter(first, group.Target) && AvailableGroupShooter(second, group.Target) &&
                GroupCanFight(first, GroupShot(first, group.Target), second, GroupShot(second, group.Target), group.Target);
        }

        void ReleaseGroupRally(TacticalGroup group)
        {
            var unit = group.Joining;
            if (unit == null) return;
            group.Joining = null;
            groupMembers.Remove(unit.Id);
            if (Alive(unit) && unit.Owner == team && unit.CanOverwriteWP() && !unit.BehaviorDodging &&
                !orders.IsReserved(unit.Id) && MaintainsDefense(unit, group.Rendezvous)) orders.Stop(unit, null);
            world.DebugDecision?.Invoke(unit, "AI 2026", "Release a tactical rally after an objective or route change");
        }

        bool TakeFlagOnRallyRoute(ZObject unit, ZWaypoint post, double rallyEta)
        {
            foreach (var flag in world.Flags)
            {
                if (world.AreAllied(team, flag.Owner) || !world.CanCaptureFlag(team, flag) || assigned.ContainsKey(flag.Id) ||
                    ZAiGeometry.DistanceSquared(unit, flag.CenterX, flag.CenterY) > 80L * 80 ||
                    ZAiGeometry.DistanceSquared(flag, post.x, post.y) >= ZAiGeometry.DistanceSquared(unit, post.x, post.y) ||
                    FrontPressure(flag, out _) > 0) continue;
                double eta = SalvageTravel(unit, flag.CenterX, flag.CenterY, boarding: true, before: Math.Min(2, rallyEta));
                if (double.IsFinite(eta) && CanCompleteFlagRun(unit, flag, eta) &&
                    Issue(unit, flag, WpMode.Move, urgent: true, reason: "Capture an open flag along the group rally route")) return true;
            }
            return false;
        }

        bool TryMoveGroupToRelieve(TacticalGroup group)
        {
            if (level < ZBotDifficulty.Skilled || group.Joining != null || group.Members.Count < 2) return false;
            foreach (var anchor in units)
            {
                if (groupMembers.Contains(anchor.Id) || anchor.Health <= anchor.MaxHealth * .25 ||
                    anchor.Stunned || WithdrawalInProgress(anchor)) continue;
                var target = ThreatNeedingSupport(anchor) ?? NearTankContact(anchor, out _) ?? ObservedUnitThreat(anchor, out _);
                if (target == null || target == group.Target || !enemies.Contains(target)) continue;
                double anchorShot = GroupShot(anchor, target);
                if (!double.IsFinite(anchorShot)) continue;
                groupShots.Clear();
                foreach (var helper in group.Members)
                {
                    if (!AvailableGroupShooter(helper, target) ||
                        ZAiGeometry.DistanceSquared(helper, anchor.CenterX, anchor.CenterY) > 320L * 320) continue;
                    double shot = GroupShot(helper, target);
                    if (double.IsFinite(shot)) groupShots.Add((helper, shot));
                }
                for (int first = 0; first < groupShots.Count; first++)
                for (int second = first + 1; second < groupShots.Count; second++)
                {
                    var lead = groupShots[first];
                    var cover = groupShots[second];
                    if (!GroupCanFight(anchor, anchorShot, lead.Unit, lead.Shot, target, cover.Unit, cover.Shot) ||
                        !ApplyGroupAttack(cover.Unit, target) || !ApplyGroupAttack(lead.Unit, target)) continue;
                    foreach (var previous in group.Members) groupMembers.Remove(previous.Id);
                    group.Target = target;
                    group.Members.Clear();
                    group.Members.Add(lead.Unit);
                    group.Members.Add(cover.Unit);
                    group.Members.Add(anchor);
                    group.LastJoined = anchor;
                    group.JoinedAt = world.Time;
                    groupMembers.Add(lead.Unit.Id);
                    groupMembers.Add(cover.Unit.Id);
                    groupMembers.Add(anchor.Id);
                    world.DebugDecision?.Invoke(lead.Unit, "AI 2026", "Move the tactical group to relieve an isolated ally");
                    return true;
                }
            }
            return false;
        }

        bool ReviewGroupAttack(TacticalGroup group)
        {
            var target = group.Target;
            groupShots.Clear();
            foreach (var member in group.Members)
            {
                if (!AvailableGroupShooter(member, target)) continue;
                double shot = GroupShot(member, target);
                if (double.IsFinite(shot)) groupShots.Add((member, shot));
            }
            if (groupShots.Count == 0) return false;
            groupShots.Sort((first, second) =>
            {
                int time = first.Shot.CompareTo(second.Shot);
                return time != 0 ? time : first.Unit.Id.CompareTo(second.Unit.Id);
            });
            var lead = groupShots[0];
            if (world.Time >= group.ReviewAt && (groupShots.Count == 1 ||
                level == ZBotDifficulty.Zod && groupShots.Count == 2 &&
                GroupNeedsAnotherShooter(lead, groupShots[1], target)))
            {
                group.ReviewAt = world.Time + 1;
                var replacement = FindGroupSupport(lead.Unit, target, lead.Shot);
                if (replacement != null) groupShots.Add((replacement, GroupShot(replacement, target)));
            }
            if (groupShots.Count < 2) return false;
            var second = groupShots[1];
            bool splitting = TryPlanGroupFlagSplit(group, out var splitLead, out var splitCover, out var runner, out var flag);
            if (splitting) (lead, second) = (splitLead, splitCover);
            bool paired = splitting || GroupCanFight(lead.Unit, lead.Shot, second.Unit, second.Shot, target);
            if (!paired && (groupShots.Count < 3 || !GroupCanFight(lead.Unit, lead.Shot,
                groupShots[2].Unit, groupShots[2].Shot, target, second.Unit, second.Shot))) return false;

            // Secure the slower supporting order before committing the unit already exposed.
            if (!ApplyGroupAttack(second.Unit, target)) return false;
            if ((!paired && !ApplyGroupAttack(groupShots[2].Unit, target)) || !ApplyGroupAttack(lead.Unit, target))
            {
                // Give an incomplete maneuver back to individual tactics in this review.
                orders.ReleaseReservation(second.Unit.Id);
                if (!paired) orders.ReleaseReservation(groupShots[2].Unit.Id);
                return false;
            }

            ZObject third = paired ? null : groupShots[2].Unit;
            bool detached = splitting && Issue(runner, flag, WpMode.Move, urgent: true,
                reason: "Split the tactical group to take a reachable flag while the others hold the front");
            if (paired && !detached && level == ZBotDifficulty.Zod)
                foreach (var actor in groupShots)
                {
                    if (actor.Unit == lead.Unit || actor.Unit == second.Unit || actor.Shot > lead.Shot + 2 ||
                        actor.Unit != group.LastJoined && target.Health < lead.Unit.Damage + second.Unit.Damage ||
                        !ApplyGroupAttack(actor.Unit, target)) continue;
                    third = actor.Unit;
                    break;
                }
            if (third == null && group.LastJoined != lead.Unit && group.LastJoined != second.Unit &&
                group.LastJoined != null && Alive(group.LastJoined) && group.LastJoined.Owner == team &&
                world.Time < group.JoinedAt + 2 && !orders.IsReserved(group.LastJoined.Id) &&
                !WithdrawalInProgress(group.LastJoined)) third = group.LastJoined;

            bool changed = group.Members.Count != (third == null ? 2 : 3) || !group.Members.Contains(lead.Unit) ||
                !group.Members.Contains(second.Unit) || third != null && !group.Members.Contains(third);
            foreach (var member in group.Members) groupMembers.Remove(member.Id);
            group.Members.Clear();
            group.Members.Add(lead.Unit);
            group.Members.Add(second.Unit);
            if (third != null) group.Members.Add(third);
            foreach (var member in group.Members) groupMembers.Add(member.Id);
            if (changed) world.DebugDecision?.Invoke(lead.Unit, "AI 2026", "Reassign tactical group roles after contact changes");
            return true;
        }

        bool TryPlanGroupFlagSplit(TacticalGroup group, out (ZObject Unit, double Shot) lead,
            out (ZObject Unit, double Shot) cover, out ZObject runner, out ZObject objective)
        {
            lead = cover = default;
            runner = objective = null;
            if (level < ZBotDifficulty.Skilled || group.Joining != null || group.Members.Count != 3) return false;
            double best = 0;
            foreach (var candidate in group.Members)
            {
                if (!AvailableGroupShooter(candidate, group.Target) || group.Target.WithinAttackRadius(candidate)) continue;
                (ZObject Unit, double Shot) first = default, second = default;
                foreach (var actor in groupShots)
                {
                    if (actor.Unit == candidate || !group.Members.Contains(actor.Unit)) continue;
                    if (first.Unit == null) first = actor;
                    else second = actor;
                }
                if (second.Unit == null || first.Shot > groupShots[0].Shot + 1.5 ||
                    !GroupCanFight(first.Unit, first.Shot, second.Unit, second.Shot, group.Target, minimumBalance: 1.30)) continue;
                foreach (var flag in world.Flags)
                {
                    if (world.AreAllied(team, flag.Owner) || !world.CanCaptureFlag(team, flag) || assigned.ContainsKey(flag.Id) ||
                        !sight.CanSee(flag.CenterX, flag.CenterY, false) || InWithdrawalArea(candidate, flag.CenterX, flag.CenterY) ||
                        ZAiGeometry.DistanceSquared(candidate, flag.CenterX, flag.CenterY) > 180L * 180) continue;
                    double eta = SalvageTravel(candidate, flag.CenterX, flag.CenterY, boarding: true, before: level == ZBotDifficulty.Zod ? 6 : 5);
                    if (!double.IsFinite(eta) || ExposedCrateOnLeg(candidate, flag.CenterX, flag.CenterY, eta + 3) != null) continue;
                    double opening = 0;
                    foreach (var (guard, _) in confirmedApproaches)
                        opening = Math.Max(opening, DepartureOpening(guard, candidate, flag, eta));
                    double value = FlagImportance(flag) * (1 + opening * .5) /
                        (1 + eta * .22 + (first.Shot - groupShots[0].Shot) * .5);
                    if (value <= best || !CanCompleteFlagRun(candidate, flag, eta)) continue;
                    best = value;
                    (lead, cover, runner, objective) = (first, second, candidate, flag);
                }
            }
            return runner != null;
        }

        ZObject FindGroupSupport(ZObject lead, ZObject target, double leadShot)
        {
            ZObject best = null;
            double bestScore = double.NegativeInfinity;
            foreach (var unit in units)
            {
                if (unit == lead || groupMembers.Contains(unit.Id) || !AvailableGroupShooter(unit, target) ||
                    ZAiGeometry.DistanceSquared(unit, lead.CenterX, lead.CenterY) > 320L * 320 ||
                    ZAiGeometry.Distance(unit, target) > unit.RangeTo(target) + 140) continue;
                double shot = GroupShot(unit, target);
                if (!double.IsFinite(shot) || Math.Abs(shot - leadShot) > 3) continue;
                double score = ExpectedCombatFirepower(unit, target) / (1 + shot) *
                    Math.Sqrt(unit.Health / (double)Math.Max(1, unit.MaxHealth));
                if (score < bestScore || score == bestScore && best != null && unit.Id > best.Id) continue;
                best = unit;
                bestScore = score;
            }
            return best;
        }

        bool AvailableGroupShooter(ZObject unit, ZObject target, bool retarget = false) =>
            Alive(unit) && unit.Owner == team && !unit.Stunned && !unit.BehaviorDodging &&
            unit != fortReserve && unit != sortieCrew && unit != diversionUnit && unit != bridgeShooter &&
            !orders.IsReserved(unit.Id) && unit.CanOverwriteWP() && !HasMissionOtherThanCombat(unit) &&
            !ClosingOnProductionFlag(unit) && !WithdrawalInProgress(unit) &&
            (!IsFrontCover(unit) || unit.AttackObject == target && unit.WithinAttackRadius(target)) &&
            !HoldingSalvageOrder(unit) && (unit.AttackObject == null || unit.AttackObject == target || retarget) &&
            unit.CanAttackObject(target) && SafeShot(unit, target);

        double GroupShot(ZObject unit, ZObject target)
        {
            if (!unit.CanAttackObject(target) || !SafeShot(unit, target)) return double.PositiveInfinity;
            double horizon = level == ZBotDifficulty.Alright ? 3 : 6;
            double shot = TimeToFire(unit, target, horizon);
            if (shot >= horizon) return double.PositiveInfinity;
            var (x, y) = unit.WithinAttackRadius(target) ? (unit.CenterX, unit.CenterY) : FiringApproach(unit, target);
            if (world.EngageBarrierBetween(x, y, target.CenterX, target.CenterY) ||
                unit.LosActive && !world.Sight.ClearFrom(x, y, world.Sight.ExemptOf(unit), target) ||
                RouteDamage(unit, x, y, shot + .5) >= unit.Health * .7 ||
                ExposedCrateOnLeg(unit, x, y, shot + .5) != null) return double.PositiveInfinity;
            return shot;
        }

        bool GroupCanFight(ZObject lead, double first, ZObject helper, double second, ZObject target,
            ZObject extra = null, double third = 0, double minimumBalance = 1.15)
        {
            if (!double.IsFinite(first) || !double.IsFinite(second) || !double.IsFinite(third)) return false;
            double latest = Math.Max(first, Math.Max(second, third));
            double earliest = extra == null ? Math.Min(first, second) : Math.Min(first, Math.Min(second, third));
            if (latest - earliest > 3 ||
                target.WithinAttackRadius(lead) && latest >= TimeBeforeNeutralized(lead, target)) return false;
            double power = ExpectedCombatFirepower(lead, target) + ExpectedCombatFirepower(helper, target);
            if (extra != null) power += ExpectedCombatFirepower(extra, target);
            double opposition = Math.Max(ExpectedCombatFirepower(target, lead), ExpectedCombatFirepower(target, helper));
            var (x, y) = lead.WithinAttackRadius(target) ? (lead.CenterX, lead.CenterY) : FiringApproach(lead, target);
            foreach (var enemy in enemies)
            {
                if (enemy == target || !enemy.IsUnit || enemy.IsMinion || FightingElsewhere(enemy, lead) ||
                    enemy.AiWeaponWait > latest + 2 || !CanInterveneInDuel(enemy, lead, x, y, Math.Min(3, latest + 1), 0)) continue;
                opposition += ExpectedCombatFirepower(enemy, lead);
            }
            double balance = power / Math.Max(1, opposition);
            if (extra == null) balance = CalibrateForecast(lead, target, balance, expectedPartner: helper);
            return balance >= minimumBalance;
        }

        bool GroupNeedsAnotherShooter((ZObject Unit, double Shot) first, (ZObject Unit, double Shot) second, ZObject target) =>
            !GroupCanFight(first.Unit, first.Shot, second.Unit, second.Shot, target);

        bool ApplyGroupAttack(ZObject unit, ZObject target)
        {
            if (!SalvageOrder(unit, target, WpMode.Attack) &&
                !Issue(unit, target, WpMode.Attack, urgent: true, reason: "Engage within the tactical group's firing window"))
                return false;
            orders.Reserve(unit.Id);
            coordinatedFire.Remove(unit);
            return true;
        }
    }

    public sealed partial class ZWorld
    {
        public bool UseAi2026TacticalGroups { get; set; } = true;
    }
}

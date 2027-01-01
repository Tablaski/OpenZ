using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace OpenZ.Sim
{
    [Serializable]
    internal sealed class AiDecisionGroup
    {
        public string id, kind;
        public int team, target, joining;
        public int[] members;
    }

    public sealed partial class ZWorld
    {
        int nextAiDecisionGroupId;

        internal string AllocateAiDecisionGroupId() =>
            "G" + (++nextAiDecisionGroupId).ToString(CultureInfo.InvariantCulture);

        internal AiDecisionGroup[] CaptureAiDecisionGroups() =>
            Bots.SelectMany(bot => bot.ModernController?.CaptureDecisionGroups() ?? Enumerable.Empty<AiDecisionGroup>())
                .Where(group => group.members.Length != 0).ToArray();
    }

    internal sealed partial class ZAi2026
    {
        sealed class TacticalGroup
        {
            internal string ReportId;
            internal ZObject Target;
            internal readonly List<ZObject> Members = new(MaxGroupUnits);
            internal ZObject Joining;
            internal ZWaypoint Rendezvous;
            internal double JoinBy;
            internal double ReviewRendezvousAt;
            internal double ReviewAt;
            internal ZObject Withdrawing;
            internal ZObject LastJoined;
            internal double JoinedAt;
            internal ZObject ObservedBeneficiary;
            internal double ObservedReliefUntil;
            internal bool CanRecruit => Members.Count + (Withdrawing == null ? 0 : 1) < MaxGroupUnits && Joining == null;
        }

        sealed class CoveredRegroup
        {
            internal ZObject Anchor, Threat;
            internal ZWaypoint Post;
            internal double Until, ReviewAt;
            internal bool Moving;
        }

        readonly List<TacticalGroup> tacticalGroups = new(2);
        readonly HashSet<int> groupMembers = new();
        readonly List<(ZObject Unit, double Shot)> groupShots = new(4);
        readonly Dictionary<ZObject, CoveredRegroup> coveredRegroups = new();
        readonly Dictionary<ZObject, (ZObject Anchor, ZObject Objective, ZWaypoint Post, double Until, double Review)> advanceRallies = new();
        const double RendezvousWaitLimit = 2;
        const double StationaryRallyLimit = 10;
        const double CoveredWithdrawalHorizon = 8;
        const int CoveredGroupRadius = 85;
        readonly List<(ZObject Unit, ZObject Anchor, ZObject Objective, ZWaypoint Post, double Until)> updatedAdvanceRallies = new();
        readonly HashSet<int> reservedAdvanceRallies = new();
        readonly List<ZObject> completedRallies = new();
        double nextGroupSearch;

        internal IEnumerable<AiDecisionGroup> CaptureDecisionGroups()
        {
            foreach (var formation in nearbyFormations)
            {
                var group = CaptureGroup(formation.Id, "Formation", formation.Threat ?? formation.Objective, null,
                    formation.Members.Where(unit => Alive(unit) && !DetachedFromFormation(unit)));
                if (group.members.Length > 1) yield return group;
            }
            foreach (var group in tacticalGroups)
            {
                var members = group.Members.Where(unit => !IsFortGuard(unit)).ToArray();
                if (members.Length > 0)
                    yield return CaptureGroup(group.ReportId, "Tactical", group.Target,
                        group.Joining != null && !IsFortGuard(group.Joining) ? group.Joining : null, members);
            }
            foreach (var attack in synchronizedAttacks)
                if (!attack.Lanes.Exists(lane => IsFortGuard(lane.Unit)))
                    yield return CaptureGroup(attack.ReportId, "SynchronizedAttack", attack.Target, null,
                        attack.Lanes.Select(lane => lane.Unit));

            bool reportRally = tankRally.Joined && !IsFortGuard(tankRally.Unit) && !IsFortGuard(tankRally.Partner) &&
                world.Time < tankRally.Until && MaintainsDefense(tankRally.Unit, tankRally.Order);
            bool reportApproach = tankApproach.First != null && world.Time < tankApproach.Until &&
                !IsFortGuard(tankApproach.First) && !IsFortGuard(tankApproach.Second) &&
                MaintainsDefense(tankApproach.First, tankApproach.FirstPost) && MaintainsDefense(tankApproach.Second, tankApproach.SecondPost);
            if (reportRally)
                yield return CaptureTankPair(tankRally.Unit, tankRally.Partner, tankRally.Target);
            if (reportApproach && !(reportRally && SameTankPair(tankApproach.First, tankApproach.Second, tankRally.Unit, tankRally.Partner)))
                yield return CaptureTankPair(tankApproach.First, tankApproach.Second, tankApproach.Target);
            foreach (var (unit, fire) in coordinatedFire)
                if (unit.Id < fire.Partner.Id && IsTankThreat(unit) && IsTankThreat(fire.Partner) &&
                    !IsFortGuard(unit) && !IsFortGuard(fire.Partner) &&
                    coordinatedFire.TryGetValue(fire.Partner, out var partner) && partner.Partner == unit && partner.Target == fire.Target &&
                    world.Time < Math.Min(fire.Until, partner.Until) && MaintainsDefense(unit, fire.Order) &&
                    MaintainsDefense(fire.Partner, partner.Order) &&
                    !(reportRally && SameTankPair(unit, fire.Partner, tankRally.Unit, tankRally.Partner)) &&
                    !(reportApproach && SameTankPair(unit, fire.Partner, tankApproach.First, tankApproach.Second)))
                    yield return CaptureTankPair(unit, fire.Partner, fire.Target);

            foreach (var leader in units)
                if (leader.Minions.Count > 0 && Alive(leader) &&
                    (IsFortGuard(leader) || !tacticalGroups.Any(group => group.Members.Contains(leader)) &&
                    !synchronizedAttacks.Any(attack => attack.Lanes.Exists(lane => lane.Unit == leader))))
                {
                    var squad = CaptureGroup("E" + leader.Id.ToString(CultureInfo.InvariantCulture), "Squad", null, null, new[] { leader });
                    if (squad.members.Length > 1) yield return squad;
                }
        }

        static bool SameTankPair(ZObject first, ZObject second, ZObject otherFirst, ZObject otherSecond) =>
            first == otherFirst && second == otherSecond || first == otherSecond && second == otherFirst;

        AiDecisionGroup CaptureTankPair(ZObject first, ZObject second, ZObject target) =>
            CaptureGroup(FormattableString.Invariant($"P{Math.Min(first.Id, second.Id)}-{Math.Max(first.Id, second.Id)}"),
                "TankPair", target, null, new[] { first, second });

        AiDecisionGroup CaptureGroup(string id, string kind, ZObject target, ZObject joining, IEnumerable<ZObject> leaders)
        {
            var members = new List<int>();
            foreach (var leader in leaders)
            {
                if (!Alive(leader) || leader.Owner != team) continue;
                members.Add(leader.Id);
                foreach (var member in leader.Minions)
                    if (Alive(member) && member.Owner == team) members.Add(member.Id);
            }
            return new AiDecisionGroup {
                id = id, kind = kind, team = (int)team, target = target?.Id ?? -1, joining = joining?.Id ?? -1,
                members = members.Distinct().OrderBy(member => member).ToArray()
            };
        }

        void RegisterTacticalGroup(TacticalGroup group)
        {
            group.ReportId = world.AllocateAiDecisionGroupId();
            tacticalGroups.Add(group);
        }

        void MaintainAdvanceRallies()
        {
            reservedAdvanceRallies.Clear();
            if (EmergencyAtHome) { advanceRallies.Clear(); return; }
            completedRallies.Clear();
            updatedAdvanceRallies.Clear();
            foreach (var (unit, rally) in advanceRallies)
            {
                if (!Alive(unit) || unit.Owner != team || world.Time >= rally.Until || !Alive(rally.Anchor) ||
                    !Alive(rally.Objective) || world.AreAllied(team, rally.Objective.Owner))
                {
                    if (world.UseAi2026MissionContinuity && (!Alive(rally.Anchor) || !Alive(rally.Objective) ||
                        world.AreAllied(team, rally.Objective.Owner))) orders.EndRally(unit, rally.Objective, rally.Post);
                    completedRallies.Add(unit);
                    continue;
                }
                if (orders.IsReserved(unit.Id) || unit.BehaviorDodging || unit.Stunned) continue;
                if (unit.Type == "crane" && world.Time >= rally.Review && TryCraneBridgeRepair(unit))
                {
                    completedRallies.Add(unit);
                    continue;
                }
                double gap = Math.Sqrt(ZAiGeometry.DistanceSquared(unit, rally.Post.x, rally.Post.y));
                if (gap <= 24 && ZAiGeometry.DistanceSquared(unit, rally.Anchor.CenterX, rally.Anchor.CenterY) <= 85L * 85)
                {
                    JoinCoveringGroup(unit, rally.Anchor, rally.Objective);
                    completedRallies.Add(unit);
                    continue;
                }
                double eta = SalvageTravel(unit, rally.Post.x, rally.Post.y);
                if (!MaintainsDefense(unit, rally.Post) || WithdrawalInProgress(unit) ||
                    !AnchorContinues(rally.Anchor, rally.Objective, rally.Post))
                    completedRallies.Add(unit);
                else if (world.Time >= rally.Review || gap <= 24)
                {
                    if (!TryRendezvousAlongRoute(unit, rally.Anchor, hostile: false, 24,
                        out var post, out double meet, out _, out _) || !CanStageWithCover(unit, post.x, post.y, meet) ||
                        TakeFlagOnRallyRoute(unit, post, meet))
                    {
                        orders.EndRally(unit, rally.Objective, rally.Post);
                        completedRallies.Add(unit);
                        continue;
                    }
                    bool changed = SquaredDistance(post.x, post.y, rally.Post.x, rally.Post.y) > 24 * 24;
                    if (changed && IssueMissionRally(unit, post, rally.Objective, "Update the rendezvous with the moving ally"))
                        post = unit.Waypoints[0];
                    else post = rally.Post;
                    updatedAdvanceRallies.Add((unit, rally.Anchor, rally.Objective, post, rally.Until));
                    orders.Reserve(unit.Id);
                    reservedAdvanceRallies.Add(unit.Id);
                }
                else if (double.IsFinite(eta))
                {
                    orders.Reserve(unit.Id);
                    reservedAdvanceRallies.Add(unit.Id);
                }
            }
            foreach (var unit in completedRallies) advanceRallies.Remove(unit);
            foreach (var rally in updatedAdvanceRallies)
                advanceRallies[rally.Unit] = (rally.Anchor, rally.Objective, rally.Post, rally.Until, world.Time + 2);
        }

        static bool AnchorContinues(ZObject anchor, ZObject objective, ZWaypoint post)
        {
            if (anchor.BehaviorDodging || anchor.AttackObject == objective ||
                ZAiGeometry.DistanceSquared(anchor, post.x, post.y) <= 85L * 85) return true;
            foreach (var order in anchor.Waypoints)
                if (order.refId == objective.Id) return true;
            return false;
        }

        bool TryRendezvousAlongRoute(ZObject unit, ZObject target, bool hostile, double limit,
            out ZWaypoint post, out double arrival, out int targetX, out int targetY, ZObject pursuer = null, bool checkSides = false)
        {
            post = default;
            arrival = double.PositiveInfinity;
            targetX = target.CenterX;
            targetY = target.CenterY;
            if (limit <= 0) return false;
            double horizon = Math.Min(24, limit);
            List<(int X, int Y, double Time)> route = null;
            bool knownRoute = !hostile || !sight.HasLimitedInformation;
            if (knownRoute && target.IsMoving && target.Waypoints.Count > 0)
                route = ObjectiveRoute(target, target.PathTargetX, target.PathTargetY,
                    target.PathMode == WpMode.EnterFort);
            if (pursuer != null)
            {
                if (route is not { Count: > 1 }) return false;
                horizon = Math.Min(horizon, route[route.Count - 1].Time);
            }
            double vx = target.Dx, vy = target.Dy;
            int segment = 0;
            for (double sample = pursuer == null ? 0 : Math.Min(1, horizon); sample <= horizon;
                sample += pursuer != null ? 1 : sample < 4 ? 2 : 4)
            {
                if (sample == 0 && target.IsMoving) continue;
                int x = target.CenterX, y = target.CenterY;
                if (route is { Count: > 1 })
                {
                    while (segment + 2 < route.Count && route[segment + 1].Time < sample) segment++;
                    var a = route[segment];
                    var b = route[segment + 1];
                    double fraction = Math.Clamp((sample - a.Time) / Math.Max(.001, b.Time - a.Time), 0, 1);
                    x = a.X + (int)((b.X - a.X) * fraction);
                    y = a.Y + (int)((b.Y - a.Y) * fraction);
                    vx = b.X - a.X;
                    vy = b.Y - a.Y;
                }
                else if (target.IsMoving)
                {
                    if (sample > 8) break;
                    x += (int)(target.Dx * sample);
                    y += (int)(target.Dy * sample);
                    if (world.EngageBarrierBetween(target.CenterX, target.CenterY, x, y)) break;
                }
                else if (sample > 0) break;

                double dx = hostile ? unit.CenterX - x : -vx;
                double dy = hostile ? unit.CenterY - y : -vy;
                if (Math.Abs(dx) + Math.Abs(dy) < 1) (dx, dy) = (unit.CenterX - x, unit.CenterY - y);
                double distance = Math.Max(1, Math.Sqrt(dx * dx + dy * dy));
                double offset = hostile ? Math.Min(Math.Max(12, unit.RangeTo(target) - 12), distance) : 36;
                // Try the closest point first. A runner may pass a corner that blocks that firing position.
                for (int side = 0; side <= (checkSides ? 2 : 0); side++)
                {
                    double cosine = side == 0 ? 1 : Math.Cos(Math.PI / 6);
                    double sine = side == 0 ? 0 : side == 1 ? .5 : -.5;
                    int px = x + (int)((dx * cosine - dy * sine) * offset / distance);
                    int py = y + (int)((dy * cosine + dx * sine) * offset / distance);
                    double cutoff = target.IsMoving ? Math.Min(limit, sample + tuning.Tactics) : limit;
                    double turn = pursuer != null ? RetreatTurnTime(unit, px, py) : 0;
                    double eta = SalvageTravel(unit, px, py, before: cutoff - turn) + turn;
                    double meeting = Math.Max(sample, eta);
                    if (!double.IsFinite(eta) || !hostile && target.IsMoving && sample - eta > RendezvousWaitLimit ||
                        world.EngageBarrierBetween(px, py, x, y) ||
                        hostile && unit.LosActive && !world.Sight.Clear(px, py, 0, x, y, world.Sight.ExemptOf(target)) ||
                        RepeatsStoppedApproach(unit, -1, px, py) ||
                        ExposedCrateOnLeg(unit, px, py, eta + 1) != null) continue;
                    if (pursuer != null)
                    {
                        if (!CanMeetCoveringGroup(unit, target, pursuer, px, py, x, y, meeting, turn)) continue;
                    }
                    else
                    {
                        var danger = ThreatAlongMove(unit, px, py, considerLethalRisk: true);
                        if (danger != null && !(hostile && danger == target) &&
                            (Engagement(unit, danger) < 1.3 || !CanCommitAttack(unit, danger))) continue;
                        if ((!hostile || danger != target) && RouteDamage(unit, px, py, eta + 1) >= unit.Health * .40) continue;
                    }
                    post = ZWaypoint.Move(px, py);
                    arrival = meeting;
                    targetX = x;
                    targetY = y;
                    return true;
                }
            }
            return false;
        }

        bool CanMeetCoveringGroup(ZObject unit, ZObject anchor, ZObject threat, int x, int y,
            int anchorX, int anchorY, double arrival, double turn)
        {
            if (ZAiGeometry.DistanceSquared(threat, x, y) <= ZAiGeometry.DistanceSquared(threat, unit.CenterX, unit.CenterY) ||
                !GroupCoversWithdrawal(unit, anchor, threat, anchorX, anchorY, arrival) ||
                !HasRetreatExit(unit, threat, x, y) ||
                TimeToThreatenPosition(threat, unit, x, y, arrival + .75) <= arrival + .75) return false;
            return ObjectivePathDamage(unit, x, y, arrival - turn) +
                RouteDamage(unit, unit.CenterX, unit.CenterY, turn) +
                IncomingEscapeBlast(world.PendingMissiles, unit, x, y, arrival) +
                IncomingEscapeBlast(world.QueuedMissiles, unit, x, y, arrival) < unit.Health * .65;
        }

        bool GroupCoversWithdrawal(ZObject unit, ZObject anchor, ZObject threat, int anchorX, int anchorY, double arrival)
        {
            double power = ZAiCombat.Power(anchor);
            double required = ZAiCombat.Power(threat) * 1.15;
            foreach (var partner in allies)
            {
                if (partner == anchor || (partner.Leader ?? partner) == unit || partner.Owner != anchor.Owner ||
                    !ProvidesFireSupport(partner, unit, threat)) continue;
                var leader = partner.Leader ?? partner;
                int px = anchorX, py = anchorY;
                if (leader != anchor)
                {
                    if (!MovingWithdrawalAnchor(unit, leader, threat) ||
                        ZAiGeometry.DistanceSquared(leader, anchor.CenterX, anchor.CenterY) > 160L * 160) continue;
                    if (arrival > 0)
                    {
                        var route = ObjectiveRoute(leader, leader.PathTargetX, leader.PathTargetY);
                        if (route is not { Count: > 1 }) continue;
                        int segment = 1;
                        (px, py) = SampleObjectiveRoute(route, arrival, ref segment);
                    }
                    else (px, py) = (leader.CenterX, leader.CenterY);
                }
                if (SquaredDistance(px, py, anchorX, anchorY) > CoveredGroupRadius * CoveredGroupRadius ||
                    world.EngageBarrierBetween(px, py, anchorX, anchorY)) continue;
                power += ZAiCombat.Power(partner);
                if (power > required) return true;
            }
            return false;
        }

        bool MovingWithdrawalAnchor(ZObject unit, ZObject anchor, ZObject threat) =>
            Alive(anchor) && anchor.IsMoving && !anchor.IsMinion && !anchor.BehaviorDodging &&
            anchor.PathMode is WpMode.Move or WpMode.Attack or WpMode.Agro && !IsFortGuard(anchor) &&
            !activeWithdrawalMoves.ContainsKey(anchor) && ProvidesFireSupport(anchor, unit, threat);

        bool TryMovingCoveredRegroup(ZObject unit, ZObject threat, bool productionReviewed = false)
        {
            if (!world.UseAi2026TacticalGroups || EmergencyAtHome || tuning.WithdrawalChance <= 0 || unit.IsMinion ||
                IsFortGuard(unit)) return false;
            double best = CoveredWithdrawalHorizon;
            ZWaypoint post = default;
            ZObject anchor = null;
            int territory = world.GetZoneIndex(unit.CenterX, unit.CenterY);
            foreach (var ally in allies)
            {
                if (!MovingWithdrawalAnchor(unit, ally, threat) ||
                    world.Zones.Count != 0 && !AreAdjacentTerritories(territory, world.GetZoneIndex(ally.CenterX, ally.CenterY)) ||
                    !TryRendezvousAlongRoute(unit, ally, hostile: false, best, out var candidate, out double arrival,
                        out _, out _, pursuer: threat) || arrival >= best) continue;
                best = arrival;
                post = candidate;
                anchor = ally;
            }
            return anchor != null && (!productionReviewed && AfterOpening && TryPlanProductionRaid(unit) ||
                SendCoveredRegroup(unit, threat, anchor, post, best, moving: true));
        }

        bool SendCoveredRegroup(ZObject unit, ZObject threat, ZObject anchor, ZWaypoint post, double arrival, bool moving)
        {
            if (!orders.SendWithdrawal(unit, post, urgent: moving,
                reason: moving ? "Intercept a nearby allied group while withdrawing" : "Regroup under covering fire"))
                return false;
            TrackWithdrawalMove(unit, threat);
            unit.Disengage();
            foreach (var member in unit.Minions) member.Disengage();
            if (world.UseAi2026TacticalGroups)
                coveredRegroups[unit] = new CoveredRegroup {
                    Anchor = anchor, Threat = threat, Post = unit.Waypoints[0], Moving = moving,
                    Until = world.Time + arrival + 2.5, ReviewAt = world.Time + RendezvousWaitLimit
                };
            return true;
        }

        bool AwaitingAdvanceSupport(ZObject anchor)
        {
            foreach (var rally in advanceRallies.Values)
                if (rally.Anchor == anchor) return true;
            return false;
        }

        readonly Dictionary<ZObject, (ZObject Partner, double Until)> rallyWaits = new();
        readonly HashSet<ZObject> waitingForRally = new();

        bool TryGetRallyPartner(ZObject unit, out ZObject partner)
        {
            partner = null;
            if (!waitingForRally.Contains(unit) || !rallyWaits.TryGetValue(unit, out var wait) ||
                world.Time >= wait.Until || unit.Waypoints.Count != 0 ||
                !Alive(wait.Partner) || wait.Partner.Waypoints.Count == 0) return false;
            partner = wait.Partner;
            return true;
        }

        void MaintainCoveredRegroups()
        {
            if (EmergencyAtHome) { coveredRegroups.Clear(); return; }
            completedRallies.Clear();
            foreach (var (unit, rally) in coveredRegroups)
            {
                if (!Alive(unit) || unit.Owner != team || IsFortGuard(unit) || !Alive(rally.Threat) || !enemies.Contains(rally.Threat) ||
                    !MaintainsDefense(unit, rally.Post))
                {
                    completedRallies.Add(unit);
                    continue;
                }
                if (!CanPlanUnit(unit)) continue;
                if (!Alive(rally.Anchor) || !world.AreAllied(unit.Owner, rally.Anchor.Owner) || world.Time >= rally.Until)
                {
                    if (rally.Moving) ResumeWithdrawal(unit, rally.Threat);
                    completedRallies.Add(unit);
                    continue;
                }
                double gap = Math.Sqrt(ZAiGeometry.DistanceSquared(unit, rally.Post.x, rally.Post.y));
                bool atPost = gap <= 20;
                if (atPost && (!rally.Moving ||
                    ZAiGeometry.DistanceSquared(rally.Anchor, unit.CenterX, unit.CenterY) <= CoveredGroupRadius * CoveredGroupRadius &&
                    !world.EngageBarrierBetween(unit.CenterX, unit.CenterY, rally.Anchor.CenterX, rally.Anchor.CenterY) &&
                    ProvidesFireSupport(rally.Anchor, unit, rally.Threat) &&
                    GroupCoversWithdrawal(unit, rally.Anchor, rally.Threat, rally.Anchor.CenterX, rally.Anchor.CenterY, 0)))
                {
                    JoinCoveringGroup(unit, rally.Anchor, rally.Threat, withdrawing: rally.Moving);
                    if (rally.Moving) activeWithdrawalMoves.Remove(unit);
                    else if (rally.Anchor.Owner == team &&
                        !orders.IsReserved(rally.Anchor.Id) && AvailableGroupShooter(rally.Anchor, rally.Threat) &&
                        AvailableGroupShooter(unit, rally.Threat) &&
                        GroupCanFight(unit, GroupShot(unit, rally.Threat), rally.Anchor, GroupShot(rally.Anchor, rally.Threat),
                            rally.Threat) && ApplyGroupAttack(rally.Anchor, rally.Threat))
                        ApplyGroupAttack(unit, rally.Threat);
                    completedRallies.Add(unit);
                    continue;
                }
                if (rally.Moving)
                {
                    if (world.Time >= rally.ReviewAt)
                    {
                        if (!MovingWithdrawalAnchor(unit, rally.Anchor, rally.Threat) ||
                            !TryRendezvousAlongRoute(unit, rally.Anchor, hostile: false, rally.Until - world.Time,
                                out var updated, out _, out _, out _, pursuer: rally.Threat))
                        {
                            ResumeWithdrawal(unit, rally.Threat);
                            completedRallies.Add(unit);
                            continue;
                        }
                        if (SquaredDistance(rally.Post.x, rally.Post.y, updated.x, updated.y) > 16 * 16 &&
                            orders.SendWithdrawal(unit, updated, urgent: true, reason: "Update the withdrawal rendezvous"))
                        {
                            TrackWithdrawalMove(unit, rally.Threat);
                            rally.Post = unit.Waypoints[0];
                        }
                        rally.ReviewAt = world.Time + RendezvousWaitLimit;
                    }
                    orders.Reserve(unit.Id);
                    continue;
                }
                double eta = SalvageTravel(unit, rally.Post.x, rally.Post.y, before: rally.Until - world.Time);
                if (!double.IsFinite(eta) || !HasRetreatExit(unit, rally.Threat, rally.Post.x, rally.Post.y) ||
                    ZAiGeometry.DistanceSquared(rally.Anchor, rally.Post.x, rally.Post.y) > 160L * 160 ||
                    ThreatAlongMove(unit, rally.Post.x, rally.Post.y, considerLethalRisk: true) != null ||
                    RouteDamage(unit, rally.Post.x, rally.Post.y, eta + .35) >= unit.Health * .65)
                    completedRallies.Add(unit);
                else orders.Reserve(unit.Id);
            }
            foreach (var unit in completedRallies) coveredRegroups.Remove(unit);

            if (activeWithdrawalMoves.Count == 0) return;
            foreach (var unit in units)
                if (TryGetActiveWithdrawal(unit, out var threat) && CanPlanUnit(unit) && !coveredRegroups.ContainsKey(unit) &&
                    !isolationOrders.ContainsKey(unit.Id) && !UnderActiveFire(unit))
                    TryMovingCoveredRegroup(unit, threat, productionReviewed: true);
        }

        void ResumeWithdrawal(ZObject unit, ZObject threat)
        {
            if (!TryRetreat(unit, threat, allowCover: false, replaceStalled: true) &&
                !FightInsteadOfFleeing(unit, threat)) orders.Stop(unit, null);
        }

        void JoinCoveringGroup(ZObject unit, ZObject anchor, ZObject objective, bool withdrawing = false)
        {
            if (IsFortGuard(unit) || IsFortGuard(anchor)) return;
            foreach (var group in tacticalGroups)
                if (Alive(group.Target) && group.Members.Contains(anchor) && (withdrawing || group.Target == objective ||
                    !world.UseAi2026MissionContinuity && objective.Type == "flag" &&
                    ZAiGeometry.DistanceSquared(group.Target, objective.CenterX, objective.CenterY) <= 165L * 165))
                {
                    AttachCoveredUnit(group, unit);
                    break;
                }
        }

        void AttachCoveredUnit(TacticalGroup group, ZObject unit)
        {
            if (!group.CanRecruit || group.Members.Contains(unit)) return;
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
            waitingForRally.Clear();
            groupMembers.Clear();
            if (!AfterOpening && EmergencyAtHome || level == ZBotDifficulty.Noob)
            {
                foreach (var group in tacticalGroups) ReleaseGroupRally(group);
                tacticalGroups.Clear();
                return;
            }

            for (int i = tacticalGroups.Count - 1; i >= 0; i--)
            {
                var group = tacticalGroups[i];
                group.Members.RemoveAll(IsFortGuard);
                if (group.Joining != null && IsFortGuard(group.Joining)) group.Joining = null;
                if (group.Withdrawing != null && IsFortGuard(group.Withdrawing)) group.Withdrawing = null;
                if (group.Members.Count != 0) continue;
                ReleaseGroupRally(group, dissolved: true);
                tacticalGroups.RemoveAt(i);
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
                ReleaseGroupRally(group, dissolved: true);
                if (!TryMoveGroupToRelieve(group))
                {
                    foreach (var member in group.Members) groupMembers.Remove(member.Id);
                    if (group.Withdrawing != null) groupMembers.Remove(group.Withdrawing.Id);
                    tacticalGroups.RemoveAt(i);
                }
            }

            if (level != ZBotDifficulty.Zod && tacticalGroups.Count >= tuning.FrontCapacity || world.Time < nextGroupSearch) return;
            nextGroupSearch = world.Time + Math.Max(.75, tuning.Tactics);
            var candidate = FindTacticalGroup();
            if (candidate == null || candidate.Joining == null && !ReviewGroupAttack(candidate)) return;
            RegisterTacticalGroup(candidate);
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
                    (orders.IsReserved(damaged.Id) || !TryRetreat(damaged, target, allowCover: true, requireEscape: true) ||
                        HasProductionRaidOrder(damaged))) return false;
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
            if (!group.CanRecruit) return false;
            var threat = group.Target;
            double deadline = ObservedApproachArrival(threat, ally, out _);
            double dx = ally.CenterX - threat.CenterX, dy = ally.CenterY - threat.CenterY;
            double span = Math.Max(1, Math.Sqrt(dx * dx + dy * dy));
            ZObject helper = null;
            ZWaypoint bestPost = default;
            double best = deadline - 2;
            foreach (var unit in units)
            {
                if (unit == ally || groupMembers.Contains(unit.Id) || !AvailableGroupShooter(unit, threat) ||
                    unit.PathMode == WpMode.Move && unit.Waypoints[0].refId >= 0 ||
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
            if (helper == null ||
                !IssueMissionRally(helper, bestPost, group.Target, "Reinforce an exposed ally before a confirmed approach")) return false;
            group.Joining = helper;
            group.Rendezvous = bestPost;
            group.JoinBy = world.Time + best + 3;
            group.ObservedReliefUntil = world.Time + ApproachEvidenceGrace;
            groupMembers.Add(helper.Id);
            return true;
        }

        bool TryStartGroupRally(TacticalGroup group, ZObject anchor)
        {
            if (!group.CanRecruit) return false;
            var target = group.Target;
            ZObject recruit = null;
            ZWaypoint rendezvous = default;
            double best = level == ZBotDifficulty.Alright ? 5 : 10;
            foreach (var unit in units)
            {
                if (unit == anchor || group.Members.Contains(unit) || groupMembers.Contains(unit.Id) ||
                    !AvailableGroupShooter(unit, target) ||
                    ExpectedCombatFirepower(unit, target) + ExpectedCombatFirepower(anchor, target) <
                        ExpectedCombatFirepower(target, anchor) * 1.15 ||
                    !FindPost(unit, out var post, out double eta) ||
                    ExposedCrateOnLeg(unit, post.x, post.y, eta + 3) != null) continue;
                best = eta;
                recruit = unit;
                rendezvous = post;
            }
            if (recruit == null || !IssueMissionRally(recruit, rendezvous, target, "Rally to a tactical group")) return false;
            group.Joining = recruit;
            group.Rendezvous = rendezvous;
            group.JoinBy = world.Time + best + 3;
            group.ReviewRendezvousAt = world.Time + RendezvousWaitLimit;
            groupMembers.Add(recruit.Id);
            return true;

            bool FindPost(ZObject unit, out ZWaypoint post, out double eta)
            {
                if (anchor.IsMoving)
                    return TryRendezvousAlongRoute(unit, anchor, hostile: false, best, out post, out eta, out _, out _) &&
                        CanStageWithCover(unit, post.x, post.y, eta);
                return TryStagingPost(unit, target, best, out post, out eta) &&
                    SalvageTravel(anchor, post.x, post.y, before: StationaryRallyLimit) < StationaryRallyLimit;
            }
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
            if (group.Members.Count + (group.Withdrawing == null ? 0 : 1) >= MaxGroupUnits)
            {
                ReleaseGroupRally(group);
                return;
            }
            var post = group.Rendezvous;
            double distance = Math.Sqrt(ZAiGeometry.DistanceSquared(unit, post.x, post.y));
            bool reachable = Alive(unit) && unit.Owner == team && !unit.Stunned &&
                world.Time < group.JoinBy && !WithdrawalInProgress(unit) &&
                unit.CanOverwriteWP() && !HasMissionOtherThanCombat(unit);
            if (reachable && orders.IsReserved(unit.Id) && unit.Waypoints.Count > 1 &&
                unit.Waypoints[1].mode == WpMode.Move && unit.Waypoints[1].x == post.x && unit.Waypoints[1].y == post.y) return;
            reachable &= !orders.IsReserved(unit.Id);
            if (reachable && group.ObservedBeneficiary == null && group.Members.Count == 1 &&
                group.Members[0].IsMoving && world.Time >= group.ReviewRendezvousAt)
            {
                group.ReviewRendezvousAt = world.Time + RendezvousWaitLimit;
                if (!TryRendezvousAlongRoute(unit, group.Members[0], hostile: false,
                    group.JoinBy - world.Time, out var updated, out double remaining, out _, out _) ||
                    !CanStageWithCover(unit, updated.x, updated.y, remaining))
                {
                    ReleaseGroupRally(group);
                    return;
                }
                if (SquaredDistance(post.x, post.y, updated.x, updated.y) > 24 * 24 &&
                    IssueMissionRally(unit, updated, group.Target, "Update the moving group's rendezvous"))
                {
                    group.Rendezvous = unit.Waypoints[0];
                    return;
                }
            }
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
                double eta = SalvageTravel(unit, post.x, post.y, before: StationaryRallyLimit + ZConst.TICK);
                if (double.IsFinite(eta) && ExposedCrateOnLeg(unit, post.x, post.y, eta + 3) == null &&
                    ObjectivePathDamage(unit, post.x, post.y, eta + .5) < unit.Health * .65 &&
                    !TakeFlagOnRallyRoute(unit, post, eta))
                {
                    if (TryTransferRally(group, unit, eta)) return;
                    orders.Reserve(unit.Id);
                    HoldForRally(group, unit, eta);
                    return;
                }
            }
            ReleaseGroupRally(group);
        }

        void HoldForRally(TacticalGroup group, ZObject joining, double eta)
        {
            if (group.Members.Count != 1) return;
            var anchor = group.Members[0];
            bool existing = rallyWaits.TryGetValue(anchor, out var wait) && wait.Partner == joining;
            double until = existing ? wait.Until : Math.Min(group.JoinBy, world.Time + StationaryRallyLimit);
            if (joining.Waypoints.Count == 0 || eta > until - world.Time || !CanPlanUnit(anchor) ||
                anchor.Waypoints.Count != 0 || anchor.AttackObject != null || UnderActiveFire(anchor) ||
                !CanStageWithCover(anchor, anchor.CenterX, anchor.CenterY, eta) ||
                ObjectivePathDamage(anchor, anchor.CenterX, anchor.CenterY, eta) > 0) return;
            rallyWaits[anchor] = (joining, until);
            waitingForRally.Add(anchor);
            orders.Reserve(anchor.Id);
        }

        readonly Dictionary<ZObject, (ZObject Ally, ZObject Enemy, ZWaypoint Post, double Until)> craneScreens = new();
        readonly List<ZObject> finishedCraneScreens = new();

        bool TryCraneScreen(ZObject crane)
        {
            if (!world.UseAi2026TacticalGroups || EmergencyAtHome || crane.Health < crane.MaxHealth * .55) return false;
            ZObject supported = null, target = null;
            ZWaypoint bestPost = default;
            double best = StationaryRallyLimit;
            foreach (var ally in allies)
            {
                if (!ally.CanAttack() || ally.IsMinion || ally.Stunned || WithdrawalInProgress(ally) ||
                    ally == fortReserve || !ally.CanMove) continue;
                var enemy = ally.AttackObject;
                if (enemy == null && ally.PathMode is WpMode.Attack or WpMode.Agro) enemy = world.Get(ally.Waypoints[0].refId);
                if (enemy == null || !enemies.Contains(enemy) || !enemy.CanAttackObject(crane) ||
                    !ally.CanAttackObject(enemy) || HasCraneScreen(enemy)) continue;
                int range = enemy.RangeTo(crane);
                double dx = ally.CenterX - enemy.CenterX, dy = ally.CenterY - enemy.CenterY;
                double length = Math.Max(1, Math.Sqrt(dx * dx + dy * dy));
                double front = Math.Min(range - 12, length - 56);
                if (front < 28) continue;
                double fire = TimeToFire(ally, enemy, StationaryRallyLimit);
                if (!double.IsFinite(fire)) continue;
                double firingInterval = Math.Max(.2, ally.AttackSpeed);
                double shotDamage = ExpectedCombatFirepower(ally, enemy) * firingInterval;
                if (shotDamage <= 0) continue;
                double neutralized = fire + Math.Max(0, Math.Ceiling(enemy.Health / shotDamage) - 1) * firingInterval;
                if (ally.DamageIsMissile) neutralized += length / Math.Max(1, ally.MissileSpeed);
                for (int side = -1; side <= 1; side += 2)
                {
                    int x = enemy.CenterX + (int)((front * dx - side * 48 * dy) / length);
                    int y = enemy.CenterY + (int)((front * dy + side * 48 * dx) / length);
                    if (ZAiGeometry.DistanceSquared(enemy, x, y) > (long)range * range ||
                        world.EngageBarrierBetween(enemy.CenterX, enemy.CenterY, x, y) ||
                        enemy.LosActive && !world.Sight.Clear(enemy.CenterX, enemy.CenterY, world.Sight.ExemptOf(enemy), x, y, 0) ||
                        InWithdrawalArea(crane, x, y)) continue;
                    double eta = SalvageTravel(crane, x, y, before: best);
                    double exposedUntil = Math.Max(eta, neutralized) + tuning.Tactics;
                    if (eta >= best || eta > fire + 2 || exposedUntil - eta > 5 ||
                        ObjectivePathDamage(crane, x, y, exposedUntil) >= crane.Health * .70) continue;
                    best = eta;
                    bestPost = ZWaypoint.Move(x, y);
                    supported = ally;
                    target = enemy;
                }
            }
            if (supported == null || !IssueMissionRally(crane, bestPost, target, "Draw fire for an armed ally with the crane")) return false;
            craneScreens[crane] = (supported, target, bestPost, world.Time + best + 5);
            return true;
        }

        bool TryCraneBridgeRepair(ZObject crane)
        {
            if (!AfterOpening) return false;
            ZObject selected = null;
            double best = double.PositiveInfinity;
            foreach (var bridge in objectives)
                if (bridge.IsBridge && bridge.Destroyed && AllowsTactic(Tactic.RepairBridge, crane.Id, bridge.Id) &&
                    CanSafelyReopenBridge(crane, bridge, out double eta) && eta < best)
                {
                    selected = bridge;
                    best = eta;
                }
            return selected != null && Issue(crane, selected, WpMode.CraneRepair, reason: "Reopen a bridge needed by the army");
        }

        bool HasCraneScreen(ZObject enemy)
        {
            foreach (var screen in craneScreens.Values)
                if (screen.Enemy == enemy) return true;
            return false;
        }

        void MaintainCraneScreens()
        {
            finishedCraneScreens.Clear();
            foreach (var (crane, screen) in craneScreens)
            {
                if (!Alive(crane) || crane.Owner != team) { finishedCraneScreens.Add(crane); continue; }
                if (CanPlanUnit(crane) && !UnderActiveFire(crane) && TryCraneBridgeRepair(crane))
                {
                    finishedCraneScreens.Add(crane);
                    continue;
                }
                bool active = world.Time < screen.Until && crane.Health >= crane.MaxHealth * .55 &&
                    Alive(screen.Ally) && Alive(screen.Enemy) && enemies.Contains(screen.Enemy) &&
                    EngagingGroupTarget(screen.Ally, screen.Enemy) && !WithdrawalInProgress(screen.Ally) &&
                    !EmergencyAtHome && MaintainsDefense(crane, screen.Post);
                if (active) { orders.Reserve(crane.Id); continue; }
                if (Alive(screen.Enemy) && screen.Enemy.WithinAttackRadius(crane) &&
                    BackOut(crane, screen.Enemy, requireEscape: true, anticipate: true))
                {
                    finishedCraneScreens.Add(crane);
                    continue;
                }
                if (crane.Waypoints.Count != 0 && MaintainsDefense(crane, screen.Post))
                    orders.EndRally(crane, screen.Enemy, screen.Post);
                finishedCraneScreens.Add(crane);
            }
            foreach (var crane in finishedCraneScreens) craneScreens.Remove(crane);
        }

        bool TryTransferRally(TacticalGroup source, ZObject unit, double originalArrival)
        {
            if (level != ZBotDifficulty.Zod || source.Members.Count < 2 || originalArrival <= 2 ||
                !GroupCanKeepFightingWithoutRecruit(source)) return false;
            foreach (var group in tacticalGroups)
            {
                if (group == source || !group.CanRecruit ||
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

        void ReleaseGroupRally(TacticalGroup group, bool dissolved = false)
        {
            var unit = group.Joining;
            if (unit == null) return;
            group.Joining = null;
            groupMembers.Remove(unit.Id);
            if (Alive(unit) && unit.Owner == team && unit.CanOverwriteWP() && !unit.BehaviorDodging &&
                !orders.IsReserved(unit.Id) && MaintainsDefense(unit, group.Rendezvous))
            {
                if (world.UseAi2026MissionContinuity && (dissolved || !Alive(group.Target)))
                    orders.EndRally(unit, group.Target, group.Rendezvous);
                else orders.Stop(unit, null);
            }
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

        bool HasTransitPartner(ZObject unit, ZObject tank)
        {
            // A lone one-hit casualty needs the ordinary emergency retreat. A wounded
            // squad leader may still have healthy shooters in the same formation.
            foreach (var other in units)
                if (other != unit && other.IsRobot && !other.Stunned && !IsFortGuard(other) &&
                    (unit.Minions.Count > 0 || other.Minions.Count > 0 ||
                        unit.Health > tank.Damage && other.Health > tank.Damage) &&
                    (other.HasExplosives() || other.IsElectrobot || other.Type == "pyro") &&
                    ZAiGeometry.DistanceSquared(unit, other.CenterX, other.CenterY) <= 144L * 144) return true;
            return false;
        }

        // Prioritize an escort already covering the route. An ally on another team
        // may provide cover, but only our own idle or uncommitted armor can be redirected.
        bool SeekArmorCover(ZObject victim, ZObject tank)
        {
            var leader = victim.Leader ?? victim;
            if (IsFortGuard(leader) || !leader.CanMove || leader.PathMode is WpMode.EnterFort or WpMode.Enter) return false;
            double contact = Math.Max(0, ZAiGeometry.Distance(victim, tank) - tank.RangeTo(victim)) /
                Math.Max(1, tank.AiTravelSpeed);
            double best = Math.Min(8, contact + TimeBeforeNeutralized(victim, tank));
            double zap = best;
            ZObject escort = null, electro = null;
            bool redirect = false;
            foreach (var helper in allies)
            {
                if (helper == leader || !IsTankThreat(helper) && !helper.IsElectroWeapon || helper.IsMinion || helper.Stunned ||
                    !Alive(helper) || !helper.CanAttackObject(tank) || !SafeShot(helper, tank) ||
                    helper.IsElectroWeapon && (!tank.CanBeStunned() || helper.ElPhase == ElectroPhase.Recharging) ||
                    ZAiGeometry.Distance(helper, victim) > helper.RangeTo(tank) + 128) continue;
                bool engaged = EngagingGroupTarget(helper, tank);
                bool incoming = helper.IsMoving && helper.PathMode == WpMode.Move &&
                    ZAiGeometry.DistanceSquared(tank, helper.Waypoints[0].x, helper.Waypoints[0].y) <
                    (long)helper.RangeTo(tank) * helper.RangeTo(tank);
                // Immobilization buys time to escape but does not stop the tank firing.
                // Pair the bolt with armor fire whenever both are available.
                if (helper.IsElectroWeapon)
                {
                    if (!engaged && (helper.Owner != team || !CanPlanUnit(helper) || IsFortGuard(helper) ||
                        HasMissionOtherThanCombat(helper) || HasCommittedFormation(helper) ||
                        ClosingOnProductionFlag(helper) || WithdrawalInProgress(helper) ||
                        !helper.WithinAttackRadius(tank) && tank.RangeTo(helper) >= helper.RangeTo(tank))) continue;
                    double bolt = TimeToFire(helper, tank, zap, allowFinishingApproach: true) +
                        ZElectro.Seconds(ZElectro.WindupTicks);
                    if (bolt < zap) { electro = helper; zap = bolt; }
                    continue;
                }
                bool available = !engaged && helper.Owner == team && AvailableSupportTank(helper) &&
                    CanCommitAttack(helper, tank);
                if (!engaged && !available && !incoming) continue;
                double hit = TimeToFire(helper, tank, best, allowFinishingApproach: true);
                if (helper.DamageIsMissile)
                    hit += Math.Min(helper.RangeTo(tank), ZAiGeometry.Distance(helper, tank)) / Math.Max(1, helper.MissileSpeed);
                if (hit >= best) continue;
                best = hit;
                escort = helper;
                redirect = available;
            }
            if (redirect && !Issue(escort, tank, WpMode.Attack, urgent: true,
                reason: "Cover robots against approaching armor")) escort = null;
            if (electro != null && !EngagingGroupTarget(electro, tank) &&
                !Issue(electro, tank, WpMode.Attack, urgent: true, reason: "Stop pursuit with an Electrobot")) electro = null;
            if (electro != null && electro.Owner == team) orders.Reserve(electro.Id);
            escort ??= electro;
            if (escort == null) return false;
            if (escort.Owner == team) orders.Reserve(escort.Id);
            bool covered = false;
            foreach (var squad in units)
            {
                if (!squad.IsRobot || squad == escort || squad == electro || IsFortGuard(squad) || !CanPlanUnit(squad) ||
                    ZAiGeometry.Distance(leader, squad) > tank.RangeTo(squad) ||
                    squad.PathMode is not (WpMode.None or WpMode.Move) && !EngagingGroupTarget(squad, tank) ||
                    squad.PathMode == WpMode.Move && squad.Waypoints[0].refId >= 0) continue;
                if (AlreadyRetreating(squad, tank) && !CutsTankScreen(squad, tank, squad.Waypoints[0].x, squad.Waypoints[0].y) ||
                    TryWideBypass(squad, tank, ZWaypoint.Move(escort.CenterX, escort.CenterY)))
                {
                    orders.Reserve(squad.Id);
                    if (squad == leader) covered = true;
                }
            }
            return covered;
        }

        // Cover a trailing member from the side. Sending the whole squad at a
        // pursuer leaves the tail in range before its leader can fire.
        (ZObject Tank, ZObject Leader, List<ZObject> Screen, int X, int Y, double Until) movingScreen;

        bool ScreenTrailingRobot(ZObject victim, ZObject tank)
        {
            var leader = victim.Leader;
            if (leader == null || !CanPlanUnit(leader) || IsFortGuard(leader) ||
                leader.PathMode is not (WpMode.Move or WpMode.None) ||
                leader.PathMode == WpMode.Move && leader.Waypoints[0].refId >= 0 ||
                leader.WithinAttackRadius(tank) || ZAiGeometry.Distance(leader, tank) <
                    ZAiGeometry.Distance(victim, tank) + leader.AiTravelSpeed ||
                tank.PathMode != WpMode.Attack || sight.HasLimitedInformation ||
                tank.Waypoints[0].refId != victim.Id || !HasTransitPartner(leader, tank)) return false;
            const string counter = "Cover a squad crossing the pursuit line";
            var attack = new ZWaypoint { mode = WpMode.Attack, refId = tank.Id,
                x = tank.CenterX, y = tank.CenterY, attackTo = true };
            double dx = leader.CenterX - tank.CenterX, dy = leader.CenterY - tank.CenterY;
            double distance = Math.Max(1, Math.Sqrt(dx * dx + dy * dy));
            dx /= distance;
            dy /= distance;
            double side = 0;
            var screen = new List<ZObject>();
            foreach (var ally in units)
            {
                if (ally == leader || !ally.IsRobot || !ally.HasExplosives() || !CanPlanUnit(ally) ||
                    IsFortGuard(ally) || !ally.CanAttackObject(tank) || ally.Health <= tank.Damage ||
                    ally.PathMode is not (WpMode.Move or WpMode.None) ||
                    ally.PathMode == WpMode.Move && ally.Waypoints[0].refId >= 0 ||
                    ZAiGeometry.Distance(leader, ally) > tank.RangeTo(ally) ||
                    ZAiGeometry.Distance(ally, tank) > TransitClearance(ally, tank) + tank.RangeTo(ally) ||
                    !SafeShot(ally, tank) || world.EngageBarrierBetween(ally.CenterX, ally.CenterY, tank.CenterX, tank.CenterY) ||
                    !orders.SendFormationOrder(ally, attack, counter, validateOnly: true, objective: tank)) continue;
                screen.Add(ally);
                side += dx * (ally.CenterY - leader.CenterY) - dy * (ally.CenterX - leader.CenterX);
            }
            if (screen.Count < 2 || side == 0) return false;
            double arc = Math.Sign(side) * tank.RangeTo(leader) * 1.2;
            int x = leader.CenterX + (int)Math.Round(-dy * arc + dx * leader.WidthPix);
            int y = leader.CenterY + (int)Math.Round(dx * arc + dy * leader.WidthPix);

            x = (int)Math.Round(x / 16.0) * 16; y = (int)Math.Round(y / 16.0) * 16;
            if (!IsolationPointOnMap(x, y) || !Reachable(leader, x, y) || CutsTankScreen(leader, tank, x, y) ||
                ThreatAlongMove(leader, x, y, considerLethalRisk: true) is ZObject other && other != tank ||
                !orders.SendWithdrawal(leader, ZWaypoint.Move(x, y), true,
                    "Cross behind the screen against a pursuing tank", escapeConfirmed: true)) return false;
            foreach (var ally in screen)
                if (orders.SendFormationOrder(ally, attack, counter, objective: tank)) orders.Reserve(ally.Id);
            orders.Reserve(leader.Id);
            movingScreen = (tank, leader, screen, x, y, world.Time + 10);
            return true;
        }

        // A walking rocket or flame squad cannot fire. Break transit at contact, before
        // waiting for an impact or for the last squad to reach its assigned firing post.
        void PrepareRobotCounterfire()
        {
            if (EmergencyAtHome || !AfterOpening) return;
            foreach (var tank in enemies)
            {
                if (!IsTankThreat(tank) || tank.Stunned || !tank.CanAttack()) continue;
                if (tank == movingScreen.Tank && world.Time < movingScreen.Until &&
                    Alive(movingScreen.Leader) && movingScreen.Leader.PathMode == WpMode.Move &&
                    movingScreen.Leader.Waypoints[0].x == movingScreen.X &&
                    movingScreen.Leader.Waypoints[0].y == movingScreen.Y &&
                    movingScreen.Screen.Exists(a => Alive(a) && EngagingGroupTarget(a, tank)))
                {
                    orders.Reserve(movingScreen.Leader.Id);
                    foreach (var ally in movingScreen.Screen)
                        if (Alive(ally) && EngagingGroupTarget(ally, tank)) orders.Reserve(ally.Id);
                    continue;
                }
                var victim = tank.AttackObject;
                if (victim == null && !sight.HasLimitedInformation && tank.PathMode is WpMode.Attack or WpMode.Agro)
                    victim = world.Get(tank.Waypoints[0].refId);
                if (victim == null || !victim.IsRobot || victim.Owner != team || !Alive(victim) ||
                    ZAiGeometry.Distance(tank, victim) > TransitClearance(victim, tank) + (victim.IsMinion ? victim.WidthPix : 0) ||
                    RecedingFrom(victim, tank)) continue;
                if (!SeekArmorCover(victim, tank) && !ScreenTrailingRobot(victim, tank)) ReturnArmorFire(tank, victim, approaching: true);
            }
            foreach (var unit in units)
            {
                if (!unit.IsRobot || !CanPlanUnit(unit) || IsFortGuard(unit)) continue;
                if (unit.PathMode is not (WpMode.Attack or WpMode.Agro) ||
                    world.Get(unit.Waypoints[0].refId) is not ZObject tank || !IsTankThreat(tank) ||
                    !enemies.Contains(tank) || !RecedingFrom(unit, tank) || unit.WithinAttackRadius(tank) ||
                    !HasTransitPartner(unit, tank) ||
                    !OpenKitingLane(unit, tank) || !UnderActiveFire(unit) ||
                    HasFireSupport(unit, tank) || CommittedToCounterfire(unit) || unit.ToughReadyAt > world.Time ||
                    ZAiGeometry.Distance(unit, tank) > TransitClearance(unit, tank) + 64) continue;
                TryWideBypass(unit, tank, ZWaypoint.Move(unit.CenterX, unit.CenterY));
            }
        }

        void ReturnArmorFire(ZObject tank, ZObject attacked, bool approaching = false)
        {
            if (level != ZBotDifficulty.Zod || !world.UseAi2026TacticalGroups || !attacked.IsRobot ||
                !IsTankThreat(tank) || !enemies.Contains(tank) || !Alive(tank) ||
                !sight.CanSee(tank.CenterX, tank.CenterY)) return;
            double contact = Math.Max(0, ZAiGeometry.Distance(tank, attacked) - tank.RangeTo(attacked));
            foreach (var unit in units)
            {
                if (!unit.IsRobot || !Alive(unit) || unit.Stunned || unit.BehaviorDodging || IsFortGuard(unit) ||
                    ZAiGeometry.Distance(unit, attacked) > tank.RangeTo(unit) || !unit.CanAttackObject(tank)) continue;
                double gap = ZAiGeometry.Distance(unit, tank) - unit.RangeTo(tank);
                // Do not turn a verified escape into a chase before the squad can shoot.
                if (gap > 0 && TryGetActiveWithdrawal(unit, out var pursuer) && pursuer == tank) continue;
                if (gap > 0 && (!approaching || !HasTransitPartner(unit, tank) ||
                    gap > contact + Math.Min(64, unit.AiTravelSpeed * 3) ||
                    !(unit.HasExplosives() || unit.Type == "pyro") && unit != (attacked.Leader ?? attacked) ||
                    world.EngageBarrierBetween(unit.CenterX, unit.CenterY, tank.CenterX, tank.CenterY))) continue;
                if (EngagingGroupTarget(unit, tank))
                {
                    if (gap <= 0 || approaching) orders.Reserve(unit.Id);
                    continue;
                }
                if (unit.PathMode is not (WpMode.Move or WpMode.None) ||
                    unit.PathMode == WpMode.Move && unit.Waypoints[0].refId >= 0 ||
                    unit.AiWeaponWait > tuning.Tactics || !SafeShot(unit, tank) ||
                    unit.AttackObject != null && unit.WithinAttackRadius(unit.AttackObject)) continue;
                var volley = new ZWaypoint { mode = WpMode.Attack, refId = tank.Id,
                    x = tank.CenterX, y = tank.CenterY, attackTo = true };
                const string reason = "Return fire on the tank attacking nearby robots";
                if (!(approaching ? orders.SendFormationOrder(unit, volley, reason, objective: tank) :
                    orders.SendCombatReaction(unit, volley, reason, tank))) continue;
                activeWithdrawalMoves.Remove(unit);
                withdrawals.Remove(unit.Id);
                coveredRegroups.Remove(unit);
                orders.Reserve(unit.Id);
            }
        }

        // A staging or regroup order is not a commitment to fight. Check the actual path,
        // including the next approach of a moving tank, even when the endpoint is safe.
        void ReviewRobotTransit()
        {
            foreach (var unit in units)
            {
                if (!unit.IsRobot || unit.PathMode != WpMode.Move || unit.Waypoints[0].refId >= 0 ||
                    !CanPlanUnit(unit) || IsFortGuard(unit) ||
                    synchronizedAttacks.Exists(a => a.Lanes.Exists(l => l.Unit == unit && !l.Released)) ||
                    unit.AttackObject != null && unit.WithinAttackRadius(unit.AttackObject)) continue;
                var goal = unit.Waypoints[0];
                ZObject closest = null;
                double nearest = double.PositiveInfinity;
                foreach (var tank in enemies)
                {
                    if (!IsTankThreat(tank) || tank.Stunned || !tank.CanAttackObject(unit)) continue;
                    double gap = ZAiGeometry.Distance(unit, tank) - TransitClearance(unit, tank);
                    if (gap > 64 || gap >= nearest || unit.WithinAttackRadius(tank) ||
                        HasFireSupport(unit, tank) && IsClosingOn(unit, tank)) continue;
                    if (!HasTransitPartner(unit, tank) && !ExposedToArmor(unit, tank) ||
                        !CutsTankScreen(unit, tank, goal.x, goal.y)) continue;
                    closest = tank;
                    nearest = gap;
                }
                if (closest == null) continue;
                if (!TryWideBypass(unit, closest, goal) && nearest < 0 && !AlreadyRetreating(unit, closest))
                    TryRetreat(unit, closest, allowCover: false, anticipate: true, reduceExposure: true, urgentExit: true);
            }
        }

        // Use tank numbers only when the health-adjusted replacement cost agrees.
        bool pressArmorLead, rebuildArmor;
        double nextArmorBalanceReview;

        void ReviewArmorBalance()
        {
            if (!ProactiveCombat || EmergencyAtHome) { pressArmorLead = rebuildArmor = false; return; }
            if (world.Time < nextArmorBalanceReview) return;
            nextArmorBalanceReview = world.Time + Math.Max(.5, tuning.Tactics);
            int armor = 0;
            double power = 0;
            foreach (var foe in enemies)
                if (IsTankThreat(foe) && Alive(foe) && foe.CanAttack())
                {
                    armor--;
                    power -= MobileBuildValue(foe) * foe.Health / Math.Max(1, foe.MaxHealth);
                }
            foreach (var ally in allies)
                if (IsTankThreat(ally) && Alive(ally) && ally.CanAttack())
                {
                    armor++;
                    power += MobileBuildValue(ally) * ally.Health / Math.Max(1, ally.MaxHealth);
                }
            pressArmorLead = armor > 0 && power > 0;
            rebuildArmor = armor < 0 && power < 0;
        }

        bool CanRestoreArmor(ZObject unit, ZObject flag) => rebuildArmor && unit.IsRobot &&
            flag.LinkedObjects.Exists(site => site.Type == "vehicle_factory" && !site.Destroyed);

        bool ExposedFlagRoute(ZObject unit, ZObject flag)
        {
            if (!rebuildArmor || !unit.IsRobot || !recentApproachRetreats.TryGetValue(unit.Id, out var previous) ||
                previous.Until <= world.Time || ClosingOnProductionFlag(unit)) return false;
            foreach (var tank in enemies)
            {
                if (tank.Id != previous.Threat || !IsTankThreat(tank) || tank.Stunned || !tank.CanAttackObject(unit) ||
                    tank.WithinAttackRadius(unit) || unit.WithinAttackRadius(tank) ||
                    ZAiGeometry.Distance(unit, tank) > TransitClearance(unit, tank) +
                        unit.AiTravelSpeed * ZConst.ROAD_SPEED * CounterattackHorizon ||
                    HasFireSupport(unit, tank) || !CutsTankScreen(unit, tank, flag.CenterX, flag.CenterY, CounterattackHorizon) ||
                    Engagement(unit, tank) >= 1) continue;
                return true;
            }
            return false;
        }

        bool CanPressDuel(ZObject unit, ZObject enemy, double fire)
        {
            if (!pressArmorLead || !IsTankThreat(unit) || fire > CounterattackHorizon) return false;
            if (enemy.IsRobot)
            {
                if (enemy.Health > unit.Damage || enemy.HasExplosives() || OtherFireCovers(unit, enemy)) return false;
                // Check the whole squad at our firing position, including the time the shell is in flight.
                var (x, y) = unit.WithinAttackRadius(enemy) ? (unit.CenterX, unit.CenterY) : FiringApproach(unit, enemy);
                double impact = fire + (unit.DamageIsMissile ? unit.RangeTo(enemy) / Math.Max(1.0, unit.MissileSpeed) : 0);
                if (CanReply(enemy)) return false;
                foreach (var member in enemy.Minions)
                    if (CanReply(member)) return false;
                return true;

                bool CanReply(ZObject robot) => Alive(robot) && robot.CanAttackObject(unit) &&
                    TimeToThreatenPosition(robot, unit, x, y, impact) <= impact;
            }
            if (!IsTankThreat(enemy)) return false;
            foreach (var ally in allies)
                if (ally != unit && ally.AttackObject == enemy && ProvidesFireSupport(ally, unit, enemy) &&
                    Math.Abs(TimeToFire(ally, enemy, CounterattackHorizon) - fire) <= 3) return true;
            return false;
        }


        // A tank can single out a follower while its leader is occupied by a screen.
        void ReviewHuntedSquads()
        {
            if (level != ZBotDifficulty.Zod || EmergencyAtHome || !world.UseAi2026TacticalGroups ||
                !world.UseAi2026ObservedApproaches) return;
            foreach (var tank in enemies)
            {
                if (!IsTankThreat(tank) || !tank.CanAttack() || tank.Stunned) continue;
                closingArmor.TryGetValue(tank, out var target);
                var victim = tank.AttackObject ?? target;
                if (victim == null || !victim.IsRobot || victim.Owner != team || !Alive(victim)) continue;
                if (victim != target && !tank.WithinAttackRadius(victim) && !ObservedClosingMotion(victim, tank)) continue;
                var leader = victim.Leader ?? victim;
                if (!CanPlanUnit(leader) || !leader.CanMove || IsFortGuard(leader) ||
                    ClosingOnProductionFlag(leader) || leader.PathMode == WpMode.EnterFort ||
                    leader.PathMode == WpMode.Enter && world.Get(leader.Waypoints[0].refId)?.Type != "gatling" ||
                    leader.WithinAttackRadius(tank) || HasFireSupport(leader, tank)) continue;
                // Keep the existing screen and withdrawal sequence when armor can intervene.
                int covering = 0;
                foreach (var ally in units)
                    if (IsTankThreat(ally) && !ally.Stunned && !IsFortGuard(ally) && !WithdrawalInProgress(ally) &&
                        (SalvageOrder(ally, tank, WpMode.Attack) || ally.PathMode == WpMode.Move &&
                            (ally.AttackObject == null || ally.AttackObject == tank)) &&
                        ally.CanAttackObject(tank) && TimeToFire(ally, tank, CounterattackHorizon) <= CounterattackHorizon &&
                        ++covering == 2) break;
                if (covering >= 2 || covering > 0 && leader.HasExplosives()) continue;
                if (TryGetActiveWithdrawal(leader, out var threat) && threat == tank)
                {
                    orders.Reserve(leader.Id);
                    continue;
                }
                if (!ExposedToArmor(victim, tank) && !ExposedToArmor(leader, tank)) continue;
                double incoming = TimeToFire(tank, victim, tuning.FightHorizon);
                if (double.IsFinite(incoming) && (leader.Minions.Exists(member => Alive(member) &&
                    member.CanAttackObject(tank) && TimeToFire(member, tank, tuning.FightHorizon) <= incoming) ||
                    allies.Exists(ally => IsTankThreat(ally) && ProvidesFireSupport(ally, leader, tank) &&
                        (ally.AttackObject == tank || ally.Dx * (tank.CenterX - ally.CenterX) +
                            ally.Dy * (tank.CenterY - ally.CenterY) > 0) &&
                        (TimeToFire(ally, tank, tuning.FightHorizon) <= incoming + tank.ReloadSeconds ||
                            !tank.WithinAttackRadius(victim) && ZAiGeometry.Distance(ally, tank) <= TransitClearance(victim, tank) + 64)))) continue;
                if (SeekArmorCover(victim, tank) ||
                    TryWideBypass(leader, tank, ZWaypoint.Move(leader.CenterX, leader.CenterY)) ||
                    TryRetreat(leader, tank, allowCover: true, anticipate: true, reduceExposure: true, urgentExit: true))
                    orders.Reserve(leader.Id);
            }
        }

        bool ExposedToArmor(ZObject unit, ZObject tank) =>
            level == ZBotDifficulty.Zod && world.UseAi2026TacticalGroups && unit.IsRobot && !IsFortGuard(unit) &&
            IsTankThreat(tank) && !tank.Stunned && tank.CanAttackObject(unit) && !unit.WithinAttackRadius(tank) &&
            ZAiGeometry.Distance(unit, tank) <= TransitClearance(unit, tank) + 64 &&
            !HasFireSupport(unit, tank) && TimeToFire(tank, unit, tuning.FightHorizon) <
                TimeToFire(unit, tank, tuning.FightHorizon);

        static double TransitClearance(ZObject unit, ZObject tank)
        {
            int range = tank.RangeTo(unit);
            return range + Math.Max(range * .5, tank.DamageRadius + unit.WidthPix);
        }

        bool CutsTankScreen(ZObject unit, ZObject tank, int x, int y, double horizon = double.PositiveInfinity)
        {
            var path = ObjectiveRoute(unit, x, y);
            if (path == null) return true;
            double radius = TransitClearance(unit, tank);
            double start = ZAiGeometry.Distance(unit, tank);
            double vx = 0, vy = 0;
            if (tank.IsMoving && contacts.TryGetValue(tank.Id, out var motion))
            {
                vx = Math.Clamp(motion.Vx, -32, 32);
                vy = Math.Clamp(motion.Vy, -32, 32);
            }
            double ax = unit.CenterX - tank.CenterX, ay = unit.CenterY - tank.CenterY;
            double priorTime = 0;
            foreach (var p in path)
            {
                double prediction = Math.Min(2, p.Time);
                double bx = p.X - tank.CenterX - vx * prediction, by = p.Y - tank.CenterY - vy * prediction;
                double dx = bx - ax, dy = by - ay;
                double t = Math.Clamp(-(ax * dx + ay * dy) / Math.Max(1, dx * dx + dy * dy), 0, 1);
                bool ends = p.Time > horizon;
                if (ends) t = Math.Min(t, (horizon - priorTime) / (p.Time - priorTime));
                double limit = Math.Min(radius, start - 2);
                if (SquaredDistance(ax + dx * t, ay + dy * t, 0, 0) < limit * limit) return true;
                if (ends) return false;
                priorTime = p.Time;
                ax = bx;
                ay = by;
            }
            return ax * ax + ay * ay < radius * radius && ax * ax + ay * ay < (start + 32) * (start + 32);
        }

        bool TryWideBypass(ZObject unit, ZObject tank, ZWaypoint goal)
        {
            double dx = unit.CenterX - tank.CenterX, dy = unit.CenterY - tank.CenterY;
            double distance = Math.Max(1, Math.Sqrt(dx * dx + dy * dy));
            dx /= distance;
            dy /= distance;
            double radius = TransitClearance(unit, tank) + 32;
            double best = double.PositiveInfinity;
            var post = default(ZWaypoint);
            for (int side = -2; side <= 2; side++)
            {
                double arc = side * .48;
                int x = tank.CenterX + (int)(radius * (dx - dy * arc));
                int y = tank.CenterY + (int)(radius * (dy + dx * arc));
                if (!IsolationPointOnMap(x, y) || ZAiGeometry.DistanceSquared(unit, x, y) < 32 * 32 ||
                    side == 0 && distance > radius || !Reachable(unit, x, y)) continue;
                double travel = SalvageTravel(unit, x, y, before: GroupAttackHorizon);
                if (!double.IsFinite(travel)) continue;
                double score = travel + Math.Sqrt(SquaredDistance(x, y, goal.x, goal.y)) / Math.Max(1, unit.AiTravelSpeed);
                if (score >= best || CutsTankScreen(unit, tank, x, y) ||
                    ThreatAlongMove(unit, x, y, considerLethalRisk: true) is ZObject other && other != tank ||
                    ObjectivePathDamage(unit, x, y, travel, out var source) > 0 && source != tank) continue;
                best = score;
                post = ZWaypoint.Move(x, y);
            }
            if (!double.IsFinite(best) || !orders.SendWithdrawal(unit, post, true,
                "Keep a wide berth around armor in transit", escapeConfirmed: true)) return false;
            TrackWithdrawalMove(unit, tank);
            return true;
        }

        void ReviewUnsupportedRobotAdvances()
        {
            foreach (var unit in units)
            {
                // React earlier to converging armor on separate bearings. Leave a single front
                // to the normal withdrawal planner so a safe capture is not interrupted.
                if (AfterOpening && world.UseAi2026ObservedApproaches && unit.IsRobot && !unit.HasExplosives() &&
                    unit.Minions.Count > 0 && CanPlanUnit(unit) && !IsFortGuard(unit) && !WithdrawalInProgress(unit) &&
                    unit.PathMode is WpMode.Move or WpMode.Enter && !ClosingOnProductionFlag(unit) &&
                    (unit.PathMode != WpMode.Enter || world.Get(unit.Waypoints[0].refId) is ZObject seat &&
                        BoardEta(unit, seat, hostile: false, before: 3) >= 3))
                {
                    foreach (var tank in enemies)
                    {
                        if (!IsTankThreat(tank) || tank.Stunned || !tank.CanAttackObject(unit) || !IsClosingOn(unit, tank) ||
                            ZAiGeometry.Distance(unit, tank) > tank.RangeTo(unit) + 2 * FormationRadius ||
                            tank.WithinAttackRadius(unit) || HasFireSupport(unit, tank) ||
                            (unit.Waypoints[0].x - unit.CenterX) * (tank.CenterX - unit.CenterX) +
                            (unit.Waypoints[0].y - unit.CenterY) * (tank.CenterY - unit.CenterY) <= 0 ||
                            !enemies.Exists(other => other != tank && !other.Stunned && IsTankThreat(other) && other.CanAttackObject(unit) &&
                                ZAiGeometry.Distance(other, unit) < other.RangeTo(unit) + FormationRadius &&
                                (tank.CenterX - unit.CenterX) * (other.CenterX - unit.CenterX) +
                                (tank.CenterY - unit.CenterY) * (other.CenterY - unit.CenterY) <
                                .5 * ZAiGeometry.Distance(unit, tank) * ZAiGeometry.Distance(unit, other))) continue;
                        if (TryRetreat(unit, tank, allowCover: false, anticipate: true, reduceExposure: true, urgentExit: true)) break;
                    }
                }
                if (!unit.IsRobot || !CanPlanUnit(unit) || unit.PathMode != WpMode.Attack ||
                    world.Get(unit.Waypoints[0].refId) is not { IsRobot: true } enemy ||
                    !enemies.Contains(enemy) || enemy.RangeTo(unit) <= unit.RangeTo(enemy) ||
                    unit.WithinAttackRadius(enemy) || enemy.WithinAttackRadius(unit) ||
                    ZAiGeometry.Distance(unit, enemy) > enemy.RangeTo(unit) + FormationRadius ||
                    UnderActiveFire(unit) || IsFortGuard(unit) || InEngagedFormation(unit)) continue;
                var target = enemy.Leader ?? enemy;
                if (target.Minions.Count < unit.Minions.Count ||
                    ExpectedCombatFirepower(unit, target) * (1 + unit.Minions.Count) >=
                    ExpectedCombatFirepower(target, unit) * (1 + target.Minions.Count)) continue;
                ZObject trailing = null;
                bool supported = false;
                double first = GroupShot(unit, enemy);
                foreach (var ally in units)
                {
                    if (!ProvidesFireSupport(ally, unit, enemy)) continue;
                    if (ally.WithinAttackRadius(enemy)) { supported = true; break; }
                    if (!CloseFormationMembers(unit, ally) || WithdrawalInProgress(ally)) continue;
                    double second = GroupShot(ally, enemy);
                    if (GroupCanFight(unit, first, ally, second, enemy)) { supported = true; break; }
                    if ((!double.IsFinite(first) || second > first) && AvailableGroupShooter(ally, enemy) &&
                        ZAiGeometry.Distance(ally, enemy) > ZAiGeometry.Distance(unit, enemy)) trailing = ally;
                }
                if (trailing == null || supported) continue;
                int x = (unit.CenterX + trailing.CenterX) / 2, y = (unit.CenterY + trailing.CenterY) / 2;
                double travel = SalvageTravel(unit, x, y);
                if (ZAiGeometry.DistanceSquared(unit, x, y) < 16 * 16 || !double.IsFinite(travel) ||
                    !CanStageWithCover(unit, x, y, travel)) continue;
                formationOrders.Clear();
                formationOrders.Add((unit, ZWaypoint.Move(x, y)));
                formationOrders.Add((trailing, ZWaypoint.Move(x, y)));
                SendFormationOrders("Regroup before entering superior robot range", objective: enemy);
            }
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
                        !sight.CanSee(flag.CenterX, flag.CenterY, false) || InWithdrawalArea(candidate, flag.CenterX, flag.CenterY)) continue;
                    if (!CanReachTerritory(candidate, flag, flag.CenterX, flag.CenterY, out double eta) ||
                        eta >= fortResponseDeadline) continue;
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
            int bestTerritory = int.MaxValue;
            foreach (var unit in units)
            {
                if (unit == lead || groupMembers.Contains(unit.Id) || !AvailableGroupShooter(unit, target) ||
                    ZAiGeometry.DistanceSquared(unit, lead.CenterX, lead.CenterY) > 320L * 320 ||
                    ZAiGeometry.Distance(unit, target) > unit.RangeTo(target) + 140) continue;
                double shot = GroupShot(unit, target);
                if (!double.IsFinite(shot) || Math.Abs(shot - leadShot) > 3) continue;
                int territory = level == ZBotDifficulty.Zod ? 0 : TerritorySteps(unit, target);
                double score = ExpectedCombatFirepower(unit, target) / (1 + shot) *
                    Math.Sqrt(unit.Health / (double)Math.Max(1, unit.MaxHealth));
                if (territory > bestTerritory || territory == bestTerritory &&
                    (score < bestScore || score == bestScore && best != null && unit.Id > best.Id)) continue;
                best = unit;
                bestScore = score;
                bestTerritory = territory;
            }
            return best;
        }

        bool AvailableGroupShooter(ZObject unit, ZObject target, bool retarget = false) =>
            Alive(unit) && unit.Owner == team && !unit.Stunned && !unit.BehaviorDodging &&
            !(unit.HoldPosition && LethalGunApproach(unit, target)) &&
            !IsFortGuard(unit) && unit != sortieCrew && unit != diversionUnit && unit != bridgeShooter &&
            !orders.IsReserved(unit.Id) && unit.CanOverwriteWP() && !HasMissionOtherThanCombat(unit) &&
            !ClosingOnProductionFlag(unit) && !WithdrawalInProgress(unit) &&
            (!IsFrontCover(unit) || unit.AttackObject == target && unit.WithinAttackRadius(target)) &&
            !HoldingSalvageOrder(unit) && (unit.AttackObject == null || unit.AttackObject == target || retarget) &&
            unit.CanAttackObject(target) && SafeShot(unit, target);

        double GroupShot(ZObject unit, ZObject target)
        {
            if (!unit.CanAttackObject(target) || !SafeShot(unit, target)) return double.PositiveInfinity;
            double horizon = level == ZBotDifficulty.Zod ? GroupAttackHorizon : level == ZBotDifficulty.Alright ? 3 : 6;
            double shot = TimeToFire(unit, target, horizon);
            if (shot >= horizon) return double.PositiveInfinity;
            var (x, y) = unit.WithinAttackRadius(target) ? (unit.CenterX, unit.CenterY) : FiringApproach(unit, target);
            if (!CanReachTerritory(unit, target, x, y, out double travel) || travel >= horizon)
                return double.PositiveInfinity;
            shot = Math.Max(shot, travel);
            if (world.EngageBarrierBetween(x, y, target.CenterX, target.CenterY) ||
                unit.LosActive && !world.Sight.ClearFrom(x, y, world.Sight.ExemptOf(unit), target) ||
                ObjectivePathDamage(unit, x, y, shot + .5) >= unit.Health * .7 ||
                ExposedCrateOnLeg(unit, x, y, shot + .5) != null) return double.PositiveInfinity;
            return shot;
        }

        bool GroupCanFight(ZObject lead, double first, ZObject helper, double second, ZObject target,
            ZObject extra = null, double third = 0, double minimumBalance = 1.15)
        {
            if (!double.IsFinite(first) || !double.IsFinite(second) || !double.IsFinite(third)) return false;
            double latest = Math.Max(first, Math.Max(second, third));
            double earliest = extra == null ? Math.Min(first, second) : Math.Min(first, Math.Min(second, third));
            if (latest - earliest > 3) return false;
            if (world.UseAi2026GroupOpportunities && minimumBalance <= 1.15)
            {
                var (leadX, leadY) = lead.WithinAttackRadius(target) ? (lead.CenterX, lead.CenterY) : FiringApproach(lead, target);
                var (helpX, helpY) = helper.WithinAttackRadius(target) ? (helper.CenterX, helper.CenterY) : FiringApproach(helper, target);
                return GroupOpportunityCanFight(lead, helper, extra, target, leadX, leadY, helpX, helpY,
                    target.CenterX, target.CenterY, Math.Min(3, latest + 1), minimumBalance);
            }
            if (target.WithinAttackRadius(lead) && latest >= TimeBeforeNeutralized(lead, target)) return false;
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

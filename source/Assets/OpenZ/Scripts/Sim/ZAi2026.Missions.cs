using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace OpenZ.Sim
{
    internal sealed partial class ZAi2026
    {
        const double AvailabilityInterval = 5;
        internal const double AssignmentRetryInterval = 4;
        const double UnassignedReservationGrace = 1;
        const int FormationRadius = 100;
        const int FormationSeparationRadius = 150;
        const int FormationThreatRadius = 200;
        internal const int MaxGroupUnits = 4;
        sealed class NearbyFormation
        {
            internal string Id;
            internal ZObject Threat, Objective;
            internal readonly List<ZObject> Members = new();
            internal readonly List<ZObject> NearbyThreats = new();
            internal bool CollectiveWithdrawalBlocked;
            internal double NextOpportunityReview;
            internal ZObject CombatTarget;
            internal bool CombatStarted;
            internal double CommittedUntil, CombatQuietAt;
        }

        readonly List<NearbyFormation> nearbyFormations = new();
        readonly Dictionary<ZObject, NearbyFormation> formationOf = new();
        readonly List<ZObject> unlinkedFormationMembers = new();
        readonly List<ZObject> connectedFormationMembers = new();
        readonly List<ZObject> divertedFormationMembers = new();
        readonly List<ZObject> expiredFormationDiversions = new();
        readonly List<ZObject> formationActors = new();
        readonly List<(ZObject Unit, ZWaypoint Order)> formationOrders = new();
        readonly List<int> formationThreats = new();
        readonly Dictionary<ZObject, ZObject> formationInterceptors = new();
        readonly Dictionary<ZObject, ZWaypoint> formationDetachedOrders = new();
        readonly Dictionary<ZObject, (ZObject Target, ZWaypoint Move)> formationReloads = new();
        bool formationsReviewed;
        readonly Dictionary<ZObject, bool> confirmedDefense = new();
        readonly List<ZObject> nearbyMissionGroup = new();
        readonly HashSet<int> groupedMissionUnits = new();
        readonly Dictionary<ZObject, double> nextIdleAssignment = new();
        readonly Dictionary<ZObject, int> stagingPasses = new();
        readonly List<ZObject> departedIdleUnits = new();
        readonly List<(ZObject Target, int Borders, double Travel)> availableObjectives = new();
        readonly Dictionary<ZObject, (string Reason, ZObject Objective, double Until)> routeHolds = new();
        double nextAvailabilityReview = AvailabilityInterval;

        bool DetachedFromFormation(ZObject unit) => unit == armorSupport.Shooter ||
            unit == armorSupport.Anchor || formationInterceptors.ContainsKey(unit) ||
            formationDetachedOrders.TryGetValue(unit, out var independentOrder) && unit.Waypoints.Count != 0 && MaintainsDefense(unit, independentOrder) ||
            IsFortGuard(unit) || unit == sortieCrew ||
            HasMissionOtherThanCombat(unit) && (!world.UseAi2026FormationCommitment || !unit.BehaviorDodging) ||
            HoldingSalvageOrder(unit) || HoldingFront(unit) ||
            ScreenCovers(unit) || HoldingExit(unit) || unit.Waypoints.Count != 0 &&
            world.Get(unit.Waypoints[0].refId)?.Type == "flag";

        bool CanJoinNearbyFormation(ZObject unit) => Alive(unit) && unit.Owner == team && unit.IsMobile &&
            !unit.IsMinion && !DetachedFromFormation(unit);

        bool IsFortGuard(ZObject unit) => unit != null && (unit == fortReserve || orders.IsGuardingFort(unit));

        bool CloseFormationMembers(ZObject first, ZObject second) =>
            ZAiGeometry.DistanceSquared(first, second.CenterX, second.CenterY) <= FormationRadius * FormationRadius &&
            !world.EngageBarrierBetween(first.CenterX, first.CenterY, second.CenterX, second.CenterY);

        bool IsFormationFollower(ZObject unit)
        {
            if (!world.UseAi2026TacticalGroups || InitialRush || !formationOf.TryGetValue(unit, out var group) ||
                group.Threat != null || DetachedFromFormation(unit)) return false;
            foreach (var member in group.Members)
                if (member != unit && CanJoinNearbyFormation(member) && !member.Stunned &&
                    (member.UncoordinatedAiTravelSpeed < unit.UncoordinatedAiTravelSpeed ||
                     member.UncoordinatedAiTravelSpeed == unit.UncoordinatedAiTravelSpeed && member.Id < unit.Id))
                    return true;
            return false;
        }

        void PlanNearbyFormations()
        {
            RefreshNearbyFormations();
            foreach (var formation in nearbyFormations) PlanFormationOrders(formation);
        }

        void RefreshNearbyFormations()
        {
            if (formationsReviewed) return;
            formationsReviewed = true;
            foreach (var unit in formationOf.Keys) unit.AiFormationSpeedLimit = double.PositiveInfinity;
            if (InitialRush || !world.UseAi2026TacticalGroups) return;
            ExpireFormationDiversions();
            for (int i = nearbyFormations.Count - 1; i >= 0; i--)
                if (!RefreshFormationMembership(nearbyFormations[i])) nearbyFormations.RemoveAt(i);

            for (int i = 0; i < units.Count; i++)
            {
                var first = units[i];
                if (!CanJoinNearbyFormation(first)) continue;
                for (int j = i + 1; j < units.Count; j++)
                {
                    var second = units[j];
                    formationOf.TryGetValue(first, out var group);
                    formationOf.TryGetValue(second, out var other);
                    if (group != null && group == other || !CloseFormationMembers(first, second) || !CanJoinNearbyFormation(second)) continue;
                    if (group == null && other == null)
                    {
                        group = new NearbyFormation { Id = world.AllocateAiDecisionGroupId() };
                        nearbyFormations.Add(group);
                        AddFormationMember(first, group);
                        AddFormationMember(second, group);
                    }
                    else if (group == null)
                    {
                        if (other.Members.Count < MaxGroupUnits) AddFormationMember(first, other);
                    }
                    else if (other == null)
                    {
                        if (group.Members.Count < MaxGroupUnits) AddFormationMember(second, group);
                    }
                    else
                    {
                        if (group.Members.Count + other.Members.Count > MaxGroupUnits) continue;
                        if (IsCommittedFormation(other))
                        {
                            if (IsCommittedFormation(group)) continue;
                            (group, other) = (other, group);
                        }
                        foreach (var member in other.Members) AddFormationMember(member, group);
                        nearbyFormations.Remove(other);
                    }
                }
            }

            foreach (var formation in nearbyFormations)
            {
                RefreshFormationPace(formation);
                formation.NearbyThreats.Clear();
                formation.CollectiveWithdrawalBlocked = false;
                foreach (var enemy in enemies)
                {
                    if (!Alive(enemy) || !enemy.IsUnit || enemy.Stunned) continue;
                    foreach (var member in formation.Members)
                    {
                        if (DetachedFromFormation(member) || !enemy.CanAttackObject(member) ||
                            ZAiGeometry.DistanceSquared(enemy, member.CenterX, member.CenterY) > FormationThreatRadius * FormationThreatRadius ||
                            !enemy.WithinAttackRadius(member) && !IsClosingOn(member, enemy) ||
                            !double.IsFinite(TimeToThreatenPosition(enemy, member, member.CenterX, member.CenterY,
                                Math.Max(tuning.FightHorizon, FormationThreatRadius / Math.Max(1, enemy.AiTravelSpeed))))) continue;
                        formation.NearbyThreats.Add(enemy);
                        break;
                    }
                }
            }
        }

        void AddFormationMember(ZObject unit, NearbyFormation group)
        {
            group.Members.Add(unit);
            formationOf[unit] = group;
        }

        void ExpireFormationDiversions()
        {
            foreach (var (member, reload) in formationReloads)
                if (!Alive(member) || !Alive(reload.Target) || member.Owner != team ||
                    !formationOf.ContainsKey(member) || !MaintainsDefense(member, reload.Move))
                    expiredFormationDiversions.Add(member);
            foreach (var member in expiredFormationDiversions) formationReloads.Remove(member);
            expiredFormationDiversions.Clear();
            foreach (var diversion in formationInterceptors)
                if (!Alive(diversion.Key) || diversion.Key.Owner != team || diversion.Key.IsMinion ||
                    !Alive(diversion.Value) || !EngagingGroupTarget(diversion.Key, diversion.Value))
                    expiredFormationDiversions.Add(diversion.Key);
            foreach (var unit in expiredFormationDiversions) formationInterceptors.Remove(unit);
            expiredFormationDiversions.Clear();
            foreach (var diversion in formationDetachedOrders)
                if (!Alive(diversion.Key) || diversion.Key.Owner != team || diversion.Key.IsMinion ||
                    diversion.Key.Waypoints.Count == 0 || !MaintainsDefense(diversion.Key, diversion.Value))
                    expiredFormationDiversions.Add(diversion.Key);
            foreach (var unit in expiredFormationDiversions) formationDetachedOrders.Remove(unit);
            expiredFormationDiversions.Clear();
        }

        static bool WithinFormationSeparation(ZObject first, ZObject second) =>
            ZAiGeometry.DistanceSquared(first, second.CenterX, second.CenterY) <=
            FormationSeparationRadius * FormationSeparationRadius;

        bool RefreshFormationMembership(NearbyFormation formation)
        {
            ReviewFormationCommitment(formation);
            // A dodge or a reload can open a gap. Keep fire support only while the same
            // live fight is reachable, never just because the commitment timer is running.
            foreach (var member in formation.Members)
            {
                formationOf.Remove(member);
                if (!Alive(member) || member.Owner != team || !member.IsMobile || member.IsMinion || IsFortGuard(member)) continue;
                if (DetachedFromFormation(member)) divertedFormationMembers.Add(member);
                else unlinkedFormationMembers.Add(member);
            }
            formation.Members.Clear();
            bool kept = false;
            while (unlinkedFormationMembers.Count != 0)
            {
                connectedFormationMembers.Clear();
                connectedFormationMembers.Add(unlinkedFormationMembers[0]);
                unlinkedFormationMembers.RemoveAt(0);
                // A formation stays together along chains of active members within the separation radius.
                for (int i = 0; i < connectedFormationMembers.Count; i++)
                {
                    var member = connectedFormationMembers[i];
                    for (int j = 0; j < unlinkedFormationMembers.Count;)
                    {
                        var peer = unlinkedFormationMembers[j];
                        if (!WithinFormationSeparation(member, peer) &&
                            !(formation.CombatStarted && Alive(formation.CombatTarget) &&
                            CanSupport(member) && CanSupport(peer)))
                        {
                            j++;
                            continue;
                        }
                        connectedFormationMembers.Add(peer);
                        unlinkedFormationMembers.RemoveAt(j);
                    }
                }

                int activeCount = connectedFormationMembers.Count;
                for (int j = 0; j < divertedFormationMembers.Count;)
                {
                    var diverted = divertedFormationMembers[j];
                    int i = 0;
                    while (i < activeCount && !WithinFormationSeparation(diverted, connectedFormationMembers[i])) i++;
                    if (i == activeCount)
                    {
                        j++;
                        continue;
                    }
                    connectedFormationMembers.Add(diverted);
                    divertedFormationMembers.RemoveAt(j);
                }
                if (connectedFormationMembers.Count < 2) continue;
                var group = kept ? new NearbyFormation { Id = world.AllocateAiDecisionGroupId() } : formation;
                if (kept) nearbyFormations.Add(group);
                foreach (var member in connectedFormationMembers) AddFormationMember(member, group);
                kept = true;
            }
            connectedFormationMembers.Clear();
            divertedFormationMembers.Clear();
            return kept;

            bool CanSupport(ZObject unit) => unit.CanAttackObject(formation.CombatTarget) &&
                (unit.WithinAttackRadius(formation.CombatTarget) ||
                TimeToFire(unit, formation.CombatTarget, GroupAttackHorizon) <= GroupAttackHorizon);
        }

        void RefreshFormationPace(NearbyFormation formation)
        {
            double pace = double.PositiveInfinity;
            int activeMembers = 0;
            foreach (var member in formation.Members)
            {
                if (DetachedFromFormation(member) || formationReloads.ContainsKey(member)) continue;
                activeMembers++;
                double natural = member.UncoordinatedAiTravelSpeed;
                if (!member.Stunned && natural > 0) pace = Math.Min(pace, natural);
            }
            if (activeMembers < 2) pace = double.PositiveInfinity;
            foreach (var member in formation.Members)
                member.AiFormationSpeedLimit = DetachedFromFormation(member) || formationReloads.ContainsKey(member) ? double.PositiveInfinity : pace;
        }

        // A rally is not an assault. Leave one tile for path alignment and evasive movement
        // when approaching a visible battery, without blocking a move away from its fire.
        ZObject ExposedRallyPost(ZObject unit, int x, int y)
        {
            if (level != ZBotDifficulty.Zod) return null;
            foreach (var gun in enemies)
            {
                if (gun.Kind != ZKind.Cannon || gun.Stunned || !Alive(gun) || !gun.CanAttackObject(unit)) continue;
                int radius = gun.RangeTo(unit) + 16;
                long gap = ZAiGeometry.DistanceSquared(gun, x, y);
                if (gap > (long)radius * radius ||
                    gap >= ZAiGeometry.DistanceSquared(gun, unit.CenterX, unit.CenterY)) continue;
                if (!world.EngageBarrierBetween(gun.CenterX, gun.CenterY, x, y) &&
                    (!gun.LosActive || world.Sight.Clear(gun.CenterX, gun.CenterY, world.Sight.ExemptOf(gun), x, y, 0)))
                    return gun;
            }
            return null;
        }

        // A formation offset or an independent rally can enter armor contact before support arrives.
        // Waiting for a pair only makes sense if another serviceable tank can reach this front.
        bool HasReliefPartner(ZObject unit)
        {
            if (unit.Health * 4 <= unit.MaxHealth) return false;
            foreach (var ally in units)
            {
                if (ally == unit || !IsTankThreat(ally) || !ally.CanMove || ally.Stunned || IsFortGuard(ally) ||
                    ally.Health * 4 <= ally.MaxHealth || HasMissionOtherThanCombat(ally)) continue;
                double reach = ally.AttackRadius + ally.AiTravelSpeed * SupportHorizon;
                if (ZAiGeometry.DistanceSquared(ally, unit.CenterX, unit.CenterY) <= reach * reach) return true;
            }
            return false;
        }

        bool ArrivesBeforeArmorSupport(ZObject member, ZObject lead, int x, int y, double travel)
        {
            if (level < ZBotDifficulty.Skilled || !IsTankThreat(member) || lead != null && member.MoveSpeed <= lead.MoveSpeed) return false;
            bool solo = lead == null && level == ZBotDifficulty.Zod && !sight.HasLimitedInformation && HasReliefPartner(member);
            double exposure = solo ? Math.Min(SupportHorizon, travel + member.AttackSpeed + HalfTurnTime(member)) : 0;
            foreach (var enemy in enemies)
            {
                if (!IsTankThreat(enemy) || enemy.Stunned || !enemy.CanAttackObject(member) ||
                    enemy.WithinAttackRadius(member)) continue;
                // A lone advance can bring two mobile guns to bear before the advancing tank can fire and turn back.
                if (solo &&
                    ZAiGeometry.DistanceSquared(enemy, x, y) < ZAiGeometry.DistanceSquared(enemy, member.CenterX, member.CenterY) &&
                    AdditionalArmorNear(enemy) && TimeToThreatenPosition(enemy, member, x, y, exposure) <= exposure &&
                    enemies.Exists(other => other != enemy && IsTankThreat(other) && !other.Stunned &&
                        other.CanAttackObject(member) && TimeToThreatenPosition(other, member, x, y, exposure) <= exposure) &&
                    !HasTimelyFireCover(member, enemy, travel)) return true;
                double reach = enemy.RangeTo(member) + ContactLeadDistance(member, enemy);
                if (ZAiGeometry.DistanceSquared(enemy, x, y) > reach * reach ||
                    ZAiGeometry.DistanceSquared(enemy, member.CenterX, member.CenterY) <= reach * reach ||
                    world.EngageBarrierBetween(x, y, enemy.CenterX, enemy.CenterY) ||
                    ZAiCombat.Exchange(member, enemy, true) >= tuning.HoldRatio) continue;
                if ((lead == null ? AdditionalArmorNear(enemy) :
                        !lead.CanAttackObject(enemy) || TimeToFire(lead, enemy, travel + tuning.Tactics) > travel + tuning.Tactics) &&
                    !units.Exists(ally => ally != member && IsTankThreat(ally) && !ally.Stunned &&
                        !WithdrawalInProgress(ally) && ally.CanAttackObject(enemy) && !HasMissionOtherThanCombat(ally) &&
                        ZAiGeometry.DistanceSquared(ally, x, y) <= ally.RangeTo(enemy) * ally.RangeTo(enemy) &&
                        ZAiGeometry.Distance(ally, enemy) < ZAiGeometry.Distance(member, enemy)) &&
                    !HasTimelyFireCover(member, enemy, travel)) return true;
            }
            return false;
        }

        bool AllowFormationDiversion(ZObject unit, ZWaypoint waypoint, ZObject objective, bool fortEmergency, bool suicide)
        {
            if (!world.UseAi2026TacticalGroups || InitialRush || !formationOf.TryGetValue(unit, out var group) ||
                DetachedFromFormation(unit)) return true;
            bool committed = IsCommittedFormation(group);
            if (!committed && group.NearbyThreats.Count == 0) return true;
            var target = objective ?? world.Get(waypoint.refId);
            // The assigned guard can fire from its post without breaking the formation.
            if (level == ZBotDifficulty.Zod && !sight.HasLimitedInformation && waypoint.mode == WpMode.Attack &&
                unit == flagDefense.Unit && target != null && target == flagDefense.Enemy &&
                flagDefense.Flag.Owner == team && ApproachingCapture(target, flagDefense.Flag) &&
                unit.WithinAttackRadius(target) && SafeShot(unit, target) && !WithdrawalInProgress(unit)) return true;
            // Cover a partner immediately when the shot requires no pursuit or change of position.
            if (waypoint.mode == WpMode.Attack && target != null && target.IsMobile &&
                group.NearbyThreats.Contains(target) && unit.WithinAttackRadius(target) && SafeShot(unit, target) &&
                !WithdrawalInProgress(unit) && target.AttackObject is ZObject victim &&
                group.Members.Contains(victim.Leader ?? victim) &&
                (group.CombatTarget == null || group.CombatTarget == target))
                return true;
            if (world.UseAi2026FormationCommitment && group.CombatStarted)
                return (waypoint.mode is WpMode.Attack or WpMode.Agro && target != null &&
                    target == group.CombatTarget && unit.WithinAttackRadius(target)) ||
                    FormationExceptionValue(unit, world.Get(waypoint.refId), waypoint.mode, out _) > 0;
            if (waypoint.mode == WpMode.EnterFort || fortEmergency || suicide && target is { IsProducer: true }) return true;
            if (waypoint.mode is WpMode.Attack or WpMode.Agro)
            {
                if (!group.NearbyThreats.Contains(target)) return false;
                if (world.UseAi2026FormationCommitment)
                {
                    if (target == (group.CombatTarget ?? group.Threat)) return unit.WithinAttackRadius(target);
                    return CanInterceptFormationThreatAlone(unit, group, target);
                }
                if (!committed && unit.WithinAttackRadius(target)) return true;
                return CanInterceptFormationThreatAlone(unit, group);
            }
            if (committed && group.NearbyThreats.Count == 0 && group.CombatTarget == null &&
                waypoint.mode == WpMode.Move && target is { Type: "flag" } && !world.AreAllied(team, target.Owner))
                return true;
            if (waypoint.mode != WpMode.Move || waypoint.refId >= 0) return false;
            if (objective != null && objective == group.Objective) return true;
            if (committed) return false;
            foreach (var partner in group.Members)
                if (partner != unit && !DetachedFromFormation(partner) &&
                    ZAiGeometry.DistanceSquared(partner, waypoint.x, waypoint.y) <= FormationRadius * FormationRadius) return true;
            if (!group.CollectiveWithdrawalBlocked || FormationCanHold(group) || UnderActiveFire(unit)) return false;
            double cap = unit.AiFormationSpeedLimit;
            unit.AiFormationSpeedLimit = double.PositiveInfinity;
            try
            {
                foreach (var enemy in group.NearbyThreats)
                    if (enemy.CanAttackObject(unit) && !CanEscapeAlong(unit, enemy, waypoint.x, waypoint.y, covered: false)) return false;
                return true;
            }
            finally { unit.AiFormationSpeedLimit = cap; }
        }

        void OnFormationDiversion(ZObject unit, ZWaypoint waypoint, ZObject objective, bool fortEmergency, bool suicide)
        {
            if (!formationOf.TryGetValue(unit, out var group)) return;
            var target = objective ?? world.Get(waypoint.refId);
            if (world.UseAi2026FormationCommitment && group.CombatStarted &&
                waypoint.mode is WpMode.Move or WpMode.Enter or WpMode.PickupGrenades && waypoint.refId >= 0)
            {
                formationDetachedOrders[unit] = unit.Waypoints[0];
                RefreshFormationPace(group);
                return;
            }
            if (waypoint.mode is WpMode.Attack or WpMode.Agro && target != null &&
                (!unit.WithinAttackRadius(target) || IsCommittedFormation(group) && target != group.CombatTarget) &&
                group.NearbyThreats.Contains(target)) formationInterceptors[unit] = target;
            if (waypoint.mode == WpMode.Move && waypoint.refId < 0 && objective == null && group.CollectiveWithdrawalBlocked &&
                group.NearbyThreats.Count > 0 && !group.Members.Exists(partner => partner != unit && !DetachedFromFormation(partner) &&
                    ZAiGeometry.DistanceSquared(partner, waypoint.x, waypoint.y) <= FormationRadius * FormationRadius))
                formationDetachedOrders[unit] = unit.Waypoints[0];
            if (fortEmergency || suicide) formationDetachedOrders[unit] = unit.Waypoints[0];
            if (DetachedFromFormation(unit) || fortEmergency || suicide)
                RefreshFormationPace(group);
        }

        bool CanInterceptFormationThreatAlone(ZObject unit, NearbyFormation group, ZObject selected = null)
        {
            double cap = unit.AiFormationSpeedLimit;
            unit.AiFormationSpeedLimit = double.PositiveInfinity;
            try { return ForecastSoloInterception(unit, group, selected); }
            finally { unit.AiFormationSpeedLimit = cap; }
        }

        bool ForecastSoloInterception(ZObject unit, NearbyFormation group, ZObject selected)
        {
            double opposition = 0, own = double.PositiveInfinity;
            double totalFireTime = 0, earliestLoss = double.PositiveInfinity;
            foreach (var enemy in group.NearbyThreats)
            {
                if (selected != null && enemy != selected) continue;
                double untilFirstFire = GroupShot(unit, enemy);
                if (!double.IsFinite(untilFirstFire) || !SafeShot(unit, enemy)) return false;
                var (x, y) = unit.WithinAttackRadius(enemy) ? (unit.CenterX, unit.CenterY) : FiringApproach(unit, enemy);
                double firepower = ExpectedCombatFirepower(unit, enemy);
                double fireTime = enemy.Health / Math.Max(1, firepower);
                totalFireTime += untilFirstFire + fireTime;
                if (ObjectivePathDamage(unit, x, y, untilFirstFire + fireTime) >= unit.Health * .20)
                    return false;
                own = Math.Min(own, firepower);
                opposition += ExpectedCombatFirepower(enemy, unit);
                if ((selected != null || group.NearbyThreats.Count == 1) &&
                    CanUseCombatTables && KnowsDuel(unit, enemy) && MatchesFreshReference(unit) && MatchesFreshReference(enemy))
                {
                    int terrain = ReferenceTerrain(unit, enemy, x, y);
                    int result = terrain < 0 ? ZAi2026CombatTables.Missing :
                        ZAi2026CombatTables.Solo(terrain, DuelUnitIndex(unit), DuelUnitIndex(enemy), false);
                    if (result != ZAi2026CombatTables.Missing && (result & 15) < 9) return false;
                }
            }
            foreach (var member in group.Members)
            {
                if (member == unit || DetachedFromFormation(member)) continue;
                double firstImpact = double.PositiveInfinity, incoming = 0;
                foreach (var enemy in group.NearbyThreats)
                {
                    if (!enemy.CanAttackObject(member)) continue;
                    double impact = TimeToThreatenPosition(enemy, member, member.CenterX, member.CenterY, totalFireTime + 12);
                    if (!double.IsFinite(impact)) continue;
                    firstImpact = Math.Min(firstImpact, impact);
                    incoming += ExpectedCombatFirepower(enemy, member);
                }
                if (incoming > 0) earliestLoss = Math.Min(earliestLoss, firstImpact + member.Health / incoming);
            }
            return totalFireTime > 0 && own >= 2 * Math.Max(1, opposition) &&
                (totalFireTime <= earliestLoss || FormationCanHold(group, unit));
        }

        bool FormationCanHold(NearbyFormation formation, ZObject leaving = null)
        {
            double power = double.PositiveInfinity, opposition = 0;
            foreach (var enemy in formation.NearbyThreats)
            {
                double available = 0, hostile = 0;
                foreach (var member in formation.Members)
                {
                    if (member == leaving || DetachedFromFormation(member) || member.Stunned) continue;
                    if (double.IsFinite(GroupShot(member, enemy))) available += ExpectedCombatFirepower(member, enemy);
                    hostile = Math.Max(hostile, ExpectedCombatFirepower(enemy, member));
                }
                power = Math.Min(power, available);
                opposition += hostile;
            }
            return power >= 1.30 * Math.Max(1, opposition);
        }

        // A formation offset can land across a tile edge that the follower cannot traverse.
        // On the ordinary idle review, try at most two closer tiles along the same lane.
        double RetryFormationPost(ZObject member, NearbyFormation group, ref int x, ref int y)
        {
            // Once every flag is held, leave the final approach to the active siege plan.
            if (level != ZBotDifficulty.Zod || AssaultReady && AllFlagsControlled ||
                member.Waypoints.Count != 0 || member.PathInBuildingStage ||
                !nextIdleAssignment.TryGetValue(member, out double retry) || world.Time + 1e-6 < retry ||
                !IsFormationFollower(member) || group.NearbyThreats.Count != 0 || UnderActiveFire(member))
                return double.PositiveInfinity;
            foreach (var enemy in enemies)
                if (IsTankThreat(enemy) && Alive(enemy) && !enemy.Stunned && enemy.CanAttackObject(member) &&
                    (ZAiGeometry.DistanceSquared(enemy, member.CenterX, member.CenterY) <= FormationThreatRadius * FormationThreatRadius ||
                     ZAiGeometry.DistanceSquared(enemy, x, y) <= FormationThreatRadius * FormationThreatRadius))
                    return double.PositiveInfinity;

            int dx = x - member.CenterX, dy = y - member.CenterY;
            double distance = Math.Sqrt((double)dx * dx + (double)dy * dy);
            for (int step = 16; step <= 32 && distance > step + 24; step += 16)
            {
                int px = x - (int)Math.Round(dx * step / distance);
                int py = y - (int)Math.Round(dy * step / distance);
                double travel = SalvageTravel(member, px, py);
                if (!double.IsFinite(travel)) continue;
                x = px;
                y = py;
                return travel;
            }
            return double.PositiveInfinity;
        }

        void PlanFormationOrders(NearbyFormation formation)
        {
            if (world.UseAi2026GroupOpportunities && synchronizedAttacks.Exists(attack =>
                attack.FormationOpportunity && attack.Lanes.Exists(lane => formation.Members.Contains(lane.Unit)))) return;
            formationActors.Clear();
            int activeMembers = 0;
            foreach (var member in formation.Members)
            {
                if (DetachedFromFormation(member)) continue;
                activeMembers++;
                if (CanPlanUnit(member) && !formationReloads.ContainsKey(member)) formationActors.Add(member);
            }
            if (activeMembers < 2 || formationActors.Count == 0) return;
            ZObject threat = null, threatened = null;
            double nearest = double.PositiveInfinity;
            foreach (var member in formation.Members)
            {
                if (DetachedFromFormation(member)) continue;
                formationThreats.Clear();
                MissionThreat(member, formationThreats);
                foreach (int id in formationThreats)
                {
                    var enemy = world.Get(id);
                    if (!Alive(enemy)) continue;
                    double gap = ZAiGeometry.Distance(member, enemy) - enemy.RangeTo(member);
                    if (gap >= nearest) continue;
                    (threat, threatened, nearest) = (enemy, member, gap);
                }
            }
            bool needsDefense = threat != null;
            if (world.UseAi2026FormationCommitment)
            {
                if (formation.CombatTarget != null && Alive(formation.CombatTarget) && enemies.Contains(formation.CombatTarget))
                {
                    threat = formation.CombatTarget;
                    threatened = null;
                }
                if (threat == null || threatened == null)
                {
                    var contact = threat;
                    (var candidate, var member) = FindFormationCombatContact(formation, contact);
                    threat = contact ?? candidate;
                    threatened = member;
                }
            }
            formation.Threat = threat;
            if (threat == null && formation.NearbyThreats.Count == 0 && formationActors.Count >= 2 &&
                TryFormationSpeedDiversion(formation)) formationActors.RemoveAll(DetachedFromFormation);
            var interceptTarget = threat ?? (formation.NearbyThreats.Count > 0 ? formation.NearbyThreats[0] : null);
            if (!world.UseAi2026FormationCommitment && interceptTarget != null && formation.NearbyThreats.Contains(interceptTarget) &&
                TryFormationInterception(interceptTarget, formation)) formationActors.RemoveAll(DetachedFromFormation);
            if (threat != null && threatened != null)
            {
                if (TryFormationOpportunity(formation, threatened, threat)) return;
                bool needsSpread = threat.Kind == ZKind.Cannon && threat.DamageRadius > 0 &&
                    world.UseAi2026GroupOpportunities && world.UseAi2026FormationCommitment &&
                    !EmergencyAtHome && formationActors.Count >= 2 && !formationActors.Exists(m => m.WithinAttackRadius(threat));
                // Against a stationary opponent there is no pursuit route to intercept. Compare
                // firing lanes before issuing a shared attack, unless an immediate shot is available.
                if ((level == ZBotDifficulty.Zod || needsSpread && level >= ZBotDifficulty.Skilled) && world.UseAi2026GroupOpportunities &&
                    world.UseAi2026FormationCommitment && !threat.IsMoving && !EmergencyAtHome &&
                    formationActors.Count >= 2 && world.Time >= formation.NextOpportunityReview &&
                    !formationActors.Exists(m => !needsSpread && UnderActiveFire(m) || m.WithinAttackRadius(threat)) &&
                    !synchronizedAttacks.Exists(a => a.Target == threat))
                {
                    formation.NextOpportunityReview = world.Time + Math.Max(1, tuning.Tactics);
                    int previews = level == ZBotDifficulty.Zod ? int.MaxValue : 4;
                    if (TrySynchronizedAttack(threat, ref previews, formation: formation)) return;
                    if (needsSpread && !needsDefense && formationActors.Exists(m => EngagingGroupTarget(m, threat)) &&
                        TryAssembleOutsideFire(formation, threat)) return;
                }
                if (needsSpread && level >= ZBotDifficulty.Skilled && !synchronizedAttacks.Exists(a => a.Target == threat))
                {
                    // A shared charge would collapse the rejected firing lanes into a single blast area.
                    if (needsDefense && TryFormationWithdrawal(threatened, threat)) return;
                    foreach (var actor in formationActors)
                    {
                        if (actor.WithinAttackRadius(threat) || HasImmediateFinishingShot(actor, threat)) continue;
                        if (threat.WithinAttackRadius(actor))
                        {
                            TryRetreat(actor, threat, allowCover: true, requireEscape: true, anticipate: true);
                            continue;
                        }
                        if ((EngagingGroupTarget(actor, threat) || actor.PathMode == WpMode.Move &&
                            !WithdrawalInProgress(actor) && CannonProvidesCoverage(threat,
                                actor.Waypoints[0].x, actor.Waypoints[0].y)) &&
                            orders.StopForFormation(actor, threat)) orders.Reserve(actor.Id);
                    }
                    return;
                }
                groupShots.Clear();
                foreach (var member in formation.Members)
                {
                    if (DetachedFromFormation(member) || formationReloads.ContainsKey(member) || !CanPlanUnit(member) && !EngagingGroupTarget(member, threat)) continue;
                    double shot = GroupShot(member, threat);
                    if (double.IsFinite(shot)) groupShots.Add((member, shot));
                }
                groupShots.Sort((first, second) => first.Shot.CompareTo(second.Shot));
                if (groupShots.Count >= 2)
                {
                    var first = groupShots[0];
                    var second = groupShots[1];
                    var third = groupShots.Count > 2 ? groupShots[2] : default;
                    if (GroupCanFight(first.Unit, first.Shot, second.Unit, second.Shot, threat) ||
                        third.Unit != null && GroupCanFight(first.Unit, first.Shot, second.Unit, second.Shot, threat, third.Unit, third.Shot))
                    {
                        formationOrders.Clear();
                        foreach (var (member, _) in groupShots)
                            if (CanPlanUnit(member) && !formationReloads.ContainsKey(member)) formationOrders.Add((member, new ZWaypoint { mode = WpMode.Attack,
                                refId = threat.Id, x = threat.CenterX, y = threat.CenterY, attackTo = true }));
                        if (formationOrders.Count > 0 && SendFormationOrders("Engage the common threat as a group",
                            objective: world.UseAi2026FormationCommitment ? threat : null))
                        {
                            CommitFormationCombat(formation, threat);
                            return;
                        }
                    }
                }
                if (world.UseAi2026FormationCommitment)
                    foreach (var other in formation.NearbyThreats)
                        if (other != threat && TryFormationInterception(other, formation)) return;
                if (needsDefense && formationActors.Count >= 2 && tuning.WithdrawalChance > 0 &&
                    (!IsCommittedFormation(formation) || formation.CombatTarget != null &&
                    !formation.Members.Exists(member => EngagingGroupTarget(member, threat))))
                {
                    if (TryFormationWithdrawal(threatened, threat))
                    {
                        if (world.UseAi2026FormationCommitment)
                            formation.CommittedUntil = world.Time + ZAiOrders.FormationSeconds;
                        return;
                    }
                    formation.CollectiveWithdrawalBlocked = true;
                }
            }

            if (world.UseAi2026FormationCommitment && formation.CombatTarget != null)
            {
                foreach (var member in formationActors)
                    if (EngagingGroupTarget(member, formation.CombatTarget) ||
                        member.IsMoving && member.PathMode == WpMode.Move) orders.Reserve(member.Id);
                return;
            }
            ZObject lead = null;
            foreach (var member in formationActors)
                if (member.PathMode == WpMode.Move && (lead == null || member.AiTravelSpeed < lead.AiTravelSpeed)) lead = member;
            if (lead == null || TryGetActiveWithdrawal(lead, out _) || threat != null) return;
            var destination = lead.Waypoints[0];
            var objective = orders.GroupObjective(lead).Target;
            if (!world.UseAi2026FormationCommitment) formation.Objective = objective;
            formationOrders.Clear();
            foreach (var member in formationActors)
            {
                if (member == lead || TryGetActiveWithdrawal(member, out _) || member.AttackObject != null) continue;
                // A routine group move must not restart a committed advance on every review.
                if (level == ZBotDifficulty.Zod && !EmergencyAtHome && WinningEndgame && units.Count >= 3 * MaxGroupUnits &&
                    (AllFlagsControlled || member.PathMode == WpMode.Move && member.IsMoving)) continue;
                int x = destination.x + (member.CenterX - lead.CenterX) / 3;
                int y = destination.y + (member.CenterY - lead.CenterY) / 3;
                // Routine formation spacing must not replace a covered firing approach between siege reviews.
                if (member.IsMoving && !member.PathHeld && siegeMoves.TryGetValue(member, out var siege) &&
                    siege.Target != null && Alive(siege.Target) && MaintainsDefense(member, siege.Order)) continue;
                double travel = SalvageTravel(member, x, y);
                if (!double.IsFinite(travel) && lead.IsMoving && Alive(objective) && formation.Objective == objective)
                    travel = RetryFormationPost(member, formation, ref x, ref y);
                if (ZAiGeometry.DistanceSquared(member, x, y) <= 24L * 24 ||
                    !double.IsFinite(travel) || ExposedRallyPost(member, x, y) != null ||
                    !CanStageWithCover(member, x, y, travel) ||
                    ArrivesBeforeArmorSupport(member, lead, x, y, travel)) continue;
                formationOrders.Add((member, ZWaypoint.Move(x, y)));
            }
            if (formationOrders.Count > 0 && SendFormationOrders("Advance with the nearby group", objective: objective))
            {
                if (world.UseAi2026FormationCommitment && objective != formation.Objective)
                    formation.CommittedUntil = world.Time + ZAiOrders.FormationSeconds;
                formation.Objective = objective;
            }
        }

        // Spread outside the battery when its defenders cover the firing posts. Do not divert
        // approaching reinforcements to a flag while the group is assembling.
        bool TryAssembleOutsideFire(NearbyFormation formation, ZObject gun)
        {
            formationOrders.Clear();
            foreach (var member in formationActors)
            {
                if (!AvailableGroupShooter(member, gun) || gun.WithinAttackRadius(member)) continue;
                int radius = gun.RangeTo(member) + gun.DamageRadius;
                double bearing = Math.Atan2(member.CenterY - gun.CenterY, member.CenterX - gun.CenterX);
                double best = double.PositiveInfinity;
                ZWaypoint post = default;
                for (int i = 0; i <= 6; i++)
                {
                    double angle = bearing + (i % 2 == 0 ? i / 2 : -(i + 1) / 2) * Math.PI / 12;
                    int x = gun.CenterX + (int)(radius * Math.Cos(angle));
                    int y = gun.CenterY + (int)(radius * Math.Sin(angle));
                    if (formationOrders.Exists(other => SquaredDistance(other.Order.x, other.Order.y, x, y) <
                        Math.Pow(GroupBlastClearance(gun, member, other.Unit), 2))) continue;
                    if (ZAiGeometry.DistanceSquared(member, x, y) > FormationSeparationRadius * FormationSeparationRadius) continue;
                    double travel = SalvageTravel(member, x, y, before: Math.Min(best, GroupAttackHorizon));
                    if (!double.IsFinite(travel) || travel >= best || !CanStageWithCover(member, x, y, travel) ||
                        ObjectivePathDamage(member, x, y, travel + tuning.Tactics) > 0) continue;
                    best = travel;
                    post = ZWaypoint.Move(x, y);
                }
                if (double.IsFinite(best)) formationOrders.Add((member, post));
            }
            if (formationOrders.Count < 2 || formationActors.Exists(m => EngagingGroupTarget(m, gun) &&
                !formationOrders.Exists(pair => pair.Unit == m)) ||
                !SendFormationOrders("Spread outside cannon fire before the next approach", objective: gun)) return false;
            formation.Objective = gun;
            formation.CommittedUntil = world.Time + ZAiOrders.FormationSeconds;
            return true;
        }

        bool TryFormationInterception(ZObject target, NearbyFormation formation)
        {
            if (world.UseAi2026FormationCommitment &&
                (formation.CombatStarted || target == (formation.CombatTarget ?? formation.Threat))) return false;
            foreach (var member in formationActors)
                if (!member.WithinAttackRadius(target) && member.UncoordinatedAiTravelSpeed > member.AiFormationSpeedLimit * 1.20 &&
                    CanInterceptFormationThreatAlone(member, formation, world.UseAi2026FormationCommitment ? target : null) &&
                    Issue(member, target, WpMode.Attack, urgent: true,
                        reason: "Intercept the entire local threat independently")) return true;
            return false;
        }

        bool TryFormationSpeedDiversion(NearbyFormation formation)
        {
            ZObject runner = null, goal = null;
            WpMode bestMode = WpMode.None;
            ZWaypoint exit = ZWaypoint.Cleared;
            double bestArrival = double.PositiveInfinity;
            double bestGain = world.UseAi2026FormationCommitment ? 0 : 1;
            foreach (var member in formationActors)
            {
                double cap = member.AiFormationSpeedLimit, natural = member.UncoordinatedAiTravelSpeed;
                if (natural <= cap * 1.20 || member.AttackObject != null || DecisiveDuelRole(member)) continue;
                foreach (var flag in world.Flags)
                {
                    if (flag == formation.Objective || world.AreAllied(team, flag.Owner) || assigned.ContainsKey(flag.Id) || !world.CanCaptureFlag(team, flag) ||
                        !sight.CanSee(flag.CenterX, flag.CenterY) || InWithdrawalArea(member, flag.CenterX, flag.CenterY)) continue;
                    if (SpreadReviews && !ReviewFlagCandidate(member, flag)) continue;
                    double grouped = SalvageTravel(member, flag.CenterX, flag.CenterY, boarding: true);
                    bool sameFlag = level == ZBotDifficulty.Zod && goal == flag;
                    double minimumGain = sameFlag ? 0 : bestGain;
                    if (!double.IsFinite(grouped) || grouped <= minimumGain) continue;
                    member.AiFormationSpeedLimit = double.PositiveInfinity;
                    try
                    {
                        double solo = SalvageTravel(member, flag.CenterX, flag.CenterY, boarding: true, before: Math.Min(grouped - minimumGain, fortResponseDeadline));
                        double gain = grouped - solo;
                        if (gain <= minimumGain || sameFlag && solo >= bestArrival || !CanTakeFlagAndExit(member, flag, solo, out var safeExit)) continue;
                        (runner, goal, bestMode, exit, bestGain) = (member, flag, WpMode.Move, safeExit, gain);
                        bestArrival = solo;
                    }
                    finally { member.AiFormationSpeedLimit = cap; }
                }
                ZObject other;
                WpMode mode;
                member.AiFormationSpeedLimit = double.PositiveInfinity;
                try { other = PickObjective(member, out mode); }
                finally { member.AiFormationSpeedLimit = cap; }
                if (other == null || other == formation.Objective || other.Type == "flag" ||
                    mode is not (WpMode.Attack or WpMode.Enter or WpMode.PickupGrenades or WpMode.UnitRepair)) continue;
                int x = other.CenterX, y = other.CenterY;
                if (mode == WpMode.Attack) (x, y) = FiringApproach(member, other);
                if (mode == WpMode.UnitRepair && !other.GetRepairEntrance(out x, out y)) continue;
                double groupedTravel = SalvageTravel(member, x, y, boarding: mode == WpMode.Enter);
                if (!double.IsFinite(groupedTravel)) continue;
                member.AiFormationSpeedLimit = double.PositiveInfinity;
                try
                {
                    double solo = SalvageTravel(member, x, y, boarding: mode == WpMode.Enter, before: Math.Min(groupedTravel - bestGain, fortResponseDeadline));
                    double gain = groupedTravel - solo;
                    if (gain <= bestGain || !CanReachAlternativeSooner(member, other)) continue;
                    (runner, goal, bestMode, exit, bestGain) = (member, other, mode, ZWaypoint.Cleared, gain);
                }
                finally { member.AiFormationSpeedLimit = cap; }
            }
            if (runner == null || !Issue(runner, goal, bestMode, urgent: true,
                reason: "Detach the faster unit for a timely independent objective")) return false;
            formationDetachedOrders[runner] = runner.Waypoints[0];
            RefreshFormationPace(formation);
            if (goal.Type == "flag" && exit.mode == WpMode.Move) flagCaptureExits[runner] = (goal, exit);
            return true;
        }

        bool TryFormationWithdrawal(ZObject threatened, ZObject threat)
        {
            double dx = threatened.CenterX - threat.CenterX, dy = threatened.CenterY - threat.CenterY;
            double gap = Math.Max(1, Math.Sqrt(dx * dx + dy * dy));
            formationOrders.Clear();
            foreach (var member in formationActors)
            {
                if (UnderActiveFire(member)) return false;
                int x = member.CenterX + (int)(92 * dx / gap), y = member.CenterY + (int)(92 * dy / gap);
                if (ZAiGeometry.DistanceSquared(threat, x, y) <= ZAiGeometry.DistanceSquared(threat, member.CenterX, member.CenterY) ||
                    !CanEscapeAfterTurning(member, threat, x, y, covered: false, RetreatTurnTime(member, x, y))) return false;
                formationOrders.Add((member, ZWaypoint.Move(x, y)));
            }
            return SendFormationOrders("Withdraw together from the common threat", threat);
        }

        readonly List<ZObject> sentFormationOrders = new();

        bool SendFormationOrders(string reason, ZObject pursuer = null, ZObject objective = null, ZObject screen = null)
        {
            bool InPosition(ZObject member, ZWaypoint order) =>
                HasFormationOrder(member, order, member == screen) ||
                pursuer == null && member != screen && orders.ReachedCrowdedPost(member, order, objective);

            foreach (var (member, order) in formationOrders)
                if (!InPosition(member, order) &&
                    !orders.SendFormationOrder(member, order, OrderReason(member, order), validateOnly: true, objective: objective))
                    return false;
            sentFormationOrders.Clear();
            foreach (var (member, order) in formationOrders)
            {
                if (InPosition(member, order)) continue;
                if (!orders.SendFormationOrder(member, order, OrderReason(member, order),
                    withdrawal: pursuer != null, objective: objective))
                {
                    // A later rejection must not leave a newly issued, unsupported screen or charge.
                    foreach (var sent in sentFormationOrders)
                        if (orders.StopForFormation(sent, objective)) orders.ReleaseReservation(sent.Id);
                    return false;
                }
                sentFormationOrders.Add(member);
            }
            foreach (var (member, _) in formationOrders)
            {
                orders.Reserve(member.Id);
                if (pursuer == null || member.Waypoints.Count == 0) continue;
                TrackWithdrawalMove(member, pursuer);
                member.Disengage();
                foreach (var follower in member.Minions) follower.Disengage();
            }
            return true;

            string OrderReason(ZObject member, ZWaypoint order) =>
                member == screen && order.mode == WpMode.Move ? "Take the screen position before the group volley" : reason;
        }

        const int FormationScreenPostTolerance = 4;

        static bool HasFormationOrder(ZObject unit, ZWaypoint order, bool preciseScreen = false) =>
            preciseScreen && order.mode == WpMode.Move && unit.Waypoints.Count == 0
                ? ZAiGeometry.DistanceSquared(unit, order.x, order.y) <= FormationScreenPostTolerance * FormationScreenPostTolerance :
            MaintainsDefense(unit, order) || !preciseScreen &&
            order.mode == WpMode.Move && order.refId < 0 && unit.Waypoints.Count != 0 &&
            unit.Waypoints[0] is { mode: WpMode.Move, refId: < 0 } current &&
            Math.Abs(current.x - order.x) <= 16 && Math.Abs(current.y - order.y) <= 16;

        bool CanFinishAttacker(ZObject unit, ZObject enemy) =>
            unit.IsRobot && enemy != null && enemy.IsRobot && enemy.Health <= unit.Damage &&
            enemy.AttackObject is ZObject victim && victim.Owner == team && enemy.WithinAttackRadius(victim) &&
            unit.AiWeaponWait <= ZConst.TICK && unit.WithinAttackRadius(enemy) &&
            unit.CanAttackObject(enemy) && SafeShot(unit, enemy);

        bool MissionThreat(ZObject unit, List<int> threats)
        {
            foreach (var enemy in enemies)
            {
                if (!enemy.IsUnit || enemy.Stunned || !enemy.CanAttackObject(unit)) continue;
                bool aiming = enemy.AttackObject is ZObject target && (target.Leader ?? target) == unit;
                if (!aiming && !sight.HasLimitedInformation && enemy.Waypoints.Count != 0 &&
                    enemy.Waypoints[0] is { mode: WpMode.Attack or WpMode.Agro } order)
                {
                    var intended = world.Get(order.refId);
                    aiming = intended != null && (intended.Leader ?? intended) == unit;
                }
                if (aiming && enemy.WithinAttackRadius(unit) ||
                    VisibleArmorArrival(enemy, unit) <= tuning.FightHorizon ||
                    ObservedApproachArrival(enemy, unit, out double confidence) <= tuning.FightHorizon && confidence >= .72)
                    threats.Add(enemy.Id);
            }
            return UnderActiveFire(unit);
        }

        bool HasConfirmedDefenseThreat(ZObject objective)
        {
            if (!world.UseAi2026MissionContinuity) return true;
            if (objective == null || !Alive(objective) || !world.AreAllied(team, objective.Owner)) return false;
            if (confirmedDefense.TryGetValue(objective, out bool confirmed)) return confirmed;

            foreach (var enemy in enemies)
            {
                if (!enemy.IsUnit || enemy.Stunned) continue;
                if (objective.IsFort)
                {
                    if (enemy.AttackObject == objective && enemy.WithinAttackRadius(objective) ||
                        !sight.HasLimitedInformation && ZAiTeamPlay.OrderThreatensFort(enemy, objective) ||
                        ObservedApproachArrival(enemy, objective, out double confidence) <= tuning.FortHorizon && confidence >= .72)
                    {
                        confirmed = true;
                        break;
                    }
                }
                else if (objective.Type == "flag" && FlagThreatArrival(enemy, objective) <= tuning.FortHorizon)
                {
                    confirmed = true;
                    break;
                }
            }
            confirmedDefense[objective] = confirmed;
            return confirmed;
        }

        bool IssueGuardMove(ZObject unit, ZObject objective, int x, int y, [CallerMemberName] string reason = "")
        {
            if (!world.UseAi2026MissionContinuity) return IssueMove(unit, x, y, reason);
            return HasConfirmedDefenseThreat(objective) && !RepeatsStoppedApproach(unit, -1, x, y) &&
                orders.Send(unit, ZWaypoint.Move(x, y), reason: reason, objective: objective, guard: true);
        }

        bool BeginAvailabilityReview()
        {
            if (!world.UseAi2026MissionContinuity || world.Time + 1e-6 < nextAvailabilityReview) return false;
            nextAvailabilityReview += AvailabilityInterval;
            if (nextAvailabilityReview <= world.Time) nextAvailabilityReview = world.Time + AvailabilityInterval;

            if (flagDefense.Enemy != null && !HasConfirmedDefenseThreat(flagDefense.Flag))
            {
                orders.ReleaseDefense(flagDefense.Unit, flagDefense.Flag);
                flagDefense = default;
            }
            for (int i = frontScreen.Count - 1; i >= 0; i--)
            {
                var (unit, flag, _) = frontScreen[i];
                if (HasConfirmedDefenseThreat(flag)) continue;
                orders.ReleaseDefense(unit, flag);
                frontScreen.RemoveAt(i);
            }
            foreach (var front in activeFronts) ReleaseSafeFlagCover(front);
            orders.ReviewGuards(units, (unit, objective) =>
                objective == home && unit == fortReserve || HasConfirmedDefenseThreat(objective));
            return true;
        }



        void ReleaseSafeFlagCover(FrontAssignment front)
        {
            if (front.Flag == null || !world.AreAllied(team, front.Flag.Owner) || HasConfirmedDefenseThreat(front.Flag)) return;
            if (front.Cover != null) orders.ReleaseDefense(front.Cover, front.Flag, includeSupport: true);
            ReleaseFrontOrders(front);
        }

        void AssignAvailableUnits(bool reviewAvailable)
        {
            if (!world.UseAi2026MissionContinuity) return;
            if (reviewAvailable)
            {
                departedIdleUnits.Clear();
                foreach (var unit in nextIdleAssignment.Keys)
                    if (!Alive(unit) || unit.Owner != team) departedIdleUnits.Add(unit);
                foreach (var unit in departedIdleUnits)
                {
                    nextIdleAssignment.Remove(unit);
                    stagingPasses.Remove(unit);
                    routeHolds.Remove(unit);
                    rallyWaits.Remove(unit);
                }
            }
            foreach (var unit in units)
            {
                if (reviewAvailable) orders.ReleaseUnreachable(unit);
                if (unit.AttackObject != null || unit.PathInBuildingStage || unit.Waypoints.Count != 0 ||
                    unit == fortReserve || HoldsDefensivePost(unit))
                {
                    nextIdleAssignment.Remove(unit);
                    stagingPasses.Remove(unit);
                    routeHolds.Remove(unit);
                    continue;
                }
                if (!nextIdleAssignment.TryGetValue(unit, out double deadline))
                    nextIdleAssignment[unit] = deadline = world.Time + (OpeningIdle(unit) || IsFormationFollower(unit) ? AssignmentRetryInterval :
                        orders.IsReserved(unit.Id) ? UnassignedReservationGrace : 0);
                // Repeated stops and idle recovery share one deadline, measured from the first stop.
                nextIdleAssignment[unit] = deadline = unit.LimitIdleDeadline(deadline);
                bool blockedByDefeatedEnemy = routeHolds.TryGetValue(unit, out var hold) &&
                    hold.Reason == "blocked_fire" && hold.Objective != null && !Alive(hold.Objective);
                bool due = world.Time + 1e-6 >= deadline || blockedByDefeatedEnemy;
                if (due && orders.IsReserved(unit.Id) && ReportAvailableUnitMission(unit).Kind == null &&
                    !unit.Stunned && !unit.BehaviorDodging && unit.CanOverwriteWP()) orders.ReleaseReservation(unit.Id);
                if (!CanPlanUnit(unit) || !due && (!reviewAvailable || OpeningIdle(unit))) continue;
                bool follower = IsFormationFollower(unit);
                if (follower && !due) continue;
                nextIdleAssignment[unit] = world.Time + AssignmentRetryInterval;
                routeHolds.Remove(unit);
                if (TryEmergencyFortSupport(unit)) continue;
                if (follower)
                {
                    // Following a slower member is not a mission if the formation has no orders.
                    // Keep the volley and defensive waits intact. Only seek a covered staging post.
                    if (!HasCommittedFormation(unit) && ReportAvailableUnitMission(unit).Kind == null &&
                        !formationOf[unit].Members.Exists(other => other != unit && !DetachedFromFormation(other) &&
                            (other.IsMoving || other.AttackObject != null || other.Waypoints.Count != 0)))
                        TryStageAvailableUnit(unit);
                    continue;
                }
                var objective = PickObjective(unit, out var mode);
                if (objective != null && Issue(unit, objective, mode, reason: "Assign an available unit")) continue;
                if (TryExploreFlag(unit) || TryScout(unit)) continue;
                if (unit.Type == "crane" && (TryCraneBridgeRepair(unit) || TryCraneScreen(unit) || TryRedeployIdle(unit))) continue;
                ReviewIdleUnit(unit);
                if (unit.Waypoints.Count == 0) TryStageAvailableUnit(unit);
            }
            if (reviewAvailable) JoinNearbyMissionGroups();
        }

        bool HoldsDefensivePost(ZObject unit) => HoldingFront(unit) || ScreenCovers(unit) || HoldingExit(unit) ||
            unit == flagDefense.Unit && flagDefense.Enemy != null && MaintainsDefense(unit, flagDefense.Order);

        void RecordRouteHold(ZObject unit, string reason, ZObject objective, double duration) =>
            routeHolds[unit] = (reason, objective, world.Time + duration);

        bool TryEmergencyFortSupport(ZObject unit)
        {
            if (!EmergencyAtHome || !unit.CanAttack() || !home.GetCreationMovePoint(out int x, out int y) ||
                ZAiGeometry.DistanceSquared(unit, x, y) > (LocalFortDefenseRadius + 120L) * (LocalFortDefenseRadius + 120L)) return false;
            var threat = committedFortApproach;
            double deadline = threat.Breach - world.Time;
            if (!unit.CanAttackObject(threat.Unit) ||
                !TryFortApproachPost(unit, threat, x, y, deadline, out int px, out int py, out double arrival) ||
                arrival >= deadline || InWithdrawalArea(unit, px, py) ||
                ObjectivePathDamage(unit, px, py, arrival + 1) >= unit.Health * .25) return false;
            return orders.Send(unit, ZWaypoint.Move(px, py), urgent: true,
                reason: "Reinforce the fort before the imminent approach", objective: home, guard: true);
        }

        internal (string Kind, int Target) ReportAvailableUnitMission(ZObject unit)
        {
            if (rockPulls.TryGetValue(unit, out var pull) && Alive(pull.Foe) && MaintainsDefense(unit, pull.Post))
                return ("interception_cover", pull.Foe.Id);
            if (flankFlags.TryGetValue(unit, out var flank) && !world.AreAllied(team, flank.Flag.Owner) &&
                unit.PathMode == WpMode.Move && MaintainsDefense(unit, flank.Post))
                return ("capture", flank.Flag.Id);
            if (diversionFort != null && gateRunner == unit && Alive(diversionFort) && world.Time < gateDiversionDeadline)
                return ("gate_entry", diversionFort.Id);
            if (craneScreens.TryGetValue(unit, out var screen) && world.Time < screen.Until &&
                MaintainsDefense(unit, screen.Post)) return ("crane_screen", screen.Enemy.Id);
            if (TryGetRallyPartner(unit, out var partner)) return ("rally_wait", partner.Id);
            foreach (var attack in synchronizedAttacks)
                if (Alive(attack.Target) && attack.Lanes.Exists(lane => lane.Unit == unit &&
                    (!lane.Released || EngagingGroupTarget(unit, attack.Target))))
                    return (attack.Fort != null ? "interception_cover" : "group_fire", attack.Target.Id);
            var approach = committedFortApproach.Unit != null ? committedFortApproach : fortApproach;
            if (unit == fortReserve && !standingFortReserve && approach.Unit != null && Alive(approach.Unit) &&
                (approach.Ready <= world.Time + InterceptionWaitLimit || EngagingGroupTarget(unit, approach.Unit)) &&
                MaintainsDefense(unit, fortReserveOrder)) return ("interception_cover", approach.Unit.Id);
            if (!unit.IsMoving && !unit.Stunned && unit.AttackObject is ZObject target &&
                Alive(target) && unit.CanAttackObject(target) && unit.WithinAttackRadius(target))
                return ("firing_position", target.Id);
            if (HoldsDefensivePost(unit)) return ("defensive_post", -1);
            if (unit.Waypoints.Count == 0 && !unit.IsMoving && routeHolds.TryGetValue(unit, out var hold) &&
                world.Time < hold.Until && (hold.Objective == null || Alive(hold.Objective)))
                return (hold.Reason, hold.Objective?.Id ?? -1);
            return (null, -1);
        }

        void TryStageAvailableUnit(ZObject unit)
        {
            if (!unit.CanAttack() && unit.Type != "crane") return;
            // A short reload move may have ended while the pursuing tank is still close.
            if (level == ZBotDifficulty.Zod && unit.IsRobot && !EmergencyAtHome && !UnderActiveFire(unit))
                foreach (var tank in enemies)
                {
                    if (!IsTankThreat(tank) || tank.Stunned || !tank.CanAttackObject(unit) ||
                        !LastResortWithdrawal(unit, tank) || HasFireSupport(unit, tank) ||
                        CanStandAndFight(unit, tank)) continue;
                    if (TryRetreat(unit, tank, false, requireEscape: true, anticipate: true)) return;
                    // A faster tank can catch the squad eventually. Prefer a clear opening
                    // away from it over an unrelated rally through its firing arc.
                    double scale = 96 / Math.Max(1, ZAiGeometry.Distance(unit, tank));
                    int x = unit.CenterX + (int)((unit.CenterX - tank.CenterX) * scale);
                    int y = unit.CenterY + (int)((unit.CenterY - tank.CenterY) * scale);
                    if (!Reachable(unit, x, y) || !HasRetreatExit(unit, tank, x, y)) continue;
                    double eta = SalvageTravel(unit, x, y, before: 10);
                    if (!double.IsFinite(eta) || ObjectivePathDamage(unit, x, y, eta + 1, out _) > 0) continue;
                    if (orders.SendWithdrawal(unit, ZWaypoint.Move(x, y), true, "Clear the tank before resuming the march"))
                    {
                        TrackWithdrawalMove(unit, tank);
                        return;
                    }
                }
            var contact = committedFortApproach.Unit;
            if (EmergencyAtHome &&
                ZAiGeometry.DistanceSquared(unit, home.CenterX, home.CenterY) <= LocalFortDefenseRadius * LocalFortDefenseRadius &&
                !CanStageWithCover(unit, unit.CenterX, unit.CenterY, 2, out var localThreat) && localThreat != null)
            {
                KeepPosition("blocked_fire", contact ?? localThreat);
                return;
            }
            ZObject blockingFire = null, essentialCover = null, unreachable = null;
            bool reachablePost = false, declinedOrder = false;
            availableObjectives.Clear();
            foreach (var flag in objectives)
                if (flag.Type == "flag" && !assigned.ContainsKey(flag.Id) &&
                    !world.AreAllied(team, flag.Owner) && world.CanCaptureFlag(team, flag))
                    AddObjective(flag);
            if (unit.CanAttack())
                foreach (var enemy in enemies)
                    if (enemy.IsFort) AddObjective(enemy);
            // At a tile edge a vehicle can fit yet have no valid first leg. Recenter only
            // when the new origin demonstrably opens a route and the short step is safe.
            if (availableObjectives.Count == 0 && unreachable != null && unit.Kind == ZKind.Vehicle && !EmergencyAtHome &&
                world.Pathing?.Reach is { } reach && !UnderActiveFire(unit) && !HasCommittedFormation(unit))
            {
                int component = reach.UnitComp(unit, false);
                if (component >= 0 && reach.Nearest(unit.CenterX, unit.CenterY, false, false, component,
                    out int px, out int py, 2) && (unit.CenterX != px || unit.CenterY != py) &&
                    !InWithdrawalArea(unit, px, py) && Reachable(unit, px, py) &&
                    ExposedRallyPost(unit, px, py) == null && CanStageWithCover(unit, px, py, 1) &&
                    PreviewRouteFrom(unit, unit.CenterX, unit.CenterY, px, py) != null &&
                    PreviewRouteFrom(unit, px, py, unreachable.CenterX, unreachable.CenterY, boarding: true) != null &&
                    IssueMove(unit, px, py, "Align with a reachable route before resuming the mission")) return;
            }
            void AddObjective(ZObject target)
            {
                double travel = SalvageTravel(unit, target.CenterX, target.CenterY, boarding: true);
                if (!double.IsFinite(travel)) unreachable ??= target;
                if (double.IsFinite(travel)) availableObjectives.Add((target,
                    TerritorySteps(unit.CenterX, unit.CenterY, target.CenterX, target.CenterY), travel));
            }
            availableObjectives.Sort((a, b) =>
            {
                int order = level == ZBotDifficulty.Zod ? 0 : a.Borders.CompareTo(b.Borders);
                if (order == 0) order = a.Travel.CompareTo(b.Travel);
                return order != 0 ? order : a.Target.Id.CompareTo(b.Target.Id);
            });
            // Only the last-resort staging search is sampled. Advance the phase on
            // actual attempts so the idle retry interval cannot skip a phase.
            bool sample = SpreadReviews && !EmergencyAtHome && world.Pathing != null;
            int searchStart = world.Pathing?.SearchesTotal ?? 0;
            int pass = 0;
            if (sample)
            {
                stagingPasses.TryGetValue(unit, out pass);
                stagingPasses[unit] = pass + 1;
            }
            foreach (var (objective, _, _) in availableObjectives)
            {
                var route = ObjectiveRoute(unit, objective.CenterX, objective.CenterY, boarding: true);
                if (route == null || route.Count < 2) continue;
                int segment = route.Count - 1;
                double horizon = Math.Min(fortResponseDeadline, route[segment].Time);
                // Long rallies can take a different first turn when the route is issued.
                // Reassess at a local post before passing a pair of mobile guns alone.
                if (horizon > SupportHorizon && level == ZBotDifficulty.Zod && world.UseAi2026TacticalGroups &&
                    !sight.HasLimitedInformation && !EmergencyAtHome && IsTankThreat(unit) && HasReliefPartner(unit) &&
                    !units.Exists(ally => ally != unit && IsTankThreat(ally) && !ally.Stunned &&
                        !WithdrawalInProgress(ally) && !HasMissionOtherThanCombat(ally) &&
                        ZAiGeometry.DistanceSquared(unit, ally.CenterX, ally.CenterY) <= 85L * 85) &&
                    enemies.Exists(t => IsTankThreat(t) && !t.Stunned && t.CanAttackObject(unit) &&
                        ZAiGeometry.Distance(unit, t) <= 2 * t.RangeTo(unit) && AdditionalArmorNear(t) &&
                        !HasTimelyFireCover(unit, t, SupportHorizon)))
                    horizon = SupportHorizon;
                int stride = sample ? Math.Max(1, (int)Math.Ceiling(horizon / 12)) : 1;
                int probe = 0;
                for (double time = horizon; time >= 2; time -= 3, probe++)
                {
                    // Always try the destination and the two nearest posts.
                    if (stride > 1 && probe > 0 && time >= 8 && world.Pathing.SearchesTotal - searchStart >= 32 &&
                        (probe + pass + objective.Id) % stride != 0) continue;
                    while (segment > 1 && route[segment - 1].Time > time) segment--;
                    var a = route[segment - 1];
                    var b = route[segment];
                    double fraction = (time - a.Time) / Math.Max(ZConst.TICK, b.Time - a.Time);
                    int x = a.X + (int)((b.X - a.X) * fraction), y = a.Y + (int)((b.Y - a.Y) * fraction);
                    if (TryPost(x, y, objective)) return;
                }
            }
            // Owned flags are deliberately absent from the capture objective list.
            foreach (var (objective, _, _) in availableObjectives)
            {
                int borders = TerritorySteps(unit.CenterX, unit.CenterY, objective.CenterX, objective.CenterY);
                foreach (var flag in world.Flags)
                    if (world.AreAllied(team, flag.Owner) && !assigned.ContainsKey(flag.Id) &&
                        TerritorySteps(flag.CenterX, flag.CenterY, objective.CenterX, objective.CenterY) < borders &&
                        TryPost(flag.CenterX, flag.CenterY, objective)) return;
            }
            if (declinedOrder) return;
            if (essentialCover != null) KeepPosition("essential_cover", essentialCover);
            else if (blockingFire != null) KeepPosition("blocked_fire", blockingFire);
            else if (!reachablePost && availableObjectives.Count != 0) KeepPosition("no_safe_route", availableObjectives[0].Target);

            bool TryPost(int x, int y, ZObject objective)
            {
                if (ZAiGeometry.DistanceSquared(unit, x, y) < 36L * 36 || InWithdrawalArea(unit, x, y)) return false;
                double eta = SalvageTravel(unit, x, y, before: fortResponseDeadline);
                if (!double.IsFinite(eta)) return false;
                if (ReturningIntoArmor(unit, x, y, eta) is ZObject pursuer)
                {
                    blockingFire ??= pursuer;
                    return false;
                }
                // A retreat can make the current location safe while its former route remains exposed.
                if (level == ZBotDifficulty.Zod && world.UseAi2026ObservedApproaches && !EmergencyAtHome &&
                    finishedApproachRepositions.Contains(unit) &&
                    ObservedRouteInterception(unit, x, y, false, eta, out _, out _, out _) is ZObject interceptor)
                {
                    blockingFire ??= interceptor;
                    return false;
                }
                if ((ExposedRallyPost(unit, x, y) ?? SquadCannonExposure(unit, x, y)) is ZObject gun)
                {
                    if (AfterOpening && blockingFire != gun && essentialCover == null &&
                        TryShelteredBuildingRaid(unit, gun)) return true;
                    blockingFire = gun;
                    return false;
                }
                reachablePost = true;
                if (!CanShiftTerritorialCover(unit, objective, x, y, eta, out var flag))
                {
                    essentialCover ??= flag;
                    return false;
                }
                if (!CanStageWithCover(unit, x, y, eta, out var enemy) ||
                    ObjectivePathDamage(unit, x, y, eta + 1, out enemy) > 0)
                {
                    blockingFire ??= enemy;
                    return false;
                }
                if (RepeatsStoppedApproach(unit, -1, x, y) && stoppedApproaches.TryGetValue(unit.Id, out var stopped))
                {
                    blockingFire ??= stopped.Threat;
                    return false;
                }
                // Do not start an unsupported rally toward armor already closing on this squad.
                if (world.UseAi2026ObservedApproaches && unit.IsRobot && !EmergencyAtHome &&
                    tuning.WithdrawalChance > 0 && !UnderActiveFire(unit))
                    foreach (var tank in enemies)
                    {
                        double arrival = VisibleArmorArrival(tank, unit);
                        if (arrival >= eta || tank.WithinAttackRadius(unit) || HasFireSupport(unit, tank) ||
                            (x - unit.CenterX) * (tank.CenterX - unit.CenterX) +
                            (y - unit.CenterY) * (tank.CenterY - unit.CenterY) <= 0) continue;
                        if (TryRetreat(unit, tank, allowCover: true, anticipate: true)) return true;
                    }
                if (world.UseAi2026TacticalGroups && !EmergencyAtHome &&
                    ArrivesBeforeArmorSupport(unit, null, x, y, eta) && !UnderActiveFire(unit))
                {
                    KeepPosition("blocked_fire", objective);
                    return true;
                }
                if (IssueMissionRally(unit, ZWaypoint.Move(x, y), objective, "Advance along a safe route toward the objective")) return true;
                declinedOrder = true;
                return false;
            }

            void KeepPosition(string reason, ZObject objective) => RecordRouteHold(unit, reason, objective,
                AssignmentRetryInterval + tuning.Tactics);
        }

        static bool HighValueRushEquipment(ZObject target) =>
            target.Type is "heavy" or "missile_launcher";

        bool IssueFrontCover(ZObject unit, ZObject flag, int x, int y, string reason) =>
            !world.UseAi2026MissionContinuity ? IssueMove(unit, x, y, reason) :
            !RepeatsStoppedApproach(unit, -1, x, y) &&
                orders.Send(unit, ZWaypoint.Move(x, y), reason: reason, objective: flag);

        bool IssueMissionRally(ZObject unit, ZWaypoint post, ZObject objective, string reason) =>
            !RepeatsStoppedApproach(unit, -1, post.x, post.y) &&
            orders.Send(unit, post, reason: reason, objective: world.UseAi2026MissionContinuity ? objective : null);

        void JoinNearbyMissionGroups()
        {
            groupedMissionUnits.Clear();
            for (int i = 0; i < units.Count; i++)
            {
                var anchor = units[i];
                if (groupedMissionUnits.Contains(anchor.Id)) continue;
                var objective = orders.GroupObjective(anchor);
                if (objective.Target == null) continue;
                nearbyMissionGroup.Clear();
                nearbyMissionGroup.Add(anchor);
                for (int j = i + 1; j < units.Count && nearbyMissionGroup.Count < MaxGroupUnits; j++)
                {
                    var member = units[j];
                    if (groupedMissionUnits.Contains(member.Id) ||
                        ZAiGeometry.DistanceSquared(member, anchor.CenterX, anchor.CenterY) > 100L * 100 ||
                        world.EngageBarrierBetween(anchor.CenterX, anchor.CenterY, member.CenterX, member.CenterY) ||
                        orders.GroupObjective(member) != objective) continue;
                    nearbyMissionGroup.Add(member);
                    groupedMissionUnits.Add(member.Id);
                }
                if (nearbyMissionGroup.Count == 1) continue;
                world.Pathing?.JoinAiMissionGroup(nearbyMissionGroup, objective.Target.CenterX, objective.Target.CenterY);
                foreach (var tactical in tacticalGroups)
                {
                    if (tactical.Target != objective.Target || !tactical.Members.Contains(anchor)) continue;
                    for (int j = 1; j < nearbyMissionGroup.Count; j++) AttachCoveredUnit(tactical, nearbyMissionGroup[j]);
                    break;
                }
            }
        }
    }
}

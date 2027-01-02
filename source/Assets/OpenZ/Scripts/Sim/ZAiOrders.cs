using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace OpenZ.Sim
{
    public partial class ZObject
    {
        // A stop removes the mission. Keep just the last cancelled approach across planning
        // passes so passive acquisition and the planner cannot immediately undo each other.
        sealed class CancelledApproach
        {
            public WpMode Mode;
            public Team Team, TargetTeam;
            public int Target, X, Y, StartX, StartY, Health, TargetHealth;
            public double ReviewBy;
            public bool Repeated, Reviewed;
        }

        CancelledApproach cancelledApproach;

        internal double LimitIdleDeadline(double deadline)
        {
            if (cancelledApproach is not { Repeated: true, Reviewed: false } last ||
                last.Team != Owner) return deadline;
            if (World.Time + 1e-6 >= last.ReviewBy) last.Reviewed = true;
            return Math.Min(deadline, last.ReviewBy);
        }

        bool SameCancelledApproach(WpMode mode, ZObject target, int x, int y)
        {
            var last = cancelledApproach;
            if (last == null || last.Team != Owner || last.Health != Health ||
                last.Mode != (mode == WpMode.Agro ? WpMode.Attack : mode) ||
                last.Target != (target?.Id ?? -1)) return false;
            if (target != null && (last.TargetTeam != target.Owner || last.TargetHealth != target.Health))
                return false;
            // A capture run that is actually gaining ground is not an idle loop.
            int tolerance = target?.Type == "flag" ? 0 : 4;
            if (Math.Abs(CenterX - last.StartX) > tolerance || Math.Abs(CenterY - last.StartY) > tolerance)
                return false;
            return Math.Abs(last.X - x) <= 16 && Math.Abs(last.Y - y) <= 16;
        }

        internal void RememberCancelledApproach(ZWaypoint step)
        {
            if (step.mode is not (WpMode.Move or WpMode.Attack or WpMode.Agro)) return;
            var target = World.Get(step.refId);
            int x = target?.CenterX ?? step.x, y = target?.CenterY ?? step.y;
            if (!SameCancelledApproach(step.mode, target, x, y) ||
                World.Time >= cancelledApproach.ReviewBy)
            {
                cancelledApproach = new CancelledApproach {
                    Team = Owner, Health = Health, Target = target?.Id ?? -1, TargetTeam = target?.Owner ?? Team.Neutral,
                    TargetHealth = target?.Health ?? 0, Mode = step.mode == WpMode.Agro ? WpMode.Attack : step.mode,
                    X = x, Y = y, StartX = CenterX, StartY = CenterY,
                    ReviewBy = World.Time + ZAi2026.AssignmentRetryInterval
                };
                return;
            }
            cancelledApproach.Repeated = true;
            World.DebugDecision?.Invoke(this, "AI 2026", $"Repeated cancellation: defer {step.mode} {step.refId} at ({x},{y})");
        }

        internal bool DeferredApproach(WpMode mode, ZObject target, int x = 0, int y = 0) =>
            cancelledApproach is { Repeated: true } && World.Time < cancelledApproach.ReviewBy &&
            SameCancelledApproach(mode, target, target?.CenterX ?? x, target?.CenterY ?? y) &&
            !(target != null && mode is WpMode.Attack or WpMode.Agro && WithinAttackRadius(target)) &&
            World.HasModernBot(Owner);
    }

    /// <summary>Submits legal orders and counts accepted actions. Routine waypoint changes are paced per unit.</summary>
    internal sealed class ZAiOrders
    {
        readonly ZWorld world;
        readonly Team team;
        readonly ZAiTuning tuning;
        readonly Func<ZObject, ZObject, bool> canSwitchToCapture;
        readonly Func<ZObject, List<int>, bool> missionThreat;
        internal Func<ZObject, bool> ProtectOpeningEquipment;
        internal Func<ZObject, ZObject, bool> AllowFieldAttack;
        internal Func<ZObject, ZObject, bool> CanFinishAttacker;
        internal Func<ZObject, ZWaypoint, ZObject, bool> CheckTerritorialRoute;
        internal Func<ZObject, ZWaypoint, ZObject, bool, bool, bool> AllowFormationDiversion;
        internal Func<ZObject, bool> KeepFormationOrder;
        internal Action<ZObject, ZWaypoint, ZObject, bool, bool> FormationDiversionAccepted;
        internal Action<ZObject, ZWaypoint> SetTerritorialRoute;
        internal Action<ZObject, ZObject> CombatOrderAccepted;
        readonly List<int> currentThreats = new();
        readonly Dictionary<int, Mission> missions = new();
        readonly Dictionary<int, int> assigned = new();
        readonly HashSet<int> reserved = new();
        readonly Dictionary<int, (double At, int AttackTarget)> lastWaypoint = new();
        readonly Dictionary<int, (int Arrivals, int X, int Y, int Objective)> formationPosts = new();
        readonly List<int> expired = new List<int>();
        readonly ZWaypoint[] command = new ZWaypoint[1];
        readonly List<ZWaypoint> detourOrders = new();
        readonly Dictionary<int, ZWaypoint> detours = new();
        double nextCleanup;

        // Individual inertia must not shorten preparation or coordination windows.
        internal const double CommitmentSeconds = 20;
        internal const double FormationSeconds = 20;
        internal const double SynchronizedAttackSeconds = 20;
        internal const double AssaultHorizonSeconds = 20;

        struct Mission
        {
            internal ZWaypoint Order, Applied;
            internal double Started;
            internal int[] Threats;
            internal (int Id, int X, int Y)? ReplacedGoal;
            internal bool UnderFire, Suicide, Guard, Formation, FortGuard;
            internal ZObject Objective;
        }

        internal int Actions { get; private set; }
        internal double FirstActionAt { get; private set; } = -1;
        internal IReadOnlyDictionary<int, int> Assigned => assigned;
        internal bool KeepQueuedFlag;

        // Native pathing inserts the blocking object ahead of the accepted move.
        internal bool ClearingFlagApproach(ZObject unit, ZWaypoint order) =>
            KeepQueuedFlag && order.mode == WpMode.Move && order.refId >= 0 &&
            unit.Waypoints.Count > 1 && unit.PathMode == WpMode.Attack &&
            world.Get(unit.Waypoints[0].refId) is { IsDestroyableImpass: true, Destroyed: false } &&
            unit.Waypoints[1] is { mode: WpMode.Move } next && next.refId == order.refId &&
            next.x == order.x && next.y == order.y && world.Get(order.refId)?.Type == "flag";

        internal ZAiOrders(ZWorld world, Team team, ZAiTuning tuning, Func<ZObject, ZObject, bool> canSwitchToCapture = null,
            Func<ZObject, List<int>, bool> missionThreat = null)
        {
            this.world = world; this.team = team; this.tuning = tuning;
            this.canSwitchToCapture = canSwitchToCapture;
            this.missionThreat = missionThreat;
        }

        int ObjectiveClaim(ZObject unit)
        {
            if (unit.Waypoints.Count == 0)
            {
                detours.Remove(unit.Id);
                return -1;
            }
            var order = unit.Waypoints[0];
            if (unit.Waypoints.Count > 1 && detours.TryGetValue(unit.Id, out var detour) &&
                ((order.mode == WpMode.Move && order.refId == detour.refId && order.x == detour.x && order.y == detour.y) ||
                 (order.mode == WpMode.PickupGrenades && Equivalent(order, detour))))
                order = unit.Waypoints[1];
            else detours.Remove(unit.Id);
            return order.mode switch
            {
                WpMode.Move when world.Get(order.refId)?.Type == "flag" => order.refId,
                WpMode.Enter or WpMode.PickupGrenades or WpMode.UnitRepair or WpMode.CraneRepair => order.refId,
                _ => -1
            };
        }

        // Reservations last for one planning cycle. Claims describe the current engine waypoints.
        readonly HashSet<int> winningEntries = new();
        internal void ProtectEntry(int id) => winningEntries.Add(id);
        internal bool IsReserved(int unitId) => reserved.Contains(unitId) || winningEntries.Contains(unitId);
        internal void Reserve(int unitId) => reserved.Add(unitId);
        internal void ReleaseReservation(int unitId) => reserved.Remove(unitId);

        internal void ResetAssignments()
        {
            reserved.Clear();
            winningEntries.Clear();
            assigned.Clear();
        }
        internal void ObserveClaim(ZObject unit)
        {
            UpdateClaim(-1, ObjectiveClaim(unit));
            if (detours.TryGetValue(unit.Id, out var stop) && stop.mode == WpMode.Move &&
                world.Get(stop.refId)?.Type == "flag") UpdateClaim(-1, stop.refId);
        }

        internal ZObject FlagClaim(ZObject unit) =>
            world.Get(ObjectiveClaim(unit)) is { Type: "flag" } flag ? flag : null;

        internal bool StopRedundantFlagRun(ZObject unit, ZObject flag)
        {
            if (unit.Owner != team || unit.IsMinion || unit.BehaviorDodging || !unit.CanOverwriteWP() ||
                unit.AttackObject != null || FlagClaim(unit) != flag || !StopOrder(unit, null)) return false;
            ReleaseReservation(unit.Id);
            return true;
        }

        void UpdateClaim(int before, int after)
        {
            if (before == after) return;
            if (before >= 0 && assigned.TryGetValue(before, out int previous))
            {
                if (previous == 1) assigned.Remove(before);
                else assigned[before] = previous - 1;
            }
            if (after >= 0)
            {
                assigned.TryGetValue(after, out int current);
                assigned[after] = current + 1;
            }
        }

        internal void ExpireOrderCooldowns()
        {
            if (world.Time < nextCleanup) return;
            nextCleanup = world.Time + 10;
            expired.Clear();
            foreach (var entry in lastWaypoint)
                if (world.Time - entry.Value.At >= tuning.OrderCooldown) expired.Add(entry.Key);
            foreach (int id in expired)
            {
                lastWaypoint.Remove(id);
                formationPosts.Remove(id);
            }
            expired.Clear();
            foreach (var entry in missions)
            {
                var unit = world.Get(entry.Key);
                if (unit == null || unit.Owner != team || unit.IsMinion ||
                    !MissionActive(unit, entry.Value) && !AtFortGuardPost(unit, entry.Value))
                    expired.Add(entry.Key);
            }
            foreach (int id in expired) missions.Remove(id);
        }

        internal ZObject RecentAttackTarget(ZObject unit)
        {
            if (world.Time - unit.LastUnitAttackAt < tuning.OrderCooldown)
                return world.GetAny(unit.LastUnitAttackId);
            return lastWaypoint.TryGetValue(unit.Id, out var previous) && world.Time - previous.At < tuning.OrderCooldown
                ? world.GetAny(previous.AttackTarget) : null;
        }

        void Record()
        {
            if (Actions == 0) FirstActionAt = world.Time;
            Actions++;
        }

        internal bool Stop(ZObject unit, ZObject previousTarget, bool hold = false)
        {
            if (unit.IsMinion || KeepFormationOrder?.Invoke(unit) == true || !CanChangeMission(unit)) return false;
            return StopOrder(unit, previousTarget, hold);
        }

        internal bool CancelFortEntry(ZObject unit, ZObject fort) =>
            unit.Owner == team && !unit.IsMinion && unit.CanOverwriteWP() && unit.Waypoints.Count != 0 &&
            unit.Waypoints[0].mode == WpMode.EnterFort && unit.Waypoints[0].refId == fort.Id &&
            StopOrder(unit, fort);

        internal bool StopForFormation(ZObject unit, ZObject target) =>
            !unit.IsMinion && unit.Owner == team && StopOrder(unit, target);

        internal bool SendFormationException(ZObject unit, ZWaypoint waypoint, string reason, ZObject objective)
        {
            if (!Apply(unit, waypoint, urgent: true, reason, objective: objective, formationOrder: true,
                formationException: true, suicide: objective is { IsProducer: true } && waypoint.mode == WpMode.Move)) return false;
            Record();
            return true;
        }

        bool StopOrder(ZObject unit, ZObject previousTarget, bool hold = false)
        {
            if (winningEntries.Contains(unit.Id)) return false;
            if (!hold && unit.Waypoints.Count == 0 && unit.AttackObject == null && !unit.IsMoving &&
                !unit.Minions.Exists(member => member.Waypoints.Count != 0 || member.IsMoving || member.AttackObject != null))
                return false;
            int before = ObjectiveClaim(unit);
            ZWaypoint? cancelled = !hold && unit.Waypoints.Count != 0 ? unit.Waypoints[0] : null;
            if (LeavingColdWater(unit) || !(hold ? world.SendHold(team, unit) : world.SendStop(team, unit))) return false;
            if (cancelled.HasValue) unit.RememberCancelledApproach(cancelled.Value);
            missions.Remove(unit.Id);
            UpdateClaim(before, ObjectiveClaim(unit));
            if (unit.AttackObject == previousTarget) unit.Disengage();
            Record();
            return true;
        }

        internal bool FireAtExit(ZObject unit, int x, int y)
        {
            if (unit.Owner != team || IsReserved(unit.Id) || !unit.TryFireAtExit(x, y)) return false;
            Reserve(unit.Id);
            Record();
            world.DebugDecision?.Invoke(unit, "AI 2026", $"Timed exit shot: ({x},{y})");
            return true;
        }

        internal ZObject Eject(ZObject cannon)
        {
            if (!CanChangeMission(cannon)) return null;
            int firstEvent = world.Events.Count;
            if (!world.Eject(team, cannon)) return null;
            Record();
            for (int i = firstEvent; i < world.Events.Count; i++)
            {
                var item = world.Events[i];
                if (item.type == ZEventType.Ejected && item.objId == cannon.Id)
                    return world.Get(item.otherId);
            }
            return null;
        }

        internal bool Send(ZObject unit, ZWaypoint wp, bool urgent = false, [CallerMemberName] string reason = "",
            bool suicide = false, ZObject objective = null, bool guard = false, bool priorityCapture = false,
            bool synchronizedInterception = false, bool productionDeadline = false, bool rushRelief = false)
        {
            if (!Apply(unit, wp, urgent, reason, rushRelief: rushRelief, suicide: suicide, objective: objective, guard: guard,
                priorityCapture: priorityCapture, synchronizedInterception: synchronizedInterception,
                productionDeadline: productionDeadline)) return false;
            Record();
            return true;
        }

        internal bool SendCombatReaction(ZObject unit, ZWaypoint waypoint, string reason, ZObject objective = null,
            bool approach = false)
        {
            if (!Apply(unit, waypoint, urgent: true, reason: reason, replaceReservation: true, objective: objective,
                combatMove: !approach && objective != null && waypoint.mode == WpMode.Move)) return false;
            Record();
            return true;
        }

        internal bool SendWithdrawal(ZObject unit, ZWaypoint waypoint, bool urgent, string reason,
            bool escapeConfirmed = false, bool detachHover = false, ZObject threat = null)
        {
            if (!Apply(unit, waypoint, urgent, reason, withdrawal: true, escapeConfirmed: escapeConfirmed,
                leaveFormation: escapeConfirmed && (detachHover && unit.HoverCrewed ||
                    threat is { Kind: ZKind.Cannon } && threat.Damage >= unit.Health && !unit.WithinAttackRadius(threat)))) return false;
            Record();
            return true;
        }

        internal bool SendDetour(ZObject unit, ZWaypoint post, bool resume, string reason)
        {
            bool staging = resume && post.mode == WpMode.PickupGrenades && unit.Waypoints.Count > 0;
            if (!CanReplaceWaypoint(unit, replaceReservation: staging) || !world.ValidateAiWaypoint(unit, ref post) ||
                !(resume && unit.Waypoints.Count != 0) && !CanChangeMission(unit, post)) return false;
            bool continuing = resume && unit.Waypoints.Count != 0;
            var replaced = continuing ? null : ActiveGoal(unit);
            int before = ObjectiveClaim(unit);
            detourOrders.Clear();
            detourOrders.Add(post);
            if (resume) detourOrders.AddRange(unit.Waypoints);
            if (!world.SendWaypoints(team, unit, detourOrders, aiPlanned: true) || unit.Waypoints.Count == 0) return false;
            if (resume && unit.Waypoints.Count > 1) detours[unit.Id] = unit.Waypoints[0];
            UpdateClaim(before, ObjectiveClaim(unit));
            if (continuing && unit.Waypoints.Count > 1 && post.mode == WpMode.Move &&
                world.Get(post.refId)?.Type == "flag") UpdateClaim(-1, post.refId);
            if (!continuing) RememberMission(unit, post, false, null, false, null, replaced: replaced);
            Record();
            return MarkWaypointApplied(unit, post, reason);
        }

        internal bool SendRushRoute(ZObject unit, List<ZWaypoint> waypoints, bool resumeCapture = false)
        {
            var first = waypoints[0];
            if (!CanReplaceWaypoint(unit) || !CanChangeMission(unit, first) ||
                waypoints.Count > 1 && !CanChangeMission(unit, waypoints[waypoints.Count - 1])) return false;
            var claim = resumeCapture ? waypoints[1] : first;
            if (claim.mode == WpMode.Move && world.Get(claim.refId) is { Type: "flag" } flag &&
                canSwitchToCapture != null && !canSwitchToCapture(unit, flag)) return false;
            foreach (var waypoint in waypoints)
            {
                var validated = waypoint;
                if (!world.ValidateAiWaypoint(unit, ref validated)) return false;
            }
            if (CheckTerritorialRoute?.Invoke(unit, first, world.Get(first.refId)) == false) return false;
            var replaced = ActiveGoal(unit);
            int before = ObjectiveClaim(unit);
            if (!world.SendWaypoints(team, unit, waypoints, aiPlanned: true) || unit.Waypoints.Count == 0) return false;
            if (resumeCapture && unit.Waypoints.Count > 1) detours[unit.Id] = unit.Waypoints[0];
            UpdateClaim(before, ObjectiveClaim(unit));
            var final = unit.Waypoints[unit.Waypoints.Count - 1];
            RememberMission(unit, final, false, null, false, null, replaced: replaced);
            if (missions.TryGetValue(unit.Id, out var mission))
            {
                mission.Applied = final;
                missions[unit.Id] = mission;
            }
            Record();
            return MarkWaypointApplied(unit, first, resumeCapture ?
                "Resume a blocked capture after boarding" : "Start the planned opening route");
        }
        internal int Send(List<ZObject> units, ZWaypoint wp, [CallerMemberName] string reason = "")
        {
            int accepted = 0;
            foreach (var unit in units)
                if (Apply(unit, wp, false, reason, suicide: wp.mode == WpMode.EnterFort)) accepted++;
            if (accepted > 0) Record();
            return accepted;
        }

        // A thermal retreat is issued by the world. The AI has no new mission record for it.
        bool LeavingColdWater(ZObject unit) =>
            world.ColdSwimLive && unit.IsRobot && unit.PathMode == WpMode.Move &&
            world.TickIndex - unit.ColdRetreatTick < OzColdSwim.RetreatEveryTicks &&
            (unit.ColdTicks >= OzColdSwim.RetreatTicks ||
                unit.Minions.Exists(m => !m.Destroyed && m.ColdTicks >= OzColdSwim.RetreatTicks));

        bool CanReplaceWaypoint(ZObject unit, bool replaceReservation = false) =>
            !LeavingColdWater(unit) &&
            unit.Owner == team && !unit.IsMinion && unit.CanOverwriteWP() && !winningEntries.Contains(unit.Id) &&
            (replaceReservation || !reserved.Contains(unit.Id));

        internal bool CanSendWaypoint(ZObject unit, ZWaypoint waypoint, string reason, bool urgent = false) =>
            Apply(unit, waypoint, urgent, reason, validateOnly: true);

        internal bool SendFormationOrder(ZObject unit, ZWaypoint waypoint, string reason, bool validateOnly = false,
            bool withdrawal = false, ZObject objective = null)
        {
            if (!Apply(unit, waypoint, urgent: true, reason, objective: objective, withdrawal: withdrawal, validateOnly: validateOnly,
                formationOrder: true)) return false;
            if (!validateOnly) Record();
            return true;
        }

        bool Apply(ZObject unit, ZWaypoint wp, bool urgent, string reason, bool replaceReservation = false,
            bool suicide = false, ZObject objective = null, bool guard = false, bool priorityCapture = false,
            bool withdrawal = false, bool validateOnly = false, bool formationOrder = false, bool synchronizedInterception = false,
            bool formationException = false, bool combatMove = false, bool escapeConfirmed = false, bool productionDeadline = false, bool leaveFormation = false, bool rushRelief = false)
        {
            if (!CanReplaceWaypoint(unit, replaceReservation))
                return TraceOrder(unit, wp, reason, "Unit unavailable or already assigned");
            if (AllowFieldAttack != null && !urgent && !guard && !synchronizedInterception && !formationOrder &&
                !productionDeadline && !withdrawal && wp.mode is WpMode.Attack or WpMode.Agro &&
                world.Get(wp.refId) is { IsMobile: true } opponent && !AllowFieldAttack(unit, opponent))
                return TraceOrder(unit, wp, reason, "Keep current orders and automatic fire");
            if (wp.mode is WpMode.Attack or WpMode.Agro && world.Get(wp.refId) is { IsUnit: true } &&
                ProtectOpeningEquipment?.Invoke(unit) == true)
                return TraceOrder(unit, wp, reason, "Keep the reachable high-value opening equipment claim");
            bool fortInterception = urgent && guard && objective is { IsFort: true } && objective.Owner == team;
            // A renewed tactical capture still goes through canSwitchToCapture below.
            // Passive auto-grab has no such review and must respect the cancellation.
            if (!withdrawal && !guard && !combatMove && !suicide && !synchronizedInterception && !formationOrder &&
                !productionDeadline && !priorityCapture && unit.DeferredApproach(wp.mode, world.Get(wp.refId), wp.x, wp.y) &&
                !(wp.mode == WpMode.Move && canSwitchToCapture != null && world.Get(wp.refId)?.Type == "flag"))
                return TraceOrder(unit, wp, reason, "Repeated cancellation of the same approach");
            bool automaticGunPursuit = withdrawal && escapeConfirmed && unit.Waypoints.Count == 1 &&
                unit.PathMode == WpMode.Agro && world.Get(unit.Waypoints[0].refId) is { Kind: ZKind.Cannon } gun &&
                gun.Damage >= unit.Health && !unit.WithinAttackRadius(gun);
            if (!formationOrder && !combatMove && !leaveFormation && !automaticGunPursuit && !(unit.IsRobot && withdrawal && escapeConfirmed) &&
                AllowFormationDiversion?.Invoke(unit, wp, objective, fortInterception, suicide) == false)
                return TraceOrder(unit, wp, reason, "Keep the formation together under nearby threat");
            bool replaceRoutineMission = priorityCapture && wp.mode == WpMode.Move &&
                unit.Waypoints.Count == 1 && unit.Waypoints[0].mode is WpMode.Enter or WpMode.Attack or WpMode.Agro;
            if (!CanChangeMission(unit, wp, objective, fortInterception || replaceRoutineMission || formationOrder ||
                withdrawal && escapeConfirmed ||
                urgent && wp.mode == WpMode.EnterFort, productionDeadline, rushRelief))
                return TraceOrder(unit, wp, reason, "Keep the committed mission");
            if (wp.mode == WpMode.Attack && world.EffectiveRadarLoss == OpenZ.Multiplayer.RadarLossRule.Off &&
                world.Get(wp.refId)?.Type == "radar")
                return TraceOrder(unit, wp, reason, "Radar loss has no effect in this mode");
            if (!suicide && !formationException && wp.mode == WpMode.Move && world.Get(wp.refId) is { Type: "flag" } flag &&
                canSwitchToCapture != null && !canSwitchToCapture(unit, flag))
                return TraceOrder(unit, wp, reason, "Keep the active engagement instead of a contested capture");
            if (unit.Waypoints.Count > 0)
            {
                if (!urgent && OnOrderCooldown(unit)) return TraceOrder(unit, wp, reason, "Order cooldown");
                var next = unit.Waypoints[0];
                if (ClearingFlagApproach(unit, wp) || next.mode == wp.mode && next.refId == wp.refId &&
                    (wp.refId >= 0 || Math.Abs(next.x - wp.x) <= 16 && Math.Abs(next.y - wp.y) <= 16))
                    return TraceOrder(unit, wp, reason, "Existing order equivalent");
            }
            var validated = wp;
            if (!world.ValidateAiWaypoint(unit, ref validated)) return TraceOrder(unit, wp, reason, "Waypoint rejected");
            ZObject target = objective ?? world.Get(wp.refId);
            if (!combatMove && wp.mode is (WpMode.Move or WpMode.Enter or WpMode.PickupGrenades or WpMode.UnitRepair or WpMode.CraneRepair) &&
                CheckTerritorialRoute?.Invoke(unit, validated, target) == false)
                return TraceOrder(unit, wp, reason, "No viable route to the distant territory");
            if (validateOnly) return true;
            Mission? previous = null;
            (int Id, int X, int Y)? replaced = null;
            if (!withdrawal && world.UseAi2026MissionContinuity && missions.TryGetValue(unit.Id, out var existing) &&
                MissionActive(unit, existing))
            {
                if (SameMission(existing, wp, objective)) previous = existing;
                else replaced = Goal(existing.Order, existing.Objective);
            }
            int before = ObjectiveClaim(unit);
            command[0] = wp;
            if (!world.SendWaypoints(team, unit, command, aiPlanned: true))
                return TraceOrder(unit, wp, reason, "Order not applied");
            UpdateClaim(before, ObjectiveClaim(unit));
            if (unit.Waypoints.Count == 0)
                return TraceOrder(unit, wp, reason, "Order not applied");
            // Withdrawals have their own continuity checks and can yield to higher-priority objectives.
            if (withdrawal) missions.Remove(unit.Id);
            else RememberMission(unit, wp, suicide, objective, guard, previous, formationOrder, synchronizedInterception, replaced);
            if (formationOrder && !withdrawal && wp.mode == WpMode.Move && wp.refId < 0)
                formationPosts[unit.Id] = (unit.PS.Arrivals, wp.x, wp.y, objective?.Id ?? -1);
            else formationPosts.Remove(unit.Id);
            if (!formationOrder) FormationDiversionAccepted?.Invoke(unit, wp, objective, fortInterception, suicide);
            return MarkWaypointApplied(unit, wp, reason);
        }

        internal bool ReachedCrowdedPost(ZObject unit, ZWaypoint wp, ZObject objective) =>
            unit.Waypoints.Count == 0 && wp.mode == WpMode.Move && wp.refId < 0 &&
            formationPosts.TryGetValue(unit.Id, out var post) && post.Objective == (objective?.Id ?? -1) &&
            unit.PS.Arrivals > post.Arrivals && Math.Abs(post.X - wp.x) <= 16 && Math.Abs(post.Y - wp.y) <= 16 &&
            lastWaypoint.TryGetValue(unit.Id, out var last) && world.Time - last.At < 2;

        internal Func<ZObject, ZObject, ZObject, double, bool> CompareClaims;

        bool ComparableClaims(Mission mission, ZWaypoint? next) =>
            !mission.Guard && mission.Objective == null && mission.Order.mode == WpMode.Move && next.HasValue &&
            next.Value.mode == WpMode.Move && world.Get(mission.Order.refId)?.Type == "flag" &&
            world.Get(next.Value.refId)?.Type == "flag";

        internal bool CanConsiderNewMission(ZObject unit) =>
            CompareClaims != null && missions.TryGetValue(unit.Id, out var current) && !current.Suicide &&
            world.Time - current.Started >= 5 && current.Order.mode == WpMode.Move && world.Get(current.Order.refId)?.Type == "flag" ||
            CanChangeMission(unit);

        internal bool CanConsiderLocalCapture(ZObject unit, ZObject flag) =>
            CanReplaceWaypoint(unit) && (unit.Waypoints.Count == 0 || !OnOrderCooldown(unit)) &&
            CanChangeMission(unit, new ZWaypoint { mode = WpMode.Move, refId = flag.Id, x = flag.CenterX, y = flag.CenterY });

        bool OnOrderCooldown(ZObject unit) =>
            lastWaypoint.TryGetValue(unit.Id, out var last) && world.Time - last.At < tuning.OrderCooldown;

        bool CanChangeMission(ZObject unit, ZWaypoint? next = null, ZObject objective = null,
            bool fortInterception = false, bool productionDeadline = false, bool rushRelief = false)
        {
            if (!world.UseAi2026MissionContinuity || !missions.TryGetValue(unit.Id, out var mission) ||
                !MissionActive(unit, mission) || next.HasValue && SameMission(mission, next.Value, objective))
                return true;
            if (mission.Suicide) return false;
            if (fortInterception || mission.Formation) return true;
            if (rushRelief && !mission.Guard && mission.Order.mode == WpMode.Move && mission.Objective == null)
                return true;
            double age = world.Time - mission.Started + 1e-6;
            if (productionDeadline && mission.Order.mode == WpMode.Move && mission.Objective == null && !mission.Guard) return true;
            if (age >= CommitmentSeconds && !(CompareClaims != null && ComparableClaims(mission, next))) return true;
            if (ReadThreats(unit) && !mission.UnderFire) return true;
            // A known attacker can become vulnerable without changing the threat list.
            if (!mission.Guard && mission.Order.mode == WpMode.Move && next is { mode: WpMode.Attack } shot &&
                CanFinishAttacker?.Invoke(unit, world.Get(shot.refId)) == true)
                return true;
            // Alternating sightings can otherwise make A and B look new on every review.
            // Fresh fire, a verified escape and an invalid assignment still take precedence.
            if (next.HasValue && mission.ReplacedGoal is { } prior && Goal(next.Value, objective) == prior &&
                (CompareClaims == null || age < 10)) return false;
            foreach (int enemy in currentThreats)
                if (Array.IndexOf(mission.Threats, enemy) < 0) return true;
            if (CompareClaims != null && age >= 5 && ComparableClaims(mission, next))
                return CompareClaims(unit, world.Get(mission.Order.refId), world.Get(next.Value.refId), age);
            return false;
        }

        bool ReadThreats(ZObject unit)
        {
            currentThreats.Clear();
            return missionThreat?.Invoke(unit, currentThreats) ?? false;
        }

        bool MissionActive(ZObject unit, Mission mission)
        {
            if (mission.Objective != null && (mission.Objective.KillAt >= 0 ||
                mission.Objective.Destroyed && !mission.Objective.IsBridge)) return false;
            var order = mission.Order;
            if (order.refId >= 0)
            {
                var target = world.Get(order.refId);
                if (target == null || target.KillAt >= 0 || target.Destroyed && order.mode != WpMode.CraneRepair)
                    return false;
                if (order.mode == WpMode.Move && target.Type == "flag" && world.AreAllied(team, target.Owner) ||
                    order.mode == WpMode.Enter && !target.CanBeEntered() && !target.CanTakePassengers(unit) ||
                    order.mode == WpMode.EnterFort && !target.CanEnterFort(team) ||
                    order.mode == WpMode.PickupGrenades && target.Grenades <= 0 ||
                    order.mode is WpMode.Attack or WpMode.Agro &&
                    (world.AreAllied(team, target.Owner) || mission.Suicide && target.Owner != Team.Neutral)) return false;
            }
            foreach (var wp in unit.Waypoints)
                if (wp.playerGiven && AppliedWaypoint(unit, wp, mission.Applied)) return true;
            return false;
        }

        static bool Equivalent(ZWaypoint a, ZWaypoint b) =>
            a.mode == b.mode && a.refId == b.refId &&
            (a.refId >= 0 || a.x == b.x && a.y == b.y);

        static bool AppliedWaypoint(ZObject unit, ZWaypoint current, ZWaypoint original) =>
            Equivalent(current, original) || current.mode == WpMode.Move && original.mode == WpMode.Move &&
            current.refId == original.refId && unit.PS.groupX == original.x && unit.PS.groupY == original.y &&
            unit.PS.groupSlotX == current.x && unit.PS.groupSlotY == current.y;

        static bool SameMission(Mission mission, ZWaypoint next, ZObject objective) =>
            Equivalent(mission.Order, next) ||
            (objective != null && mission.Objective == objective) ||
            (objective != null && next.mode == WpMode.Move && mission.Order.mode is WpMode.Attack or WpMode.Agro &&
                mission.Order.refId == objective.Id) ||
            (!mission.Guard && mission.Objective != null && mission.Order.mode == WpMode.Move &&
                mission.Order.refId < 0 && next.refId == mission.Objective.Id);

        static (int Id, int X, int Y) Goal(ZWaypoint order, ZObject objective) =>
            objective != null ? (objective.Id, 0, 0) :
            order.refId >= 0 ? (order.refId, 0, 0) : (-1, order.x, order.y);

        (int Id, int X, int Y)? ActiveGoal(ZObject unit) =>
            world.UseAi2026MissionContinuity && missions.TryGetValue(unit.Id, out var mission) &&
            MissionActive(unit, mission) ? Goal(mission.Order, mission.Objective) : null;

        void RememberMission(ZObject unit, ZWaypoint order, bool suicide, ZObject objective, bool guard, Mission? previous,
            bool formation = false, bool synchronizedInterception = false, (int Id, int X, int Y)? replaced = null)
        {
            if (!world.UseAi2026MissionContinuity) return;
            var mission = previous ?? new Mission
            {
                Started = world.Time,
                ReplacedGoal = replaced,
                UnderFire = ReadThreats(unit),
                Threats = currentThreats.Count == 0 ? Array.Empty<int>() : currentThreats.ToArray(),
                Suicide = suicide || order.mode == WpMode.EnterFort,
                Objective = objective,
                Guard = guard
            };
            // An attack may have only a waypoint target. Keep it through the
            // approach move so returning fire does not start a new mission.
            if (mission.Objective == null && objective != null && order.mode == WpMode.Move &&
                mission.Order.mode is WpMode.Attack or WpMode.Agro && mission.Order.refId == objective.Id)
                mission.Objective = objective;
            mission.Order = order;
            mission.Applied = unit.Waypoints.Count != 0 ? unit.Waypoints[0] : order;
            mission.Formation = formation;
            mission.FortGuard = guard && !synchronizedInterception && objective is { IsFort: true };
            if (mission.FortGuard)
            {
                mission.Guard = true;
                mission.Objective = objective;
            }
            missions[unit.Id] = mission;
        }

        static bool AtFortGuardPost(ZObject unit, Mission mission) =>
            mission.FortGuard && mission.Order.mode == WpMode.Move && unit.Waypoints.Count == 0 &&
            ZAiGeometry.DistanceSquared(unit, mission.Applied.x, mission.Applied.y) <= 20L * 20;

        internal bool IsGuardingFort(ZObject unit) =>
            missions.TryGetValue(unit.Id, out var mission) && mission.FortGuard &&
            mission.Objective is { KillAt: < 0, Destroyed: false } fort && world.AreAllied(team, fort.Owner) &&
            (MissionActive(unit, mission) || AtFortGuardPost(unit, mission));

        internal void RetainFortGuard(ZObject unit, ZObject fort, ZWaypoint order)
        {
            if (!missions.TryGetValue(unit.Id, out var mission) || !mission.FortGuard ||
                mission.Objective != fort || !Equivalent(mission.Order, order))
                RememberMission(unit, order, false, fort, true, null);
        }

        internal bool HasMission(ZObject unit, ZObject objective) =>
            missions.TryGetValue(unit.Id, out var mission) &&
            (mission.Order.refId == objective.Id || mission.Objective == objective) && MissionActive(unit, mission);

        internal bool IsSuicideMission(ZObject unit, ZObject objective) =>
            missions.TryGetValue(unit.Id, out var mission) && mission.Suicide && HasMission(unit, objective);

        internal void ReleaseDefense(ZObject unit, ZObject objective, bool includeSupport = false)
        {
            if (!missions.TryGetValue(unit.Id, out var mission) || mission.Objective != objective) return;
            if (unit.Waypoints.Count == 0)
            {
                if (mission.FortGuard) missions.Remove(unit.Id);
                return;
            }
            if (!unit.CanOverwriteWP() ||
                unit.AttackObject != null && unit.WithinAttackRadius(unit.AttackObject)) return;
            if ((mission.Guard || includeSupport && !mission.Suicide) &&
                AppliedWaypoint(unit, unit.Waypoints[0], mission.Applied))
                StopOrder(unit, null);
        }

        internal void ReleaseRaid(ZObject unit, ZObject factory)
        {
            if (unit.CanOverwriteWP() && missions.TryGetValue(unit.Id, out var mission) &&
                mission.Suicide && mission.Objective == factory && unit.Waypoints.Count != 0 &&
                AppliedWaypoint(unit, unit.Waypoints[0], mission.Applied)) StopOrder(unit, null);
        }

        internal void EndRally(ZObject unit, ZObject objective, ZWaypoint post)
        {
            if (unit.CanOverwriteWP() && unit.Waypoints.Count != 0 &&
                missions.TryGetValue(unit.Id, out var mission) && !mission.Suicide &&
                mission.Objective == objective && Equivalent(mission.Order, post) &&
                AppliedWaypoint(unit, unit.Waypoints[0], mission.Applied)) StopOrder(unit, null);
        }

        internal (ZObject Target, WpMode Mode) GroupObjective(ZObject unit)
        {
            if (!missions.TryGetValue(unit.Id, out var mission) || !MissionActive(unit, mission)) return default;
            return (mission.Guard ? mission.Objective : world.Get(mission.Order.refId) ?? mission.Objective,
                mission.Guard ? WpMode.None : mission.Order.mode);
        }

        internal void ReleaseUnreachable(ZObject unit)
        {
            if (unit.Waypoints.Count == 0 || !unit.CanOverwriteWP() || unit.IsMoving || unit.PathPending || unit.PathHeld ||
                !missions.TryGetValue(unit.Id, out var mission) || mission.Order.refId < 0 ||
                !AppliedWaypoint(unit, unit.Waypoints[0], mission.Applied)) return;
            var target = world.Get(mission.Order.refId);
            if (target != null && unit.PathUnreachable(target) && unit.AttackObject == null)
                StopOrder(unit, null);
        }

        internal void ReviewGuards(List<ZObject> units, Func<ZObject, ZObject, bool> keepGuard)
        {
            foreach (var unit in units)
                if (missions.TryGetValue(unit.Id, out var mission) && mission.Guard && !keepGuard(unit, mission.Objective))
                    ReleaseDefense(unit, mission.Objective);
        }

        bool MarkWaypointApplied(ZObject unit, ZWaypoint wp, string reason)
        {
            lastWaypoint[unit.Id] = (world.Time, wp.mode is WpMode.Attack or WpMode.Agro ? wp.refId : -1);
            Reserve(unit.Id);
            if (wp.mode is WpMode.Attack or WpMode.Agro && world.Get(wp.refId) is ZObject target)
                CombatOrderAccepted?.Invoke(unit, target);
            if (unit.Waypoints.Count != 0) SetTerritorialRoute?.Invoke(unit, unit.Waypoints[0]);
            world.DebugAiOrder?.Invoke(unit, reason);
            return TraceOrder(unit, wp, reason, "Order applied", true);
        }

        bool TraceOrder(ZObject unit, ZWaypoint wp, string reason, string result, bool accepted = false)
        {
            world.DebugDecision?.Invoke(unit, "AI 2026", $"{reason}: {wp.mode} ({wp.x},{wp.y}) target {wp.refId}: {result}");
            return accepted;
        }

        internal bool CraneProductionAllowed { get; set; }

        internal bool Production(ZObject factory, string type)
        {
            if (type == "crane" && !CraneProductionAllowed) return false;
            if (factory.CurUnit == type) return false;
            bool ok = type == null ? world.StopBuilding(team, factory)
                : factory.CurUnit == null ? world.StartBuilding(team, factory, type)
                : world.RestartBuilding(team, factory, type);
            if (ok) Record();
            world.DebugDecision?.Invoke(factory, "AI 2026", $"Production: {type ?? "stop"}: {(ok ? "applied" : "rejected")}");
            return ok;
        }

        internal bool QueueProduction(ZObject factory, string type)
        {
            if (type == "crane" && !CraneProductionAllowed) return false;
            if (!world.AddBuildingQueue(team, factory, type)) return false;
            Record();
            return true;
        }

        internal bool DenyProduction(ZObject factory)
        {
            if (!world.StopBuilding(team, factory)) return false;
            factory.ProductionDeniedOnCapture = true;
            Record();
            world.DebugDecision?.Invoke(factory, "AI 2026", "Cancel production and queue before flag loss");
            return true;
        }

        internal bool PlaceCannon(ZObject factory, int x, int y, int index)
        {
            if (world.PlaceCannon(team, factory, x, y, index) == null) return false;
            Record();
            return true;
        }

        internal void StopProductionKeepQueue(ZObject factory)
        {
            if (world.StopBuilding(team, factory, clearQueue: false)) Record();
        }

        internal bool Cancel(ZObject factory, int index)
        {
            if (index < 0 || index >= factory.Queue.Count ||
                !world.CancelBuildingQueue(team, factory, index, factory.Queue[index])) return false;
            Record();
            return true;
        }

    }

    public sealed partial class ZWorld
    {
        public bool UseAi2026MissionContinuity { get; set; } = true;
        internal bool ValidateAiWaypoint(ZObject unit, ref ZWaypoint waypoint) => CheckWaypointCore(unit, ref waypoint);
    }
}

using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace OpenZ.Sim
{
    /// <summary>Submits legal orders and counts accepted actions. Routine waypoint changes are paced per unit.</summary>
    internal sealed class ZAiOrders
    {
        readonly ZWorld world;
        readonly Team team;
        readonly ZAiTuning tuning;
        readonly Func<ZObject, ZObject, bool> canSwitchToCapture;
        readonly Dictionary<int, int> assigned = new();
        readonly HashSet<int> reserved = new();
        readonly Dictionary<int, (double At, int AttackTarget)> lastWaypoint = new();
        readonly List<int> expired = new List<int>();
        readonly ZWaypoint[] command = new ZWaypoint[1];
        readonly List<ZWaypoint> detourOrders = new();
        readonly Dictionary<int, ZWaypoint> detours = new();
        double nextCleanup;

        internal int Actions { get; private set; }
        internal double FirstActionAt { get; private set; } = -1;
        internal IReadOnlyDictionary<int, int> Assigned => assigned;
        internal ZAiOrders(ZWorld world, Team team, ZAiTuning tuning, Func<ZObject, ZObject, bool> canSwitchToCapture = null)
        {
            this.world = world; this.team = team; this.tuning = tuning;
            this.canSwitchToCapture = canSwitchToCapture;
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
                order.mode == WpMode.Move && order.refId < 0 && order.x == detour.x && order.y == detour.y)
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
        internal bool IsReserved(int unitId) => reserved.Contains(unitId);
        internal void Reserve(int unitId) => reserved.Add(unitId);
        internal void ReleaseReservation(int unitId) => reserved.Remove(unitId);

        internal void ResetAssignments()
        {
            reserved.Clear();
            assigned.Clear();
        }
        internal void ObserveClaim(ZObject unit) => UpdateClaim(-1, ObjectiveClaim(unit));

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
            foreach (int id in expired) lastWaypoint.Remove(id);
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

        internal bool Stop(ZObject unit, ZObject previousTarget)
        {
            if (unit.IsMinion) return false;
            int before = ObjectiveClaim(unit);
            if (!world.SendStop(team, unit)) return false;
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

        internal bool Send(ZObject unit, ZWaypoint wp, bool urgent = false, [CallerMemberName] string reason = "")
        {
            if (!Apply(unit, wp, urgent, reason)) return false;
            Record();
            return true;
        }

        internal bool SendCombatReaction(ZObject unit, ZWaypoint waypoint, string reason)
        {
            if (!Apply(unit, waypoint, urgent: true, reason: reason, replaceReservation: true)) return false;
            Record();
            return true;
        }

        internal bool SendDetour(ZObject unit, ZWaypoint post, bool resume, string reason)
        {
            if (!CanReplaceWaypoint(unit) || !world.ValidateAiWaypoint(unit, ref post)) return false;
            int before = ObjectiveClaim(unit);
            detourOrders.Clear();
            detourOrders.Add(post);
            if (resume) detourOrders.AddRange(unit.Waypoints);
            if (!world.SendWaypoints(team, unit, detourOrders) || unit.Waypoints.Count == 0) return false;
            if (resume && unit.Waypoints.Count > 1) detours[unit.Id] = unit.Waypoints[0];
            UpdateClaim(before, ObjectiveClaim(unit));
            Record();
            return MarkWaypointApplied(unit, post, reason);
        }

        internal int Send(List<ZObject> units, ZWaypoint wp, [CallerMemberName] string reason = "")
        {
            int accepted = 0;
            foreach (var unit in units)
                if (Apply(unit, wp, false, reason)) accepted++;
            if (accepted > 0) Record();
            return accepted;
        }

        bool CanReplaceWaypoint(ZObject unit, bool replaceReservation = false) =>
            unit.Owner == team && !unit.IsMinion && unit.CanOverwriteWP() && (replaceReservation || !IsReserved(unit.Id));

        bool Apply(ZObject unit, ZWaypoint wp, bool urgent, string reason, bool replaceReservation = false)
        {
            if (!CanReplaceWaypoint(unit, replaceReservation))
                return TraceOrder(unit, wp, reason, "Unit unavailable or already assigned");
            if (wp.mode == WpMode.Attack && world.EffectiveRadarLoss == OpenZ.Multiplayer.RadarLossRule.Off &&
                world.Get(wp.refId)?.Type == "radar")
                return TraceOrder(unit, wp, reason, "Radar loss has no effect in this mode");
            if (wp.mode == WpMode.Move && world.Get(wp.refId) is { Type: "flag" } flag &&
                canSwitchToCapture != null && !canSwitchToCapture(unit, flag))
                return TraceOrder(unit, wp, reason, "Keep the active engagement instead of a contested capture");
            if (unit.Waypoints.Count > 0)
            {
                if (!urgent && lastWaypoint.TryGetValue(unit.Id, out var last) &&
                    world.Time - last.At < tuning.OrderCooldown) return TraceOrder(unit, wp, reason, "Order cooldown");
                var next = unit.Waypoints[0];
                if (next.mode == wp.mode && next.refId == wp.refId &&
                    (wp.refId >= 0 || Math.Abs(next.x - wp.x) <= 16 && Math.Abs(next.y - wp.y) <= 16))
                    return TraceOrder(unit, wp, reason, "Existing order equivalent");
            }
            var validated = wp;
            if (!world.ValidateAiWaypoint(unit, ref validated)) return TraceOrder(unit, wp, reason, "Waypoint rejected");
            int before = ObjectiveClaim(unit);
            command[0] = wp;
            if (!world.SendWaypoints(team, unit, command))
                return TraceOrder(unit, wp, reason, "Order not applied");
            UpdateClaim(before, ObjectiveClaim(unit));
            if (unit.Waypoints.Count == 0)
                return TraceOrder(unit, wp, reason, "Order not applied");
            return MarkWaypointApplied(unit, wp, reason);
        }

        bool MarkWaypointApplied(ZObject unit, ZWaypoint wp, string reason)
        {
            lastWaypoint[unit.Id] = (world.Time, wp.mode is WpMode.Attack or WpMode.Agro ? wp.refId : -1);
            Reserve(unit.Id);
            world.DebugAiOrder?.Invoke(unit, reason);
            return TraceOrder(unit, wp, reason, "Order applied", true);
        }

        bool TraceOrder(ZObject unit, ZWaypoint wp, string reason, string result, bool accepted = false)
        {
            world.DebugDecision?.Invoke(unit, "AI 2026", $"{reason}: {wp.mode} ({wp.x},{wp.y}) target {wp.refId}: {result}");
            return accepted;
        }

        internal bool Production(ZObject factory, string type)
        {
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
        internal bool ValidateAiWaypoint(ZObject unit, ref ZWaypoint waypoint) => CheckWaypointCore(unit, ref waypoint);
    }
}

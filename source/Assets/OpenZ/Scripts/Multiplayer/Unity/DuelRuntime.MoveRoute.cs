using System;
using OpenZ.Sim;
using UnityEngine;

namespace OpenZ.Multiplayer
{
    public sealed partial class DuelRuntime
    {
        const double MoveRoutePollSeconds = .30, MoveRouteLifetimeSeconds = 1.2;
        int moveRouteUnit = -1, moveRouteGame;
        ZWaypoint moveRouteOrder;
        int moveRouteGeneration;
        double nextMoveRoutePoll, moveRouteExpires;
        Vector2Int[] moveRoutePoints;

        internal Vector2Int[] SelectedMoveRoute(ZGame game, ZObject unit)
        {
            bool eligible = !IsHost && Playing && Connected && !MatchSuspended && !MapChangeActive && Game == game &&
                game.World.DuelIsReplica && unit != null && unit.Owner == LocalTeam && !unit.Destroyed && unit.KillAt < 0 &&
                unit.Waypoints.Count != 0 && unit.Waypoints[0].mode == WpMode.Move && unit.Waypoints[0].IsPlayerMoveOrder;
            if (!eligible) unit = null;
            var order = unit == null ? ZWaypoint.Cleared : unit.Waypoints[0];
            int unitId = unit?.Id ?? -1;
            int gameId = game.GetInstanceID();
            if (moveRouteUnit != unitId || moveRouteGame != gameId || !moveRouteOrder.Equals(order))
            {
                moveRouteUnit = unitId;
                moveRouteGame = gameId;
                moveRouteOrder = order;
                moveRoutePoints = null;
                nextMoveRoutePoll = 0;
                moveRouteGeneration++;
            }
            if (unit == null) return null;
            if (Now >= nextMoveRoutePoll)
            {
                nextMoveRoutePoll = Now + MoveRoutePollSeconds;
                if (QueuedSendBytes < 32768)
                    game.World.DuelForward?.Invoke(new DuelOrder
                    {
                        Kind = DuelOrderKind.QueryMoveRoute, ObjectId = unit.Id, Index = moveRouteGeneration
                    });
            }
            return Now < moveRouteExpires ? moveRoutePoints : null;
        }

        void ReceiveMoveRoute(DuelPacket packet)
        {
            if (IsHost || !Playing || !Game || MatchSuspended || MapChangeActive || moveRouteUnit < 0 ||
                moveRouteGame != Game.GetInstanceID()) return;
            var unit = Game.World.Get(moveRouteUnit);
            if (unit == null || unit.Owner != LocalTeam || unit.Destroyed || unit.KillAt >= 0 ||
                unit.Waypoints.Count == 0 || !unit.Waypoints[0].Equals(moveRouteOrder)) return;
            var payload = packet.Payload;
            int length = payload.Length - DuelOrderReceiver.MoveRouteHeaderBytes;
            if (length < 0 || length % DuelOrderReceiver.MoveRoutePointBytes != 0 ||
                length / DuelOrderReceiver.MoveRoutePointBytes > DuelOrderReceiver.MaxMoveRoutePoints ||
                BitConverter.ToInt32(payload, 0) != unit.Id || BitConverter.ToInt32(payload, 4) != moveRouteGeneration)
                return;
            var points = new Vector2Int[length / DuelOrderReceiver.MoveRoutePointBytes];
            var map = Game.World.Map;
            for (int i = 0; i < points.Length; i++)
            {
                int offset = DuelOrderReceiver.MoveRouteHeaderBytes + i * DuelOrderReceiver.MoveRoutePointBytes;
                int x = BitConverter.ToInt32(payload, offset), y = BitConverter.ToInt32(payload, offset + 4);
                if (x < 0 || y < 0 || x >= map.WidthPix || y >= map.HeightPix) return;
                points[i] = new Vector2Int(x, y);
            }
            moveRoutePoints = points;
            moveRouteExpires = Now + MoveRouteLifetimeSeconds;
        }
    }
}

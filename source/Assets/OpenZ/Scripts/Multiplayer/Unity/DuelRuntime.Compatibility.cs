using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace OpenZ.Multiplayer
{
    public sealed partial class DuelRuntime
    {
        [Serializable] sealed class RoomGridReceipt { public string Hash; public bool Verified; }
        sealed class RoomCompatibilityPeer
        {
            internal RoomCapabilities Capabilities;
            internal string SentGrid, VerifiedGrid, RejectedGrid;
            internal int GridEpoch = -1;
            internal bool RemovalRequested;
        }

        readonly Dictionary<int, RoomCompatibilityPeer> roomCapabilities = new Dictionary<int, RoomCompatibilityPeer>();
        RoomCompatibilityView hostedCompatibility;
        int compatibilityRevision = -1, sentCapabilitiesEpoch = -1, gridReceiptEpoch = -1;
        string receivedGridHash, receivedGrid, sentGridReceipt;
        DuelPacket localCapabilityPacket, roomGridPacket;

        internal RoomCompatibilityView LobbyCompatibility => IsHost ? hostedCompatibility : JoinedRoom?.Compatibility;

        internal bool CanReadyCompatible => LobbyCompatibility?.LocalIssue == RoomCompatibilityIssue.None;
        bool CompatibilityAllowsLaunch => hostedCompatibility?.LocalIssue == RoomCompatibilityIssue.None &&
            hostedCompatibility.Players.All(player => player.Issue == RoomCompatibilityIssue.None);

        RoomCompatibilityPeer CompatibilityPeer(int id)
        {
            if (!roomCapabilities.TryGetValue(id, out var participant))
                roomCapabilities.Add(id, participant = new RoomCompatibilityPeer());
            return participant;
        }

        void ClearRoomCompatibility()
        {
            roomCapabilities.Clear();
            hostedCompatibility = null;
            roomGridPacket = null;
            compatibilityRevision = sentCapabilitiesEpoch = gridReceiptEpoch = -1;
            receivedGrid = receivedGridHash = sentGridReceipt = null;
        }

        RoomCompatibilityIssue CompatibilityFor(RoomCompatibilityPeer peerState, RoomCapabilities.Map map)
        {
            var guest = peerState.Capabilities;
            if (guest == null) return RoomCompatibilityIssue.Checking;
            if (guest.Core != RoomCompatibility.Local.Core) return RoomCompatibilityIssue.Update;
            if (map == null || !guest.CanReceiveMap(map) || peerState.RejectedGrid == map.Grid) return RoomCompatibilityIssue.Map;
            return guest.GetMap(map.Id).Grid == map.Grid || peerState.VerifiedGrid == map.Grid
                ? RoomCompatibilityIssue.None : RoomCompatibilityIssue.Downloading;
        }

        void RefreshRoomCompatibility()
        {
            if (room == null || hostedCompatibility != null && compatibilityRevision == room.Revision) return;
            var host = RoomCompatibility.Local;
            var selected = host.GetMap(room.Map);
            if (hostedCompatibility?.MapHash != selected?.Grid)
            {
                roomGridPacket = null;
                foreach (var state in roomCapabilities.Values)
                    state.SentGrid = state.VerifiedGrid = state.RejectedGrid = null;
            }
            var players = new List<RoomCompatibilityView.Player>();
            var active = new List<RoomCapabilities>();
            foreach (var member in room.Members)
            {
                if (!int.TryParse(member.Id, out int id) || roomDeparted.Contains(id)) continue;
                var participant = CompatibilityPeer(id);
                var issue = CompatibilityFor(participant, selected);
                if (issue == RoomCompatibilityIssue.None || issue == RoomCompatibilityIssue.Downloading)
                    active.Add(participant.Capabilities);
                players.Add(new RoomCompatibilityView.Player
                {
                    Id = room.RosterId(member.Id), Build = participant.Capabilities?.Build, Issue = issue
                });
            }
            var requested = room.RequestedRules;
            var missing = room.Launched ? hostedCompatibility?.RemovedUnits ?? Array.Empty<string>() : RoomCompatibility.MissingUnits(host, active);
            var effective = room.Launched ? room.Rules : RoomCompatibility.ApplyRoster(requested, missing);
            bool heavy = requested.UseHeavy1996 && effective?.UseHeavy1996 == false;
            bool launcher = requested.ClassicMissileLauncher && effective?.ClassicMissileLauncher == false;
            if (!room.Launched)
            {
                var previous = hostedCompatibility?.RemovedUnits;
                bool changed = previous == null ? missing.Length != 0 : !previous.SequenceEqual(missing);
                room.ApplyCompatibleRules(effective, changed);
            }
            hostedCompatibility = new RoomCompatibilityView
            {
                MapHash = selected?.Grid, RemovedUnits = missing, Players = players.ToArray(),
                DifferentBuilds = players.Any(player => player.Build != null && player.Build != host.Build),
                HeavyReplaced = heavy, LauncherReplaced = launcher,
                LocalIssue = selected == null ? RoomCompatibilityIssue.Map : RoomCompatibilityIssue.None
            };
            compatibilityRevision = room.Revision;
        }

        RoomCompatibilityView CompatibilityForGuest(int id)
        {
            var view = hostedCompatibility;
            var member = view.Players.FirstOrDefault(player => player.Id == room.RosterId(RoomGuest(id)));
            return new RoomCompatibilityView
            {
                MapHash = view.MapHash, RemovedUnits = view.RemovedUnits, Players = view.Players,
                DifferentBuilds = view.DifferentBuilds, HeavyReplaced = view.HeavyReplaced, LauncherReplaced = view.LauncherReplaced,
                LocalIssue = member?.Issue ?? RoomCompatibilityIssue.Checking
            };
        }

        void ExchangeRoomCapabilities(SkirmishOnline.Link[] remotes)
        {
            if (IsHost)
            {
                if (hostedCompatibility?.Players.Any(player => player.Issue == RoomCompatibilityIssue.Downloading) != true) return;
                foreach (var link in remotes)
                    if (link.Ready && roomLinks.ContainsKey(link.Id)) SendRoomGrid(link);
                return;
            }
            if (Array.Find(remotes, link => link.Id == 1 && link.Ready) is not SkirmishOnline.Link host) return;
            if (sentCapabilitiesEpoch != roomEpoch)
            {
                localCapabilityPacket ??= MultiplayerRoomPackets.Encode(DuelMessage.RoomCapabilities, RoomCompatibility.Local, RoomCompatibility.ManifestLimit);
                if (host.Send(localCapabilityPacket)) sentCapabilitiesEpoch = roomEpoch;
            }
            if (JoinedRoom?.Compatibility?.LocalIssue == RoomCompatibilityIssue.Downloading && receivedGridHash == JoinedRoom.Compatibility.MapHash)
                SendRoomGridReceipt(host);
        }

        void SendRoomGrid(SkirmishOnline.Link link)
        {
            var participant = CompatibilityPeer(link.Id);
            var selected = RoomCompatibility.Local.GetMap(room.Map);
            if (CompatibilityFor(participant, selected) != RoomCompatibilityIssue.Downloading ||
                participant.SentGrid == selected.Grid && participant.GridEpoch == roomEpoch || QueuedSendBytes > 64 * 1024) return;
            roomGridPacket ??= RoomCompatibility.GridPacket(selected.Grid, RoomCompatibility.GridBytes(room.Map));
            if (roomGridPacket == null)
            {
                participant.RejectedGrid = selected.Grid;
                compatibilityRevision = -1;
                PublishRoom();
                return;
            }
            if (!link.Send(roomGridPacket)) return;
            participant.SentGrid = selected.Grid;
            participant.GridEpoch = roomEpoch;
        }

        void SendRoomGridReceipt(SkirmishOnline.Link host)
        {
            if (gridReceiptEpoch == roomEpoch && sentGridReceipt == receivedGridHash) return;
            var receipt = new RoomGridReceipt { Hash = receivedGridHash, Verified = receivedGrid != null };
            if (!host.Send(MultiplayerRoomPackets.Encode(DuelMessage.RoomMapVerified, receipt, 256))) return;
            gridReceiptEpoch = roomEpoch;
            sentGridReceipt = receivedGridHash;
        }

        bool HandleRoomCompatibility(SkirmishOnline.Link sender, DuelPacket packet)
        {
            try
            {
                switch (packet.Kind)
                {
                    case DuelMessage.RoomCapabilities:
                        if (!IsHost || room == null) return true;
                        var participant = CompatibilityPeer(sender.Id);
                        if (participant.Capabilities != null) return true;
                        var advert = MultiplayerRoomPackets.Decode<RoomCapabilities>(packet, packet.Kind, RoomCompatibility.ManifestLimit);
                        if (!advert.Valid) return true;
                        participant.Capabilities = advert;
                        compatibilityRevision = -1;
                        PublishRoom();
                        return true;
                    case DuelMessage.RoomMapGrid:
                        var view = JoinedRoom;
                        if (IsHost || sender.Id != 1 || view?.Compatibility?.LocalIssue != RoomCompatibilityIssue.Downloading ||
                            !RoomCompatibility.IsGridFor(packet.Payload, view.Compatibility.MapHash)) return true;
                        if (receivedGridHash != view.Compatibility.MapHash) sentGridReceipt = null;
                        receivedGridHash = view.Compatibility.MapHash;
                        receivedGrid = RoomCompatibility.VerifyGrid(packet.Payload, receivedGridHash, RoomCompatibility.Local.GetMap(view.Map));
                        SendRoomGridReceipt(sender);
                        return true;
                    case DuelMessage.RoomMapVerified:
                        if (!IsHost || room == null || !roomLinks.ContainsKey(sender.Id)) return true;
                        var target = CompatibilityPeer(sender.Id);
                        var receipt = MultiplayerRoomPackets.Decode<RoomGridReceipt>(packet, packet.Kind, 256);
                        if (!RoomCompatibility.IsHash(receipt.Hash) || target.SentGrid != receipt.Hash ||
                            RoomCompatibility.Local.GetMap(room.Map)?.Grid != receipt.Hash) return true;
                        if (receipt.Verified) target.VerifiedGrid = receipt.Hash;
                        else target.RejectedGrid = receipt.Hash;
                        compatibilityRevision = -1;
                        PublishRoom();
                        return true;
                    default: return false;
                }
            }
            catch (InvalidDataException) { return true; }
        }

        internal string SharedRoomGrid(string id) => !IsHost && session && JoinedRoom?.Map == id &&
            JoinedRoom.Compatibility?.MapHash == receivedGridHash ? receivedGrid : null;

        bool CanLoadCompatibleRoomMap(RoomSnapshot view)
        {
            var compatibility = view.Compatibility;
            if (compatibility?.LocalIssue != RoomCompatibilityIssue.None || !RoomCompatibility.IsHash(compatibility.MapHash)) return false;
            return RoomCompatibility.Local.GetMap(view.Map)?.Grid == compatibility.MapHash ||
                receivedGrid != null && receivedGridHash == compatibility.MapHash;
        }

        bool CanWatchCompatibleRoom(SkirmishOnline.Link link)
        {
            var participant = CompatibilityPeer(link.Id);
            var map = RoomCompatibility.Local.GetMap(room.Map);
            var issue = CompatibilityFor(participant, map);
            if (issue == RoomCompatibilityIssue.Checking) return false;
            var frozen = hostedCompatibility?.RemovedUnits ?? Array.Empty<string>();
            if ((issue == RoomCompatibilityIssue.None || issue == RoomCompatibilityIssue.Downloading) &&
                RoomCompatibility.MissingUnits(RoomCompatibility.Local, new[] { participant.Capabilities }).All(frozen.Contains)) return true;
            if (participant.RemovalRequested) return false;
            participant.RemovalRequested = true;
            RoomTransport.RemoveParticipant(link.Id, false, issue == RoomCompatibilityIssue.Map
                ? "This build cannot load the current battlefield." : RoomCompatibility.UpdateNotice);
            return false;
        }

        internal void RemoveIncompatibleRoomPlayer(string id)
        {
            if (!IsHost || room == null || room.Launched || !int.TryParse(id, out int number) ||
                !roomCapabilities.TryGetValue(number, out var state)) return;
            var issue = CompatibilityFor(state, RoomCompatibility.Local.GetMap(room.Map));
            if (issue == RoomCompatibilityIssue.None || issue == RoomCompatibilityIssue.Downloading) return;
            ModerateRoomPlayer(id, false, RoomCompatibility.UpdateNotice);
        }
    }
}

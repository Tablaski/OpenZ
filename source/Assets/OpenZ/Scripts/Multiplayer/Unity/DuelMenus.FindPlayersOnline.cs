using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;
#if OPENZ_EOS
using Epic.OnlineServices;
#endif

namespace OpenZ.Multiplayer
{
    public sealed partial class DuelMenus
    {
        static bool FindOnlineConfigured
        {
            get
            {
#if OPENZ_EOS
                return !FindPreviewFlag && FindOnlineConfig.IsComplete;
#else
                return false;
#endif
            }
        }

#if OPENZ_EOS
        static FindPlayersEosConnection.Configuration? findOnlineConfig;
        static FindPlayersEosConnection.Configuration FindOnlineConfig => findOnlineConfig ??= LoadFindOnlineConfig();

        [Serializable] sealed class FindOnlineClientProfile
        {
            public string productId, sandboxId, deploymentId, clientId, clientSecret;
        }

        static FindPlayersEosConnection.Configuration LoadFindOnlineConfig()
        {
            var environment = FindPlayersEosConnection.Configuration.FromEnvironment();
            if (environment.IsComplete) return environment;
            try
            {
                string json = DuelOnlineSettings.ReadPlayerData("OPENZ_FIND_PLAYERS");
                var profile = json == null ? null : JsonUtility.FromJson<FindOnlineClientProfile>(json);
                return profile == null ? default :
                    new FindPlayersEosConnection.Configuration(profile.productId, profile.sandboxId, profile.deploymentId,
                        profile.clientId, profile.clientSecret);
            }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException || error is ArgumentException)
            {
                return default;
            }
        }
        FindPlayersEosConnection findOnline;
        FindPlayersEosPresence findOnlinePresence;
        FindPlayersEosMessages findOnlineMessages;
        readonly Dictionary<string, long> findPrivateUpdates = new();
        readonly Dictionary<string, string[]> findRemoteGroups = new();
        readonly Dictionary<string, (double start, int count)> findPacketLimits = new();
        readonly Dictionary<string, (string id, double start, bool warmed)> findProbes = new();
        readonly Dictionary<string, (int ms, double expires)> findLatency = new();
        const double FindProbeBurstSeconds = 2;
        const double FindIncomingProbeCooldownSeconds = 6;
        const double FindPresenceRefreshSeconds = 60;
        const double FindPresenceRetrySeconds = 30;
        const string FindWaitingForAdmission = "Waiting for private lobby approval...";
        (string host, string room, string id, string proof, double expires) findAdmission;
        double findNextOnlineTick, findNextSearch, findProbeFastUntil, findNextIncomingProbeBurst;
        double findNextPresenceRequest;
        string findPublished, findPresenceRequestSignature, findPrivatePublished, findGroupPublished;
        bool findOnlineRefreshing, findOnlineDirty;

        void TickFindOnline()
        {
            double now = Time.realtimeSinceStartupAsDouble;
            if (findOnline == null || now < findNextOnlineTick) return;
            findNextOnlineTick = now + (findAvailable && now < findProbeFastUntil ? .01 : .1);
            findOnline.Tick();
            findOnlineMessages?.Receive();
            if (findOnlineDirty || findOnline.UserId != null && findNextPresenceRequest > 0 && now >= findNextPresenceRequest)
                RefreshFindOnline();
            if (findAdmission.id != null && Time.realtimeSinceStartupAsDouble >= findAdmission.expires)
            {
                findAdmission = default;
                if (page == Page.FindPlayers)
                    ReportFindOnline("The host did not approve access. Try again if the private lobby is still open.");
                else if (findBanner == FindWaitingForAdmission) findBanner = null;
            }
            if (findProbes.Count != 0)
            {
                foreach (var target in findProbes.Where(entry => now - entry.Value.start >= 10).Select(entry => entry.Key).ToArray())
                {
                    findProbes.Remove(target);
                    findLatency[target] = (0, now + 30);
                    if (page == Page.FindPlayers && !IsTyping) dirty = true;
                }
            }
        }

        void RefreshFindOnline()
        {
            bool searching = FindTracksAlerts || FindDirectoryOpen;
            bool named = !string.IsNullOrWhiteSpace(name) && !name.Equals("PLAYER", StringComparison.OrdinalIgnoreCase);
            if (!named && (findAvailable || findMode != 1)) return;
            if (findOnline == null)
            {
                if (!searching && findHostLink == null && !R.InMatch) return;
                try
                {
                    findOnline = new FindPlayersEosConnection(FindOnlineConfig, OzForkVersion.Number);
                    findOnline.SignInCompleted += FindSignedIn;
                }
                catch (Exception error) when (error is InvalidOperationException || error is DllNotFoundException ||
                    error is EntryPointNotFoundException || error is BadImageFormatException)
                {
                    ReportFindOnline("Epic Online Services is unavailable. Use Multiplayer Options to play online or over TCP/IP.");
                    return;
                }
            }
            if (findOnline.UserId == null)
            {
                findOnline.SignIn(named ? FindPlayersText.Clean(name, 32) : "OpenZ Player");
                return;
            }
            if (findOnlineRefreshing)
            {
                findOnlineDirty = true;
                return;
            }

            findOnlineDirty = false;
            var self = CurrentFindPlayer();
            var game = CurrentFindGame();
            PublishFindGroup();
            PublishPrivateGame(game);
            if (game?.isPublic != true) game = null;
            if (game != null) game.guests.Clear();
            string signature = self.available || self.InMatch || game != null
                ? string.Join("|", self.name, self.build, self.activity, self.available, JsonUtility.ToJson(game)) : "";
            double now = Time.realtimeSinceStartupAsDouble;
            if (ShouldRequestFindPresence(signature, now))
            {
                var connection = findOnline;
                findOnlineRefreshing = true;
                findNextPresenceRequest = 0;
                findPresenceRequestSignature = signature;
                void Published(Result result)
                {
                    if (findOnline != connection) return;
                    findOnlineRefreshing = false;
                    if (result == Result.Success)
                    {
                        findPublished = signature;
                        findNextPresenceRequest = signature.Length == 0 ? 0 : Time.realtimeSinceStartupAsDouble + FindPresenceRefreshSeconds;
                    }
                    else
                    {
                        findPublished = null;
                        findNextPresenceRequest = Time.realtimeSinceStartupAsDouble + FindPresenceRetrySeconds;
                        ReportFindOnline("Find Players could not update your availability (" + result + ").");
                    }
                }
                if (signature.Length == 0) findOnlinePresence.Withdraw(Published);
                else findOnlinePresence.Publish(self, game, Published);
            }
            if (!searching || now < findNextSearch) return;
            findNextSearch = now + 30;
            var searchConnection = findOnline;
            findOnlinePresence.Search(findCompatibility, (result, state) =>
            {
                if (findOnline != searchConnection) return;
                if (result != Result.Success)
                {
                    ReportFindOnline("Find Players could not refresh (" + result + ").");
                    return;
                }
                long timestamp = FindPlayersDirectory.Now;
                findPrivateUpdates.Where(entry => entry.Value < timestamp).Select(entry => entry.Key).ToList()
                    .ForEach(key => findPrivateUpdates.Remove(key));
                state.games.AddRange(findState.games.Where(room => !room.isPublic && findPrivateUpdates.ContainsKey(room.host)));
                state.invitations.AddRange(findState.invitations.Where(invitation => invitation.until >= timestamp));
                state.messages.AddRange(findState.messages.Where(message => message.until >= timestamp));
                ApplyFindDirectory(state, true, findState);
                findOnlineMessages?.RecheckPeerRequests();
            });
        }

        bool ShouldRequestFindPresence(string signature, double now)
        {
            if (signature != findPresenceRequestSignature) return true;
            if (findNextPresenceRequest > now) return false;
            return signature != findPublished || signature.Length != 0;
        }

        void FindSignedIn(Result result)
        {
            if (result != Result.Success || findOnline.UserId == null)
            {
                ReportFindOnline("Epic sign-in failed (" + result + "). Use Multiplayer Options to play online or over TCP/IP.");
                return;
            }
            if (findOnlineMessages != null)
            {
                findOnlineMessages.Listen();
                findOnlineDirty = true;
                return;
            }
            findId = findOnline.UserId.ToString();
            findOnlinePresence = new FindPlayersEosPresence(findOnline);
            findOnlineMessages = new FindPlayersEosMessages(findOnline, FindMayReceive, ReceiveFindOnline);
            findOnlineDirty = true;
            dirty = true;
        }

        bool FindMayReceive(string sender) => sender != findId &&
            (findAvailable && findState.Compatible(sender, findCompatibility) ||
                findState.invitations.Any(invitation => invitation.until >= FindPlayersDirectory.Now && invitation.response >= 0 &&
                    (invitation.from == findId && invitation.to == sender || invitation.to == findId && invitation.from == sender)));

        FindPlayersPacket FindPacket(string type, string id = null, string batch = null, string text = null, int response = 0) => new()
        {
            type = type, compatibility = findCompatibility, id = id, batch = batch, text = text, response = response
        };

        void UpdateFindOnlineSocial(Action<FindPlayersState> change, bool notify)
        {
            if (findOnlineMessages == null || findOnline.UserId == null)
            {
                ReportFindOnline("Find Players is signing in. Please try again.");
                return;
            }
            var oldInvitations = findState.invitations.ToDictionary(invitation => invitation.id, invitation => invitation.response);
            var oldMessages = findState.messages.Select(message => message.id).ToHashSet();
            change(findState);
            foreach (var invitation in findState.invitations.ToArray())
            {
                bool exists = oldInvitations.TryGetValue(invitation.id, out int response);
                if (exists && response == invitation.response) continue;
                string peer = invitation.from == findId ? invitation.to : invitation.from;
                bool withdrawal = exists && invitation.response == -1 && (response == 1 || invitation.from == findId);
                if (withdrawal && invitation.to == findId) ForgetFindGroup(peer);
                bool sent = exists
                    ? SendFindOnline(peer, FindPacket("response", invitation.id, response: invitation.response), report: !withdrawal)
                    : SendFindOnline(invitation.to, FindPacket("invite", invitation.id, invitation.batch));
                if (sent || withdrawal) continue;
                if (exists) invitation.response = response;
                else findState.invitations.Remove(invitation);
            }
            foreach (var message in findState.messages.Where(message => !oldMessages.Contains(message.id)).ToArray())
            {
                if (message.group == null)
                {
                    if (!SendFindOnline(message.to, FindPacket("message", message.id, text: message.text))) findState.messages.Remove(message);
                    continue;
                }
                var packet = FindPacket("group-message", message.id, message.group, message.text);
                bool sent = false;
                foreach (string peer in message.audience) sent |= SendFindOnline(peer, packet);
                if (!sent) findState.messages.Remove(message);
            }
            findOnlineDirty = true;
            ApplyFindDirectory(findState, notify, findState);
        }

        bool SendFindOnline(string target, FindPlayersPacket packet, bool report = true)
        {
            if ((packet.type is "invite" or "message" or "group-message") &&
                (R.InMatch || findState.players.Any(player => player.id == target && player.InMatch))) return false;
            var result = findOnlineMessages.Send(target, packet);
            if (result == Result.Success) return true;
            if (report) ReportFindOnline("Find Players could not send to " + FindName(target) + " (" + result + ").");
            return false;
        }

        void ReceiveFindOnline(string sender, FindPlayersPacket packet)
        {
            if (packet.compatibility != findCompatibility || R.InMatch && (packet.type is "invite" or "message" or "group-message")) return;
            double now = Time.realtimeSinceStartupAsDouble;
            if (!findPacketLimits.TryGetValue(sender, out var rate) || now - rate.start >= 5) rate = (now, 0);
            if (rate.count >= 12) return;
            if (findPacketLimits.Count > 240) findPacketLimits.Clear();
            findPacketLimits[sender] = (rate.start, rate.count + 1);
            var invitation = findState.invitations.FirstOrDefault(entry => entry.id == packet.id);
            switch (packet.type)
            {
                case "group-message":
                case "message":
                    bool collective = packet.type == "group-message";
                    if (collective && (packet.batch != FindGroupLeader() || !FindGroup().Contains(sender))) return;
                    if (!FindTracksAlerts || !Guid.TryParseExact(packet.id, "N", out _) ||
                        findState.messages.Any(message => message.from == sender && message.id == packet.id)) return;
                    string messageText = FindPlayersText.Clean(packet.text, 160);
                    if (messageText.Length == 0) return;
                    findState.messages.Add(new FindMessage { id = packet.id, from = sender, senderName = FindName(sender), text = messageText,
                        to = collective ? null : findId, group = collective ? packet.batch : null,
                        read = !collective && page == Page.FindPlayers && !findGames && findDialog == FindDialog.None &&
                            findChatGroup == null && (findChatTarget == null || findChatTarget == sender),
                        audience = collective ? new[] { findId } : null, until = FindPlayersDirectory.Expires(30) });
                    if (findState.messages.Count > 250) findState.messages.RemoveAt(0);
                    break;
                case "invite":
                    if (!findAvailable || invitation != null || !Guid.TryParseExact(packet.id, "N", out _) ||
                        !Guid.TryParseExact(packet.batch, "N", out _)) return;
                    if (findState.invitations.Count >= 100) return;
                    // A fresh invitation from the same host also recovers a missed withdrawal.
                    var replaced = findState.invitations.Where(entry => entry.from == sender && entry.to == findId && entry.response >= 0);
                    foreach (var entry in replaced) entry.response = -1;
                    ForgetFindGroup(sender);
                    findState.invitations.Add(new FindInvitation { id = packet.id, batch = packet.batch, from = sender, to = findId,
                        until = FindPlayersDirectory.Expires(10) });
                    break;
                case "response":
                    if (invitation == null || invitation.response < 0 || invitation.until < FindPlayersDirectory.Now) return;
                    bool fromGuest = invitation.from == findId && invitation.to == sender;
                    bool fromHost = invitation.to == findId && invitation.from == sender;
                    if (packet.response == 1 ? !fromGuest || invitation.response != 0 :
                        packet.response != -1 || !fromGuest && !fromHost) return;
                    invitation.response = packet.response;
                    if (fromHost) ForgetFindGroup(sender);
                    findOnlineDirty = true;
                    break;
                case "private-game":
                    if (!findState.Accepted(findId).Any(entry => entry.from == sender && entry.to == findId)) return;
                    var game = FindPlayersText.ReadGame(packet.text, sender, FindName(sender), findCompatibility);
                    findState.games.RemoveAll(room => !room.isPublic && room.host == sender);
                    if (game != null && !game.isPublic)
                    {
                        game.guests.Add(findId);
                        findState.games.Add(game);
                        findPrivateUpdates[sender] = FindPlayersDirectory.Expires(2);
                    }
                    else findPrivateUpdates.Remove(sender);
                    break;
                case "group":
                    if (!findState.Accepted(findId).Any(entry => entry.from == sender && entry.to == findId)) return;
                    var group = (packet.text ?? "").Split(',').Where(id => id.Length == 32 && id.All(Uri.IsHexDigit))
                        .Distinct().Take(8).ToArray();
                    if (!group.Contains(findId) || !group.Contains(sender)) return;
                    findRemoteGroups[sender] = group;
                    break;
                case "admission-request":
                    _ = ApproveFindAdmission(sender, packet);
                    return;
                case "admission-approved":
                    CompleteFindAdmission(sender, packet);
                    return;
                case "probe":
                    if (R.InMatch || !findAvailable || !Guid.TryParseExact(packet.id, "N", out _)) return;
                    AcceptIncomingFindProbeBurst(now);
                    SendFindOnline(sender, FindPacket("probe-reply", packet.id), report: false);
                    return;
                case "probe-reply":
                    if (!findProbes.TryGetValue(sender, out var probe) || probe.id != packet.id) return;
                    findProbes.Remove(sender);
                    if (!probe.warmed)
                    {
                        StartFindProbe(sender, warmed: true);
                        return;
                    }
                    findLatency[sender] = (Math.Max(1, (int)Math.Round((now - probe.start) * 1000)), now + 120);
                    if (page == Page.FindPlayers && !IsTyping) dirty = true;
                    return;
                default: return;
            }
            ApplyFindDirectory(findState, true, findState);
        }

        void ForgetFindGroup(string host)
        {
            findRemoteGroups.Remove(host);
            findPrivateUpdates.Remove(host);
            findState.games.RemoveAll(game => !game.isPublic && game.host == host);
            if (findAdmission.host != host) return;
            findAdmission = default;
            if (findBanner == FindWaitingForAdmission) findBanner = null;
        }

        void RequestFindAdmission(FindGame game)
        {
            if (findAdmission.id != null || findOnlineMessages == null ||
                !findState.Accepted(findId).Any(entry => entry.from == game.host && entry.to == findId)) return;
            var bytes = new byte[32];
            using (var random = RandomNumberGenerator.Create()) random.GetBytes(bytes);
            string proof = BitConverter.ToString(bytes).Replace("-", "");
            string hash;
            using (var sha = SHA256.Create())
                hash = BitConverter.ToString(sha.ComputeHash(Encoding.ASCII.GetBytes(proof))).Replace("-", "");
            string id = Guid.NewGuid().ToString("N");
            if (SendFindOnline(game.host, FindPacket("admission-request", id, game.invitation, hash)))
            {
                findAdmission = (game.host, game.invitation, id, proof, Time.realtimeSinceStartupAsDouble + 20);
                ReportFindOnline(FindWaitingForAdmission);
            }
        }

        async System.Threading.Tasks.Task ApproveFindAdmission(string sender, FindPlayersPacket packet)
        {
            var room = CurrentFindGame();
            if (room == null || room.isPublic || room.invitation != packet.batch ||
                !Guid.TryParseExact(packet.id, "N", out _) ||
                packet.text == null || packet.text.Length != 64 || packet.text.Any(c => !"0123456789ABCDEF".Contains(c)) ||
                !room.guests.Contains(sender)) return;
            var messages = findOnlineMessages;
            try
            {
                if (await R.ApproveFindAdmission(room.invitation, sender, packet.text) && messages == findOnlineMessages)
                    SendFindOnline(sender, FindPacket("admission-approved", packet.id, room.invitation), report: false);
            }
            catch (Exception error) when (error is IOException || error is System.Net.Http.HttpRequestException ||
                error is OperationCanceledException || error is ObjectDisposedException)
            {
                // A failed or canceled service request must not approve the guest.
            }
        }

        void CompleteFindAdmission(string sender, FindPlayersPacket packet)
        {
            var pending = findAdmission;
            if (pending.id == null || pending.host != sender || pending.id != packet.id || pending.room != packet.batch ||
                Time.realtimeSinceStartupAsDouble >= pending.expires) return;
            findAdmission = default;
            if (findBanner == FindWaitingForAdmission) findBanner = null;
            if (page != Page.FindPlayers || R.Connected || R.Connecting || R.InMatch ||
                !findState.Accepted(findId).Any(entry => entry.from == sender && entry.to == findId)) return;
            findHandoff = true;
            findJoinedHost = sender;
            R.ConnectOnline(name, false, pending.room, admissionProof: pending.proof);
        }

        void PublishFindGroup()
        {
            if (findOnlineMessages == null) return;
            var guests = findState.Accepted(findId).Where(invitation => invitation.from == findId)
                .Select(invitation => invitation.to).Distinct().Take(7).ToArray();
            string signature = string.Join(",", guests.Prepend(findId));
            if (signature == findGroupPublished) return;
            bool sent = true;
            foreach (string guest in guests) sent &= SendFindOnline(guest, FindPacket("group", text: signature), report: false);
            if (sent) findGroupPublished = signature;
        }

        void AccelerateFindProbe(double now)
        {
            // Exclude the normal background polling interval from the warmed round trip.
            findProbeFastUntil = Math.Max(findProbeFastUntil, now + FindProbeBurstSeconds);
            findNextOnlineTick = Math.Min(findNextOnlineTick, now + .01);
        }

        void AcceptIncomingFindProbeBurst(double now)
        {
            if (now < findNextIncomingProbeBurst) return;
            findNextIncomingProbeBurst = now + FindIncomingProbeCooldownSeconds;
            AccelerateFindProbe(now);
        }

        void StartFindProbe(string sender, bool warmed = false)
        {
            double now = Time.realtimeSinceStartupAsDouble;
            if (!findAvailable || findOnlineMessages == null || findProbes.ContainsKey(sender) || findProbes.Count >= 3 ||
                !warmed && findLatency.TryGetValue(sender, out var latency) && latency.expires > now) return;
            string id = Guid.NewGuid().ToString("N");
            if (SendFindOnline(sender, FindPacket("probe", id), report: false))
            {
                findProbes[sender] = (id, now, warmed);
                if (warmed) AccelerateFindProbe(now);
            }
            else findLatency[sender] = (0, now + 30);
            dirty = true;
        }

        void PublishPrivateGame(FindGame game)
        {
            if (findOnlineMessages == null) return;
            var guests = findState.Accepted(findId).Where(invitation => invitation.from == findId)
                .Select(invitation => invitation.to).Distinct().Take(7).ToArray();
            if (guests.Length == 0) return;
            if (game?.isPublic == true) game = null;
            if (game != null) game.guests.Clear();
            string json = game == null ? "" : JsonUtility.ToJson(game);
            string signature = json + string.Concat(guests);
            if (signature == findPrivatePublished && Time.realtimeSinceStartupAsDouble < findNextSearch) return;
            bool sent = true;
            foreach (string guest in guests) sent &= SendFindOnline(guest, FindPacket("private-game", text: json), report: false);
            if (sent) findPrivatePublished = signature;
        }

        void ReportFindOnline(string message)
        {
            findBanner = message;
            if (FindDirectoryOpen) dirty = true;
        }

        void EndFindOnline()
        {
            findOnlineDirty = false;
            if (findOnline != null) findOnline.SignInCompleted -= FindSignedIn;
            findOnlineMessages?.Dispose();
            findOnlinePresence?.Withdraw(_ => { });
            findOnline?.Tick();
            findOnline?.Dispose();
            findOnline = null;
            findOnlineMessages = null;
            findOnlinePresence = null;
            findOnlineDirty = findOnlineRefreshing = false;
            findNextSearch = findNextOnlineTick = findProbeFastUntil = findNextIncomingProbeBurst = 0;
            findNextPresenceRequest = 0;
            findPublished = findPresenceRequestSignature = findPrivatePublished = findGroupPublished = null;
            findPrivateUpdates.Clear();
            findRemoteGroups.Clear();
            findPacketLimits.Clear();
            findProbes.Clear();
            findLatency.Clear();
            findAdmission = default;
        }
#endif
        IEnumerable<string> FindRemoteGroup(string lead)
        {
#if OPENZ_EOS
            if (findRemoteGroups.TryGetValue(lead, out var group)) return group;
#endif
            return Array.Empty<string>();
        }

        string FindConnectionLabel(string player)
        {
#if OPENZ_EOS
            if (findProbes.ContainsKey(player)) return "Measuring";
            if (findLatency.TryGetValue(player, out var reading) && reading.expires > Time.realtimeSinceStartupAsDouble)
                return reading.ms <= 0 ? "Unavailable" : reading.ms + " ms / " +
                    (reading.ms >= 160 ? "Poor" : reading.ms >= 95 ? "Fair" : "Good");
#endif
            return "Check ping";
        }

        void CheckFindConnection(string player)
        {
#if OPENZ_EOS
            StartFindProbe(player);
#endif
        }
    }
}

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;

namespace OpenZ.Multiplayer
{
    internal sealed partial class SkirmishOnline
    {
        internal const int TcpReconnectSeconds = 30;
        const int MaxTcpGuests = 7;
        readonly object tcpGate;
        readonly TcpListener tcpListener;
        readonly Dictionary<int, IPAddress> tcpBans;
        readonly string tcpAddress, tcpToken;
        bool tcpLocked;
        readonly TcpLan[] tcpLans;
        readonly UdpClient[] announcers;
        double nextAnnouncement;
        int nextTcpId = 2;

        internal bool IsTcp => tcpGate != null;
        internal int ListeningTcpPort => ((IPEndPoint)tcpListener.LocalEndpoint).Port;
        internal bool TcpRemovedByHost => IsTcp && !IsHost && Remotes[0].Tcp.RemovedByHost;

        SkirmishOnline(int id, string secret, string fingerprint, string name, int port,
            CancellationToken cancel, string address = null, string token = null, bool loopbackOnly = false, TcpLan[] lans = null)
        {
            Id = id;
            epoch = 1;
            this.secret = secret;
            this.fingerprint = fingerprint;
            this.name = name;
            tcpAddress = address;
            tcpToken = token;
            tcpGate = new object();
            if (IsHost)
            {
                tcpBans = new Dictionary<int, IPAddress>();
                if (!loopbackOnly && lans != null && lans.Length > 0)
                {
                    tcpLans = lans;
                    announcers = new UdpClient[lans.Length];
                }
                tcpListener = new TcpListener(loopbackOnly ? IPAddress.Loopback : IPAddress.Any, port);
                tcpListener.Start(MaxTcpGuests);
            }
            stop = CancellationTokenSource.CreateLinkedTokenSource(cancel);
        }

        internal static SkirmishOnline HostTcp(int port, string secret, string fingerprint, string name, CancellationToken cancel,
            bool loopbackOnly = false, TcpLan[] lans = null)
        {
            var room = new SkirmishOnline(1, secret, fingerprint, name, port, cancel, loopbackOnly: loopbackOnly, lans: lans);
            _ = room.ListenTcp();
            return room;
        }

        internal static async Task<IDuelPeer> JoinTcp(string address, int port, string secret, string fingerprint,
            string name, CancellationToken cancel)
        {
            string token = DuelTcpPeer.NewInvitationSecret();
            DuelTcpPeer guest;
            try
            {
                guest = await DuelTcpPeer.ConnectAsync(address, port, secret, fingerprint, name, cancel, token).ConfigureAwait(false);
            }
            catch (SocketException error) when (!cancel.IsCancellationRequested &&
                error.SocketErrorCode == SocketError.ConnectionRefused)
            {
                // A just-created host may still be starting its listener. No handshake took place.
                await Task.Delay(700, cancel).ConfigureAwait(false);
                guest = await DuelTcpPeer.ConnectAsync(address, port, secret, fingerprint, name, cancel, token).ConfigureAwait(false);
            }
            var room = new SkirmishOnline(guest.ParticipantId, secret, fingerprint, name, port, cancel, address, token);
            room.remotes = new[] { new Link(room, new SkirmishSignal.Member { id = 1, name = "" }) { Tcp = guest } };
            return room;
        }

        internal async Task<IDuelPeer> ReconnectTcp(int port) =>
            await DuelTcpPeer.ConnectAsync(tcpAddress, port, secret, fingerprint, name, stop.Token, tcpToken, Id).ConfigureAwait(false);

        internal bool RestoreTcpHost(DuelTcpPeer host)
        {
            if (host.ParticipantId != Id) { host.Dispose(); return false; }
            // Keep the guest room link and the identity used by lobby and battlefield commands.
            Interlocked.Increment(ref epoch);
            Volatile.Write(ref remotes, new[] { new Link(this, new SkirmishSignal.Member { id = 1, name = "" }) { Tcp = host } });
            return true;
        }

        async Task ListenTcp()
        {
            while (!stop.IsCancellationRequested)
            {
                DuelTcpPeer guest;
                try
                {
                    guest = await DuelTcpPeer.AcceptAsync(tcpListener, secret, fingerprint, stop.Token, AdmitTcp).ConfigureAwait(false);
                }
                catch (Exception) when (stop.IsCancellationRequested) { return; }
                catch (Exception error) when (error is IOException || error is SocketException || error is ObjectDisposedException ||
                    error is OperationCanceledException || error is ArgumentException) { continue; }
                catch (Exception error)
                {
                    failure = error.Message;
                    Dispose();
                    return;
                }
                lock (tcpGate)
                {
                    if (!closed && guest.ParticipantId >= 2 && !tcpBans.ContainsValue(guest.RemoteAddress))
                    {
                        if (guest.ReconnectId != 0 && links.TryGetValue(guest.ParticipantId, out var link) && link.Tcp.Closed)
                        {
                            link.Tcp = guest;
                            link.TcpDisconnectedAt = -1;
                            link.TcpResync = true;
                            continue;
                        }
                        if (guest.ReconnectId == 0 && !tcpLocked && links.Count < MaxTcpGuests)
                        {
                            links.Add(guest.ParticipantId, new Link(this, new SkirmishSignal.Member
                                { id = guest.ParticipantId, name = guest.RemoteName }) { Tcp = guest });
                            PublishTcpLinks();
                            continue;
                        }
                    }
                    guest.Dispose();
                }
            }
        }

        int AdmitTcp(DuelTcpPeer guest)
        {
            lock (tcpGate)
            {
                if (closed || tcpBans.ContainsValue(guest.RemoteAddress)) return 0;
                if (guest.ReconnectId != 0)
                    return tcpLocked && links.TryGetValue(guest.ReconnectId, out var prior) && prior.Closed &&
                        DuelTcpPeer.SameSecret(prior.Tcp.ParticipantToken, guest.ParticipantToken) ? prior.Id : 0;
                return !tcpLocked && links.Count < MaxTcpGuests ? nextTcpId++ : 0;
            }
        }

        void PublishTcpLinks() => Volatile.Write(ref remotes, links.Values.OrderBy(link => link.Id).ToArray());

        internal bool PollTcpHost(double now, bool allowReconnect)
        {
            lock (tcpGate)
            {
                if (tcpLans != null && !closed && !tcpLocked && links.Count < MaxTcpGuests && now >= nextAnnouncement)
                {
                    nextAnnouncement = now + 1;
                    int port = ListeningTcpPort;
                    for (int i = 0; i < tcpLans.Length; i++)
                    {
                        try { announcers[i] = tcpLans[i].Announce(port, announcers[i]); }
                        catch (SocketException) { announcers[i] = null; }
                    }
                }
                bool changed = false, resync = false;
                foreach (var link in Remotes)
                {
                    if (link.TcpResync)
                    {
                        link.TcpResync = link.StallReported = false;
                        link.LastPacketAt = now;
                        resync = true;
                    }
                    if (!link.Closed) continue;
                    if (link.TcpDisconnectedAt < 0) link.TcpDisconnectedAt = now;
                    if (allowReconnect && now - link.TcpDisconnectedAt < TcpReconnectSeconds) continue;
                    links.Remove(link.Id);
                    changed = true;
                }
                if (changed) PublishTcpLinks();
                return resync;
            }
        }

        void SetTcpLocked(bool locked)
        {
            lock (tcpGate) tcpLocked = locked;
        }

        void RemoveTcpParticipant(int id, bool ban, string note)
        {
            lock (tcpGate)
            {
                if (!links.Remove(id, out var link)) return;
                if (ban)
                {
                    tcpBans[id] = link.Tcp.RemoteAddress;
                    Volatile.Write(ref bans, Bans.Append(new SkirmishSignal.Member { id = id, name = link.RemoteName }).ToArray());
                }
                string message = ban ? BanReason : KickReason;
                if (!string.IsNullOrWhiteSpace(note))
                    message += " " + new string(note.Take(160).Where(c => !char.IsControl(c)).ToArray());
                _ = link.Tcp.RemoveAsync(message);
                PublishTcpLinks();
            }
        }

        void UnbanTcp(int id)
        {
            lock (tcpGate)
            {
                tcpBans.Remove(id);
                Volatile.Write(ref bans, Bans.Where(entry => entry.id != id).ToArray());
            }
        }

        void DisposeTcp()
        {
            lock (tcpGate)
            {
                if (announcers != null)
                    foreach (var sender in announcers) sender?.Dispose();
                tcpListener?.Stop();
                foreach (var link in Remotes) link.Dispose();
                links.Clear();
                if (IsHost) PublishTcpLinks();
            }
        }
    }
}

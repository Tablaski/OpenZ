using System;
using System.Collections.Concurrent;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace OpenZ.Multiplayer
{
    /// <summary>
    /// One authenticated remote seat. Socket tasks never touch Unity or the simulation.
    /// Bounded queues disconnect a stalled peer instead of retaining unlimited snapshots.
    /// The main thread owns lobby, authority and application of received packets.
    /// </summary>
    public sealed class DuelTcpPeer : IDuelPeer
    {
        const int QueueBudget = 8 * 1024 * 1024;
        readonly TcpClient socket;
        readonly DuelStreamConnection connection;
        readonly CancellationTokenSource stop = new CancellationTokenSource();
        readonly ConcurrentQueue<DuelPacket> incoming = new ConcurrentQueue<DuelPacket>(), outgoing = new ConcurrentQueue<DuelPacket>();
        readonly SemaphoreSlim wake = new SemaphoreSlim(0);
        int receivedBytes, queuedBytes, disposed;
        long sentBytes, readBytes, statePayloadBytesSent;
        public int PendingSendBytes => Volatile.Read(ref queuedBytes);
        public int PendingReceiveBytes => Volatile.Read(ref receivedBytes);
        public string RemoteName { get; private set; }
        public string Failure { get; private set; }
        internal bool RemovedByHost { get; private set; }
        public bool Closed => Volatile.Read(ref disposed) != 0;
        public long BytesSent => Interlocked.Read(ref sentBytes);
        public long BytesReceived => Interlocked.Read(ref readBytes);
        public long StatePayloadBytesSent => Interlocked.Read(ref statePayloadBytesSent);
        public IPAddress RemoteAddress { get; }
        internal int ParticipantId { get; private set; }
        internal int ReconnectId { get; private set; }
        internal string ParticipantToken { get; private set; }
        const int ParticipantHeaderSize = 32 + sizeof(int);

        DuelTcpPeer(TcpClient socket)
        {
            this.socket = socket; socket.NoDelay = true;
            RemoteAddress = ((IPEndPoint)socket.Client.RemoteEndPoint).Address;
            connection = new DuelStreamConnection(socket.GetStream());
        }

        public static string NewInvitationSecret()
        {
            var bytes = new byte[24];
            using (var random = System.Security.Cryptography.RandomNumberGenerator.Create()) random.GetBytes(bytes);
            return Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
        }

        public static Task<DuelTcpPeer> AcceptAsync(TcpListener listener, string secret, string fingerprint, CancellationToken cancel) =>
            AcceptAsync(listener, secret, fingerprint, cancel, null);

        internal static async Task<DuelTcpPeer> AcceptAsync(TcpListener listener, string secret, string fingerprint,
            CancellationToken cancel, Func<DuelTcpPeer, int> admit)
        {
            using (cancel.Register(() => listener.Stop()))
            {
                var socket = await listener.AcceptTcpClientAsync().ConfigureAwait(false);
                var peer = new DuelTcpPeer(socket);
                try
                {
                    using (var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancel))
                    {
                        timeout.CancelAfter(TimeSpan.FromSeconds(8));
                        using (timeout.Token.Register(() => socket.Close()))
                        {
                            var hello = await peer.connection.ReceiveAsync(timeout.Token).ConfigureAwait(false);
                            if (hello.Kind != DuelMessage.Hello) throw new InvalidDataException("Expected duel handshake.");
                            byte[] payload = hello.Payload;
                            if (admit != null)
                            {
                                if (payload.Length <= ParticipantHeaderSize || payload.Length > ParticipantHeaderSize + 512)
                                    throw new InvalidDataException("Invalid TCP/IP lobby handshake.");
                                peer.ParticipantToken = Encoding.ASCII.GetString(payload, 0, 32);
                                if (!ValidParticipantToken(peer.ParticipantToken))
                                    throw new InvalidDataException("Invalid TCP/IP lobby identity.");
                                peer.ReconnectId = BitConverter.ToInt32(payload, 32);
                                payload = payload[ParticipantHeaderSize..];
                            }
                            string[] fields = DecodeHello(payload);
                            if (!SameSecret(secret, fields[0]) || fields[1] != fingerprint)
                                throw new InvalidDataException("Invitation or game version does not match.");
                            peer.RemoteName = fields[2];
                            byte[] welcome = Array.Empty<byte>();
                            if (admit != null)
                            {
                                peer.ParticipantId = admit(peer);
                                welcome = BitConverter.GetBytes(peer.ParticipantId);
                            }
                            await peer.connection.SendAsync(new DuelPacket(DuelMessage.Welcome, welcome), timeout.Token).ConfigureAwait(false);
                        }
                    }
                    if (admit == null || peer.ParticipantId >= 2) peer.Start();
                    return peer;
                }
                catch { peer.Dispose(); throw; }
            }
        }

        public static Task<DuelTcpPeer> ConnectAsync(string host, int port, string secret, string fingerprint, string name, CancellationToken cancel) =>
            ConnectAsync(host, port, secret, fingerprint, name, cancel, null);

        internal static async Task<DuelTcpPeer> ConnectAsync(string host, int port, string secret, string fingerprint,
            string name, CancellationToken cancel, string participantToken, int reconnectId = 0)
        {
            var socket = new TcpClient();
            try
            {
                using (var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancel))
                {
                    timeout.CancelAfter(TimeSpan.FromSeconds(10));
                    using (timeout.Token.Register(() => socket.Close()))
                    {
                        await socket.ConnectAsync(host, port).ConfigureAwait(false);
                        var peer = new DuelTcpPeer(socket);
                        byte[] hello = EncodeHello(secret, fingerprint, name);
                        if (participantToken != null)
                        {
                            if (!ValidParticipantToken(participantToken)) throw new ArgumentException("Invalid TCP/IP lobby identity.");
                            byte[] roomHello = new byte[ParticipantHeaderSize + hello.Length];
                            Encoding.ASCII.GetBytes(participantToken, 0, 32, roomHello, 0);
                            BitConverter.GetBytes(reconnectId).CopyTo(roomHello, 32);
                            hello.CopyTo(roomHello, ParticipantHeaderSize);
                            hello = roomHello;
                        }
                        await peer.connection.SendAsync(new DuelPacket(DuelMessage.Hello, hello), timeout.Token).ConfigureAwait(false);
                        var welcome = await peer.connection.ReceiveAsync(timeout.Token).ConfigureAwait(false);
                        if (welcome.Kind != DuelMessage.Welcome || welcome.Payload.Length != (participantToken == null ? 0 : sizeof(int)))
                            throw new InvalidDataException("Host rejected handshake.");
                        if (participantToken != null)
                        {
                            peer.ParticipantId = BitConverter.ToInt32(welcome.Payload, 0);
                            if (peer.ParticipantId < 2)
                                throw new IOException("The TCP/IP lobby is full, locked, or unavailable.");
                        }
                        peer.Start(); return peer;
                    }
                }
            }
            catch { socket.Dispose(); throw; }
        }

        static bool ValidParticipantToken(string token)
        {
            if (token.Length != 32) return false;
            foreach (char c in token)
                if (!(c is >= 'a' and <= 'z' or >= 'A' and <= 'Z' or >= '0' and <= '9' or '-' or '_')) return false;
            return true;
        }

        public bool Send(DuelPacket packet)
        {
            if (packet?.Payload == null || packet.Payload.Length > DuelWire.MaxPayload) return false;
            int size = packet.Payload.Length + 12;
            if (Closed) return false;
            if (Interlocked.Add(ref queuedBytes, size) > QueueBudget)
            { Fail("Outgoing queue exceeded; peer is too slow."); return false; }
            // Ownership of payload stays with the caller, so take a stable copy before queuing.
            outgoing.Enqueue(new DuelPacket(packet.Kind, (byte[])packet.Payload.Clone(), packet.Compress)); wake.Release(); return true;
        }

        public bool TryReceive(out DuelPacket packet)
        {
            if (!incoming.TryDequeue(out packet)) return false;
            Interlocked.Add(ref receivedBytes, -packet.Payload.Length - 12); return true;
        }
        internal async Task RemoveAsync(string note)
        {
            if (Send(new DuelPacket(DuelMessage.Disconnect, Encoding.UTF8.GetBytes(note))))
            {
                try { await Task.Delay(1000, stop.Token).ConfigureAwait(false); }
                catch (OperationCanceledException) { }
            }
            Dispose();
        }

        void Start() { _ = ReadLoop(); _ = WriteLoop(); }
        async Task ReadLoop()
        {
            try
            {
                while (!Closed)
                {
                    var wirePacket = await connection.ReceiveAsync(stop.Token).ConfigureAwait(false);
                    if (wirePacket.Kind == DuelMessage.Disconnect && ParticipantToken == null && ParticipantId >= 2)
                    {
                        RemovedByHost = true;
                        Fail(wirePacket.Payload.Length <= 640 ? Encoding.UTF8.GetString(wirePacket.Payload) : "The host removed you from the lobby.");
                        return;
                    }
                    long arrival = System.Diagnostics.Stopwatch.GetTimestamp();
                    var packet = DuelWire.UnpackDelta(wirePacket);
                    int size = packet.Payload.Length + 12;
                    if (Interlocked.Add(ref receivedBytes, size) > QueueBudget) throw new IOException("Incoming queue exceeded.");
                    if (DuelWire.IsDelta(packet.Kind)) packet.ReceivedAtTicks = arrival;
                    Interlocked.Add(ref readBytes, wirePacket.Payload.Length + 12); incoming.Enqueue(packet);
                }
            }
            catch (Exception error) { if (!Closed) Fail(error.Message); }
        }
        async Task WriteLoop()
        {
            try
            {
                while (!Closed)
                {
                    await wake.WaitAsync(stop.Token).ConfigureAwait(false);
                    if (!outgoing.TryDequeue(out var packet)) continue;
                    var wirePacket = DuelWire.PackDelta(packet);
                    await connection.SendAsync(wirePacket, stop.Token).ConfigureAwait(false);
                    Interlocked.Add(ref queuedBytes, -packet.Payload.Length - 12);
                    Interlocked.Add(ref sentBytes, wirePacket.Payload.Length + 12);
                    if (DuelWire.IsDelta(packet.Kind)) Interlocked.Add(ref statePayloadBytesSent, wirePacket.Payload.Length);
                    if (packet.Kind == DuelMessage.Disconnect) { Dispose(); return; }
                }
            }
            catch (Exception error) { if (!Closed) Fail(error.Message); }
        }
        void Fail(string reason) { Failure = reason; Dispose(); }
        public void Dispose()
        {
            if (Interlocked.Exchange(ref disposed, 1) != 0) return;
            stop.Cancel(); socket.Dispose(); connection.Dispose();
            while (incoming.TryDequeue(out _)) { }
            while (outgoing.TryDequeue(out _)) { }
        }
        internal static byte[] EncodeHello(string secret, string fingerprint, string name)
        {
            byte[] bytes = Encoding.UTF8.GetBytes(secret + "\n" + fingerprint + "\n" + name);
            DecodeHello(bytes); return bytes;
        }
        internal static string[] DecodeHello(byte[] bytes)
        {
            if (bytes.Length > 512) throw new InvalidDataException("Handshake too large.");
            var fields = new UTF8Encoding(false, true).GetString(bytes).Split('\n');
            if (fields.Length != 3 || fields[0].Length != 32 || fields[1].Length > 256 || string.IsNullOrWhiteSpace(fields[1]) ||
                string.IsNullOrWhiteSpace(fields[2]) || fields[2].Length > 32)
                throw new InvalidDataException("Invalid handshake.");
            foreach (string field in fields) foreach (char c in field)
                if (char.IsControl(c)) throw new InvalidDataException("Invalid handshake text.");
            return fields;
        }
        internal static bool SameSecret(string expected, string actual)
        {
            if (expected == null || actual.Length != expected.Length) return false;
            int difference = 0; for (int i = 0; i < expected.Length; i++) difference |= expected[i] ^ actual[i];
            return difference == 0;
        }
    }
}

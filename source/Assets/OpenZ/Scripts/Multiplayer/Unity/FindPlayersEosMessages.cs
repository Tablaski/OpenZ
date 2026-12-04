#if OPENZ_EOS
using System;
using System.Text;
using Epic.OnlineServices;
using Epic.OnlineServices.P2P;
using UnityEngine;

namespace OpenZ.Multiplayer
{
    [Serializable] internal sealed class FindPlayersPacket
    {
        public string type, compatibility, id, batch, text;
        public int response;
    }

    internal sealed class FindPlayersEosMessages : IDisposable
    {
        const string SocketName = "OpenZFindPlayers1";
        const byte Channel = 34;
        readonly FindPlayersEosConnection connection;
        readonly P2PInterface p2p;
        readonly SocketId socket = new() { SocketName = SocketName };
        readonly byte[] buffer = new byte[P2PInterface.MAX_PACKET_SIZE];
        readonly Func<string, bool> allowPeer;
        readonly Action<string, FindPlayersPacket> receive;
        ulong incomingRequest;

        internal FindPlayersEosMessages(FindPlayersEosConnection connection, Func<string, bool> allowPeer,
            Action<string, FindPlayersPacket> receive)
        {
            this.connection = connection;
            this.allowPeer = allowPeer;
            this.receive = receive;
            p2p = connection.Platform.GetP2PInterface();
            Listen();
        }

        internal void Listen()
        {
            Dispose();
            var options = new AddNotifyPeerConnectionRequestOptions { LocalUserId = connection.UserId, SocketId = socket };
            incomingRequest = p2p.AddNotifyPeerConnectionRequest(ref options, null, (ref OnIncomingConnectionRequestInfo request) =>
            {
                if (request.RemoteUserId == null || !allowPeer(request.RemoteUserId.ToString())) return;
                var accept = new AcceptConnectionOptions { LocalUserId = request.LocalUserId, RemoteUserId = request.RemoteUserId, SocketId = socket };
                p2p.AcceptConnection(ref accept);
            });
        }

        internal Result Send(string target, FindPlayersPacket packet)
        {
            if (connection.UserId == null || string.IsNullOrEmpty(target)) return Result.InvalidState;
            var peer = ProductUserId.FromString(target);
            if (peer == null || !peer.IsValid()) return Result.InvalidUser;
            var data = Encoding.UTF8.GetBytes(JsonUtility.ToJson(packet));
            if (data.Length > buffer.Length) return Result.InvalidParameters;
            var options = new SendPacketOptions
            {
                LocalUserId = connection.UserId, RemoteUserId = peer, SocketId = socket, Channel = Channel,
                Data = new ArraySegment<byte>(data), Reliability = PacketReliability.ReliableOrdered, AllowDelayedDelivery = true
            };
            return p2p.SendPacket(ref options);
        }

        internal void Receive()
        {
            if (connection.UserId == null) return;
            var options = new ReceivePacketOptions
            {
                LocalUserId = connection.UserId, MaxDataSizeBytes = (uint)buffer.Length, RequestedChannel = Channel
            };
            for (int i = 0; i < 12; i++)
            {
                ProductUserId peer = null;
                SocketId incomingSocket = default;
                var result = p2p.ReceivePacket(ref options, ref peer, ref incomingSocket, out _, new ArraySegment<byte>(buffer), out uint size);
                if (result != Result.Success) return;
                if (peer == null || incomingSocket.SocketName != SocketName || size == 0 || size > buffer.Length) continue;
                string sender = peer.ToString();
                if (!allowPeer(sender)) continue;
                FindPlayersPacket packet;
                try { packet = JsonUtility.FromJson<FindPlayersPacket>(Encoding.UTF8.GetString(buffer, 0, (int)size)); }
                catch (ArgumentException) { continue; }
                if (packet != null) receive(sender, packet);
            }
        }

        public void Dispose()
        {
            if (incomingRequest != 0) p2p.RemoveNotifyPeerConnectionRequest(incomingRequest);
            incomingRequest = 0;
        }
    }
}
#endif

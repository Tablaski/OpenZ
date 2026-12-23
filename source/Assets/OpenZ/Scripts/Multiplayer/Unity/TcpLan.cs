using System;
using System.Collections.Generic;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;

namespace OpenZ.Multiplayer
{
    internal sealed class TcpLan
    {
        // Public handshake value for explicitly open rooms. Private rooms keep random invitation keys.
        internal const string OpenAccess = "OpenZ-Direct-Join-00000000000000";
        const int DiscoveryPort = 27889;
        static readonly string Prefix = RoomCompatibility.Family + "/lan1/";
        internal readonly string Name;
        internal readonly IPAddress Address;
        readonly uint mask, network;
        readonly IPEndPoint broadcast;
        internal bool CanDiscover => broadcast != null;

        static uint Number(IPAddress ip)
        {
            var b = ip.GetAddressBytes();
            return (uint)b[0] << 24 | (uint)b[1] << 16 | (uint)b[2] << 8 | b[3];
        }

        internal TcpLan(string name, IPAddress address, IPAddress subnet)
        {
            Name = name;
            Address = address;
            if (subnet == null || subnet.AddressFamily != AddressFamily.InterNetwork) return;
            mask = Number(subnet);
            network = Number(address) & mask;
            uint last = network | ~mask;
            // Only contiguous, broadcast-capable subnets wholly inside RFC 1918 ranges.
            if ((~mask & (~mask + 1u)) != 0 || ~mask < 3 ||
                !(network >= 0x0a000000 && last <= 0x0affffff ||
                  network >= 0xac100000 && last <= 0xac1fffff ||
                  network >= 0xc0a80000 && last <= 0xc0a8ffff)) return;
            broadcast = new IPEndPoint(new IPAddress(new byte[] {
                (byte)(last >> 24), (byte)(last >> 16), (byte)(last >> 8), (byte)last }), DiscoveryPort);
        }

        internal bool Contains(IPAddress ip)
        {
            if (!CanDiscover || ip.AddressFamily != AddressFamily.InterNetwork) return false;
            uint value = Number(ip);
            return (value & mask) == network && value != network && value != (network | ~mask);
        }

        internal static List<TcpLan> Networks()
        {
            var result = new List<TcpLan>();
            try
            {
                foreach (var adapter in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (adapter.OperationalStatus != OperationalStatus.Up || adapter.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
                    try
                    {
                        foreach (var item in adapter.GetIPProperties().UnicastAddresses)
                            if (item.Address.AddressFamily == AddressFamily.InterNetwork && !IPAddress.IsLoopback(item.Address))
                                result.Add(new TcpLan(adapter.Name, item.Address, item.IPv4Mask));
                    }
                    catch (NetworkInformationException) { }
                }
            }
            catch (Exception e) when (e is NetworkInformationException || e is NotSupportedException || e is SocketException) { }
            return result;
        }

        internal UdpClient Announce(int port, UdpClient sender)
        {
            if (sender == null)
            {
                sender = new UdpClient(new IPEndPoint(Address, 0));
                try
                {
                    sender.EnableBroadcast = true;
                    sender.Ttl = 1;
                    sender.Client.Blocking = false;
                }
                catch { sender.Dispose(); throw; }
            }
            var packet = Encoding.ASCII.GetBytes(Prefix + port);
            try { sender.Send(packet, packet.Length, broadcast); }
            catch { sender.Dispose(); throw; }
            return sender;
        }

        internal static UdpClient Listen()
        {
            var client = new UdpClient(AddressFamily.InterNetwork);
            try
            {
                client.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
                client.Client.Bind(new IPEndPoint(IPAddress.Any, DiscoveryPort));
                client.Client.Blocking = false;
                return client;
            }
            catch { client.Dispose(); throw; }
        }

        internal IPEndPoint Parse(IPAddress source, byte[] packet)
        {
            if (!Contains(source) || packet.Length <= Prefix.Length || packet.Length > Prefix.Length + 5) return null;
            string text = Encoding.ASCII.GetString(packet);
            if (!text.StartsWith(Prefix, StringComparison.Ordinal) ||
                !ushort.TryParse(text.Substring(Prefix.Length), System.Globalization.NumberStyles.None,
                    System.Globalization.CultureInfo.InvariantCulture, out var port) || port == 0) return null;
            return new IPEndPoint(source, port);
        }
    }
}

using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using UnityEngine;

namespace OpenZ.Multiplayer
{
    public sealed partial class DuelMenus
    {
        string hostIp;
        string serverIp = "", serverPort = "27888";
        List<TcpLan> networks;
        TcpLan selectedNetwork;
        bool networkDropdown;
        UdpClient scan;
        float scanUntil;
        readonly List<IPEndPoint> servers = new();
        string scanStatus = "";

        void OpenTcpMenu()
        {
            advanced = true;
            RefreshNetworks();
        }

        void RefreshNetworks()
        {
            networks = TcpLan.Networks().Where(n => n.CanDiscover).ToList();
            SelectNetwork(networks.FirstOrDefault(n => n.Address.Equals(selectedNetwork?.Address)) ??
                networks.FirstOrDefault());
        }

        void SelectNetwork(TcpLan network)
        {
            StopTcpScan();
            servers.Clear();
            scanStatus = "";
            selectedNetwork = network;
            networkDropdown = false;
            dirty = true;
        }

        void StartTcpScan()
        {
            servers.Clear();
            dirty = true;
            try
            {
                scan = TcpLan.Listen();
                scanUntil = Time.realtimeSinceStartup + 3;
                scanStatus = "Listening for LAN games...";
            }
            catch (SocketException) { scanStatus = "Cannot listen on UDP 27889. Enter the server IP and port above."; }
        }

        void StopTcpScan()
        {
            scan?.Dispose();
            scan = null;
        }

        void TickTcpScan()
        {
            if (tcpScanComplete && !(UnityEngine.InputSystem.Mouse.current?.leftButton.isPressed ?? false) &&
                !(UnityEngine.InputSystem.Mouse.current?.leftButton.wasReleasedThisFrame ?? false))
            {
                tcpScanComplete = false;
                if (advanced && page == Page.Connect) dirty = true;
            }
            if (scan == null) return;
            if (!advanced || page != Page.Connect) { StopTcpScan(); return; }
            try
            {
                for (int i = 0; i < 16 && scan.Available > 0 && servers.Count < 64; i++)
                {
                    IPEndPoint source = null;
                    var packet = scan.Receive(ref source);
                    var server = selectedNetwork.Parse(source.Address, packet);
                    if (server != null && !servers.Contains(server)) servers.Add(server);
                }
                if (Time.realtimeSinceStartup < scanUntil && servers.Count < 64) return;
                scanStatus = servers.Count == 0 ? "No games found on this network. Try another LAN or enter the IP above." :
                    "Select a game to fill in the server IP and port.";
            }
            catch (SocketException) { scanStatus = "LAN search interrupted. Try again or enter the server IP."; }
            StopTcpScan();
            // Do not replace a button between pointer-down and pointer-up when discovery finishes.
            tcpScanComplete = true;
        }

        bool tcpScanComplete;

        void BuildTcpMenu()
        {
            bool lan = selectedNetwork?.CanDiscover == true;
            Label(root, "TCP/IP", 80, 154, 300, 23, OzUi.Ink);

            var left = Panel("HOST", 80, 210, 850, 685);
            var right = Panel("JOIN", 980, 210, 850, 685);
            Input(left, "PLAYER NAME (HOST OR JOIN)", 30, 95, 760, name, v => name = v, 32);
            Input(left, "TCP PORT", 30, 200, 225, port, v => port = v, 16);
            Label(left, "Anyone who can reach this TCP port can join without a link.", 30, 275, 760, 18, OzUi.Ink);
            Label(left, "Players on your private LANs can find the game automatically.", 30, 310, 760, 17, OzUi.Muted);
            Button(left, "CREATE TCP/IP GAME", 30, 365, 760, () =>
            {
                if (!ushort.TryParse(port, out var number) || number == 0)
                { R.ReportError("Enter a TCP port between 1 and 65535."); return; }
                var adapters = TcpLan.Networks();
                hostIp = (adapters.FirstOrDefault(n => n.CanDiscover) ?? adapters.FirstOrDefault())?.Address.ToString();
                address = hostIp ?? "";
                SaveName();
                R.HostTcpGame(name, number, adapters.Where(n => n.CanDiscover).ToArray());
            }, true, DuelRuntime.IsRoomMap(OzAiMapCatalog.ThreePlayerSkirmish));
            Label(left, "Share your IP and port or copy an invitation link from the lobby.", 30, 435, 760, 17, OzUi.Muted);

            Input(right, "INVITATION (e.g. openz://join?address=192.168.1.10&port=27888&invite=...)", 30, 95, 760,
                invite, v => invite = v, 1000);
            Button(right, "PASTE", 30, 155, 180, () => { invite = GUIUtility.systemCopyBuffer.Trim(); dirty = true; });
            Button(right, "JOIN WITH INVITATION", 225, 155, 565, () => { SaveName(); R.Join(name, invite); }, true);
            Input(right, "SERVER IP", 30, 270, 515, serverIp, v => serverIp = v, 64);
            Input(right, "TCP PORT", 565, 270, 225, serverPort, v => serverPort = v, 16);
            Button(right, "JOIN BY IP", 30, 330, 760, () =>
            {
                string host = serverIp.Trim();
                if (!IPAddress.TryParse(host, out var target) || target.AddressFamily != AddressFamily.InterNetwork ||
                    target.ToString() != host || target.Equals(IPAddress.Any) || target.GetAddressBytes()[0] >= 224)
                { R.ReportError("Enter the server IPv4 address, for example 192.168.1.10."); return; }
                if (!ushort.TryParse(serverPort, out var number) || number == 0)
                { R.ReportError("Enter a TCP port between 1 and 65535."); return; }
                SaveName();
                R.JoinDirect(name, host, number);
            }, true);
            Label(right, "LAN NETWORK", 30, 393, 760, 16, OzUi.Muted);
            string choice = lan ? selectedNetwork.Address + "   " + selectedNetwork.Name : "No private IPv4 LAN";
            Button(right, (choice.Length > 35 ? choice.Substring(0, 32) + "..." : choice) + "  [v]", 30, 425, 390,
                () => { networkDropdown = true; dirty = true; }, enabled: lan);
            Button(right, "REFRESH", 430, 425, 125, RefreshNetworks);
            Button(right, "FIND LAN GAMES", 565, 425, 225, StartTcpScan, enabled: lan && scan == null);
            Label(right, !lan ? "Connect to a private IPv4 network, then refresh." :
                scanStatus == "" ? "Select a network to search for games." : scanStatus,
                30, 484, 760, 17, OzUi.Muted);
            if (scan == null && servers.Count > 0)
            {
                var list = Scroll(right, 30, 525, 760, 135, false, Math.Max(135, servers.Count * 45));
                int y = 0;
                foreach (var server in servers)
                {
                    Button(list, server.ToString(), 0, y, 760, () =>
                    {
                        serverIp = server.Address.ToString();
                        serverPort = server.Port.ToString();
                        dirty = true;
                    }, height: 42);
                    y += 45;
                }
            }
            Button(root, "BACK", 80, 950, 300, () => { advanced = false; dirty = true; });
            if (!networkDropdown) return;
            var shade = Hud.Img(root, "Network selector", new Color(0, 0, 0, .6f));
            shade.rectTransform.Fill();
            shade.raycastTarget = true;
            shade.gameObject.AddComponent<UnityEngine.UI.Button>().onClick.AddListener(() => { networkDropdown = false; dirty = true; });
            int extent = networks.Count * 52 + 52;
            var options = Scroll(root, 1010, 685 - Math.Min(520, extent), 780, Math.Min(520, extent), false, extent);
            Button(options, "CLOSE NETWORK LIST", 0, 0, 780, () => { networkDropdown = false; dirty = true; });
            int row = 1;
            foreach (var network in networks)
                Button(options, network.Address + "    " + network.Name, 0, 52 * row++, 780,
                    () => SelectNetwork(network), network == selectedNetwork);
        }
    }
}

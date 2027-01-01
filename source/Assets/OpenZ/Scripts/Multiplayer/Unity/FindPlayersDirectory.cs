using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using UnityEngine;

namespace OpenZ.Multiplayer
{
    [Serializable] internal sealed class FindPlayer
    {
        public string id, name, build, compatibility, activity, core;
        public bool available, crossVersionDm;
        internal const string MultiplayerMatch = "Playing Multiplayer";
        internal bool InMatch => activity == MultiplayerMatch;
        internal bool SupportsMessages(string protocol) => compatibility == protocol || crossVersionDm;
        internal bool MatchesGame(string protocol, string rules) =>
            compatibility == protocol && !string.IsNullOrEmpty(core) && core == rules;
        internal bool CanInvite => available && !InMatch && activity != "In Multiplayer";
        public long seen;
    }

    [Serializable] internal sealed class FindGame
    {
        public string host, name, map, format, invitation, compatibility;
        public bool isPublic, playing, allowGhosts;
        public int players, seats, connected;
        public List<string> guests = new List<string>();
        public string settings, mapName;
        // Directory-only summary. Never apply remote previews to a match.
        internal static string Describe(SkirmishRules r)
        {
            using var stream = new MemoryStream();
            using var w = new BinaryWriter(stream);
            w.Write((byte)((r.FortMissileNerf1996 ? 4 : 2) + (r.NoFortMissiles ? 1 : 0)));
            w.Write((byte)r.TerritoryCap);
            w.Write((ushort)r.FortSpeedup);
            w.Write((byte)r.VehicleTech);
            w.Write((byte)r.RobotTech);
            w.Write((byte)r.PlanningSeconds);
            w.Write((byte)r.RadarLoss);
            w.Write((byte)r.HowitzerUnprecision);
            foreach (bool value in new[] {r.ProgressiveTerritory,r.ProgressiveFort,r.FriendlyFire,r.AllForOne,
                r.DisableMoveSpeed1996,r.OpenZFortDefense,r.ReplaceFortTurrets,r.PlayerBalancingEnabled,
                r.OverrideFortTurrets,r.UseHeavy1996,r.ClassicMissileLauncher,r.ClassicDynamics,r.NerfedHowitzers}) w.Write(value);
            foreach (string type in DuelUnitRoster.Lobby) w.Write(r.Allows(type));
            foreach (string type in r.FortTurrets.Concat(r.Common).Concat(r.Extras))
                w.Write((byte)(1+Array.IndexOf(DuelUnitRoster.Lobby,type)));
            for (int i=0;i<8;i++)
            {
                w.Write(r.BuildPercent[i]);
                w.Write((byte)r.AiIdleSeconds[i]);
                w.Write((byte)r.AiFactoryCapture[i]);
            }
            return Convert.ToBase64String(stream.ToArray());
        }

        internal SkirmishRules PreviewRules()
        {
            if (string.IsNullOrEmpty(settings) || settings.Length > 288) return null;
            try
            {
                using var input = new BinaryReader(new MemoryStream(Convert.FromBase64String(settings)));
                int version = input.ReadByte();
                if (version < 1 || version > 5) return null;
                int rosterSize = DuelUnitRoster.Lobby.Length - (version == 1 ? 2 : 0);
                var r = new SkirmishRules {
                    NoFortMissiles=version == 3 || version == 5, FortMissileNerf1996=version >= 4, TerritoryCap=input.ReadByte(), FortSpeedup=input.ReadUInt16(), VehicleTech=input.ReadByte(),
                    RobotTech=input.ReadByte(), PlanningSeconds=input.ReadByte(), RadarLoss=(RadarLossRule)input.ReadByte(),
                    HowitzerUnprecision=(HowitzerSpread)input.ReadByte(), ProgressiveTerritory=input.ReadBoolean(),
                    ProgressiveFort=input.ReadBoolean(), FriendlyFire=input.ReadBoolean(), AllForOne=input.ReadBoolean(),
                    DisableMoveSpeed1996=input.ReadBoolean(), OpenZFortDefense=input.ReadBoolean(),
                    ReplaceFortTurrets=input.ReadBoolean(), PlayerBalancingEnabled=input.ReadBoolean(),
                    OverrideFortTurrets=input.ReadBoolean(), UseHeavy1996=input.ReadBoolean(),
                    CustomClassicMissileLauncher=input.ReadBoolean(), ClassicDynamics=input.ReadBoolean(),
                    NerfedHowitzers=input.ReadBoolean(), CustomRoster=true, FreeForAll=format=="Free for all"
                };
                var units = DuelUnitRoster.Lobby.Take(rosterSize).Where(_ => input.ReadBoolean()).ToArray();
                r.CustomUnits = units.Where(DuelUnitRoster.Known).ToArray();
                r.ExcludeBizon = !units.Contains("bizon");
                r.ExcludeMammoth = !units.Contains("mammoth");
                foreach (var slots in new[] { r.FortTurrets,r.Common,r.Extras })
                    for (int i=0;i<slots.Length;i++)
                    {
                        int code = input.ReadByte();
                        if (code > rosterSize) return null;
                        slots[i] = code == 0 ? "" : DuelUnitRoster.Lobby[code-1];
                    }
                for (int i=0;i<8;i++)
                {
                    r.BuildPercent[i] = input.ReadDouble();
                    r.AiIdleSeconds[i] = input.ReadByte();
                    r.AiFactoryCapture[i] = input.ReadByte();
                }
                return input.BaseStream.Position == input.BaseStream.Length && r.Valid ? r : null;
            }
            catch (Exception ex) when (ex is FormatException || ex is EndOfStreamException) { return null; }
        }

    }

    [Serializable] internal sealed class FindInvitation
    {
        public string id, batch, from, to;
        public FindGame lobby;
        public int response;
        public long until;
    }

    [Serializable] internal sealed class FindMessage
    {
        public string id, from, to, text;
        public string senderName, recipientName;
        public bool read;
        public long until;

        internal string Peer(string self) => from == self ? to : to == self ? from : null;

        internal bool Visible(string self, string target)
        {
            string peer = Peer(self);
            return peer != null && (target == null || peer == target);
        }
    }

    internal static class FindPlayersText
    {
        internal static string Clean(string value, int limit) => new string((value ?? "").Where(c =>
            !char.IsControl(c) && c != '<' && c != '>').Take(limit).ToArray()).Trim();

        internal static string Activity(string value) =>
            value is "Playing Solo" or "Playing Skirmish" or "In Multiplayer" or FindPlayer.MultiplayerMatch ? value : "Idle";

        internal static FindGame ReadGame(string value, string host, string name, string compatibility)
        {
            if (string.IsNullOrEmpty(value) || value.Length > 720 || value[0] != '{') return null;
            FindGame game;
            try { game = JsonUtility.FromJson<FindGame>(value); }
            catch (ArgumentException) { return null; }
            if (game == null || game.seats < 0 || game.seats > 8 || game.players < 0 || game.players > 8) return null;
            var code = game.invitation;
            if (code == null || code.Length != 29 || !code.StartsWith("OPNZ-", StringComparison.Ordinal) ||
                code.Skip(5).Any(character => !"0123456789ABCDEF".Contains(character))) return null;
            game.host = host;
            game.name = name;
            game.compatibility = compatibility;
            game.guests = new List<string>();
            game.map = Clean(game.map, 32);
            game.mapName = Clean(game.mapName, 56);
            game.format = game.format == "Free for all" ? game.format : "Teams";
            return game;
        }
    }

    [Serializable] internal sealed class FindPlayersState
    {
        public List<FindPlayer> players = new List<FindPlayer>();
        public List<FindGame> games = new List<FindGame>();
        public List<FindInvitation> invitations = new List<FindInvitation>();
        public List<FindMessage> messages = new List<FindMessage>();

        internal bool CanMessage(string id, string compatibility) =>
            players.Exists(player => player.id == id && player.available && !player.InMatch &&
                player.SupportsMessages(compatibility));

        internal bool Compatible(string id, string compatibility, string core) =>
            players.Exists(player => player.id == id && player.MatchesGame(compatibility, core));

        internal IEnumerable<FindGame> VisibleGames(string id, string compatibility) =>
            games.Where(game => game.host != id && game.compatibility == compatibility &&
                (game.isPublic || game.guests.Contains(id)));

        internal IEnumerable<FindInvitation> Accepted(string id) =>
            invitations.Where(invitation => invitation.response == 1 && invitation.until >= FindPlayersDirectory.Now &&
                (invitation.from == id || invitation.to == id));
    }

    // This directory is shared only by compiled games running under the same desktop account.
    // Remote discovery can implement the same operations without changing the lobby or match transport.
    internal sealed class FindPlayersDirectory : IDisposable
    {
        readonly string file;
        readonly string mutexName;
        readonly FileSystemWatcher watcher;
        int changed;
        internal FindPlayersDirectory(string folder)
        {
            Directory.CreateDirectory(folder);
            file = Path.Combine(folder, "directory.json");
            mutexName = "OpenZ-VK-FindPlayers-" + folder.Replace('/', '\\').ToUpperInvariant()
                .Aggregate(17u, (hash, character) => unchecked(hash * 31 + character)).ToString("X8");
            watcher = new FileSystemWatcher(folder, Path.GetFileName(file));
            watcher.Changed += Changed;
            watcher.Created += Changed;
            watcher.Renamed += Changed;
            watcher.EnableRaisingEvents = true;
        }

        void Changed(object sender, FileSystemEventArgs args) => Interlocked.Exchange(ref changed, 1);
        internal bool TakeChange() => Interlocked.Exchange(ref changed, 0) != 0;
        internal void RetryRead() => Interlocked.Exchange(ref changed, 1);
        public void Dispose() => watcher.Dispose();
        internal static long Now => DateTime.UtcNow.Ticks;
        internal static long Expires(int minutes) => DateTime.UtcNow.AddMinutes(minutes).Ticks;

        internal FindPlayersState Read()
        {
            FindPlayersState state = null;
            if (File.Exists(file))
            {
                using var stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
                using var reader = new StreamReader(stream);
                state = JsonUtility.FromJson<FindPlayersState>(reader.ReadToEnd());
            }
            state ??= new FindPlayersState();
            long now = Now;
            state.players.RemoveAll(player => player.seen < now - TimeSpan.FromSeconds(150).Ticks);
            state.games.RemoveAll(game => !state.players.Exists(player => player.id == game.host));
            state.invitations.RemoveAll(invitation => invitation.until < now ||
                !state.players.Exists(player => player.id == invitation.from) ||
                !state.players.Exists(player => player.id == invitation.to));
            state.messages.RemoveAll(message => message.until < now);
            return state;
        }

        internal FindPlayersState Exchange(Action<FindPlayersState> change)
        {
            using var mutex = new Mutex(false, mutexName);
            bool locked = false;
            try
            {
                try { locked = mutex.WaitOne(TimeSpan.FromSeconds(2)); }
                catch (AbandonedMutexException) { locked = true; }
                if (!locked) throw new IOException("The local directory is busy. Please try again.");
                var state = Read();
                change(state);
                Directory.CreateDirectory(Path.GetDirectoryName(file));
                string staging = file + ".new";
                File.WriteAllText(staging, JsonUtility.ToJson(state));
                if (File.Exists(file)) File.Replace(staging, file, null);
                else File.Move(staging, file);
                return state;
            }
            finally { if (locked) mutex.ReleaseMutex(); }
        }
    }
}

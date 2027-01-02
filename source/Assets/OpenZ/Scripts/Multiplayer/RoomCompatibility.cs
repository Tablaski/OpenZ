using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using OpenZ.Sim;
using UnityEngine;

namespace OpenZ.Multiplayer
{
    internal enum RoomCompatibilityIssue { None, Checking, Update, Map, Downloading }

    internal sealed class RoomAdmissionReview
    {
        internal int Id, Revision;
        internal string Name, Build, Oldest;
        internal string[] Restrictions;
        internal bool Approved;
        internal bool Covers(int revision, string[] changes) =>
            Approved && Revision == revision && Restrictions.SequenceEqual(changes);
    }

    [Serializable] internal sealed class RoomCompatibilityView
    {
        [Serializable] internal sealed class Player
        {
            public string Id, Build;
            public RoomCompatibilityIssue Issue;
        }

        public string MapHash;
        public string[] RemovedUnits;
        public Player[] Players;
        public RoomCompatibilityIssue LocalIssue;
        public bool HeavyReplaced, LauncherReplaced, DifferentBuilds, AdmissionPending;
        public string OldestBuild;

        internal bool CanReady => !AdmissionPending && LocalIssue == RoomCompatibilityIssue.None &&
            Players != null && Players.All(player => player.Issue == RoomCompatibilityIssue.None);

        internal bool Valid => (OldestBuild == null || OldestBuild.Length <= 32 && Version.TryParse(OldestBuild, out _)) &&
            Enum.IsDefined(typeof(RoomCompatibilityIssue), LocalIssue) &&
            (RoomCompatibility.IsHash(MapHash) || LocalIssue == RoomCompatibilityIssue.Map || LocalIssue == RoomCompatibilityIssue.Update) &&
            RemovedUnits != null && RemovedUnits.Length <= 256 && RemovedUnits.All(RoomCompatibility.IsId) &&
            Players != null && Players.Length <= 8 && Players.All(player => player != null && RoomCompatibility.IsId(player.Id) &&
                (player.Build == null || player.Build.Length <= 32 && Version.TryParse(player.Build, out _)) &&
                Enum.IsDefined(typeof(RoomCompatibilityIssue), player.Issue));
    }

    [Serializable] internal sealed class RoomCapabilities
    {
        [Serializable] internal sealed class Unit
        {
            public string Id, Settings;
        }

        [Serializable] internal sealed class Map
        {
            public string Id, Grid, Layout, Scene;
            public int BattlefieldState;
        }

        public int Schema;
        public string Build, Core;
        public bool SupportsFortMissileNerf1996;
        string parsedBuild;
        Version parsedVersion;
        internal Version BuildVersion
        {
            get
            {
                if (parsedBuild != Build)
                {
                    parsedBuild = Build;
                    Version.TryParse(Build, out parsedVersion);
                }
                return parsedVersion;
            }
        }
        public Unit[] Units;
        public Map[] Maps;

        Map FindMap(string id) => Array.Find(Maps, map => map.Id == id);
        internal Map GetMap(string id) => FindMap(id);

        internal bool CanReceiveMap(Map selected)
        {
            var local = FindMap(selected.Id);
            return local != null && local.BattlefieldState == selected.BattlefieldState && (local.Grid == selected.Grid ||
                !string.IsNullOrEmpty(local.Scene) && local.Scene == selected.Scene && local.Layout == selected.Layout);
        }

        internal bool Valid => Schema == 1 && Build?.Length <= 32 && Version.TryParse(Build, out _) &&
            RoomCompatibility.IsHash(Core) && Units != null && Units.Length <= 256 && Maps != null && Maps.Length <= 256 &&
            Units.All(unit => unit != null && RoomCompatibility.IsId(unit.Id) && RoomCompatibility.IsHash(unit.Settings)) &&
            Units.Select(unit => unit.Id).Distinct(StringComparer.Ordinal).Count() == Units.Length &&
            Maps.All(map => map != null && map.BattlefieldState >= 0 && RoomCompatibility.IsId(map.Id) && RoomCompatibility.IsHash(map.Grid) &&
                RoomCompatibility.IsHash(map.Layout) && (string.IsNullOrEmpty(map.Scene) || RoomCompatibility.IsHash(map.Scene))) &&
            Maps.Select(map => map.Id).Distinct(StringComparer.Ordinal).Count() == Maps.Length;
    }

    public static class RoomCompatibility
    {
        internal static readonly string Family = FamilyFor(Version.Parse(OzForkVersion.Number));

        // Keep the published 1.6 handshake intact. Later series have distinct discovery and transport IDs.
        internal static string FamilyFor(Version version) =>
            version.Major == 1 && version.Minor == 6 ? "OpenZ-VK-room-1" : "OpenZ-VK-room-1-" + version.ToString(2);

        internal static bool SameSeries(Version a, Version b) =>
            a != null && b != null && a.Major == b.Major && a.Minor == b.Minor;
        internal const string UpdateNotice = "This lobby requires a compatible build. Download the latest OpenZ-VK release on GitHub, then rejoin.";
        internal const int ManifestLimit = 96 * 1024, GridLimit = 512 * 1024;
        // Change the rules revision when shared behavior changes without a verified common representation.
        const int RulesRevision = 24;
        const string ManifestFile = "MULTIPLAYER_COMPATIBILITY.json";
        static readonly UTF8Encoding Utf8 = new UTF8Encoding(false, true);
        // Admission checks shared simulation rules only. Maps and unit differences are negotiated separately.
        internal static readonly string FamilyFingerprint = Hash(Family);
        internal static string LobbyFingerprint => Hash(FamilyFingerprint + "\n" + Local.Core);
        static RoomCapabilities local;

        internal static RoomCapabilities Local => local ??= ReadLocal();
        internal static bool IsId(string id) => id?.Length > 0 && id.Length <= 64 &&
            id.All(c => c >= 'A' && c <= 'Z' || c >= 'a' && c <= 'z' || c >= '0' && c <= '9' || c == '_');
        internal static bool IsHash(string value) => value?.Length == 64 && value.All(c => c >= '0' && c <= '9' || c >= 'A' && c <= 'F');

        static string Hash(string value) => Hash(Utf8.GetBytes(value));
        static string Hash(byte[] value)
        {
            using var sha = SHA256.Create();
            return BitConverter.ToString(sha.ComputeHash(value)).Replace("-", "");
        }

        static RoomCapabilities ReadLocal()
        {
#if !UNITY_EDITOR
            try
            {
                var path = Path.Combine(OzForkVersion.BuildOutputDirectory, ManifestFile);
                if (File.Exists(path) && new FileInfo(path).Length <= ManifestLimit)
                {
                    var manifest = JsonUtility.FromJson<RoomCapabilities>(File.ReadAllText(path, Utf8));
                    if (manifest?.Valid == true && manifest.Build == OzForkVersion.Number) return manifest;
                }
            }
            catch (Exception error) when (error is IOException || error is ArgumentException || error is UnauthorizedAccessException)
            {
                Debug.LogWarning("Could not read the multiplayer compatibility manifest: " + error.Message);
            }
#endif
            return CreateLocal();
        }

        static RoomCapabilities CreateLocal()
        {
            var unitSettings = new Dictionary<string, List<string>>(StringComparer.Ordinal);
            var global = new List<string>();
            var units = DuelUnitRoster.Tiles.Where(id => id != DuelUnitRoster.Heavy1996 || OzHeavy1996Model.Asset).ToArray();
            foreach (string row in Resources.Load<TextAsset>("OpenZ/default_settings").text.Split('\n'))
            {
                string line = row.Trim();
                if (line.Length == 0) continue;
                int end = line.Length > 5 ? line.IndexOf('.', 5) : -1;
                if (!line.StartsWith("unit.", StringComparison.Ordinal) || end < 0)
                {
                    global.Add(line);
                    continue;
                }
                string id = line.Substring(5, end - 5);
                if (!units.Contains(id) && !DuelUnitRoster.Tiles.Contains(id)) { global.Add(line); continue; }
                if (!unitSettings.TryGetValue(id, out var settings)) unitSettings.Add(id, settings = new List<string>());
                settings.Add(line);
            }

            // The Pyro Tank's production time is set in code, outside default_settings.txt.
            if (!unitSettings.TryGetValue(ZFlameTank.Type, out var flameTankSettings))
                unitSettings.Add(ZFlameTank.Type, flameTankSettings = new List<string>());
            flameTankSettings.Add("build_time=" + ZFlameTank.BuildSeconds.ToString(CultureInfo.InvariantCulture));

            return new RoomCapabilities
            {
                Schema = 1, Build = OzForkVersion.Number, SupportsFortMissileNerf1996 = true,
                Core = Hash(RulesRevision + "\n" + DuelReplica.NetworkSchema + "\n" + string.Join("\n", global)),
                Units = units.Select(id => new RoomCapabilities.Unit
                {
                    Id = id, Settings = Hash(unitSettings.TryGetValue(id, out var settings) ? string.Join("\n", settings) : "")
                }).ToArray(),
                Maps = DuelRuntime.RoomMaps.GroupBy(map => map.Id, StringComparer.Ordinal).Select(group => group.First()).Select(map =>
                {
                    byte[] data = GridBytes(map.Id);
                    return new RoomCapabilities.Map
                    {
                        Id = map.Id, Grid = Hash(data), Layout = Layout(ZMapData.FromJson(Utf8.GetString(data))),
                        BattlefieldState = DuelReplica.MapStateVersion(map.Id),
#if UNITY_EDITOR
                        Scene = Hash(UnityEditor.AssetDatabase.GetAssetDependencyHash(map.ScenePath).ToString()),
#endif
                    };
                }).ToArray()
            };
        }

#if UNITY_EDITOR
        public static void WriteBuildManifest(string outputDirectory)
        {
            var manifest = CreateLocal();
            string json = JsonUtility.ToJson(manifest);
            if (!manifest.Valid || Utf8.GetByteCount(json) > ManifestLimit)
                throw new InvalidDataException("Invalid multiplayer compatibility manifest.");
            File.WriteAllText(Path.Combine(outputDirectory, ManifestFile), json, Utf8);
        }
#endif

        internal static byte[] GridBytes(string id) => Resources.Load<TextAsset>("OpenZ/Maps/" + id + "_grid")?.bytes;

        internal static DuelPacket GridPacket(string hash, byte[] bytes)
        {
            if (bytes == null || bytes.Length == 0 || bytes.Length > GridLimit || Hash(bytes) != hash) return null;
            var payload = new byte[64 + bytes.Length];
            Utf8.GetBytes(hash, 0, hash.Length, payload, 0);
            Buffer.BlockCopy(bytes, 0, payload, 64, bytes.Length);
            return new DuelPacket(DuelMessage.RoomMapGrid, payload);
        }

        internal static bool IsGridFor(byte[] payload, string hash) => payload != null && payload.Length > 64 &&
            payload.Length <= GridLimit + 64 && IsHash(hash) && Encoding.ASCII.GetString(payload, 0, 64) == hash;

        // Only layouts already present in the compiled scene may accept shared navigation and zone data.
        static string Layout(ZMapData map)
        {
            map.classes = null;
            map.zones = null;
            return Hash(JsonUtility.ToJson(map));
        }

        internal static string VerifyGrid(byte[] packet, string expectedHash, RoomCapabilities.Map localMap)
        {
            if (!IsGridFor(packet, expectedHash) || localMap == null || string.IsNullOrEmpty(localMap.Scene)) return null;
            using var sha = SHA256.Create();
            if (BitConverter.ToString(sha.ComputeHash(packet, 64, packet.Length - 64)).Replace("-", "") != expectedHash) return null;
            try
            {
                string json = Utf8.GetString(packet, 64, packet.Length - 64);
                var map = ZMapData.FromJson(json);
                if (map == null || map.width < 1 || map.width > 512 || map.height < 1 || map.height > 512 ||
                    map.classes?.Length != map.width * map.height || map.zones == null || map.zones.Count > 4096 ||
                    map.zones.Any(zone => zone == null || zone.x < 0 || zone.y < 0 || zone.w < 1 || zone.h < 1 ||
                        zone.w > map.width || zone.h > map.height || zone.x > map.width - zone.w || zone.y > map.height - zone.h)) return null;
                var classes = new HashSet<int>(Enum.GetValues(typeof(ZClass)).Cast<ZClass>().Select(value => (int)value));
                return map.classes.All(classes.Contains) && Layout(map) == localMap.Layout ? json : null;
            }
            catch (ArgumentException) { return null; }
        }

        // Version order is informational. Even two builds with the same number can offer different units.
        internal static string OldestBuild(RoomCapabilities host, IEnumerable<RoomCapabilities> guests) =>
            guests.Select(guest => guest.Build).Append(host.Build).OrderBy(build => Version.Parse(build)).First();

        internal static RoomCompatibilityIssue CheckGuest(RoomCapabilities host, RoomCapabilities guest, RoomCapabilities.Map map,
            bool requiresFortMissileNerf1996 = false)
        {
            if (guest == null) return RoomCompatibilityIssue.Checking;
            if (guest.Core != host.Core || !SameSeries(host.BuildVersion, guest.BuildVersion) ||
                requiresFortMissileNerf1996 && !guest.SupportsFortMissileNerf1996)
                return RoomCompatibilityIssue.Update;
            if (map == null || !guest.CanReceiveMap(map)) return RoomCompatibilityIssue.Map;
            return guest.GetMap(map.Id).Grid == map.Grid ? RoomCompatibilityIssue.None : RoomCompatibilityIssue.Downloading;
        }

        // Only ask about new restrictions. Removing a peer restores the original requested options.
        internal static string[] NewRestrictions(RoomCapabilities host, RoomCapabilities guest, string[] existing) =>
            MissingUnits(host, new[] { guest }).Except(existing).Where(id => host.Units.Any(unit => unit.Id == id)).ToArray();

        internal static string[] MissingUnits(RoomCapabilities host, IEnumerable<RoomCapabilities> guests)
        {
            var common = host.Units.ToDictionary(unit => unit.Id, unit => unit.Settings, StringComparer.Ordinal);
            var offered = new HashSet<string>(DuelUnitRoster.Tiles, StringComparer.Ordinal);
            foreach (var guest in guests)
            {
                var available = guest.Units.ToDictionary(unit => unit.Id, unit => unit.Settings, StringComparer.Ordinal);
                offered.UnionWith(available.Keys);
                foreach (string id in common.Keys.ToArray())
                    if (!available.TryGetValue(id, out string settings) || settings != common[id]) common.Remove(id);
            }
            offered.ExceptWith(common.Keys);
            return offered.OrderBy(id => id, StringComparer.Ordinal).ToArray();
        }

        internal static SkirmishRules ApplyRoster(SkirmishRules requested, string[] missing)
        {
            if (missing.Length == 0) return null;
            bool Available(string unit) => !missing.Contains(unit, StringComparer.Ordinal);
            var effective = requested.Copy();
            if (!Available(DuelUnitRoster.Heavy1996)) effective.UseHeavy1996 = false;
            bool classicLauncher = requested.ClassicMissileLauncher && Available(DuelUnitRoster.MissileLauncher1996);
            var allowed = DuelUnitRoster.Lobby.Where(type => requested.Allows(type) && Available(type)).ToArray();
            if (allowed.Length != DuelUnitRoster.Lobby.Count(requested.Allows) || missing.Any(id => !DuelUnitRoster.Tiles.Contains(id)))
            {
                effective.CustomRoster = true;
                effective.ClassicUnits = false;
                effective.CustomUnits = allowed.Where(DuelUnitRoster.Known).ToArray();
                effective.ExcludeMammoth = !allowed.Contains(ZBigTanks.Mammoth);
                effective.ExcludeBizon = !allowed.Contains(ZBigTanks.Bizon);
                foreach (var slots in new[] { effective.Common, effective.Extras, effective.FortTurrets })
                    for (int i = 0; i < slots.Length; i++)
                        if (!string.IsNullOrEmpty(slots[i]) && !allowed.Contains(slots[i])) slots[i] = null;
            }
            if (effective.CustomRoster) effective.CustomClassicMissileLauncher = classicLauncher;
            else effective.SwapPresetMissileLauncher = effective.ClassicUnits ^ classicLauncher;
            return effective;
        }
    }
}

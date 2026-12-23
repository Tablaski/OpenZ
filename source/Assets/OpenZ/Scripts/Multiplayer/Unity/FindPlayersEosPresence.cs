#if OPENZ_EOS
using System;
using System.Collections.Generic;
using System.Globalization;
using Epic.OnlineServices;
using Epic.OnlineServices.Lobby;
using UnityEngine;

namespace OpenZ.Multiplayer
{
    // The advertised lobby is a directory entry owned by one player. Match seats are independent.
    internal sealed class FindPlayersEosPresence
    {
        const string Bucket = "openz-vk-find-players-v1";
        const string Compatibility = "oz_compatibility", Name = "oz_name", Build = "oz_build", Activity = "oz_activity";
        const string Available = "oz_available", Game = "oz_game", Directory = "oz_directory";
        const string GameCore = "oz_game_core";
        const string DirectMessages = "oz_dm_v1";
        const string Lease = "oz_lease_until";
        const long LeaseSeconds = 150;
        readonly FindPlayersEosConnection connection;
        readonly LobbyInterface lobbies;
        string lobbyId;
        bool changing, searching;

        internal FindPlayersEosPresence(FindPlayersEosConnection connection)
        {
            this.connection = connection;
            lobbies = connection.Platform.GetLobbyInterface();
        }

        internal void Publish(FindPlayer player, FindGame game, Action<Result> complete)
        {
            if (changing || connection.UserId == null)
            {
                complete(Result.InvalidState);
                return;
            }

            changing = true;
            if (lobbyId != null)
            {
                Update(player, game, complete);
                return;
            }

            var options = new CreateLobbyOptions
            {
                LocalUserId = connection.UserId,
                BucketId = Bucket,
                PermissionLevel = LobbyPermissionLevel.Publicadvertised,
                MaxLobbyMembers = 2,
                DisableHostMigration = true
            };
            lobbies.CreateLobby(ref options, null, (ref CreateLobbyCallbackInfo info) =>
            {
                if (info.ResultCode != Result.Success)
                {
                    DoneChanging(info.ResultCode, complete);
                    return;
                }

                lobbyId = info.LobbyId;
                Update(player, game, complete);
            });
        }

        void Update(FindPlayer player, FindGame game, Action<Result> complete)
        {
            var options = new UpdateLobbyModificationOptions { LobbyId = lobbyId, LocalUserId = connection.UserId };
            var result = lobbies.UpdateLobbyModification(ref options, out var modification);
            if (result != Result.Success)
            {
                if (result == Result.NotFound) lobbyId = null;
                DoneChanging(result, complete);
                return;
            }

            try
            {
                foreach (var attribute in new[]
                {
                    new AttributeData { Key = Directory, Value = Bucket },
                    new AttributeData { Key = Compatibility, Value = player.compatibility },
                    new AttributeData { Key = GameCore, Value = player.core ?? "-" },
                    new AttributeData { Key = DirectMessages, Value = "1" },
                    new AttributeData { Key = Name, Value = player.name },
                    new AttributeData { Key = Build, Value = player.build },
                    new AttributeData { Key = Activity, Value = player.activity },
                    new AttributeData { Key = Available, Value = player.available ? "1" : "0" },
                    new AttributeData { Key = Game, Value = game?.isPublic == true ? JsonUtility.ToJson(game) : "-" },
                    new AttributeData { Key = Lease, Value = (DateTimeOffset.UtcNow.ToUnixTimeSeconds() + LeaseSeconds).ToString(CultureInfo.InvariantCulture) }
                })
                {
                    var add = new LobbyModificationAddAttributeOptions { Attribute = attribute, Visibility = LobbyAttributeVisibility.Public };
                    result = modification.AddAttribute(ref add);
                    if (result != Result.Success)
                    {
                        DoneChanging(result, complete);
                        return;
                    }
                }

                var update = new UpdateLobbyOptions { LobbyModificationHandle = modification };
                lobbies.UpdateLobby(ref update, null, (ref UpdateLobbyCallbackInfo info) =>
                {
                    if (info.ResultCode == Result.NotFound) lobbyId = null;
                    DoneChanging(info.ResultCode, complete);
                });
            }
            finally { modification.Release(); }
        }

        internal void Withdraw(Action<Result> complete)
        {
            if (changing || connection.UserId == null)
            {
                complete(Result.InvalidState);
                return;
            }
            if (lobbyId == null)
            {
                complete(Result.Success);
                return;
            }

            changing = true;
            var options = new DestroyLobbyOptions { LocalUserId = connection.UserId, LobbyId = lobbyId };
            lobbies.DestroyLobby(ref options, null, (ref DestroyLobbyCallbackInfo info) =>
            {
                var result = info.ResultCode == Result.NotFound ? Result.Success : info.ResultCode;
                if (result == Result.Success) lobbyId = null;
                DoneChanging(result, complete);
            });
        }

        void DoneChanging(Result result, Action<Result> complete)
        {
            changing = false;
            complete(result);
        }

        internal void Search(string compatibility, Action<Result, FindPlayersState> complete)
        {
            if (searching || connection.UserId == null)
            {
                complete(Result.InvalidState, null);
                return;
            }

            var options = new CreateLobbySearchOptions { MaxResults = 200 };
            var result = lobbies.CreateLobbySearch(ref options, out var search);
            if (result != Result.Success)
            {
                complete(result, null);
                return;
            }

            result = SetFilter(search, Directory, Bucket);
            if (result != Result.Success)
            {
                search.Release();
                complete(result, null);
                return;
            }

            searching = true;
            var find = new LobbySearchFindOptions { LocalUserId = connection.UserId };
            search.Find(ref find, null, (ref LobbySearchFindCallbackInfo info) =>
            {
                var state = new FindPlayersState();
                try
                {
                    if (info.ResultCode == Result.Success)
                        ReadPlayers(search, compatibility, state);
                }
                finally
                {
                    search.Release();
                    searching = false;
                }
                complete(info.ResultCode, state);
            });
        }

        static Result SetFilter(LobbySearch search, string key, string value)
        {
            var parameter = new LobbySearchSetParameterOptions
            {
                ComparisonOp = ComparisonOp.Equal,
                Parameter = new AttributeData { Key = key, Value = value }
            };
            return search.SetParameter(ref parameter);
        }

        void ReadPlayers(LobbySearch search, string compatibility, FindPlayersState state)
        {
            var countOptions = new LobbySearchGetSearchResultCountOptions();
            uint count = search.GetSearchResultCount(ref countOptions);
            long now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            var seen = new HashSet<string>();
            for (uint index = 0; index < count; index++)
            {
                var copy = new LobbySearchCopySearchResultByIndexOptions { LobbyIndex = index };
                if (search.CopySearchResultByIndex(ref copy, out var details) != Result.Success) continue;
                try
                {
                    var infoOptions = new LobbyDetailsCopyInfoOptions();
                    if (details.CopyInfo(ref infoOptions, out var info) != Result.Success || !info.HasValue ||
                        (string)info.Value.BucketId != Bucket || info.Value.LobbyOwnerUserId == null ||
                        Equals(info.Value.LobbyOwnerUserId, connection.UserId) ||
                        !IsFresh(Read(details, Lease), now))
                        continue;

                    string peerCompatibility = Read(details, Compatibility);
                    if (string.IsNullOrWhiteSpace(peerCompatibility)) continue;
                    string id = info.Value.LobbyOwnerUserId.ToString();
                    string name = FindPlayersText.Clean(Read(details, Name), 32);
                    if (name.Length == 0 || !seen.Add(id)) continue;
                    var peer = new FindPlayer { id = id, name = name, compatibility = peerCompatibility, core = Read(details, GameCore),
                        crossVersionDm = Read(details, DirectMessages) == "1",
                        build = FindPlayersText.Clean(Read(details, Build), 24), activity = FindPlayersText.Activity(Read(details, Activity)),
                        available = Read(details, Available) == "1" };
                    state.players.Add(peer);
                    if (peerCompatibility != compatibility) continue;
                    var game = FindPlayersText.ReadGame(Read(details, Game), id, name, compatibility);
                    if (game?.isPublic == true) state.games.Add(game);
                }
                finally { details.Release(); }
            }
        }

        static bool IsFresh(string lease, long now)
        {
            // Builds released without leases still rely on EOS for lobby cleanup.
            if (lease == null) return true;
            return long.TryParse(lease, NumberStyles.None, CultureInfo.InvariantCulture, out long expiry) &&
                expiry > now && expiry <= now + 2 * LeaseSeconds;
        }

        static string Read(LobbyDetails details, string key)
        {
            var options = new LobbyDetailsCopyAttributeByKeyOptions { AttrKey = key };
            return details.CopyAttributeByKey(ref options, out var attribute) == Result.Success
                ? (string)attribute?.Data?.Value.AsUtf8
                : null;
        }
    }
}
#endif

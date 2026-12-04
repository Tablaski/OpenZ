#if OPENZ_EOS
using System;
using System.Collections.Generic;
using Epic.OnlineServices;
using Epic.OnlineServices.Lobby;

namespace OpenZ.Multiplayer
{
    // The advertised lobby is a directory entry owned by one player. Match seats are independent.
    internal sealed class FindPlayersEosPresence
    {
        const string Bucket = "openz-vk-find-players-v1";
        const string Compatibility = "oz_compatibility", Name = "oz_name", Build = "oz_build", Activity = "oz_activity";
        readonly FindPlayersEosConnection connection;
        readonly LobbyInterface lobbies;
        string lobbyId;
        bool changing, searching;

        internal FindPlayersEosPresence(FindPlayersEosConnection connection)
        {
            this.connection = connection;
            lobbies = connection.Platform.GetLobbyInterface();
        }

        internal void Publish(FindPlayer player, Action<Result> complete)
        {
            if (changing || connection.UserId == null)
            {
                complete(Result.InvalidState);
                return;
            }

            changing = true;
            if (lobbyId != null)
            {
                Update(player, complete);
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
                Update(player, complete);
            });
        }

        void Update(FindPlayer player, Action<Result> complete)
        {
            var options = new UpdateLobbyModificationOptions { LobbyId = lobbyId, LocalUserId = connection.UserId };
            var result = lobbies.UpdateLobbyModification(ref options, out var modification);
            if (result != Result.Success)
            {
                DoneChanging(result, complete);
                return;
            }

            try
            {
                foreach (var attribute in new[]
                {
                    new AttributeData { Key = Compatibility, Value = player.compatibility },
                    new AttributeData { Key = Name, Value = player.name },
                    new AttributeData { Key = Build, Value = player.build },
                    new AttributeData { Key = Activity, Value = player.activity }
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
                lobbies.UpdateLobby(ref update, null, (ref UpdateLobbyCallbackInfo info) => DoneChanging(info.ResultCode, complete));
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
                if (info.ResultCode == Result.Success || info.ResultCode == Result.NotFound) lobbyId = null;
                DoneChanging(info.ResultCode, complete);
            });
        }

        void DoneChanging(Result result, Action<Result> complete)
        {
            changing = false;
            complete(result);
        }

        internal void Search(string compatibility, Action<Result, IReadOnlyList<FindPlayer>> complete)
        {
            if (searching || connection.UserId == null)
            {
                complete(Result.InvalidState, Array.Empty<FindPlayer>());
                return;
            }

            var options = new CreateLobbySearchOptions { MaxResults = 200 };
            var result = lobbies.CreateLobbySearch(ref options, out var search);
            if (result != Result.Success)
            {
                complete(result, Array.Empty<FindPlayer>());
                return;
            }

            var parameter = new LobbySearchSetParameterOptions
            {
                ComparisonOp = ComparisonOp.Equal,
                Parameter = new AttributeData { Key = Compatibility, Value = compatibility }
            };
            result = search.SetParameter(ref parameter);
            if (result != Result.Success)
            {
                search.Release();
                complete(result, Array.Empty<FindPlayer>());
                return;
            }

            searching = true;
            var find = new LobbySearchFindOptions { LocalUserId = connection.UserId };
            search.Find(ref find, null, (ref LobbySearchFindCallbackInfo info) =>
            {
                var players = new List<FindPlayer>();
                try
                {
                    if (info.ResultCode == Result.Success)
                        ReadPlayers(search, compatibility, players);
                }
                finally
                {
                    search.Release();
                    searching = false;
                }
                complete(info.ResultCode, players);
            });
        }

        void ReadPlayers(LobbySearch search, string compatibility, List<FindPlayer> players)
        {
            var countOptions = new LobbySearchGetSearchResultCountOptions();
            uint count = search.GetSearchResultCount(ref countOptions);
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
                        Equals(info.Value.LobbyOwnerUserId, connection.UserId) || Read(details, Compatibility) != compatibility)
                        continue;

                    string id = info.Value.LobbyOwnerUserId.ToString();
                    string name = Read(details, Name);
                    if (string.IsNullOrWhiteSpace(name) || name.Length > 64 || !seen.Add(id)) continue;
                    players.Add(new FindPlayer { id = id, name = name, compatibility = compatibility,
                        build = Read(details, Build), activity = Read(details, Activity), available = true });
                }
                finally { details.Release(); }
            }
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

using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.Networking;

namespace OpenZ.Multiplayer
{
    public sealed partial class DuelMenus
    {
        internal const string FindPlayersEnabledPreference = "oz_vk_find_players";
        internal const string FindPlayersModePreference = "oz_vk_find_players_mode";
        internal const string FindPlayersAlertsPreference = "oz_vk_find_players_alerts";
        internal const string FindPlayersGhostsPreference = "oz_vk_find_players_ghosts";
        const int FindInvitationLimit = 7;
        static readonly string[] FindAlertTitles = { "Games with open seats", "Players available", "Direct messages", "Invitations" };
        static readonly Color32[] FindAlertColors = { new(166, 216, 129, 255), new(166, 216, 129, 255), new(138, 198, 239, 255), new(245, 174, 80, 255) };
        string findId = Guid.NewGuid().ToString("N");
        readonly HashSet<string> findSelected = new();
        readonly int[] findCounts = new int[4];
        readonly List<int> findNotices = new();
        FindPlayersDirectory findDirectory;
        FindPlayersState findState = new();
        string findCompatibility, findDraft, findChatDraft = "", findChatTarget;
        string[] queuedLobbyInvites;
        long nextInvitationExpiry;
        string findIncoming, findWaiting, findBanner, findHostLink, findLegacyDraft = "";
        string findLastActivity;
        bool findEnabled, findInitialized, findAvailable, findGames = true, findPublicHost, findHandoff, findHostByLink;
        string findJoinedHost;
        int findMode, findModeDraft, findAlerts, findToast = -1;
        int findRoomRevision = -1;
        double findNextRefresh, findToastEnd, findNextToast, findReadAfter;
        ZGame findPausedGame;
        bool findPriorPause, findParked;
        float findPriorScale;
        OpenZ.Replay.ReplayPlayback findPausedReplay;
        bool findPriorReplayPlaying;
        Page findReturnPage;
        bool focusPvPResume;
        int findClosedFrame = -1;
        RectTransform findStatusRoot;
        int findStatusKey = -1;
        bool findUpdateChecked, findUpdateDeferred;
        string findLatestRelease, findUpdateInstaller;
        const string FindReleasePage = "https://github.com/Tablaski/OpenZ/releases/latest";
        enum FindDialog { None, Welcome, Name, Availability, Notifications, Invitation, ConfirmMatch, Link, Rules }
        FindGame rulesPreview;
        FindDialog findDialog;
        Action findConfirmed;
        UnityWebRequestAsyncOperation findReleaseRequest;
        bool CheckingFindRelease => findReleaseRequest != null && !findReleaseRequest.isDone;

        void OnApplicationQuit()
        {
            Replay.DebugReportDelivery.SetMenuAvailable(false);
            SavePortfolioObserverCamera();
            EndFindPlayers();
        }

        static readonly bool FindPreviewFlag = Environment.GetCommandLineArgs().Contains("-oz-find-players-local");
        static bool FindBriefing => ZodBriefing.BriefingActive || OzBlueCameo.BriefingActive;
        bool FindTracksAlerts => findEnabled && !R.InMatch && (findAvailable || findMode == 1);
        bool FindDirectoryOpen => page == Page.FindPlayers || LobbyInvitePickerOpen;
        bool FindLobbyAvailability => page is Page.FindPlayers or Page.Lobby;
        bool FindStatusBlocked => R.InMatch || multiplayerNoticeTitle != null || OzConfirm.Blocks || FindBriefing ||
            OpenZEnding.Running || OzBlueCameo.SceneShowing || BattlefieldLoading || originalMenu && originalMenu.IsLoadingSolo ||
            page == Page.FindPlayers && findDialog != FindDialog.None;
        bool FindLocalGame => ZGame.I && ZGame.I.World != null && ZGame.I.Replay == null && !R.InMatch &&
            !OzUeHooks.Active && SceneManager.GetActiveScene().name != "MainMenu" && OpenZHud.I;
        bool FindResults => FindLocalGame && OpenZHud.I.EndScreen && OpenZHud.I.EndScreen.PvPReady;
        bool FindBattlefield => FindLocalGame && !ZGame.I.World.GameOver && ZGame.I.SkirmishPlanningSeconds == 0;
        bool FindReplayContext => replayViewer && !replayViewer.InGap && replayDialog == ReplayDialog.None;
        bool FindReplayStatus => page == Page.PvP && findReturnPage == Page.ReplayViewer && replayViewer;
        bool FindPvPPanelContext => findReturnPage switch
        {
            Page.ReplayViewer => FindReplayContext,
            Page.Entry => SceneManager.GetActiveScene().name == "MainMenu"
                ? originalMenu && originalMenu.PvPAnchor
                : (FindBattlefield || FindResults) && OpenZHud.I.PvPAnchor,
            _ => false
        };
        string FindActivity => R.InMatch ? FindPlayer.MultiplayerMatch : R.Connected &&
            (R.HostedRoom != null || R.JoinedRoom != null || R.View != null) ? "In Multiplayer" :
            FindLocalGame ? (ZGame.I.World.Map.skirmish ? "Playing Skirmish" : "Playing Solo") : "Idle";
        string FindHeldMode => findPausedGame && findPausedGame.World.Map.skirmish ? "Skirmish" : "Solo";
        int FindOpenSeats(FindGame game) => game.playing ? 0 : Math.Max(0, game.seats - game.players);
        static bool CanWatchFindGame(FindGame game) => game.playing && game.allowGhosts && game.connected < 8;
        bool focusFindChat;
        IEnumerable<FindPlayer> FindDirectoryPlayers => findState.players.Where(player => player.id != findId &&
            (player.available || player.InMatch));
        IEnumerable<FindPlayer> FindVisiblePlayers => FindDirectoryPlayers.Where(player => player.MatchesGame(findCompatibility, RoomCompatibility.Local.Core));
        IEnumerable<FindGame> FindVisibleGames => findState.VisibleGames(findId, findCompatibility)
            .Where(game => !game.isPublic || findState.Compatible(game.host, findCompatibility, RoomCompatibility.Local.Core));
        FindInvitation PendingInvitation => findState.invitations.FirstOrDefault(i =>
            i.to == findId && i.response == 0 && i.until >= FindPlayersDirectory.Now &&
            findState.Compatible(i.from, findCompatibility, RoomCompatibility.Local.Core));

        string FindPlayerActivity(FindPlayer player)
        {
            if (player.InMatch) return player.activity;
            var invite = findState.invitations.FirstOrDefault(i => i.from == findId && i.to == player.id &&
                i.response >= 0 && i.until >= FindPlayersDirectory.Now);
            if (invite != null && invite.response == 0) return "Invitation pending";
            if (player.activity == "In Multiplayer") return "In lobby";
            return invite != null ? "Accepted" : player.activity;
        }

        void InitializeFindPlayers()
        {
            if (findInitialized) return;
            findInitialized = true;
            findEnabled = FindPreviewFlag || (FindOnlineConfigured && PlayerPrefs.GetInt(FindPlayersEnabledPreference, 1) != 0);
            findCompatibility = R.FindPlayersCompatibility();
            findMode = Mathf.Clamp(PlayerPrefs.GetInt(FindPlayersModePreference, 0), 0, 2);
            findAlerts = PlayerPrefs.GetInt(FindPlayersAlertsPreference, 15) & 15;
            findAvailable = findEnabled && PlayerPrefs.HasKey(FindPlayersModePreference) && findMode == 0;
        }

        void EnableFindPlayers()
        {
            if (!findEnabled)
            {
                findEnabled = true;
                findAvailable = PlayerPrefs.HasKey(FindPlayersModePreference) && findMode == 0;
                if (!FindPreviewFlag) PlayerPrefs.SetInt(FindPlayersEnabledPreference, 1);
            }
            OpenFindPlayers();
        }

        internal void OpenFindPlayers() => OpenFindPlayers(afterDisconnect: false);

        void OpenFindPlayers(bool afterDisconnect)
        {
            if (R.InMatch) return;
            InitializeFindPlayers();
            if (!findEnabled && !afterDisconnect) { ShowConnect(); return; }
            if (page != Page.FindPlayers && page != Page.PvP) findReturnPage = page;
            if (FindBattlefield) { HoldFindGame(); findParked = true; }
            findGames = true;
            findChatTarget = null;
            findChatDraft = "";
            page = Page.FindPlayers;
            if (findMode == 2) SetFindAvailable(true);
            findDialog = afterDisconnect || PlayerPrefs.HasKey(FindPlayersModePreference) || FindPreviewFlag ? FindDialog.None : FindDialog.Welcome;
            if (findDialog == FindDialog.Welcome) findModeDraft = findMode;
            if (findDialog == FindDialog.None)
            {
                if (!afterDisconnect) EnsureFindName();
                if (findDialog != FindDialog.Name) RefreshFindTab();
            }
            dirty = true;
        }

        void EnsureFindName()
        {
            if (!string.IsNullOrWhiteSpace(name) && !name.Equals("PLAYER", StringComparison.OrdinalIgnoreCase)) return;
            findDraft = RandomFindName();
            findDialog = FindDialog.Name;
        }

        static string RandomFindName()
        {
            string[] adjectives = { "Epic", "Awesome", "Arctic", "Rapid", "Steady", "Fierce", "Turbo", "Bold", "Lucky", "Rugged" };
            string[] units = { "Grunt", "Heavy", "Sniper", "Scout", "Tough", "Pyro", "Jeep", "Psycho", "Laser", "Medium" };
            return adjectives[UnityEngine.Random.Range(0, adjectives.Length)] + " " + units[UnityEngine.Random.Range(0, units.Length)];
        }

        void ApplyFindMode()
        {
            findMode = findModeDraft;
            PlayerPrefs.SetInt(FindPlayersModePreference, findMode);
            PlayerPrefs.Save();
            bool available = findMode == 0 || findMode == 2 && FindLobbyAvailability;
            if (findAvailable != available) SetFindAvailable(available);
            else
            {
                if (!FindTracksAlerts) ResetFindNotifications();
                RefreshFindDirectory();
            }
            if (findDialog == FindDialog.Welcome) EnsureFindName();
            if (findDialog != FindDialog.Name) findDialog = FindDialog.None;
            dirty = true;
        }

        internal void SetFindAvailable(bool value)
        {
            if (findAvailable == value) return;
            findAvailable = value;
            if (!value)
            {
                if (!FindTracksAlerts) ResetFindNotifications();
            }
            RefreshFindDirectory();
            dirty = true;
        }

        void ResetFindNotifications()
        {
            Array.Clear(findCounts, 0, findCounts.Length);
            findNotices.Clear();
            findToast = -1;
            findStatusKey = -1;
        }

        void SetFindAlert(int category, bool enabled)
        {
            int bit = 1 << category;
            if (enabled)
            {
                findAlerts |= bit;
                return;
            }
            findAlerts &= ~bit;
            findNotices.Remove(category);
            if (findToast == category)
            {
                findToast = -1;
                findStatusKey = -1;
            }
        }

        void HoldFindGame()
        {
            if (findPausedGame || !FindLocalGame) return;
            var pause = OpenZHud.I.Pause;
            if (pause && pause.IsOpen) pause.Close();
            findPausedGame = ZGame.I;
            findPriorPause = findPausedGame.paused;
            findPriorScale = Time.timeScale;
            findPausedGame.paused = true;
            Time.timeScale = 0;
        }

        void RestoreFindGame()
        {
            if (findPausedGame)
            {
                findPausedGame.paused = findPriorPause;
                Time.timeScale = findPriorScale;
            }
            findPausedGame = null;
            findParked = false;
            if (findPausedReplay && findPriorReplayPlaying) findPausedReplay.ResumeAfterPvP();
            findPausedReplay = null;
            findPriorReplayPlaying = false;
        }

        void CloseFindPage()
        {
            bool resume = findParked || findPausedGame;
            RestoreFindGame();
            findDialog = FindDialog.None;
            page = resume ? Page.Entry : findReturnPage;
            findClosedFrame = Time.frameCount;
            dirty = true;
        }

        internal void OpenPvPStatus()
        {
            if (page == Page.PvP) { CloseFindPage(); return; }
            if (FindStatusBlocked || !FindPvPAnchor()) return;
            findReturnPage = page;
            if (page == Page.ReplayViewer && replayViewer)
            {
                findPausedReplay = replayViewer;
                findPriorReplayPlaying = replayViewer.Playing;
                replayViewer.Pause();
            }
            else if (FindBattlefield) HoldFindGame();
            page = Page.PvP;
            focusPvPResume = findPausedGame || findPausedReplay;
            findToast = -1;
            dirty = true;
        }

        FindPlayersDirectory FindDirectory()
        {
            if (findDirectory != null) return findDirectory;
            string folder = Path.Combine(Application.persistentDataPath, "OpenZ-VK", "find-players-local");
            findCompatibility = R.FindPlayersCompatibility();
            return findDirectory = new FindPlayersDirectory(folder);
        }

        void UpdateFindDirectory(Action<FindPlayersState> change, bool notify = true)
        {
#if OPENZ_EOS
            if (FindOnlineConfigured)
            {
                UpdateFindOnlineSocial(change, notify);
                return;
            }
#endif
            try
            {
                var previous = findState;
                var state = FindDirectory().Exchange(change);
                ApplyFindDirectory(state, notify, previous);
            }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException || error is ArgumentException)
            {
                findBanner = error.Message;
                if (page == Page.FindPlayers) dirty = true;
            }
        }

        double findDepartureRefresh;
        OzText findRefreshLabel;
        void UpdateFindRefreshLabel()
        {
            if (findRefreshLabel == null || !findRefreshLabel.rectTransform) return;
            double deadline = findNextRefresh;
#if OPENZ_EOS
            if (FindOnlineConfigured)
            {
                if (findSearchPending || findNextSearch == 0 && (findOnlineDirty || findOnlineRefreshing || findOnline?.UserId == null))
                {
                    findRefreshLabel.Set(findBanner != null && findOnline?.UserId == null ? "Refresh unavailable" : "Refreshing...");
                    return;
                }
                if (findNextSearch > 0) deadline = findNextSearch;
            }
#endif
            int remaining = Math.Max(0, (int)Math.Ceiling(deadline - Time.realtimeSinceStartupAsDouble));
            findRefreshLabel.Set($"Auto-refresh in {remaining}s");
        }

        void RefreshFindTab()
        {
#if OPENZ_EOS
            findNextSearch = 0;
#endif
            RefreshFindDirectory();
            dirty = true;
        }

        void RefreshFindDirectory()
        {
            if (!findEnabled) return;
            findNextRefresh = Time.realtimeSinceStartupAsDouble + 30;
            findLastActivity = FindActivity;
            findRoomRevision = R.HostedRoom?.Revision ?? -1;
#if OPENZ_EOS
            if (FindOnlineConfigured)
            {
                RefreshFindOnline();
                return;
            }
#endif
            UpdateFindDirectory(state =>
            {
                state.players.RemoveAll(player => player.id == findId);
                state.players.Add(CurrentFindPlayer());
                state.games.RemoveAll(game => game.host == findId);
                var game = CurrentFindGame();
                if (game != null) state.games.Add(game);
            });
        }

        FindPlayer CurrentFindPlayer() => new()
        {
            id = findId, name = name, build = OzForkVersion.Number, available = findAvailable && !R.InMatch,
            compatibility = findCompatibility, core = RoomCompatibility.Local.Core, crossVersionDm = true, activity = FindActivity, seen = FindPlayersDirectory.Now
        };

        FindGame CurrentFindGame()
        {
            var room = R.HostedRoom;
            if (findHostLink == null || !R.Connected || room == null) return null;
            return new FindGame
            {
                settings = FindGame.Describe(room.Rules), mapName = OzAiMapCatalog.FindSkirmishMap(room.Map)?.Name,
                host = findId, name = name, map = room.Map, format = room.Rules.FreeForAll ? "Free for all" : "Teams",
                invitation = findHostLink, compatibility = findCompatibility, isPublic = findPublicHost, playing = room.Launched,
                allowGhosts = R.AllowFindPlayersLiveObservers, connected = room.Members.Length,
                players = room.Members.Count(member => member.Seat.MayUsePlayerCommands),
                seats = Math.Max(0, room.Starts - room.ClosedPositions.Count()), guests = findState.Accepted(findId).Where(i => i.from == findId).Select(i => i.to).Distinct().ToList()
            };
        }

        void ApplyFindDirectory(FindPlayersState state, bool notify, FindPlayersState previous)
        {
            findState = state;
            var pending = state.invitations.Where(i => i.to == findId && i.response == 0 && state.Compatible(i.from, findCompatibility, RoomCompatibility.Local.Core)).ToArray();
            int messages = state.messages.Count(message => message.to == findId && !message.read && state.CanMessage(message.from, findCompatibility));
            int[] counts = { FindVisibleGames.Sum(FindOpenSeats), FindVisiblePlayers.Count(player => player.CanInvite), messages, pending.Length };
            bool waitingOpened = findWaiting != null && FindVisibleGames.Any(game => game.host == findWaiting && FindOpenSeats(game) > 0) &&
                previous.games.All(game => game.host != findWaiting || FindOpenSeats(game) == 0);
            for (int i = 0; i < counts.Length; i++)
            {
                bool newOpportunity = i < 2 ? findCounts[i] == 0 || i == 0 && waitingOpened : counts[i] > findCounts[i];
                if (FindTracksAlerts && notify && counts[i] > 0 && newOpportunity && (findAlerts & (1 << i)) != 0 && !findNotices.Contains(i))
                    findNotices.Add(i);
                findCounts[i] = counts[i];
            }
            if (OnlineRoomPage && R.HostedRoom != null)
            {
                int waiting = state.invitations.Count(i => i.from == findId && i.response == 0 && i.until >= FindPlayersDirectory.Now);
                if (waiting != displayedLobbyInvites) dirty = true;
            }
            // Keep the pressed button alive between pointer down and pointer up.
            if (page == Page.PvP && findPanelLayer && FindTracksAlerts)
            {
                for (int i = 0; i < findAlertDetails.Length; i++)
                    findAlertDetails[i]?.Set(FindAlertText(i));
            }
            if (FindDirectoryOpen && !IsTyping) dirty = true;
        }

        void TickFindPlayers()
        {
            InitializeFindPlayers();
            if (!FindPreviewFlag && originalMenu && !findUpdateChecked)
            {
                findUpdateChecked = true;
                StartCoroutine(CheckFindRelease());
            }
            if (!findEnabled)
            {
                return;
            }
            if (page == Page.PvP && !R.InMatch && (FindStatusBlocked || !FindPvPPanelContext))
            {
                if (findReturnPage == Page.ReplayViewer && !replayViewer) CloseOverlay();
                else CloseFindPage();
            }
            if (findDepartureRefresh > 0 && Time.realtimeSinceStartupAsDouble >= findDepartureRefresh)
            {
                findDepartureRefresh = 0;
                if (page == Page.FindPlayers && !R.Connecting && !R.Connected) RefreshFindTab();
            }
            if (page == Page.FindPlayers) UpdateFindRefreshLabel();
            if (reviewInvitationPulse)
                reviewInvitationPulse.alpha = findDialog == FindDialog.None ?
                    .78f + .22f * Mathf.Cos(Time.unscaledTime * 5f) : 1f;
            if (nextInvitationExpiry > 0 && FindPlayersDirectory.Now > nextInvitationExpiry)
            {
                nextInvitationExpiry = 0;
                dirty = true;
            }
            if (findMode == 2) SetFindAvailable(FindLobbyAvailability);
#if OPENZ_EOS
            if (FindOnlineConfigured) TickFindOnline();
#endif
            if (FindPreviewFlag && !PlayerPrefs.HasKey(FindPlayersModePreference) && findDirectory == null) findAvailable = true;
            double now = Time.realtimeSinceStartupAsDouble;
            if (R.InMatch)
            {
                if (page == Page.PvP) CloseOverlay();
                if (findToast >= 0 || findNotices.Count > 0) ResetFindNotifications();
            }
            if (findDialog is not (FindDialog.Welcome or FindDialog.Name) &&
                (R.InMatch || findLastActivity == FindPlayer.MultiplayerMatch || FindTracksAlerts || FindDirectoryOpen || findHostLink != null) &&
                (now >= findNextRefresh || findLastActivity != FindActivity || findHostLink != null && findRoomRevision != (R.HostedRoom?.Revision ?? -1)))
                RefreshFindDirectory();
            if (findDirectory != null && (FindTracksAlerts || page is Page.FindPlayers or Page.PvP) && now >= findReadAfter && findDirectory.TakeChange())
            {
                findReadAfter = now + .25;
                try { ApplyFindDirectory(findDirectory.Read(), true, findState); }
                catch (IOException) { findDirectory.RetryRead(); }
                catch (Exception error) when (error is ArgumentException || error is UnauthorizedAccessException) { findBanner = error.Message; }
            }
            if (multiplayerNoticeTitle == null && !OzConfirm.Blocks && Keyboard.current?.escapeKey.wasPressedThisFrame == true &&
                !IsTyping && page is Page.PvP or Page.FindPlayers)
            {
                if (findDialog != FindDialog.None) { findDialog = FindDialog.None; dirty = true; }
                else CloseFindPage();
            }
            if (findHandoff && R.Connected && (R.IsHost || R.JoinedRoom != null))
            {
                findHandoff = false;
                if (R.IsHost && !findHostByLink) findHostLink = R.OnlineMode ? R.OnlineRoom : R.Invitation("127.0.0.1", R.TcpPort);
                if (R.IsHost && queuedLobbyInvites != null)
                {
                    onlineInviteShown = true;
                    var targets = queuedLobbyInvites;
                    queuedLobbyInvites = null;
                    SendLobbyInvites(targets);
                }
                findHostByLink = false;
                bool hadGame = findPausedGame;
                RestoreFindGame();
                if (hadGame) SceneManager.LoadSceneAsync("MainMenu");
                RefreshFindDirectory();
            }
            if (findHostLink != null && !R.Connected) { findHostLink = null; RefreshFindDirectory(); }
            if (findToast == 3 && findCounts[3] == 0) findToast = -1;
            if (findToast >= 0 && now >= findToastEnd) { findToast = -1; findStatusKey = -1; }
            if (FindTracksAlerts && !FindStatusBlocked && page == Page.Entry && FindPvPAnchor() &&
                findToast < 0 && findNotices.Count > 0 && now >= findNextToast)
            {
                int next = findNotices[0];
                findNotices.RemoveAt(0);
                if (findCounts[next] > 0)
                {
                    findToast = next; findToastEnd = now + (next == 3 ? 15 : 5); findNextToast = now + 12; findStatusKey = -1;
                }
            }
        }

        [Serializable] sealed class FindRelease
        {
            public string tag_name;
            public bool draft, prerelease;
            public FindReleaseAsset[] assets;
        }

        [Serializable] sealed class FindReleaseAsset { public string name; }

        IEnumerator CheckFindRelease()
        {
            using var request = UnityWebRequest.Get("https://api.github.com/repos/Tablaski/OpenZ/releases/latest");
            request.timeout = 8;
            request.SetRequestHeader("Accept", "application/vnd.github+json");
            Replay.DebugReportDelivery.SetMenuAvailable(false);
            findReleaseRequest = request.SendWebRequest();
            yield return findReleaseRequest;
            findReleaseRequest = null;
            if (request.result != UnityWebRequest.Result.Success) yield break;
            FindRelease release;
            try { release = JsonUtility.FromJson<FindRelease>(request.downloadHandler.text); }
            catch (ArgumentException) { yield break; }
            if (release == null || release.draft || release.prerelease ||
                !Version.TryParse(release.tag_name?.TrimStart('v'), out var newest) ||
                !Version.TryParse(OzForkVersion.Number, out var current) || newest <= current) yield break;
            findLatestRelease = newest.ToString();
            if (release.assets?.Any(asset => asset?.name == "OpenZ-VK-Installer.exe") == true)
                findUpdateInstaller = "https://github.com/Tablaski/OpenZ/releases/download/v" + newest + "/OpenZ-VK-Installer.exe";
            findStatusKey = -1;
            if (page == Page.FindPlayers) dirty = true;
        }

        string FindName(string id) => findState.players.FirstOrDefault(player => player.id == id)?.name ?? "Player";

        void ReleaseFindRoomInvitations()
        {
            queuedLobbyInvites = null;
            bool hosting = findHostLink != null || findHandoff && R.IsHost && !findHostByLink;
            string host = findJoinedHost;
            findJoinedHost = null;
            findHostLink = null;
            if (!findState.invitations.Any(ReservedForRoom)) return;
            UpdateFindDirectory(state =>
            {
                foreach (var invitation in state.invitations.Where(ReservedForRoom)) invitation.response = -1;
            });

            bool ReservedForRoom(FindInvitation invitation) => invitation.response >= 0 &&
                invitation.until >= FindPlayersDirectory.Now && (hosting && invitation.from == findId ||
                host != null && invitation.from == host && invitation.to == findId);
        }

        HashSet<string> FindReservedGuests(FindPlayersState state)
        {
            long now = FindPlayersDirectory.Now;
            return state.invitations.Where(invitation => invitation.from == findId && invitation.response >= 0 && invitation.until >= now)
                .Select(invitation => invitation.to).ToHashSet(StringComparer.Ordinal);
        }

        void CancelFindInvitation(string guest)
        {
            UpdateFindDirectory(state =>
            {
                foreach (var invitation in state.invitations.Where(entry => entry.from == findId && entry.to == guest && entry.response >= 0))
                    invitation.response = -1;
            });
        }

        void ToggleFindSelection(string playerId, int inviteSlots)
        {
            if (!findSelected.Remove(playerId) && findSelected.Count < inviteSlots) findSelected.Add(playerId);
            dirty = true;
        }

        void InviteFindSelected()
        {
            if (R.InMatch) return;
            if (!LobbyInvitePickerOpen)
            {
                StartFindMatch(false, findSelected.ToArray());
                return;
            }
            SendLobbyInvites(findSelected.ToArray());
        }

        void SendLobbyInvites(string[] selected)
        {
            var lobby = CurrentFindGame();
            if (lobby == null || lobby.playing) { findBanner = "Wait for the lobby to connect."; dirty = true; return; }
            lobby.guests.Clear();
            lobby.settings = null;
            string batch = Guid.NewGuid().ToString("N");
            UpdateFindDirectory(state =>
            {
                var reserved = FindReservedGuests(state);
                int room = FindInvitationLimit - reserved.Count;
                foreach (string target in selected.Where(target => target != findId && state.players.Exists(player => player.id == target && player.CanInvite &&
                    player.MatchesGame(findCompatibility, RoomCompatibility.Local.Core)) &&
                    !reserved.Contains(target)).Take(Math.Max(0, room)))
                    state.invitations.Add(new FindInvitation { id = Guid.NewGuid().ToString("N"), from = findId, to = target, batch = batch, lobby = lobby, until = FindPlayersDirectory.Expires(10) });
            });
            var sent = findState.invitations.Where(i => i.from == findId && i.batch == batch).ToArray();
            foreach (var invitation in sent) findSelected.Remove(invitation.to);
            if (sent.Length == selected.Length)
            {
                onlineRosterPosition = 1;
                if (LobbyInvitePickerOpen) OpenOnlinePopup(OnlinePopup.None);
            }
            else
            {
                findBanner = $"Sent {sent.Length} of {selected.Length} invitations. Check player availability.";
                if (OnlineRoomPage) OpenOnlinePopup(OnlinePopup.InvitePlayers);
            }
            dirty = true;
        }

        void RespondToFindInvitation(bool accept)
        {
            if (R.InMatch || R.Connected || R.Connecting) return;
            UpdateFindDirectory(state =>
            {
                var invitation = state.invitations.FirstOrDefault(i => i.id == findIncoming && i.to == findId &&
                    i.response == 0 && i.until >= FindPlayersDirectory.Now);
                if (invitation == null || !state.Compatible(invitation.from, findCompatibility, RoomCompatibility.Local.Core)) return;
                invitation.response = accept ? 1 : -1;
            });
            findDialog = FindDialog.None;
            dirty = true;
            if (!accept) return;
            var accepted = findState.Accepted(findId).FirstOrDefault(i => i.id == findIncoming && i.to == findId);
            if (accepted == null) { findBanner ??= "Invitation expired or unavailable."; return; }
            JoinInvitedLobby(accepted);
        }

        void JoinInvitedLobby(FindInvitation invitation)
        {
            var game = FindVisibleGames.FirstOrDefault(g => g.host == invitation.from &&
                (invitation.lobby == null || g.invitation == invitation.lobby.invitation)) ?? invitation.lobby;
            if (game == null) { findBanner = "Waiting for lobby details. Use Retry Join in Lobbies."; return; }
            if (game.playing || game.connected >= 8) { findBanner = "This lobby is full or the match has started."; return; }
            JoinFindGame(game, invited:true);
        }

        void OpenPvPMessages()
        {
            if (page != Page.PvP || R.InMatch) return;
            var senders = findState.messages
                .Where(m => m.to == findId && !m.read && findState.CanMessage(m.from, findCompatibility))
                .Select(m => m.from).Distinct().Take(2).ToArray();
            OpenFindPlayers();
            if (page != Page.FindPlayers) return;
            findGames = false;
            OpenFindChat(senders.Length == 1 ? senders[0] : null);
        }

        void OpenFindChat(string target)
        {
            focusFindChat = target != null;
            if (findChatTarget == target) { dirty = true; return; }
            findChatTarget = target;
            findChatDraft = "";
            dirty = true;
        }

        void MarkFindChatRead()
        {
            if (findDialog != FindDialog.None) return;
            bool Unread(FindMessage m) => !m.read && m.to == findId && m.Visible(findId, findChatTarget);
            if (!findState.messages.Any(Unread)) return;
            UpdateFindDirectory(state =>
            {
                foreach (var message in state.messages.Where(Unread)) message.read = true;
            }, notify: false);
        }

        void SendFindMessage()
        {
            if (R.InMatch || findChatTarget == null || FindOnlineConfigured && !findAvailable) return;
            string text = FindPlayersText.Clean(findChatDraft, 160);
            if (text.Length == 0) return;
            string id = Guid.NewGuid().ToString("N");
            UpdateFindDirectory(state =>
            {
                var message = new FindMessage { id = id, from = findId, senderName = name, text = text,
                    until = FindPlayersDirectory.Expires(30) };
                if (!state.CanMessage(findChatTarget, findCompatibility)) return;
                message.to = findChatTarget;
                message.recipientName = FindName(findChatTarget);
                state.messages.Add(message);
                if (state.messages.Count > 250) state.messages.RemoveAt(0);
            });
            if (findState.messages.Any(m => m.id == id)) { findChatDraft = ""; focusFindChat = true; }
            dirty = true;
        }

        bool FindChatTargetBusy(FindPlayersState state) => state.players.Any(player => player.id == findChatTarget && player.InMatch);

        void ConfirmFindMatch(Action connect)
        {
            if (R.InMatch || R.Connected || R.Connecting) return;
            if (!findPausedGame) { connect(); return; }
            findConfirmed = connect;
            findDialog = FindDialog.ConfirmMatch;
            dirty = true;
        }

        void StartFindMatch(bool isPublic, string[] invitees = null)
        {
            findPublicHost = isPublic;
            ConfirmFindMatch(() =>
            {
                queuedLobbyInvites = invitees;
                findHandoff = true;
                if (FindOnlineConfigured)
                {
                    R.ConnectOnline(name, true, "", skirmish: true, privateAdmission: !isPublic);
                }
                else R.Host(name, 0, loopbackOnly: true);
            });
        }

        void JoinFindGame(FindGame game, bool invited = false)
        {
            if (game == null || !invited && FindOpenSeats(game) == 0 && !CanWatchFindGame(game)) return;
            void Connect()
            {
#if OPENZ_EOS
                if (FindOnlineConfigured && !game.isPublic)
                {
                    RequestFindAdmission(game);
                    return;
                }
#endif
                findHandoff = true;
                findJoinedHost = game.host;
                if (FindOnlineConfigured) R.ConnectOnline(name, false, game.invitation);
                else R.Join(name, game.invitation);
            }
            if (invited && !R.InMatch && !R.Connected && !R.Connecting) Connect();
            else ConfirmFindMatch(Connect);
        }

        void HostFindGameByLink()
        {
            ConfirmFindMatch(() =>
            {
                SaveName();
                findHandoff = findHostByLink = true;
                R.ConnectOnline(name, true, "", skirmish: true);
            });
        }

        void EndFindPlayers()
        {
#if OPENZ_EOS
            if (FindOnlineConfigured) EndFindOnline();
#endif
            if (findDirectory == null) return;
            try
            {
                findDirectory.Exchange(state =>
                {
                    state.players.RemoveAll(player => player.id == findId);
                    state.games.RemoveAll(game => game.host == findId);
                });
            }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException) { }
            findDirectory.Dispose();
        }
    }
}

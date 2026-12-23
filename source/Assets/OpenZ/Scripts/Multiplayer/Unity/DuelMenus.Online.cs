using System;
using System.Collections.Generic;
using System.Linq;
using OpenZ.Sim;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using SetupPanel = OpenZ.Multiplayer.DuelRuntime.SetupPanel;

namespace OpenZ.Multiplayer
{
    public sealed partial class DuelMenus
    {
        enum OnlinePopup { None, InvitationLink, Maps, ActivePlayers, Units, AiHelp, Connection, Versions, InvitePlayers, Bans, GhostsNotice }
        OnlinePopup onlinePopup;
        int onlineMapPage, onlineMapSize, onlinePlayerSeat, onlineUnitSlot, onlineAiIdle, onlineAiCapture;
        bool onlineOfficial, onlineInviteShown;
        string onlineWorld = "", onlineProposedMap;
        Action<string> onlineUnitChoice;
        bool onlineUnitFort;
        string onlineUnitSelected;
        int onlineDragSeat = -1;
        int undoTeamRevision = -1;
        int[] undoTeams;
        int onlineRoleRevision;
        int onlineSelectedSeat = -1, onlineExtraTeam = -1;
        string onlinePlayerMenu;
        bool? onlineBotModern;
        RectTransform onlinePlayerAnchor;
        OnlinePerson onlineMenuPerson;
        bool onlineEditingName;
        readonly HashSet<string> onlineActives = new HashSet<string>();
        readonly Dictionary<int, OzText> onlinePingLabels = new Dictionary<int, OzText>();
        readonly Dictionary<int, OzText> onlineDetailPingLabels = new Dictionary<int, OzText>();
        readonly Dictionary<int, OzText> onlineVariationLabels = new Dictionary<int, OzText>();

        bool OnlineEditing => !R.EndLobbyOpen && R.HostedRoom != null && !R.RoomHostReady;
        static void HighlightPlayerRow(RectTransform row)
        {
            var fill = Hud.Img(row, "Selection background", new Color32(255,176,56,58));
            fill.rectTransform.Fill(2,2,2,2);
            fill.raycastTarget = false;
            var edge = Hud.Img(row, "Selection edge", OzUi.Amber);
            edge.rectTransform.TL(2,3,4,row.rect.height-6);
            edge.raycastTarget = false;
        }

        bool OnlineRoomPage => page == Page.Lobby && R.SkirmishRoom;
        bool IsFindPlayersLobby => R.OnlineMode && (findHostLink != null || findHandoff && !findHostByLink);
        bool IsPrivateFindPlayersLobby => IsFindPlayersLobby && !findPublicHost;
        bool LobbyInvitePickerOpen => OnlineRoomPage && onlinePopup == OnlinePopup.InvitePlayers;
        float lobbyInviteScroll = 1;
        int displayedLobbyInvites;
        static readonly int[] onlineMapSizes = { 2, 3, 4, 6, 8 };

        internal void ResetInvitation() => onlineInviteShown = updatePromptSeen = false;

        void ResetOnlineLobby()
        {
            ResetSetupFollow();
            selectedFort = draggedFort = -1;
            onlineSelectedSeat = onlineExtraTeam = undoTeamRevision = -1;
            undoTeams = null;
            onlinePopup = OnlinePopup.None;
            onlineUnitChoice = null;
            onlineChatPosition = 0;
            CloseOnlinePlayerMenu();
            onlinePlayerSeat = 0;
        }

        void BuildOnlineRoom()
        {
            var hosted = R.HostedRoom;
            var joined = R.JoinedRoom;
            var map = OzAiMapCatalog.FindSkirmishMap(hosted?.Map ?? joined?.Map);
            bool editable = OnlineEditing;
            if (hosted == null && joined == null) { BuildLobby(); return; }
            if (map == null) { DrawUnavailableOnlineMap(); return; }
            var rules = hosted?.RequestedRules ?? joined.Rules;
            if (hosted != null && (R.Connected || R.Connecting) && !onlineInviteShown && !R.EndLobbyOpen)
            {
                onlineInviteShown = true;
                if (IsPrivateFindPlayersLobby)
                {
                    if (queuedLobbyInvites == null) OpenLobbyInvitePicker();
                }
                else if (R.OnlineMode || !R.AllowsDirectTcp) onlinePopup = OnlinePopup.InvitationLink;
            }

            var people = hosted != null
                ? hosted.Members.Select(member => new OnlinePerson(member.Id, member.Name, member.Seat.Position, member.Alliance,
                    member.Ready, member.Id == hosted.HostId, member.Id == hosted.HostId, member.Seat.Role == MatchSeatRole.Observer)).ToArray()
                : joined.Humans.Select(member => new OnlinePerson(member.Id, member.Name, member.Position, member.Alliance,
                    member.Ready, member.Host, member.Local, member.Observer)).ToArray();
            var bots = hosted?.Bots ?? joined.Bots.Select(bot => new RoomBot(bot.Position, bot.Alliance, bot.Difficulty, bot.Name)).ToArray();
            var closed = hosted?.ClosedPositions ?? joined.Closed;
            var local = people.First(person => person.Local);
            var tabs = RoomTabs;
            for (int i = 0; i < tabs.Length; i++)
            {
                int tab = i;
                Button(root, tabs[i], 60 + i * 241, 125, 230, () => SelectOnlineSetupTab(tab), i == roomTab, hosted != null, showSelection:true);
            }
            if (hosted != null && !R.InMatch)
            {
                if (R.RoomTransport?.Bans.Length > 0)
                    Button(root, "MANAGE BANS", 944, 41, 237, () => OpenOnlinePopup(OnlinePopup.Bans));
                if (!R.Connected && !R.Connecting)
                    Button(root, "RETRY CONNECTION", 1560, 41, 300, RetryHostConnection, true);
                else
                {
                    if (!R.OnlineMode && R.AllowsDirectTcp)
                        Label(root, "IP  " + (hostIp ?? "Unavailable") + "    PORT  " + R.TcpPort, 1200, 52, 350, 17, OzUi.Ink);
                    else if (IsFindPlayersLobby)
                        Button(root, "INVITE PLAYERS", IsPrivateFindPlayersLobby ? 1560 : 1250, 41, 300, OpenLobbyInvitePicker, true);
                    if (!IsPrivateFindPlayersLobby)
                        Button(root, "INVITATION LINK", 1560, 41, 300, () => OpenOnlinePopup(OnlinePopup.InvitationLink), !IsFindPlayersLobby);
                }
            }
            else
            {
                Label(root, "Joined as " + local.Name, 1380, 52, 225, 18, OzUi.Muted);
                if (!R.EndLobbyOpen) Label(root, "FOLLOWING HOST", 1630, 52, 220, 17, OzUi.Amber);
            }
            Button(root, "FREE FOR ALL", 1530, 125, 179, () => SetMode(true), rules.FreeForAll, editable, showSelection: true);
            bool teamsSupported = MultiplayerRoom.CanFormTeams(map.Starts - closed.Length);
            Button(root, "TEAMS", 1718, 125, 142, () => SetMode(false), !rules.FreeForAll, editable && teamsSupported, showSelection: true);

            void SetMode(bool freeForAll)
            {
                if (rules.FreeForAll == freeForAll) return;
                rules.FreeForAll = freeForAll;
                CloseOnlinePlayerMenu();
                R.SetRoomRules(rules);
            }
            int setupStart = root.childCount;
            if (roomTab == 0) DrawOnlineSelectedMap(map, rules, hosted?.Capacity ?? joined.Capacity, editable);
            else if (roomTab == 1)
            {
                if (roomTechMap != map.Id) UpdateRoomMapData(map.Id);
                DrawOnlineStartingArmies(rules, editable);
            }
            else if (roomTab == 2) DrawRoomBalance(rules, editable, R.SetRoomRules);
            else if (roomTab == 3) DrawOnlinePlayerBalancing(people, bots, rules, editable, map.IsOfficial);
            else if (roomTab == AllowedUnitsTab) BuildRoomUnitRoster(Panel("ALLOWED UNITS", 220, 185, 1480, 780), rules, R.SetRoomRules, editable);
            else BuildRoomRules(editable, rules, R.SetRoomRules);

            LockGuestSetup(setupStart);
            onlinePlayerAnchor = null; onlineMenuPerson = null;
            if (roomTab != AllowedUnitsTab)
            {
                DrawOnlineRoster(map.Starts, people, bots, closed, rules.FreeForAll, editable, map.IsOfficial);
                DrawOnlineChat();
            }
            Button(root, "LEAVE LOBBY", 60, 998, 216, LeaveLobby);
            int active = people.Count(person => person.Seat >= 0);
            int ready = people.Count(person => person.Ready && person.Seat >= 0);
            int open = map.Starts - active - bots.Length - closed.Length;
            string status = R.EndLobbyOpen ? "Waiting for players to return from the match" : local.Observer ? "Ghost · watching this match" :
                (hosted?.StartBlocker ?? joined.StartBlocker) == MatchStartBlocker.NoOpposingTeam ? "Assign at least two opposing teams." :
                people.Any(person => person.Seat < 0 && !person.Observer) ? "Players waiting for a starting position" :
                open > 0 ? $"Fill {open} open {(open == 1 ? "position" : "positions")}" :
                ready < active ? $"Waiting for {people.First(person => person.Seat >= 0 && !person.Ready).Name} · {ready} / {active} ready" :
                "All players ready";
            bool showsCompatibility = DrawRoomCompatibilityStatus(people);
            Label(root, status, 291, showsCompatibility ? 1023 : 1012, 625, 18, OzUi.Amber);
            Button(root,"GAME VERSIONS",925,998,214,() => OpenOnlinePopup(OnlinePopup.Versions));
            Button(root, R.TransportLabel + " · CONNECTION", 1150, 998, 265, () => OpenOnlinePopup(OnlinePopup.Connection));
            if (!local.Observer)
                Button(root, local.Ready && !R.EndLobbyOpen ? "CANCEL READY" : "READY", hosted != null ? 1430 : 1636, 998, 212,
                    () => R.SetRoomReady(!local.Ready), !local.Ready, R.Connected && local.Seat >= 0 && !R.EndLobbyOpen &&
                        (local.Ready || R.CanReadyCompatible));
            if (hosted != null)
                Button(root, "LAUNCH MATCH", 1654, 998, 206, R.LaunchRoom, true, R.RoomCanLaunch);

            int modalStart = root.childCount;
            if (roomPresets) BuildRoomArmyPresets(rules, R.SetRoomRules, editable);
            LockGuestSetup(modalStart);
            modalStart = root.childCount;
            DrawOnlinePlayerMenu();
            if (onlinePlayerMenu != "self") LockGuestSetup(modalStart);
            modalStart = root.childCount;
            switch (onlinePopup)
            {
                case OnlinePopup.Bans: DrawLobbyBans(); break;
                case OnlinePopup.GhostsNotice: DrawGhostsNotice(); break;
                case OnlinePopup.InvitationLink: DrawOnlineInvitation(); break;
                case OnlinePopup.InvitePlayers: DrawLobbyInvitePicker(); break;
                case OnlinePopup.Maps: DrawOnlineGallery(); break;
                case OnlinePopup.ActivePlayers: DrawOnlineActivePlayers(editable); break;
                case OnlinePopup.Units: DrawOnlineUnitPicker(rules, editable); break;
                case OnlinePopup.AiHelp:
                    if (!map.IsOfficial) DrawOnlineAiHelp(people, rules, editable);
                    break;
                case OnlinePopup.Connection: DrawOnlineConnection(people); break;
                case OnlinePopup.Versions: DrawRoomVersions(people); break;
            }
            if (!LocalLobbyOverlay) LockGuestSetup(modalStart);
            DrawAutomaticUpdatePrompt();
            DrawSetupMarker();
            TickOnlinePings();
            if (R.IsHost && R.PendingReview != null) DrawAdmissionReview(R.PendingReview);
        }

        string VersionStatus(string id)
        {
            if (!Version.TryParse(R.RoomPresence(R.RoomPresenceId(id))?.Version, out var known)) return "Unknown";
            int comparison = known.CompareTo(Version.Parse(OzForkVersion.Number));
            return comparison < 0 ? "Older" : comparison > 0 ? "Newer" : "Match";
        }

        sealed class OnlinePerson
        {
            internal readonly string Id, Name;
            internal readonly int Seat, Team;
            internal readonly bool Ready, Host, Local, Observer;
            internal OnlinePerson(string id, string name, int seat, int team, bool ready, bool host, bool local, bool observer)
            {
                Id = id; Name = name; Seat = seat; Team = team;
                Ready = ready; Host = host; Local = local; Observer = observer;
            }
        }

        void OpenOnlinePopup(OnlinePopup next)
        {
            onlinePopup = next;
            if (next != OnlinePopup.Units) onlineUnitChoice = null;
            dirty = true;
        }

        RectTransform OnlineDialog(string title, float x, float y, float w, float h, string close = "CLOSE", Action closeAction = null,
            bool setup = false)
        {
            var shade = Hud.Img(root, "Dialog backdrop", new Color(0, 0, 0, .80f));
            shade.rectTransform.Fill();
            shade.raycastTarget = true;
            var panel = Panel(title, x, y, w, h);
            if (setup) FitSetupDialog(shade.rectTransform, panel, w, h);
            if (close != null) Button(panel, close, w - 238, 10, 214, closeAction ?? (() => OpenOnlinePopup(OnlinePopup.None)), height: 36);
            return panel;
        }

        void DrawOnlineSelectedMap(OzAiMap map, SkirmishRules rules, int capacity, bool editable)
        {
            var panel = Panel(map.Name.ToUpperInvariant(), 60, 185, 1092, 568);
            if (!map.IsOfficial) OzAiMapBadge.Head(panel, new OzRect(24, 52, 22, 22));
            Label(panel, (map.IsOfficial ? "OpenZ Maps" : "AI Maps") + $" · {capacity} players",
                map.IsOfficial ? 24 : 53, 54, 660, 17, OzUi.Muted);
            if (!R.EndLobbyOpen)
                Button(panel, "SELECT MAP", 817, 16, 250, () =>
                {
                    onlineMapPage = 0;
                    onlineMapSize = capacity;
                    onlineOfficial = map.IsOfficial;
                    onlineWorld = "";
                    onlineProposedMap = map.Id;
                    OpenOnlinePopup(OnlinePopup.Maps);
                },primary:editable,enabled:R.HostedRoom != null,height:39);
            if (roomTechMap != map.Id) UpdateRoomMapData(map.Id);
            var mini = SkirmishMinimap(map);
            if (mini) DrawRoomMap(panel, mini, 24, 83, 592, 452);
            BuildRoomMapTech(panel,635,94,roomMapTech,rules,editable,R.SetRoomRules,compact:true);
            BuildRoomOpeningOrders(panel,635,376,431,rules,editable,R.SetRoomRules,compact:true);
        }

        void DrawGhostAccess(RectTransform panel, bool editable)
        {
            bool ghosts = R.HostedRoom != null ? R.AllowFindPlayersLiveObservers : R.HostSetup?.AllowGhosts == true;
            Label(panel, "ALLOW GHOSTS", 22, 516, 432, 16, OzUi.Amber);
            Label(panel, "Let guests join as spectators after launch.", 22, 538, 432, 14, OzUi.Muted);
            Button(panel, "OFF", 475, 517, 95, () => SetGhosts(false), !ghosts, editable, 34, showSelection: true, fontSize: 15);
            Button(panel, "ON", 570, 517, 95, () => SetGhosts(true), ghosts, editable, 34, showSelection: true, fontSize: 15);

            void SetGhosts(bool enabled)
            {
                var room = R.HostedRoom;
                if (!editable || room == null || enabled == R.AllowFindPlayersLiveObservers) return;
                R.AllowFindPlayersLiveObservers = enabled;
                if (findHostLink != null) RefreshFindDirectory();
                PlayerPrefs.SetInt(FindPlayersGhostsPreference, enabled ? 1 : 0);
                PlayerPrefs.Save();
                if (!enabled && room.Members.Any(member => member.Seat.Role == MatchSeatRole.Observer))
                    OpenOnlinePopup(OnlinePopup.GhostsNotice);
                else dirty = true;
            }
        }

        void DrawGhostsNotice()
        {
            var panel = OnlineDialog("ALLOW GHOSTS · OFF", 544, 388, 832, 304, close: null);
            Label(panel, "Ghosts already in the lobby can still watch the match.", 32, 76, 768, 22, OzUi.Ink);
            Label(panel, "OFF only blocks new ghosts from joining after the match starts.", 32, 120, 768, 18, OzUi.Ink2);
            Label(panel, "To remove a ghost, open their player menu and choose KICK PLAYER.", 32, 156, 768, 18, OzUi.Ink2);
            Button(panel, "OK", 324, 220, 184, () => OpenOnlinePopup(OnlinePopup.None), true, height: 50, centered: true);
        }

        void DrawOnlineRoster(int starts, OnlinePerson[] people, RoomBot[] bots, int[] closed, bool freeForAll, bool editable, bool officialMap)
        {
            var panel = Panel(freeForAll ? "PLAYERS" : "PLAYERS & TEAMS", 1170, 185, 690, 568);
            var playerRules = R.RoomRules;
            var active = people.Where(person => person.Seat >= 0).ToArray();
            var observers = people.Where(person => person.Observer).ToArray();
            var waiting = people.Where(person => person.Seat < 0 && !person.Observer).ToArray();
            var humansBySeat = active.ToDictionary(person => person.Seat);
            var botsBySeat = bots.ToDictionary(bot => bot.Position);
            var positions = Enumerable.Range(0, starts).ToArray();
            var occupied = positions.Where(seat => humansBySeat.ContainsKey(seat) || botsBySeat.ContainsKey(seat)).ToArray();
            var empty = positions.Except(occupied).ToArray();
            var teams = freeForAll ? Array.Empty<int>() :
                occupied.Select(seat => humansBySeat.TryGetValue(seat, out var person) ? person.Team : botsBySeat[seat].Alliance)
                    .Concat(editable && onlineExtraTeam >= 0 && onlineExtraTeam < starts ? new[] { onlineExtraTeam } : Array.Empty<int>()).Distinct().OrderBy(team => team).ToArray();
            var teamMembers = teams.Select(team => occupied.Where(seat =>
                humansBySeat.TryGetValue(seat, out var person) ? person.Team == team : botsBySeat[seat].Alliance == team).ToArray()).ToArray();
            const int rosterWidth = 646, regularRow = 40, botRow = 80;
            int RowHeight(int seat) => !freeForAll && botsBySeat.ContainsKey(seat) ? botRow : regularRow;
            int TeamHeight(int index) => TeamHeaderHeight + 2 + teamMembers[index].Sum(RowHeight);
            var invitations = IsFindPlayersLobby && R.HostedRoom != null && !R.EndLobbyOpen
                ? findState.invitations.Where(i => i.from == findId && i.response == 0 &&
                    i.until >= FindPlayersDirectory.Now).ToArray() : Array.Empty<FindInvitation>();
            displayedLobbyInvites = invitations.Length;
            nextInvitationExpiry = invitations.Length == 0 ? 0 : invitations.Min(i => i.until);
            int teamHeight = Enumerable.Range(0, teams.Length).Sum(index => TeamHeight(index) + TeamGap);
            float height = (invitations.Length == 0 ? 0 : 29 + regularRow * invitations.Length) + teamHeight + regularRow * (empty.Length + observers.Length + waiting.Length + (freeForAll ? occupied.Length : 0)) +
                29 * ((empty.Length > 0 ? 1 : 0) + (observers.Length > 0 ? 1 : 0) + (waiting.Length > 0 ? 1 : 0));
            bool showTeamHint = !MultiplayerRoom.CanFormTeams(starts - closed.Length);
            if (showTeamHint)
                Label(panel, "Teams require at least three positions.", 24, 55, 642, 16, OzUi.Muted);
            int listTop = 55 + (showTeamHint ? 26 : 0) + (editable ? 31 : 0);
            int actionsY = R.OnlineMode && !freeForAll ? 471 : 517;
            int listHeight = actionsY - 14 - listTop;
            var content = Scroll(panel, 22, listTop, rosterWidth, listHeight, false, Mathf.Max(listHeight, height));
            var rosterScroll = content.parent.GetComponent<ScrollRect>();
            skirmishTeamViewport = rosterScroll;
            rosterScroll.verticalNormalizedPosition = onlineRosterPosition;
            rosterScroll.onValueChanged.AddListener(value =>
            {
                if (FollowingHost && displayedSetup?.Panel == SetupPanel.Position) return;
                onlineRosterPosition = value.y;
            });
            float y = 0;
            if (invitations.Length > 0)
            {
                Group("PENDING INVITATIONS",OzUi.Amber);
                foreach (var invitation in invitations)
                {
                    string guest = invitation.to;
                    ClipReplayText(Label(content,FindName(guest),10,y+8,430,18,OzUi.Ink));
                    Button(content,"CANCEL INVITE",453,y,183,() => CancelFindInvitation(guest),height:34);
                    y += regularRow;
                }
            }
            if (freeForAll)
                foreach (int seat in occupied) SeatRow(seat);
            else
                for (int index = 0; index < teams.Length; index++) DrawTeam(index);
            if (empty.Length > 0)
            {
                Group("AVAILABLE POSITIONS", OzUi.Muted);
                foreach (int seat in empty) SeatRow(seat);
            }
            if (observers.Length > 0)
            {
                Group("GHOSTS", OzUi.Muted, ghost: true);
                foreach (var observer in observers) Unseated(observer);
            }
            if (waiting.Length > 0)
            {
                Group("WAITING FOR A POSITION", OzUi.Muted);
                foreach (var person in waiting) Unseated(person);
            }
            if (editable)
                fortDragFeedback = Label(panel, freeForAll ? "Drag a fort number to move or swap." :
                    "Drag rows to change teams or numbers to move or swap forts.", 24, showTeamHint ? 81 : 55, 642, 16, OzUi.Muted);
            if (R.OnlineMode) DrawGhostAccess(panel, editable);
            if (!freeForAll)
                DrawAllForOneButton(panel, 22, actionsY, 34, playerRules, R.SetRoomRules, editable);
            if (!freeForAll && editable)
                Button(panel, "+ NEW TEAM", 475, actionsY, 190, () =>
                {
                    onlineExtraTeam = Enumerable.Range(0, starts).First(team => !teams.Contains(team));
                    dirty = true;
                }, enabled: teams.Length < starts, height: 34);

            if (!freeForAll && editable && undoTeams != null && undoTeamRevision == R.HostedRoom.Revision)
                Button(panel, "UNDO TEAM MOVE", 278, actionsY, 185, () =>
                {
                    var previous = undoTeams;
                    undoTeams = null;
                    R.ApplyRoomTeams(undoTeamRevision, previous, R.RoomRules.AllForOne);
                }, height: 34);

            void Move(int seat, int team)
            {
                if (!editable || seat < 0 || !occupied.Contains(seat)) return;
                var assignments = positions.Select(position => humansBySeat.TryGetValue(position, out var person) ? person.Team :
                    botsBySeat.TryGetValue(position, out var bot) ? bot.Alliance : position).ToArray();
                if (assignments[seat] == team) return;
                undoTeams = (int[])assignments.Clone();
                assignments[seat] = team;
                onlineSelectedSeat = -1;
                if (onlineExtraTeam == team) onlineExtraTeam = -1;
                R.ApplyRoomTeams(R.HostedRoom.Revision, assignments, R.RoomRules.AllForOne);
                undoTeamRevision = R.HostedRoom.Revision;
            }

            void DrawTeam(int index)
            {
                int team = teams[index];
                float bottom = y + TeamHeight(index);
                var background = Hud.Img(content, "Team " + (team + 1), OzUi.GM900);
                background.rectTransform.TL(0, y, rosterWidth, TeamHeight(index));
                background.raycastTarget = editable;
                var tint = OzUi.TeamText((Team)(team + 1));
                var heading = Hud.Img(content, "Team heading", OzUi.GM800);
                heading.rectTransform.TL(5, y + 5, rosterWidth - 10, 34);
                heading.raycastTarget = false;
                DrawTeamHeading(heading.rectTransform, rosterWidth - 10, team, teamMembers[index].Length, tint);
                if (editable)
                {
                    AddOnlineEvent(background.rectTransform, EventTriggerType.PointerClick, _ => Move(onlineSelectedSeat, team));
                    AddTeamDrop(background, team);
                }
                y += TeamHeaderHeight;
                foreach (int seat in teamMembers[index]) SeatRow(seat, 5, rosterWidth - 10);
                y = bottom + TeamGap;
            }

            void AddTeamDrop(Image surface, int team)
            {
                Color original = surface.color;
                AddOnlineEvent(surface.rectTransform, EventTriggerType.Drop, _ => Move(onlineDragSeat, team));
                AddOnlineEvent(surface.rectTransform, EventTriggerType.PointerEnter, _ =>
                {
                    if (onlineDragSeat >= 0) surface.color = OzUi.AmberLo;
                });
                AddOnlineEvent(surface.rectTransform, EventTriggerType.PointerExit, _ => surface.color = original);
            }

            void Group(string title, Color tint, bool ghost = false)
            {
                if (ghost) DrawGhostIcon(content, 7, y + 3, 18);
                Label(content, title, ghost ? 32 : 7, y + 4, 598, 15, tint);
                y += 29;
            }

            void SeatRow(int seat, float x = 0, int width = 646)
            {
                int rowHeight = RowHeight(seat);
                var row = Hud.Img(content, "Position " + (seat + 1), OzUi.GM900);
                row.rectTransform.TL(x, y, width, rowHeight - 4);
                row.raycastTarget = false;
                bool canDrag = editable && !freeForAll && occupied.Contains(seat);
                if (canDrag)
                    Button(row.transform, "", 0, 0, width, () => { onlineSelectedSeat = seat; dirty = true; }, height: rowHeight - 4);
                else if (occupied.Contains(seat))
                    Hud.Chip(row.transform, "Player card", new OzRect(0, 0, width, rowHeight - 4), "", OzUi.GM900, OzUi.Ink, outline: OzUi.GM500);
                if (canDrag)
                {
                    int team = humansBySeat.TryGetValue(seat, out var occupant) ? occupant.Team : botsBySeat[seat].Alliance;
                    DrawGrip(row.transform);
                    if (onlineSelectedSeat == seat) HighlightPlayerRow(row.rectTransform);
                    AddOnlineEvent(row.rectTransform, EventTriggerType.BeginDrag, evt =>
                    {
                        if (((PointerEventData)evt).button != PointerEventData.InputButton.Left) return;
                        onlineDragSeat = seat;
                        BeginSkirmishDrag(occupant?.Name ?? botsBySeat[seat].DisplayName, seat);
                    });
                    AddOnlineEvent(row.rectTransform, EventTriggerType.Drag, evt => UpdateSkirmishDrag((PointerEventData)evt));
                    AddOnlineEvent(row.rectTransform, EventTriggerType.EndDrag, _ => { onlineDragSeat = -1; ClearSkirmishDrag(); });
                    AddTeamDrop(row, team);
                }
                var badge = Hud.Img(row.transform, "Fort", OzUi.TeamText((Team)(seat + 1)));
                badge.rectTransform.TL(7, 4, 28, 28);
                badge.raycastTarget = false;
                Hud.Label(badge.transform, "Fort", (seat + 1).ToString(), 14, OzUi.GM950).FillParent(OzH.C).graphic.raycastTarget = false;
                if (editable && !closed.Contains(seat)) AddFortHandle(badge, seat, occupied.Contains(seat), (first, second) =>
                {
                    if (R.SwapRoomForts(first, second))
                        onlinePlayerSeat = MultiplayerRoom.SwappedSeat(onlinePlayerSeat, first, second);
                });
                if (humansBySeat.TryGetValue(seat, out var human))
                {
                    Label(row.transform, human.Name + (human.Local ? " / YOU" : human.Host ? " / HOST" : ""), 72, 10, 198, 16, OzUi.Ink);
                    bool waitingForResults = R.WaitingForEndLobby(human.Local, seat);
                    bool ready = !R.EndLobbyOpen && human.Ready;
                    Label(row.transform, waitingForResults ? "WAITING" : ready ? "READY" : "NOT READY", 315, 10, 91, 13, ready ? OzUi.Go : OzUi.Amber);
                    if (!human.Host)
                        onlinePingLabels[seat] = Label(row.transform, "", 408, 10, width - 462, 13, OzUi.Muted);
                    if (!R.EndLobbyOpen && (human.Local || R.IsHost && !human.Host)) AddPlayerMenu(row.transform, 2, human.Local ? "self" : human.Id, human, width);
                }
                else if (botsBySeat.TryGetValue(seat, out var bot))
                {
                    OzAiMapBadge.Head(row.transform, new OzRect(72, 5, 21, 21));
                    FitBotName(Label(row.transform, bot.DisplayName, 99, 9, 171, 16, OzUi.Ink));
                    if (editable)
                        Button(row.transform, "RENAME", 315, 5, 76, () => OpenBotRename(R.HostedRoom, seat), height: 26);
                    if (freeForAll)
                        Label(row.transform, ZAiDifficulty.Label(bot.Difficulty), 406, 10, 160, 14, OzUi.Muted);
                    if (!freeForAll)
                    {
                        bool modern = ZAiDifficulty.IsModern(bot.Difficulty);
                        BuildLobbyAiGeneration(row.transform, new OzRect(width - 169, 5, 107, 26), modern,
                            value => R.SetRoomBot(seat, ZAiDifficulty.InGeneration(bot.Difficulty, value)), editable);
                        var divider = Hud.Img(row.transform, "Difficulty divider", OzUi.GM500);
                        divider.rectTransform.TL(8, 36, width - 16, 1);
                        divider.raycastTarget = false;
                        BuildLobbyAiDifficultyRow(row.transform, new OzRect(8, 41, width - 16, 29), modern, bot.Difficulty,
                            level => R.SetRoomBot(seat, level), null, enabled: editable);
                    }
                    if (!R.EndLobbyOpen && seat < (R.HostedRoom?.Capacity ?? R.JoinedRoom.Capacity))
                        AddPlayerMenu(row.transform, 2, "seat:" + seat, width: width);
                }
                else
                {
                    bool isClosed = closed.Contains(seat);
                    Label(row.transform, isClosed ? "Closed" : "Open", 43, 8, 350, 17, OzUi.Muted);
                    if (!R.EndLobbyOpen && seat < (R.HostedRoom?.Capacity ?? R.JoinedRoom.Capacity))
                        AddPlayerMenu(row.transform, 2, "seat:" + seat, width: width);
                }
                if (!officialMap && occupied.Contains(seat) && HasPlayerBalancing(playerRules, seat)) DrawBalancingIndicator(row.transform, seat);
                y += rowHeight;
            }

            void DrawBalancingIndicator(Transform row, int seat)
            {
                var indicator = Button(row, "", 277, 5, 28, () =>
                {
                    SelectOnlineSetupTab(3);
                    onlinePlayerSeat = seat;
                }, enabled: R.HostedRoom != null, height: 26);
                indicator.name = "Custom player balancing";
                Hud.Icon(indicator, "Custom player balancing", "wrench", 5, 4, 18, OzUi.Amber).raycastTarget = false;
            }

            void Unseated(OnlinePerson person)
            {
                if (person.Observer) DrawGhostIcon(content, 8, y + 6, 19);
                Label(content, person.Name + (person.Local ? " · YOU" : ""), person.Observer ? 36 : 9, y + 7, 500, 17, OzUi.Ink);
                if (!R.EndLobbyOpen && (person.Local || R.IsHost)) AddPlayerMenu(content, y, person.Local ? "self" : person.Id, person);
                y += regularRow;
            }
        }

        static bool HasPlayerBalancing(SkirmishRules rules, int seat) =>
            (rules.BuildPercent[seat] != 100 || rules.AiIdleSeconds[seat] != 0 || rules.AiFactoryCapture[seat] != 0 ||
                rules.Extras.Skip(seat * 4).Take(4).Any(unit => !string.IsNullOrEmpty(unit)));

        static readonly ZBotDifficulty[] LobbyBotDifficulties = { ZBotDifficulty.Easy, ZBotDifficulty.Normal, ZBotDifficulty.Hard };

        void BuildLobbyAiGeneration(Transform parent, OzRect rect, bool modern, Action<bool> select, bool enabled = true,
            bool mixed = false)
        {
            var toggle = new OzAiGenerationToggle(parent, rect, 13, OzUi.Amber);
            toggle.Refresh(modern, mixed);
            Bind(toggle.Classic, false);
            Bind(toggle.Modern, true);

            void Bind(Image image, bool value)
            {
                image.raycastTarget = true;
                var button = image.gameObject.AddComponent<Button>();
                button.targetGraphic = image;
                button.interactable = enabled;
                button.onClick.AddListener(() => { if (mixed || modern != value) select(value); });
            }
        }

        void BuildLobbyAiDifficultyRow(Transform parent, OzRect rect, bool modern, ZBotDifficulty? selected,
            Action<ZBotDifficulty> select, OzText tip, bool enabled = true, string namePrefix = "")
        {
            var levels = modern ? ZAiDifficulty.Modern : LobbyBotDifficulties;
            const float gap = 4;
            float cell = (rect.w - gap * (levels.Length - 1)) / levels.Length;
            for (int i = 0; i < levels.Length; i++)
            {
                var level = levels[i];
                string label = ZAiDifficulty.Label(level).ToUpperInvariant();
                var button = Button(parent, label, rect.x + i * (cell + gap), rect.y, cell, () => select(level),
                    level == selected, enabled, height: rect.h, showSelection: true);
                button.name = namePrefix + label;
                if (tip != null) AddLobbyTip(button, tip, ZAiDifficulty.Hint(level));
            }
        }

        void AddPlayerMenu(Transform parent, float y, string key, OnlinePerson person = null, int width = 646)
        {
            var anchor = Button(parent, "...", width - 52, y, 47, () =>
            {
                bool opened = onlinePlayerMenu == key;
                CloseOnlinePlayerMenu();
                if (!opened) onlinePlayerMenu = key;
            }, onlinePlayerMenu == key, enabled: R.HostedRoom != null || key == "self", height: 29);
            if (onlinePlayerMenu != key) return;
            onlinePlayerAnchor = anchor;
            onlineMenuPerson = person;
        }

        void CloseOnlinePlayerMenu()
        {
            onlinePlayerMenu = null;
            onlineBotModern = null;
            onlineEditingName = false;
            dirty = true;
        }

        void DrawOnlinePlayerMenu()
        {
            if (onlinePlayerMenu == null) return;
            if (!onlinePlayerAnchor) { CloseOnlinePlayerMenu(); return; }
            var anchor = onlinePlayerAnchor;
            var corners = new Vector3[4];
            anchor.GetWorldCorners(corners);
            var bottom = root.InverseTransformPoint(corners[3]);
            var top = root.InverseTransformPoint(corners[2]);
            const int width = 380;
            float x = Mathf.Clamp(bottom.x - root.rect.xMin - width, 24, root.rect.width - width - 24);
            float below = root.rect.yMax - bottom.y + 4;
            float above = root.rect.yMax - top.y - 4;
            var shield = Hud.Img(root, "Dismiss player menu", Color.clear);
            shield.rectTransform.Fill();
            bool positionMenu = IsPositionSetupMenu(out int seat);
            if (positionMenu) shield.rectTransform.TL(0, 117, 1920, 649);
            shield.raycastTarget = true;
            shield.gameObject.AddComponent<Button>().onClick.AddListener(() => { CloseOnlinePlayerMenu(); });
            var list = Hud.Node("Player menu", root);
            var background = Hud.Img(list, "Menu background", OzUi.GM950);
            background.rectTransform.Fill(); background.raycastTarget = true;
            Hud.Plate(list, "md", 0, OzUi.AmberLo);
            int y = 10;
            var person = onlineMenuPerson;
            string heading = person != null ? person.Name : positionMenu ? "FORT " + (seat + 1) : "PLAYER";
            Label(list, heading, 16, y + 2, width - 32, 21, OzUi.Amber);
            if (person?.Seat >= 0)
                Label(list, "FORT " + (person.Seat + 1), 16, y + 28, width - 32, 14, OzUi.Muted);
            y += person?.Seat >= 0 ? 56 : 39;
            if (onlinePlayerMenu == "self")
            {
                if (onlineEditingName)
                {
                    Label(list, "DISPLAY NAME", 8, y + 2, width - 16, 16, OzUi.Muted);
                    y += 27;
                    var field = Input(list, "", 8, y, width - 16, roomNameDraft, value => roomNameDraft = value, 32);
                    field.onSubmit.AddListener(_ => Rename());
                    y += 49;
                    ActionButton("SAVE NAME", Rename);
                }
                else
                {
                    ActionButton("CHANGE NAME", () => { roomNameDraft = person.Name; onlineEditingName = true; dirty = true; }, close: false);
                    if (OnlineEditing && person.Seat >= 0)
                        ActionButton("CHOOSE STARTING FORT", () => selectedFort = person.Seat);
                }
            }
            else if (person != null && R.IsHost)
            {
                string id = person.Id;
                if (person.Seat >= 0) ActionButton("MOVE TO GHOSTS", () => R.SetRoomObserver(id), OnlineEditing);
                Label(list, "MODERATION", 16, y + 2, width - 32, 15, OzUi.AlertText);
                y += 26;
                ActionButton("KICK PLAYER...", () => Confirm(false), close: false);
                ActionButton("KICK AND BAN...", () => Confirm(true), close: false);
            }
            else if (positionMenu)
            {
                bool editable = OnlineEditing;
                ZBotDifficulty? difficulty = R.HostedRoom != null
                    ? R.HostedRoom.Bots.Where(entry => entry.Position == seat).Select(entry => (ZBotDifficulty?)entry.Difficulty).FirstOrDefault()
                    : R.JoinedRoom.Bots.Where(entry => entry.Position == seat).Select(entry => (ZBotDifficulty?)entry.Difficulty).FirstOrDefault();
                bool bot = difficulty.HasValue;
                bool modern = (editable || FollowingHost ? onlineBotModern : null) ?? (bot && ZAiDifficulty.IsModern(difficulty.Value));
                Label(list, "BOT DIFFICULTY", 8, y + 6, width - 160, 16, OzUi.Muted);
                BuildLobbyAiGeneration(list, new OzRect(width - 144, y, 136, 28), modern,
                    value =>
                    {
                        if (difficulty.HasValue)
                        {
                            onlineBotModern = null;
                            R.SetRoomBot(seat, ZAiDifficulty.InGeneration(difficulty.Value, value));
                        }
                        else onlineBotModern = value;
                        dirty = true;
                    }, enabled: editable);
                y += 36;
                var tip = Label(list, "", 8, y + 39, width - 16, 12, OzUi.Muted);
                BuildLobbyAiDifficultyRow(list, new OzRect(8, y, width - 16, 36), modern, difficulty,
                    level => { CloseOnlinePlayerMenu(); R.SetRoomBot(seat, level); }, tip, enabled: editable);
                y += 58;
                if (editable)
                    foreach (var member in R.HostedRoom.Members.Where(member => member.Seat.Position < 0))
                        ActionButton("PLACE " + member.Name, () => R.BringRoomPlayer(member.Id, seat));
            }
            int height = y + 4;
            float bottomLimit = positionMenu ? 758 : root.rect.height - 20;
            list.TL(x, below + height <= bottomLimit ? below : Math.Max(117, above - height), width, height);

            void ActionButton(string label, Action action, bool enabled = true, bool close = true, bool selected = false)
            {
                Button(list, label, 8, y, width - 16, () => { if (close) CloseOnlinePlayerMenu(); action(); }, selected, enabled, 36, alignLeft: true, rightPadding: 16);
                y += 40;
            }

            void Rename()
            {
                if (!R.RenameRoomPlayer(roomNameDraft)) { R.ReportError("Enter a name with 1 to 32 characters."); return; }
                name = DuelLobby.NormalizeName(roomNameDraft);
                PlayerPrefs.SetString("oz_duel_name", name); PlayerPrefs.Save();
                CloseOnlinePlayerMenu();
            }

            void Confirm(bool ban)
            {
                string id = person.Id;
                CloseOnlinePlayerMenu();
                OzConfirm.Ask(ban ? "KICK AND BAN THIS PLAYER?" : "KICK THIS PLAYER?",
                    person.Name + (ban ? " will be removed and blocked from rejoining this lobby." : " will be removed from this lobby."),
                    () => R.ModerateRoomPlayer(id, ban, ""), null, canvas.sortingOrder + 10);
            }
        }

        void DrawLobbyBans()
        {
            var transport = R.RoomTransport;
            if (transport == null || !transport.IsHost) return;
            var bans = transport.Bans;
            var panel = OnlineDialog("MANAGE BANS", 560, 224, 800, 632);
            Label(panel, "Unbanning lets the player request access to this lobby again.", 32, 82, 736, 20, OzUi.Ink);
            var list = Scroll(panel, 32, 136, 736, 460, false, Math.Max(460, 66 * bans.Length));
            for (int i = 0; i < bans.Length; i++)
            {
                var entry = bans[i];
                var row = FindRow(list, i, 710, 66, false);
                ClipReplayText(Label(row, SafeModerationText(entry.name), 15, 17, 472, 21, OzUi.Ink));
                Button(row, "UNBAN", 502, 8, 193, () => transport.Unban(entry.id), height: 48);
            }
        }

        void DrawOnlineInvitation()
        {
            bool isPublic = IsFindPlayersLobby && findPublicHost;
            if (isPublic)
            {
                bool published = findHostLink != null;
#if OPENZ_EOS
                if (FindOnlineConfigured) published &= publishedLobby == findHostLink;
#endif
                var notice = OnlineDialog("PUBLIC LOBBY",490,322,940,380,null);
                Label(notice,published ? "Your lobby is visible in Public Games." : "Publishing your lobby in Public Games...",
                    32,74,876,24,OzUi.Ink);
                Hud.Label(notice,"Sharing","You can also send an invitation link to individual players. Opening it on Windows launches OpenZ-VK and joins this lobby. Players should run the game once first to enable links.",19,OzUi.Ink2).Body(32,127,864);
                Label(notice,invitationNotice ?? findBanner ?? "",32,224,870,17,OzUi.Amber);
                Button(notice,"COPY INVITATION LINK",32,284,365,() =>
                {
                    GUIUtility.systemCopyBuffer = R.Invitation("",0);
                    invitationNotice = "Invitation link copied.";
                    dirty = true;
                },enabled:!string.IsNullOrEmpty(R.OnlineRoom),height:54);
                Button(notice,"OK",516,274,392,() => OpenOnlinePopup(OnlinePopup.None),true,height:74,centered:true);
                return;
            }
            var panel = OnlineDialog("Invitation Link", 490, 284, 940, 464, "BACK TO LOBBY");
            if (!R.OnlineMode && R.AllowsDirectTcp)
            {
                Label(panel, "Anyone who can reach this TCP port can join.", 32, 81, 876, 21, OzUi.Ink);
                Label(panel, "Share the address below and TCP port " + R.TcpPort + ", or copy the invitation link.",
                    32, 127, 876, 18, OzUi.Muted);
            }
            else
            {
                Label(panel, "Share the invitation link with the people you want to play with.", 32, 81, 876, 21, OzUi.Ink);
                Label(panel, "Add bots to fill open positions. Form teams for co-op or play free for all.", 32, 127, 876, 18, OzUi.Muted);
            }
            bool hasLink = !R.OnlineMode || !string.IsNullOrEmpty(R.OnlineRoom);
            string Link() => R.Invitation(R.OnlineMode ? "" : address, R.OnlineMode ? 0 : R.TcpPort);
            if (!R.OnlineMode)
                Input(panel, "SHARE ADDRESS (PUBLIC IP OR LAN)", 32, 210, 876, address, value => address = value.Trim(), 200);
            else if (hasLink) Input(panel, "INVITATION LINK", 32, 210, 876, Link(), _ => { }, 1000).readOnly = true;
            else Label(panel, R.ConnectionStatus, 32, 210, 876, 19, OzUi.Muted);
            Button(panel, "COPY INVITATION LINK", 32, 305, 876, () =>
            {
                if (!R.OnlineMode && string.IsNullOrWhiteSpace(address))
                    invitationNotice = "Enter the address your guests can reach.";
                else
                {
                    GUIUtility.systemCopyBuffer = Link();
                    invitationNotice = "Invitation link copied.";
                }
                dirty = true;
            }, true, hasLink, 55);
            Label(panel, invitationNotice ?? "", 32, 390, 876, 18, OzUi.Go);
        }

        void OpenLobbyInvitePicker()
        {
            lobbyInviteScroll = 1;
            findBanner = null;
            OpenOnlinePopup(OnlinePopup.InvitePlayers);
            RefreshFindDirectory();
        }

        void DrawLobbyInvitePicker()
        {
            const float listWidth = 976, listHeight = 378, rowHeight = 54;
            var panel = OnlineDialog("Invite Players", 440, 220, 1040, 640, close: null);
            Label(panel, IsPrivateFindPlayersLobby
                ? "Accepting the invitation connects the player directly to your private lobby."
                : "Choose available players to invite to this lobby.", 32, 76, listWidth, 20, OzUi.Ink);

            var reserved = FindReservedGuests(findState);
            int slots = Math.Max(0, FindInvitationLimit - reserved.Count);
            var people = FindVisiblePlayers.Where(player => player.CanInvite)
                .OrderBy(player => player.name, StringComparer.OrdinalIgnoreCase).ToArray();
            findSelected.IntersectWith(people.Where(player => !reserved.Contains(player.id)).Select(player => player.id));
            var list = Scroll(panel, 32, 160, listWidth, listHeight, false, Math.Max(listHeight, people.Length * rowHeight));
            var scroll = list.parent.GetComponent<ScrollRect>();
            scroll.verticalNormalizedPosition = lobbyInviteScroll;
            scroll.onValueChanged.AddListener(value => lobbyInviteScroll = value.y);
            if (people.Length == 0)
                Label(list, "No compatible players are available right now.", 18, 19, listWidth - 36, 20, OzUi.Muted);
            for (int i = 0; i < people.Length; i++)
            {
                var player = people[i];
                bool selected = findSelected.Contains(player.id);
                bool invited = reserved.Contains(player.id);
                var row = FindRow(list, i, listWidth, rowHeight, selected);
                Label(row, player.name, 16, 15, 438, 21, OzUi.Ink);
                Label(row, FindPlayerActivity(player), 468, 17, 308, 18, OzUi.Muted);
                Button(row, selected ? "REMOVE" : invited ? "CANCEL INVITE" : "INVITE", 777, 7, 179,
                    () => { if (invited) CancelFindInvitation(player.id); else ToggleFindSelection(player.id, slots); },
                    enabled: selected || invited || findSelected.Count < slots, height: 40);
            }
            if (!findAvailable)
            {
                Label(panel, "Set yourself available to send invitations.", 32, 121, 650, 18, OzUi.Muted);
                Button(panel, "SET AVAILABLE", 766, 106, 242, () => SetFindAvailable(true), height: 43);
            }
            Label(panel, findBanner ?? $"{findSelected.Count} selected / {slots} invitation slots", 32, 553, 551, 18, OzUi.Ink);
            Label(panel, "Click Invite on several rows, then Send Invitations.", 32, 582, 551, 17, OzUi.Muted);
            Button(panel, "SEND INVITATIONS", 603, 554, 243, InviteFindSelected, true,
                R.Connected && findAvailable && findSelected.Count > 0 && slots > 0, height: 54);
            Button(panel, "Close", 858, 554, 150, () => OpenOnlinePopup(OnlinePopup.None), true, height: 54);
        }

        OzAiMap[] OnlineGalleryMaps(int size, bool official)
        {
            return DuelRuntime.RoomMaps.Where(map => map.IsOfficial == official &&
                OzAiMapCatalog.SupportsLobbySize(map, size)).ToArray();
        }

        void DrawOnlineGallery(bool inMatch = false, Action<OzAiMap> chooseReference = null)
        {
            bool reference = chooseReference != null;
            bool canApply = reference || inMatch || OnlineEditing;
            var panel = inMatch
                ? OnlineDialog("SELECT MAP",60,41,1800,998,"BACK TO REQUEST",
                    () => { choosingRequestMap = false; dirty = true; })
                : reference ? OnlineDialog("CHOOSE A REFERENCE MAP",60,41,1800,998,"BACK TO SETUP",ClosePortfolioReferenceGallery)
                : OnlineDialog("SELECT MAP",60,41,1800,998,"BACK TO LOBBY");
            bool saved = reference && portfolioReferenceSaved;
            Button(panel, "OPENZ MAPS", 24, 67, 180, () => SwitchCatalog(true), onlineOfficial && !saved,
                !inMatch || Catalog(2, true).Length > 0);
            Button(panel, "AI MAPS", 214, 67, 150, () => SwitchCatalog(false), !onlineOfficial && !saved);
            if (reference) Button(panel, "MAPS PORTFOLIO", 374, 67, 210, () => SwitchCatalog(false, true), saved);
            if (reference || onlineOfficial) Label(panel, "2 PLAYERS", reference ? 604 : 384, 82, 180, 17, OzUi.Muted);
            else for (int i = 0; i < onlineMapSizes.Length; i++)
            {
                int size = onlineMapSizes[i];
                Button(panel, size.ToString(), 389 + i * 70, 67, 61, () =>
                { onlineMapSize = size; onlineMapPage = 0; dirty = true; }, onlineMapSize == size,
                    Catalog(size, false).Length > 0);
            }
            string[] worlds = { "", "desert", "volcanic", "arctic", "jungle", "city" };
            for (int i = 0; i < worlds.Length; i++)
            {
                string world = worlds[i];
                Button(panel, world.Length == 0 ? "ALL WORLDS" : world.ToUpperInvariant(), 802 + i * 164, 67, 154,
                    () => { onlineWorld = world; onlineMapPage = 0; dirty = true; }, onlineWorld == world, height: 46);
            }
            var maps = Catalog(onlineMapSize,onlineOfficial).Where(map =>
                onlineWorld.Length == 0 || map.World == onlineWorld).ToArray();
            const int perPage = GalleryPageSize;
            int last = Math.Max(0, (maps.Length - 1) / perPage);
            onlineMapPage = Mathf.Clamp(onlineMapPage, 0, last);
            var visible = maps.Skip(onlineMapPage * perPage).Take(perPage).ToArray();
            DrawMapCards(panel, visible, onlineProposedMap, map => { onlineProposedMap = map.Id; dirty = true; },
                126, current: inMatch ? R.Game.level : null);
            if (maps.Length == 0) Label(panel, "No maps match these filters.", 32, 193, 1000, 23, OzUi.Ink);
            var candidate = maps.FirstOrDefault(map => map.Id == onlineProposedMap);
            var room = reference ? null : R.HostedRoom;
            var active = inMatch || room == null ? Array.Empty<RoomMember>() :
                room.Members.Where(member => member.Seat.Role != MatchSeatRole.Observer).ToArray();
            int activeCount = reference || inMatch || room != null ? active.Length : R.JoinedRoom.Humans.Count(member => !member.Observer);
            bool needsSelection = !reference && !inMatch && activeCount > onlineMapSize;
            Button(panel, "<", 24, 921, 78, () => { onlineMapPage--; dirty = true; }, enabled: onlineMapPage > 0);
            Label(panel, $"Page {onlineMapPage + 1} / {last + 1}", 115, 934, 142, 18, OzUi.Muted);
            Button(panel, ">", 260, 921, 78, () => { onlineMapPage++; dirty = true; }, enabled: onlineMapPage < last);
            if (candidate != null)
                Label(panel, needsSelection ? $"Choose {onlineMapSize} active players. The others stay as ghosts." :
                    $"{candidate.Name} · {onlineMapSize} active positions", 360, 935, 1010, 17, OzUi.Ink);
            Button(panel, reference ? "USE AS REFERENCE" : inMatch ? "CONFIRM MAP" : needsSelection ?
                (canApply ? "CHOOSE ACTIVE PLAYERS" : "VIEW ACTIVE PLAYERS") : "SELECT MAP",
                1406, 917, 370, () =>
            {
                if (reference) { chooseReference(candidate); return; }
                if (inMatch) { SelectMapChangeDraft(candidate.Id); return; }
                if (!canApply) { OpenOnlinePopup(OnlinePopup.ActivePlayers); return; }
                if (active.Length <= onlineMapSize)
                {
                    ApplyOnlineMap(active.Select(member => member.Id).ToArray());
                    return;
                }
                onlineActives.Clear();
                onlineActives.Add(room.HostId);
                foreach (var member in active.Where(member => member.Id != room.HostId)
                    .OrderBy(member => member.Seat.Position < 0 ? 8 : member.Seat.Position).Take(onlineMapSize - 1))
                    onlineActives.Add(member.Id);
                onlineRoleRevision = room.Revision;
                OpenOnlinePopup(OnlinePopup.ActivePlayers);
            }, true, (canApply || needsSelection) && candidate != null && (!inMatch || candidate.Id != R.Game.level), 53);

            OzAiMap[] Catalog(int size, bool official)
            {
                if (reference)
                {
                    if (portfolioReferenceSaved)
                        return OzPortfolioLibrary.Entries.OrderBy(map => map.title, StringComparer.OrdinalIgnoreCase)
                            .Select(map => new OzAiMap(map.id, map.title, map.grid.planet, map.id, 0,
                                true, false, false, false, portfolioTemplate: "")).ToArray();
                    return PortfolioReferenceCatalog.Where(map => map.IsOfficial == official).ToArray();
                }
                if (!inMatch) return OnlineGalleryMaps(size, official);
                int capacity = R.HostedRoom?.Capacity ?? R.JoinedRoom?.Capacity ?? 0;
                var catalog = DuelRuntime.RoomMaps.Where(map => map.IsOfficial == official &&
                    MultiplayerRoom.MapChangeCapacity(map.Starts, capacity) == size);
                if (!R.SkirmishRoom) return catalog.Where(map => DuelRules.IsMapAllowed(map.Id)).ToArray();
                int humans = R.IsHost
                    ? R.HostedRoom.Members.Count(member => member.Seat.MayUsePlayerCommands)
                    : R.JoinedRoom.Humans.Count(member => member.Position >= 0 && !member.Observer);
                return catalog.Where(map => map.Starts >= humans).ToArray();
            }

            void SwitchCatalog(bool official, bool portfolio = false)
            {
                if (reference) portfolioReferenceSaved = portfolio;
                onlineOfficial = official;
                onlineMapSize = reference || official ? 2 : Catalog(onlineMapSize, false).Length > 0 ? onlineMapSize :
                    inMatch ? onlineMapSizes.FirstOrDefault(size => Catalog(size, false).Length > 0) : 3;
                onlineMapPage = 0;
                onlineWorld = "";
                dirty = true;
            }
        }

        void ApplyOnlineMap(string[] active)
        {
            var room = R.HostedRoom;
            if (room.Map != onlineProposedMap || room.Capacity != onlineMapSize ||
                !room.Members.Where(member => member.Seat.MayUsePlayerCommands).Select(member => member.Id).ToHashSet().SetEquals(active))
            {
                var selected = room.Members.FirstOrDefault(member => member.Seat.Position == onlinePlayerSeat);
                R.ApplyRoomMap(onlineProposedMap, onlineMapSize, active);
                if (selected.Id != null)
                    onlinePlayerSeat = room.Members.First(member => member.Id == selected.Id).Seat.Position;
            }
            OpenOnlinePopup(OnlinePopup.None);
        }

        void DrawOnlineActivePlayers(bool editable)
        {
            var room = R.HostedRoom;
            if (editable && room.Revision != onlineRoleRevision)
            {
                onlinePopup = OnlinePopup.Maps;
                DrawOnlineGallery();
                return;
            }
            var map = OzAiMapCatalog.FindSkirmishMap(onlineProposedMap);
            if (map == null) { onlinePopup = OnlinePopup.Maps; DrawOnlineGallery(); return; }
            var followed = FollowingHost && displayedSetup?.Panel == SetupPanel.ActivePlayers ? displayedSetup : null;
            var members = room != null
                ? room.Members.Select(member => (member.Id, member.Name, member.Alliance, Host: member.Id == room.HostId,
                    Playing: editable ? onlineActives.Contains(member.Id) : member.Seat.Role != MatchSeatRole.Observer)).ToArray()
                : R.JoinedRoom.Humans.Select((member, index) => (Id: "", member.Name, member.Alliance, member.Host,
                    Playing: followed != null && index < 32 ? (followed.ActivePlayers & (1 << index)) != 0 : !member.Observer)).ToArray();
            var panel = OnlineDialog("CHOOSE WHO PLAYS", 340, 222, 1240, 630, "BACK TO GALLERY",
                () => OpenOnlinePopup(OnlinePopup.Maps), setup: true);
            Label(panel, $"{map.Name} · {onlineMapSize} active positions · {members.Length} people in the lobby", 25, 67, 1190, 21, OzUi.Ink);
            Label(panel, "Ghosts stay connected and can watch. Only active players need to ready up.", 25, 106, 1190, 18, OzUi.Muted);
            int active = members.Count(member => member.Playing);
            Column(true, 25, $"ACTIVE PLAYERS   ·   {active} / {onlineMapSize}");
            Column(false, 631, $"GHOSTS   ·   {members.Length - active} watching");
            Button(panel, "CONFIRM MAP & PLAYERS", 784, 556, 430,
                () => ApplyOnlineMap(onlineActives.ToArray()), true, editable && active == onlineMapSize, 52);

            void Column(bool playing, int x, string title)
            {
                if (!playing) DrawGhostIcon(panel, x, 152, 22);
                Label(panel, title, playing ? x : x + 30, 153, 538, 19, OzUi.Amber);
                float y = 190;
                foreach (var member in members.Where(member => member.Playing == playing))
                {
                    var row = Hud.Img(panel, member.Name, OzUi.GM900);
                    row.rectTransform.TL(x, y, 583, 39);
                    row.raycastTarget = false;
                    if (!playing) DrawGhostIcon(row.transform, 7, 9, 22);
                    Label(row.transform, member.Name, playing ? 7 : 36, 9, 207, 18, OzUi.Ink);
                    Label(row.transform, member.Host ? "HOST · PLAYS" : member.Alliance >= 0 ? "Team " + (member.Alliance + 1) : "",
                        254, 10, 124, 14, OzUi.Muted);
                    if (!member.Host)
                        Button(row.transform, playing ? "MOVE TO GHOSTS →" : "← MAKE ACTIVE", 377, 3, 201, () =>
                        {
                            if (playing) onlineActives.Remove(member.Id);
                            else onlineActives.Add(member.Id);
                            dirty = true;
                        }, enabled: editable && (playing || active < onlineMapSize), height: 33);
                    y += 43;
                }
            }
        }

        void DrawOnlineConnection(OnlinePerson[] people)
        {
            var panel = OnlineDialog("CONNECTION DETAILS", 1005, 530, 760, 462);
            string route = R.TransportLabel == "SFU" ? "Cloudflare relay" : R.TransportLabel == "DIRECT" ? "Direct connection" : R.TransportLabel;
            Label(panel, (R.Connected ? "Connected" : R.ConnectionStatus) + " · " + route, 24, 61, 713, 20, OzUi.Ink);
            Label(panel, "PLAYER", 24, 106, 340, 16, OzUi.Muted);
            Label(panel, "PING TO HOST", 374, 106, 155, 16, OzUi.Muted);
            Label(panel, "PING VARIATION", 551, 106, 181, 16, OzUi.Muted);
            int i = 0;
            foreach (var person in people.Where(person => !person.Host && person.Seat >= 0))
            {
                float y = 137 + i++ * 37;
                Label(panel, person.Name, 24, y, 340, 18, OzUi.Ink);
                onlineDetailPingLabels[person.Seat] = Label(panel, "—", 374, y, 155, 18, OzUi.Ink);
                onlineVariationLabels[person.Seat] = Label(panel, "—", 551, y, 171, 18, OzUi.Ink);
            }
            Label(panel, "Ping measures the round trip to the host, including any relay.", 24, 414, 525, 15, OzUi.Muted);
        }

        SkirmishSignal.Member[] lastBans;
        void TickOnlinePings()
        {
            var bans = R.RoomTransport?.Bans;
            if (lastBans != bans)
            {
                lastBans = bans;
                if (onlinePopup == OnlinePopup.Bans && !(bans?.Length > 0)) onlinePopup = OnlinePopup.None;
                dirty = true;
            }
            Refresh(onlinePingLabels, false, true);
            Refresh(onlineDetailPingLabels, false, false);
            Refresh(onlineVariationLabels, true, false);

            void Refresh(Dictionary<int, OzText> labels, bool variation, bool showQuality)
            {
                foreach (var label in labels)
                {
                    var reading = R.HasFreshRoomLatency ? R.RoomPings.FirstOrDefault(entry => entry.Seat == label.Key) : null;
                    string quality = reading == null ? "" : reading.Ping >= 160 || reading.Variation >= 35 ? "Poor" :
                        reading.Ping >= 95 || reading.Variation >= 15 ? "Fair" : "Stable";
                    label.Value.Set(reading?.Disconnected == true ? "Offline" :
                        reading == null || reading.Ping <= 0 ? "Measuring" :
                        variation ? $"{reading.Variation} ms" : showQuality ? $"{reading.Ping} ms / {quality}" : $"{reading.Ping} ms");
                }
            }
        }

        void DrawOnlineChat()
        {
            var panel = Panel("LOBBY CHAT", 60, 766, 1800, 228);
            var content = Scroll(panel, 24, 57, 1732, 110, false, 110);
            lobbyChatScroll = content.parent.GetComponent<ScrollRect>();
            var track = Hud.Img(panel, "Chat scrollbar", OzUi.GM850);
            track.rectTransform.TL(1760, 57, 16, 110);
            var handle = Hud.Img(track.transform, "Thumb", OzUi.Muted);
            handle.rectTransform.Fill(3, 0, 3, 0);
            var bar = track.gameObject.AddComponent<Scrollbar>();
            bar.handleRect = handle.rectTransform; bar.targetGraphic = handle;
            bar.direction = Scrollbar.Direction.BottomToTop;
            lobbyChatScroll.verticalScrollbar = bar;
            lobbyChatScroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.Permanent;
            lobbyChatLog = Hud.Node("Chat history", content).gameObject.AddComponent<Text>();
            lobbyChatLog.rectTransform.Fill(10, 4, 10, 4);
            lobbyChatLog.font = HudFonts.Body;
            ConfigureChatLog(lobbyChatLog, 16);
            lobbyChatLog.color = OzUi.Ink;
            lobbyChatLog.supportRichText = true;
            lobbyChatLog.raycastTarget = false;
            lobbyChatLog.verticalOverflow = VerticalWrapMode.Overflow;
            RefreshChatHistory();
            lobbyChatScroll.verticalNormalizedPosition = onlineChatPosition;
            if (retainedLobbyChatInput)
            {
                chatField = retainedLobbyChatInput;
                retainedLobbyChatInput = null;
                chatField.transform.SetParent(panel, false);
                ((RectTransform)chatField.transform).TL(24, 177, 1599, 46);
            }
            else
            {
                chatField = Input(panel, "", 24, 177, 1599, chat, value => chat = value, 240);
                chatField.onSubmit.AddListener(_ => SendChat());
            }
            Button(panel, "SEND", 1634, 177, 142, SendChat);
        }

        void DrawRoomBalance(SkirmishRules rules, bool editable, Action<SkirmishRules> save)
        {
            var panel = Panel("PRODUCTION RULES", 60, 185, page == Page.Skirmish ? 1116 : 1092, page == Page.Skirmish ? 780 : 568);
            BuildProductionBalance(panel, 65, rules, editable, save);
        }

        void BuildProductionBalance(Transform panel, int y, SkirmishRules rules, bool editable, Action<SkirmishRules> save)
        {
            int gap = page == Page.Skirmish ? 20 : 0;
            var territory = Section("TERRITORY CONSTRUCTION TIME CAP", y);
            Label(territory, "Holding flags speeds up production. The cap limits how much time flags can save.", 17, 50 + gap, 977, 17, OzUi.Ink);
            var territoryExample = Label(territory, "", 17, 149 + 3 * gap, 977, 16, OzUi.Muted);
            void PreviewTerritory(int value)
            {
                var production = rules.Production;
                production.TerritoryReductionCap = value / 100d;
                double seconds = 100 * (1 - production.TerritoryTimeReduction(1, 25));
                territoryExample.Set(rules.ProgressiveTerritory
                    ? $"Example: with a 25% army lead and all flags, a 100 s build takes {seconds:0.#} s."
                    : $"Example: with all flags, a 100 s build takes {seconds:0.#} s.");
            }
            PreviewTerritory(rules.TerritoryCap);
            LobbySlider(territory, "Territory cap", 17, 88 + 2 * gap, 1000, 10, 50, rules.TerritoryCap, "10% · Smaller bonus", "50% · Original OpenZ",
                value => value + "%", 925, editable, value => { rules.TerritoryCap = value; save(rules); }, preview: PreviewTerritory);
            Button(territory, "PROGRESSIVE CAP · " + (rules.ProgressiveTerritory ? "ON" : "OFF"), 17, 179 + 4 * gap, 270, () =>
            { rules.ProgressiveTerritory = !rules.ProgressiveTerritory; save(rules); }, rules.ProgressiveTerritory, editable, 35, showSelection: true);
            Label(territory, "Fixed: same cap for everyone. Progressive: lowers it for the army pulling ahead.", 304, 188 + 4 * gap, 725, 15, OzUi.Muted);
            var fort = Section("FORT CATCH-UP", y + 244 + 5 * gap);
            Label(fort, "A trailing fort can catch up using a multiple of the opponent's speed bonus from flags.", 17, 50 + gap, 977, 17, OzUi.Ink);
            var fortExample = Label(fort, "", 17, 149 + 3 * gap, 977, 16, OzUi.Muted);
            void PreviewFort(int value)
            {
                var production = rules.Production;
                production.FortSpeedup = value / 100d;
                double bonus = 100 * (production.FortCatchupSpeed(10, .2) - 1);
                fortExample.Set(value == 0 ? "Fort catch-up is off." :
                    $"Example: +25% enemy flag speed and a 10% enemy army lead give +{bonus:0.#}% target fort speed.");
            }
            PreviewFort(rules.FortSpeedup);
            LobbySlider(fort, "Fort speedup", 17, 88 + 2 * gap, 1000, 0, 500, rules.FortSpeedup, "Off", "5× · Maximum",
                value => value == 0 ? "Off" : (value / 100f).ToString("0.##") + "×", 925, editable,
                value => { rules.FortSpeedup = value; save(rules); }, preview: PreviewFort);
            Button(fort, "PROGRESSIVE BONUS · " + (rules.ProgressiveFort ? "ON" : "OFF"), 17, 179 + 4 * gap, 270, () =>
            { rules.ProgressiveFort = !rules.ProgressiveFort; save(rules); }, rules.ProgressiveFort, editable, 35, showSelection: true);
            Label(fort, "Fixed: full bonus as you fall behind. Progressive: ramps up to a 20% enemy army lead.", 304, 188 + 4 * gap, 725, 15, OzUi.Muted);

            RectTransform Section(string title, int top)
            {
                var section = Hud.Img(panel, title, OzUi.GM950).rectTransform;
                section.TL(24, top, 1044, 228 + 4 * gap);
                Label(section, title, 17, 15, 895, 20, OzUi.Amber);
                return section;
            }
        }

        void DrawOnlinePlayerBalancing(OnlinePerson[] people, RoomBot[] bots, SkirmishRules rules, bool editable, bool officialMap)
        {
            var panel = Panel(OzBattleOptions.PlayerBalancingLabel, 60, 185, 1092,
                568);
            if (officialMap)
            {
                Label(panel, PlayerBalancingUnavailable, 30, 88, 1000, 20, OzUi.Muted);
                return;
            }
            Label(panel, "INDIVIDUAL ADJUSTMENTS", 24, 72, 1020, 20, OzUi.Amber);
            var roster = people.Where(person => person.Seat >= 0).Select(person => (person.Seat, person.Name, person.Team, Bot: false))
                .Concat(bots.Select(bot => (Seat: bot.Position, Name: bot.DisplayName, Team: bot.Alliance, Bot: true)))
                .OrderBy(member => member.Seat).ToArray();
            if (roster.Length == 0) return;
            if (!roster.Any(member => member.Seat == onlinePlayerSeat)) onlinePlayerSeat = roster[0].Seat;
            int selected = onlinePlayerSeat;
            DrawPlayerBalancingCards(panel, roster.Select(member => (member.Seat, member.Name, member.Bot)).ToArray(),
                rules, selected, seat => { onlinePlayerSeat = seat; dirty = true; }, 127);
            var chosen = roster.Single(member => member.Seat == selected);
            ClipReplayText(Label(panel, $"{chosen.Name} · Fort {selected + 1} · Team {chosen.Team + 1}", 24, 226, 556, 20, OzUi.Ink));
            bool hasHelp = rules.AiIdleSeconds[selected] > 0 || rules.AiFactoryCapture[selected] > 0;
            Button(panel, hasHelp ? "AI HELP · ON" : "AI HELP · OFF", 600, 218, 224, () =>
            {
                onlineAiIdle = rules.AiIdleSeconds[selected];
                onlineAiCapture = rules.AiFactoryCapture[selected];
                onlineRoleRevision = R.HostedRoom?.Revision ?? 0;
                OpenOnlinePopup(OnlinePopup.AiHelp);
            }, primary: hasHelp, height: 37);
            Button(panel, "RESET TO STANDARD", 834, 218, 232, () =>
            { rules.BuildPercent[selected] = 100; rules.AiIdleSeconds[selected] = rules.AiFactoryCapture[selected] = 0;
                Array.Clear(rules.Extras, selected * 4, 4); R.SetRoomRules(rules); }, enabled: editable, height: 37);

            var speed = Hud.Img(panel, "Construction time", OzUi.GM950).rectTransform;
            speed.TL(24, 276, 1044, 169);
            Label(speed, "CONSTRUCTION TIME", 16, 16, 500, 20, OzUi.Amber);
            Label(speed, "Adjust how long the selected player takes to build units.", 16, 55, 1000, 17, OzUi.Muted);
            DrawConstructionTimeSlider(speed, 17, 81, 1000, 925, rules.BuildPercent[selected], editable,
                duration => { rules.BuildPercent[selected] = duration; R.SetRoomRules(rules); });
            Label(panel, "EXTRA STARTING UNITS · " + chosen.Name, 24, 455, 1040, 19, OzUi.Amber);
            DrawOnlineUnitSlots(panel, rules.Extras, selected * 4, rules, editable, 485, R.SetRoomRules, compact:true);
        }

        void DrawPlayerBalancingCards(Transform panel, (int Seat, string Name, bool Bot)[] roster,
            SkirmishRules rules, int selected, Action<int> select, int y)
        {
            for (int i = 0; i < roster.Length; i++)
            {
                var member = roster[i];
                bool modified = HasPlayerBalancing(rules, member.Seat);
                bool activeCard = selected == member.Seat;
                var card = Button(panel, "", 24 + i % 4 * 263, y + i / 4 * 48, 251,
                    () => select(member.Seat), activeCard, height: 42);
                card.name = member.Name + " / Fort " + (member.Seat + 1);
                var badge = Hud.Img(card, "Fort", OzUi.TeamText((Team)(member.Seat + 1)));
                badge.rectTransform.TL(10, 8, 26, 26);
                badge.raycastTarget = false;
                Hud.Label(badge.transform, "Fort number", (member.Seat + 1).ToString(), 15, OzUi.GM950)
                    .FillParent(OzH.C).graphic.raycastTarget = false;
                if (member.Bot) OzAiMapBadge.Head(card, new OzRect(43, 11, 20, 20));
                int nameX = member.Bot ? 70 : 44;
                Color ink = activeCard ? OzUi.GM950 : OzUi.Ink;
                var nameLabel = Label(card, member.Name, nameX, 12, (modified ? 219 : 241) - nameX, 17, ink);
                nameLabel.graphic.raycastTarget = false;
                if (member.Bot) FitBotName(nameLabel);
                if (modified)
                    Hud.Icon(card, "Custom player balancing", "wrench", 224, 12, 18, activeCard ? ink : OzUi.Amber).raycastTarget = false;
            }
        }

        void DrawOnlineUnitSlots(Transform panel, string[] slots, int offset, SkirmishRules rules,
            bool editable, int y, Action<SkirmishRules> save, bool fort = false, bool compact = false)
        {
            for (int i = 0; i < 4; i++)
            {
                int index = offset + i;
                int x = 24 + 263 * i;
                string unit = slots[index];
                Action<string> choose = value =>
                {
                    if (fort && !SetRoomFortTurret(rules, slots, index, value)) return;
                    if (!fort) slots[index] = value;
                    save(rules);
                };
                bool filled = !string.IsNullOrEmpty(unit);
                var card = Button(panel, compact && filled ? "" : string.IsNullOrEmpty(unit) ? (fort ? "+ ADD TURRET" : "+ ADD UNIT") : UnitName(unit), x, y, 250, () =>
                {
                    onlineUnitFort = fort;
                    onlineUnitSelected = unit;
                    onlineUnitSlot = index % 4;
                    onlineUnitChoice = editable ? choose : null;
                    onlineRoleRevision = R.HostedRoom?.Revision ?? 0;
                    OpenOnlinePopup(OnlinePopup.Units);
                }, height: compact ? 64 : 111);
                if (filled && compact)
                {
                    Portrait(card,unit,7,5,54,(Team)(offset/4+1));
                    var title = Label(card,UnitName(unit),68,22,editable ? 135 : 172,16,OzUi.Ink);
                    FitButtonLabel(title);
                    if (editable) Button(card,"×",207,14,36,() => choose(""),height:36);
                }
                else if (filled)
                {
                    Portrait(card, unit, 88, 6, 69);
                    if (editable) Button(card, "×", 207, 4, 38, () => choose(""), height: 32);
                }
            }
        }

        void DrawOnlineUnitPicker(SkirmishRules rules, bool editable)
        {
            if (editable && (R.HostedRoom.Revision != onlineRoleRevision || onlineUnitChoice == null))
            {
                OpenOnlinePopup(OnlinePopup.None);
                return;
            }

            var choose = onlineUnitChoice;
            int revision = onlineRoleRevision;
            BuildArmyGallery(onlineUnitFort, onlineUnitSlot, onlineUnitSelected, rules.Allows, type =>
            {
                OpenOnlinePopup(OnlinePopup.None);
                if (OnlineEditing && R.HostedRoom.Revision == revision) choose(type);
            }, () => OpenOnlinePopup(OnlinePopup.None), editable);
        }

        void DrawOnlineAiHelp(OnlinePerson[] people, SkirmishRules rules, bool editable)
        {
            if (editable && R.HostedRoom.Revision != onlineRoleRevision) { onlinePopup = OnlinePopup.None; return; }
            int seat = onlinePlayerSeat;
            bool showDraft = editable || FollowingHost && displayedSetup?.Panel == SetupPanel.AiHelp;
            int idleValue = showDraft ? onlineAiIdle : rules.AiIdleSeconds[seat];
            int captureValue = showDraft ? onlineAiCapture : rules.AiFactoryCapture[seat];
            string name = people.FirstOrDefault(person => person.Seat == seat)?.Name ?? "Fort " + (seat + 1);
            var panel = OnlineDialog("AI HELP · " + name, 440, 239, 1040, 604, setup: true);
            Label(panel, "IDLE UNITS", 24, 81, 980, 20, OzUi.Amber);
            Label(panel, "The AI can order idle units. A warning appears five seconds before it acts.", 24, 116, 980, 18, OzUi.Ink);
            Label(panel, "AFTER AN ENEMY CAPTURES A FACTORY", 24, 235, 980, 20, OzUi.Amber);
            Label(panel, "Replace restarts a weak build and clears the queue. Cancel stops all production at that factory.", 24, 271, 980, 18, OzUi.Ink);
            for (int i = 0; i < 3; i++)
            {
                int idle = i * 15, capture = i;
                string[] captures = { "OFF", "REPLACE WEAK BUILD", "CANCEL PRODUCTION" };
                Button(panel, idle == 0 ? "OFF" : $"AFTER {idle} s", 24 + i * 332, 157, 318,
                    () => { onlineAiIdle = idle; dirty = true; }, idleValue == idle, editable, showSelection: true);
                Button(panel, captures[i], 24 + i * 332, 319, 318,
                    () => { onlineAiCapture = capture; dirty = true; }, captureValue == capture, editable, showSelection: true);
            }
            if (editable)
                Button(panel, "APPLY AI HELP", 685, 499, 331, () =>
                {
                    rules.AiIdleSeconds[seat] = onlineAiIdle;
                    rules.AiFactoryCapture[seat] = onlineAiCapture;
                    R.SetRoomRules(rules);
                    OpenOnlinePopup(OnlinePopup.None);
                }, true);
        }

        void DrawOnlineStartingArmies(SkirmishRules rules, bool editable)
        {
            var panel = Panel("STARTING UNITS", 60, 185, 1092, 568);
            Label(panel, "FORT TURRETS", 25, 76, 650, 20, OzUi.Amber);
            Label(panel, rules.OverrideFortTurrets ? "Custom turrets replace the map defaults." : "Using the map's fort turrets.", 25, 111, 650, 17, OzUi.Ink);
            Button(panel, "USE MAP TURRETS", 758, 79, 307, () =>
            {
                rules.OverrideFortTurrets = false;
                Array.Clear(rules.FortTurrets, 0, rules.FortTurrets.Length);
                R.SetRoomRules(rules);
            }, enabled: editable && rules.OverrideFortTurrets);
            DrawOnlineUnitSlots(panel, DisplayedFortTurrets(rules), 0, rules, editable, 151, R.SetRoomRules, fort: true);
            if (ShowMapFortSelection(rules)) BuildMapFortSelection(panel, 24, 268, 1039);
            Label(panel, "ADDITIONAL UNITS NEAR THE FORT", 25, 338, 650, 20, OzUi.Amber);
            Label(panel, "Each participant receives these units. A robot slot adds one squad.", 25, 374, 700, 17, OzUi.Ink);
            Button(panel, editable ? "LOAD / SAVE UNIT PRESET" : "VIEW UNIT PRESETS", 758, 341, 307, () =>
                { roomPresets = true; onlinePresetScroll = 1; presetStatus = presetName = ""; dirty = true; });
            DrawOnlineUnitSlots(panel, rules.Common, 0, rules, editable, 414, R.SetRoomRules);
        }

        static void AddOnlineEvent(RectTransform target, EventTriggerType type, Action<BaseEventData> callback)
        {
            var trigger = target.GetComponent<EventTrigger>() ?? target.gameObject.AddComponent<EventTrigger>();
            var entry = new EventTrigger.Entry { eventID = type };
            entry.callback.AddListener(evt => callback(evt));
            trigger.triggers.Add(entry);
        }
    }
}

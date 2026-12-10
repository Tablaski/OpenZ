using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace OpenZ.Multiplayer
{
    public sealed partial class DuelMenus
    {
        static readonly Color32 FindQuiet = new(160, 164, 154, 255);
        const string FindPublicLobbyHelp = "Compatible players can find and join this lobby from Public Games.";
        const string FindGhostHelp = "Watch the match without taking a player seat.";
        const string FindWaitHelp = "Stay available and keep game alerts on to get a seat alert. Join when ready.";
        const string FindStopWaitingHelp = "Stop waiting for a seat in this game.";
        Texture2D findDisk, findRing;
        const float PvPButtonWidth = 66, PvPButtonHeight = 30, PvPEdge = 16;
        RectTransform findPvPAnchor, findPvPButton, replayPvPAnchor, findPvPToast, findPvPHelp;
        RectTransform findPanelLayer, findPanel, findPanelRail, findUpperBar, findLowerBar, findViewportHud, findViewportResults;
        Camera findViewportCamera;
        Rect findPriorCameraRect;
        OpenZHud findPvPBlockerOwner;
        readonly List<RectTransform> findPvPObstacles = new List<RectTransform>(24);
        Vector2 findPvPPosition = new Vector2(17, 14);

        void BuildFindPlayers()
        {
            var backdrop = Hud.Img(overlayRoot, "Find Players background", new Color(.13f, .09f, .064f, 1));
            backdrop.rectTransform.Fill();
            backdrop.transform.SetAsFirstSibling();
            var art = Hud.Kit(root, "Find Players backdrop", "Menu/menu_backdrop", new OzRect(0, 0, 1920, 1080), new Color(.43f, .35f, .28f), Image.Type.Simple);
            art.raycastTarget = false;
            var logo = Hud.Kit(root, "Wordmark", "Wordmarks/wm_openz_vk_menu", new OzRect(66, 22, 295, 92), null, Image.Type.Simple);
            logo.preserveAspect = true;
            Label(root, "Find Players", 386, 45, 490, 38, OzUi.Ink);
            if (!FindOnlineConfigured) Label(root, "LOCAL PREVIEW", 965, 54, 185, 16, OzUi.Amber);
            Button(root, "NOTIFICATIONS", 1164, 45, 188, () => { findDialog = FindDialog.Notifications; dirty = true; });
            Button(root, "Availability to Play", 1364, 45, 223, () =>
            {
                findModeDraft = findMode;
                findDialog = FindDialog.Availability;
                dirty = true;
            });
            Button(root, name, 1599, 45, 262, () => { findDraft = name; findDialog = FindDialog.Name; dirty = true; });
            Button(root, "PLAYERS LOOKING", 60, 158, 242, () => { findGames = false; dirty = true; }, !findGames);
            Button(root, "PUBLIC GAMES", 310, 158, 223, () => { findGames = true; dirty = true; }, findGames);
            var pending = findState.invitations.FirstOrDefault(i => i.to == findId && i.response == 0 && findState.Compatible(i.from, findCompatibility));
            if (pending != null) Button(root, "REVIEW INVITATION", 1150, 158, 244, () => { findIncoming = pending.id; findDialog = FindDialog.Invitation; dirty = true; }, true);
            Label(root, "Auto refresh on", 1515, 168, 168, 18, OzUi.Muted);
            Button(root, "REFRESH", 1705, 158, 156, RefreshFindDirectory);

            float body = 227, height = 717;
            if (findParked || findBanner != null)
            {
                var band = Panel(findBanner ?? FindHeldMode + " game on hold", 60, body, 1801, 84);
                if (findParked)
                {
                    string guidance = findBatch != null && findState.invitations.Any(i => i.batch == findBatch && i.response == 0)
                        ? "Resume the game. If someone accepts your invitation, you will return here automatically."
                        : "Return to your game from here. Starting or joining online multiplayer ends it.";
                    Label(band, guidance, 24, 49, 1420, 17, OzUi.Muted);
                }
                else Button(band, "DISMISS", 1620, 20, 156, () => { findBanner = null; dirty = true; });
                body += 97; height -= 97;
            }
            if (findLatestRelease != null && !findParked && findBanner == null)
            {
                var update = Panel("STABLE UPDATE AVAILABLE", 60, body, 1801, 84);
                Label(update, "Your build " + OzForkVersion.Number + " / Latest stable " + findLatestRelease,
                    24, 49, 1000, 17, OzUi.Muted);
                Button(update, findUpdateInstaller != null ? "GET INSTALLER" : "GET UPDATE", 1340, 20, 230,
                    () => Application.OpenURL(findUpdateInstaller ?? FindReleasePage), true);
                Button(update, "WHAT'S NEW", 1581, 20, 195, () => Application.OpenURL(FindReleasePage));
                body += 97;
                height -= 97;
            }
            var hint = Label(root, "", 653, 989, 889, 17, OzUi.Ink).Body(653, 989, 889);
            if (findGames) BuildFindGames(body, height, hint);
            else BuildFindPeople(body, height, hint);
            bool resume = findParked || findPausedGame;
            Button(root, resume ? "Resume Game" : "BACK", 60, 976, resume ? 187 : 142, CloseFindPage, resume);
            if (!string.IsNullOrEmpty(DuelOnlineSettings.CurrentService))
                Button(root, "HOST BY INVITATION LINK", resume ? 263 : 218, 976, 380, HostFindGameByLink,
                    enabled: !R.InMatch && !R.Connected && !R.Connecting);
            Button(root, "JOIN BY LINK OR CODE", 1568, 976, 293, () => { findDialog = FindDialog.Link; dirty = true; }, enabled: !R.InMatch);
            if (findDialog != FindDialog.None) BuildFindDialog();
        }

        void BuildFindPeople(float top, float height, OzText hint)
        {
            var left = Panel("PLAYERS LOOKING", 60, top, 1150, height);
            Label(left, "Compatible with your build", 873, 20, 251, 17, OzUi.Muted);
            Label(left, "PLAYER", 30, 70, 258, 16, OzUi.Muted);
            Label(left, "ACTIVITY", 325, 70, 235, 16, OzUi.Muted);
            Label(left, "BUILD", 549, 70, 109, 16, OzUi.Muted);
            if (FindOnlineConfigured) Label(left, "CONNECTION", 655, 70, 180, 16, OzUi.Muted);
            var people = FindVisiblePlayers.OrderBy(player => player.activity == "Idle" ? 0 : 1)
                .ThenBy(player => player.name, StringComparer.OrdinalIgnoreCase).ToArray();
            var reserved = FindReservedGuests(findState);
            int inviteSlots = Math.Max(0, FindInvitationLimit - reserved.Count);
            var visible = Scroll(left, 24, 104, 1102, height - 205, false, Math.Max(height - 205, people.Length * 67));
            if (people.Length == 0) Label(visible, "No compatible players are available right now.", 18, 19, 1000, 22, OzUi.Muted);
            for (int i = 0; i < people.Length; i++)
            {
                var player = people[i];
                bool selected = findSelected.Contains(player.id);
                bool invited = reserved.Contains(player.id);
                var row = FindRow(visible, i, 1102, 67, selected);
                Label(row, player.name, 14, 19, 278, 23, OzUi.Ink);
                Label(row, player.activity, 301, 22, 221, 19, OzUi.Ink);
                Label(row, player.build, 528, 22, 108, 19, OzUi.Ink);
                if (FindOnlineConfigured)
                {
                    var ping = Button(row, FindConnectionLabel(player.id), 625, 12, 167,
                        () => CheckFindConnection(player.id), enabled: findAvailable && !player.InMatch, height: 43);
                    AddLobbyTip(ping, hint, findAvailable
                        ? "Measure latency to this player over Epic Online Services. Match latency is measured after joining."
                        : "Set yourself available to check a player's ping.");
                }
                var selection = Button(row, selected ? "REMOVE" : invited ? "CANCEL" : "SELECT", 801, 12, 122,
                    () => { if (invited) CancelFindInvitation(player.id); else ToggleFindSelection(player.id, inviteSlots); },
                    enabled: selected || invited || player.CanInvite && findSelected.Count < inviteSlots, height: 43);
                if (invited) AddLobbyTip(selection, hint, "Cancel the invitation and release its reservation.");
                Button(row, "MESSAGE", 933, 12, 151, () => OpenFindChat(player.id),
                    enabled: !player.InMatch && (!FindOnlineConfigured || findAvailable), height: 43);
            }
            Label(left, findSelected.Count + " selected / " + inviteSlots + (inviteSlots == 1 ? " invitation slot" : " invitation slots"),
                28, height - 77, 560, 20, OzUi.Muted);
            Button(left, "INVITE SELECTED (" + findSelected.Count + ")", 800, height - 84, 326, InviteFindSelected, true,
                findAvailable && findSelected.Count > 0 && inviteSlots > 0);

            float groupHeight = FindOnlineConfigured ? 350 : 296;
            var group = Panel("YOUR GROUP", 1228, top, 633, groupHeight);
            var members = FindGroup();
            Label(group, members.Count + " / 8", 546, 20, 65, 17, OzUi.Muted);
            var outgoing = findState.invitations.Where(i => i.from == findId && i.response == 0).Select(i => i.to);
            var displayed = members.Concat(outgoing).Distinct().Take(8).ToArray();
            var peopleBox = Scroll(group, 24, 61, 585, 153, false, Math.Max(153, displayed.Length * 42));
            for (int i = 0; i < displayed.Length; i++)
            {
                var player = displayed[i];
                var row = FindRow(peopleBox, i, 585, 42, false);
                Label(row, (player == findId ? name : FindName(player)) +
                    (player == findId ? " / You" : members.Contains(player) ? " / Accepted" : " / Pending"), 12, 10, 560, 18, OzUi.Ink);
            }
            float lobbyButtonY = groupHeight - 64;
            if (FindOnlineConfigured)
            {
                bool ghosts = PlayerPrefs.GetInt(FindPlayersGhostsPreference, 0) != 0;
                Label(group, "Allow Ghost", 24, lobbyButtonY - 47, 300, 18, OzUi.Ink);
                var off = Button(group, "OFF", 403, lobbyButtonY - 56, 97, () => SetFindGhosts(false), !ghosts, height: 40);
                var on = Button(group, "ON", 509, lobbyButtonY - 56, 100, () => SetFindGhosts(true), ghosts, height: 40);
                const string ghostHelp = "Let guests watch games you host after the match starts.";
                AddLobbyTip(off, hint, ghostHelp);
                AddLobbyTip(on, hint, ghostHelp);
            }
            var privateLobby = Button(group, "OPEN PRIVATE LOBBY", 24, lobbyButtonY, 276, () => StartFindMatch(false),
                enabled: !R.InMatch && !R.Connected && (!FindOnlineConfigured || FindGroupLeader() == findId));
            AddLobbyTip(privateLobby, hint, "Only players who accepted your invitation can join this lobby.");
            var publicLobby = Button(group, "OPEN PUBLIC LOBBY", 312, lobbyButtonY, 297, () => StartFindMatch(true), true, !R.InMatch && !R.Connected);
            AddLobbyTip(publicLobby, hint, FindPublicLobbyHelp);

            float dmTop = groupHeight + 14;
            float dmHeight = height - dmTop;
            var dm = Panel(findChatTarget == null ? "DIRECT MESSAGES" : "DIRECT MESSAGE / " + FindName(findChatTarget).ToUpperInvariant(),
                1228, top + dmTop, 633, dmHeight);
            var conversation = findState.messages.Where(message => message.to == findId && message.from == findChatTarget ||
                message.from == findId && message.to == findChatTarget).TakeLast(4).ToArray();
            if (findChatTarget == null)
            {
                var senders = findState.messages.Where(m => m.to == findId && findState.Compatible(m.from, findCompatibility))
                    .OrderBy(m => m.read).Select(m => m.from).Distinct().Take(4).ToArray();
                if (senders.Length == 0) Label(dm, "Choose Message next to a player to start a conversation.", 24, 74, 585, 18, OzUi.Muted).Body(24, 74, 585);
                for (int i = 0; i < senders.Length; i++)
                {
                    string sender = senders[i];
                    Button(dm, FindName(sender), 24, 66 + i * 48, 585, () => OpenFindChat(sender), height: 41);
                }
                return;
            }
            float logHeight = dmHeight - 136;
            var log = Scroll(dm, 24, 63, 585, logHeight, false, Math.Max(logHeight, conversation.Length * 67));
            for (int i = 0; i < conversation.Length; i++)
            {
                var message = conversation[i];
                Label(log, message.from == findId ? "You" : FindName(message.from), 12, i * 67 + 7, 555, 18, OzUi.Amber);
                Label(log, message.text, 12, i * 67 + 31, 555, 17, OzUi.Ink).Body(12, i * 67 + 31, 555);
            }
            if (FindChatTargetBusy(findState))
            {
                Label(dm, "This player is in a multiplayer match.", 24, dmHeight - 51, 585, 18, OzUi.Muted);
                return;
            }
            var input = Input(dm, "", 24, dmHeight - 58, 445, findChatDraft, value => findChatDraft = value, 160);
            input.onEndEdit.AddListener(_ => { if (Keyboard.current?.enterKey.wasPressedThisFrame == true) SendFindMessage(); });
            Button(dm, "SEND", 481, dmHeight - 58, 128, SendFindMessage);
        }

        static RectTransform FindRow(Transform parent, int i, float width, float height, bool selected)
        {
            var row = Hud.Img(parent, "Directory row", selected ? new Color(.24f, .20f, .12f) : i % 2 == 0 ?
                new Color(.08f, .095f, .08f) : new Color(.105f, .12f, .105f));
            row.rectTransform.TL(0, i * height, width, height - 1);
            row.raycastTarget = false;
            return row.rectTransform;
        }

        void BuildFindGames(float top, float height, OzText hint)
        {
            var left = Panel("PUBLIC GAMES", 60, top, 1150, height);
            var records = FindVisibleGames.OrderBy(record => record.playing).ThenBy(record => record.name).ToArray();
            var chosen = records.FirstOrDefault(record => record.host == findGameTarget) ?? records.FirstOrDefault();
            Label(left, "HOST / FORMAT", 30, 70, 245, 16, OzUi.Muted);
            Label(left, "PLAYERS", 370, 70, 145, 16, OzUi.Muted);
            Label(left, "STATE", 548, 70, 160, 16, OzUi.Muted);
            Label(left, "ACTION", 767, 70, 157, 16, OzUi.Muted);
            var list = Scroll(left, 24, 104, 1102, height - 205, false, Math.Max(height - 205, records.Length * 70));
            if (records.Length == 0) Label(list, "No compatible games. Create a public game to get started.", 18, 19, 1050, 21, OzUi.Muted);
            for (int i = 0; i < records.Length; i++)
            {
                var game = records[i];
                var row = FindRow(list, i, 1102, 70, game == chosen);
                Button(row, game.name, 12, 8, 310, () => { findGameTarget = game.host; dirty = true; }, height: 35, alignLeft: true, rightPadding: 8);
                Label(row, game.format + (game.isPublic ? "" : " / Private"), 19, 46, 290, 15, OzUi.Muted);
                Label(row, game.players + " / " + game.seats, 346, 21, 145, 20, OzUi.Ink);
                Label(row, FindGameStatus(game), 524, 21, 277, 19, OzUi.Ink);
                bool open = FindOpenSeats(game) > 0;
                bool canWatch = CanWatchFindGame(game);
                if (open || canWatch)
                {
                    var join = Button(row, canWatch ? "JOIN AS GHOST" : "JOIN",
                        743, 13, 185, () => JoinFindGame(game), true, !R.InMatch && !R.Connected);
                    if (canWatch) AddLobbyTip(join, hint, FindGhostHelp);
                }
                if (!open)
                {
                    bool waiting = findWaiting == game.host;
                    var wait = Button(row, waiting ? "WAITING" : "WAIT", canWatch ? 937 : 853, 13,
                        canWatch ? 142 : 178, () => ToggleFindWait(game));
                    AddLobbyTip(wait, hint, waiting ? FindStopWaitingHelp : FindWaitHelp);
                }
            }
            Label(left, "Wait for a seat to open for the next round.", 24, height - 74, 640, 18, OzUi.Muted);
            var create = Button(left, "CREATE PUBLIC GAME", 789, height - 85, 337, () => StartFindMatch(true), true, !R.InMatch && !R.Connected);
            AddLobbyTip(create, hint, FindPublicLobbyHelp);
            var details = Panel(chosen == null ? "GAME DETAILS" : chosen.name.ToUpperInvariant(), 1228, top, 633, height);
            if (chosen == null) return;
            var poster = Resources.Load<Texture2D>("OpenZ/Menu/" + chosen.map + "_poster") ??
                Resources.Load<Texture2D>("OpenZ/AiMaps/Posters/" + chosen.map + "_poster");
            if (poster)
            {
                var art = Hud.Node("Map poster", details).gameObject.AddComponent<RawImage>();
                art.rectTransform.TL(24, 64, 585, 265);
                art.texture = poster;
                art.raycastTarget = false;
            }
            Label(details, chosen.map + " / " + chosen.format, 24, 353, 585, 24, OzUi.Ink);
            Label(details, FindGameStatus(chosen) + " / " + chosen.players + " of " + chosen.seats + " players", 24, 399, 585, 19, OzUi.Muted);
            Label(details, chosen.allowGhosts ? "Ghosts allowed during this match" : "Ghost arrivals closed during this match",
                24, 430, 585, 19, OzUi.Muted);
            Label(details, "Match connection measured after joining.", 24, 465, 585, 17, OzUi.Muted);
            bool watchChosen = CanWatchFindGame(chosen);
            if (FindOpenSeats(chosen) > 0 || watchChosen)
            {
                var join = Button(details, watchChosen ? "JOIN AS GHOST" : "JOIN", 24, 510, 240,
                    () => JoinFindGame(chosen), true, !R.InMatch && !R.Connected);
                if (watchChosen) AddLobbyTip(join, hint, FindGhostHelp);
            }
            if (FindOpenSeats(chosen) == 0)
            {
                bool waiting = findWaiting == chosen.host;
                var wait = Button(details, waiting ? "STOP WAITING" : "WAIT FOR A SEAT", 274, 510, 299, () => ToggleFindWait(chosen));
                AddLobbyTip(wait, hint, waiting ? FindStopWaitingHelp : FindWaitHelp);
            }
        }

        void ToggleFindWait(FindGame game)
        {
            findWaiting = findWaiting == game.host ? null : game.host;
            dirty = true;
        }

        static string FindGameStatus(FindGame game) => (game.players >= game.seats ? "Full / " : "") +
            (game.playing ? "In progress" : "Preparing");

        void BuildFindDialog()
        {
            var shade = Hud.Img(root, "Dialog shade", new Color(0, 0, 0, .66f));
            shade.rectTransform.Fill();
            shade.raycastTarget = true;
            switch (findDialog)
            {
                case FindDialog.Welcome:
                case FindDialog.Availability:
                    BuildFindAvailabilityDialog();
                    break;
                case FindDialog.Notifications:
                    BuildFindAlertDialog();
                    break;
                case FindDialog.Name:
                    var naming = Panel("CHOOSE YOUR PLAYER NAME", 552, 337, 816, 310);
                    Label(naming, "This name appears in Find Players, invitations and messages.", 28, 73, 755, 19, OzUi.Muted);
                    Input(naming, "DISPLAY NAME", 28, 148, 760, findDraft, value => findDraft = value, 32);
                    Button(naming, "RANDOM NAME", 28, 226, 242, () => { findDraft = RandomFindName(); dirty = true; });
                    Button(naming, "CONTINUE", 548, 226, 240, () =>
                    {
                        name = string.IsNullOrWhiteSpace(findDraft) ? RandomFindName() : DuelLobby.NormalizeName(findDraft);
                        SaveName(); findDialog = FindDialog.None; RefreshFindDirectory(); dirty = true;
                    }, true);
                    break;
                case FindDialog.Invitation:
                    var incoming = findState.invitations.FirstOrDefault(i => i.id == findIncoming && i.response == 0);
                    BuildFindConfirmation("GROUP INVITATION", incoming == null ? "This invitation has expired." : FindName(incoming.from) + " invited you to play.",
                        "DECLINE", "ACCEPT", () => RespondToFindInvitation(false), () => RespondToFindInvitation(true), incoming != null);
                    break;
                case FindDialog.ConfirmMatch:
                    BuildFindConfirmation("LEAVE YOUR " + FindHeldMode.ToUpperInvariant() + " GAME?",
                        "Your local game ends when you enter the online lobby. You can return if the connection fails.",
                        "KEEP MY GAME", "CONTINUE TO MULTIPLAYER", () => { findDialog = FindDialog.None; dirty = true; }, () =>
                        {
                            findDialog = FindDialog.None;
                            var connect = findConfirmed;
                            findConfirmed = null;
                            connect?.Invoke();
                        });
                    break;
                case FindDialog.Link:
                    var linking = Panel("JOIN BY LINK OR CODE", 506, 337, 908, 310);
                    Input(linking, "INVITATION LINK OR ROOM CODE", 28, 103, 852, findLegacyDraft, value => findLegacyDraft = value, 1000);
                    Button(linking, "PASTE", 28, 172, 132, () => { findLegacyDraft = GUIUtility.systemCopyBuffer.Trim(); dirty = true; });
                    Button(linking, "CANCEL", 172, 172, 156, () => { findDialog = FindDialog.None; dirty = true; });
                    Button(linking, "JOIN", 651, 172, 229, () => ConfirmFindMatch(() =>
                    {
                        findDialog = FindDialog.None;
                        findHandoff = true;
                        SaveName();
                        string value = findLegacyDraft.Trim();
                        if (value.StartsWith("openz://join?", StringComparison.OrdinalIgnoreCase) &&
                            value.IndexOf("address=", StringComparison.OrdinalIgnoreCase) >= 0) R.Join(name, value);
                        else R.ConnectOnline(name, false, value);
                    }), true);
                    break;
            }
        }

        void BuildFindConfirmation(string title, string body, string cancel, string confirm, Action no, Action yes, bool canConfirm = true)
        {
            var panel = Panel(title, 510, 366, 900, 283);
            Label(panel, body, 28, 77, 844, 22, OzUi.Ink).Body(28, 77, 844);
            Button(panel, cancel, 28, 194, 268, no);
            Button(panel, confirm, 514, 194, 358, yes, true, canConfirm);
        }

        void BuildFindAvailabilityDialog()
        {
            var panel = Panel("MULTIPLAYER AVAILABILITY", 443, 241, 1034, 568);
            Label(panel, "Let compatible players find you while you play Solo or Skirmish. You can change this anytime in Find Players.",
                30, 79, 974, 23, OzUi.Ink).Body(30, 79, 974);
            string[] labels = { "I'M ALWAYS AVAILABLE TO PLAY MULTIPLAYER", "I'LL SET MY AVAILABILITY MYSELF", "Disabled" };
            string[] explanations = { "While the game is open, other players can see your name and activity. You receive alerts for players, seats, messages and invitations.",
                "The PvP button and alerts stay on. Use the button to choose when other players can see you in Find Players.",
                "You are available while in Find Players or a multiplayer lobby. Everywhere else, you are unavailable and background alerts are off." };
            for (int i = 0; i < labels.Length; i++)
            {
                int mode = i;
                var button = Button(panel, "     " + labels[i], 30, 144 + i * 105, 974, () => { findModeDraft = mode; dirty = true; },
                    findModeDraft == i, height: 51, alignLeft: true);
                FindIndicator(button, 17, 18, 14, findModeDraft == i ? (Color)OzUi.GM950 : FindQuiet, findModeDraft != i);
                Label(panel, explanations[i], 48, 202 + i * 105, 950, 17, OzUi.Muted).Body(48, 202 + i * 105, 950);
            }
            Button(panel, findDialog == FindDialog.Welcome ? "CONTINUE" : "APPLY", 754, 477, 250, ApplyFindMode, true);
        }

        void SetFindGhosts(bool enabled)
        {
            PlayerPrefs.SetInt(FindPlayersGhostsPreference, enabled ? 1 : 0);
            PlayerPrefs.Save();
            dirty = true;
        }

        void BuildFindAlertDialog()
        {
            var panel = Panel("MULTIPLAYER NOTIFICATIONS", 443, 230, 1034, 576);
            Label(panel, "Choose which alerts may appear below the OpenZ-VK logo. The PvP button still shows new activity.", 30, 79, 974, 21, OzUi.Ink).Body(30, 79, 974);
            for (int i = 0; i < FindAlertTitles.Length; i++)
            {
                int category = i;
                var row = Hud.Img(panel, "Notification setting", OzUi.GM950);
                row.rectTransform.TL(30, 144 + i * 70, 974, 58);
                var box = Hud.Img(row.transform, "Checkbox", OzUi.Muted);
                box.rectTransform.TL(15, 16, 25, 25);
                var check = Hud.Img(box.transform, "Checked", OzUi.Amber);
                check.rectTransform.TL(4, 4, 17, 17); check.raycastTarget = false;
                var toggle = row.gameObject.AddComponent<Toggle>();
                toggle.targetGraphic = row; toggle.graphic = check; toggle.isOn = (findAlerts & (1 << category)) != 0;
                toggle.onValueChanged.AddListener(value => SetFindAlert(category, value));
                Label(row.transform, FindAlertTitles[i], 58, 17, 850, 22, OzUi.Ink).graphic.raycastTarget = false;
            }
            var legend = Hud.Img(panel, "Notification indicator legend", OzUi.GM950);
            legend.rectTransform.TL(30, 430, 974, 38);
            legend.raycastTarget = false;
            FindLegend(legend.transform, "Quiet", 13, 9, FindQuiet);
            FindLegend(legend.transform, "Ready to play", 137, 9, FindAlertColors[0]);
            FindLegend(legend.transform, "Unread message", 333, 9, FindAlertColors[2]);
            FindLegend(legend.transform, "Invitation", 550, 9, FindAlertColors[3]);
            Button(panel, "APPLY", 754, 477, 250, () =>
            {
                PlayerPrefs.SetInt(FindPlayersAlertsPreference, findAlerts);
                PlayerPrefs.Save();
                findDialog = FindDialog.None;
                dirty = true;
            }, true);
        }

        void BuildPvPStatus()
        {
            bool local = findPausedGame, replay = FindReplayStatus;
            bool rail = local || replay;
            findPanelLayer = Hud.Node("PvP status panel", canvas.transform);
            findPanelLayer.Fill();
            var backdrop = Hud.Img(findPanelLayer, "PvP input blocker", Color.clear);
            backdrop.rectTransform.Fill(); backdrop.raycastTarget = !replay;
            findPanelRail = findUpperBar = findLowerBar = null;
            if (rail || FindResults)
            {
                findPanelRail = Hud.Img(findPanelLayer, "PvP side column", OzUi.GM950).rectTransform;
            }
            if (rail)
            {
                findUpperBar = Hud.Img(findPanelLayer, "Viewport upper margin", OzUi.GM950).rectTransform;
                findLowerBar = Hud.Img(findPanelLayer, "Viewport lower margin", OzUi.GM950).rectTransform;
            }
            float height = FindTracksAlerts ? 447 : 316;
            var panel = findPanel = Panel("PvP", 0, 0, 340, height);
            panel.SetParent(findPanelLayer, false);
            Label(panel, replay ? "REPLAY PAUSED" : local ? FindHeldMode.ToUpperInvariant() + " PAUSED" : FindActivity.ToUpperInvariant(),
                165, 21, 160, 14, OzUi.Muted);
            Label(panel, "My status", 16, 60, 260, 16, OzUi.Ink);
            FindStatusChoice(panel, "AVAILABLE", 16, 82, 136, true);
            FindStatusChoice(panel, "NOT AVAILABLE", 160, 82, 164, false);
            float cursor = 128;
            if (FindTracksAlerts)
            {
                for (int i = 0; i < FindAlertTitles.Length; i++)
                {
                    int category = i;
                    var row = FindRow(panel, 0, 308, 44, false);
                    row.TL(16, cursor, 308, 42);
                    FindIndicator(row, 9, 8, 11, FindAlertColors[category], false);
                    Label(row, FindAlertTitles[category], 26, 4, 274, 15, OzUi.Ink);
                    var detail = Label(row, FindAlertText(category), 26, 23, 274, 12, OzUi.Muted);
                    ClipReplayText(detail);
                    cursor += 45;
                }
            }
            else
            {
                Label(panel, "You are hidden and new alerts are paused.", 16, cursor + 5, 308, 14, OzUi.Muted).Body(16, cursor + 5, 308);
                cursor += 49;
            }

            var legend = Hud.Img(panel, "PvP indicator legend", OzUi.GM950);
            legend.rectTransform.TL(16, cursor + 4, 308, 76);
            legend.raycastTarget = false;
            IndicatorLegend("Available", 8, 6, FindQuiet);
            IndicatorLegend("Not available", 164, 6, FindQuiet, true);
            IndicatorLegend("Opportunity to play", 8, 29, FindAlertColors[0]);
            IndicatorLegend("Unread message", 164, 29, FindAlertColors[2]);
            IndicatorLegend("Invitation pending", 8, 52, FindAlertColors[3]);
            Button(panel, "Find Players", 16, cursor + 92, 136, OpenFindPlayers, height: 36);
            var close = Button(panel, replay ? "Resume Replay" : local ? "Resume Game" : "CLOSE", 160, cursor + 92,
                164, CloseFindPage, true, height: 36);
            if ((local || replay) && focusPvPResume && EventSystem.current) EventSystem.current.SetSelectedGameObject(close.gameObject);
            focusPvPResume = false;

            void IndicatorLegend(string caption, float x, float y, Color color, bool hollow = false)
            {
                FindIndicator(legend.transform, x, y + 3, 10, color, hollow);
                Label(legend.transform, caption, x + 16, y, 128, 12, OzUi.Ink);
            }
        }

        void LayoutPvPPanel()
        {
            if (page != Page.PvP || !findPanelLayer || !findPanel) return;
            var size = findPanelLayer.rect.size;
            if (size.x <= 0 || size.y <= 0) return;

            bool results = findPanelRail && !findUpperBar;
            float panelWidth = findPanel.rect.width, panelHeight = findPanel.rect.height;
            float maxWidth = Mathf.Min(panelWidth, size.x * (results ? .16f : .27f));
            float panelScale = Mathf.Min(maxWidth / panelWidth, (size.y - 2 * PvPEdge) / panelHeight);
            findPanel.localScale = Vector3.one * panelScale;
            findPanel.anchoredPosition = new Vector2(results ? PvPEdge : size.x - PvPEdge - panelWidth * panelScale,
                -(results ? findPvPPosition.y + PvPButtonHeight + 8 : PvPEdge + 36));
            if (!findPanelRail) return;

            float rail = maxWidth + 2 * PvPEdge;
            float fit = Mathf.Clamp01((size.x - rail) / size.x);
            if (results)
            {
                findPanelRail.TL(0, 0, rail, size.y);
                if (FindResults)
                {
                    findViewportResults = OpenZHud.I.EndScreen.PvPContent;
                    FitPvPViewport(findViewportResults, fit, rail);
                }
                return;
            }
            float margin = size.y * (1 - fit) * .5f;
            findPanelRail.TL(size.x - rail, 0, rail, size.y);
            findUpperBar.TL(0, 0, size.x - rail, margin);
            findLowerBar.TL(0, size.y - margin, size.x - rail, margin);
            var camera = Camera.main;
            if (camera != findViewportCamera)
            {
                if (findViewportCamera) findViewportCamera.rect = findPriorCameraRect;
                findViewportCamera = camera;
                if (camera) findPriorCameraRect = camera.rect;
            }
            if (camera)
            {
                var previous = findPriorCameraRect;
                var target = new Rect(previous.x, previous.y + previous.height * (1 - fit) * .5f,
                    previous.width * fit, previous.height * fit);
                if (camera.rect != target) camera.rect = target;
            }
            if (OpenZHud.I && OpenZHud.I.Root)
            {
                findViewportHud = OpenZHud.I.Root;
                FitPvPViewport(findViewportHud, fit);
            }
            if (FindReplayStatus) FitPvPViewport(overlayRoot, fit);
        }

        static void FitPvPViewport(RectTransform target, float scale, float left = 0)
        {
            var parent = (RectTransform)target.parent;
            var size = parent.rect.size;
            var position = new Vector2(left, size.y * (1 - scale) * .5f);
            if (target.anchorMax != Vector2.zero || target.sizeDelta != size || target.anchoredPosition != position)
                target.Anchor(Vector2.zero, Vector2.zero, position, size);
            if (target.localScale.x != scale) target.localScale = Vector3.one * scale;
        }

        void RestorePvPViewport()
        {
            if (findViewportCamera) findViewportCamera.rect = findPriorCameraRect;
            findViewportCamera = null;
            if (findViewportResults)
            {
                findViewportResults.Fill();
                findViewportResults.localScale = Vector3.one;
            }
            findViewportResults = null;
            if (!findViewportHud) return;
            findViewportHud.Fill();
            findViewportHud.pivot = Vector2.zero;
            findViewportHud.localScale = Vector3.one;
            findViewportHud = null;
        }

        void FindStatusChoice(Transform parent, string title, float x, float y, float width, bool available)
        {
            bool selected = available == findAvailable;
            var action = Button(parent, "    " + title, x, y, width, () => SetFindAvailable(available), selected);
            FindIndicator(action, 13, 16, 13, selected ? new Color(.28f, .26f, .21f) : (Color)FindQuiet, !available);
        }

        void FindLegend(Transform parent, string text, float x, float y, Color color, bool hollow = false)
        {
            FindIndicator(parent, x, y + 4, 13, color, hollow);
            Label(parent, text, x + 23, y, 253, 16, OzUi.Ink);
        }

        void FindIndicator(Transform parent, float x, float y, float size, Color color, bool hollow)
        {
            if (!findDisk) { findDisk = FindIndicatorTexture(false); findRing = FindIndicatorTexture(true); }
            var indicator = Hud.Node("Status indicator", parent).gameObject.AddComponent<RawImage>();
            indicator.rectTransform.TL(x, y, size, size);
            indicator.texture = hollow ? findRing : findDisk;
            indicator.color = color;
            indicator.raycastTarget = false;
        }

        static Texture2D FindIndicatorTexture(bool hollow)
        {
            const int size = 32;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float distance = Vector2.Distance(new Vector2(x, y), new Vector2(15.5f, 15.5f));
                    float alpha = Mathf.Clamp01(15.5f - distance) * (hollow ? Mathf.Clamp01(distance - 11.5f) : 1);
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)(255 * alpha));
                }
            texture.SetPixels32(pixels); texture.Apply(false, true);
            return texture;
        }

        string FindAlertText(int category)
        {
            if (category == 3 && findCounts[3] > 0)
            {
                var invitation = findState.invitations.FirstOrDefault(i => i.to == findId && i.response == 0 && findState.Compatible(i.from, findCompatibility));
                if (invitation != null) return FindName(invitation.from) + " invited you to play.";
            }
            int count = findCounts[category];
            if (category == 2 && count == 1)
            {
                var unread = findState.messages.FirstOrDefault(message => message.to == findId && !message.read &&
                    findState.Compatible(message.from, findCompatibility));
                if (unread != null) return "1 unread from " + FindName(unread.from);
            }
            return category switch
            {
                0 => count == 1 ? "1 open seat in a compatible game" : count + " open seats in compatible games",
                1 => count == 1 ? "1 compatible player available" : count + " compatible players available",
                2 => count == 1 ? "1 unread message" : count + " unread messages",
                _ => "No pending invitations"
            };
        }

        RectTransform FindPvPAnchor()
        {
            if (builtPage != page) return null;
            if (page == Page.ReplayViewer)
                return FindReplayContext ? replayPvPAnchor : null;
            if (page != Page.Entry) return null;
            if (originalMenu && originalMenu.isActiveAndEnabled) return originalMenu.PvPAnchor;
            return FindBattlefield || FindResults ? OpenZHud.I.PvPAnchor : null;
        }

        Rect PvPCanvasRect(RectTransform item)
        {
            var canvasRect = (RectTransform)canvas.transform;
            Vector2 Point(float x, float y)
            {
                var point = canvasRect.InverseTransformPoint(item.TransformPoint(x, y, 0));
                return new Vector2(point.x - canvasRect.rect.xMin, canvasRect.rect.yMax - point.y);
            }
            var topLeft = Point(item.rect.xMin, item.rect.yMax);
            var bottomRight = Point(item.rect.xMax, item.rect.yMin);
            return Rect.MinMaxRect(topLeft.x, topLeft.y, bottomRight.x, bottomRight.y);
        }

        bool PlacePvPButton(RectTransform anchor)
        {
            var anchorBox = PvPCanvasRect(anchor);
            var preferred = new Vector2(anchorBox.xMin, anchorBox.yMin);
            if (page == Page.ReplayViewer)
            {
                findPvPPosition = new Vector2(anchorBox.center.x - PvPButtonWidth * .5f, anchorBox.center.y - PvPButtonHeight * .5f);
                return true;
            }
            if (FindBattlefield || FindResults) preferred.y = anchorBox.yMax + 4;
            if (!FindBattlefield)
            {
                findPvPPosition = preferred;
                return true;
            }

            var size = ((RectTransform)canvas.transform).rect.size;
            var right = size.x - PvPEdge - PvPButtonWidth;
            var bottom = size.y - PvPEdge - PvPButtonHeight;
            findPvPObstacles.Clear();
            OpenZHud.I.PvPObstacles(findPvPObstacles);
            return TryPlace(preferred) || TryPlace(new Vector2(right, PvPEdge)) || TryPlace(new Vector2(right, 56)) ||
                TryPlace(new Vector2(PvPEdge, bottom)) || TryPlace(new Vector2(right, bottom));

            bool TryPlace(Vector2 position)
            {
                if (position.x < 0 || position.y < 0 || position.x + PvPButtonWidth > size.x || position.y + PvPButtonHeight > size.y)
                    return false;
                if (!PvPBoxFits(new Rect(position, new Vector2(PvPButtonWidth, PvPButtonHeight)), size, true))
                    return false;
                findPvPPosition = position;
                return true;
            }
        }

        bool PvPBoxFits(Rect box, Vector2 size, bool battlefield)
        {
            if (box.xMin < 0 || box.yMin < 0 || box.xMax > size.x || box.yMax > size.y) return false;
            if (!battlefield) return true;
            box.position -= Vector2.one * 4;
            box.size += Vector2.one * 8;
            foreach (var item in findPvPObstacles)
                if (item && item.gameObject.activeInHierarchy && box.Overlaps(PvPCanvasRect(item)))
                    return false;
            return true;
        }

        void UpdatePvPStrip()
        {
            var anchor = FindPvPAnchor();
            bool blocked = FindStatusBlocked;
            bool main = SceneManager.GetActiveScene().name == "MainMenu" && originalMenu;
            bool showUpdate = main && page == Page.Entry && !blocked && anchor && findLatestRelease != null;
            bool showStatus = canvas && findEnabled && findMode != 2 && !blocked && anchor && anchor.gameObject.activeInHierarchy &&
                (PlayerPrefs.HasKey(FindPlayersModePreference) || FindPreviewFlag) && PlacePvPButton(anchor);
            bool show = canvas && (showStatus || showUpdate);
            int category = -1;
            if (FindTracksAlerts)
                for (int i = findCounts.Length - 1; i >= 0; i--)
                    if (findCounts[i] > 0 && (findAlerts & (1 << i)) != 0) { category = i; break; }
            int key = show ? (main ? 100 : 0) + (findAvailable ? 300 : 0) + (showStatus ? 2000 : 0) +
                (showUpdate ? 1000 : 0) + (FindLocalGame ? 8000 : 0) + (category + 1) * 10 + findToast + 1 : -2;
            if (key == findStatusKey)
            {
                if (findPvPAnchor) PositionPvPAnchor(main);
                return;
            }
            findStatusKey = key;
            if (findPvPBlockerOwner && findPvPButton) findPvPBlockerOwner.RemoveBlocker(findPvPButton);
            findPvPButton = null;
            findPvPBlockerOwner = null;
            if (findStatusRoot) { findStatusRoot.gameObject.SetActive(false); Destroy(findStatusRoot.gameObject); }
            findPvPAnchor = findPvPHelp = findPvPToast = null;
            if (!show) return;
            findStatusRoot = Hud.Node("PvP status and notifications", canvas.transform);
            findStatusRoot.Fill();
            RectTransform status = null;
            if (showStatus)
            {
                findPvPAnchor = Hud.Node("PvP anchor", findStatusRoot);
                findPvPAnchor.TL(findPvPPosition.x, findPvPPosition.y, 0, 0);
                status = Button(findPvPAnchor, "PvP", 0, 0, PvPButtonWidth, OpenPvPStatus, height: PvPButtonHeight, alignLeft: true, rightPadding: 22);
                FindIndicator(status, 46, 9, 12, category < 0 ? FindQuiet : FindAlertColors[category], !findAvailable);
            }
            if (showUpdate) BuildFindUpdateNotice();
            if (showStatus && findToast >= 0 && (main || FindBattlefield))
            {
                var toast = findPvPToast = Hud.Node("PvP notification", findStatusRoot);
                toast.TL(0, 0, 460, 31);
                Hud.Plate(toast, "lg", 0, OzUi.AmberLo).raycastTarget = false;
                FindIndicator(toast, 13, 9, 13, FindAlertColors[findToast], false);
                Label(toast, FindAlertText(findToast), 35, 5, 410, 17, OzUi.Ink).graphic.raycastTarget = false;
            }
            if (OpenZHud.I && status)
            {
                findPvPBlockerOwner = OpenZHud.I;
                findPvPButton = status;
                findPvPBlockerOwner.AddBlocker(status);
            }
            if (status && (main || FindBattlefield))
                AddPvPStatusTip(status, main);
            if (findPvPAnchor) PositionPvPAnchor(main);
        }

        void PositionPvPAnchor(bool main)
        {
            var position = new Vector2(findPvPPosition.x, -findPvPPosition.y);
            if (findPvPAnchor.anchoredPosition != position) findPvPAnchor.anchoredPosition = position;
            var size = ((RectTransform)canvas.transform).rect.size;
            bool battlefield = FindBattlefield;
            float right = findPvPPosition.x + PvPButtonWidth + 6;
            if (findPvPHelp) TryPlaceAccessory(findPvPHelp, right, findPvPPosition.y, true);
            if (findPvPToast)
            {
                float x = main ? OzMenuLayout.MenuX : Mathf.Clamp(findPvPPosition.x, 0, Mathf.Max(0, size.x - findPvPToast.rect.width));
                TryPlaceAccessory(findPvPToast, x, main ? 52 : findPvPPosition.y + PvPButtonHeight + 10, false);
            }

            void TryPlaceAccessory(RectTransform accessory, float x, float y, bool mirror)
            {
                var box = new Rect(new Vector2(x, y), accessory.rect.size);
                bool fits = PvPBoxFits(box, size, battlefield);
                if (!fits && mirror)
                {
                    box.x = findPvPPosition.x - box.width - 6;
                    fits = PvPBoxFits(box, size, battlefield);
                }
                accessory.gameObject.SetActiveFast(fits);
                if (fits) accessory.anchoredPosition = new Vector2(box.x, -box.y);
            }
        }

        void AddPvPStatusTip(RectTransform status, bool main)
        {
            string text = main ? "Opens multiplayer status and alerts." :
                "Opens multiplayer status and alerts. Pauses Solo and Skirmish.";
            float width = main ? 295 : 492;
            findPvPHelp = Hud.Node("PvP help position", findStatusRoot);
            findPvPHelp.TL(0, 0, width, 30);
            var popup = Hud.Node("PvP help", findPvPHelp);
            popup.Fill();
            Hud.Plate(popup, "lg", 0, OzUi.AmberLo).raycastTarget = false;
            var label = Label(popup, "", 12, 4, width - 24, 17, OzUi.Ink);
            label.graphic.raycastTarget = false;
            popup.gameObject.SetActive(false);
            AddLobbyTip(status, label, text, popup.gameObject);
        }

        void BuildFindUpdateNotice()
        {
            if (findUpdateDeferred)
            {
                Button(findStatusRoot, "UPDATE AVAILABLE", 428, 760, 230,
                    () => { findUpdateDeferred = false; findStatusKey = -1; }, height: 36);
                return;
            }

            var panel = Hud.Node("Stable update notice", findStatusRoot);
            panel.TL(1273, 108, 588, 262);
            Hud.Plate(panel, "lg", 0, OzUi.AmberLo).raycastTarget = false;
            Label(panel, "OPENZ-VK " + findLatestRelease + " AVAILABLE", 24, 20, 540, 25, OzUi.Amber);
            Label(panel, "You have " + OzForkVersion.Number + ". Install the latest stable version to find more compatible players.",
                24, 74, 540, 21, OzUi.Ink).Body(24, 74, 540);
            Button(panel, findUpdateInstaller != null ? "GET INSTALLER" : "GET UPDATE", 24, 188, 192,
                () => Application.OpenURL(findUpdateInstaller ?? FindReleasePage), true);
            Button(panel, "WHAT'S NEW", 227, 188, 180, () => Application.OpenURL(FindReleasePage));
            Button(panel, "LATER", 418, 188, 145, () => { findUpdateDeferred = true; findStatusKey = -1; });
        }
    }
}

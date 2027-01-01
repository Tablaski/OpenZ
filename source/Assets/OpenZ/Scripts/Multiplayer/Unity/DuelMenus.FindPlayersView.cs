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
        const string FindChatHelp = "All DMs includes sent and received messages. Click a name or a message to chat privately.";
        const string FindGhostHelp = "Watch the match without taking a player seat.";
        const string FindWaitHelp = "Stay available and keep game alerts on to get a seat alert. Join when ready.";
        const string FindStopWaitingHelp = "Stop waiting for a seat in this game.";
        static Texture2D findDisk, findRing;
        CanvasGroup reviewInvitationPulse;
        const float PvPButtonWidth = 66, PvPButtonHeight = 30, PvPEdge = 16;
        RectTransform findPvPAnchor, findPvPButton, replayPvPAnchor, findPvPToast, findPvPHelp;
        RectTransform findPanelLayer, findPanel, findPanelRail, findViewportResults;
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
            if (!FindOnlineConfigured) Label(root, "LOCAL PREVIEW", 885, 54, 175, 16, OzUi.Amber);
            Button(root, "NOTIFICATIONS", 1074, 45, 188, () => { findDialog = FindDialog.Notifications; dirty = true; });
            Button(root, "AVAILABILITY SETTINGS", 1274, 45, 313, () =>
            {
                findModeDraft = findMode;
                findDialog = FindDialog.Availability;
                dirty = true;
            });
            Button(root, "CHANGE YOUR NAME", 1599, 45, 262, () => { findDraft = name; findDialog = FindDialog.Name; dirty = true; });
            Button(root, "PUBLIC GAMES", 60, 158, 223, () => { findGames = true; RefreshFindTab(); }, findGames);
            Button(root, "AVAILABLE PLAYERS", 291, 158, 242, () => { findGames = false; RefreshFindTab(); }, !findGames);
            var pending = PendingInvitation;
            // The invitation banner occupies the center of the tab row while visible.
            ClipReplayText(Hud.Label(root, "Player name", "Your name is " + name, 20, OzUi.Ink)
                .At(960, pending == null ? 181 : 124, OzH.C, true, 810));
            reviewInvitationPulse = null;
            if (pending != null)
            {
                nextInvitationExpiry = pending.until;
                var banner = Hud.Img(root,"Incoming invitation",new Color32(92,59,19,255));
                banner.rectTransform.TL(555,150,936,62);
                banner.raycastTarget = false;
                ClipReplayText(Label(root,FindName(pending.from) + " invited you to a lobby",574,168,587,21,OzUi.Amber));
                var review = Button(root,"REVIEW INVITATION",1175,154,312,() =>
                {
                    findIncoming = pending.id;
                    findDialog = FindDialog.Invitation;
                    dirty = true;
                },true,height:54);
                reviewInvitationPulse = review.gameObject.AddComponent<CanvasGroup>();
            }
            findRefreshLabel = Label(root, "", 1501, 172, 199, 17, OzUi.Muted);
            UpdateFindRefreshLabel();
            Button(root, "REFRESH", 1705, 158, 156, RefreshFindTab);

            float body = 227, height = 717;
            if (findParked || findBanner != null)
            {
                var band = Panel(findBanner ?? FindHeldMode + " game on hold", 60, body, 1801, 84);
                if (findParked)
                {
                    const string guidance = "Return to your game from here. Starting or joining online multiplayer ends it.";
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
            BuildFindSidebar(body,height,hint);
            bool resume = findParked || findPausedGame;
            Button(root, resume ? "Resume Game" : "BACK", 60, 976, resume ? 187 : 142, CloseFindPage, resume);
            Button(root, "JOIN BY LINK OR CODE", 1568, 976, 293, () => { findDialog = FindDialog.Link; dirty = true; }, enabled: !R.InMatch);
            if (findDialog != FindDialog.None) BuildFindDialog();
        }

        void BuildFindPeople(float top, float height, OzText hint)
        {
            var left = Panel("Available players", 60, top, 1150, height);
            Label(left, "Click a name to open a private chat.", 801, 20, 325, 17, OzUi.Muted);
            Label(left, "PLAYER", 30, 70, 258, 16, OzUi.Muted);
            Label(left, "ACTIVITY", 325, 70, 235, 16, OzUi.Muted);
            Label(left, "BUILD", 549, 70, 109, 16, OzUi.Muted);
            if (FindOnlineConfigured) Label(left, "CONNECTION", 655, 70, 180, 16, OzUi.Muted);
            var people = FindDirectoryPlayers.OrderBy(player => player.activity == "Idle" ? 0 : 1)
                .ThenBy(player => player.name, StringComparer.OrdinalIgnoreCase).ToArray();
            findSelected.IntersectWith(FindVisiblePlayers.Where(p => p.CanInvite).Select(p => p.id));
            var reserved = FindReservedGuests(findState);
            int inviteSlots = Math.Max(0, FindInvitationLimit - reserved.Count);
            var visible = Scroll(left, 24, 104, 1102, height - 205, false, Math.Max(height - 205, people.Length * 67));
            if (people.Length == 0) Label(visible, "No players are available right now.", 18, 19, 1000, 22, OzUi.Muted);
            for (int i = 0; i < people.Length; i++)
            {
                var player = people[i];
                bool compatible = player.MatchesGame(findCompatibility, RoomCompatibility.Local.Core);
                bool selected = findSelected.Contains(player.id);
                bool invited = reserved.Contains(player.id);
                var row = FindRow(visible, i, 1102, 67, selected);
                var playerName = Hud.Label(row, "Player name", player.name, 23, findChatTarget == player.id ? OzUi.Amber : OzUi.Ink)
                    .At(14, 33, OzH.L, true, 278);
                MakeChatLink(playerName, player.id, hint);
                Label(row, FindPlayerActivity(player), 301, 22, 221, 19, OzUi.Ink);
                Label(row, player.build, 528, 22, 108, 19, OzUi.Ink);
                if (FindOnlineConfigured && compatible)
                {
                    var ping = Button(row, FindConnectionLabel(player.id), 625, 12, 167,
                        () => CheckFindConnection(player.id), enabled: findAvailable && !player.InMatch, height: 43);
                    AddLobbyTip(ping, hint, findAvailable
                        ? "Measure latency to this player over Epic Online Services. Match latency is measured after joining."
                        : "Set yourself available to check a player's ping.");
                }
                bool showInvite = compatible || invited;
                if (showInvite)
                {
                    var selection = Button(row, invited ? "CANCEL" : selected ? "REMOVE" : "INVITE", 801, 12, 122,
                        () => { if (invited) CancelFindInvitation(player.id); else ToggleFindSelection(player.id, inviteSlots); },
                        enabled: selected || invited || player.CanInvite && findSelected.Count < inviteSlots, height: 43);
                    if (invited) AddLobbyTip(selection, hint, "Cancel the invitation and release its reservation.");
                }
                string action = showInvite ? "MESSAGE" : player.InMatch ? "VIEW CHAT" :
                    player.SupportsMessages(findCompatibility) ? "MESSAGE (DM ONLY)" : "DM REQUIRES UPDATE";
                var messageButton = Button(row, action, showInvite ? 933 : 801, 12, showInvite ? 151 : 283, () => OpenFindChat(player.id),
                    primary: findChatTarget == player.id, height: 43);
                AddLobbyTip(messageButton, hint, showInvite ? FindChatHelp : "Open private chat. Game invitations require matching game rules.");
            }
            Label(left, findSelected.Count + " selected / " + inviteSlots + (inviteSlots == 1 ? " invitation slot" : " invitation slots"),
                28, height - 84, 700, 20, OzUi.Ink);
            Label(left, "Click Invite on several rows, then Invite Selected to send them together.", 28, height - 54, 747, 17, OzUi.Muted);
            Button(left, "INVITE SELECTED (" + findSelected.Count + ")", 800, height - 84, 326, InviteFindSelected, true,
                findAvailable && findSelected.Count > 0 && inviteSlots > 0);

        }

        void BuildFindSidebar(float top,float height,OzText hint)
        {
            var invitations = findState.Accepted(findId).Where(i => i.to == findId).ToArray();
            float lobbyHeight = invitations.Length == 0 ? 123 : 230;
            var lobby = Panel("CREATE GAMES",1228,top,633,lobbyHeight);
            var privateLobby = Button(lobby, "NEW PRIVATE GAME", 24, 60, 276, () => StartFindMatch(false),
                enabled: !R.InMatch && !R.Connected && !R.Connecting);
            AddLobbyTip(privateLobby, hint, "Only invited players can enter this lobby.");
            var publicLobby = Button(lobby, "NEW PUBLIC GAME", 312, 60, 297, () => StartFindMatch(true), true,
                !R.InMatch && !R.Connected && !R.Connecting);
            AddLobbyTip(publicLobby, hint, FindPublicLobbyHelp);
            if (invitations.Length != 0)
            {
                var invites = Scroll(lobby,24,119,585,97,false,Math.Max(97,48*invitations.Length));
                for (int i = 0; i < invitations.Length; i++)
                {
                    var invite = invitations[i];
                    var row = FindRow(invites,i,585,48,false);
                    ClipReplayText(Label(row,"Host / " + FindName(invite.from),10,12,322,18,OzUi.Ink));
                    bool joining = R.Connecting || R.Connected;
#if OPENZ_EOS
                    joining |= findAdmission.id != null;
#endif
                    Button(row,joining ? "JOINING..." : "RETRY JOIN",343,4,217,() => JoinInvitedLobby(invite),enabled:!joining,height:39);
                }
            }
            float dmTop = lobbyHeight + 14;
            float dmHeight = height - dmTop;
            bool all = findChatTarget == null;
            var conversation = findState.messages.Where(m => m.Visible(findId, findChatTarget)).ToArray();
            var last = conversation.LastOrDefault();
            string title = all ? "ALL DIRECT MESSAGES" :
                "DM / " + FindPeerName(findChatTarget, last?.from == findId ? last?.recipientName : last?.senderName);
            var dm = Panel("", 1228, top + dmTop, 633, dmHeight);
            var header = Hud.Label(dm, "Chat context", title, 20, OzUi.Amber).At(24, 30, OzH.L, true, 316);
            ClipReplayText(header);
            header.graphic.raycastTarget = true;
            AddLobbyTip(header.rectTransform, hint, FindChatHelp);
            var inbox = Button(dm, "ALL DMs", 485, 12, 124, () => OpenFindChat(null), all, height: 36);
            AddLobbyTip(inbox, hint, FindChatHelp);
            MarkFindChatRead();
            float logHeight = dmHeight - (all ? 84 : 136);
            var log = Scroll(dm, 24, 63, 585, logHeight, false, logHeight);
            DrawFindLog(log, logHeight, conversation, hint, all);
            findDirectLog = all ? null : log;
            findDirectLogHeight = logHeight;
            if (all) return;
            if (FindOnlineConfigured && !findAvailable)
            {
                Label(dm, "You are hidden. Go available to chat.", 24, dmHeight - 49, 390, 18, OzUi.Muted);
                Button(dm, "GO AVAILABLE", 424, dmHeight - 58, 185, () =>
                {
                    SetFindAvailable(true);
                    focusFindChat = true;
                }, true);
                return;
            }
            string blocked =
                FindChatTargetBusy(findState) ? "This player is in a multiplayer match." :
                !findState.players.Any(p => p.id == findChatTarget && p.available) ? "This player is offline." :
                !findState.CanMessage(findChatTarget, findCompatibility) ? "Chat locked. This player must update to receive DMs." : null;
            if (blocked != null)
            {
                Label(dm, blocked, 24, dmHeight - 51, 585, 18, OzUi.Amber);
                return;
            }
            var input = Input(dm, "", 24, dmHeight - 58, 445, findChatDraft, value => findChatDraft = value, 160);
            findChatInput = input;
            if (focusFindChat && findDialog == FindDialog.None)
            {
                focusFindChat = false;
                EventSystem.current.SetSelectedGameObject(input.gameObject);
                input.ActivateInputField();
            }
            input.onSubmit.AddListener(_ => SendFindMessage());
            Button(dm, "SEND", 481, dmHeight - 58, 128, SendFindMessage);
        }

        InputField findChatInput;
        RectTransform findDirectLog;
        float findDirectLogHeight;

        void RefreshOpenDirectLog(string sender)
        {
            if (!findDirectLog || page != Page.FindPlayers || findDialog != FindDialog.None ||
                findChatTarget != sender || !IsTyping) return;
            // Keep the focused composer and its caret intact while new messages arrive.
            foreach (Transform child in findDirectLog)
            {
                child.gameObject.SetActive(false);
                Destroy(child.gameObject);
            }
            DrawFindLog(findDirectLog, findDirectLogHeight,
                findState.messages.Where(m => m.Visible(findId, sender)).ToArray(), null, false);
        }

        string FindPeerName(string id, string fallback) =>
            findState.players.FirstOrDefault(p => p.id == id)?.name ?? fallback ?? "Player";

        void DrawFindLog(RectTransform log, float logHeight, FindMessage[] conversation, OzText hint, bool all)
        {
            if (conversation.Length == 0)
                Label(log, all ? "Click a player name or MESSAGE to start a private chat." : "No messages yet.", 12, 18, 555, 17, OzUi.Muted);
            float messageTop = 7;
            foreach (var message in conversation)
            {
                bool mine = message.from == findId;
                string sender = mine ? (all ? "You to " + FindPeerName(message.to, message.recipientName) : "You") :
                    FindPeerName(message.from, message.senderName);
                // Directory messages expire 30 minutes after local creation or receipt.
                long ticks = message.until - System.TimeSpan.TicksPerMinute * 30;
                var sent = ticks > 0 && ticks <= System.DateTime.MaxValue.Ticks
                    ? new System.DateTime(ticks, System.DateTimeKind.Utc).ToLocalTime() : System.DateTime.Now;
                string line = DuelRuntime.ChatStamp(sent) + (sender + " : " + message.text).Replace('<', '‹').Replace('>', '›');
                var entry = Hud.Label(log, "Message", line, 26, OzUi.Ink).Body(12, messageTop, 1110);
                entry.rectTransform.localScale = new Vector3(.5f, .5f, 1);
                float messageHeight = Mathf.Ceil(entry.preferredHeight);
                entry.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, messageHeight);
                if (all) MakeChatLink(entry, message.Peer(findId), hint);
                messageTop += messageHeight * .5f + 4;
            }
            log.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, Mathf.Max(logHeight, messageTop));
            log.anchoredPosition = new Vector2(0, Mathf.Max(0, messageTop - logHeight));
        }

        void MakeChatLink(OzText label, string player, OzText hint)
        {
            label.graphic.raycastTarget = true;
            var link = label.rectTransform.gameObject.AddComponent<Button>();
            link.targetGraphic = label.graphic;
            link.onClick.AddListener(() => OpenFindChat(player));
            AddLobbyTip(label.rectTransform, hint, FindChatHelp);
        }

        static RectTransform FindRow(Transform parent, int i, float width, float height, bool selected)
        {
            var row = Hud.Img(parent, "Directory row", i % 2 == 0 ?
                new Color(.08f, .095f, .08f) : new Color(.105f, .12f, .105f));
            row.rectTransform.TL(0, i * height, width, height - 1);
            row.raycastTarget = false;
            if (selected) HighlightPlayerRow(row.rectTransform);
            return row.rectTransform;
        }

        void BuildFindGames(float top, float height, OzText hint)
        {
            var left = Panel("PUBLIC GAMES", 60, top, 1150, height);
            var records = FindVisibleGames.Where(g => g.isPublic).OrderBy(g => g.playing).ThenBy(g => g.name).ToArray();
            Label(left,"HOST / FORMAT",36,70,226,16,OzUi.Muted);
            Label(left,"MAP",276,70,233,16,OzUi.Muted);
            Label(left,"PLAYERS",522,70,96,16,OzUi.Muted);
            Label(left,"GHOSTS",626,70,100,16,OzUi.Muted);
            Label(left,"LOBBY",744,70,290,16,OzUi.Muted);
            var list = Scroll(left,24,104,1102,height-136,false,Math.Max(height-136,records.Length*88));
            if (records.Length == 0) Label(list,"No public games yet. Open a public lobby to host one.",18,19,1000,21,OzUi.Muted);
            for (int i=0;i<records.Length;i++)
            {
                var game = records[i];
                var row = FindRow(list,i,1102,88,game.host == findChatTarget);
                var host = Label(row,game.name,12,15,222,21,OzUi.Ink);
                ClipReplayText(host);
                MakeChatLink(host,game.host,hint);
                Label(row,game.format,12,49,222,16,OzUi.Muted);
                ClipReplayText(Label(row,FindMapTitle(game),252,15,238,18,OzUi.Ink));
                Label(row,FindGameStatus(game),252,49,235,16,OzUi.Muted);
                Label(row,$"{game.players} / {game.seats}",498,30,94,19,OzUi.Ink);
                Label(row,game.allowGhosts ? "Yes" : "No",602,30,96,18,game.allowGhosts ? OzUi.Go : OzUi.Muted);
                Button(row,"RULES",710,21,128,() => { rulesPreview = game; findDialog = FindDialog.Rules; dirty = true; });
                bool open = FindOpenSeats(game)>0, watch = CanWatchFindGame(game);
                if (open || watch)
                {
                    var join = Button(row,watch ? "JOIN AS GHOST" : "JOIN",850,watch ? 4 : 21,230,
                        () => JoinFindGame(game),true,!R.InMatch && !R.Connected && !R.Connecting,height:watch ? 37 : 46);
                    if (watch) AddLobbyTip(join,hint,FindGhostHelp);
                }
                if (!open)
                {
                    bool waiting = findWaiting == game.host;
                    var wait = Button(row,waiting ? "STOP WAITING" : "WAIT FOR A SEAT",850,watch ? 45 : 21,230,
                        () => ToggleFindWait(game),height:watch ? 37 : 46);
                    AddLobbyTip(wait,hint,waiting ? FindStopWaitingHelp : FindWaitHelp);
                }
            }
        }

        static string FindMapTitle(FindGame game) => !string.IsNullOrEmpty(game.mapName) ? game.mapName :
            OzAiMapCatalog.FindSkirmishMap(game.map)?.Name ?? game.map;

        void DrawFindRules()
        {
            var game = FindVisibleGames.FirstOrDefault(g => g.host == rulesPreview.host && g.invitation == rulesPreview.invitation) ?? rulesPreview;
            var panel = Panel("LOBBY RULES",210,86,1500,908);
            Button(panel,"CLOSE",1260,18,210,() => { findDialog = FindDialog.None; dirty = true; });
            ClipReplayText(Label(panel,game.name+"  /  "+FindMapTitle(game)+"  /  "+game.format,30,78,1420,24,OzUi.Ink));
            Label(panel,"Last advertised settings. The host can change them before the match.",30,121,1400,17,OzUi.Muted);
            var map = OzAiMapCatalog.FindSkirmishMap(game.map);
            var preview = map == null ? null : SkirmishMinimap(map);
            if (preview) DrawPortfolioImage(panel,preview,30,174,526,450);
            else Label(panel,"Map preview unavailable",30,218,510,20,OzUi.Muted);
            Label(panel,FindGameStatus(game)+$"   /   {game.players} of {game.seats} players",30,662,532,20,OzUi.Ink);
            Label(panel,game.allowGhosts ? "Ghosts allowed during play" : "Ghost arrivals closed during play",30,705,532,18,OzUi.Ink);
            var r = game.PreviewRules();
            if (r == null) { Label(panel,"This host has not published detailed rules.",610,187,800,21,OzUi.Muted); return; }
            var body = Scroll(panel,584,166,884,708,false,708);
            float y = 16;
            void Line(string text,bool heading = false)
            {
                if (heading) y += 12;
                var label = Hud.Label(body,"Rule",text,heading ? 20 : 18,heading ? OzUi.Amber : OzUi.Ink).Body(20,y,834);
                y += Mathf.Max(25,Mathf.Ceil(label.preferredHeight))+9;
            }
            string On(bool value) => value ? "On" : "Off";
            string Tech(int value) => value == 0 ? "Map default" : TechLabel(value);
            string Units(IEnumerable<string> units)
            {
                var names = units.Where(t => !string.IsNullOrEmpty(t)).Select(t => UnitName(
                    t == "heavy" && r.UseHeavy1996 ? DuelUnitRoster.Heavy1996 :
                    t == "missile_launcher" && r.ClassicMissileLauncher ? DuelUnitRoster.MissileLauncher1996 : t));
                string list = string.Join(", ",names);
                return list.Length == 0 ? "None" : list;
            }
            Line("COMMON RULES",true);
            Line($"Opening orders  {r.PlanningSeconds} s     /     Radar loss  {OzBattleOptions.RadarName(r.RadarLoss)}");
            if (!r.FreeForAll) Line($"Friendly fire  {On(r.FriendlyFire)}     /     All for one  {On(r.AllForOne)}");
            Line($"Fort defense  {On(r.OpenZFortDefense)}     /     Replace turrets  {On(r.ReplaceFortTurrets)}");
            Line($"No missile turrets on fort territory  {On(r.NoFortMissiles)}");
            if (r.FortMissileNerf1996) Line($"{OzBattleOptions.FortMissileNerf1996Label}  {On(true)}");
            Line($"1996 movement  {On(!r.DisableMoveSpeed1996)}     /     Howitzer spread  {DuelRules.HowitzerSpreadName(r.HowitzerUnprecision)}");
            Line("ALLOWED UNITS",true);
            Line(Units(DuelUnitRoster.Lobby.Where(r.Allows)));
            Line("PRODUCTION RULES",true);
            Line($"Vehicle tech  {Tech(r.VehicleTech)}     /     Robot tech  {Tech(r.RobotTech)}");
            Line($"Territory cap  {r.TerritoryCap}%  ({(r.ProgressiveTerritory ? "progressive" : "fixed")})     /     Fort speedup  {r.FortSpeedup}%  ({(r.ProgressiveFort ? "progressive" : "fixed")})");
            Line("STARTING UNITS",true);
            Line("Fort turrets   "+(r.OverrideFortTurrets ? Units(r.FortTurrets.Select(t => DuelRules.StartingAtFort(t, r.NoFortMissiles, r.Allows))) : "Map default"));
            Line("Shared units   "+Units(r.Common.Select(t => DuelRules.StartingAtFort(t, r.NoFortMissiles, r.Allows))));
            Line("Map balancing   /   "+On(r.PlayerBalancingEnabled));
            Line(OzBattleOptions.PlayerBalancingLabel,true);
            bool individual = OzAiMapCatalog.FindOfficialMap(game.map) == null;
            bool standard = true;
            for (int seat=0;seat<8;seat++)
            {
                if (!individual || !r.HasPlayerAdjustments(seat)) continue;
                standard = false;
                string capture = new[]{"Off","Replace weak build","Cancel production"}[r.AiFactoryCapture[seat]];
                Line($"Fort {seat+1}     /     Build time  {r.BuildPercent[seat]:0.#}%     /     Idle AI  {r.AiIdleSeconds[seat]} s     /     Capture  {capture}");
                Line("Extra units   "+Units(r.Extras.Skip(seat*4).Take(4).Select(t => DuelRules.StartingAtFort(t, r.NoFortMissiles, r.Allows))));
            }
            if (standard) Line("No individual adjustments active.");
            body.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,Mathf.Max(708,y+16));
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
                case FindDialog.Rules:
                    DrawFindRules();
                    break;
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
                    var incoming = findState.invitations.FirstOrDefault(i => i.id == findIncoming && i.to == findId &&
                        i.response == 0 && i.until >= FindPlayersDirectory.Now);
                    BuildFindConfirmation("LOBBY INVITATION", incoming == null ? "This invitation has expired." :
                        FindName(incoming.from) + " invited you to a lobby. Accept to join now." +
                        (findPausedGame ? " Joining ends your current game." : ""),
                        "DECLINE", "ACCEPT & JOIN", () => RespondToFindInvitation(false), () => RespondToFindInvitation(true), incoming != null);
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
            Label(panel, "Let other players find you while you play Solo or Skirmish. You can change this anytime in Find Players.",
                30, 79, 974, 23, OzUi.Ink).Body(30, 79, 974);
            string[] labels = { "I'M ALWAYS AVAILABLE TO PLAY MULTIPLAYER", "I'LL SET MY AVAILABILITY MYSELF", "Disabled" };
            string[] explanations = { "While the game is open, other players can see your name and activity. You receive alerts for players, seats, messages and invitations.",
                "The PvP button and alerts stay on. Use the button to choose when other players can see you in Find Players.",
                "You are available while in Find Players or a multiplayer lobby. Everywhere else, you are unavailable and background alerts are off." };
            for (int i = 0; i < labels.Length; i++)
            {
                int mode = i;
                var button = Button(panel, labels[i], 30, 144 + i * 105, 974, () => { findModeDraft = mode; dirty = true; },
                    findModeDraft == i, height: 42, alignLeft: true, leftPadding: 46, rightPadding: 16);
                FindIndicator(button, 17, 14, 14, findModeDraft == i ? (Color)OzUi.GM950 : FindQuiet, findModeDraft != i);
                Label(panel, explanations[i], 48, 196 + i * 105, 950, 17, OzUi.Muted).Body(48, 196 + i * 105, 950);
            }
            Button(panel, findDialog == FindDialog.Welcome ? "CONTINUE" : "APPLY", 754, 477, 250, ApplyFindMode, true);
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

        readonly OzText[] findAlertDetails = new OzText[FindAlertTitles.Length];

        void BuildPvPStatus()
        {
            bool local = findPausedGame, replay = FindReplayStatus;
            findPanelLayer = Hud.Node("PvP status panel", canvas.transform);
            findPanelLayer.Fill();
            var backdrop = Hud.Img(findPanelLayer, "PvP input blocker", Color.clear);
            backdrop.rectTransform.Fill(); backdrop.raycastTarget = !replay;
            if (!replay)
            {
                var dismiss = backdrop.gameObject.AddComponent<Button>();
                dismiss.navigation = new Navigation { mode = Navigation.Mode.None };
                dismiss.transition = Selectable.Transition.None;
                dismiss.onClick.AddListener(CloseFindPage);
            }
            findPanelRail = FindResults && !local && !replay
                ? Hud.Img(findPanelLayer, "PvP side column", OzUi.GM950).rectTransform : null;
            float height = FindTracksAlerts ? 478 : 318;
            var panel = findPanel = Panel("PvP", 0, 0, 340, height);
            panel.SetParent(findPanelLayer, false);
            Button(findPanelLayer, "PvP", findPvPPosition.x, findPvPPosition.y, PvPButtonWidth,
                CloseFindPage, true, height: PvPButtonHeight, fontSize: 13);
            Label(panel, replay ? "REPLAY PAUSED" : local ? FindHeldMode.ToUpperInvariant() + " PAUSED" : FindActivity.ToUpperInvariant(),
                136, 22, 188, 14, OzUi.Muted);
            Label(panel, "My status", 20, 58, 260, 15, OzUi.Ink);
            FindStatusChoice(panel, "Available", 16, 84, 136, true);
            FindStatusChoice(panel, "Not available", 160, 84, 164, false);
            float cursor = 134;
            if (FindTracksAlerts)
            {
                for (int i = 0; i < FindAlertTitles.Length; i++)
                {
                    int category = i;
                    var row = FindRow(panel, 0, 308, 46, false);
                    row.TL(16, cursor, 308, 46);
                    FindIndicator(row, 11, 9, 10, FindAlertColors[category], false);
                    Hud.Label(row, "Alert title", FindAlertTitles[category], 15, OzUi.Ink).At(32, 14, OzH.L, true, 266);
                    var detail = Label(row, FindAlertText(category), 32, 26, 266, 13, OzUi.Muted);
                    findAlertDetails[category] = detail;
                    ClipReplayText(detail);
                    if (category == 2)
                    {
                        var background = row.GetComponent<Image>();
                        background.raycastTarget = true;
                        var messages = row.gameObject.AddComponent<Button>();
                        messages.targetGraphic = background;
                        messages.onClick.AddListener(OpenPvPMessages);
                    }
                    cursor += 52;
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
            Button(panel, "Find Players", 16, cursor + 92, 136, OpenFindPlayers, height: 32, fontSize: 15);
            var close = Button(panel, replay ? "Resume Replay" : local ? "Resume Game" : "CLOSE", 160, cursor + 92,
                164, CloseFindPage, true, height: 32, fontSize: 15);
            if ((local || replay) && focusPvPResume && EventSystem.current) EventSystem.current.SetSelectedGameObject(close.gameObject);
            focusPvPResume = false;

            void IndicatorLegend(string caption, float x, float y, Color color, bool hollow = false)
            {
                FindIndicator(legend.transform, x, y + 3, 10, color, hollow);
                Hud.Label(legend.transform, "Indicator label", caption, 12, OzUi.Ink).At(x + 16, y + 8, OzH.L, true, 128);
            }
        }

        void LayoutPvPPanel()
        {
            if (page != Page.PvP || !findPanelLayer || !findPanel) return;
            var size = findPanelLayer.rect.size;
            if (size.x <= 0 || size.y <= 0) return;

            bool results = findPanelRail;
            float panelWidth = findPanel.rect.width, panelHeight = findPanel.rect.height;
            float maxWidth = Mathf.Min(panelWidth, size.x * (results ? .16f : .27f));
            float panelScale = Mathf.Min(maxWidth / panelWidth, (size.y - 2 * PvPEdge) / panelHeight);
            findPanel.localScale = Vector3.one * panelScale;
            bool left = results || findPvPPosition.x + PvPButtonWidth * .5f < size.x * .5f;
            float top = findPvPPosition.y + PvPButtonHeight + 8;
            float height = panelHeight * panelScale;
            if (top + height > size.y - PvPEdge)
                top = Mathf.Max(PvPEdge, findPvPPosition.y - 8 - height);
            findPanel.anchoredPosition = new Vector2(left ? PvPEdge : size.x - PvPEdge - panelWidth * panelScale,
                -top);
            if (!findPanelRail) return;

            float rail = maxWidth + 2 * PvPEdge;
            float fit = Mathf.Clamp01((size.x - rail) / size.x);
            findPanelRail.TL(0, 0, rail, size.y);
            if (FindResults)
            {
                findViewportResults = OpenZHud.I.EndScreen.PvPContent;
                FitPvPViewport(findViewportResults, fit, rail);
            }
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
            if (findViewportResults)
            {
                findViewportResults.Fill();
                findViewportResults.localScale = Vector3.one;
            }
            findViewportResults = null;
        }

        void FindStatusChoice(Transform parent, string title, float x, float y, float width, bool available)
        {
            bool selected = available == findAvailable;
            var action = Button(parent, title, x, y, width, () => SetFindAvailable(available), selected,
                height: 34, alignLeft: true, leftPadding: 34, rightPadding: 10, fontSize: 15);
            FindIndicator(action, 12, 11, 12, selected ? new Color(.28f, .26f, .21f) : (Color)FindQuiet, !available);
        }

        void FindLegend(Transform parent, string text, float x, float y, Color color, bool hollow = false)
        {
            FindIndicator(parent, x, y + 4, 13, color, hollow);
            Hud.Label(parent, "Notification legend", text, 16, OzUi.Ink).At(x + 23, y + 10.5f, OzH.L, true, 253);
        }

        static void FindIndicator(Transform parent, float x, float y, float size, Color color, bool hollow)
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
                var invitation = findState.invitations.FirstOrDefault(i => i.to == findId && i.response == 0 && findState.Compatible(i.from, findCompatibility, RoomCompatibility.Local.Core));
                if (invitation != null) return FindName(invitation.from) + " invited you to play.";
            }
            int count = findCounts[category];
            if (category == 2 && count == 1)
            {
                var unread = findState.messages.FirstOrDefault(message => message.to == findId && !message.read &&
                    findState.CanMessage(message.from, findCompatibility));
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
                status = Button(findPvPAnchor, "PvP", 0, 0, PvPButtonWidth, OpenPvPStatus, height: PvPButtonHeight, alignLeft: true, rightPadding: 24, leftPadding: 9, fontSize: 13);
                FindIndicator(status, 46, 9, 12, category < 0 ? FindQuiet : FindAlertColors[category], !findAvailable);
            }
            if (showUpdate) BuildFindUpdateNotice();
            if (showStatus && findToast >= 0 && (main || FindBattlefield))
            {
                var toast = findPvPToast = Hud.Node("PvP notification", findStatusRoot);
                toast.TL(0, 0, 460, PvPButtonHeight);
                Hud.Plate(toast, "lg", 0, OzUi.AmberLo).raycastTarget = false;
                FindIndicator(toast, 13, (PvPButtonHeight - 13) * .5f, 13, FindAlertColors[findToast], false);
                var message = Hud.Label(toast, "Notification text", FindAlertText(findToast), 17, OzUi.Ink)
                    .FillParent(OzH.L, l: 35, r: 15, width: 460);
                ClipReplayText(message);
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
            float right = findPvPPosition.x + PvPButtonWidth + 10;
            // Include the plate shadow in both screen bounds and HUD collision checks.
            var shadow = new Vector2(5, 6);
            if (findPvPToast)
            {
                float x = main ? Mathf.Max(right, OzMenuLayout.MenuX) :
                    Mathf.Clamp(findPvPPosition.x, 0, Mathf.Max(0, size.x - findPvPToast.rect.width - shadow.x));
                float y = main ? findPvPPosition.y : findPvPPosition.y + PvPButtonHeight + 10;
                PlaceAccessory(findPvPToast, x, y, x, findPvPPosition.y - findPvPToast.rect.height - 10);
                if (main && findPvPToast.gameObject.activeSelf) right = x + findPvPToast.rect.width + 10;
            }
            if (findPvPHelp)
                PlaceAccessory(findPvPHelp, right, findPvPPosition.y,
                    findPvPPosition.x - findPvPHelp.rect.width - 10, findPvPPosition.y);

            void PlaceAccessory(RectTransform accessory, float x, float y, float alternateX, float alternateY)
            {
                var box = new Rect(new Vector2(x, y), accessory.rect.size + shadow);
                bool fits = PvPBoxFits(box, size, battlefield);
                if (!fits && battlefield)
                {
                    box.position = new Vector2(alternateX, alternateY);
                    fits = PvPBoxFits(box, size, true);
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
            var label = Hud.Label(popup, "Help text", "", 17, OzUi.Ink).FillParent(OzH.L, l: 12, r: 12, width: width);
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

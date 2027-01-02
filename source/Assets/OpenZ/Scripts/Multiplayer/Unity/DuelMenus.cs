using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using OpenZ.Sim;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace OpenZ.Multiplayer
{
    public sealed partial class DuelMenus : MonoBehaviour
    {
        enum Page { Entry, Connect, Lobby, Loading, End, Diagnostics, MatchRequest, Reconnect, Skirmish, RoomVote, RoomPlayers, SkirmishLoading, Portfolio, ReplayLibrary, ReplayViewer, ReplayLiveNote, FindPlayers, PvP }
        float? listenerVolumeBeforeMapEditor;

        void SetMapEditorQuiet(bool quiet)
        {
            if (quiet == listenerVolumeBeforeMapEditor.HasValue) return;
            if (quiet)
            {
                listenerVolumeBeforeMapEditor = AudioListener.volume;
                AudioListener.volume = 0f;
            }
            else
            {
                AudioListener.volume = listenerVolumeBeforeMapEditor.Value;
                listenerVolumeBeforeMapEditor = null;
            }
        }

        void OnDisable() => SetMapEditorQuiet(false);
        Page currentPage, builtPage;
        Page page
        {
            get => currentPage;
            set
            {
                currentPage = value;
                if (value != Page.Portfolio) SetMapEditorQuiet(false);
                if (!AllowsDebugDelivery(value))
                {
                    Replay.DebugReportDelivery.SetMenuAvailable(false);
                    debugUploadIndicator?.Show(default);
                }
            }
        }

        static bool AllowsDebugDelivery(Page menu) =>
            menu is Page.Entry or Page.Connect or Page.Skirmish or Page.Portfolio or Page.ReplayLibrary or Page.ReplayViewer;
        Replay.DebugUploadIndicator debugUploadIndicator;
        bool pauseWasOpen;
        readonly List<(string text, double expires, bool chat)> notices = new List<(string, double, bool)>();
        DuelRuntime R => DuelRuntime.I;
        Canvas canvas;
        RectTransform root, overlayRoot, unitDialog;
        OpenZMainMenu originalMenu;
        bool dirty = true;
        int pickerGroup = -1, pickerSlot;
        string previewKey;
        Texture2D mapPreview;
        string name = "PLAYER", address = "127.0.0.1", port = "27888", invite = "", chat = "";
        OzText ping, lobbyConnectionStatus, planningTime;
        Image planningProgress;
        InputField chatField;
        ScrollRect lobbyChatScroll;
        Text lobbyChatLog;
        float onlineChatPosition;
        bool advanced;
        bool MultiplayerOptionsPage => page == Page.Connect && !advanced;
        string lastConnectionStatus, lastRoom;
        double endedAt = -1;
        public bool IsTyping => OzForkOptions.BindingChat ||
            (EventSystem.current && EventSystem.current.currentSelectedGameObject &&
             EventSystem.current.currentSelectedGameObject.TryGetComponent<InputField>(out var input) && input.isFocused);
        Key ChatKey => (Key)PlayerPrefs.GetInt("oz_duel_chat_key", (int)Key.Enter);
        public bool CapturesInput => page != Page.Entry || findClosedFrame == Time.frameCount || MatchChatOpen || R.RoomModerationActive ||
            multiplayerNoticeTitle != null || (R.InMatch && !R.Playing && !R.Planning);
        public void Refresh() { dirty = true; }
        internal void ShowMultiplayerEntry()
        {
            advanced = false;
            ShowConnect();
        }

        public void ShowConnect() { page = Page.Connect; dirty = true; }
        string invitationNotice;
        public void ShowLobby() { ResetOnlineLobby(); invitationNotice = null; lobbyTab = LobbyTab.Map; roomTab = 0; roomModeration = null; commonSection = CommonSection.Radar; roomFullMap = combatDropdown = roomPresets = false; page = Page.Lobby; dirty = true; }
        internal void ShowEndLobby()
        {
            invitationNotice = null;
            lobbyTab = LobbyTab.Map;
            roomTab = 0;
            pickerGroup = -1;
            lobbyDialog = LobbyDialog.None;
            CloseOnlinePlayerMenu();
            OpenOnlinePopup(OnlinePopup.None);
            page = Page.Lobby;
            dirty = true;
        }

        internal void ShowRoomPlayers()
        {
            if (!R.BeginRoomModeration()) return;
            CloseOverlay();
            roomModeration = null;
            page = Page.RoomPlayers;
            dirty = true;
        }

        string multiplayerNoticeTitle, multiplayerNoticeBody;
        bool multiplayerNoticeUpdate, retryFindHost;

        internal void ShowRoomRemoval(bool banned, string note)
        {
            bool update = note == RoomCompatibility.UpdateNotice;
            ReturnClientToFindPlayers(retry: false);
            // The first search can arrive before the host has published the vacant seat.
            if (!banned) findDepartureRefresh = Time.realtimeSinceStartupAsDouble + 3;
            multiplayerNoticeTitle = banned ? "KICKED AND BANNED" : "KICKED FROM THE LOBBY";
            multiplayerNoticeBody = banned ? "The host removed you. You can rejoin once the host lifts the ban." :
                "The host removed you from the multiplayer lobby.";
            if (!update && !string.IsNullOrWhiteSpace(note))
                multiplayerNoticeBody += "\n" + SafeModerationText(note);
            multiplayerNoticeUpdate = update;
        }

        void ReturnClientToFindPlayers(bool retry)
        {
            OzConfirm.Dismiss();
            LeaveRoom(retry);
            findBanner = null;
            OpenFindPlayers(afterDisconnect: true);
        }

        public void ShowError()
        {
            string reason = R.Status;
            bool update = reason?.EndsWith(RoomCompatibility.UpdateNotice, StringComparison.Ordinal) == true;
            OzConfirm.Dismiss();
            if (!R.IsHost) ReturnClientToFindPlayers(retry: !update);
            else
            {
                retryFindHost |= findHostLink != null || findHandoff && !findHostByLink;
                ReleaseFindRoomInvitations();
                findHandoff = findHostByLink = false;
                CloseOnlinePlayerMenu();
                OpenOnlinePopup(OnlinePopup.None);
                page = R.HostedRoom != null || R.View != null ? Page.Lobby : Page.Connect;
            }
            multiplayerNoticeTitle = "MULTIPLAYER CONNECTION LOST";
            multiplayerNoticeBody = (R.IsHost ? "The lobby connection stopped. Your lobby settings are still here." :
                "Could not stay connected to the lobby. You can try joining again from Find Players.") +
                (string.IsNullOrWhiteSpace(reason) ? "" : "\n" + SafeModerationText(reason));
            multiplayerNoticeUpdate = update;
            dirty = true;
        }

        static string SafeModerationText(string text) => new string(text.Where(c => !char.IsControl(c)).Take(160).ToArray())
            .Replace('<', '(').Replace('>', ')');

        internal void ShowMultiplayerInputError(string reason)
        {
            multiplayerNoticeTitle = "MULTIPLAYER";
            multiplayerNoticeBody = SafeModerationText(reason);
            multiplayerNoticeUpdate = false;
            dirty = true;
        }

        void RetryHostConnection()
        {
            findHandoff = retryFindHost;
            retryFindHost = false;
            R.RetryHosting();
        }

        void BuildMultiplayerNotice()
        {
            if (multiplayerNoticeTitle == null) return;
            void Close()
            {
                multiplayerNoticeTitle = multiplayerNoticeBody = null;
                multiplayerNoticeUpdate = false;
                dirty = true;
            }
            if (multiplayerNoticeUpdate)
            {
                DrawRoomUpdatePrompt(Close, backLabel: "OK");
                return;
            }
            DimMultiplayerBackground();
            var panel = Panel(multiplayerNoticeTitle, 540, 401, 840, 278);
            Label(panel, multiplayerNoticeBody, 30, 66, 780, 21, OzUi.Ink).Body(30, 66, 780);
            Button(panel, "OK", 323, 206, 194, Close, true);
        }
        public void ShowInGameMenu() { if (R.MatchMenusBlocked) return; CloseOverlay(); FindFirstObjectByType<OpenZPauseMenu>()?.Open(); }
        public void ShowCommunications() { OpenChat(); }
        internal void ShowRoomVote()
        {
            FindFirstObjectByType<OpenZPauseMenu>()?.Close();
            if (OzConfirm.Blocks) OzConfirm.Dismiss();
            ResetMapChangeDraft();
            page = Page.RoomVote;
            dirty = true;
        }
        internal void CloseRoomVote() { if (page == Page.RoomVote) CloseOverlay(); }
        public void CloseOverlay()
        {
            if (page == Page.ReplayLibrary && analysisTab) CloseAnalysis();
            if (page == Page.PvP) RestoreFindGame();
            if (page == Page.RoomPlayers) R.EndRoomModeration();
            CloseMatchChat();
            FindFirstObjectByType<OpenZPauseMenu>()?.Close();
            page = Page.Entry;
            dirty = true;
        }
        public void NotifyChat(string message) => NotifyMatch(message, chat: true);

        internal void NotifyMatch(string message, bool chat = false)
        {
            if (!R.Playing) return;
            notices.Add((message, Time.realtimeSinceStartupAsDouble + 10, chat));
            if (notices.Count > 4) notices.RemoveAt(0);
            if (page == Page.Entry) dirty = true;
        }
        void Awake() { name = PlayerPrefs.GetString("oz_duel_name", "PLAYER"); }
        void Update()
        {
            if (botRenameOverlay)
            {
                if (page != botRenamePage) CloseBotRename();
                else if (Keyboard.current?.escapeKey.wasPressedThisFrame == true)
                { CloseBotRename(); return; }
            }
            TickTcpScan();
            TickFindPlayers();
            var scene = SceneManager.GetActiveScene();
            SetMapEditorQuiet(page == Page.Portfolio && (portfolioPage == PortfolioPage.Editor || retouch != null) && scene.name == "MainMenu");
            bool editor = OzUnitEditor.IsPlayground(scene);
            bool localMenu = AllowsDebugDelivery(page) && (editor || page == Page.ReplayViewer && replayViewer ||
                scene.name == "MainMenu" && !(originalMenu && originalMenu.IsLoadingSolo));
            Replay.DebugReportDelivery.SetMenuAvailable(localMenu &&
                !R.InMatch && !R.Connecting && !R.Connected && R.OnlineRoom == null &&
                !CheckingFindRelease);
            TickEdit();
            UpdateDebugUploadIndicator(editor);
            int proposalWait = (int)Math.Ceiling(R.ProposalWait);
            if (proposalWait != lastProposalWait) { lastProposalWait = proposalWait; if (page == Page.Lobby) dirty = true; }
            var nativePause = OpenZHud.I ? OpenZHud.I.Pause : null;
            bool pauseOpen = nativePause && nativePause.IsOpen;
            if (pauseOpen != pauseWasOpen) { pauseWasOpen = pauseOpen; dirty = true; }
            if (notices.RemoveAll(n => n.expires <= Time.realtimeSinceStartupAsDouble) > 0) dirty = true;
            if (!R.InMatch && notices.Count > 0) { notices.Clear(); dirty = true; }
            if (page == Page.Skirmish && skirmishGalleryOpen && Keyboard.current?.escapeKey.wasPressedThisFrame == true)
                CloseSkirmishGallery();
            if (page == Page.Portfolio && Keyboard.current?.escapeKey.wasPressedThisFrame == true)
                HandlePortfolioBack();
            if (Keyboard.current?.escapeKey.wasPressedThisFrame == true && (skirmishDragGhost || selectedFort >= 0 || onlineSelectedSeat >= 0))
            {
                onlineDragSeat = onlineSelectedSeat = draggedFort = selectedFort = skirmishSelectedSeat = -1;
                ClearSkirmishDrag();
                dirty = true;
            }
            if (!FollowingHost && !OzAiMapGallery.IsOpen && (page == Page.Lobby || page == Page.Skirmish) && (pickerGroup >= 0 || lobbyDialog != LobbyDialog.None || combatDropdown) && Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
            { pickerGroup = -1; lobbyDialog = LobbyDialog.None; combatDropdown = false; dirty = true; }
            if (OnlineRoomPage && (!FollowingHost || LocalLobbyOverlay) && onlinePopup != OnlinePopup.None && Keyboard.current != null &&
                Keyboard.current.escapeKey.wasPressedThisFrame && !IsTyping)
                OpenOnlinePopup(OnlinePopup.None);
            if (OnlineRoomPage && (!FollowingHost || LocalLobbyOverlay) && onlinePlayerMenu != null && Keyboard.current != null &&
                Keyboard.current.escapeKey.wasPressedThisFrame && !IsTyping)
            {
                CloseOnlinePlayerMenu();
            }
            if (page == Page.Lobby && (lastConnectionStatus != R.ConnectionStatus || lastRoom != R.OnlineRoom))
            { lastConnectionStatus = R.ConnectionStatus; lastRoom = R.OnlineRoom; dirty = true; }
            if (R.InMatch && R.Game && R.Game.World.GameOver)
            {
                if (endedAt < 0) endedAt = Time.realtimeSinceStartupAsDouble;
                // The standard end screen owns the statistics and return-to-lobby controls.
            }
            else endedAt = -1;
            if (page == Page.Diagnostics && !R.Playing) { page = Page.Entry; dirty = true; }
            if (!R.EndLobbyOpen && !R.MatchMenusBlocked && R.InMatch && R.Playing && Keyboard.current != null)
            {
                bool battlefieldInput = page == Page.Entry && !pauseOpen && !OzConfirm.Blocks && !MatchChatOpen && !IsTyping;
                if (battlefieldInput && !(R.Game && R.Game.World.GameOver) &&
                    !OzBuildKeys.TakesPriority(Keyboard.current, ChatKey) && Keyboard.current[ChatKey].wasPressedThisFrame) OpenChat();
                else if (page is not (Page.Entry or Page.ReplayLiveNote or Page.ReplayViewer) && !OzConfirm.Blocks && Keyboard.current.escapeKey.wasPressedThisFrame)
                { page = Page.Entry; dirty = true; }
            }
            TickReplayPage();
            FollowSetupNavigation();
            if (dirty) { dirty = false; Build(); }
            if (page == Page.ReplayViewer || FindReplayStatus) UpdateReplayLabels();
            if (page == Page.Diagnostics) UpdateDiagnosticsPanel();
            if ((page == Page.MatchRequest || page == Page.RoomVote) && R.MapChangeActive)
                requestTime?.Set(Math.Ceiling(R.MapChangeSeconds) + " s");
            else if (page == Page.MatchRequest) requestTime?.Set(Math.Ceiling(R.MatchRequestSeconds) + " s");
            if (BattlefieldLoading) UpdateBattlefieldLoading();
            else if (battlefieldMusic) battlefieldMusic.Stop();
            if (page == Page.Reconnect) requestTime?.Set(Math.Ceiling(R.ReconnectSeconds).ToString());
            ping?.Set("PING " + R.PingMs.ToString("0") + " MS");
            lobbyConnectionStatus?.Set(R.ConnectionStatus);
            if (planningTime != null)
            {
                var game = ZGame.I;
                double left = R.Planning ? R.Countdown : game ? game.SkirmishPlanningLeft : 0;
                int seconds = R.Planning ? R.View?.PlanningSeconds ?? 0 : game ? game.SkirmishPlanningSeconds : 0;
                planningTime.Set(Math.Max(0, Math.Ceiling(left)) + " s");
                planningProgress.rectTransform.anchorMax = new Vector2(Mathf.Clamp01((float)left / Math.Max(1, seconds)), 1);
            }
            if ((MultiplayerOptionsPage || page == Page.Skirmish || page == Page.Portfolio || page == Page.ReplayLibrary || page == Page.ReplayViewer || FindReplayStatus || page == Page.ReplayLiveNote || page == Page.FindPlayers || page == Page.Lobby) && builtPage == page) FitSkirmishFrame();
            if (botRenamePanel) botRenamePanel.localScale = root.localScale;
            LayoutPvPPanel();
            UpdatePvPStrip();
            if (unitDialog)
            {
                var room = root.rect.size - new Vector2(32, 32);
                var size = unitDialog.sizeDelta;
                unitDialog.localScale = Vector3.one * Mathf.Clamp01(Mathf.Min(room.x / size.x, room.y / size.y));
            }
            UpdateHostSetup();
            if (OnlineRoomPage) TickOnlinePings();
            HandleGhostKeys();
            TickLobbyFlyby();
        }

        void UpdateDebugUploadIndicator(bool editor)
        {
            var progress = editor ? default : Replay.DebugReportDelivery.Progress;
            if (progress.total > 0 && debugUploadIndicator == null)
            {
                debugUploadIndicator = Replay.DebugUploadIndicator.CreateMenuOverlay(transform);
                debugUploadIndicator.Place(new Vector2(0.5f, 1f), new Vector2(0f, -22f));
            }
            debugUploadIndicator?.Show(progress);
        }
        void Build()
        {
            builtPage = page;
            replayPvPAnchor = null;
            if (findPanelLayer)
            {
                findPanelLayer.gameObject.SetActive(false);
                Destroy(findPanelLayer.gameObject);
                findPanelLayer = null;
            }
            if (page != Page.PvP) RestorePvPViewport();
            if (skirmishGalleryOpen && (page != Page.Skirmish || roomTab != 0))
            {
                skirmishGalleryOpen = false;
            }
            if (mapCards.Count != 0 && !skirmishGalleryOpen &&
                !(page == Page.Lobby && onlinePopup == OnlinePopup.Maps) &&
                !(page == Page.Portfolio && portfolioReferenceGallery) && !choosingRequestMap)
                ClearMapCards();
            if (page != Page.Lobby)
            {
                lobbyDraft = null;
                if (page != Page.Skirmish) pickerGroup = -1;
                lobbyDialog = LobbyDialog.None;
            }
            if (lobbyChatScroll && OnlineRoomPage && roomTab != AllowedUnitsTab)
            {
                onlineChatPosition = lobbyChatScroll.verticalNormalizedPosition;
                if (chatField)
                {
                    retainedLobbyChatInput = chatField;
                    retainedLobbyChatInput.transform.SetParent(canvas.transform, false);
                }
            }
            setupMarker = null;
            setupProfileViewport = setupPresetViewport = null;
            unitDialog = null;
            if (chatNotices && OpenZHud.I) OpenZHud.I.RemoveBlocker(chatNotices);
            chatNotices = null;
            matchChatObstacles.Clear();
            if (page == Page.FindPlayers && findDialog == FindDialog.None && findChatTarget != null &&
                findChatInput && findChatInput.isFocused)
                focusFindChat = true;
            findChatInput = null;
            if (overlayRoot) { overlayRoot.gameObject.SetActive(false); Destroy(overlayRoot.gameObject); }
            if (page != Page.Lobby && page != Page.Skirmish) ReleaseLobbyFlyby();
            lobbyFlybyImage = null;
            ping = lobbyConnectionStatus = planningTime = null; planningProgress = null; chatField = null;
            lobbyChatScroll = null; lobbyChatLog = null;
            if (!canvas)
            {
                var go = new GameObject("DuelCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
                go.layer = 5;
                go.transform.SetParent(transform, false); canvas = go.GetComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 1000;
                var scaler = go.GetComponent<CanvasScaler>(); scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; scaler.referenceResolution = new Vector2(1920, 1080); scaler.matchWidthOrHeight = 1;
            }
            root = Hud.Node("Duel", canvas.transform); root.Fill();
            if (matchChatPanel) matchChatPanel.SetAsLastSibling();
            if (botRenameOverlay)
            {
                if (page == botRenamePage) botRenameOverlay.SetAsLastSibling();
                else CloseBotRename();
            }
            overlayRoot = root;
            bool framedMenu = MultiplayerOptionsPage || page == Page.Skirmish || page == Page.Portfolio || page == Page.ReplayLibrary || page == Page.ReplayViewer || FindReplayStatus || page == Page.ReplayLiveNote || page == Page.FindPlayers || page == Page.Lobby;
            if (framedMenu) root = CreateSkirmishFrame(overlayRoot);
            onlinePingLabels.Clear();
            onlineDetailPingLabels.Clear();
            onlineVariationLabels.Clear();
            if (!EventSystem.current)
            {
                var es = new GameObject("DuelEventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
                es.transform.SetParent(transform, false);
                es.GetComponent<InputSystemUIInputModule>().AssignDefaultActions();
            }
            if (!originalMenu) originalMenu = FindFirstObjectByType<OpenZMainMenu>();
            if (originalMenu) originalMenu.enabled = page == Page.Entry && !Intro.OzIntro.Running;
            findStatusKey = -1;
            if (page == Page.FindPlayers) { BuildFindPlayers(); BuildMultiplayerNotice(); return; }
            if (page == Page.RoomPlayers || R.RoomModerationActive && !R.IsHost && R.Playing)
            {
                BuildInMatchRoomPlayers();
                return;
            }
            if (page == Page.PvP)
            {
                if (FindReplayStatus) BuildReplayViewer();
                BuildPvPStatus();
                return;
            }
            if (page == Page.Entry)
            {
                if (R.MatchPaused && !pauseWasOpen) BuildPausedMatch();
                if (R.Playing && R.MatchGhost) BuildGhostView();
                if (R.Planning || ZGame.I && ZGame.I.SkirmishPlanningSeconds > 0)
                {
                    var banner = Panel("OPENING ORDERS", 24, 922, 600, 74);
                    matchChatObstacles.Add(banner);
                    var countdownBacking = Hud.Img(banner, "Countdown backing", new Color(.1f, .12f, .09f, .92f));
                    countdownBacking.rectTransform.Fill(); countdownBacking.transform.SetAsFirstSibling(); countdownBacking.raycastTarget = false;
                    planningTime = Hud.Label(banner, "Countdown", "", 28, OzUi.Amber).At(576, 14, OzH.R, false, 190);
                    planningTime.graphic.raycastTarget = false;
                    var track = Hud.Img(banner, "Countdown track", OzUi.GM950);
                    track.rectTransform.TL(24, 62, 552, 4); track.raycastTarget = false;
                    planningProgress = Hud.Img(track.transform, "Time remaining", OzUi.Amber);
                    planningProgress.rectTransform.Fill(); planningProgress.raycastTarget = false;
                }
                if (R.Playing && !pauseWasOpen) BuildMatchNotices();
                BuildMultiplayerNotice();
                return;
            }
            if (page == Page.ReplayViewer) { BuildReplayViewer(); return; }
            if (page == Page.ReplayLiveNote) { BuildLiveReplayNotes(); return; }
            if (page == Page.RoomVote) { BuildMapChange(); return; }
            if (page == Page.Diagnostics) { BuildDiagnosticsPanel(); return; }
            if (page == Page.MatchRequest || page == Page.Reconnect) { BuildMatchRequestPage(); return; }
            if (BattlefieldLoading) { BuildBattlefieldLoading(); return; }
            if (page == Page.ReplayLibrary && (openingReplay || analysisLoad != null || overviewWork != null))
            {
                BuildReplayLoading();
                return;
            }
            if (page == Page.ReplayLibrary && analysisTab && matchAnalysis != null && !apiSettings)
            {
                BuildAnalysisPlayer();
                return;
            }
            var background = Hud.Img(overlayRoot, "Background", OzUi.GM950); background.rectTransform.Fill(); background.raycastTarget = true;
            if (framedMenu) background.transform.SetAsFirstSibling();
            var poster = Resources.Load<Texture2D>("OpenZ/Menu/" + (R.View?.Map ?? "L02") + "_poster");
            if (poster)
            {
                var art = Hud.Node("MissionBackground", overlayRoot).gameObject.AddComponent<RawImage>();
                art.texture = poster;
                art.color = new Color(.25f, .25f, .25f, 1);
                art.rectTransform.Fill();
                art.raycastTarget = false;
                if (framedMenu) art.transform.SetSiblingIndex(1);
            }
            var wordmark = Hud.Kit(root, "ForkWordmark", "Wordmarks/wm_openz_vk_menu", new OzRect(80, 4, 300, 100), null, Image.Type.Simple);
            wordmark.preserveAspect = true; wordmark.enabled = wordmark.sprite != null;
            if (!wordmark.sprite) Label(root, "OpenZ-VK", 80, 40, 370, 57, OzForkOptions.Brand);
            bool roomLobby = page == Page.Skirmish || page == Page.Lobby && R.SkirmishRoom;
            bool inlineHeading = roomLobby || page == Page.Portfolio || page == Page.ReplayLibrary;
            if (!MultiplayerOptionsPage)
            {
                Label(root, page == Page.ReplayLibrary ? "Replay Games" : page == Page.Portfolio ? (retouch == null ? "Map Generator & Editor" : "Maps Portfolio") : page == Page.Skirmish ? "Skirmish" : roomLobby ? "Multiplayer lobby" : "Multiplayer",
                    inlineHeading ? 395 : 80, inlineHeading ? 43 : 108, 800, inlineHeading ? 29 : 22, OzUi.Ink);
                if (page == Page.Lobby && !OnlineRoomPage) ping = Label(root, "PING", 1570, 90, 250, 18, OzUi.Go);
            }
            if (page == Page.Connect) BuildConnect();
            else if (page == Page.Skirmish) BuildSkirmish();
            else if (page == Page.Portfolio) BuildPortfolio();
            else if (page == Page.ReplayLibrary) BuildReplayLibrary();
            else if (page == Page.Lobby) { if (R.SkirmishRoom) BuildOnlineRoom(); else BuildLobby(); }
            else if (page == Page.End)
            {
                bool won = R.Game.World.IsWinningSeat(R.LocalTeam);
                Label(root, won ? "VICTORY" : "DEFEAT", 180, 300, 1400, 56, won ? OzUi.Go : OzUi.AlertText);
                Label(root, "THE DUEL HAS ENDED", 180, 390, 1400, 24, OzUi.Ink);
                Button(root, "BACK TO MENU", 180, 500, 600, Leave, true);
            }
            if (page == Page.Lobby && R.IsHost && !R.SkirmishRoom && !R.Connected && !R.Connecting)
                Button(root, "RETRY CONNECTION", 760, 998, 400, RetryHostConnection, true, height: 40);
            BuildMultiplayerNotice();
        }


        void BuildPausedMatch()
        {
            var panel = Hud.Img(root, "Paused match", OzUi.GM950);
            panel.rectTransform.TL(710, 457, 500, 166);
            matchChatObstacles.Add(panel.rectTransform);
            Label(panel.transform, "MATCH PAUSED", 24, 16, 452, 28, OzUi.Ink);
            Label(panel.transform, R.OwnsMatchPause ? $"Hold Esc for {OpenZPauseMenu.DuelEscapeHoldSeconds} seconds to resume." : R.MatchPausePlayer + " paused the match.",
                24, 60, 452, 18, OzUi.Muted).Body(24, 60, 452);
            Button(panel.transform, "MATCH MENU", 24, 104, 145, ShowInGameMenu);
            Button(panel.transform, "CHAT", 179, 104, 102, OpenChat);
            if (R.OwnsMatchPause) Button(panel.transform, "RESUME MATCH", 291, 104, 185, R.ResumePausedMatch, true);
        }
        void BuildConnect()
        {
            if (!advanced)
            {
                BuildMultiplayerOptions();
                return;
            }
            BuildTcpMenu();
        }
        void BuildMultiplayerOptions()
        {
            var options = Panel("Multiplayer Options", 80, 200, 1750, 675);
            Button(options, "Online Games", 48, 109, 520, EnableFindPlayers, primary: true, height: 90, centered: true);
            Label(options, "Find players or host a private game and share an invitation link.",
                625, 140, 1070, 24, OzUi.Ink);
            Button(options, "Skirmish", 48, 293, 520, ShowSkirmish,
                enabled: HasSkirmishScene(OzAiMapCatalog.ThreePlayerSkirmish), height: 90, centered: true);
            Label(options, "Play against bots in teams or free-for-all.", 625, 324, 1070, 24, OzUi.Ink);
            Button(options, "TCP/IP", 48, 477, 520, () => { OpenTcpMenu(); }, height: 90, centered: true);
            Label(options, "Host or join a direct connection over LAN or the internet.", 625, 508, 1070, 24, OzUi.Ink);
            Button(root, "BACK", 80, 950, 300, CloseOverlay);
        }
        const string LocalSkirmishHost = "local";
        MultiplayerRoom localSkirmish;
        internal MultiplayerRoom LocalSkirmishMatch(string map) =>
            localSkirmish?.Launched == true && localSkirmish.Map == map ? localSkirmish : null;
        internal void ClearLocalSkirmishMatch()
        {
            if (localSkirmish?.Launched == true) localSkirmish.ReturnToLobby(LocalSkirmishHost);
        }

        int roomTab, roomSelectedSeat;
        enum CommonSection { Radar, UnitBehavior, FortDefense }
        CommonSection commonSection;
        const int AllowedUnitsTab = 5;
        static readonly string[] RoomTabs = { "MAP", "STARTING UNITS", "PRODUCTION RULES", OzBattleOptions.PlayerBalancingLabel, "COMMON RULES", "ALLOWED UNITS" };
        static readonly string[] CommonTabs = { "RADAR", "UNIT BEHAVIOR", "FORT DEFENSE" };
        string roomModeration;
        string roomNameDraft;

        const string PlayerBalancingUnavailable = "Individual adjustments are unavailable on original OpenZ maps.";

        void BuildRoomRules(bool editable, SkirmishRules rules, Action<SkirmishRules> save, bool officialMap = false)
        {
            string title = roomTab == 1 ? "STARTING UNITS" : roomTab == 3 ? OzBattleOptions.PlayerBalancingLabel : "COMMON RULES";
            if (roomTab == 2) { DrawRoomBalance(rules, editable, save); return; }
            var panel = page == Page.Skirmish ? Panel(title, 60, 185, 1116, 780) : Panel(title, 60, 185, 1092, 568);
            if (roomTab == 4)
            {
                BuildCommonRules(panel, rules, editable, save);
                return;
            }
            if (roomTab == 1)
            {
                BuildSharedRoomArmy(panel, rules, editable, save);
                return;
            }
            if (roomTab == SkirmishBalancingTab) BuildSkirmishBalancing(panel, rules, editable, save, officialMap);
        }

        void BuildSkirmishBalancing(RectTransform panel, SkirmishRules rules, bool editable, Action<SkirmishRules> save, bool officialMap)
        {
            if (officialMap)
                Label(panel, PlayerBalancingUnavailable, 24, 72, 1040, 18, OzUi.Muted);

            else
            {
                var content = Hud.Node("Player adjustments", panel);
                content.TL(0, 62, 1092, 705);
                BuildSkirmishIndividualBalancing(content, rules, editable, save);
            }
        }

        internal static string IdleTip(int seconds) => seconds == 0
            ? "Idle units wait for your orders."
            : $"The AI can order units after {seconds} seconds of inactivity. You get a warning 5 seconds beforehand.";

        internal static string CaptureTip(int choice) => choice switch
        {
            1 => "Before capture, the AI replaces a weak build with its preferred unit and clears the queue.",
            2 => "Before capture, the AI stops production and clears the queue. This overrides replacement.",
            _ => "The AI leaves current production and queued units unchanged when a factory is about to fall."
        };

        static OzText AiTipLine(RectTransform panel, int y) =>
            Hud.Label(panel, "AI help tooltip", "", 17, OzUi.Ink).Body(24, y, 980);

        void BuildSkirmishIndividualBalancing(RectTransform panel, SkirmishRules rules, bool editable, Action<SkirmishRules> save)
        {
            var roster = SkirmishRoster(localSkirmish.Bots).OrderBy(member => member.Seat).ToArray();
            if (!roster.Any(member => member.Seat == roomSelectedSeat)) roomSelectedSeat = localSkirmish.HostPosition;
            int seat = roomSelectedSeat;
            DrawPlayerBalancingCards(panel, roster.Select(member => (member.Seat, member.Label, member.Level.HasValue)).ToArray(),
                rules, seat, selected => { roomSelectedSeat = selected; dirty = true; }, 0);

            var speed = Hud.Img(panel, "Construction time", OzUi.GM950).rectTransform;
            speed.TL(24, 148, 1044, 136);
            Label(speed, "CONSTRUCTION TIME", 16, 16, 500, 20, OzUi.Amber);
            DrawConstructionTimeSlider(speed, 17, 48, 1000, 925, rules.BuildPercent[seat], editable,
                duration => { rules.BuildPercent[seat] = duration; save(rules); });
            Label(panel, "ADDITIONAL UNITS NEAR THE FORT", 30, 298, 800, 18, OzUi.Amber);
            BuildRoomArmyCards(panel, rules, rules.Extras, 2, seat * 4, 30, 327, 1040, editable, rules.UseHeavy1996);
            Label(panel, "STARTING ARMY · MAP UNITS AND ADDITIONS BEFORE MAP BALANCING", 30, 444, 1030, 16, OzUi.Amber);
            Hud.Label(panel, "Starting army", StartingArmySummary(seat, rules), 17, OzUi.Ink).Body(30, 470, 1030);
            if (roster.Any(member => member.Seat == seat && member.Level.HasValue)) return;
            Label(panel, "AI HELP FOR IDLE UNITS", 30, 540, 460, 16, OzUi.Amber);
            Label(panel, "AI HELP BEFORE LOSING A FACTORY", 30, 583, 460, 16, OzUi.Amber);
            var tip = AiTipLine(panel, 628);
            string[] captureLabels = { "OFF", "REPLACE WEAK BUILD", "CANCEL PRODUCTION" };
            for (int i = 0; i < captureLabels.Length; i++)
            {
                int choice = i, idle = i * 15;
                var idleButton = Button(panel, idle == 0 ? "OFF" : $"AFTER {idle} s", 490 + i * 192, 530, 184,
                    () => { rules.AiIdleSeconds[seat] = idle; save(rules); },
                    rules.AiIdleSeconds[seat] == idle, editable, height: 34, showSelection: true);
                var captureButton = Button(panel, captureLabels[i], 490 + i * 192, 573, 184,
                    () => { rules.AiFactoryCapture[seat] = choice; save(rules); },
                    rules.AiFactoryCapture[seat] == choice, editable, height: 34, showSelection: true);
                AddLobbyTip(idleButton, tip, IdleTip(idle));
                AddLobbyTip(captureButton, tip, CaptureTip(choice));
            }
        }

        string StartingArmySummary(int seat, SkirmishRules rules)
        {
            if (roomGrid?.objects == null) return "Map units unavailable";
            var team = (Team)(seat + 1);
            var units = roomGrid.objects.Where(obj => ZMapData.ParseOwner(obj.owner) == team &&
                (obj.Category == "robot" || obj.Category == "vehicle")).Select(obj => obj.Type);
            var slots = OzPortfolioLibrary.Find(roomTechMap)?.startingVehicleSlots;
            if (OzPortfolioMap.HasArmySlots(slots) && (seat < 2 || slots.Length == 4))
                units = units.Concat(OzPortfolioMap.TeamSlots(slots, team == Team.Blue)
                    .Where(type => !string.IsNullOrEmpty(type) && rules.Allows(type)));
            units = units.Concat(rules.Common).Concat(rules.Extras.Skip(seat * 4).Take(4))
                .Select(type => DuelRules.StartingAtFort(type, rules.NoFortMissiles, rules.Allows))
                .Where(type => !string.IsNullOrEmpty(type));
            return string.Join(", ", units.GroupBy(type => HeavyDisplay(type, rules.UseHeavy1996))
                .Select(group => group.Count() + " × " + UnitName(group.Key)).DefaultIfEmpty("None"));
        }

        void BuildCommonRules(RectTransform panel, SkirmishRules rules, bool editable, Action<SkirmishRules> save)
        {
            bool solo = page == Page.Skirmish;
            float width = (panel.rect.width - 60 - 10 * (CommonTabs.Length - 1)) / CommonTabs.Length;
            for (int i = 0; i < CommonTabs.Length; i++)
            {
                var section = (CommonSection)i;
                Button(panel, CommonTabs[i], 30 + i * (width + 10), 62, width, () =>
                {
                    commonSection = section;
                    combatDropdown = false;
                    dirty = true;
                }, commonSection == section, height: 42);
            }

            switch (commonSection)
            {
                case CommonSection.Radar:
                    BuildRadarCards(panel, rules, editable, save);
                    break;
                case CommonSection.UnitBehavior:
                    string tanks = rules.ClassicDynamics ? "zod-classic" : ZWorld.DuelProfile(rules.TankDynamics, ZBehaviorFamily.Tanks).id;
                    string robots = rules.ClassicDynamics ? "zod-classic" : ZWorld.DuelProfile(rules.RobotDynamics, ZBehaviorFamily.Robots).id;
                    var profiles = BuildCombatProfileChoices(panel, 30, 148, (int)panel.rect.width - 60, tanks, robots, editable, (profile, kind) =>
                    {
                        if (!TryEncodeCombatProfile(profile, kind, out string tankData, out string robotData)) return;
                        rules.ClassicDynamics = kind == 1;
                        rules.TankDynamics = tankData;
                        rules.RobotDynamics = robotData;
                        save(rules);
                    });
                    if (profiles != null) return;
                    BuildMoveSpeed1996(panel, 30, solo ? 325 : 272, 851, !rules.DisableMoveSpeed1996, editable,
                        enabled => { rules.DisableMoveSpeed1996 = !enabled; save(rules); });
                    BuildHowitzerUnprecision(panel, 30, solo ? 423 : 344, 628, rules.HowitzerUnprecision, editable,
                        value => { rules.HowitzerUnprecision = value; save(rules); });
                    if (!rules.FreeForAll)
                        BuildBattleSwitch(panel, "FRIENDLY FIRE", "Explosions can damage allied units.",
                            30, solo ? 516 : 416, 851, rules.FriendlyFire, editable,
                            value => { rules.FriendlyFire = value; save(rules); });
                    BuildBattleSwitch(panel, DuelRules.SniperGhillieLabel, OzForkOptions.GhillieSummary,
                        30, solo ? 609 : 488, 851, rules.SniperGhillie, editable,
                        value => { rules.SniperGhillie = value; save(rules); });
                    break;
                case CommonSection.FortDefense:
                    BuildFortDefense(panel, 30, solo ? 195 : 158, 851, rules.OpenZFortDefense, editable,
                        openZ => { rules.OpenZFortDefense = openZ; save(rules); });
                    BuildBattleSwitch(panel, OzBattleOptions.ReplaceFortTurretsLabel, OzBattleOptions.ReplaceFortTurretsHelp,
                        30, solo ? 385 : 293, 851, rules.ReplaceFortTurrets, editable,
                        enabled => { rules.ReplaceFortTurrets = enabled; save(rules); });
                    BuildBattleSwitch(panel, OzBattleOptions.NoFortMissilesLabel, OzBattleOptions.NoFortMissilesHelp,
                        30, solo ? 575 : 428, 851, rules.NoFortMissiles, editable,
                        enabled => { rules.NoFortMissiles = enabled; save(rules); });
                    BuildBattleSwitch(panel, OzBattleOptions.FortMissileNerf1996Label, OzBattleOptions.FortMissileNerf1996Help,
                        30, solo ? 680 : 510, 851, rules.FortMissileNerf1996, editable,
                        enabled => { rules.FortMissileNerf1996 = enabled; save(rules); });
                    break;
            }
        }

        void BuildRadarCards(RectTransform panel, SkirmishRules rules, bool editable, Action<SkirmishRules> save)
        {
            Label(panel, "WHEN YOUR RADAR IS DOWN", 30, 116, 640, 16, OzUi.Muted);
            float width = (panel.rect.width - 76) / 2, height = (panel.rect.height - 194) / 2;
            for (int i = 0; i < 4; i++)
            {
                var rule = (RadarLossRule)i;
                bool selected = rules.RadarLoss == rule;
                var card = Button(panel, "", 30 + i % 2 * (width + 16), 146 + i / 2 * (height + 16), width,
                    () => { rules.RadarLoss = rule; save(rules); }, selected, editable, height, showSelection:true);
                DrawRadarExample(card, rule, width, height, selected ? OzUi.Amber : OzUi.Ink);
            }
        }

        internal static void DrawRadarExample(RectTransform card, RadarLossRule rule, float width, float height,
            Color title, bool compact = false)
        {
            card.name = OzBattleOptions.RadarName(rule);
            bool fog = rule is RadarLossRule.Fog or RadarLossRule.FogAndZoom;
            bool locked = rule is RadarLossRule.Zoom or RadarLossRule.FogAndZoom;
            Hud.Img(card, "Inset", OzUi.GM950).rectTransform.TL(4, 4, width-8, height-8);
            float scale = Mathf.Min(compact ? .59f : 1.55f, (height - (compact ? 12 : 24)) / 120f);
            float y = (height - 120 * scale) / 2;
            var field = Hud.Img(card, "Visibility", fog ? new Color32(18,32,44,255) : new Color32(38,74,76,255))
                .rectTransform.TL(compact ? 12 : 20, y, 168, 120);
            field.localScale = Vector3.one * scale;
            Color grid = new Color(1,1,1,.1f);
            for (int x = 24; x < 168; x += 24) Hud.Img(field,"Grid",grid).rectTransform.TL(x,0,1,120);
            for (int row = 24; row < 120; row += 24) Hud.Img(field,"Grid",grid).rectTransform.TL(0,row,168,1);
            if (fog) FindIndicator(field,36,12,96,new Color(.3f,.7f,.9f,.28f),false);
            FindIndicator(field,78,54,12,new Color32(91,199,255,255),false);
            Color enemy = new Color32(255,111,86,255);
            FindIndicator(field,103,41,10,enemy,false);
            if (!fog)
            {
                FindIndicator(field,20,28,10,enemy,false);
                FindIndicator(field,135,80,10,enemy,false);
            }
            for (int corner = 0; corner < 4; corner++)
            {
                bool right = corner % 2 != 0, bottom = corner >= 2;
                float x = 84 + (right ? 1 : -1) * (locked ? 44 : 74);
                float v = 60 + (bottom ? 1 : -1) * (locked ? 32 : 50);
                Hud.Img(field,"Frame",OzUi.Ink).rectTransform.TL(x-(right ? 10 : 0),v,12,2);
                Hud.Img(field,"Frame",OzUi.Ink).rectTransform.TL(x,v-(bottom ? 10 : 0),2,12);
            }
            float left = (compact ? 24 : 40) + 168 * scale;
            float textWidth = width - left - 18;
            Label(card, card.name, left, y + (compact ? 0 : 6), textWidth, compact ? 16 : 19, title);
            Hud.Label(card, "Description", OzBattleOptions.RadarTip(rule), compact ? 14 : 16, OzUi.Ink)
                .Body(left, y + (compact ? 19 : 43), textWidth);
        }



        void SelectRoomModeration(string id) { roomModeration = id; dirty = true; }

        bool combatDropdown;
        bool roomPresets;


        void BuildSharedRoomArmy(RectTransform panel, SkirmishRules rules, bool editable, Action<SkirmishRules> save)
        {
            var turrets = Hud.Img(panel, "Fort turrets", OzUi.GM950).rectTransform;
            turrets.TL(24, 80, 1044, 288);
            Label(turrets, "FORT TURRETS", 18, 17, 580, 20, OzUi.Amber);
            Label(turrets, FortTurretSummary(rules), 18, 50, 650, 17, OzUi.Muted);
            Button(turrets, "USE MAP TURRETS", 744, 12, 281, () =>
            {
                rules.OverrideFortTurrets = false;
                Array.Clear(rules.FortTurrets, 0, rules.FortTurrets.Length);
                save(rules);
            }, enabled: editable && rules.OverrideFortTurrets, height: 40);
            BuildRoomArmyCards(turrets, rules, DisplayedFortTurrets(rules), 0, 0, 18, 119, 1008, editable);

            var units = Hud.Img(panel, "Additional units", OzUi.GM950).rectTransform;
            units.TL(24, 400, 1044, 332);
            Label(units, "ADDITIONAL UNITS NEAR THE FORT", 18, 17, 650, 20, OzUi.Amber);
            Label(units, "Each participant receives these units beside their starting fort.", 18, 50, 690, 17, OzUi.Muted);
            Button(units, "LOAD / SAVE UNIT PRESET", 712, 12, 313, () => { roomPresets = true; presetStatus = presetName = ""; dirty = true; },
                enabled: editable, height: 40);
            BuildRoomArmyCards(units, rules, rules.Common, 1, 0, 18, 116, 1008, editable, rules.UseHeavy1996);
            Label(units, "One robot slot adds one squad.", 18, 262, 850, 16, OzUi.Muted);
        }

        void BuildRoomArmyCards(RectTransform parent, SkirmishRules rules, string[] slots, int group, int offset, float x, float y, float width, bool editable, bool heavy1996 = false)
        {
            float step = (width + 8) / 4;
            for (int i = 0; i < 4; i++)
            {
                int slot = offset + i;
                string unit = HeavyDisplay(DuelRules.StartingAtFort(slots[slot] ?? "", rules.NoFortMissiles, rules.Allows), heavy1996);
                var card = Button(parent, UnitName(unit), x + i * step, y, step - 8,
                    () => OpenArmyPicker(group, slot), enabled: editable, height: 102);
                if (unit != "") Portrait(card, unit, (step - 8 - 58) / 2, 8, 58);
            }
        }

        void BuildRoomArmyPresets(SkirmishRules rules, Action<SkirmishRules> save, bool editable = true)
        {
            var starting = new DuelRules { NoFortMissiles = rules.NoFortMissiles, AllowedUnits = DuelUnitRoster.All.Where(rules.Allows).ToList() };
            starting.Common.StartingUnits.AddRange(rules.Common);
            BuildArmyPresets(starting, editable, next =>
            {
                rules.Common = next.Common.StartingUnits.Select(unit => rules.Allows(unit) ? unit : "").ToArray();
                save(rules);
            }, () => { roomPresets = false; dirty = true; });
        }

        static void RemoveDisallowedExtras(SkirmishRules rules)
        {
            foreach (var units in new[] { rules.Common, rules.Extras, rules.FortTurrets })
                for (int i = 0; i < units.Length; i++)
                    if (!string.IsNullOrEmpty(units[i]) && !rules.Allows(units[i])) units[i] = "";
        }

        void BuildRoomUnitRoster(RectTransform panel, SkirmishRules rules, Action<SkirmishRules> save, bool editable)
        {
            var roster = new DuelRules();
            roster.SetUnitPreset(rules.CustomRoster ? DuelUnitPreset.Custom : rules.ClassicUnits ? DuelUnitPreset.Z1996 : DuelUnitPreset.OpenZ);
            roster.SwapPresetMissileLauncher = rules.SwapPresetMissileLauncher;
            roster.UseHeavy1996 = rules.UseHeavy1996;
            if (rules.CustomRoster)
            {
                roster.AllowedUnits = rules.CustomUnits.ToList();
                roster.CustomClassicMissileLauncher = rules.CustomClassicMissileLauncher;
                roster.ExcludeMammoth = rules.ExcludeMammoth;
                roster.ExcludeBizon = rules.ExcludeBizon;
            }
            OzAllowedUnitsPanel.Build(panel, roster, editable, () =>
            {
                rules.CustomRoster = roster.UnitPreset == DuelUnitPreset.Custom;
                rules.ClassicUnits = roster.UnitPreset == DuelUnitPreset.Z1996;
                rules.CustomUnits = roster.AllowedUnits.ToArray();
                rules.CustomClassicMissileLauncher = roster.CustomClassicMissileLauncher;
                rules.SwapPresetMissileLauncher = roster.SwapPresetMissileLauncher;
                rules.UseHeavy1996 = roster.UseHeavy1996;
                rules.ExcludeMammoth = roster.ExcludeMammoth;
                rules.ExcludeBizon = roster.ExcludeBizon;
                RemoveDisallowedExtras(rules);
                save(rules);
            }, false, OnlineRoomPage ? R.LobbyCompatibility?.RemovedUnits : null);
        }

        void BuildRoomModeration(int x, int y, int width)
        {
            var member = R.HostedRoom.Members.FirstOrDefault(player => player.Id == roomModeration);
            var panel = Panel("MANAGE PLAYER", x, y, width, 324);
            Button(panel, "CLOSE", width - 146, 11, 125, () => { roomModeration = null; dirty = true; }, height: 36);
            if (member.Id == null) return;
            Label(panel, member.Name, 30, 55, width - 60, 24, OzUi.Ink);
            Button(panel, "KICK PLAYER", 30, 103, (width - 75) / 2, () => Confirm(false));
            Button(panel, "KICK AND BAN", (width - 75) / 2 + 45, 103, (width - 75) / 2, () => Confirm(true));
            Label(panel, "A ban blocks the player from rejoining this lobby. A kick lets them rejoin.", 30, 179, width - 60, 16, OzUi.Muted);
            if (OnlineRoomPage && member.Seat.Role == MatchSeatRole.Human)
                Button(panel, "MOVE TO GHOSTS", 30, 227, width - 60, () =>
                {
                    R.SetRoomObserver(member.Id);
                    roomModeration = null;
                    dirty = true;
                }, enabled: OnlineEditing);
            void Confirm(bool ban) => OzConfirm.Ask(ban ? "KICK AND BAN THIS PLAYER?" : "KICK THIS PLAYER?",
                member.Name + (ban ? " will be removed and blocked from rejoining this lobby." : " will be removed from this lobby."),
                () => { R.ModerateRoomPlayer(member.Id, ban, ""); roomModeration = null; dirty = true; },
                null, canvas.sortingOrder + 10);
        }

        void DimMultiplayerBackground()
        {
            var shade = Hud.Img(root, "Multiplayer popup backdrop", new Color(0, 0, 0, .66f));
            shade.rectTransform.Fill();
            shade.raycastTarget = true;
            EventSystem.current?.SetSelectedGameObject(null);
        }

        void BuildInMatchRoomPlayers()
        {
            if (!R.RoomModerationActive) { CloseOverlay(); return; }
            DimMultiplayerBackground();
            if (!R.IsHost || R.RoomModerationPending)
            {
                var waiting = Panel("MATCH PAUSED", 610, 460, 700, 160);
                Label(waiting, "The host is managing players. The match will resume when they finish.",
                    30, 65, 640, 22, OzUi.Ink).Body(30, 65, 640);
                return;
            }
            if (roomModeration != null && R.CanModerateRoomPlayer(roomModeration))
            {
                BuildRoomModeration(535, 343, 850);
                return;
            }
            var panel = Panel("MANAGE MATCH PLAYERS", 540, 243, 840, 594);
            Label(panel, "The match is paused. Select a player to kick or ban.", 30, 55, 780, 21, OzUi.Ink);
            int y = 101;
            foreach (var player in R.HostedRoom.Members.Where(member => R.CanModerateRoomPlayer(member.Id)))
            {
                string id = player.Id;
                Button(panel, player.Name, 30, y, 780, () => SelectRoomModeration(id), height: 40);
                y += 52;
            }
            Button(panel, "RESUME MATCH", 260, 518, 320, CloseOverlay, true);
        }

        void DrawAllForOneButton(Transform panel, float x, float y, float height, SkirmishRules rules,
            Action<SkirmishRules> save, bool editable = true)
        {
            var button = Button(panel, rules.AllForOne ? "ALL FOR ONE: ON" : "ALL FOR ONE: OFF", x, y, 180,
                () => { rules.AllForOne = !rules.AllForOne; save(rules); },
                rules.AllForOne, editable, height: height, showSelection: true);

            var popup = Hud.Node("All for one help", panel);
            popup.TL(Mathf.Min(x, ((RectTransform)panel).rect.width - 454), y - 70, 430, 64);
            Hud.Plate(popup, "lg", 0, OzUi.AmberLo).raycastTarget = false;
            var label = Hud.Label(popup, "Help", "", 16, OzUi.Ink).Body(14, 9, 402);
            label.graphic.raycastTarget = false;
            popup.gameObject.SetActive(false);
            AddLobbyTip(button, label, "ON: Lose one fort and the whole team loses.\nOFF: Allies keep playing if your fort falls.", popup.gameObject);
        }

        void SaveLocalRules(SkirmishRules rules)
        {
            var previous = localSkirmish.Rules;
            bool moveRuleChanged = previous.DisableMoveSpeed1996 != rules.DisableMoveSpeed1996;
            bool ghillieChanged = previous.SniperGhillie != rules.SniperGhillie;
            if (ghillieChanged) PlayerPrefs.SetInt("oz_vk_ghillie_skirmish", rules.SniperGhillie ? 1 : 0);
            bool fortDefenseChanged = previous.OpenZFortDefense != rules.OpenZFortDefense;
            bool howitzerChanged = previous.HowitzerUnprecision != rules.HowitzerUnprecision;
            bool missilesChanged = previous.NoFortMissiles != rules.NoFortMissiles;
            bool turretRuleChanged = previous.ReplaceFortTurrets != rules.ReplaceFortTurrets;
            bool planningChanged = previous.PlanningSeconds != rules.PlanningSeconds;
            bool balancingChanged = previous.PlayerBalancingEnabled != rules.PlayerBalancingEnabled;
            localSkirmish.SetRules(LocalSkirmishHost, rules);
            if (moveRuleChanged) PlayerPrefs.SetInt(OzBattleOptions.SkirmishMoveSpeed1996Key, rules.DisableMoveSpeed1996 ? 0 : 1);
            if (fortDefenseChanged) PlayerPrefs.SetInt(OzBattleOptions.SkirmishOpenZFortDefenseKey, rules.OpenZFortDefense ? 1 : 0);
            if (previous.FortMissileNerf1996 != rules.FortMissileNerf1996)
                OzBattleOptions.SaveFortMissileNerf1996(OzBattleOptions.SkirmishFortMissileNerf1996Key, rules.FortMissileNerf1996);
            if (missilesChanged) PlayerPrefs.SetInt(OzBattleOptions.SkirmishNoFortMissilesKey, rules.NoFortMissiles ? 1 : 0);
            if (turretRuleChanged) PlayerPrefs.SetInt(OzBattleOptions.SkirmishReplaceFortTurretsKey, rules.ReplaceFortTurrets ? 1 : 0);
            if (howitzerChanged) OzBattleOptions.SaveHowitzerUnprecision(OzBattleOptions.SkirmishHowitzerKey, rules.HowitzerUnprecision);
            if (balancingChanged) PlayerPrefs.SetInt(OzBattleOptions.SkirmishPlayerBalancingKey, rules.PlayerBalancingEnabled ? 1 : 0);
            if (planningChanged) PlayerPrefs.SetInt(OzBattleOptions.SkirmishOpeningOrdersKey, rules.PlanningSeconds);
            if (ghillieChanged || moveRuleChanged || fortDefenseChanged || missilesChanged || turretRuleChanged || howitzerChanged || balancingChanged || planningChanged) PlayerPrefs.Save();
            dirty = true;
        }

        void LaunchLocalSkirmish()
        {
            var map = OzAiMapCatalog.FindSkirmishMap(localSkirmish.Map);
            localSkirmish.SetReady(LocalSkirmishHost, localSkirmish.Revision, true);
            if (!localSkirmish.CanLaunch) return;
            localSkirmish.Launch(LocalSkirmishHost);
            localSkirmish.MarkLoaded(LocalSkirmishHost, localSkirmish.Revision);
            OzPlayBlue.Disarm("local skirmish");
            int alliance = localSkirmish.Members.Single().Alliance;
            bool zodOpponent = localSkirmish.Bots.Any(bot => bot.Alliance != alliance && bot.Difficulty == ZBotDifficulty.Zod);
            ShowBattlefieldLoading(map.Id, Page.SkirmishLoading, zodOpponent: zodOpponent);
            StartCoroutine(LoadSkirmishMap(map));
        }

        IEnumerator LoadSkirmishMap(OzAiMap map)
        {
            // Let the loading screen render before Unity begins scene I/O.
            yield return null;
            yield return null;
            if (page != Page.SkirmishLoading) yield break;
            try
            {
                if (map.IsPortfolio) Experimental.OzPortfolioKit.Pending = OzPortfolioLibrary.Find(map.Id);
                TrackBattlefieldLoad(map.ScenePath);
            }
            catch (Exception error)
            {
                Experimental.OzPortfolioKit.Pending = null;
                Debug.LogException(error);
                localSkirmish.ReturnToLobby(LocalSkirmishHost);
                page = Page.Skirmish;
                R.ReportError("Unable to load " + map.Name + ".");
            }
            if (page != Page.SkirmishLoading || battlefieldLoad == null) yield break;
            yield return battlefieldLoad;
            Experimental.OzPortfolioKit.Pending = null;
            yield return null;
            if (page == Page.SkirmishLoading) CloseOverlay();
        }

        string roomTechMap;
        (int Vehicles, int Robots, int Fort) roomMapTech;
        ZMapData roomGrid;
        static readonly (int X, int Y)[] MapFortTurretOffsets = { (1, 0), (7, 0), (1, 3), (7, 3) };
        (Team Team, string[] Slots)[] mapFortTurrets = Array.Empty<(Team, string[])>();
        Texture2D roomGeneratedPreview, roomBorders;
        bool roomFullMap;

        void UpdateRoomMapData(string mapId)
        {
            roomGrid = ReadRoomGrid(mapId);
            mapFortTurrets = ReadMapFortTurrets(roomGrid);
            roomMapTech = roomGrid?.FactoryTech() ?? default;
            roomTechMap = mapId;
            if (roomGeneratedPreview) Destroy(roomGeneratedPreview);
            if (roomBorders) Destroy(roomBorders);
            roomGeneratedPreview = null;
        }

        static (Team Team, string[] Slots)[] ReadMapFortTurrets(ZMapData grid)
        {
            if (grid?.objects == null) return Array.Empty<(Team, string[])>();
            var cannons = grid.objects.Where(obj => obj.kind.StartsWith("cannon:", StringComparison.Ordinal))
                .ToLookup(obj => (obj.x, obj.y));
            return grid.objects.Where(obj => obj.kind == "building:fort_front" || obj.kind == "building:fort_back")
                .Select(fort => (Fort: fort, Team: ZMapData.ParseOwner(fort.owner)))
                .Where(entry => entry.Team != Team.Neutral)
                .OrderBy(entry => entry.Team)
                .Select(entry => (entry.Team, Slots: ZWorld.OrderedFortTurrets(MapFortTurretOffsets.Select(offset =>
                    cannons[(entry.Fort.x + offset.X, entry.Fort.y + offset.Y)].FirstOrDefault()?.Type ?? "").ToArray())
                    .Concat(Enumerable.Repeat("", 4)).Take(4).ToArray()))
                .ToArray();
        }

        bool DifferentMapTurrets => mapFortTurrets.Length > 1 &&
            mapFortTurrets.Any(fort => !fort.Slots.SequenceEqual(mapFortTurrets[0].Slots));

        static string MissileSummary(bool howitzers) => howitzers
            ? "Fort rule active. Starting Missile Turrets become Howitzers."
            : "Missile slots stay empty. Howitzers are disabled too.";

        string FortTurretSummary(SkirmishRules rules) => rules.NoFortMissiles ? MissileSummary(rules.Allows("howitzer")) : rules.OverrideFortTurrets
            ? "All players receive the same turrets."
            : DifferentMapTurrets ? "Map defaults vary. Editing sets a new loadout for all players."
            : "Map defaults. Changes apply to all players.";

        string[] DisplayedFortTurrets(SkirmishRules rules) =>
            rules.OverrideFortTurrets || mapFortTurrets.Length == 0 ? rules.FortTurrets :
            DifferentMapTurrets ? new string[4] : mapFortTurrets[0].Slots;

        static bool SetRoomFortTurret(SkirmishRules rules, string[] displayed, int slot, string type)
        {
            if (DuelRules.BlockedAtFort(type, rules.NoFortMissiles) || (displayed[slot] ?? "") == type) return false;
            if (!rules.OverrideFortTurrets)
                rules.FortTurrets = displayed.Select(unit => rules.Allows(unit) ? unit : "").ToArray();
            rules.FortTurrets[slot] = type;
            rules.OverrideFortTurrets = true;
            return true;
        }

        void BuildRoomMapTech(Transform panel, float x, float y, (int Vehicles, int Robots, int Fort) mapTech,
            SkirmishRules rules, bool editable, Action<SkirmishRules> save, bool compact = false, bool proposal = false)
        {
            var tech = Hud.Img(panel, "Maximum factory tech", OzUi.GM950).rectTransform;
            tech.TL(x, y, 431, compact ? 225 : 275);
            Label(tech, "MAXIMUM FACTORY TECH", 16, 16, 399, 20, OzUi.Amber);
            int headings = compact ? 44 : 54;
            Label(tech, "FACTORY", 16, headings, 126, 15, OzUi.Muted);
            Label(tech, "MAP", 163, headings, 80, 15, OzUi.Muted);
            Label(tech, proposal && !editable ? "PROPOSED" : "ACTIVE", 277, headings, 125, 15, OzUi.Muted);
            RoomTechRow(tech, "VEHICLES", compact ? 65 : 83, mapTech.Vehicles, rules.VehicleTech, editable,
                value => { rules.VehicleTech = value; save(rules); }, !proposal || editable);
            RoomTechRow(tech, "ROBOTS", compact ? 105 : 128, mapTech.Robots, rules.RobotTech, editable,
                value => { rules.RobotTech = value; save(rules); }, !proposal || editable);
            int fortTech = rules.VehicleTech > 0 && (!proposal || mapTech.Vehicles > 0) ? rules.VehicleTech : mapTech.Fort;
            int fortY = compact ? 149 : 179;
            if (proposal)
            {
                Label(tech, "FORT", 16, fortY, 140, 17, OzUi.Ink);
                Label(tech, TechLabel(mapTech.Fort), 165, fortY, 62, 17, OzUi.Muted);
                Label(tech, TechLabel(fortTech), 284, fortY, 63, 17, fortTech == mapTech.Fort ? OzUi.Ink : OzUi.Amber);
            }
            else Label(tech, "Fort tech " + TechLabel(fortTech), 16, fortY, 399, 17, OzUi.Ink);
            if (!proposal || editable) Button(tech, "RESET TO MAP DEFAULTS", 16, compact ? 177 : 218, 354, () =>
            {
                rules.VehicleTech = rules.RobotTech = 0;
                save(rules);
            }, enabled: editable && (rules.VehicleTech != 0 || rules.RobotTech != 0), height: 36);
        }

        void BuildRoomOpeningOrders(Transform panel, float x, float y, float width, SkirmishRules rules, bool editable,
            Action<SkirmishRules> save, bool compact = false)
        {
            var opening = Hud.Img(panel, "Opening orders", OzUi.GM950).rectTransform;
            opening.TL(x, y, width, compact ? 156 : 215);
            Label(opening, "OPENING ORDERS", 16, compact ? 12 : 18, width - 125, compact ? 17 : 20, OzUi.Amber);
            Label(opening, "Match start only. Queue orders before units move. 0 s to skip.", 16, compact ? 34 : 49,
                width - 32, compact ? 13 : 15, OzUi.Muted);
            LobbySlider(opening, "Opening orders seconds", 16, compact ? 50 : 75, width - 32, 0, DuelRules.MaxPlanningSeconds,
                rules.PlanningSeconds, "Off · 0 s", "20 s", value => value + " s", width - 104, editable,
                value => { rules.PlanningSeconds = value; save(rules); });

            float top = compact ? 109 : 151;
            float toggleX = width - 148;
            Label(opening, OzBattleOptions.MapBalancingLabel, 16, top, toggleX - 24, compact ? 16 : 18, OzUi.Amber);
            MapBalancingDescription(opening, 16, top + (compact ? 18 : 23), toggleX - 24, compact ? 12 : 15);
            bool balanced = rules.PlayerBalancingEnabled;
            Button(opening, "OFF", toggleX, top, 66, () => SetBalance(false), !balanced, editable, 36, showSelection: true, fontSize: 15);
            Button(opening, "ON", toggleX + 66, top, 66, () => SetBalance(true), balanced, editable, 36, showSelection: true, fontSize: 15);

            void SetBalance(bool enabled)
            {
                if (enabled == balanced) return;
                rules.PlayerBalancingEnabled = enabled;
                save(rules);
            }
        }

        Texture2D RoomTacticalPreview(string id)
        {
            if (!roomGeneratedPreview) roomGeneratedPreview = OzLevelInfo.Load(id,target:1440).Mini;
            return roomGeneratedPreview ? roomGeneratedPreview : Resources.Load<Texture2D>("OpenZ/AiMaps/Previews/" + id);
        }

        void DrawRoomMap(RectTransform panel, Texture2D preview, int x, int y, int width, int height, int[] closedSkirmishSeats = null)
        {
            var image = Hud.Node("Tactical map", panel).gameObject.AddComponent<RawImage>();
            image.texture = preview;
            float scale = Mathf.Min((float)width / preview.width, (float)height / preview.height);
            float mapWidth = preview.width * scale, mapHeight = preview.height * scale;
            float top = closedSkirmishSeats == null ? y : y + (height - mapHeight) / 2;
            image.rectTransform.TL(x + (width - mapWidth) / 2, top, mapWidth, mapHeight);
            image.raycastTarget = false;
            if (roomGrid == null) return;
            if (roomGrid.zones?.Count > 1)
            {
                if (!roomBorders) roomBorders = OzPortfolioMinimap.BorderOverlay(roomGrid);
                DrawTerritoryBorders(image, roomBorders);
            }
            int pinSize = height > 300 ? 27 : 16;
            var forts = roomGrid.objects.Where(obj => obj.kind.StartsWith("building:fort", StringComparison.Ordinal))
                .GroupBy(obj => ZMapData.ParseOwner(obj.owner));
            foreach (var team in forts.Where(team => team.Key != Team.Neutral))
            {
                var fort = team.First();
                int number = (int)team.Key;
                Color pinColor = closedSkirmishSeats == null ? OzUi.TeamText(team.Key) :
                    closedSkirmishSeats.Contains(number - 1) ? OzUi.Muted : OzUi.OriginalTeamText(team.Key);
                var pin = Hud.Img(image.transform, "Fort " + number, pinColor);
                float px = (fort.x + 4f) / roomGrid.width * mapWidth;
                float py = (fort.y + 4f) / roomGrid.height * mapHeight;
                pin.rectTransform.TL(px - pinSize / 2f, py - pinSize / 2f, pinSize, pinSize);
                pin.raycastTarget = false;
                Hud.Label(pin.transform, "Fort number", number.ToString(), pinSize - 4, OzUi.GM950).FillParent(OzH.C);
            }
        }

        void BuildFullRoomMap(OzAiMap map)
        {
            var shade = Hud.Img(root, "Map backdrop", new Color(0, 0, 0, .85f));
            shade.rectTransform.Fill();
            shade.raycastTarget = true;
            var panel = Panel(map.Name, 500, 100, 920, 880);
            var preview = RoomTacticalPreview(map.Id);
            if (preview) DrawRoomMap(panel, preview, 35, 90, 850, 736);
            Button(panel, "CLOSE", 708, 19, 180, () => { roomFullMap = false; dirty = true; });
        }

        internal static (int Vehicles, int Robots, int Fort) ReadMapTech(string mapId) => ReadRoomGrid(mapId)?.FactoryTech() ?? default;

        static ZMapData ReadRoomGrid(string mapId)
        {
            var portfolio = OzPortfolioLibrary.Find(mapId);
            if (portfolio != null) return portfolio.MatchGrid();
            var grid = Resources.Load<TextAsset>("OpenZ/Maps/" + mapId + "_grid");
            return grid ? ZMapData.FromJson(grid.text) : null;
        }

        static bool HasSkirmishScene(OzAiMap map) =>
            map != null && SceneUtility.GetBuildIndexByScenePath(map.ScenePath) >= 0 &&
            (map.IsPortfolio || Resources.Load<TextAsset>("OpenZ/Maps/" + map.Id + "_grid"));

        void RoomTechRow(Transform panel, string label, int y, int original, int level, bool editable, Action<int> save, bool showButtons = true)
        {
            int active = level == 0 ? original : level;
            Label(panel, label, 16, y + 8, 140, 17, OzUi.Ink);
            Label(panel, TechLabel(original), 165, y + 8, 62, 17, OzUi.Muted);
            if (showButtons) Button(panel, "−", 223, y, 43, () => save(active - 1 == original ? 0 : active - 1),
                enabled: editable && active > 1, height: 36);
            Label(panel, TechLabel(active), 284, y + 8, 63, 17, level == 0 ? OzUi.Ink : OzUi.Amber);
            if (showButtons) Button(panel, "+", 359, y, 43, () => save(active + 1 == original ? 0 : active + 1),
                enabled: editable && active > 0 && active < 6, height: 36);
        }

        void SaveName() { PlayerPrefs.SetString("oz_duel_name", name); PlayerPrefs.Save(); }
        enum LobbyTab { Map, StartingArmies, Production, PlayerBalancing, BattleRules }
        LobbyTab lobbyTab;
        int mapVehicleTech, mapRobotTech, mapFortTech;

        void BuildLobby()
        {
            if (R.View == null)
            {
                lobbyConnectionStatus = Label(root, R.ConnectionStatus, 180, 350, 1500, 28, OzUi.Ink);
                Button(root, "CANCEL", 80, 1000, 250, Leave);
                return;
            }
            var official = R.Rules;
            var rules = lobbyDraft ?? official;
            bool inLobby = R.View.Phase == (int)DuelPhase.Lobby;
            bool editable = inLobby && (R.IsHost || lobbyDraft != null && draftRevision == R.View.Revision);
            bool waiting = inLobby && R.IsHost && string.IsNullOrEmpty(R.View.GuestName);
            // Serve both clients from the same host-owned revision, including when a guest is preparing a draft.
            BuildPlayerCards(inLobby);
            BuildProposalBar(official);
            string[] labels = { "MAP", "STARTING UNITS", "PRODUCTION RULES", OzBattleOptions.PlayerBalancingLabel, "COMMON RULES" };
            for (int i = 0; i < labels.Length; i++)
            {
                var next = (LobbyTab)i;
                Button(root, labels[i], 80 + 350 * i, 183, 340, () =>
                {
                    lobbyTab = next; lobbyDialog = LobbyDialog.None; pickerGroup = -1; dirty = true;
                }, next == lobbyTab, !waiting, 52);
            }
            if (lobbyTab != LobbyTab.Map) ReleaseLobbyFlyby();
            switch (lobbyTab)
            {
                case LobbyTab.Map: BuildLobbyMap(rules, editable, inLobby); break;
                case LobbyTab.StartingArmies: BuildArmy(rules, editable); break;
                case LobbyTab.Production: BuildBalancing(rules, editable); break;
                case LobbyTab.PlayerBalancing: BuildDuelPlayerBalancing(rules, editable); break;
                case LobbyTab.BattleRules: BuildLobbyBattleRules(rules, editable); break;
            }
            BuildLobbyChat();
            Button(root, "LEAVE", 80, 1008, 200, LeaveLobby);
            Label(root, R.ReleaseWarning.Length > 0 ? R.ReleaseWarning : rules.HasStartingArmies ? R.Status :
                "Each team needs a starting squad, vehicle or turret before READY.", 310, 1020, 1000, 16, OzUi.AlertText);
            Button(root, (R.IsHost ? R.View.HostReady : R.View.GuestReady) ? "NOT READY" : "READY",
                1440, 1000, 380, R.Ready, true, R.Connected && inLobby && official.HasStartingArmies && lobbyDraft == null, 56);
            if (waiting) { BuildInvitation(); return; }
            if (pickerGroup >= 0) BuildUnitPicker(rules, editable);
            if (lobbyDialog == LobbyDialog.OpenZMaps)
                BuildOpenZMapPicker(rules, inLobby && (R.IsHost || lobbyDraft == null || editable), R.View.Revision);
            else if (lobbyDialog != LobbyDialog.None) BuildLobbyRules(rules, editable);
        }

        void BuildPlayerCards(bool inLobby)
        {
            for (int team = 0; team < 2; team++)
            {
                bool hostTeam = R.View.TeamSlot(0) == team;
                string player = R.View.NameForTeam(team);
                var teamColor = team == 0 ? new Color(1f, .59f, .47f) : new Color(.59f, .77f, 1f);
                var card = Panel((team == 0 ? "RED" : "BLUE") + " TEAM · " + (hostTeam ? "HOST" : "GUEST"), 680 + team * 580, 12, 560, 112);
                var accent = Hud.Img(card, "Team accent", teamColor);
                accent.rectTransform.TL(0, 0, 5, 112); accent.raycastTarget = false;
                Label(card, player ?? "Waiting for player", 24, 58, 325, 26, OzUi.Ink);
                bool waitingForResults = R.WaitingForEndLobby(hostTeam == R.IsHost, team);
                bool ready = !R.EndLobbyOpen && R.View.ReadyForTeam(team);
                var status = Hud.Img(card, "Ready background", ready ? new Color(.13f, .26f, .18f) : OzUi.GM950);
                status.rectTransform.TL(355, 15, 181, 46); status.raycastTarget = false;
                var label = Hud.Label(status.transform, "Ready status", player == null || waitingForResults ? "WAITING" : ready ? "READY" : "NOT READY",
                    23, waitingForResults ? (Color)OzUi.Amber : ready ? (Color)OzUi.Go : OzUi.Ink).FillParent(OzH.C);
                label.graphic.raycastTarget = false;
                if (hostTeam == R.IsHost && player != null)
                    Button(card, "CHANGE NAME", 355, 67, 181, () =>
                    {
                        nameDraft = R.LocalLobbyName; renameStatus = "";
                        pickerGroup = -1; lobbyDialog = LobbyDialog.Rename; dirty = true;
                    }, false, inLobby && (R.IsHost || R.Connected), 32);
            }
        }

        void BuildInvitation()
        {
            foreach (Transform child in root)
            {
                var group = child.gameObject.AddComponent<CanvasGroup>();
                group.interactable = false;
            }
            var shade = Hud.Img(root, "Invitation shade",  new Color(0, 0, 0, .78f));
            shade.rectTransform.Fill(); shade.raycastTarget = true;
            var panel = Panel("Invitation Link", 510, 278, 900, 484);
            var backing = Hud.Img(panel, "Invitation background", OzUi.GM950);
            backing.rectTransform.Fill(); backing.transform.SetAsFirstSibling(); backing.raycastTarget = true;
            Label(panel, "WAITING FOR YOUR OPPONENT", 38, 78, 820, 24, OzUi.Amber);
            Label(panel, "Copy your invitation link and send it to your opponent.", 38, 135, 824, 23, OzUi.Ink);
            Label(panel, R.OnlineMode ? "They open the link and choose Join in OpenZ." : "They open the invitation in OpenZ-VK to join.",
                38, 178, 824, 22, OzUi.Ink);
            Label(panel, "Both players must join and be ready before the match can start.", 38, 240, 824, 19, OzUi.Muted);
            var copied = Label(panel, invitationNotice ?? "", 38, 282, 824, 18, OzUi.Go);
            bool canCopy = !R.OnlineMode || !string.IsNullOrEmpty(R.OnlineRoom);
            Button(panel, canCopy ? "COPY INVITATION LINK" : "CREATING INVITATION…", 38, 320, 824, () =>
            {
                GUIUtility.systemCopyBuffer = R.Invitation(address, R.OnlineMode ? 0 : int.Parse(port));
                invitationNotice = "Link copied. Send it to your opponent.";
                copied.Set(invitationNotice);
            }, true, canCopy, 61);
            Button(panel, "LEAVE LOBBY", 38, 412, 200, LeaveLobby);
        }

        void BuildLobbyMap(DuelRules rules, bool editable, bool inLobby)
        {
            var left = Panel("MAP", 80, 250, 1040, 515);
            int revision = R.View.Revision;
            bool mapEditable = inLobby && (R.IsHost || lobbyDraft == null || editable);
            Label(left, OzAiMapCatalog.FindOfficialMap(rules.Map)?.Title ?? OzAiMapGallery.Definition(rules.Map)?.Name ?? rules.Map, 24, 62, 580, 27, OzUi.Ink);
            Button(left, "OPENZ MAPS", 640, 37, 176, () =>
            {
                openZMapId = OzLevelDef.All.FirstOrDefault(d => d.Id == rules.Map)?.Id ?? OzLevelDef.All[0].Id;
                lobbyDialog = LobbyDialog.OpenZMaps; dirty = true;
            });
            Button(left, "AI MAPS", 829, 37, 186, () =>
                OzAiMapGallery.Open(false, mapEditable, rules.Map, definition => ApplyLobbyMap(rules, revision, definition.Id)));
            if (lobbyDialog != LobbyDialog.OpenZMaps)
                BuildLobbyFlyby(left, rules.Map, new OzRect(24, 112, 992, 378), mute: true);
            BuildMapPreview(left, rules);

            var tech = Panel("MAXIMUM FACTORY TECH", 1140, 250, 680, 310);
            Button(tech, "RESET TO MAP DEFAULTS", 415, 12, 240, () =>
            {
                rules.VehicleTech = rules.RobotTech = 0; EditLobbyRules(rules);
            }, false, editable && (rules.VehicleTech != 0 || rules.RobotTech != 0), 40);
            Label(tech, "FACTORY TYPE", 24, 68, 220, 14, OzUi.Muted);
            Label(tech, "MAP DEFAULT", 265, 68, 155, 14, OzUi.Muted);
            Label(tech, "ACTIVE", 492, 68, 110, 14, OzUi.Muted);
            FactoryTechRow(tech, "VEHICLES", 95, mapVehicleTech, rules.VehicleTech, editable,
                value => { rules.VehicleTech = value; EditLobbyRules(rules); });
            FactoryTechRow(tech, "ROBOTS", 151, mapRobotTech, rules.RobotTech, editable,
                value => { rules.RobotTech = value; EditLobbyRules(rules); });
            Label(tech, "FORT TECH  " + TechLabel(rules.VehicleTech > 0 && mapVehicleTech > 0 ? rules.VehicleTech : mapFortTech),
                24, 219, 625, 18, OzUi.Ink);
            Label(tech, "Each factory in the group shifts by the same number of levels.", 24, 253, 638, 16, OzUi.Muted);
            Label(tech, "Fort tech follows the vehicle override.", 24, 278, 630, 16, OzUi.Muted);

            var opening = Panel("OPENING ORDERS", 1140, 574, 680, 191);
            Label(opening, "Queue orders during a countdown that runs only at match start.", 24, 64, 630, 18, OzUi.Ink);
            Label(opening, "Units move when the timer reaches zero.", 24, 91, 630, 16, OzUi.Muted);
            LobbySlider(opening, "Opening orders seconds", 24, 130, 625, 0, DuelRules.MaxPlanningSeconds, rules.PlanningSeconds,
                "OFF · 0 s", "20 s", value => value == 0 ? "OFF" : value + " s", 560, editable,
                value => { rules.PlanningSeconds = value; EditLobbyRules(rules); });
        }

        static string TechLabel(int level) => new[] { "—", "I", "II", "III", "IV", "V", "VI" }[level];

        void FactoryTechRow(Transform parent, string label, int y, int mapLevel, int setting, bool editable, Action<int> apply)
        {
            int active = setting == 0 ? mapLevel : setting;
            Label(parent, label, 24, y + 10, 220, 18, OzUi.Ink);
            Label(parent, TechLabel(mapLevel), 282, y + 10, 115, 19, OzUi.Muted);
            Button(parent, "−", 424, y, 50, () => apply(active - 1 == mapLevel ? 0 : active - 1), false, editable && mapLevel > 0 && active > 1, 40);
            var value = Hud.Img(parent, label + " Tech", OzUi.GM950);
            value.rectTransform.TL(483, y, 102, 40); value.raycastTarget = false;
            Hud.Label(value.transform, "Level", TechLabel(active), 20, setting == 0 ? OzUi.Ink : (Color)OzUi.Amber).FillParent(OzH.C);
            Button(parent, "+", 596, y, 50, () => apply(active + 1 == mapLevel ? 0 : active + 1), false, editable && mapLevel > 0 && active < 6, 40);
        }

        internal static void LobbySlider(Transform panel, string name, float x, float y, float w, int min, int max, int initial,
            string left, string right, Func<int, string> format, float readoutX, bool editable, Action<int> commit,
            bool reverse = false, Action<int> preview = null, bool centered = false)
        {
            var value = Hud.Img(panel, name + " current value", OzUi.GM950);
            value.rectTransform.TL(readoutX, 10, 92, 38); value.raycastTarget = false;
            var readout = Hud.Label(value.transform, "Value", format(initial), 20, OzUi.Amber).FillParent(OzH.C);
            var hit = Hud.Img(panel, name, new Color(0, 0, 0, .004f));
            hit.rectTransform.TL(x, y, w, 32); hit.raycastTarget = true;
            var track = Hud.Img(hit.transform, "Track", new Color(.29f, .30f, .26f, 1f));
            track.rectTransform.TL(7, 12, w - 14, 8); track.raycastTarget = false;
            var fill = Hud.Img(track.transform, "Fill", OzUi.Amber);
            fill.rectTransform.Fill(); fill.raycastTarget = false;
            var handleArea = Hud.Node("Handle area", hit.transform); handleArea.Fill(7, 0, 7, 0);
            var handle = Hud.Img(handleArea, "Handle", OzUi.Amber);
            handle.rectTransform.sizeDelta = new Vector2(15, -8); handle.raycastTarget = false;
            var slider = hit.gameObject.AddComponent<DuelLobbySlider>();
            slider.SetDirection(reverse ? Slider.Direction.RightToLeft : Slider.Direction.LeftToRight, false);
            if (!centered) slider.fillRect = fill.rectTransform;
            slider.handleRect = handle.rectTransform; slider.targetGraphic = handle;
            slider.minValue = min; slider.maxValue = max; slider.wholeNumbers = true; slider.value = initial; slider.interactable = editable;
            void UpdateValue(int current)
            {
                readout.Set(format(current));
                if (centered)
                {
                    Color color = Color.Lerp(OzUi.Amber, current < 0 ? Color.red : Color.white, Mathf.Abs(current) / (float)max);
                    fill.color = handle.color = readout.graphic.color = color;
                    float position = Mathf.InverseLerp(min, max, current);
                    fill.rectTransform.anchorMin = new Vector2(Mathf.Min(.5f, position), 0);
                    fill.rectTransform.anchorMax = new Vector2(Mathf.Max(.5f, position), 1);
                }
                preview?.Invoke(current);
            }
            UpdateValue(initial);
            slider.onValueChanged.AddListener(v => UpdateValue((int)v));
            slider.Commit = v => { if ((int)v != initial) commit((int)v); };
            Label(panel, left, x, y + 37, 240, 14, OzUi.Muted);
            Hud.Label(panel, right, right, 14, OzUi.Muted).At(x + w, y + 37, OzH.R, false, 240);
            if (centered) Hud.Label(panel, "Standard", "0% (standard)", 14, OzUi.Muted).At(x + w / 2, y + 37, OzH.C, false, 240);
        }

        static void DrawConstructionTimeSlider(Transform panel, float x, float y, float width, float readoutX,
            double durationPercent, bool editable, Action<double> save)
        {
            var example = Label(panel, "", x, y + 64, width, 16, OzUi.Muted);
            LobbySlider(panel, "Construction time", x, y, width, -100, 100,
                Mathf.Clamp(SkirmishRules.BuildAdjustment(durationPercent), -100, 100),
                "-100%", "+100%", value => (value > 0 ? "+" : "") + value + "%", readoutX, editable,
                value => save(SkirmishRules.BuildDurationPercent(value)),
                preview: value => example.Set($"Example: 100 s becomes {SkirmishRules.BuildDurationPercent(value):0.#} s."),
                centered: true);
        }

        void BuildArmy(DuelRules rules, bool editable)
        {
            var turrets = Panel("FORT TURRETS", 80, 250, 1740, 230);
            Label(turrets, rules.NoFortMissiles ? MissileSummary(rules.Allows("howitzer")) : "Both forts receive the same turrets. Mounts are assigned automatically.", 24, 62, 1660, 18, OzUi.Muted);
            ArmySlots(turrets, rules, rules.Common.FortTurrets, 0, 24, 104, 1694, editable);
            var units = Panel("ADDITIONAL UNITS NEAR THE FORT", 80, 496, 1740, 269);
            Label(units, "Both teams receive these units near their fort at the start of the match.", 24, 65, 1660, 18, OzUi.Muted);
            Button(units, "LOAD / SAVE UNIT PRESET", 1426, 15, 290, () =>
            {
                lobbyDialog = LobbyDialog.ArmyPresets; presetName = presetStatus = ""; dirty = true;
            });
            ArmySlots(units, rules, rules.Common.StartingUnits, 1, 24, 110, 1694, editable, rules.UseHeavy1996);
            Label(units, "One robot slot adds one squad. Unit presets apply to these four slots.", 24, 216, 1660, 17, OzUi.Muted);
        }

        void ArmySlots(Transform parent, DuelRules rules, IList<string> units, int group, float x, float y, float width, bool editable, bool heavy1996 = false)
        {
            float step = width / 4;
            for (int i = 0; i < 4; i++)
            {
                int slot = i; string type = HeavyDisplay(DuelRules.StartingAtFort(i < units.Count ? units[i] : "", rules.NoFortMissiles, rules.Allows), heavy1996);
                var button = Button(parent, UnitName(type), x + i * step, y, step - 10, () => OpenArmyPicker(group, slot), false, editable, 76);
                button.name = "ARMY SLOT " + group + ":" + slot;
                Portrait(button, type, (step - 54) / 2, 2, 44);
            }
        }
        static string HeavyDisplay(string type, bool heavy1996) =>
            heavy1996 && type == DuelUnitRoster.Heavy ? DuelUnitRoster.Heavy1996 : type;

        internal static string UnitName(string type) => type == OpenZ.Sim.ZGeneralBike.Type ? "GENERAL BIKE" : string.IsNullOrEmpty(type) ? "EMPTY" : type == DuelUnitRoster.Heavy1996 ? "HEAVY 1996" : type == DuelUnitRoster.MissileLauncher1996 ? "MSLR 1996" : type == "light" ? "LIGHT TANK" : type == "medium" ? "MEDIUM MECH" : type == "mtank" ? "MEDIUM TANK" : type == OpenZ.Sim.ZFlameTank.Type ? "PYRO TANK" : type == "heavy" ? "HEAVY TANK" : type == "pyro" ? "PYROS" : type.Replace('_', ' ').ToUpperInvariant();
        void BuildBalancing(DuelRules rules, bool editable)
        {
            var territory = Panel("TERRITORY CONSTRUCTION TIME BONUS CAP", 80, 250, 858, 292);
            Label(territory, "Limits how much flag ownership can shorten construction time.", 24, 63, 800, 17, OzUi.Ink);
            LobbySlider(territory, "Territory cap percent", 24, 101, 805, 10, 50,
                Mathf.Clamp(Mathf.RoundToInt((float)rules.TerritoryReductionCap * 100), 10, 50),
                "50% · ORIGINAL", "10%", value => value + "%", 742, editable,
                value => { rules.TerritoryReductionCap = value / 100d; EditLobbyRules(rules); }, reverse: true);
            Button(territory, (rules.ProgressiveTerritoryCap ? "[X] " : "[ ] ") + "DECREASING PROGRESSIVELY", 24, 164, 420,
                () => { rules.ProgressiveTerritoryCap = !rules.ProgressiveTerritoryCap; EditLobbyRules(rules); },
                rules.ProgressiveTerritoryCap, editable, 38);
            Label(territory, "Off: the same fixed cap applies to both teams.", 24, 211, 805, 16, OzUi.Muted);
            Label(territory, "On: the stronger side’s cap drops from 50% to your setting at a +50% army lead.", 24, 234, 805, 16, OzUi.Muted);
            Label(territory, "See the army gap in the Attacking Power display at the top of the battlefield.", 24, 257, 805, 15, OzUi.Muted);

            var fort = Panel("FORT CONSTRUCTION SPEEDUP WHEN LOSING", 956, 250, 864, 292);
            Label(fort, "The losing fort gains a multiple of the opponent’s territorial speed bonus.", 24, 63, 806, 17, OzUi.Ink);
            LobbySlider(fort, "Fort speedup percent", 24, 101, 813, 0, 500,
                Mathf.RoundToInt((float)rules.FortSpeedup * 100), "OFF · 0%", "500%",
                value => value == 0 ? "OFF" : value + "%", 748, editable,
                value => { rules.FortSpeedup = value / 100d; rules.FortLoserMaximum = 0; EditLobbyRules(rules); });
            Button(fort, (rules.ProgressiveFortSpeedup ? "[X] " : "[ ] ") + "INCREASING PROGRESSIVELY", 24, 164, 420,
                () => { rules.ProgressiveFortSpeedup = !rules.ProgressiveFortSpeedup; EditLobbyRules(rules); },
                rules.ProgressiveFortSpeedup, editable, 38);
            Label(fort, "On: starts as soon as you trail and reaches full strength at a −20% army gap.", 24, 211, 808, 16, OzUi.Muted);
            Label(fort, "Off: the full boost applies as soon as you trail. Check the same army score above the field.", 24, 234, 808, 15, OzUi.Muted);
            Label(fort, "Example: 500% × an enemy’s +25% territorial speed gives the fort +125% speed.", 24, 257, 808, 15, OzUi.Muted);

        }

        void BuildDuelPlayerBalancing(DuelRules rules, bool editable)
        {
            var player = Panel(OzBattleOptions.PlayerBalancingLabel, 80, 250, 1740, rules.SupportsPlayerBalancing ? 245 : 170);
            if (!rules.SupportsPlayerBalancing)
            {
                Label(player, PlayerBalancingUnavailable, 24, 74, 1600, 20, OzUi.Muted);
                return;
            }
            Button(player, "NONE", 24, 76, 110, () => { rules.HandicapEnabled = false; EditLobbyRules(rules); },
                !rules.HandicapEnabled, editable, 42);
            for (int i = 0; i < 2; i++)
            {
                int slot = i;
                Button(player, i == 0 ? "RED" : "BLUE", 145 + 151 * i, 76, 141,
                    () => { rules.EnableHandicap(slot); EditLobbyRules(rules); },
                    rules.HandicapEnabled && rules.HandicapSlot == slot, editable, 42).name = OzBattleOptions.PlayerBalancingLabel + " " + slot;
            }
            var speed = Hud.Img(player, "Construction time", OzUi.GM950).rectTransform;
            speed.TL(465, 112, 345, 122);
            Label(speed, "CONSTRUCTION TIME", 12, 17, 220, 16, OzUi.Amber);
            DrawConstructionTimeSlider(speed, 12, 41, 321, 241, rules.Handicap.BuildDuration * 100,
                editable && rules.HandicapEnabled,
                duration => { rules.Handicap.BuildDuration = duration / 100; EditLobbyRules(rules); });
            Label(player, "EXTRA STARTING UNITS" + (rules.HandicapEnabled ? (rules.HandicapSlot == 0 ? " FOR RED" : " FOR BLUE") : ""),
                825, 120, 670, 17, OzUi.Amber);
            Button(player, "AI HELP", 1505, 110, 209, () => { lobbyDialog = LobbyDialog.AiHelp; dirty = true; }, false, rules.AppliesPlayerBalancing, 36);
            ArmySlots(player, rules, rules.Handicap.StartingUnits, 2, 825, 154, 890, editable && rules.HandicapEnabled, rules.UseHeavy1996);
        }

        void BuildLobbyBattleRules(DuelRules rules, bool editable)
        {
            var units = Panel("MATCH SETUP", 80, 250, 680, 540);
            Label(units, "Choose which units can be used in this match.", 24, 67, 630, 18, OzUi.Ink);
            Button(units, "OPENZ", 24, 126, 630, () => { rules.SetUnitPreset(DuelUnitPreset.OpenZ); EditLobbyRules(rules); },
                rules.UnitPreset == DuelUnitPreset.OpenZ, editable, 58);
            Button(units, "Z 1996", 24, 202, 630, () => { rules.SetUnitPreset(DuelUnitPreset.Z1996); EditLobbyRules(rules); },
                rules.UnitPreset == DuelUnitPreset.Z1996, editable, 58);
            Button(units, "CUSTOM", 24, 278, 630, () => { lobbyDialog = LobbyDialog.Units; dirty = true; },
                rules.UnitPreset == DuelUnitPreset.Custom, true, 58).name = "CUSTOM ALLOWED UNITS";

            BuildHowitzerUnprecision(units, 24, 352, 24, rules.HowitzerUnprecision, editable,
                value => { rules.HowitzerUnprecision = value; EditLobbyRules(rules); });
            if (R.IsHost) Button(units, "SWAP RED / BLUE", 24, 442, 310, R.SwapTeams, false, R.Connected && R.View.GuestName != null, 40);
            BuildMapBalancingSwitch(units, 24, 488, 450, rules.PlayerBalancingEnabled, editable,
                enabled => { rules.PlayerBalancingEnabled = enabled; EditLobbyRules(rules); });

            var battle = Panel("COMMON RULES", 778, 250, 1042, 657);
            string tanks = ZWorld.DuelProfile(rules.TankDynamics, ZBehaviorFamily.Tanks).id;
            string robots = ZWorld.DuelProfile(rules.RobotDynamics, ZBehaviorFamily.Robots).id;
            var profileChoices = BuildCombatProfileChoices(battle, 24, 62, 990, tanks, robots, editable, (profile, kind) =>
            {
                rules.TankDynamics = kind == 0 ? "" : profile.Tanks.Encode();
                rules.RobotDynamics = kind == 0 ? "" : profile.Robots.Encode();
                EditLobbyRules(rules);
            });
            Label(battle, "WHEN YOUR LAST RADAR IS LOST", 24, 184, 991, 18, OzUi.Ink);
            for (int i = 0; i <= (int)RadarLossRule.FogAndZoom; i++)
            {
                var option = (RadarLossRule)i;
                bool selected = rules.RadarLoss == option;
                var card = Button(battle, "", 24 + 500 * (i % 2), 208 + 66 * (i / 2), 490,
                    () => { rules.RadarLoss = option; EditLobbyRules(rules); }, selected, editable, 62, showSelection: true);
                DrawRadarExample(card, option, 490, 62, selected ? OzUi.Amber : OzUi.Ink, compact: true);
            }
            BuildMoveSpeed1996(battle, 24, 344, 811, !rules.DisableMoveSpeed1996, editable,
                enabled => { rules.DisableMoveSpeed1996 = !enabled; EditLobbyRules(rules); });
            BuildFortDefense(battle, 24, 405, 811, rules.OpenZFortDefense, editable,
                openZ => { rules.OpenZFortDefense = openZ; EditLobbyRules(rules); });
            BuildBattleSwitch(battle, OzBattleOptions.ReplaceFortTurretsLabel, OzBattleOptions.ReplaceFortTurretsHelp,
                24, 456, 811, rules.ReplaceFortTurrets, editable,
                enabled => { rules.ReplaceFortTurrets = enabled; EditLobbyRules(rules); });
            BuildBattleSwitch(battle, OzBattleOptions.NoFortMissilesLabel, OzBattleOptions.NoFortMissilesHelp,
                24, 507, 811, rules.NoFortMissiles, editable,
                enabled => { rules.NoFortMissiles = enabled; EditLobbyRules(rules); });
            BuildBattleSwitch(battle, OzBattleOptions.FortMissileNerf1996Label, OzBattleOptions.FortMissileNerf1996Help,
                24, 558, 811, rules.FortMissileNerf1996, editable,
                enabled => { rules.FortMissileNerf1996 = enabled; EditLobbyRules(rules); });
            BuildBattleSwitch(battle, DuelRules.SniperGhillieLabel, OzForkOptions.GhillieSummary,
                24, 609, 811, rules.SniperGhillie, editable,
                enabled => { rules.SniperGhillie = enabled; EditLobbyRules(rules); });
            profileChoices?.SetAsLastSibling();
        }

        static void MapBalancingDescription(Transform panel, float x, float y, float width, int size)
        {
            Label(panel, OzBattleOptions.MapBalancingHelpFirst, x, y, width, size, OzUi.Muted);
            Label(panel, OzBattleOptions.MapBalancingHelpLast, x, y + size + 2, width, size, OzUi.Muted);
        }

        void BuildMapBalancingSwitch(Transform panel, int x, int y, int switchX, bool enabled, bool editable, Action<bool> save)
        {
            int width = switchX - x - 25;
            Label(panel, OzBattleOptions.MapBalancingLabel, x, y, width, 20, OzUi.Amber);
            MapBalancingDescription(panel, x, y + 20, width, 13);
            Button(panel, "OFF", switchX, y, 97, () => { if (enabled) save(false); }, !enabled, editable, 38, showSelection: true);
            Button(panel, "ON", switchX + 108, y, 97, () => { if (!enabled) save(true); }, enabled, editable, 38, showSelection: true);
        }

        void BuildMoveSpeed1996(Transform panel, int x, int y, int switchX, bool enabled, bool editable, Action<bool> save)
            => BuildBattleSwitch(panel, OzBattleOptions.MoveSpeed1996Label, OzBattleOptions.MoveSpeed1996Help,
                x, y, switchX, enabled, editable, save);

        void BuildFortDefense(Transform panel, int x, int y, int switchX, bool openZ, bool editable, Action<bool> save)
            => BuildBattleSwitch(panel, DuelRules.FortDefenseLabel, OzBattleOptions.FortDefenseHelp,
                x, y, switchX, openZ, editable, save, DuelRules.FortDefenseName(false), DuelRules.FortDefenseName(true));

        void BuildHowitzerUnprecision(Transform panel, int x, int y, int switchX, HowitzerSpread selected, bool editable, Action<HowitzerSpread> save)
        {
            bool stacked = switchX == x;
            Label(panel, DuelRules.HowitzerUnprecisionLabel, x, y, 560, 20, OzUi.Amber);
            Hud.Label(panel, "Howitzer unprecision help", OzBattleOptions.HowitzerUnprecisionHelp, 16, OzUi.Muted)
                .Body(x, y + 23, stacked ? 630 : switchX - x - 25);
            for (int i = 0; i < OzBattleOptions.HowitzerLevels.Length; i++)
            {
                var value = OzBattleOptions.HowitzerLevels[i];
                Button(panel, DuelRules.HowitzerSpreadName(value).ToUpperInvariant(), switchX + 108 * i, y + (stacked ? 48 : -1), 97,
                    () => save(value), selected == value, editable, 38, showSelection: true);
            }
        }

        void BuildBattleSwitch(Transform panel, string label, string help, int x, int y, int switchX, bool enabled, bool editable, Action<bool> save,
            string offLabel = "OFF", string onLabel = "ON")
        {
            Label(panel, label, x, y, switchX - x - 25, 20, OzUi.Amber);
            Hud.Label(panel, label + " help", help, 16, OzUi.Muted)
                .Body(x, y + 23, switchX - x - 25);
            var off = Button(panel, offLabel, switchX, y - 1, 97, () => save(false), !enabled, editable, 38, showSelection: true);
            var on = Button(panel, onLabel, switchX + 108, y - 1, 97, () => save(true), enabled, editable, 38, showSelection: true);
            if (label == DuelRules.SniperGhillieLabel)
                OzForkOptions.AddGhillieHelp(panel, x, y, switchX - x - 8, off, on);
        }

        void BuildMapPreview(Transform parent, DuelRules rules)
        {
            string key = JsonUtility.ToJson(DuelArmyData.From(rules.Common)) + JsonUtility.ToJson(DuelArmyData.From(rules.Handicap)) + rules.Map + rules.NoFortMissiles + rules.PlayerBalancingEnabled + rules.HandicapEnabled + rules.HandicapSlot + string.Join(",", rules.AllowedUnits)
                + "|red:" + string.Join(",", rules.FortTurretsFor(0)) + "|blue:" + string.Join(",", rules.FortTurretsFor(1));
            if (!mapPreview || previewKey != key)
            {
                var settings = Resources.Load<TextAsset>("OpenZ/default_settings");
                var map = Resources.Load<TextAsset>("OpenZ/Maps/" + rules.Map + "_grid");
                var world = ZWorld.Create(settings.text, map.text, 1, manualOpening: rules.PlayerBalancingEnabled);
                mapVehicleTech = world.MapFactoryTech("vehicle_factory");
                mapRobotTech = world.MapFactoryTech("robot_factory");
                mapFortTech = world.Objects.Where(o => o.IsFort).Select(o => o.Level + 1).DefaultIfEmpty(0).Max();
                world.ConfigureDuel(rules, false); world.DuelApplyStartingArmies();
                if (mapPreview) Destroy(mapPreview);
                mapPreview = OzLevelInfo.Bake(world, rules.Map, true); previewKey = key;
            }
            var inset = Hud.Img(parent, "Tactical map backing", OzUi.GM950);
            inset.rectTransform.TL(692, 189, 309, 285); inset.raycastTarget = false;
            Label(inset.transform, "TACTICAL MAP", 14, 12, 280, 16, OzUi.Amber);
            var raw = Hud.Node("TacticalMap", inset.transform).gameObject.AddComponent<RawImage>(); raw.texture = mapPreview;
            float scale = Math.Min(280f / mapPreview.width, 227f / mapPreview.height);
            float width = mapPreview.width * scale, height = mapPreview.height * scale;
            raw.rectTransform.TL((309 - width) / 2, 43 + (227 - height) / 2, width, height); raw.raycastTarget = false;
        }

        void BuildUnitPicker(DuelRules rules, bool editable)
        {
            if (!editable || (pickerGroup == 2 && !rules.AppliesPlayerBalancing)) { pickerGroup = -1; return; }
            bool fort = pickerGroup == 0;
            var slots = fort ? (IList<string>)rules.Common.FortTurrets :
                pickerGroup == 1 ? rules.Common.StartingUnits : rules.Handicap.StartingUnits;
            BuildArmyGallery(fort, pickerSlot, slots.ElementAtOrDefault(pickerSlot), rules.Allows,
                type => SetArmySlot(rules, type), CloseArmyPicker, heavy1996: rules.UseHeavy1996, noFortMissiles: rules.NoFortMissiles, duel: true);
        }

        void OpenArmyPicker(int group, int slot)
        {
            pickerGroup = group;
            pickerSlot = slot;
            dirty = true;
        }

        void CloseArmyPicker()
        {
            pickerGroup = -1;
            dirty = true;
        }

        void BuildSkirmishUnitPicker(SkirmishRules rules)
        {
            bool fort = pickerGroup == 0;
            var slots = fort ? DisplayedFortTurrets(rules) : pickerGroup == 1 ? rules.Common : rules.Extras;
            int slot = pickerSlot;
            BuildArmyGallery(fort, slot, slots[slot], rules.Allows, type =>
            {
                CloseArmyPicker();
                if (fort && !SetRoomFortTurret(rules, slots, slot, type)) return;
                if (!fort) slots[slot] = type;
                SaveLocalRules(rules);
            }, CloseArmyPicker, heavy1996: rules.UseHeavy1996, noFortMissiles: rules.NoFortMissiles);
        }

        void BuildArmyGallery(bool fort, int slot, string selected, Func<string, bool> allows, Action<string> choose, Action close,
            bool editable = true, bool heavy1996 = false, bool vehiclesOnly = false, bool noFortMissiles = false, bool duel = false)
        {
            var shade = Hud.Img(root, "UnitPickerShade", new Color(0, 0, 0, .85f));
            shade.rectTransform.Fill();
            shade.raycastTarget = true;
            string title = fort ? "ON THE FORT · SELECT CANNON" : vehiclesOnly ? "SELECT STARTING VEHICLE" : "OUTSIDE THE FORT · SELECT UNIT";
            var panel = Panel(title + " · SLOT " + (slot % 4 + 1), 340, 180, 1240, 720);
            FitUnitDialog(shade.rectTransform, panel, 1240, 720);
            var backing = Hud.Img(panel, "UnitPickerBackground", OzUi.GM950);
            backing.rectTransform.Fill();
            backing.transform.SetAsFirstSibling();
            backing.raycastTarget = true;
            Button(panel, "CLOSE", 1030, 14, 180, close);
            Label(panel, fort ? "Strongest turrets go at the gate first. Each row fills from the side nearest a road or bridge." : vehiclesOnly ? "Choose one vehicle or leave the slot empty." :
                "One squad, vehicle or cannon per slot.", 24, 72, 1150, 18, OzUi.Muted);
            if (noFortMissiles)
            {
                selected = DuelRules.StartingAtFort(selected, true, allows);
                Label(panel, "Missile Turrets are blocked on fort territory. To unlock them, set", 406, 625, 810, 17, OzUi.Amber);
                string path = duel ? "COMMON RULES" : "COMMON RULES > FORT DEFENSE";
                Label(panel, path + " > " + OzBattleOptions.NoFortMissilesLabel + " to OFF.", 406, 649, 810, 17, OzUi.Ink);
            }
            float categoryY = 112;
            if (fort) Category("TURRETS", DuelRules.AllowedFortTurrets.Where(allows).ToArray());
            else if (vehiclesOnly) Category("VEHICLES", OzPortfolioMap.StartingVehicleTypes);
            else
            {
                var units = DuelRules.AllowedExtras.Where(allows).ToArray();
                Category("ROBOTS", units.Where(t => ZBuildLists.IsRobot(t) || t == "heroes").ToArray());
                Category("VEHICLES", units.Where(t => !ZBuildLists.IsRobot(t) && t != "heroes" && !ZBuildLists.IsCannon(t)).ToArray());
                Category("CANNONS", units.Where(ZBuildLists.IsCannon).ToArray());
            }
            Button(panel, "EMPTY SLOT", 24, 625, 360, () => choose(""), primary: string.IsNullOrEmpty(selected), enabled: editable,
                showSelection: true);

            void Category(string name, string[] types)
            {
                if (types.Length == 0) return;
                const int maxColumns = 10;
                const float width = 1190, headerHeight = 28, rowPitch = 100, gap = 8, portraitSize = 58;
                int columns = Math.Min(maxColumns, types.Length);
                int rows = (types.Length + columns - 1) / columns;
                float height = headerHeight + rows * rowPitch;
                var category = Hud.Node(name, panel);
                category.TL(24, categoryY, width, height);
                categoryY += height + gap;
                Label(category, name, 0, 0, 1150, 18, OzUi.Amber);
                float pitch = Mathf.Min(148, (width + gap) / columns);
                float cardWidth = pitch - gap;
                for (int i = 0; i < types.Length; i++)
                {
                    string type = types[i];
                    bool blocked = DuelRules.BlockedAtFort(type, noFortMissiles);
                    string displayType = HeavyDisplay(type, heavy1996);
                    var button = Button(category, UnitName(displayType), i % columns * pitch, headerHeight + i / columns * rowPitch,
                        cardWidth, () => { if (!blocked) choose(type); }, type == selected, editable && !blocked, height: rowPitch - gap, showSelection: true);
                    button.name = "SELECT " + type;
                    Portrait(button, displayType, (cardWidth - portraitSize) / 2, 4, portraitSize);
                    if (blocked)
                    {
                        var group = button.GetComponent<CanvasGroup>() ?? button.gameObject.AddComponent<CanvasGroup>();
                        group.alpha = .45f;
                    }
                }
            }
        }

        void FitUnitDialog(RectTransform shade, RectTransform panel, float width, float height)
        {
            if (OnlineRoomPage)
            {
                FitSetupDialog(shade, panel, width, height);
                return;
            }

            var center = panel.anchoredPosition + new Vector2((width - 1920) / 2, (1080 - height) / 2);
            panel.anchorMin = panel.anchorMax = panel.pivot = new Vector2(.5f, .5f);
            panel.anchoredPosition = center;
            unitDialog = panel;
        }
        void SetArmySlot(DuelRules rules, string type)
        {
            if (pickerGroup == 0)
            {
                rules.Common.FortTurrets[pickerSlot] = type;
                rules.RedFortTurrets = rules.BlueFortTurrets = null;
            }
            else
            {
                var units = pickerGroup == 1 ? rules.Common.StartingUnits : rules.Handicap.StartingUnits;
                while (units.Count <= pickerSlot) units.Add("");
                units[pickerSlot] = type;
            }
            pickerGroup = -1; EditLobbyRules(rules);
        }
        void OnDestroy()
        {
            StopTcpScan();
            CloseAnalysis();
            Replay.DebugReportDelivery.SetMenuAvailable(false);
            RestorePvPViewport();
            ReleasePortfolioViews();
            ClearMapCards();
            foreach (var minimap in skirmishGeneratedMinimaps.Values)
                if (minimap) Destroy(minimap);
            if (roomGeneratedPreview) Destroy(roomGeneratedPreview);
            if (roomBorders) Destroy(roomBorders);
            ReleaseLobbyFlyby();
            if (mapPreview) Destroy(mapPreview);
        }
        void BuildLobbyChat()
        {
            int offset = lobbyTab == LobbyTab.BattleRules ? 36 : 0;
            var panel = Panel("LOBBY CHAT", 80, 776 + offset, 1740, 211 - offset);
            var content = Scroll(panel, 24, 52, 1692, 86 - offset, false, 86 - offset);
            lobbyChatScroll = content.parent.GetComponent<ScrollRect>();
            lobbyChatLog = Hud.Node("Chat history", content).gameObject.AddComponent<Text>();
            lobbyChatLog.rectTransform.Fill(10, 4, 10, 4);
            lobbyChatLog.font = HudFonts.Body; ConfigureChatLog(lobbyChatLog, 16);
            lobbyChatLog.color = OzUi.Ink; lobbyChatLog.supportRichText = false; lobbyChatLog.raycastTarget = false;
            lobbyChatLog.verticalOverflow = VerticalWrapMode.Overflow;
            RefreshChatHistory();
            chatField = Input(panel, "", 24, 151 - offset, 1535, chat, value => chat = value, 240);
            chatField.onSubmit.AddListener(_ => SendChat());
            Button(panel, "SEND", 1574, 151 - offset, 142, SendChat);
        }

        // Double the glyph resolution while preserving the original padding on resize.
        static void ConfigureChatLog(Text log, int size)
        {
            var rect = log.rectTransform;
            var min = rect.offsetMin;
            var max = rect.offsetMax;
            rect.pivot = Vector2.up;
            rect.anchorMin = Vector2.down;
            rect.anchorMax = new Vector2(2, 1);
            rect.offsetMin = new Vector2(min.x, 2 * min.y - max.y);
            rect.offsetMax = new Vector2(2 * max.x - min.x, max.y);
            rect.localScale = new Vector3(.5f, .5f, 1);
            log.fontSize = size * 2;
        }

        internal void RefreshChatHistory()
        {
            RefreshMatchChatHistory();
            if (!lobbyChatLog || !lobbyChatScroll) return;
            var content = lobbyChatScroll.content;
            float viewport = lobbyChatScroll.viewport.rect.height;
            float oldExtent = Math.Max(0, content.rect.height - viewport);
            float position = lobbyChatScroll.verticalNormalizedPosition;
            bool follow = oldExtent <= 0 || position < .05f;
            lobbyChatLog.text = string.Join("\n", OnlineRoomPage ? R.Chat
                .Select(line => line.StartsWith(DuelRuntime.RoomSettingsChatPrefix, StringComparison.Ordinal)
                    ? "<color=#aab9a3>◆ " + line.Substring(DuelRuntime.RoomSettingsChatPrefix.Length) + "</color>" : line) : R.Chat);
            content.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, Math.Max(viewport, lobbyChatLog.preferredHeight * .5f + 8));
            lobbyChatScroll.verticalNormalizedPosition = follow ? 0 : position;
        }

        internal bool MergeVisibleSettings(List<string> history, string next)
        {
            const string prefix = DuelRuntime.RoomSettingsChatPrefix;
            if (!OnlineRoomPage || !lobbyChatLog || !lobbyChatScroll ||
                !next.StartsWith(prefix, StringComparison.Ordinal)) return false;
            int index = history.FindLastIndex(line => line.StartsWith(prefix, StringComparison.Ordinal));
            if (index < 0) return false;
            var dimensions = lobbyChatLog.rectTransform.rect.size;
            var generator = new TextGenerator();
            var settings = lobbyChatLog.GetGenerationSettings(dimensions);
            float before = index == 0 ? 0 : generator.GetPreferredHeight(string.Join("\n", history.Take(index)), settings) * .5f / lobbyChatLog.pixelsPerUnit;
            float end = generator.GetPreferredHeight(string.Join("\n", history.Take(index + 1)), settings) * .5f / lobbyChatLog.pixelsPerUnit;
            float offset = lobbyChatScroll.content.anchoredPosition.y;
            if (end + 4 <= offset || before + 4 >= offset + lobbyChatScroll.viewport.rect.height) return false;
            string[] separator = { " | " };
            var changes = history[index].Substring(prefix.Length).Split(separator, StringSplitOptions.RemoveEmptyEntries)
                .Concat(next.Substring(prefix.Length).Split(separator, StringSplitOptions.RemoveEmptyEntries))
                .GroupBy(line => line.Split(new[] { " → " }, 2, StringSplitOptions.None)[0]).Select(group => group.Last());
            history[index] = prefix + string.Join(" | ", changes);
            return true;
        }

        void SendChat() => SendChat(chatField);
        void SendChat(InputField field)
        {
            R.SendChat(chat);
            chat = "";
            field.SetTextWithoutNotify(chat);
        }
        void LeaveLobby() => ReturnClientToFindPlayers(retry: false);
        void Leave() => LeaveRoom(retry: false);

        void LeaveRoom(bool retry)
        {
            if (!retry) ReleaseFindRoomInvitations();
            findHandoff = findHostByLink = retryFindHost = false;
            R.Close();
            CloseOverlay();
            if ((!retry || !findPausedGame) && SceneManager.GetActiveScene().name != "MainMenu")
                SceneManager.LoadSceneAsync("MainMenu");
        }
        public void LeaveMatch() { Leave(); }
        RectTransform Panel(string title, float x, float y, float w, float h)
        {
            var panel = Hud.Node(title, root); panel.TL(x, y, w, h);
            var plate = Hud.Plate(panel, "lg", 0, AmberMenuStyle ? (Color)OzUi.AmberLo : OzForkOptions.Accent);
            if (page is Page.ReplayViewer or Page.PvP) plate.raycastTarget = true;
            Label(panel, title, 24, 20, w - 48, 20, title.Contains("⚠") ? OzUi.AlertText : AmberMenuStyle ? (Color)OzUi.Amber : OzForkOptions.Accent); return panel;
        }
        bool AmberMenuStyle => page is Page.Lobby or Page.Skirmish or Page.ReplayLibrary or Page.ReplayViewer or Page.ReplayLiveNote or Page.FindPlayers or Page.PvP ||
            R.Planning || ZGame.I && ZGame.I.SkirmishPlanningSeconds > 0;
        static OzText Label(Transform parent, string text, float x, float y, float width, float size, Color color) => Hud.Label(parent, text, text, size, color).At(x, y, OzH.L, false, width);
        RectTransform Button(Transform parent, string text, float x, float y, float w, Action action, bool primary = false,
            bool enabled = true, float height = 46, bool centered = false, bool alignLeft = false, float rightPadding = 114, bool showSelection = false,
            float leftPadding = 16, float fontSize = 0)
        {
            var b = HudButton.Make(parent, text, text, new Vector2(w, height), fontSize > 0 && height <= 36 ? HudButtonKind.Small : HudButtonKind.Large,
                fontSize > 0 ? fontSize : w < 120 ? 12 : 17, .08f, primary ? HudButtonStyle.Primary : HudButtonStyle.Normal);
            if (!primary) b.LabelColor = AmberMenuStyle || text == "PvP" ? (Color)OzUi.Ink : OzForkOptions.Accent;
            b.Rt.TL(x, y, w, height);
            b.Interactable = enabled || primary && showSelection && OnlineRoomPage && R.HostedRoom == null;
            b.Refresh();
            b.Label?.FillParent(OzH.C, 8, 3, 8, 3);
            if (text == "AI MAPS")
            {
                b.Label.FillParent(OzH.C, 30, 3, 8, 3);
                OzAiMapBadge.Head(b.Content, new OzRect(w * 0.5f - 57, (height - 24) * 0.5f, 24, 24));
            }
            if (height > 70 && b.Label != null && !centered) b.Label.rectTransform.TL(8, height - 28, w - 16, 24);
            if (alignLeft) b.Label.FillParent(OzH.L, leftPadding, 3, rightPadding, 3);
            if (page == Page.Lobby && b.Label?.graphic is TMPro.TMP_Text lobbyText)
            {
                lobbyText.extraPadding = true;
                lobbyText.richText = false;
            }
            FitButtonLabel(b.Label);
            b.Bg.raycastTarget = true;
            var ui = b.Rt.gameObject.AddComponent<Button>(); ui.targetGraphic = b.Bg; ui.interactable = enabled;
            ui.onClick.AddListener(() => { try { action(); } catch (Exception error) { Debug.LogException(error); R.ReportError(error.Message); } });
            if (page == Page.ReplayLibrary)
                AnalysisHint(b.Rt,text switch
                {
                    "" => analysisTab ? "Click to open. Ctrl + click toggles a match. Shift + click selects a range. Ctrl + Shift + click adds a range." : "Select this replay to play, rename or export it.",
                    "CANCEL" when !analysisTab => "Close the dialog without saving.",
                    _ => AnalysisHelp(text)
                });
            else if (page == Page.ReplayViewer && parent != replayPanel)
                AnalysisHint(b.Rt,text switch
                {
                    "CANCEL" => "Close the dialog without saving.",
                    "DELETE" => "Delete this bookmark or comment.",
                    "EDIT" or "CLOSE" or "SAVE" or "FILTER TEAMS" or "HIDE COMMENTS" or "SHOW COMMENTS" or
                    "PAUSE AT NOTES ON" or "PAUSE AT NOTES OFF" => AnalysisHelp(text),
                    _ => replayDialog == ReplayDialog.Notes ? "Jump to this note and pause playback." :
                        "Show or hide this team in the charts."
                });
            return b.Rt;
        }
        static void FitButtonLabel(OzText label)
        {
            if (label?.graphic is TMPro.TMP_Text tmp)
            {
                tmp.enableAutoSizing = true;
                tmp.fontSizeMin = 10;
                tmp.fontSizeMax = label.Size;
                tmp.textWrappingMode = TMPro.TextWrappingModes.NoWrap;
                tmp.overflowMode = TMPro.TextOverflowModes.Ellipsis;
            }
            else if (label?.graphic is Text legacy)
            {
                legacy.resizeTextForBestFit = true;
                legacy.resizeTextMinSize = 10;
                legacy.resizeTextMaxSize = Mathf.RoundToInt(label.Size);
                legacy.horizontalOverflow = HorizontalWrapMode.Wrap;
                legacy.verticalOverflow = VerticalWrapMode.Truncate;
            }
        }
        InputField Input(Transform parent, string caption, float x, float y, float w, string value, Action<string> change, int max,
            float height = 46, int fontSize = 19, float padding = 12)
        {
            if (caption != "") Label(parent, caption, x, y - 30, w, 16, OzUi.Muted);
            var box = Hud.Img(parent, "Input", OzUi.GM950); box.rectTransform.TL(x, y, w, height); box.raycastTarget = true;
            var text = Hud.Node("Text", box.transform).gameObject.AddComponent<Text>(); text.font = HudFonts.Body; text.fontSize = fontSize; text.color = OzUi.Ink; text.alignment = TextAnchor.MiddleLeft; text.rectTransform.Fill(padding, 0, padding, 0); text.supportRichText = false;
            var input = box.gameObject.AddComponent<InputField>(); input.textComponent = text; input.characterLimit = max; input.text = value; input.onValueChanged.AddListener(v => change(v));
            input.customCaretColor = true;
            input.caretColor = new Color32(255,209,94,255);
            input.caretWidth = 4;
            input.caretBlinkRate = 0;
            input.selectionColor = new Color32(255,180,60,95);
            return input;
        }
        internal static void Portrait(Transform parent, string type, float x, float y, float size, Team team = Team.Red, bool useMatchVariant = true)
        {
            if (string.IsNullOrEmpty(type)) return;
            var texture = OzUeArt.Picture(type, team, useMatchVariant);
            if (!texture) return;
            var image = Hud.Node("Portrait", parent).gameObject.AddComponent<RawImage>(); image.texture = texture; image.rectTransform.TL(x, y, size, size); image.raycastTarget = false;
        }
        static RectTransform Scroll(Transform parent, float x, float y, float w, float h, bool horizontal, float extent)
        {
            var viewport = Hud.Node("Viewport", parent); viewport.TL(x, y, w, h); viewport.gameObject.AddComponent<RectMask2D>();
            var hit = viewport.gameObject.AddComponent<Image>(); hit.color = OzUi.GM950; hit.raycastTarget = true;
            var content = Hud.Node("Content", viewport); content.TL(0, 0, horizontal ? extent : w, horizontal ? h : extent);
            var scroll = viewport.gameObject.AddComponent<ScrollRect>(); scroll.viewport = viewport; scroll.content = content; scroll.horizontal = horizontal; scroll.vertical = !horizontal; scroll.movementType = ScrollRect.MovementType.Clamped;
            return content;
        }
    }
    internal sealed class DuelLobbyTooltip : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        OzText label;
        string tip;
        GameObject popup;

        internal void Configure(OzText target, string text, GameObject popup = null)
        {
            label = target;
            tip = text;
            this.popup = popup;
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            label.Set(tip);
            if (popup) popup.SetActive(true);
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            label.Set("");
            if (popup) popup.SetActive(false);
        }
    }

    internal sealed class DuelLobbySlider : Slider
    {
        internal Action<float> Commit;
        bool dragging;

        public override void OnPointerDown(PointerEventData eventData)
        {
            dragging = IsActive() && IsInteractable() && eventData.button == PointerEventData.InputButton.Left;
            base.OnPointerDown(eventData);
        }

        public override void OnPointerUp(PointerEventData eventData)
        {
            base.OnPointerUp(eventData);
            if (!dragging || eventData.button != PointerEventData.InputButton.Left) return;
            dragging = false;
            Commit?.Invoke(value);
        }

        public override void OnMove(AxisEventData eventData)
        {
            float before = value;
            base.OnMove(eventData);
            if (!dragging && value != before) Commit?.Invoke(value);
        }
    }

}

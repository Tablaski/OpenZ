using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using OpenZ.Replay;
using OpenZ.Sim;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace OpenZ.Multiplayer
{
    public sealed partial class DuelMenus
    {
        ReplayPlayback replayViewer;
        bool replayControls, replayCharts, replayFilter, replayFactories;
        RectTransform replayPanel;
        Vector2 replayPosition;
        readonly Vector3[] replayCorners = new Vector3[4];
        const float PlayerWidth = 712, PlayerHeight = 188;

        void PositionReplayPanel(OpenZHud hud)
        {
            if (!replayPanel || !hud) return;
            float height = replayPanel.sizeDelta.y;
            var pos = replayPosition;
            pos.x = Mathf.Clamp(pos.x,0,1920-PlayerWidth);
            pos.y = Mathf.Clamp(pos.y,0,1080-height);
            // HUD scale and user-arranged panels are independent of the replay canvas.
            void Avoid(RectTransform other)
            {
                if (!other || !other.gameObject.activeInHierarchy) return;
                other.GetWorldCorners(replayCorners);
                var a = root.InverseTransformPoint(replayCorners[1]);
                var b = root.InverseTransformPoint(replayCorners[3]);
                var area = Rect.MinMaxRect(a.x-root.rect.xMin-8,root.rect.yMax-a.y-8,
                    b.x-root.rect.xMin+8,root.rect.yMax-b.y+8);
                if (!area.Overlaps(new Rect(pos.x,pos.y,PlayerWidth,height))) return;
                if (area.xMin >= PlayerWidth) pos.x = area.xMin-PlayerWidth;
                else if (area.yMin >= height) pos.y = area.yMin-height;
                else pos.y = Mathf.Min(1080-height,area.yMax);
            }
            Avoid(hud.Minimap ? hud.Minimap.Panel : null);
            Avoid(hud.ReplayUnitPanel);
            replayPanel.anchoredPosition = new Vector2(pos.x,-pos.y);
            var factories = hud.ReplayFactories;
            if (!replayFactories || !replayControls || !factories || !factories.gameObject.activeInHierarchy) return;
            replayPanel.GetWorldCorners(replayCorners);
            var canvas = (RectTransform)factories.parent;
            var top = canvas.InverseTransformPoint(replayCorners[1]);
            var bottom = canvas.InverseTransformPoint(replayCorners[0]);
            var size = factories.sizeDelta;
            float y = canvas.rect.yMax-top.y-size.y-8;
            if (y < 0) y = canvas.rect.yMax-bottom.y+8;
            factories.TL(Mathf.Clamp(top.x-canvas.rect.xMin,0,Mathf.Max(0,canvas.rect.width-size.x)),
                Mathf.Clamp(y,0,Mathf.Max(0,canvas.rect.height-size.y)),size.x,size.y);
        }

        void ToggleReplayFactories()
        {
            replayFactories = !replayFactories;
            replayControls = true;
            dirty = true;
        }
        readonly bool[] replayTeams = Enumerable.Repeat(true, 9).ToArray();
        ReplayStatistics replayStatistics;
        Task<ReplayStatistics> replayStatsTask;
        CancellationTokenSource replayStatsCancel;
        const float ReplayIconSize = 21f;
        OzText replayClock, replayCommentTitle, replayCommentTime, replayComment, replayMessage, replayChartValues, replayOrders;
        Image replayPlayIcon;
        bool replayPlayIconPlaying;
        RectTransform replayCommentNotification;
        ReplayTrackGraphic replayTrack, replayTerritories, replayUnits;

        internal bool ReplayAllowsCameraInput => page == Page.ReplayViewer && replayViewer && replayDialog == ReplayDialog.None;

        internal void TakeReplayCamera()
        {
            if (ReplayAllowsCameraInput && replayViewer.Following) SetReplayFollow(false);
        }
        internal bool ReplayAllowsUnitInspection => ReplayAllowsCameraInput && replayDialog == ReplayDialog.None;

        internal void ShowReplayPlayback()
        {
            openingReplay = false;
            replayViewer = ZGame.I.Replay;
            var entry = replayViewer.Entry;
            if (!entry.Details.viewed)
            {
                entry.Details.viewed = true;
                try { ReplayLibrary.Save(entry); }
                catch (Exception ex) when (ReplayLibrary.IsFileError(ex))
                { Debug.LogWarning("Could not save replay viewed status: " + ex.Message); }
            }
            replayDialog = ReplayDialog.None;
            replayControls = true;
            replayPosition = new Vector2(16,1080-PlayerHeight-16);
            replayFactories = false;
            replayCharts = replayFilter = false;
            replayStatus = "";
            replayStatistics = null;
            Array.Fill(replayTeams, true);
            replayStatsCancel?.Cancel();
            replayStatsCancel?.Dispose();
            replayStatsCancel = new CancellationTokenSource();
            var token = replayStatsCancel.Token;
            replayStatsTask = Task.Run(() => ReplayStatistics.Read(entry, token), token);
            page = Page.ReplayViewer;
            dirty = true;
        }

        void ExitReplayPlayback()
        {
            if (FindReplayStatus) CloseFindPage();
            replayStatsCancel?.Cancel();
            replayStatsCancel?.Dispose();
            replayStatsCancel = null;
            if (replayStatsTask != null)
                _ = replayStatsTask.ContinueWith(fault => { _ = fault.Exception; }, TaskContinuationOptions.OnlyOnFaulted);
            replayStatsTask = null;
            replayViewer = null;
            StartCoroutine(ReturnToReplayLibrary());
        }

        void BuildReplayViewer()
        {
            replayClock = replayMessage = replayChartValues = null;
            replayPlayIcon = null;
            replayTrack = replayTerritories = replayUnits = null;
            if (!replayViewer) return;
            BuildReplayGhostBand();
            bool expanded = replayControls || replayDialog != ReplayDialog.None;
            replayPanel = Hud.Node("Replay playback",root);
            replayPanel.TL(0,0,PlayerWidth,expanded ? PlayerHeight : 44);
            Hud.Plate(replayPanel,"md",tab:OzUi.AmberLo).raycastTarget = true;
            float footer = expanded ? 148 : 5;
            AnalysisHint(Button(replayPanel,expanded ? "Hide controls" : "Show controls",12,footer,151,ToggleReplayControls,height:34),
                "Collapse or expand the replay player.");
            AnalysisHint(Button(replayPanel,"To Library",169,footer,126,ExitReplayPlayback,height:34),
                "Stop playback and return to saved replays.");
            if (OpenZHud.I) OpenZHud.I.ShowReplayFactories(replayFactories && expanded);
            BuildReplayCommentNotification();
            BuildReplayOrders();
            replayMessage = Label(replayPanel,"",304,footer+8,396,14,OzUi.Amber);
            ClipReplayText(replayMessage);
            if (!replayControls && replayDialog == ReplayDialog.None) return;

            BuildReplayTransport();
            if (replayCharts) BuildReplayCharts();
            if (replayDialog == ReplayDialog.Notes) BuildReplayNotes();
            else if (replayDialog != ReplayDialog.None) BuildReplayDialog();
        }

        void BuildReplayTransport()
        {
            var panel = replayPanel;
            var grip = Hud.Img(panel,"Drag player",Color.clear);
            grip.rectTransform.TL(0,0,PlayerWidth,34);
            grip.raycastTarget = true;
            AnalysisHint(grip.transform,"Drag the title bar to move the player.");
            var drag = grip.gameObject.AddComponent<EventTrigger>();
            var move = new EventTrigger.Entry { eventID = EventTriggerType.Drag };
            move.callback.AddListener(data =>
            {
                var e = (PointerEventData)data;
                if (e.button != PointerEventData.InputButton.Left) return;
                RectTransformUtility.ScreenPointToLocalPointInRectangle(root,e.position,e.pressEventCamera,out var now);
                RectTransformUtility.ScreenPointToLocalPointInRectangle(root,e.position-e.delta,e.pressEventCamera,out var before);
                var p = panel.anchoredPosition;
                replayPosition = new Vector2(p.x+now.x-before.x,-p.y-now.y+before.y);
                PositionReplayPanel(OpenZHud.I);
            });
            drag.triggers.Add(move);
            string title = replayViewer.Entry.Title;
            var heading = Label(panel, title, 15, 11, 370, 15, OzUi.Ink);
            Label(panel, "REC  " + replayViewer.Entry.Header.RecordingFps + " FPS", 392, 11, 114, 14, OzUi.Amber);
            ClipReplayText(heading);
            replayClock = Hud.Label(panel, "Replay time", "", 16, OzUi.Ink).At(698, 11, OzH.R, false, 184);
            grip.transform.SetAsLastSibling();
            replayTrack = BuildReplayTrack(panel, 15, 36, 682, 27, 0);
            Hint(replayTrack.transform, "Click or drag to jump in time. Orange markers are bookmarks and light markers are comments.");

            var play = Control("", 15, 50, replayViewer.TogglePlay, "Play or pause the recording.", true, !FindReplayStatus);
            play.name = "Play or pause";
            replayPlayIconPlaying = replayViewer.Playing;
            replayPlayIcon = Hud.Icon(play, "Playback icon", replayPlayIconPlaying ? "pause" : "play",
                14.5f, 6.5f, ReplayIconSize, OzUi.GM950);
            Control("PREV NOTE", 305, 104, () => JumpReplayNote(false), "Jump to the previous bookmark or comment.");
            Control("NEXT NOTE", 415, 104, () => JumpReplayNote(true), "Jump to the next bookmark or comment.");
            Control("NOTES", 525, 172, () => OpenReplayDialog(ReplayDialog.Notes), "List, edit or delete bookmarks and comments.");
            Control("ADD BOOKMARK", 12, 138, () => OpenReplayDialog(ReplayDialog.Bookmark), "Mark this moment so you can jump back to it.");
            Control("ADD COMMENT", 156, 128, () => OpenReplayDialog(ReplayDialog.Comment), "Attach text that can appear as a notification during playback.");
            Control("PREV SEG.", 290, 99, () => replayViewer.AdjacentSegment(false), "Jump to the previous recorded segment.");
            Control("NEXT SEG.", 395, 99, () => replayViewer.AdjacentSegment(true), "Jump to the next recorded segment.");
            Control("STATS", 500, 70, () => { replayCharts = !replayCharts; dirty = true; }, "Show or hide the territories and unit counts.", replayCharts);
            Control("Constructions",576,124,ToggleReplayFactories,"Show the fort and factory queue above the player.",replayFactories);
            Hint(BuildReplaySpeedSlider(panel), "Choose -2x to 8x. Negative speeds play backward.");

            RectTransform Control(string caption, float x, float width, Action action, string help, bool primary = false, bool enabled = true)
            {
                float y = caption is "ADD BOOKMARK" or "ADD COMMENT" or "PREV SEG." or "NEXT SEG." or "STATS" or "Constructions" ? 109 : 70;
                var button = Button(panel, caption, x, y, width, action, primary, enabled, height: 34);
                Hint(button, help);
                return button;
            }

            void Hint(Transform control, string help)
            {
                var hover = control.gameObject.AddComponent<ReplayPointerHover>();
                hover.Changed = over =>
                {
                    if (over) heading.Set(help);
                    else if (heading.text == help) heading.Set(title);
                };
            }
        }

        RectTransform BuildReplaySpeedSlider(RectTransform panel)
        {
            Label(panel, "SPEED", 74, 80, 57, 13, OzUi.Muted);
            var sliderRoot = Hud.Node("Replay speed", panel);
            sliderRoot.TL(132, 70, 101, 34);
            var target = Hud.Img(sliderRoot, "Speed slider hit area", Color.clear);
            target.rectTransform.Fill();
            target.raycastTarget = true;
            Hud.Img(sliderRoot, "Speed track", OzUi.GM600).rectTransform.TL(6, 15, 89, 4);
            var travel = Hud.Node("Speed handle travel", sliderRoot);
            travel.Fill(6, 0, 6, 0);
            var handle = Hud.Img(travel, "Speed handle", OzUi.Amber);
            handle.rectTransform.sizeDelta = new Vector2(12, -16);
            var slider = sliderRoot.gameObject.AddComponent<Slider>();
            slider.targetGraphic = handle;
            slider.handleRect = handle.rectTransform;
            slider.wholeNumbers = true;
            slider.maxValue = ReplayPlayback.Speeds.Length - 1;
            slider.SetValueWithoutNotify(Array.IndexOf(ReplayPlayback.Speeds, replayViewer.Speed));
            var rate = Label(panel, ReplayRateLabel(), 241, 79, 48, 15, OzUi.Ink);
            slider.onValueChanged.AddListener(index =>
            {
                replayViewer.Speed = ReplayPlayback.Speeds[(int)index];
                rate.Set(ReplayRateLabel());
            });
            return sliderRoot;
        }

        string ReplayRateLabel() => ReplayPlayback.RateLabel(replayViewer.Speed);

        void BuildReplayOrders()
        {
            var panel = Panel("RECORDED ORDERS", 1506, 181, 386, 124);
            replayOrders = Hud.Label(panel, "Orders", "", 15, OzUi.Ink).Body(24, 48, 338);
            replayOrders.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, 68);
            panel.gameObject.SetActive(false);
        }

        void UpdateReplayOrders(PlayerInput input)
        {
            var selection = input && input.InspectingReplayUnits && !replayViewer.InGap ? input.DisplaySelection : null;
            bool visible = selection?.Count > 0 && replayDialog == ReplayDialog.None;
            replayOrders.rectTransform.parent.gameObject.SetActiveFast(visible);
            if (!visible) return;
            var rows = selection.Take(3).Select(unit =>
            {
                string orders = string.Join(", ", unit.Waypoints.Take(3).Select(order => ReplayOrderName(order.mode)));
                if (unit.Waypoints.Count > 3) orders += ", ...";
                if (orders.Length == 0) orders = unit.Patrolling ? "Patrol" : "No queued order";
                return UnitInfo.Name(unit.Type) + " #" + unit.Id + ": " + orders;
            });
            string summary = string.Join("\n", rows);
            if (selection.Count > 3) summary += "\n+" + (selection.Count - 3) + " more selected";
            replayOrders.Set(summary);
        }

        static string ReplayOrderName(WpMode mode) => mode switch
        {
            WpMode.ForceMove => "Force move",
            WpMode.CraneRepair => "Repair structure",
            WpMode.UnitRepair => "Go for repairs",
            WpMode.Agro => "Attack move",
            WpMode.EnterFort => "Enter fort",
            WpMode.PickupGrenades => "Pick up grenades",
            _ => mode.ToString()
        };

        void BuildReplayCommentNotification()
        {
            replayCommentNotification = Hud.Node("Replay note notification", root);
            replayCommentNotification.TL(430, 181, 1060, 124);
            Hud.Plate(replayCommentNotification, "lg", tab: OzUi.AmberLo);
            replayCommentTitle = Label(replayCommentNotification, "", 24, 20, 600, 20, OzUi.Amber);
            replayCommentTime = Hud.Label(replayCommentNotification, "Comment time", "", 16, OzUi.Muted)
                .At(1036, 22, OzH.R, false, 120);
            replayComment = Hud.Label(replayCommentNotification, "Comment", "", 18, OzUi.Ink)
                .Body(24, 49, 1012);
            replayComment.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, 67);
            foreach (var graphic in replayCommentNotification.GetComponentsInChildren<Graphic>())
                graphic.raycastTarget = false;
            if (replayComment.graphic is TMPro.TMP_Text tmp)
            {
                tmp.richText = false;
                tmp.overflowMode = TMPro.TextOverflowModes.Ellipsis;
            }
            if (replayComment.graphic is Text legacy)
            {
                legacy.supportRichText = false;
                legacy.verticalOverflow = VerticalWrapMode.Truncate;
            }
            replayCommentNotification.gameObject.SetActive(false);
        }

        void BuildReplayGhostBand()
        {
            BuildGhostBand(overlayRoot, "REPLAY", OzUi.Amber);
            replayPvPAnchor = Hud.Node("PvP beneath replay wordmark", ghostBand);
            replayPvPAnchor.TL(20, 38, 66, 30);
            ghostStatus.FontSize = 16;
            ghostStatus.color = OzUi.Ink;
            ClipReplayText(ghostStatus);
            int recorder = replayViewer.Entry.Header.Seat;
            bool multiplayer = replayViewer.Entry.Header.Mode == ReplayMode.Multiplayer;
            for (int seat = 1; seat <= 8; seat++)
            {
                int target = seat;
                bool recorded = replayViewer.HasSeat(target);
                bool participant = multiplayer && replayStatistics?.Teams[seat] == true;
                if (!recorded && !participant) continue;
                var button = GhostButton(seat.ToString(), recorded ? $"Follow {TeamColors.Name((Team)seat)}" : TeamColors.Name((Team)seat),
                    OzUi.Mark((Team)seat), recorded && replayViewer.Following && replayViewer.FollowedSeat == seat,
                    () => { replayViewer.FollowSeat(target); ResetReplayFollowInput(); }, true);
                button.GetComponent<Button>().interactable = recorded;
                AnalysisHint(button,!recorded ? "This team has no recorded camera." :
                    "Follow " + TeamColors.Name((Team)target) + (target == recorder ? ", the player who recorded this match." : "'s recorded camera."));
                ghostSeatButtons.Add(button);
            }
            ghostFreeButton = GhostButton("FREE CAM", "Free camera", OzUi.Amber,
                !replayViewer.Following, () => SetReplayFollow(false));
            AnalysisHint(ghostFreeButton,"Control the camera with the usual game controls. Press F to toggle player view.");
            BuildGhostCursor();
        }

        void SetReplayFollow(bool follow)
        {
            replayViewer.SetFollow(follow);
            ResetReplayFollowInput();
        }

        void ResetReplayFollowInput()
        {
            var input = OpenZHud.I ? OpenZHud.I.input : null;
            if (input) input.ResetReplayInspection();
            dirty = true;
        }

        void ToggleReplayControls()
        {
            replayDialog = ReplayDialog.None;
            replayControls = !replayControls;
            dirty = true;
        }

        void JumpReplayNote(bool next)
        {
            long tick = replayViewer.Tick;
            var notes = replayViewer.Entry.Details.notes.OrderBy(note => note.tick).ToArray();
            int selected = Array.IndexOf(notes, replayViewer.SelectedNote);
            int index = selected >= 0 ? selected + (next ? 1 : -1) :
                next ? Array.FindIndex(notes, note => note.tick >= tick) : Array.FindLastIndex(notes, note => note.tick <= tick);
            if (index >= 0 && index < notes.Length) replayViewer.SeekNote(notes[index]);
        }

        void BuildReplayCharts()
        {
            var panel = Panel("MATCH STATISTICS", 82, 311, 1756, 429);
            Button(panel, "FILTER TEAMS", 1550, 13, 179, () => { replayFilter = !replayFilter; dirty = true; }, replayFilter, height: 38);
            replayChartValues = Label(panel, "", 269, 22, 1260, 15, OzUi.Ink);
            if (replayStatistics == null)
            {
                Label(panel, "Loading recorded statistics...", 37, 82, 800, 18, OzUi.Muted);
                return;
            }

            Label(panel, "TERRITORIES HELD", 25, 63, 330, 16, OzUi.Muted);
            replayTerritories = BuildReplayTrack(panel, 25, 88, 1706, 132, 1);
            Label(panel, "UNITS IN PLAY", 25, 238, 330, 16, OzUi.Muted);
            replayUnits = BuildReplayTrack(panel, 25, 261, 1706, 132, 2);
            if (replayFilter)
            {
                var filter = Panel("SHOW TEAMS", 1505, 367, 311, 60 + 44 * replayStatistics.Teams.Count(team => team));
                for (int i = 1, row = 0; i <= 8; i++)
                {
                    if (!replayStatistics.Teams[i]) continue;
                    int team = i;
                    Button(filter, TeamColors.Name((Team)team), 20, 54 + row++ * 44, 271,
                        () => { replayTeams[team] = !replayTeams[team]; dirty = true; }, replayTeams[team], height: 37);
                }
            }
        }

        ReplayTrackGraphic BuildReplayTrack(Transform parent, float x, float y, float width, float height, int metric)
        {
            var rect = Hud.Node(metric == 0 ? "Replay timeline" : "Replay chart", parent);
            rect.TL(x, y, width, height);
            var track = rect.gameObject.AddComponent<ReplayTrackGraphic>();
            track.Bind(replayViewer, replayStatistics, replayTeams, metric);
            if (metric != 0) AnalysisHint(rect,"Click or drag on this chart to seek to that moment.");
            return track;
        }

        void BuildReplayNotes()
        {
            var notes = replayViewer.Entry.Details.notes.OrderBy(note => note.tick).ToArray();
            var panel = Panel("BOOKMARKS & COMMENTS", 391, 177, 1138, 553);
            Button(panel, replayViewer.ShowComments ? "HIDE COMMENTS" : "SHOW COMMENTS", 455, 12, 198,
                () => { replayViewer.ShowComments = !replayViewer.ShowComments; dirty = true; }, height: 39);
            Button(panel, replayViewer.PauseAtComments ? "PAUSE AT NOTES ON" : "PAUSE AT NOTES OFF", 665, 12, 246,
                () => { replayViewer.PauseAtComments = !replayViewer.PauseAtComments; dirty = true; }, height: 39);
            Button(panel, "CLOSE", 922, 12, 190, () => { replayDialog = ReplayDialog.None; dirty = true; }, height: 39);
            if (notes.Length == 0) Label(panel, "No bookmarks or comments.", 35, 91, 920, 20, OzUi.Muted);
            var list = Scroll(panel, 25, 66, 1088, 465, false, Mathf.Max(465, notes.Length * 54));
            for (int i = 0; i < notes.Length; i++)
            {
                var note = notes[i];
                int y = i * 54;
                Button(list, ReplayPlayback.Clock(note.tick), 4, y, 108, () =>
                {
                    replayViewer.SeekNote(note);
                    replayDialog = ReplayDialog.None;
                    dirty = true;
                }, height: 44);
                bool recorded = replayViewer.Timeline.Archive.Locate(note.tick, out _, out _);
                Label(list, note.comment ? "COMMENT" : "BOOKMARK", 129, y + 10, 123, 14, OzUi.Muted);
                string preview = (note.text ?? "").Replace('\r', ' ').Replace('\n', ' ');
                ClipReplayText(Label(list, recorded ? preview : "Scene unavailable: " + preview, 252, y + 9, 545, 16, OzUi.Ink));
                Button(list, "EDIT", 813, y, 111, () => OpenReplayDialog(note.comment ? ReplayDialog.Comment : ReplayDialog.Bookmark, note.text, note), height: 44);
                Button(list, "DELETE", 945, y, 133, () =>
                {
                    var entry = replayViewer.Entry;
                    entry.Details.notes.Remove(note);
                    try { ReplayLibrary.Save(entry); }
                    catch (Exception ex) when (ReplayLibrary.IsFileError(ex)) { entry.Details.notes.Add(note); replayStatus = ex.Message; }
                    dirty = true;
                }, height: 44);
            }
        }

        void TickReplayViewer()
        {
            if (!replayViewer) return;
            if (replayDialog == ReplayDialog.None && !FindReplayStatus && OzBindings.Pressed(OzAction.FactoryList))
                ToggleReplayFactories();
            if (replayDialog == ReplayDialog.None && replayViewer.HasPerspective && Keyboard.current is { } keyboard)
            {
                bool panning = OzBindings.Pressed(OzAction.ScrollLeft) || OzBindings.Pressed(OzAction.ScrollRight) ||
                    OzBindings.Pressed(OzAction.ScrollUp) || OzBindings.Pressed(OzAction.ScrollDown);
                if (!panning)
                {
                    if (keyboard.fKey.wasPressedThisFrame) SetReplayFollow(!replayViewer.Following);
                    else if (keyboard.rKey.wasPressedThisFrame || keyboard.qKey.wasPressedThisFrame || keyboard.eKey.wasPressedThisFrame)
                        SetReplayFollow(true);
                }
            }
            if (replayStatsTask?.IsCompleted == true)
            {
                if (replayStatsTask.IsCompletedSuccessfully)
                {
                    replayStatistics = replayStatsTask.Result;
                    replayViewer.GuestSeats = replayStatistics.GuestSeats;
                    replayViewer.LocalPerspectives = replayStatistics.LocalPerspectives;
                    var entry = replayViewer.Entry;
                    if (!entry.Details.resultsAdded)
                    {
                        entry.Details.notes.AddRange(replayStatistics.Results.Take(1000 - entry.Details.notes.Count));
                        entry.Details.resultsAdded = true;
                        try { ReplayLibrary.Save(entry); }
                        catch (Exception ex) when (ReplayLibrary.IsFileError(ex)) { replayStatus = ex.Message; }
                    }
                }
                else replayStatus = replayStatsTask.Exception?.GetBaseException().Message ?? "Statistics unavailable.";
                replayStatsTask = null;
                dirty = true;
            }
            if (!FindReplayStatus && replayDialog == ReplayDialog.None && Keyboard.current?.spaceKey.wasPressedThisFrame == true)
            {
                var events = EventSystem.current;
                var selected = events ? events.currentSelectedGameObject : null;
                if (!selected || !selected.TryGetComponent<Button>(out _)) replayViewer.TogglePlay();
            }
        }

        void UpdateReplayLabels()
        {
            if (!replayViewer || !replayCommentNotification) return;
            PositionReplayPanel(OpenZHud.I);
            long tick = replayViewer.Tick;
            if (replayPlayIcon && replayPlayIconPlaying != replayViewer.Playing)
            {
                replayPlayIconPlaying = replayViewer.Playing;
                Hud.SetIcon(replayPlayIcon, replayPlayIconPlaying ? "pause" : "play", ReplayIconSize);
            }
            replayClock?.Set($"{ReplayPlayback.Clock(tick)} / {ReplayPlayback.Clock(replayViewer.Timeline.EndTick)}");
            replayMessage?.Set(replayViewer.Status ?? replayStatus);
            ReplayNote note = replayViewer.SelectedNote;
            if (note != null && !replayViewer.Entry.Details.notes.Contains(note)) note = null;
            if (note == null && !replayViewer.InGap && replayViewer.ShowComments)
                foreach (var comment in replayViewer.Entry.Details.notes)
                    if (comment.comment && comment.tick <= tick && tick - comment.tick < 500 &&
                        (note == null || comment.tick >= note.tick) && replayViewer.Timeline.Archive.Locate(comment.tick, out _, out _))
                        note = comment;
            replayCommentNotification.gameObject.SetActiveFast(note != null && replayDialog == ReplayDialog.None);
            if (note != null)
            {
                replayCommentTitle.Set(note.comment ? "REPLAY COMMENT" : "REPLAY BOOKMARK");
                replayCommentTime.Set(ReplayPlayback.Clock(note.tick));
                replayComment.Set(note.text);
            }
            var hud = OpenZHud.I;
            UpdateReplayOrders(hud ? hud.input : null);
            if (ghostBand && hud && hud.GhostScorePanel)
            {
                ghostBand.gameObject.SetActiveFast(hud.hudVisible);
                int seat = replayViewer.FollowedSeat;
                ghostStatus.Set(!replayViewer.Following ? "Free camera" :
                    replayViewer.InGap ? "No recorded view" :
                    $"Following {TeamColors.Name((Team)seat)}" + (seat == replayViewer.Entry.Header.Seat ? " (recorder)" : ""));
                if (hud.hudVisible) LayoutGhostBand(hud);
                bool inspecting = hud.input && hud.input.InspectingReplayUnits;
                UpdateGhostCursor(hud.hudVisible && !inspecting ? replayViewer.Perspective : null);
            }
            var sample = replayViewer.InGap ? null : replayStatistics?.At(tick);
            if (replayChartValues != null)
                replayChartValues.Set(sample == null ? "" : string.Join("  |  ", Enumerable.Range(1, 8)
                    .Where(team => replayStatistics.Teams[team] && replayTeams[team])
                    .Select(team => $"{TeamColors.Name((Team)team)}: {sample.Territories[team]} territories, {sample.Units[team]} units")));
            if (replayTrack) replayTrack.Refresh();
            if (replayTerritories) replayTerritories.Refresh();
            if (replayUnits) replayUnits.Refresh();
        }
    }

    internal sealed class ReplayTrackGraphic : MaskableGraphic, IPointerDownHandler, IDragHandler
    {
        ReplayPlayback viewer;
        Action<float> analysisSeek;
        long analysisEnd;
        RectTransform analysisCursor;

        internal void BindAnalysis(ReplayStatistics data, bool[] selected, int field, long end, Action<float> seek)
        {
            statistics = data;
            teams = selected;
            metric = field;
            analysisEnd = end;
            analysisSeek = seek;
            analysisCursor = Hud.Img(transform, "Replay position", OzUi.Ink).rectTransform;
            analysisCursor.TL(0, 0, 2, rectTransform.rect.height);
            raycastTarget = true;
        }

        internal void SetAnalysisTime(long time)
        {
            // Move just the cursor, keeping the sampled curves cached during playback.
            float x = rectTransform.rect.width * (float)(time / (double)Math.Max(1L, analysisEnd));
            analysisCursor.anchoredPosition = new Vector2(x - 1, 0);
        }
        ReplayStatistics statistics;
        bool[] teams;
        int metric, lastNotes = -1;
        long lastTick = -1;
        static readonly Color32 Backing = new Color32(23, 24, 21, 249);
        static readonly Color32 Recorded = new Color32(157, 83, 34, 255);
        static readonly Color32 Unrecorded = new Color32(53, 49, 42, 255);

        internal void Bind(ReplayPlayback replay, ReplayStatistics data, bool[] selected, int field)
        {
            viewer = replay; statistics = data; teams = selected; metric = field;
            raycastTarget = true;
        }

        internal void Refresh()
        {
            if (viewer.Tick == lastTick && viewer.Entry.Details.notes.Count == lastNotes) return;
            lastTick = viewer.Tick;
            lastNotes = viewer.Entry.Details.notes.Count;
            SetVerticesDirty();
        }

        public void OnPointerDown(PointerEventData e) => Scrub(e);
        public void OnDrag(PointerEventData e) => Scrub(e);

        void Scrub(PointerEventData e)
        {
            if ((!viewer && analysisSeek == null) || e.button != PointerEventData.InputButton.Left) return;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(rectTransform, e.position, e.pressEventCamera, out var local)) return;
            var rect = rectTransform.rect;
            if (analysisSeek != null) { analysisSeek(Mathf.InverseLerp(rect.xMin,rect.xMax,local.x)); return; }
            viewer.Pause();
            viewer.Seek((long)Math.Round(Mathf.Clamp01((local.x - rect.xMin) / rect.width) * viewer.Timeline.EndTick));
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            if (!viewer && analysisSeek == null) return;
            Rect rect = rectTransform.rect;
            var timeline = viewer ? viewer.Timeline : null;
            long chartEnd = viewer ? timeline.EndTick : analysisEnd;
            float X(long tick) => rect.xMin + rect.width * (float)(tick / (double)Math.Max(1L, chartEnd));
            Quad(mesh, rect.xMin, rect.yMin, rect.xMax, rect.yMax, Backing);
            if (metric == 0)
            {
                Quad(mesh, rect.xMin, rect.yMin + 10, rect.xMax, rect.yMax - 10, Unrecorded);
                for (float x = rect.xMin + 4; x < rect.xMax; x += 10)
                    Quad(mesh, x, rect.yMin + 10, Math.Min(x + 2, rect.xMax), rect.yMax - 10, Backing);
                foreach (var segment in timeline.Segments)
                {
                    float start = X(timeline.Archive.Blocks[segment.First].Tick), end = X(timeline.Archive.Blocks[segment.Last].Tick);
                    Quad(mesh, start, rect.yMin + 10, Math.Min(rect.xMax, Math.Max(start + 2, end)), rect.yMax - 10, Recorded);
                }
                foreach (var note in viewer.Entry.Details.notes)
                    Quad(mesh, X(note.tick) - 1, rect.yMin + 3, X(note.tick) + 2, rect.yMax - 3, note.comment ? (Color32)OzUi.Ink : (Color32)OzUi.Amber);
            }
            else if (statistics != null)
            {
                int Count(ReplayStatistics.Sample sample, int team) => metric switch
                {
                    1 => sample.Territories[team],
                    3 => sample.Military[team],
                    _ => sample.Units[team]
                };
                int max = 1;
                foreach (var sample in statistics.Samples)
                    for (int team = 1; team <= 8; team++) max = Math.Max(max, Count(sample, team));
                float Y(int count) => rect.yMin + 5 + count * (rect.height - 10) / max;
                for (int line = 1; line <= 4; line++)
                {
                    float y = rect.yMin + rect.height * line / 5;
                    Quad(mesh, rect.xMin, y, rect.xMax, y + 1, Unrecorded);
                }
                ReplayStatistics.Sample previous = null;
                foreach (var sample in statistics.Samples)
                {
                    if (previous != null && !sample.BeginsSegment)
                        for (int team = 1; team <= 8; team++)
                        {
                            if (!teams[team] || !statistics.Teams[team]) continue;
                            float x = X(sample.Tick), y0 = Y(Count(previous, team)), y1 = Y(Count(sample, team));
                            Color32 color = viewer ? (Color32)OzUi.TeamText((Team)team) : AnalysisMap.Team(team);
                            Quad(mesh, X(previous.Tick), y0 - 1, x, y0 + 1, color);
                            if (y0 != y1) Quad(mesh, x - 1, Math.Min(y0, y1), x + 1, Math.Max(y0, y1), color);
                        }
                    previous = sample;
                }
            }
            if (!viewer) return;
            float playhead = X(viewer.Tick);
            Quad(mesh, playhead - 1, rect.yMin, playhead + 1, rect.yMax, OzUi.Ink);
        }

        static void Quad(VertexHelper mesh, float x0, float y0, float x1, float y1, Color32 color)
        {
            if (mesh.currentVertCount > 64996) return;
            int first = mesh.currentVertCount;
            mesh.AddVert(new Vector3(x0, y0, 0), color, Vector2.zero);
            mesh.AddVert(new Vector3(x0, y1, 0), color, Vector2.zero);
            mesh.AddVert(new Vector3(x1, y1, 0), color, Vector2.zero);
            mesh.AddVert(new Vector3(x1, y0, 0), color, Vector2.zero);
            mesh.AddTriangle(first, first + 1, first + 2);
            mesh.AddTriangle(first, first + 2, first + 3);
        }
    }
}

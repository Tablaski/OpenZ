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
        bool replayControls, replayCharts, replayFilter;
        readonly bool[] replayTeams = Enumerable.Repeat(true, 9).ToArray();
        ReplayStatistics replayStatistics;
        Task<ReplayStatistics> replayStatsTask;
        CancellationTokenSource replayStatsCancel;
        OzText replayPlayLabel, replayClock, replayCommentTime, replayComment, replayMessage, replayChartValues;
        RectTransform replayCommentNotification;
        ReplayTrackGraphic replayTrack, replayTerritories, replayUnits;

        internal bool ReplayAllowsCameraInput => page == Page.ReplayViewer && replayDialog == ReplayDialog.None;

        internal void ShowReplayPlayback()
        {
            replayViewer = ZGame.I.Replay;
            replayDialog = ReplayDialog.None;
            replayControls = true;
            replayCharts = replayFilter = false;
            replayStatus = "";
            replayStatistics = null;
            Array.Fill(replayTeams, true);
            replayStatsCancel?.Cancel();
            replayStatsCancel?.Dispose();
            replayStatsCancel = new CancellationTokenSource();
            var token = replayStatsCancel.Token;
            var entry = replayViewer.Entry;
            replayStatsTask = Task.Run(() => ReplayStatistics.Read(entry, token), token);
            page = Page.ReplayViewer;
            dirty = true;
        }

        void ExitReplayPlayback()
        {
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
            replayPlayLabel = replayClock = replayMessage = replayChartValues = null;
            replayTrack = replayTerritories = replayUnits = null;
            if (!replayViewer) return;
            BuildReplayGhostBand();
            Button(root, replayControls ? "HIDE CONTROLS" : "SHOW CONTROLS", 735, 1008, 221, ToggleReplayControls, height: 42);
            Button(root, "EXIT REPLAY", 967, 1008, 204, ExitReplayPlayback, height: 42);
            BuildReplayCommentNotification();
            replayMessage = Label(root, "", 500, 1054, 910, 16, OzUi.Amber);
            if (!replayControls && replayDialog == ReplayDialog.None)
            {
                UpdateReplayLabels();
                return;
            }

            var panel = Panel("REPLAY", 82, 755, 1756, 236);
            ClipReplayText(Label(panel, replayViewer.Entry.Title, 140, 21, 960, 19, OzUi.Ink));
            replayClock = Label(panel, "", 1452, 22, 267, 19, OzUi.Ink);
            replayTrack = BuildReplayTrack(panel, 25, 68, 1706, 45, 0);
            var play = Button(panel, "", 25, 129, 128, replayViewer.TogglePlay, true, height: 41);
            replayPlayLabel = Label(play, "", 13, 11, 104, 16, OzUi.Ink);
            replayPlayLabel.graphic.raycastTarget = false;
            Button(panel, "PREV MARKER", 164, 129, 166, () => JumpReplayNote(false), height: 41);
            Button(panel, "NEXT MARKER", 341, 129, 166, () => JumpReplayNote(true), height: 41);
            Button(panel, "PREV SEGMENT", 518, 129, 177, () => replayViewer.AdjacentSegment(false), height: 41);
            Button(panel, "NEXT SEGMENT", 706, 129, 177, () => replayViewer.AdjacentSegment(true), height: 41);
            Button(panel, "ADD BOOKMARK", 895, 129, 186, () => OpenReplayDialog(ReplayDialog.Bookmark), height: 41);
            Button(panel, "ADD COMMENT", 1093, 129, 186, () => OpenReplayDialog(ReplayDialog.Comment), height: 41);
            Button(panel, "BOOKMARKS & COMMENTS", 1291, 129, 296, () => OpenReplayDialog(ReplayDialog.Notes), height: 41);
            Button(panel, "STATS", 1598, 129, 131, () => { replayCharts = !replayCharts; dirty = true; }, replayCharts, height: 41);
            Button(panel, replayViewer.ShowComments ? "HIDE COMMENTS" : "SHOW COMMENTS", 1393, 182, 168,
                () => { replayViewer.ShowComments = !replayViewer.ShowComments; dirty = true; }, replayViewer.ShowComments, height: 40);
            Button(panel, "PAUSE AT NOTES", 1572, 182, 157,
                () => { replayViewer.PauseAtComments = !replayViewer.PauseAtComments; dirty = true; }, replayViewer.PauseAtComments, height: 40);
            if (replayCharts) BuildReplayCharts();
            if (replayDialog == ReplayDialog.Notes) BuildReplayNotes();
            else if (replayDialog != ReplayDialog.None) BuildReplayDialog();
            UpdateReplayLabels();
        }

        void BuildReplayCommentNotification()
        {
            replayCommentNotification = Panel("REPLAY COMMENT", 430, 181, 1060, 124);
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
            BuildGhostBand(overlayRoot, "REPLAY");
            if (replayViewer.Entry.Header.Mode != ReplayMode.Multiplayer)
                Label(ghostBand, "BOTS HAVE NO POV", 14, 33, 190, 12, OzUi.Muted).graphic.raycastTarget = false;
            else if (!replayViewer.Entry.HasPerspective)
                Label(ghostBand, "NO RECORDED POV", 14, 33, 190, 12, OzUi.Muted).graphic.raycastTarget = false;
            if (replayViewer.Entry.HasPerspective)
            {
                int seat = replayViewer.Entry.Header.Seat;
                ghostSeatButtons.Add(GhostButton(seat.ToString(), "Follow recorder", OzUi.Mark((Team)seat),
                    replayViewer.Following, () => SetReplayFollow(true), true));
            }
            ghostFreeButton = GhostButton("FREE CAM", "Free camera", OzForkOptions.Accent,
                !replayViewer.Following, () => SetReplayFollow(false));
            BuildGhostCursor();
        }

        void SetReplayFollow(bool follow)
        {
            replayViewer.SetFollow(follow);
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
            var notes = replayViewer.Entry.Details.notes;
            var note = next ? notes.Where(entry => entry.tick > tick).OrderBy(entry => entry.tick).FirstOrDefault() :
                notes.Where(entry => entry.tick < tick).OrderByDescending(entry => entry.tick).FirstOrDefault();
            if (note == null) return;
            replayViewer.Pause();
            replayViewer.Seek(note.tick);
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
            return track;
        }

        void BuildReplayNotes()
        {
            var notes = replayViewer.Entry.Details.notes.OrderBy(note => note.tick).ToArray();
            var panel = Panel("BOOKMARKS & COMMENTS", 391, 177, 1138, 553);
            Button(panel, "CLOSE", 922, 12, 190, () => { replayDialog = ReplayDialog.None; dirty = true; }, height: 39);
            if (notes.Length == 0) Label(panel, "No bookmarks or comments.", 35, 91, 920, 20, OzUi.Muted);
            var list = Scroll(panel, 25, 66, 1088, 465, false, Mathf.Max(465, notes.Length * 54));
            for (int i = 0; i < notes.Length; i++)
            {
                var note = notes[i];
                int y = i * 54;
                Button(list, ReplayPlayback.Clock(note.tick), 4, y, 108, () => replayViewer.Seek(note.tick), height: 44);
                bool recorded = replayViewer.Timeline.Archive.Locate(note.tick, out _, out _);
                Label(list, note.comment ? "COMMENT" : "BOOKMARK", 129, y + 10, 123, 14, OzUi.Muted);
                ClipReplayText(Label(list, recorded ? note.text : "Scene unavailable: " + note.text, 252, y + 9, 545, 16, OzUi.Ink));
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
            if (replayDialog == ReplayDialog.None && replayViewer.Entry.HasPerspective && Keyboard.current is { } keyboard)
            {
                if (keyboard.fKey.wasPressedThisFrame) SetReplayFollow(!replayViewer.Following);
                else if (keyboard.rKey.wasPressedThisFrame || keyboard.qKey.wasPressedThisFrame || keyboard.eKey.wasPressedThisFrame)
                    SetReplayFollow(true);
            }
            if (replayStatsTask?.IsCompleted == true)
            {
                if (replayStatsTask.IsCompletedSuccessfully)
                {
                    replayStatistics = replayStatsTask.Result;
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
            if (replayDialog == ReplayDialog.None && Keyboard.current?.spaceKey.wasPressedThisFrame == true &&
                !(EventSystem.current && EventSystem.current.currentSelectedGameObject?.GetComponent<Button>()))
                replayViewer.TogglePlay();
            UpdateReplayLabels();
        }

        void UpdateReplayLabels()
        {
            if (!replayViewer) return;
            long tick = replayViewer.Tick;
            replayPlayLabel?.Set(replayViewer.Playing ? "PAUSE" : "PLAY");
            replayClock?.Set($"{ReplayPlayback.Clock(tick)} / {ReplayPlayback.Clock(replayViewer.Timeline.EndTick)}");
            replayMessage?.Set(replayViewer.Status ?? replayStatus);
            var comment = !replayViewer.InGap && replayViewer.ShowComments && replayDialog == ReplayDialog.None
                ? replayViewer.Entry.Details.notes.LastOrDefault(note => note.comment && note.tick <= tick && tick - note.tick < 500 &&
                    replayViewer.Timeline.Archive.Locate(note.tick, out _, out _)) : null;
            replayCommentNotification.gameObject.SetActiveFast(comment != null);
            if (comment != null)
            {
                replayCommentTime.Set(ReplayPlayback.Clock(comment.tick));
                replayComment.Set(comment.text);
            }
            var hud = OpenZHud.I;
            if (ghostBand && hud && hud.GhostScorePanel)
            {
                ghostBand.gameObject.SetActiveFast(hud.hudVisible);
                ghostStatus.Set(replayViewer.Following ? "FOLLOWING RECORDER" :
                    replayViewer.Entry.HasPerspective ? "FREE CAMERA" : "FREE CAM ONLY");
                if (hud.hudVisible) LayoutGhostBand(hud);
                UpdateGhostCursor(hud.hudVisible ? replayViewer.Perspective : null);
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
            if (!viewer || e.button != PointerEventData.InputButton.Left) return;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(rectTransform, e.position, e.pressEventCamera, out var local)) return;
            var rect = rectTransform.rect;
            viewer.Pause();
            viewer.Seek((long)Math.Round(Mathf.Clamp01((local.x - rect.xMin) / rect.width) * viewer.Timeline.EndTick));
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            if (!viewer) return;
            Rect rect = rectTransform.rect;
            var timeline = viewer.Timeline;
            float X(long tick) => rect.xMin + rect.width * (float)(tick / (double)Math.Max(1L, timeline.EndTick));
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
                    Quad(mesh, X(note.tick) - 1, rect.yMin + 6, X(note.tick) + 2, rect.yMax - 6, note.comment ? (Color32)OzUi.Ink : (Color32)OzUi.Amber);
            }
            else if (statistics != null)
            {
                int Count(ReplayStatistics.Sample sample, int team) => metric == 1 ? sample.Territories[team] : sample.Units[team];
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
                            Color32 color = OzUi.TeamText((Team)team);
                            Quad(mesh, X(previous.Tick), y0 - 1, x, y0 + 1, color);
                            if (y0 != y1) Quad(mesh, x - 1, Math.Min(y0, y1), x + 1, Math.Max(y0, y1), color);
                        }
                    previous = sample;
                }
            }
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

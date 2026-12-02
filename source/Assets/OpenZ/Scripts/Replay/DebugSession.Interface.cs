using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;

namespace OpenZ.Replay
{
    internal sealed partial class DebugSession
    {
        static readonly Color Ink = new Color(.90f, .86f, .76f);
        static readonly Color Orange = new Color(.86f, .46f, .19f);
        static readonly Color Violet = new Color32(213, 112, 255, 255);
        static readonly Color MarkColor = new Color(.90f, 1, .10f);
        static readonly Color RouteColor = new Color(.21f, .94f, 1);
        static readonly Color Panel = new Color(.08f, .08f, .075f, .98f);
        Vector2 panelScroll;
        GUIStyle heading, label, button, marker, textArea, textField, playbackLabel, hoverLabel;
        const string DescriptionField = "DebugDescription", DestinationField = "DebugDestination";
        float Scale => Mathf.Min(Mathf.Clamp(Screen.height / 850f, .65f, 1.65f),
            Mathf.Min(Screen.width / 440f, Screen.height / 640f));
        float Width => Screen.width / Scale;
        float Height => Screen.height / Scale;
        float SideWidth => Mathf.Clamp(Width * .25f, 268, 320);
        float SideBottom => ShowingCharts && Width < 780 ? Charts.y - 8 : Timeline.y - 8;
        Rect Side => new Rect(Width - SideWidth - 12, 55, SideWidth, Mathf.Clamp(SideBottom - 55, 195, 427));
        internal bool EditingText { get; private set; }

        internal bool OverPanel(Vector2 position)
        {
            var p = new Vector2(position.x, Screen.height - position.y) / Scale;
            return clip != null && (Side.Contains(p) || ControlsToggle.Contains(p) ||
                showControls && Timeline.Contains(p) || ShowingCharts && Charts.Contains(p)) || hud && hud.IsOverUi(position);
        }

        void OnGUI()
        {
            if (!game || world == null || capturingIncidentImage) return;
            var previous = GUI.matrix;
            var previousDepth = GUI.depth;
            GUI.matrix = Matrix4x4.Scale(new Vector3(Scale, Scale, 1));
            GUI.depth = -200;
            PrepareStyles();
            try
            {
                var runtime = Multiplayer.DuelRuntime.Active ? Multiplayer.DuelRuntime.I : null;
                if (clip != null && !pending)
                {
                    var frame = clip.At(selectedTick);
                    Battlefield(frame);
                    DrawPlayback();
                    ReportPanel(frame);
                    string focused = GUI.GetNameOfFocusedControl();
                    EditingText = focused == DescriptionField || focused == DestinationField;
                }
                else
                {
                    EditingText = false;
                    if (pending)
                    {
                        Notice("WAITING FOR DEBUG PAUSE");
                        if (HelpButton(new Rect(Width - 151, 73, 136, 24), "CANCEL REQUEST",
                            "Withdraw the request to pause the match for a debug report."))
                        {
                            runtime?.CancelPendingDebugPause();
                            Close(true);
                        }
                    }
                    else if (runtime?.DebugPaused == true)
                    {
                        var box = new Rect((Width - 360) / 2, 20, 360, 77);
                        DrawPanel(box);
                        GUI.Label(new Rect(box.x + 14, box.y + 7, 330, 23), "DEBUG PAUSE", heading);
                        string name = string.IsNullOrEmpty(runtime.DebugPauseName) ? "A player" : runtime.DebugPauseName;
                        GUI.Label(new Rect(box.x + 14, box.y + 33, 330, 20), name + " is filing a report.", label);
                        if (runtime.IsHost && runtime.CanRecoverDebugPause &&
                            HelpButton(new Rect(box.x + 226, box.y + 50, 121, 21), "RESUME MATCH",
                                "End the debug pause and let everyone continue playing.")) runtime.EndDebugPause();
                    }
                    else if (Time.unscaledTimeAsDouble < noticeUntil)
                    {
                        Notice(status);
                        if (savedPath != null && HelpButton(new Rect(Width - 151, 73, 136, 24), "OPEN FOLDER",
                            "Open the folder containing the saved report ZIP."))
                            OpenFolder(Path.GetDirectoryName(savedPath));
                    }
                    else if (armed)
                    {
                        Notice($"DEBUG ARMED   {Math.Min(30, (capture?.Length ?? 0) * Sim.ZConst.TICK):0.0} s",
                            "The number shows how much recent play is available. Press Tab twice or click Debug to review it.");
                    }
                }
                DrawHoverHelp();
            }
            finally { GUI.matrix = previous; GUI.depth = previousDepth; }
        }

        void PrepareStyles()
        {
            if (heading != null) return;
            heading = new GUIStyle(GUI.skin.label) { fontSize = 17, fontStyle = FontStyle.Bold, clipping = TextClipping.Clip };
            heading.normal.textColor = Ink;
            label = new GUIStyle(GUI.skin.label) { fontSize = 12, wordWrap = true };
            label.normal.textColor = Ink;
            playbackLabel = new GUIStyle(label) { wordWrap = false, clipping = TextClipping.Clip };
            hoverLabel = new GUIStyle(label) { padding = new RectOffset(8, 8, 6, 6) };
            button = new GUIStyle(GUI.skin.button) { fontSize = 11, fontStyle = FontStyle.Bold, clipping = TextClipping.Clip };
            marker = new GUIStyle(label) { fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, wordWrap = false };
            textArea = new GUIStyle(GUI.skin.textArea) { wordWrap = true, fontSize = 13 };
            textField = new GUIStyle(GUI.skin.textField) { fontSize = 12 };
        }

        void Notice(string text, string help = null)
        {
            var box = new Rect(Width - 235, 39, 223, 28);
            DrawPanel(box);
            GUI.Label(new Rect(box.x + 9, box.y + 4, box.width - 18, 20), new GUIContent(text, help), label);
        }

        bool HelpButton(Rect rect, string caption, string help) =>
            GUI.Button(rect, new GUIContent(caption, help), button);

        static void HelpArea(Rect rect, string help) =>
            GUI.Label(rect, new GUIContent("", help), GUIStyle.none);

        void DrawHoverHelp()
        {
            if (Event.current.type != EventType.Repaint || string.IsNullOrEmpty(GUI.tooltip)) return;
            var content = new GUIContent(GUI.tooltip);
            float width = Mathf.Clamp(hoverLabel.CalcSize(content).x, 135, 305);
            float height = hoverLabel.CalcHeight(content, width);
            var mouse = Event.current.mousePosition;
            float y = mouse.y + 18;
            if (y + height > Height - 8) y = mouse.y - height - 8;
            var box = new Rect(Mathf.Clamp(mouse.x + 12, 8, Width - width - 8), Mathf.Max(8, y), width, height);
            DrawReplayPanel(box);
            GUI.Label(box, content, hoverLabel);
        }

        void ReportPanel(DebugFrame frame)
        {
            var side = Side;
            DrawPanel(side);
            GUI.Label(new Rect(side.x + 12, side.y + 8, side.width - 24, 23), "DEBUG REPORT", heading);
            bool editable = saving == null;
            GUI.enabled = editable;
            GUILayout.BeginArea(new Rect(side.x + 12, side.y + 38, side.width - 24, side.height - 79));
            panelScroll = GUILayout.BeginScrollView(panelScroll);
            GUILayout.Label(new GUIContent("CATEGORY", "Select any categories that describe the issue. You can select more than one."), label);
            GUILayout.BeginHorizontal();
            Category("Pathfinding", "Report units taking a wrong route, getting stuck, or failing to reach a destination.");
            Category("Dodging", "Report a unit's reaction to incoming fire or an attempted dodge.");
            Category("Maps", "Report terrain, layout, or object placement problems on any map.");
            Category("Other", "Use for issues that do not fit the other categories.");
            GUILayout.EndHorizontal();
            bool modernAi = capture.HasModernAi || Multiplayer.DuelRuntime.Active && Multiplayer.DuelRuntime.I.DebugHasModernAi;
            bool aiMap = OzAiMapCatalog.Find(game.level) != null;
            bool generatedMap = Sim.OzPortfolioLibrary.Find(game.level) != null;
            if (modernAi || aiMap || generatedMap)
            {
                GUILayout.BeginHorizontal();
                if (modernAi) Category("AI 2026", "Report decisions or orders issued by an AI 2026 bot.");
                if (aiMap) Category("AI Maps", "Report an issue specific to the converted AI Maps version of this level.");
                if (generatedMap) Category("Random Generator", "Report a problem with the layout or placement produced by Map Generator.");
                GUILayout.EndHorizontal();
            }
            GUILayout.Space(5);
            const string descriptionHelp = "Describe what you did, what you expected, and what happened. Mention the units or locations involved.";
            GUILayout.Label(new GUIContent("WHAT HAPPENED?", descriptionHelp), label);
            GUI.SetNextControlName(DescriptionField);
            description = GUILayout.TextArea(description, 4000, textArea, GUILayout.Height(132));
            if (Event.current.type == EventType.Repaint && GUI.GetNameOfFocusedControl() != DescriptionField)
                HelpArea(GUILayoutUtility.GetLastRect(), descriptionHelp);
            GUILayout.Space(5);
            GUILayout.BeginHorizontal();
            ModeButton(Mode.Inspect);
            ModeButton(Mode.Units);
            ModeButton(Mode.Areas);
            GUILayout.EndHorizontal();
            var inspected = frame.objects.FirstOrDefault(unit => unit.id == selectedUnit && !unit.destroyed);
            if (mode == Mode.Inspect)
            {
                if (inspected == null) GUILayout.Label("Click a unit to inspect its order and route.", label);
                else
                {
                    GUILayout.Label($"{inspected.type.ToUpperInvariant()}   ID {inspected.id}   HP {inspected.hp}/{inspected.maxHp}", heading);
                    string target = inspected.target >= 0 ? $"  Target {inspected.target}" : "";
                    GUILayout.Label(inspected.order == null ? "Order and route unavailable in this perspective." :
                        $"Order: {inspected.order}{target}\nDestination: {inspected.goalX}, {inspected.goalY}\nPath status: {inspected.wait}   Replans: {inspected.replans}", label);
                    if (inspected.heldBy >= 0) GUILayout.Label($"Waiting for unit {inspected.heldBy}", label);
                    if (!string.IsNullOrEmpty(inspected.reason)) GUILayout.Label(inspected.reason, label);
                    if (GUILayout.Button(new GUIContent("ADD HIGHLIGHT", "Mark this unit from the current playback time."), button))
                        MarkUnit(inspected, false);
                }
            }
            else GUILayout.Label(mode == Mode.Units ? "Click a unit to add or remove a highlight at this time."
                : editArea > 0 ? $"Drag a new rectangle for #{editArea} at this time." : "Drag on the map to add an area.", label);
            if (marks.Count > 0)
            {
                GUILayout.Space(5);
                GUILayout.Label(new GUIContent("HIGHLIGHTS", "Select a timestamp to review when a unit or area was marked, changed, or removed."), label);
            }
            foreach (var group in marks.GroupBy(mark => mark.number))
            {
                var versions = group.OrderBy(mark => mark.tick).ToArray();
                var current = versions.LastOrDefault(mark => mark.tick <= selectedTick);
                var reference = current ?? versions[0];
                GUILayout.BeginHorizontal();
                GUILayout.Label($"#{group.Key}  {reference.label}", label);
                if (current != null && !current.removed)
                {
                    if (current.unit < 0 && GUILayout.Button(new GUIContent("EDIT HERE",
                        "Draw a new rectangle for this area at the current playback time."), button, GUILayout.Width(71)))
                    { mode = Mode.Areas; editArea = current.number; areaStart = null; }
                    if (GUILayout.Button(new GUIContent("REMOVE HERE",
                        "Remove the highlight from the current playback time. Earlier points stay in the report."), button, GUILayout.Width(88)))
                        RemoveMark(current);
                }
                GUILayout.EndHorizontal();
                foreach (var version in versions)
                    if (GUILayout.Button(new GUIContent(Relative(version.tick) + (version.removed ? "   Removed" : ""),
                        "Jump to this change in the highlight."), button)) Seek(version.tick);
            }
            GUILayout.Space(5);
            const string destinationHelp = "Choose where to save the ZIP. Leave this blank to use the game's OpenZ-VK/Debug data folder.";
            GUILayout.Label(new GUIContent("EXPORT FOLDER (OPTIONAL)", destinationHelp), label);
            GUI.SetNextControlName(DestinationField);
            destination = GUILayout.TextField(destination, 500, textField);
            if (Event.current.type == EventType.Repaint && GUI.GetNameOfFocusedControl() != DestinationField)
                HelpArea(GUILayoutUtility.GetLastRect(), destinationHelp);
            if (!string.IsNullOrEmpty(status)) GUILayout.Label(status, label);
            GUILayout.EndScrollView();
            GUILayout.EndArea();
            float actionWidth = (side.width - 30) / 2;
            if (HelpButton(new Rect(side.x + 12, side.yMax - 33, actionWidth, 25), "CANCEL",
                "Discard this draft and return to the match.")) Close(true);
            GUI.backgroundColor = Violet;
            if (HelpButton(new Rect(side.xMax - 12 - actionWidth, side.yMax - 33, actionWidth, 25), "SAVE REPORT",
                "Save the report and the captured history as a ZIP, then return to the match.")) Save();
            GUI.backgroundColor = Color.white;
            GUI.enabled = true;
        }

        static readonly Color Recorded = new Color32(157, 83, 34, 255);
        static readonly Color TrackBacking = new Color32(23, 24, 21, 249);
        static readonly int TimelineDragId = "Debug timeline".GetHashCode();
        readonly bool[] shownTeams = new bool[9];
        ReplayStatistics statistics;
        int speedIndex;
        bool showControls, showCharts, showTeamFilters;
        bool ShowingCharts => showControls && showCharts;
        float PlaybackWidth => Mathf.Min(Width - 24, 860);
        Rect Timeline => new Rect((Width - PlaybackWidth) * .5f, Height - 154, PlaybackWidth, 86);
        Rect ControlsToggle => new Rect((Width - 132) * .5f, Height - 60, 132, 25);
        Rect Charts => new Rect(12, Timeline.y - 218, Mathf.Min(Width - (Width >= 780 ? SideWidth + 36 : 24), 860), 208);

        void ResetPlaybackControls()
        {
            showControls = true;
            showCharts = showTeamFilters = false;
            speedIndex = Array.IndexOf(ReplayPlayback.Speeds, 1f);
            statistics = null;
            Array.Fill(shownTeams, true);
            panelScroll = Vector2.zero;
        }

        void DrawPlayback()
        {
            if (clip == null) return;
            GUI.enabled = saving == null;
            if (ReplayButton(ControlsToggle, showControls ? "HIDE CONTROLS" : "SHOW CONTROLS",
                showControls ? "Hide the playback bar and charts for a clearer view of the battlefield."
                    : "Show the playback bar and restore any open charts."))
                showControls = !showControls;
            if (showControls)
            {
                var panel = Timeline;
                DrawReplayPanel(panel);
                var track = new Rect(panel.x + 10, panel.y + 27, panel.width - 20, 19);
                DrawScrubber(track);
                HelpArea(track, "Click or drag to review an earlier moment. The right edge is the incident.");

                float x = panel.x + 10, y = panel.y + 53;
                var play = new Rect(x, y, 55, 25);
                var start = new Rect(x + 61, y, 84, 25);
                var trigger = new Rect(x + 151, y, 111, 25);
                var stats = new Rect(x + 268, y, 55, 25);
                var playIcon = OzKit.GetTexture(Hud.IconRel(reading ? "pause" : "play", 18));
                if (ReplayButton(play, playIcon ? "" : reading ? "PAUSE" : "PLAY",
                    reading ? "Pause here. Press Space to resume." : "Play the capture. You can also press Space.", true))
                    TogglePlayback();
                if (playIcon) GUI.DrawTexture(new Rect(play.center.x - 9, play.center.y - 9, 18, 18), playIcon);
                if (ReplayButton(start, "FIRST FRAME", "Jump to the earliest captured moment.")) Seek(firstTick);
                if (ReplayButton(trigger, "BACK TO TRIGGER", "Return to the incident and restore the camera position from that moment."))
                    BackToTrigger();
                if (ReplayButton(stats, "STATS", "Show or hide territory and visible mobile unit counts by team.", showCharts))
                {
                    showCharts = !showCharts;
                    if (showCharts && statistics == null) ReadDebugStatistics();
                }

                float speedX = x + 333;
                float speedWidth = panel.xMax - speedX - 10;
                float sliderX = speedWidth >= 122 ? speedX + 41 : speedX;
                if (sliderX > speedX) GUI.Label(new Rect(speedX, y + 3, 41, 20), "SPEED", label);
                var speedTrack = new Rect(sliderX, y + 4, panel.xMax - sliderX - 48, 17);
                int lastSpeed = ReplayPlayback.Speeds.Length - 1;
                Fill(new Rect(speedTrack.x + 1, speedTrack.center.y - 2, speedTrack.width - 2, 4), OzUi.GM600);
                float handle = Mathf.Lerp(speedTrack.x + 1, speedTrack.xMax - 1, speedIndex / (float)lastSpeed);
                Fill(new Rect(handle - 3, speedTrack.center.y - 5, 6, 10), OzUi.Amber);
                if (TrackInput(speedTrack, lastSpeed) is long rate) speedIndex = (int)rate;
                HelpArea(new Rect(speedX, y, speedWidth, 25), "Set playback speed from 0.25x slow motion to 4x fast-forward. 1x is normal speed.");
                GUI.Label(new Rect(panel.xMax - 43, y + 3, 39, 20),
                    ReplayPlayback.RateLabel(ReplayPlayback.Speeds[speedIndex]), label);

                GUI.Label(new Rect(x, panel.y + 5, panel.width - 137, 21), "DEBUG PLAYBACK", playbackLabel);
                GUI.Label(new Rect(panel.xMax - 123, panel.y + 5, 116, 21),
                    new GUIContent(Relative(selectedTick) + " / " + Relative(report.triggerTick),
                        "The first number is the current time relative to the incident at 0.00 s."), label);
                if (showCharts) DrawDebugStatistics();
            }
            GUI.enabled = true;
        }

        void DrawScrubber(Rect track)
        {
            Fill(track, TrackBacking);
            Fill(new Rect(track.x + 1, track.center.y - 3, track.width - 2, 6), Recorded);
            DrawSeekTrack(track);
        }

        void DrawSeekTrack(Rect track)
        {
            DrawPlayhead(track);
            if (TrackInput(track, report.triggerTick - firstTick) is long offset) Seek(firstTick + offset);
        }

        long? TrackInput(Rect track, long maximum)
        {
            int id = GUIUtility.GetControlID(TimelineDragId, FocusType.Passive, track);
            var e = Event.current;
            switch (e.GetTypeForControl(id))
            {
                case EventType.MouseDown when GUI.enabled && e.button == 0 && track.Contains(e.mousePosition):
                    GUIUtility.hotControl = id;
                    GUI.FocusControl(null);
                    return Scrub();
                case EventType.MouseDrag when GUIUtility.hotControl == id:
                    if (GUI.enabled) return Scrub();
                    break;
                case EventType.MouseUp when GUIUtility.hotControl == id && e.button == 0:
                    GUIUtility.hotControl = 0;
                    e.Use();
                    break;
            }
            return null;

            long Scrub()
            {
                float fraction = Mathf.InverseLerp(track.x + 1, track.xMax - 1, e.mousePosition.x);
                e.Use();
                return (long)Math.Round(fraction * maximum);
            }
        }

        float TickX(Rect track, long tick) => Mathf.Lerp(track.x + 1, track.xMax - 1,
            (float)((tick - firstTick) / (double)Math.Max(1L, report.triggerTick - firstTick)));

        void DrawPlayhead(Rect track) =>
            Fill(new Rect(TickX(track, selectedTick) - 1, track.y + 1, 2, track.height - 2), OzUi.Ink);

        void ReadDebugStatistics()
        {
            statistics = new ReplayStatistics();
            foreach (var frame in clip.FramesInMemory)
            {
                var sample = new ReplayStatistics.Sample { Tick = frame.tick };
                foreach (var owner in frame.territoryOwners)
                    if (owner > 0 && owner < sample.Territories.Length) sample.Territories[owner]++;
                foreach (var unit in frame.objects)
                    if (unit.mobile && !unit.destroyed && unit.owner > 0 && unit.owner < sample.Units.Length) sample.Units[unit.owner]++;
                for (int team = 1; team < shownTeams.Length; team++)
                    statistics.Teams[team] |= sample.Units[team] > 0 || sample.Territories[team] > 0;
                statistics.Samples.Add(sample);
            }
        }

        void DrawDebugStatistics()
        {
            var panel = Charts;
            DrawReplayPanel(panel);
            GUI.Label(new Rect(panel.x + 10, panel.y + 5, panel.width - 124, 22), "CAPTURE STATISTICS", heading);
            if (ReplayButton(new Rect(panel.xMax - 111, panel.y + 5, 101, 23), "FILTER TEAMS",
                "Choose which teams appear in both graphs.", showTeamFilters))
                showTeamFilters = !showTeamFilters;
            float y = panel.y + 34;
            if (showTeamFilters)
            {
                float cell = (panel.width - 20) / 4;
                int slot = 0;
                for (int team = 1; team < shownTeams.Length; team++)
                {
                    if (!statistics.Teams[team]) continue;
                    var rect = new Rect(panel.x + 10 + slot % 4 * cell, y + slot / 4 * 23, cell - 4, 21);
                    string teamName = TeamColors.Name((Team)team);
                    if (ReplayButton(rect, teamName, (shownTeams[team] ? "Hide " : "Show ") + teamName + " in both graphs.", shownTeams[team]))
                        shownTeams[team] = !shownTeams[team];
                    slot++;
                }
                y += (slot + 3) / 4 * 23;
            }
            float chartHeight = (panel.yMax - y - 52) * .5f;
            DrawChart(new Rect(panel.x + 10, y + 20, panel.width - 20, chartHeight), true);
            DrawChart(new Rect(panel.x + 10, y + chartHeight + 42, panel.width - 20, chartHeight), false);
        }

        void DrawChart(Rect rect, bool territories)
        {
            string metric = territories ? "TERRITORIES HELD" : "VISIBLE MOBILE UNITS";
            var sampleAtPlayhead = statistics.At(selectedTick);
            string values = string.Join("  ", Enumerable.Range(1, 8)
                .Where(team => shownTeams[team] && statistics.Teams[team])
                .Select(team => TeamColors.Name((Team)team) + " " + Counts(sampleAtPlayhead)[team]));
            string help = territories ? "Shows how many territories each team held. Click or drag to jump in time."
                : "Shows the mobile units visible in this capture. Click or drag to jump in time.";
            GUI.Label(new Rect(rect.x, rect.y - 19, rect.width, 18),
                new GUIContent(metric + "   " + values, help), playbackLabel);
            HelpArea(rect, help);
            if (Event.current.type != EventType.Repaint)
            {
                DrawSeekTrack(rect);
                return;
            }
            Fill(rect, TrackBacking);
            int maximum = 1;
            foreach (var sample in statistics.Samples)
                for (int team = 1; team < shownTeams.Length; team++)
                    if (shownTeams[team]) maximum = Math.Max(maximum, Counts(sample)[team]);
            for (int team = 1; team < shownTeams.Length; team++)
            {
                if (!shownTeams[team] || !statistics.Teams[team]) continue;
                var color = OzUi.TeamText((Team)team);
                var previous = Point(statistics.Samples[0], team);
                foreach (var sample in statistics.Samples)
                {
                    var current = Point(sample, team);
                    Fill(new Rect(previous.x, previous.y, current.x - previous.x, 1), color);
                    if (previous.y != current.y)
                        Fill(new Rect(current.x, Mathf.Min(previous.y, current.y), 1, Mathf.Abs(previous.y - current.y)), color);
                    previous = current;
                }
                Fill(new Rect(previous.x, previous.y, Mathf.Max(1, rect.xMax - previous.x), 1), color);
            }
            DrawSeekTrack(rect);

            int[] Counts(ReplayStatistics.Sample sample) => territories ? sample.Territories : sample.Units;
            Vector2 Point(ReplayStatistics.Sample sample, int team) => new Vector2(TickX(rect, sample.Tick),
                rect.yMax - 2 - (rect.height - 4) * Counts(sample)[team] / maximum);
        }

        bool ReplayButton(Rect rect, string caption, string help, bool selected = false)
        {
            var before = GUI.backgroundColor;
            GUI.backgroundColor = selected ? OzUi.Amber : Color.white;
            bool clicked = HelpButton(rect, caption, help);
            GUI.backgroundColor = before;
            if (clicked) GUI.FocusControl(null);
            return clicked;
        }

        static void DrawReplayPanel(Rect rect)
        {
            Fill(rect, OzUi.GM900);
            Outline(rect, OzUi.GM600);
            Fill(new Rect(rect.x, rect.y, rect.width, 2), OzUi.AmberLo);
        }

        string Relative(long tick) => $"{(tick - report.triggerTick) * Sim.ZConst.TICK:0.00} s";

        void Category(string name, string help)
        {
            GUI.backgroundColor = categories.Contains(name) ? Violet : Color.white;
            if (GUILayout.Button(new GUIContent(name.ToUpperInvariant(), help), button) && !categories.Add(name)) categories.Remove(name);
            GUI.backgroundColor = Color.white;
        }

        void ModeButton(Mode value)
        {
            string help = value switch
            {
                Mode.Inspect => "Click a unit to inspect its current order and route.",
                Mode.Units => "Click a unit to add or remove a highlight at the current playback time.",
                _ => "Drag a rectangle on the battlefield to highlight an area."
            };
            GUI.backgroundColor = mode == value ? Violet : Color.white;
            if (GUILayout.Button(new GUIContent(value.ToString().ToUpperInvariant(), help), button))
            { mode = value; areaStart = null; editArea = 0; }
            GUI.backgroundColor = Color.white;
        }

        void Battlefield(DebugFrame frame)
        {
            if (!lens) return;
            if (Event.current.type == EventType.Repaint) DrawCombat(frame);
            foreach (var unit in frame.objects)
            {
                if (!unit.mobile || unit.destroyed || !Project(unit.x, unit.y, out var p)) continue;
                var team = TeamColors.Of((Team)unit.owner);
                if (!HasHistoricalModel(unit)) Fill(new Rect(p.x - 4, p.y - 4, 8, 8), team);
                if (unit.id == selectedUnit && mode == Mode.Inspect)
                {
                    Outline(new Rect(p.x - 11, p.y - 11, 22, 22), Color.white);
                    if (unit.route != null)
                        for (int i = 0; i + 1 < unit.route.Length; i += 2)
                            if (Project(unit.route[i], unit.route[i + 1], out var next))
                            { Line(p, next, RouteColor, 2); p = next; }
                }
            }
            foreach (var mark in marks.GroupBy(item => item.number).Select(group => group
                .Where(item => item.tick <= selectedTick).OrderByDescending(item => item.tick).FirstOrDefault()))
            {
                if (mark == null || mark.removed) continue;
                if (mark.unit < 0)
                {
                    if (DrawArea(mark.x, mark.y, mark.endX, mark.endY, out var origin))
                        Marker(origin, mark.number);
                }
                else
                {
                    var unit = frame.objects.FirstOrDefault(item => item.id == mark.unit && !item.destroyed);
                    if (unit == null || !Project(unit.x, unit.y, out var p)) continue;
                    Outline(new Rect(p.x - 12, p.y - 12, 24, 24), MarkColor);
                    Marker(p + new Vector2(17, -13), mark.number);
                }
            }
            var e = Event.current;
            if (saving != null || e == null || e.button != 0) return;
            var mouse = Mouse.current;
            bool onUi = mouse == null || OverPanel(mouse.position.ReadValue());
            if (areaStart.HasValue && Ground(e.mousePosition, out var end))
            {
                var start = areaStart.Value;
                DrawArea(start.x, start.y, end.x, end.y, out _);
                if (e.type == EventType.MouseUp)
                {
                    areaStart = null;
                    if (!onUi && (end - start).sqrMagnitude >= 16)
                        PutMark(new DebugMark { number = editArea > 0 ? editArea : nextMark++, tick = selectedTick,
                            x = start.x, y = start.y, endX = end.x, endY = end.y, label = "Area" });
                    editArea = 0;
                    e.Use();
                }
            }
            if (onUi || e.type != EventType.MouseDown) return;
            GUI.FocusControl(null);
            if (mode == Mode.Areas)
            {
                if (Ground(e.mousePosition, out var ground)) areaStart = ground;
            }
            else
            {
                DebugUnit picked = null;
                float distance = 24 * 24;
                foreach (var unit in frame.objects)
                {
                    if (!unit.mobile || unit.destroyed || !Project(unit.x, unit.y, out var point)) continue;
                    float square = (point - e.mousePosition).sqrMagnitude;
                    if (square < distance) { picked = unit; distance = square; }
                }
                if (mode == Mode.Inspect) selectedUnit = picked?.id ?? -1;
                else if (picked != null) MarkUnit(picked, true);
            }
            e.Use();
        }

        void DrawCombat(DebugFrame frame)
        {
            foreach (var item in clip.Trace)
            {
                if (item.events == null || item.tick < selectedTick - 14 || item.tick > selectedTick) continue;
                foreach (var combat in item.events)
                {
                    if (!Project(combat.x, combat.y, out var end)) continue;
                    if (combat.type == Sim.ZEventType.MissileExploded)
                    {
                        Line(end + new Vector2(-4, 0), end + new Vector2(4, 0), Orange, 2);
                        Line(end + new Vector2(0, -4), end + new Vector2(0, 4), Orange, 2);
                    }
                    else if (combat.type == Sim.ZEventType.Hitscan || combat.type == Sim.ZEventType.MissileFired ||
                        combat.type == Sim.ZEventType.DriverShot || combat.type == Sim.ZEventType.ElectroBolt)
                    {
                        var source = frame.objects.FirstOrDefault(unit => unit.id == combat.objId);
                        if (source != null && Project(source.x, source.y, out var start)) Line(start, end, Orange, 1.5f);
                    }
                }
            }
        }

        void MarkUnit(DebugUnit unit, bool toggle)
        {
            var reference = marks.FirstOrDefault(mark => mark.unit == unit.id);
            var current = marks.Where(mark => mark.unit == unit.id && mark.tick <= selectedTick)
                .OrderByDescending(mark => mark.tick).FirstOrDefault();
            if (current != null && !current.removed)
            {
                if (toggle) RemoveMark(current);
                return;
            }
            PutMark(new DebugMark { number = reference?.number ?? nextMark++, unit = unit.id, tick = selectedTick, label = unit.type });
        }

        void RemoveMark(DebugMark mark) => PutMark(new DebugMark { number = mark.number, unit = mark.unit,
            tick = selectedTick, label = mark.label, x = mark.x, y = mark.y, endX = mark.endX, endY = mark.endY, removed = true });

        void PutMark(DebugMark mark)
        {
            marks.RemoveAll(item => item.number == mark.number && item.tick == mark.tick);
            marks.Add(mark);
        }

        bool Project(int x, int y, out Vector2 point)
        {
            Vector3 position = ZGame.PxToWorld(x, y);
            position.y = game.GroundY(position.x, position.z) + .25f;
            Vector3 screen = lens.WorldToScreenPoint(position);
            point = new Vector2(screen.x, Screen.height - screen.y) / Scale;
            return screen.z > 0;
        }

        bool Ground(Vector2 point, out Vector2Int position)
        {
            Vector2 screen = point * Scale;
            var ray = lens.ScreenPointToRay(new Vector2(screen.x, Screen.height - screen.y));
            if (ZGame.WalkLayer >= 0 && Physics.Raycast(ray, out var hit, 1000, 1 << ZGame.WalkLayer))
            { position = ZGame.WorldToPx(hit.point); return true; }
            var plane = new Plane(Vector3.up, Vector3.zero);
            if (plane.Raycast(ray, out float distance))
            { position = ZGame.WorldToPx(ray.GetPoint(distance)); return true; }
            position = default;
            return false;
        }

        bool DrawArea(int x, int y, int endX, int endY, out Vector2 origin)
        {
            if (!Project(x, y, out origin) || !Project(endX, y, out var b) ||
                !Project(endX, endY, out var c) || !Project(x, endY, out var d)) return false;
            Line(origin, b, MarkColor, 2);
            Line(b, c, MarkColor, 2);
            Line(c, d, MarkColor, 2);
            Line(d, origin, MarkColor, 2);
            return true;
        }

        void Marker(Vector2 point, int number)
        {
            var rect = new Rect(point.x - 13, point.y - 10, 29, 19);
            Fill(rect, Panel);
            Outline(rect, MarkColor);
            marker.normal.textColor = MarkColor;
            GUI.Label(rect, $"#{number}", marker);
        }

        static void Line(Vector2 from, Vector2 to, Color color, float thickness)
        {
            var before = GUI.matrix;
            try
            {
                var delta = to - from;
                GUIUtility.RotateAroundPivot(Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg, from);
                Fill(new Rect(from.x, from.y - thickness / 2, delta.magnitude, thickness), color);
            }
            finally { GUI.matrix = before; }
        }

        static void DrawPanel(Rect r) { Fill(r, Panel); Outline(r, Orange); }

        static void Outline(Rect r, Color color)
        {
            Fill(new Rect(r.x, r.y, r.width, 1), color);
            Fill(new Rect(r.x, r.yMax - 1, r.width, 1), color);
            Fill(new Rect(r.x, r.y, 1, r.height), color);
            Fill(new Rect(r.xMax - 1, r.y, 1, r.height), color);
        }

        static void Fill(Rect area, Color color)
        {
            Color previous = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(area, Texture2D.whiteTexture);
            GUI.color = previous;
        }

        static void OpenFolder(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) return;
            try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(path) { UseShellExecute = true }); }
            catch (Exception ex) { UnityEngine.Debug.LogWarning("Cannot open report folder: " + ex.Message); }
        }
    }
}

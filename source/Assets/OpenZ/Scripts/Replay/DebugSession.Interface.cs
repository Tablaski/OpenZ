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
        GUIStyle heading, label, button, marker, textArea, textField;
        const string DescriptionField = "DebugDescription", DestinationField = "DebugDestination";
        float Scale => Mathf.Clamp(Screen.height / 850f, .65f, 1.65f);
        float Width => Screen.width / Scale;
        float Height => Screen.height / Scale;
        Rect Side => new Rect(Width - 346, 55, 334, Height - 155);
        Rect Timeline => new Rect(12, Height - 91, clip == null ? Width - 24 : Width - 367, 67);
        internal bool EditingText { get; private set; }

        internal bool OverPanel(Vector2 position)
        {
            var p = new Vector2(position.x, Screen.height - position.y) / Scale;
            return clip != null && (Side.Contains(p) || Timeline.Contains(p)) || hud && hud.IsOverUi(position);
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
                    ReportPanel(frame);
                    ReplayControls();
                    string focused = GUI.GetNameOfFocusedControl();
                    EditingText = focused == DescriptionField || focused == DestinationField;
                }
                else
                {
                    EditingText = false;
                    if (pending)
                    {
                        Notice("WAITING FOR DEBUG PAUSE");
                        if (GUI.Button(new Rect(Width - 151, 73, 136, 24), "CANCEL REQUEST", button))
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
                            GUI.Button(new Rect(box.x + 226, box.y + 50, 121, 21), "RESUME MATCH", button)) runtime.EndDebugPause();
                    }
                    else if (Time.unscaledTimeAsDouble < noticeUntil)
                    {
                        Notice(status);
                        if (savedPath != null && GUI.Button(new Rect(Width - 151, 73, 136, 24), "OPEN FOLDER", button))
                            OpenFolder(Path.GetDirectoryName(savedPath));
                    }
                    else if (armed)
                    {
                        Notice($"DEBUG ARMED   {Math.Min(30, (capture?.Length ?? 0) * Sim.ZConst.TICK):0.0} s");
                    }
                }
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
            button = new GUIStyle(GUI.skin.button) { fontSize = 11, fontStyle = FontStyle.Bold, clipping = TextClipping.Clip };
            marker = new GUIStyle(label) { fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, wordWrap = false };
            textArea = new GUIStyle(GUI.skin.textArea) { wordWrap = true, fontSize = 13 };
            textField = new GUIStyle(GUI.skin.textField) { fontSize = 12 };
        }

        void Notice(string text)
        {
            var box = new Rect(Width - 235, 39, 223, 28);
            DrawPanel(box);
            GUI.Label(new Rect(box.x + 9, box.y + 4, box.width - 18, 20), text, label);
        }

        void ReportPanel(DebugFrame frame)
        {
            var side = Side;
            DrawPanel(side);
            GUI.Label(new Rect(side.x + 12, side.y + 8, 308, 23), "DEBUG REPORT", heading);
            bool editable = saving == null;
            GUI.enabled = editable;
            GUILayout.BeginArea(new Rect(side.x + 12, side.y + 38, side.width - 24, side.height - 79));
            panelScroll = GUILayout.BeginScrollView(panelScroll);
            GUILayout.Label("CATEGORY", label);
            GUILayout.BeginHorizontal();
            Category("Pathfinding");
            Category("Dodging");
            Category("Other");
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            if (capture.HasModernAi || Multiplayer.DuelRuntime.Active && Multiplayer.DuelRuntime.I.DebugHasModernAi) Category("AI 2026");
            if (OzAiMapCatalog.Find(game.level) != null) Category("AI Maps");
            if (Sim.OzPortfolioLibrary.Find(game.level) != null) Category("Random Generator");
            GUILayout.EndHorizontal();
            GUILayout.Space(5);
            GUILayout.Label("WHAT HAPPENED?", label);
            GUI.SetNextControlName(DescriptionField);
            description = GUILayout.TextArea(description, 4000, textArea, GUILayout.MinHeight(66));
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
                    if (GUILayout.Button("ADD HIGHLIGHT", button)) MarkUnit(inspected, false);
                }
            }
            else GUILayout.Label(mode == Mode.Units ? "Click a unit to add or remove a highlight at this time."
                : editArea > 0 ? $"Drag a new rectangle for #{editArea} at this time." : "Drag on the map to add an area.", label);
            GUILayout.Space(5);
            GUILayout.Label("HIGHLIGHTS", label);
            foreach (var group in marks.GroupBy(mark => mark.number))
            {
                var versions = group.OrderBy(mark => mark.tick).ToArray();
                var current = versions.LastOrDefault(mark => mark.tick <= selectedTick);
                var reference = current ?? versions[0];
                GUILayout.BeginHorizontal();
                GUILayout.Label($"#{group.Key}  {reference.label}", label);
                if (current != null && !current.removed)
                {
                    if (current.unit < 0 && GUILayout.Button("EDIT HERE", button, GUILayout.Width(71)))
                    { mode = Mode.Areas; editArea = current.number; areaStart = null; }
                    if (GUILayout.Button("REMOVE HERE", button, GUILayout.Width(88))) RemoveMark(current);
                }
                GUILayout.EndHorizontal();
                foreach (var version in versions)
                    if (GUILayout.Button(Relative(version.tick) + (version.removed ? "   Removed" : ""), button)) Seek(version.tick);
            }
            GUILayout.Space(5);
            GUILayout.Label("EXPORT FOLDER (OPTIONAL)", label);
            GUI.SetNextControlName(DestinationField);
            destination = GUILayout.TextField(destination, 500, textField);
            if (!string.IsNullOrEmpty(status)) GUILayout.Label(status, label);
            GUILayout.EndScrollView();
            GUILayout.EndArea();
            if (GUI.Button(new Rect(side.x + 12, side.yMax - 33, 150, 25), "CANCEL", button)) Close(true);
            GUI.backgroundColor = Violet;
            if (GUI.Button(new Rect(side.x + 171, side.yMax - 33, 151, 25), "SAVE REPORT", button)) Save();
            GUI.backgroundColor = Color.white;
            GUI.enabled = true;
        }

        void ReplayControls()
        {
            if (clip == null) return;
            Rect timeline = Timeline;
            DrawPanel(timeline);
            float left = timeline.x + 60, right = timeline.xMax - 57;
            float radius = Math.Max(1f, report.triggerTick - firstTick);
            GUI.Label(new Rect(timeline.x + 8, timeline.y + 5, 58, 18), Relative(firstTick), label);
            GUI.Label(new Rect(right + 7, timeline.y + 5, 53, 18), Relative(selectedTick), label);
            float value = GUI.HorizontalSlider(new Rect(left, timeline.y + 10, right - left, 16), selectedTick - firstTick, 0, radius);
            if (Math.Abs(value - (selectedTick - firstTick)) > .01f) Seek(firstTick + (long)Math.Round(value));
            if (report.bookmarkTick >= firstTick)
            {
                float x = Mathf.Lerp(left, right, (report.bookmarkTick - firstTick) / radius);
                Fill(new Rect(x - 1, timeline.y + 7, 3, 17), MarkColor);
            }
            float x0 = timeline.x + 10, y = timeline.y + 33;
            if (GUI.Button(new Rect(x0, y, 56, 23), reading ? "PAUSE" : "PLAY", button))
            {
                if (!reading && selectedTick >= report.triggerTick) Seek(firstTick);
                playTick = selectedTick;
                reading = !reading;
            }
            if (GUI.Button(new Rect(x0 + 62, y, 101, 23), "SET BOOKMARK", button)) report.bookmarkTick = selectedTick;
            GUI.enabled = report.bookmarkTick >= firstTick;
            if (GUI.Button(new Rect(x0 + 169, y, 105, 23), "GO TO BOOKMARK", button)) Seek(report.bookmarkTick);
            GUI.enabled = true;
            if (GUI.Button(new Rect(x0 + 280, y, 107, 23), "BACK TO TRIGGER", button)) BackToTrigger();
        }

        string Relative(long tick) => $"{(tick - report.triggerTick) * Sim.ZConst.TICK:0.00} s";

        void Category(string name)
        {
            GUI.backgroundColor = categories.Contains(name) ? Violet : Color.white;
            if (GUILayout.Button(name.ToUpperInvariant(), button) && !categories.Add(name)) categories.Remove(name);
            GUI.backgroundColor = Color.white;
        }

        void ModeButton(Mode value)
        {
            GUI.backgroundColor = mode == value ? Violet : Color.white;
            if (GUILayout.Button(value.ToString().ToUpperInvariant(), button))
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

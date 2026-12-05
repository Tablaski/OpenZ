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
        static readonly Color Ink = OzUi.Ink;
        static readonly Color MarkColor = new Color(.90f, 1, .10f);
        static readonly Color Panel = OzUi.GM900;
        GUIStyle heading, label, button, primaryButton, selectedButton, panelFace, marker, textArea, playbackLabel, hoverLabel, intentLabel;
        GUIStyle introductionLink;
        const string DescriptionField = "DebugDescription";
        const float ReportHeight = 470f;
        string hoverHelp;
        float Scale => Mathf.Min(Mathf.Clamp(Screen.height / 850f, .65f, 1.65f),
            Mathf.Min(Screen.width / 530f, Screen.height / 840f));
        float Width => Screen.width / Scale;
        float Height => Screen.height / Scale;
        float SideWidth => Mathf.Clamp(Width * .26f, 376, 422);
        Rect Side
        {
            get
            {
                var p = reportPosition ?? new Vector2(Width - SideWidth - 14, 58);
                return new Rect(Mathf.Clamp(p.x, 8, Width - SideWidth - 8),
                    Mathf.Clamp(p.y, 8, Timeline.y - ReportHeight - 8), SideWidth, ReportHeight);
            }
        }
        Rect UnitOrders
        {
            get
            {
                var side = Side;
                var rect = new Rect(14, 74, 320, 66);
                if (!rect.Overlaps(side) && !rect.Contains(unitClickPosition)) return rect;
                rect.x = Width - rect.width - 14;
                if (!rect.Overlaps(side) && !rect.Contains(unitClickPosition)) return rect;
                rect.x = 14;
                rect.y = side.yMax + 8;
                if (rect.Contains(unitClickPosition)) rect.y = unitClickPosition.y + 8;
                if (rect.yMax > Timeline.y - 8)
                {
                    rect.y = side.y - rect.height - 8;
                    if (rect.Contains(unitClickPosition)) rect.y = unitClickPosition.y - rect.height - 8;
                }
                return rect;
            }
        }
        bool UnitOrdersShown => clip != null && selectedUnit >= 0;
        internal bool EditingText { get; private set; }

        internal bool OverPanel(Vector2 position)
        {
            var p = new Vector2(position.x, Screen.height - position.y) / Scale;
            return clip != null && (Side.Contains(p) || UnitOrdersShown && UnitOrders.Contains(p) ||
                ControlsToggle.Contains(p) || IntentToggle.Contains(p) || FogToggle.Contains(p) ||
                showControls && Timeline.Contains(p)) || hud && hud.IsOverUi(position);
        }

        void OnGUI()
        {
            if (!game || world == null || capturingIncidentImage) return;
            var previous = GUI.matrix;
            var previousDepth = GUI.depth;
            GUI.matrix = Matrix4x4.Scale(new Vector3(Scale, Scale, 1));
            GUI.depth = -200;
            PrepareStyles();
            hoverHelp = null;
            try
            {
                var runtime = Multiplayer.DuelRuntime.Active ? Multiplayer.DuelRuntime.I : null;
                if (introducing && !pending) DrawIntroduction();
                else if (showingReportGuide && !pending) DrawReportGuide();
                else if (clip != null && !pending)
                {
                    var frame = clip.At(selectedTick);
                    Battlefield(frame);
                    DrawPlayback();
                    if (UnitOrdersShown) DrawUnitOrders(frame);
                    ReportPanel();
                    EditingText = clip != null && GUI.GetNameOfFocusedControl() == DescriptionField;
                }
                else
                {
                    EditingText = false;
                    if (pending)
                    {
                        Notice("WAITING FOR DEBUG PAUSE");
                        if (HelpButton(new Rect(Width - 151, 73, 136, 24), "CANCEL REQUEST", introducing
                            ? "Cancel Debug Mode activation and let the match continue."
                            : "Withdraw the request to pause the match for a debug report."))
                        {
                            bool cancelActivation = introducing;
                            runtime?.CancelPendingDebugPause();
                            Close(true);
                            if (cancelActivation) ToggleArmed();
                        }
                    }
                    else if (runtime?.DebugPaused == true)
                    {
                        var box = new Rect((Width - 360) / 2, 20, 360, 77);
                        DrawReplayPanel(box);
                        GUI.Label(new Rect(box.x + 14, box.y + 7, 330, 23), "DEBUG PAUSE", heading);
                        string name = string.IsNullOrEmpty(runtime.DebugPauseName) ? "A player" : runtime.DebugPauseName;
                        GUI.Label(new Rect(box.x + 14, box.y + 33, 330, 20), name + " paused the match for Debug.", label);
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
                        Notice($"DEBUG ARMED   {Math.Min(DebugCapture.WindowSeconds, (capture?.Length ?? 0) * Sim.ZConst.TICK):0.0} s",
                            "The number shows how much recent play is available. Press Tab twice to open a report.");
                    }
                }
                DrawHoverHelp();
            }
            finally { GUI.matrix = previous; GUI.depth = previousDepth; }
        }

        void DrawIntroduction()
        {
            string[] paragraphs =
            {
                $"Debug keeps the whole match state for the last {DebugCapture.WindowSeconds} seconds in a rolling buffer. You can rewind and replay that window in a report. Keeping the buffer may slightly affect performance.",
                "When you spot a bug, press Tab twice quickly to pause and open a report. Highlight the relevant units and areas and describe what happened so the reviewer knows where to look and what to check.",
                "Submitting a report resumes the match and saves a ZIP in the Debug folder. The game sends it to ValKognito from the main menu. The ZIP stays on your computer for manual sharing if needed. The game keeps the 50 newest Debug ZIPs at startup.\n\n" + DebugDirectory,
                "Click DEBUG MODE again to turn it off and clear the history. Turn it back on to rebuild the buffer. You may miss what led up to a bug while the buffer is off or still filling.",
                "Discuss your report with ValKognito in #openz-vk-fork on the ZZone Discord server."
            };
            float boxWidth = Mathf.Min(520, Width - 24), textWidth = boxWidth - 40;
            string inviteUrl = OzLinks.Get(OzLinks.DebugDiscordInvite);
            const float linkHeight = 23f;
            float height = 88 + (string.IsNullOrEmpty(inviteUrl) ? 0 : linkHeight);
            foreach (string paragraph in paragraphs) height += label.CalcHeight(new GUIContent(paragraph), textWidth) + 10;
            var box = new Rect((Width - boxWidth) * .5f, (Height - height) * .5f, boxWidth, height);
            if (Event.current.type == EventType.Repaint) Fill(new Rect(0, 0, Width, Height), new Color(0, 0, 0, .45f));
            DrawReplayPanel(box);
            GUI.Label(new Rect(box.x + 20, box.y + 13, textWidth, 26), "DEBUG MODE ENABLED", heading);
            float y = box.y + 45;
            foreach (string paragraph in paragraphs)
            {
                var content = new GUIContent(paragraph);
                float textHeight = label.CalcHeight(content, textWidth);
                GUI.Label(new Rect(box.x + 20, y, textWidth, textHeight), content, label);
                y += textHeight + 10;
            }
            if (!string.IsNullOrEmpty(inviteUrl) && HelpButton(new Rect(box.x + 20, y, textWidth, linkHeight),
                "Join ZZone on Discord: " + inviteUrl, "Open the ZZone server invite.", introductionLink))
                OzLinks.Open(OzLinks.DebugDiscordInvite, "Debug Mode help");
            if (GUI.Button(new Rect(box.xMax - 108, box.yMax - 37, 88, 25), "OK", primaryButton)) Close(true);
        }

        static readonly (GUIContent Heading, GUIContent Body)[] ReportGuide =
        {
            (new GUIContent("Inspect units"), new GUIContent("Click a unit to see its recorded order. Shift-click to add or remove units from the selection. Click empty ground to clear it. INTENTS shows what selected units were trying to do. Use your camera controls to move around and drag the report title to move its panel.")),
            (new GUIContent("Mark the problem"), new GUIContent("Highlight the units and areas that matter and describe the problem so the reviewer can find it. Double-click a unit to toggle its highlight. Left-drag to draw an area. Right-click its number to remove it. Highlights follow the selected time. Use UNDO, REDO or CLEAR to edit them.")),
            (new GUIContent("Review the recording"), new GUIContent($"The report captures the whole match state for up to {DebugCapture.WindowSeconds} seconds. Drag the timeline to rewind or jump ahead. Play/Pause or Space toggles playback outside the description. Adjust SPEED from 0.25x to 4x. FIRST FRAME jumps to the start. TO INCIDENT restores the incident time and camera. HIDE CONTROLS hides the playback bar.")),
            (new GUIContent("Fog of war"), new GUIContent("In solo and local skirmish, FOG OF WAR can hide or restore the fog caused by radar loss. The control is greyed out in multiplayer and whenever radar loss is not currently causing fog.")),
            (new GUIContent("Submit or cancel"), new GUIContent("Choose categories and describe what you did, what you expected and what happened. SUBMIT REPORT returns you to the match and queues automatic delivery to ValKognito. Use OPEN FOLDER to find your ZIP. Discuss the report in #openz-vk-fork on Discord. CANCEL discards the draft."))
        };

        void DrawReportGuide()
        {
            float boxWidth = Mathf.Min(600, Width - 24), textWidth = boxWidth - 40;
            float height = 88;
            foreach (var section in ReportGuide) height += 28 + label.CalcHeight(section.Body, textWidth);
            var box = new Rect((Width - boxWidth) * .5f, (Height - height) * .5f, boxWidth, height);
            if (Event.current.type == EventType.Repaint) Fill(new Rect(0, 0, Width, Height), new Color(0, 0, 0, .45f));
            DrawReplayPanel(box);
            GUI.Label(new Rect(box.x + 20, box.y + 13, textWidth, 26), "USING THE DEBUG REPORT", heading);
            float y = box.y + 45;
            foreach (var section in ReportGuide)
            {
                GUI.Label(new Rect(box.x + 20, y, textWidth, 20), section.Heading, playbackLabel);
                float textHeight = label.CalcHeight(section.Body, textWidth);
                GUI.Label(new Rect(box.x + 20, y + 20, textWidth, textHeight), section.Body, label);
                y += 28 + textHeight;
            }
            if (GUI.Button(new Rect(box.xMax - 108, box.yMax - 37, 88, 25), "OK", primaryButton))
            {
                showingReportGuide = false;
                PlayerPrefs.SetInt(OzForkPreferences.DebugReportGuideSeenKey, 1);
                PlayerPrefs.Save();
            }
        }

        void PrepareStyles()
        {
            if (heading != null) return;
            Font font = HudFonts.Display;
            heading = new GUIStyle(GUI.skin.label) { font = font, fontSize = 19, clipping = TextClipping.Clip };
            heading.normal.textColor = OzUi.Amber;
            label = new GUIStyle(GUI.skin.label) { font = font, fontSize = 14, wordWrap = true };
            label.normal.textColor = Ink;
            introductionLink = new GUIStyle(label) { fontSize = 12, alignment = TextAnchor.MiddleLeft, wordWrap = false, clipping = TextClipping.Clip };
            introductionLink.normal.textColor = OzUi.Amber;
            introductionLink.hover.textColor = Ink;
            playbackLabel = new GUIStyle(label) { wordWrap = false, clipping = TextClipping.Clip };
            hoverLabel = new GUIStyle(label) { padding = new RectOffset(8, 8, 6, 6) };
            button = MakeButton(OzButtonState.Normal, OzButtonState.Hover, Ink);
            primaryButton = MakeButton(OzButtonState.Primary, OzButtonState.PrimaryHover, OzUi.GM950);
            selectedButton = MakeButton(OzButtonState.Selected, OzButtonState.Selected, Ink);
            panelFace = new GUIStyle { border = new RectOffset(14, 14, 14, 14) };
            panelFace.normal.background = OzKit.GetTexture("Panels/panel_md");
            marker = new GUIStyle(label) { fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, wordWrap = false };
            intentLabel = new GUIStyle(marker) { clipping = TextClipping.Clip, padding = new RectOffset(6, 6, 1, 1) };
            intentLabel.normal.textColor = IntentInk;
            textArea = new GUIStyle(label) { alignment = TextAnchor.UpperLeft, padding = new RectOffset(10, 10, 8, 8),
                clipping = TextClipping.Clip, richText = false };

            GUIStyle MakeButton(OzButtonState idle, OzButtonState over, Color ink)
            {
                var style = new GUIStyle(button ?? GUI.skin.button) { font = font, fontSize = 14,
                    alignment = TextAnchor.MiddleCenter, padding = new RectOffset(7, 7, 3, 3),
                    clipping = TextClipping.Clip, border = new RectOffset(8, 8, 8, 8) };
                style.normal.background = OzKit.Button(idle)?.texture;
                style.hover.background = OzKit.Button(over)?.texture;
                style.active.background = OzKit.Button(OzButtonState.Pressed)?.texture;
                style.focused.background = style.normal.background;
                style.normal.textColor = style.hover.textColor = style.active.textColor = style.focused.textColor = ink;
                return style;
            }
        }

        void Notice(string text, string help = null)
        {
            var box = new Rect(Width - 235, 39, 223, 28);
            DrawReplayPanel(box);
            HelpLabel(new Rect(box.x + 9, box.y + 4, box.width - 18, 20), text, help, label);
        }

        bool HelpButton(Rect rect, string caption, string help, GUIStyle style = null)
        {
            style ??= button;
            var content = new GUIContent(caption);
            int originalSize = style.fontSize;
            while (style.fontSize > 11 && style.CalcSize(content).x > rect.width)
                style.fontSize--;
            bool clicked = GUI.Button(rect, content, style);
            HelpArea(rect, help);
            style.fontSize = originalSize;
            if (clicked) GUI.FocusControl(null);
            return clicked;
        }

        void HelpArea(Rect rect, string help)
        {
            if (Event.current.type == EventType.Repaint && rect.Contains(Event.current.mousePosition))
                hoverHelp = help;
        }

        void HelpLabel(Rect rect, string text, string help, GUIStyle style)
        {
            GUI.Label(rect, text, style);
            HelpArea(rect, help);
        }

        void DrawHoverHelp()
        {
            if (string.IsNullOrEmpty(hoverHelp)) return;
            var content = new GUIContent(hoverHelp);
            float width = Mathf.Clamp(hoverLabel.CalcSize(content).x, 135, 305);
            float height = hoverLabel.CalcHeight(content, width);
            var mouse = Event.current.mousePosition;
            float y = mouse.y + 18;
            if (y + height > Height - 8) y = mouse.y - height - 8;
            var box = new Rect(Mathf.Clamp(mouse.x + 12, 8, Width - width - 8), Mathf.Max(8, y), width, height);
            DrawReplayPanel(box);
            GUI.Label(box, content, hoverLabel);
        }

        void ReportPanel()
        {
            var side = Side;
            DrawReplayPanel(side);
            var grip = new Rect(side.x + 3, side.y + 3, side.width - 6, 33);
            HelpLabel(new Rect(side.x + 14, side.y + 7, side.width - 28, 26),
                "DEBUG REPORT", "Drag the title bar to move the report.", heading);
            DragReport(grip, side);

            float x = side.x + 14, width = side.width - 28;
            GUI.enabled = saving == null;
            HelpLabel(new Rect(x, side.y + 44, width, 20),
                "CATEGORY", "Select any categories that describe the issue.", playbackLabel);
            float cell = (width - 18) / 4;
            Category(new Rect(x, side.y + 67, cell, 29), "Pathfinding", "Report a wrong route, a stuck unit, or an unreachable destination.");
            Category(new Rect(x + (cell + 6), side.y + 67, cell, 29), "Dodging", "Report a unit's reaction to incoming fire or an attempted dodge.");
            Category(new Rect(x + 2 * (cell + 6), side.y + 67, cell, 29), "Maps", "Report terrain, layout, or object placement problems on any map.");
            Category(new Rect(x + 3 * (cell + 6), side.y + 67, cell, 29), "Other", "Use for issues that do not fit the other categories.");

            var extra = new Rect(x, side.y + 102, (width - 12) / 3, 29);
            bool modernAi = capture.HasModernAi || Multiplayer.DuelRuntime.Active && Multiplayer.DuelRuntime.I.DebugHasModernAi;
            bool aiMap = OzAiMapCatalog.Find(game.level) != null;
            bool generatedMap = Sim.OzPortfolioLibrary.Find(game.level) != null;
            if (modernAi)
            {
                Category(extra, "AI 2026", "Report decisions or orders issued by an AI 2026 bot.");
                extra.x += extra.width + 6;
            }
            if (aiMap)
            {
                Category(extra, "AI Maps", "Report an issue specific to a converted AI Map.");
                extra.x += extra.width + 6;
            }
            if (generatedMap) Category(extra, "Random Generator", "Report a problem with the generated layout.", "MAP GENERATOR");

            float descriptionY = side.y + (modernAi || aiMap || generatedMap ? 139 : 104);
            float toolsY = side.yMax - 203;
            const string descriptionHelp = "Describe what you did, what you expected, and what happened. Mention the units or locations involved.";
            HelpLabel(new Rect(x, descriptionY, width, 22), "WHAT HAPPENED?", descriptionHelp, playbackLabel);
            var field = new Rect(x, descriptionY + 25, width, toolsY - descriptionY - 33);
            Fill(field, OzUi.GM950);
            Outline(field, EditingText ? OzUi.Amber : OzUi.GM600);
            GUI.SetNextControlName(DescriptionField);
            description = GUI.TextArea(field, description, 4000, textArea);
            if (!EditingText) HelpArea(field, descriptionHelp);

            GUI.Label(new Rect(x, toolsY, width, 22), "HIGHLIGHTS", playbackLabel);
            GUI.Label(new Rect(x, toolsY + 22, width, 18), "Double-click a unit to add or remove its highlight.", playbackLabel);
            GUI.Label(new Rect(x, toolsY + 40, width, 18), "Left-click and drag on the map to draw an area.", playbackLabel);
            GUI.Label(new Rect(x, toolsY + 58, width, 18), "Right-click an area's number to remove it.", playbackLabel);
            GUI.Label(new Rect(x, toolsY + 76, width, 18), "Shift-click to add or remove a unit in the selection.", playbackLabel);

            var action = new Rect(x, side.yMax - 100, (width - 12) / 3, 29);
            bool editable = GUI.enabled;
            GUI.enabled = editable && undoMarks.Count > 0;
            if (HelpButton(action, "UNDO", "Undo the last highlight change.")) MoveHighlightEdit(undoMarks, redoMarks, true);
            action.x += action.width + 6;
            GUI.enabled = editable && redoMarks.Count > 0;
            if (HelpButton(action, "REDO", "Redo the last undone highlight change.")) MoveHighlightEdit(redoMarks, undoMarks, false);
            action.x += action.width + 6;
            GUI.enabled = editable && marks.Count > 0;
            if (HelpButton(action, "CLEAR", "Clear all highlights. Undo restores them."))
                ApplyHighlightEdit(marks.ToArray(), Array.Empty<DebugMark>());
            GUI.enabled = editable;

            HelpLabel(new Rect(x, side.yMax - 70, width, 18), "Sent to ValKognito from the main menu.",
                "The local ZIP includes the incident screenshot and replay when available.", playbackLabel);
            if (HelpButton(new Rect(x, side.yMax - 50, width, 18), "DISCUSS ON DISCORD",
                "Discuss your report with ValKognito in #openz-vk-fork.", default))
                OzLinks.Open(OzLinks.DebugDiscordInvite, "Debug report discussion");
            float footerWidth = (width - 8) / 2;
            if (HelpButton(new Rect(x, side.yMax - 32, footerWidth, 27), "CANCEL", "Discard this draft and return to the match."))
                Close(true);
            if (HelpButton(new Rect(x + footerWidth + 8, side.yMax - 32, footerWidth, 27), "SUBMIT REPORT",
                "Resume the match now. Keep the ZIP locally and automatically send it to ValKognito from the main menu.", primaryButton))
                SubmitReport();
            GUI.enabled = true;
        }

        void DrawUnitOrders(DebugFrame frame)
        {
            var unit = frame.objects.FirstOrDefault(item => item.id == selectedUnit && !item.destroyed);
            if (unit == null) return;
            var panel = UnitOrders;
            DrawReplayPanel(panel);
            GUI.Label(new Rect(panel.x + 12, panel.y + 5, panel.width - 24, 26), "RECORDED ORDER", heading);
            string unitName = UnitInfo.Name(unit.type);
            var order = unit.order ?? "Order unavailable";
            string recordedOrder = $"{unitName} #{unit.id}: {order}";
            HelpLabel(new Rect(panel.x + 12, panel.y + 32, panel.width - 24, 22), recordedOrder, recordedOrder, playbackLabel);
        }

        static readonly int ReportDragId = "Debug report title".GetHashCode();
        Vector2? reportPosition;
        Vector2 dragOffset;

        void DragReport(Rect grip, Rect side)
        {
            int id = GUIUtility.GetControlID(ReportDragId, FocusType.Passive, grip);
            var e = Event.current;
            switch (e.GetTypeForControl(id))
            {
                case EventType.MouseDown when e.button == 0 && grip.Contains(e.mousePosition):
                    GUIUtility.hotControl = id;
                    dragOffset = e.mousePosition - side.position;
                    e.Use();
                    break;
                case EventType.MouseDrag when GUIUtility.hotControl == id:
                    reportPosition = e.mousePosition - dragOffset;
                    e.Use();
                    break;
                case EventType.MouseUp when GUIUtility.hotControl == id && e.button == 0:
                    GUIUtility.hotControl = 0;
                    e.Use();
                    break;
            }
        }

        static readonly Color Recorded = new Color32(157, 83, 34, 255);
        static readonly Color TrackBacking = new Color32(23, 24, 21, 249);
        static readonly int TimelineDragId = "Debug timeline".GetHashCode();
        int speedIndex;
        bool showControls;
        float PlaybackWidth => Mathf.Min(Width - 24, 860);
        Rect Timeline => new Rect((Width - PlaybackWidth) * .5f, Height - 154, PlaybackWidth, 86);
        Rect ControlsToggle => new Rect((Width - 422) * .5f, Height - 62, 150, 28);
        Rect IntentToggle => new Rect(ControlsToggle.xMax + 8, ControlsToggle.y, 128, 28);
        Rect FogToggle => new Rect(IntentToggle.xMax + 8, IntentToggle.y, 128, 28);

        void ResetPlaybackControls()
        {
            showControls = true;
            speedIndex = Array.IndexOf(ReplayPlayback.Speeds, 1f);
        }

        void DrawPlayback()
        {
            if (clip == null) return;
            GUI.enabled = saving == null;
            if (ReplayButton(ControlsToggle, showControls ? "HIDE CONTROLS" : "SHOW CONTROLS",
                showControls ? "Hide the playback bar for a clearer view of the battlefield." : "Show the playback bar."))
                showControls = !showControls;
            if (HelpButton(IntentToggle, showIntents ? "INTENTS ON" : "INTENTS OFF",
                "Show recorded intents for selected units. Shift-click to add or remove a unit.",
                showIntents ? selectedButton : button))
            {
                showIntents = !showIntents;
                PlayerPrefs.SetInt(ShowIntentsKey, showIntents ? 1 : 0);
                PlayerPrefs.Save();
            }
            bool fogAvailable = CanToggleReviewFog;
            GUI.enabled = saving == null && fogAvailable;
            if (HelpButton(FogToggle, fogAvailable ? reviewFogHidden ? "FOG OF WAR OFF" : "FOG OF WAR ON" : "FOG OF WAR",
                fogAvailable ? "Toggle radar-loss fog for this report." : "Available in solo and local skirmish when radar loss is causing fog.",
                reviewFogHidden ? selectedButton : button))
            {
                reviewFogHidden = !reviewFogHidden;
                ResetReviewRenderHistory();
            }
            GUI.enabled = saving == null;
            if (showControls)
            {
                var panel = Timeline;
                DrawReplayPanel(panel);
                var track = new Rect(panel.x + 10, panel.y + 27, panel.width - 20, 19);
                DrawScrubber(track);
                HelpArea(track, "Click or drag to review an earlier moment. The right edge is the incident.");

                float x = panel.x + 10, y = panel.y + 53;
                var play = new Rect(x, y, 55, 27);
                var start = new Rect(x + 61, y, 101, 27);
                var trigger = new Rect(x + 168, y, 126, 27);
                var playIcon = OzKit.GetTexture(Hud.IconRel(reading ? "pause" : "play", 18));
                if (ReplayButton(play, playIcon ? "" : reading ? "PAUSE" : "PLAY",
                    reading ? "Pause here. Press Space to resume." : "Play the capture. You can also press Space.", true))
                    TogglePlayback();
                if (playIcon && Event.current.type == EventType.Repaint)
                {
                    var color = GUI.color;
                    GUI.color = OzUi.GM950;
                    GUI.DrawTexture(new Rect(play.center.x - 9, play.center.y - 9, 18, 18), playIcon);
                    GUI.color = color;
                }
                if (ReplayButton(start, "FIRST FRAME", "Jump to the earliest captured moment.")) Seek(firstTick);
                if (ReplayButton(trigger, "TO INCIDENT", "Return to the incident and restore the camera position from that moment."))
                    BackToTrigger();

                float speedX = x + 310;
                float speedWidth = panel.xMax - speedX - 10;
                float sliderX = speedWidth >= 134 ? speedX + 52 : speedX;
                if (sliderX > speedX) GUI.Label(new Rect(speedX, y + 3, 52, 20), "SPEED", playbackLabel);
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
                HelpLabel(new Rect(panel.xMax - 123, panel.y + 5, 116, 21),
                    Relative(selectedTick) + " / " + Relative(report.triggerTick),
                    "The first number is the current time relative to the incident at 0.00 s.", label);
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

        bool ReplayButton(Rect rect, string caption, string help, bool primary = false) =>
            HelpButton(rect, caption, help, primary ? primaryButton : button);

        void DrawReplayPanel(Rect rect)
        {
            if (Event.current.type != EventType.Repaint) return;
            Fill(rect, Panel);
            panelFace.Draw(rect, GUIContent.none, false, false, false, false);
            Outline(rect, OzUi.GM600);
            Fill(new Rect(rect.x + 2, rect.y + 2, rect.width - 4, 2), OzUi.AmberLo);
        }

        string Relative(long tick) => $"{(tick - report.triggerTick) * Sim.ZConst.TICK:0.00} s";

        void Category(Rect rect, string name, string help, string caption = null)
        {
            if (HelpButton(rect, caption ?? name.ToUpperInvariant(), help, categories.Contains(name) ? selectedButton : button) &&
                !categories.Add(name)) categories.Remove(name);
        }

        static readonly int BattlefieldInputId = "Debug battlefield".GetHashCode();
        const float AreaDragThreshold = 5f;
        const double UnitDoubleClickSeconds = .4;
        Vector2 battlefieldPress, unitClickPosition;
        int battlefieldControl, lastClickedUnit = -1;
        double lastUnitClickAt;
        bool draggedOnBattlefield, additiveClick;
        DebugMark pressedArea;
        Vector2Int? areaStart;
        float areaHeight;

        void Battlefield(DebugFrame frame)
        {
            if (!lens) return;
            int control = GUIUtility.GetControlID(BattlefieldInputId, FocusType.Passive);
            var e = Event.current;
            bool repaint = e.type == EventType.Repaint;
            if (repaint)
            {
                foreach (var unit in frame.objects)
                {
                    if (!unit.mobile || unit.destroyed || !Project(unit.x, unit.y, out var p)) continue;
                    if (!ShowingIncident && !HasHistoricalModel(unit))
                        Fill(new Rect(p.x - 4, p.y - 4, 8, 8), TeamColors.Of((Team)unit.owner));
                    if (selectedUnits.Contains(unit.id))
                    {
                        Outline(new Rect(p.x - 12, p.y - 12, 24, 24), Ink, 2);
                        if (showIntents) DrawRecordedIntent(unit, p);
                    }
                }
            }

            Vector2 screen = e.mousePosition * Scale;
            bool onUi = OverPanel(new Vector2(screen.x, Screen.height - screen.y));
            bool rightClick = e.button == 1 && (e.type == EventType.MouseDown || e.type == EventType.MouseUp);
            DebugMark pointedArea = repaint || rightClick && !onUi ? BattlefieldHighlights(frame, repaint) : null;
            if (repaint)
            {
                if (!onUi && saving == null && pointedArea != null)
                    hoverHelp = "Right-click to remove this area.";
                if (!onUi && areaStart is Vector2Int preview && GroundPoint(e.mousePosition, areaHeight, out var end))
                    DrawArea(preview.x, preview.y, end.x, end.y, areaHeight, out _);
            }
            ReadBattlefieldInput(control, frame, onUi, pointedArea);
        }

        DebugMark BattlefieldHighlights(DebugFrame frame, bool repaint)
        {
            DebugMark pointedArea = null;
            foreach (var mark in marks.Where(item => item.tick <= selectedTick).GroupBy(item => item.number)
                .Select(group => group.OrderByDescending(item => item.tick).First()))
            {
                if (mark.removed) continue;
                if (mark.unit < 0)
                {
                    if (DrawArea(mark.x, mark.y, mark.endX, mark.endY, mark.areaHeight, out var origin) && Marker(origin, mark.number, repaint))
                        pointedArea = mark;
                    continue;
                }
                var unit = frame.objects.FirstOrDefault(item => item.id == mark.unit && !item.destroyed);
                if (unit == null || !Project(unit.x, unit.y, out var p)) continue;
                if (repaint)
                {
                    Outline(new Rect(p.x - 17, p.y - 17, 34, 34), OzUi.GM950, 5);
                    Outline(new Rect(p.x - 16, p.y - 16, 32, 32), MarkColor, 3);
                }
                if (Marker(p + new Vector2(23, -19), mark.number, repaint)) pointedArea = null;
            }
            return pointedArea;
        }

        void SelectRecordedUnit(DebugFrame frame, Vector2 position, bool addToSelection)
        {
            DebugUnit picked = null;
            float distance = 24 * 24;
            foreach (var unit in frame.objects)
            {
                if (!unit.mobile || unit.destroyed || !Project(unit.x, unit.y, out var point)) continue;
                float square = (point - position).sqrMagnitude;
                if (square < distance) { picked = unit; distance = square; }
            }
            double now = Time.unscaledTimeAsDouble;
            if (picked != null && picked.id == lastClickedUnit && now - lastUnitClickAt <= UnitDoubleClickSeconds)
            {
                MarkUnit(picked);
                lastClickedUnit = -1;
                return;
            }
            lastClickedUnit = picked?.id ?? -1;
            lastUnitClickAt = now;
            unitClickPosition = position;
            if (!addToSelection) selectedUnits.Clear();
            if (picked != null)
            {
                if (!selectedUnits.Remove(picked.id)) selectedUnits.Add(picked.id);
            }
            selectedUnit = selectedUnits.Count > 0 ? selectedUnits[selectedUnits.Count - 1] : -1;
        }

        void DrawRecordedIntent(DebugUnit unit, Vector2 point)
        {
            if (point.x < 0 || point.x > Width || point.y < 0 || point.y > Height) return;
            var bar = new Rect(point.x - 20, point.y - 19, 40, 5);
            if (unit.maxHp > 0)
            {
                Fill(bar, TrackBacking);
                Fill(new Rect(bar.x + 1, bar.y + 1, (bar.width - 2) * Mathf.Clamp01(unit.hp / (float)unit.maxHp), 3),
                    OzUi.HpBar);
            }
            var text = new GUIContent(unit.intent ?? "Intent unavailable");
            float width = Mathf.Ceil(intentLabel.CalcSize(text).x) + 2;
            var chip = new Rect(Mathf.Clamp(point.x - width * .5f, 0, Width - width), bar.y - 23, width, 20);
            GUI.Label(chip, text, intentLabel);
        }

        void ReadBattlefieldInput(int id, DebugFrame frame, bool onUi, DebugMark pointedArea)
        {
            var e = Event.current;
            if (e.type == EventType.MouseDown && (onUi || e.button != 0)) lastClickedUnit = -1;
            int pressedButton = pressedArea == null ? 0 : 1;
            switch (e.GetTypeForControl(id))
            {
                case EventType.MouseDown when !onUi && saving == null && GUIUtility.hotControl == 0 &&
                    (e.button == 0 || e.button == 1 && pointedArea != null):
                    battlefieldControl = GUIUtility.hotControl = id;
                    battlefieldPress = e.mousePosition;
                    pressedArea = e.button == 1 ? pointedArea : null;
                    additiveClick = e.button == 0 && OzBindings.AdditiveSelectionHeld(Keyboard.current);
                    GUI.FocusControl(null);
                    e.Use();
                    break;
                case EventType.MouseDrag when battlefieldControl == id && e.button == pressedButton:
                    UpdateBattlefieldDrag(e.mousePosition);
                    e.Use();
                    break;
                case EventType.MouseUp when battlefieldControl == id && e.button == pressedButton:
                    UpdateBattlefieldDrag(e.mousePosition);
                    if (!onUi && saving == null)
                    {
                        if (pressedArea != null)
                        {
                            if (!draggedOnBattlefield && pressedArea == pointedArea)
                                ApplyHighlightEdit(new[] { pressedArea }, Array.Empty<DebugMark>());
                        }
                        else if (draggedOnBattlefield) FinishArea(e.mousePosition);
                        else SelectRecordedUnit(frame, e.mousePosition, additiveClick);
                    }
                    else lastClickedUnit = -1;
                    ResetBattlefieldGesture();
                    e.Use();
                    break;
            }
        }

        void UpdateBattlefieldDrag(Vector2 position)
        {
            if (draggedOnBattlefield || (position - battlefieldPress).sqrMagnitude < AreaDragThreshold * AreaDragThreshold) return;
            draggedOnBattlefield = true;
            lastClickedUnit = -1;
            if (pressedArea != null || !StartArea(battlefieldPress, out var start)) return;
            reading = false;
            areaStart = start;
        }

        void FinishArea(Vector2 position)
        {
            if (areaStart is not Vector2Int anchor || !GroundPoint(position, areaHeight, out var end) ||
                Math.Abs(end.x - anchor.x) < 4 || Math.Abs(end.y - anchor.y) < 4) return;
            PutMark(new DebugMark { number = nextMark++, tick = selectedTick, label = "Area", areaHeight = areaHeight,
                x = Math.Min(anchor.x, end.x), y = Math.Min(anchor.y, end.y),
                endX = Math.Max(anchor.x, end.x), endY = Math.Max(anchor.y, end.y) });
        }

        void ResetBattlefieldGesture()
        {
            if (battlefieldControl != 0 && GUIUtility.hotControl == battlefieldControl) GUIUtility.hotControl = 0;
            battlefieldControl = 0;
            draggedOnBattlefield = false;
            additiveClick = false;
            pressedArea = null;
            areaStart = null;
        }

        readonly Stack<(DebugMark[] Removed, DebugMark[] Added)> undoMarks = new();
        readonly Stack<(DebugMark[] Removed, DebugMark[] Added)> redoMarks = new();

        DebugMark CurrentUnitMark(int unit) => marks.Where(mark => mark.unit == unit && mark.tick <= selectedTick)
            .OrderByDescending(mark => mark.tick).FirstOrDefault();

        void MarkUnit(DebugUnit unit)
        {
            var current = CurrentUnitMark(unit.id);
            var reference = current ?? marks.FirstOrDefault(mark => mark.unit == unit.id);
            PutMark(new DebugMark { number = reference?.number ?? nextMark++, unit = unit.id, tick = selectedTick,
                label = unit.type, removed = current != null && !current.removed });
        }

        void PutMark(DebugMark mark) => ApplyHighlightEdit(
            marks.Where(item => item.number == mark.number && item.tick == mark.tick).ToArray(), new[] { mark });

        void ApplyHighlightEdit(DebugMark[] removed, DebugMark[] added)
        {
            ReplaceHighlights(removed, added);
            undoMarks.Push((removed, added));
            redoMarks.Clear();
        }

        void MoveHighlightEdit(Stack<(DebugMark[] Removed, DebugMark[] Added)> from,
            Stack<(DebugMark[] Removed, DebugMark[] Added)> to, bool undo)
        {
            var edit = from.Pop();
            ReplaceHighlights(undo ? edit.Added : edit.Removed, undo ? edit.Removed : edit.Added);
            to.Push(edit);
        }

        void ReplaceHighlights(DebugMark[] removed, DebugMark[] added)
        {
            if (removed.Length > 0) marks.RemoveAll(item => Array.IndexOf(removed, item) >= 0);
            marks.AddRange(added);
        }

        bool Project(int x, int y, out Vector2 point)
        {
            Vector3 position = ZGame.PxToWorld(x, y);
            position.y = game.GroundY(position.x, position.z) + .25f;
            return Project(position, out point);
        }

        bool Project(Vector3 position, out Vector2 point)
        {
            Vector3 screen = lens.WorldToScreenPoint(position);
            point = new Vector2(screen.x, Screen.height - screen.y) / Scale;
            return screen.z > lens.nearClipPlane;
        }

        Ray GroundRay(Vector2 point)
        {
            Vector2 screen = point * Scale;
            return lens.ScreenPointToRay(new Vector2(screen.x, Screen.height - screen.y));
        }

        bool StartArea(Vector2 point, out Vector2Int position)
        {
            var ray = GroundRay(point);
            areaHeight = ZGame.WalkLayer >= 0 && Physics.Raycast(ray, out var hit, lens.farClipPlane, 1 << ZGame.WalkLayer)
                ? hit.point.y : 0;
            return GroundPoint(point, areaHeight, out position);
        }

        bool GroundPoint(Vector2 point, float height, out Vector2Int position)
        {
            var ray = GroundRay(point);
            var plane = new Plane(Vector3.up, new Vector3(0, height, 0));
            if (plane.Raycast(ray, out float distance) && distance < lens.farClipPlane)
            {
                var p = ZGame.WorldToPx(ray.GetPoint(distance));
                position = new Vector2Int(Mathf.Clamp(p.x, 0, world.Map.width * Sim.ZConst.TILE),
                    Mathf.Clamp(p.y, 0, world.Map.height * Sim.ZConst.TILE));
                return true;
            }
            position = default;
            return false;
        }

        bool DrawArea(int x, int y, int endX, int endY, float height, out Vector2 origin)
        {
            if (!Corner(x, y, out origin) || !Corner(endX, y, out var b) ||
                !Corner(endX, endY, out var c) || !Corner(x, endY, out var d)) return false;
            if (Event.current.type != EventType.Repaint) return true;
            Edge(origin, b);
            Edge(b, c);
            Edge(c, d);
            Edge(d, origin);
            return true;

            bool Corner(int px, int py, out Vector2 screen)
            {
                var position = ZGame.PxToWorld(px, py);
                position.y = height;
                return Project(position, out screen);
            }

            void Edge(Vector2 from, Vector2 to)
            {
                Line(from, to, OzUi.GM950, 6);
                Line(from, to, MarkColor, 3);
            }
        }

        bool Marker(Vector2 point, int number, bool repaint)
        {
            var rect = new Rect(point.x - 19, point.y - 12, 38, 24);
            if (repaint)
            {
                Fill(rect, Panel);
                Outline(rect, MarkColor, 2);
                marker.normal.textColor = MarkColor;
                GUI.Label(rect, $"#{number}", marker);
            }
            return rect.Contains(Event.current.mousePosition);
        }

        static void Line(Vector2 from, Vector2 to, Color color, float thickness)
        {
            var before = GUI.matrix;
            try
            {
                var delta = to - from;
                float angle = Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg;
                GUI.matrix = before * Matrix4x4.TRS(new Vector3(from.x, from.y, 0), Quaternion.Euler(0, 0, angle), Vector3.one);
                Fill(new Rect(0, -thickness / 2, delta.magnitude, thickness), color);
            }
            finally { GUI.matrix = before; }
        }

        static void Outline(Rect r, Color color, float thickness = 1)
        {
            Fill(new Rect(r.x, r.y, r.width, thickness), color);
            Fill(new Rect(r.x, r.yMax - thickness, r.width, thickness), color);
            Fill(new Rect(r.x, r.y, thickness, r.height), color);
            Fill(new Rect(r.xMax - thickness, r.y, thickness, r.height), color);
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

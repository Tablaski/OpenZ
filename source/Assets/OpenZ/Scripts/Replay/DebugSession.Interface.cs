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
        static readonly Color IntentInk = new Color32(255, 232, 118, 255);
        static readonly Color MarkColor = new Color(.90f, 1, .10f);
        static readonly Color Panel = OzUi.GM900;
        GUIStyle heading, label, button, primaryButton, selectedButton, panelFace, marker, textArea, playbackLabel, hoverLabel, intentLabel;
        GUIStyle introductionLink, reportHeading, reportGuideBody;
        const string DescriptionField = "DebugDescription";
        const float ReportHeight = 550f;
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
                var panel = new Rect(Mathf.Clamp(p.x, 8, Width - SideWidth - 8),
                    Mathf.Clamp(p.y, 8, Height - ReportHeight - 8), SideWidth, ReportHeight);
                var playback = PlaybackBounds;
                if (panel.Overlaps(playback))
                {
                    if (playback.yMin >= ReportHeight + 16) panel.y = playback.yMin - ReportHeight - 8;
                    else if (Width - playback.xMax >= SideWidth + 16) panel.x = playback.xMax + 8;
                    else if (playback.xMin >= SideWidth + 16) panel.x = playback.xMin - SideWidth - 8;
                    else if (Height - playback.yMax >= ReportHeight + 16) panel.y = playback.yMax + 8;
                }
                return panel;
            }
        }
        Rect UnitOrders
        {
            get
            {
                var side = Side;
                var rect = new Rect(14, 74, 320, 123);
                if (!rect.Overlaps(side) && !rect.Overlaps(PlaybackBounds) && !rect.Contains(unitClickPosition)) return rect;
                rect.x = Width - rect.width - 14;
                if (!rect.Overlaps(side) && !rect.Overlaps(PlaybackBounds) && !rect.Contains(unitClickPosition)) return rect;
                rect.x = 14;
                rect.y = side.yMax + 8;
                if (rect.Contains(unitClickPosition)) rect.y = unitClickPosition.y + 8;
                if (rect.yMax > Height - 8 || rect.Overlaps(PlaybackBounds))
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
                PlaybackBounds.width > 0 && (ControlsToggle.Contains(p) || IntentToggle.Contains(p) || FogToggle.Contains(p) ||
                showControls && Timeline.Contains(p))) || hud && hud.IsOverUi(position);
        }

        void OnGUI()
        {
            if (!game || world == null) return;
            var previous = GUI.matrix;
            var previousDepth = GUI.depth;
            GUI.matrix = Matrix4x4.Scale(new Vector3(Scale, Scale, 1));
            GUI.depth = -200;
            PrepareStyles();
            hoverHelp = null;
            try
            {
                if (capturingHighlights)
                {
                    if (clip != null && lens && Event.current.type == EventType.Repaint)
                    {
                        var markedFrame = clip.At(selectedTick);
                        DrawAiGroups(markedFrame);
                        BattlefieldHighlights(markedFrame, true);
                    }
                    return;
                }
                if (capturingIncidentImage)
                {
                    if (clip != null && lens && Event.current.type == EventType.Repaint)
                        DrawAiGroups(clip.At(report.triggerTick));
                    return;
                }
                var runtime = Multiplayer.DuelRuntime.Active ? Multiplayer.DuelRuntime.I : null;
                if (introducing && !pending) DrawIntroduction();
                else if (showingReportGuide && !pending) DrawReportGuide();
                else if (clip != null && !pending)
                {
                    var input = Event.current;
                    if (input.isKey && input.keyCode == KeyCode.Tab) input.Use();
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
                        if (HelpButton(new Rect(Width - 151, 73, 136, 24), "CANCEL REQUEST",
                            "Withdraw the request to pause the match for a debug report."))
                        {
                            runtime?.CancelPendingDebugPause();
                            Close(true);
                        }
                    }
                    else if (runtime?.DebugPaused == true)
                    {
                        DrawRemoteDebugPause(runtime);
                    }
                    else if (Time.unscaledTimeAsDouble < noticeUntil)
                    {
                        Notice(status);
                        if (savedPath != null && HelpButton(new Rect(Width - 151, 73, 136, 24), "OPEN FOLDER",
                            "Open the folder containing the saved report ZIP."))
                            OpenFolder(Path.GetDirectoryName(savedPath));
                    }
                }
                DrawHoverHelp();
            }
            finally { GUI.matrix = previous; GUI.depth = previousDepth; }
        }

        void DrawRemoteDebugPause(Multiplayer.DuelRuntime runtime)
        {
            bool canResume = runtime.IsHost && runtime.CanRecoverDebugPause;
            string name = string.IsNullOrEmpty(runtime.DebugPauseName) ? "A player" : runtime.DebugPauseName;
            var body = new GUIContent($"{name} paused the match to review a gameplay recording and write a bug report.\n\n" +
                (canResume ? "You can resume play for everyone from this screen."
                           : "The match will resume for everyone when the player submits or closes the report."));
            float boxWidth = Mathf.Min(520, Width - 24), textWidth = boxWidth - 40;
            float textHeight = label.CalcHeight(body, textWidth);
            float height = 68 + textHeight + (canResume ? 40 : 0);
            var box = new Rect((Width - boxWidth) * .5f, (Height - height) * .5f, boxWidth, height);
            if (Event.current.type == EventType.Repaint) Fill(new Rect(0, 0, Width, Height), new Color(0, 0, 0, .55f));
            DrawReplayPanel(box);
            GUI.Label(new Rect(box.x + 20, box.y + 14, textWidth, 26), "MATCH PAUSED FOR DEBUG", heading);
            GUI.Label(new Rect(box.x + 20, box.y + 47, textWidth, textHeight), body, label);
            if (canResume && HelpButton(new Rect(box.xMax - 164, box.yMax - 44, 144, 28), "RESUME MATCH",
                "End the debug pause and let everyone continue playing.", primaryButton)) runtime.EndDebugPause();
        }

        void DrawIntroduction()
        {
            string[] paragraphs =
            {
                $"Debug automatically sends the recorded match to ValKognito from local menus when multiplayer is idle, even without a report. You can review the last {DebugCapture.WindowSeconds} seconds locally at one frame per second. Each marked frame adds one screenshot to the report.",
                "When you spot a bug, press Tab twice quickly to pause and open a report. Highlight the relevant units and areas and describe what happened so the reviewer knows where to look and what to check.",
                "Submitting saves a separate ZIP with your notes and screenshots. The full match is saved once when recording ends. Both are queued for delivery.\n\n" + DebugDirectory,
                "Click DEBUG MODE to stop and save the current recording. Turning it on again starts a new recording.",
                ReportDiscussion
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
            if (GUI.Button(new Rect(box.xMax - 108, box.yMax - 37, 88, 25), "OK", primaryButton))
            {
                introductionSeen = true;
                PlayerPrefs.SetInt(OzForkPreferences.DebugIntroductionSeenKey, 1);
                PlayerPrefs.Save();
                Close(true);
            }
        }

        static readonly (GUIContent Heading, GUIContent Body)[] ReportGuide =
        {
            (new GUIContent("Inspect units"), new GUIContent("Click a unit to see its recorded order, path, health and attack range. Shift-click to add or remove units from the selection. Click empty ground to clear it. INTENTS shows what selected units were trying to do. Use your camera controls to move around and drag the report title to move its panel.")),
            (new GUIContent("Mark the problem"), new GUIContent("Highlight the units and areas that matter and describe the problem so the reviewer can find it. Double-click a unit to toggle its highlight. Left-drag to draw an area. Double-click its number to remove it. Highlights follow the selected time. Use UNDO, REDO or CLEAR to edit them.")),
            (new GUIContent("Review the recording"), new GUIContent($"Review the last {DebugCapture.WindowSeconds} seconds locally. Each marked frame sends one screenshot. Drag the timeline to rewind or jump ahead. Play/Pause or Space toggles playback outside the description. Adjust SPEED from 0.25x to 4x. FIRST FRAME jumps to the start. TO INCIDENT restores the incident time and camera. HIDE CONTROLS hides the playback bar.")),
            (new GUIContent("Fog of war"), new GUIContent("In solo and local skirmish, FOG OF WAR can hide or restore the fog caused by radar loss. The control is greyed out in multiplayer and whenever radar loss is not currently causing fog.")),
            (new GUIContent("Submit or cancel"), new GUIContent("Choose categories and describe what you did, what you expected and what happened. SUBMIT REPORT returns you to the match and queues automatic delivery to ValKognito. Use OPEN FOLDER to find your ZIP. Click CANCEL or press Tab twice quickly to discard the draft and resume the match."))
        };
        const string ReportDiscussion = "Discuss your report with ValKognito in #openz-vk-fork on the ZZone Discord server.";
        readonly List<(Rect Bounds, GUIContent Text, GUIStyle Style)> reportGuideLayout = new List<(Rect, GUIContent, GUIStyle)>();
        float reportGuideWidth, reportGuideHeight;

        void DrawReportGuide()
        {
            float boxWidth = Mathf.Min(600, Width - 24), textWidth = boxWidth - 40;
            if (reportGuideWidth != textWidth) LayoutReportGuide(textWidth);
            var box = new Rect((Width - boxWidth) * .5f, (Height - reportGuideHeight) * .5f, boxWidth, reportGuideHeight);
            if (Event.current.type == EventType.Repaint) Fill(new Rect(0, 0, Width, Height), new Color(0, 0, 0, .45f));
            DrawReplayPanel(box);
            GUI.Label(new Rect(box.x + 20, box.y + 13, textWidth, 26), "USING THE DEBUG REPORT", heading);
            if (Event.current.type == EventType.Repaint)
            {
                foreach (var item in reportGuideLayout)
                {
                    var bounds = item.Bounds;
                    bounds.position += new Vector2(box.x + 20, box.y);
                    GUI.Label(bounds, item.Text, item.Style);
                }
            }
            if (GUI.Button(new Rect(box.xMax - 108, box.yMax - 37, 88, 25), "OK", primaryButton))
            {
                showingReportGuide = false;
                PlayerPrefs.SetInt(OzForkPreferences.DebugReportGuideSeenKey, 1);
                PlayerPrefs.Save();
            }
        }

        void LayoutReportGuide(float width)
        {
            reportGuideWidth = width;
            reportGuideLayout.Clear();
            float lineHeight = Mathf.Ceil(reportGuideBody.lineHeight) + 4f;
            float titleHeight = Mathf.Ceil(reportHeading.lineHeight) + 4f;
            float space = reportGuideBody.CalcSize(new GUIContent(" ")).x;
            float y = 44f;
            foreach (var section in ReportGuide)
            {
                reportGuideLayout.Add((new Rect(0, y, width, titleHeight), section.Heading, reportHeading));
                y += titleHeight;
                AddParagraph(section.Body.text);
                y += 10f;
            }
            AddParagraph(ReportDiscussion);
            reportGuideHeight = y + 47f;

            void AddParagraph(string text)
            {
                var words = text.Split(' ').Select(word => new GUIContent(word)).ToArray();
                var widths = Array.ConvertAll(words, word => reportGuideBody.CalcSize(word).x);
                for (int first = 0; first < words.Length;)
                {
                    int end = first + 1;
                    float wordsWidth = widths[first];
                    while (end < words.Length && wordsWidth + widths[end] + space * (end - first) <= width)
                        wordsWidth += widths[end++];

                    int gaps = end - first - 1;
                    float gap = end < words.Length && gaps > 0 ? (width - wordsWidth) / gaps : space;
                    float x = 0;
                    for (; first < end; first++)
                    {
                        reportGuideLayout.Add((new Rect(x, y, widths[first], lineHeight), words[first], reportGuideBody));
                        x += widths[first] + gap;
                    }
                    y += lineHeight;
                }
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
            reportHeading = new GUIStyle(label) { fontStyle = FontStyle.Bold, wordWrap = false, padding = new RectOffset() };
            reportHeading.normal.textColor = OzUi.Amber;
            reportGuideBody = new GUIStyle(label) { wordWrap = false, clipping = TextClipping.Overflow, padding = new RectOffset() };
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

        void Notice(string text)
        {
            var box = new Rect(Width - 235, 39, 223, 28);
            DrawReplayPanel(box);
            GUI.Label(new Rect(box.x + 9, box.y + 4, box.width - 18, 20), text, label);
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

        static readonly GUIContent[] ReportHighlightInstructions =
        {
            new GUIContent("Double-click a unit to add or remove its highlight."),
            new GUIContent("Left-click and drag on the map to draw an area."),
            new GUIContent("Double-click an area's number to remove it."),
            new GUIContent("Shift-click to add or remove a unit in the selection.")
        };
        static readonly GUIContent ReportDelivery = new GUIContent("Sent to ValKognito from local menus.");
        static readonly GUIContent ReportDiscussionText = new GUIContent(ReportDiscussion);

        void ReportPanel()
        {
            var side = Side;
            DrawReplayPanel(side);
            var grip = new Rect(side.x + 3, side.y + 3, side.width - 6, 33);
            GUI.Label(new Rect(side.x + 14, side.y + 7, side.width - 28, 30), "DEBUG REPORT", heading);
            DragReport(grip, side);

            float x = side.x + 14, width = side.width - 28;
            GUI.enabled = saving == null;
            HelpLabel(new Rect(x, side.y + 42, width, 24),
                "CATEGORY", "Select any categories that describe the issue.", reportHeading);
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

            const float actionHeight = 29f;
            float discussionHeight = ReportTextHeight(ReportDiscussionText, width);
            float discussionY = side.yMax - discussionHeight - 12;
            float submitY = discussionY - actionHeight - 6;
            float deliveryHeight = ReportTextHeight(ReportDelivery, width);
            float deliveryY = submitY - deliveryHeight - 6;
            float highlightButtonsY = deliveryY - actionHeight - 9;
            float hintY = highlightButtonsY - 5;
            for (int i = ReportHighlightInstructions.Length - 1; i >= 0; i--)
            {
                var instruction = ReportHighlightInstructions[i];
                float height = ReportTextHeight(instruction, width);
                hintY -= height;
                GUI.Label(new Rect(x, hintY, width, height), instruction, label);
            }
            float toolsY = hintY - 24;
            float descriptionY = side.y + (modernAi || aiMap || generatedMap ? 139 : 104);
            const string descriptionHelp = "Describe what you did, what you expected, and what happened. Mention the units or locations involved.";
            HelpLabel(new Rect(x, descriptionY, width, 24), "WHAT HAPPENED?", descriptionHelp, reportHeading);
            var field = new Rect(x, descriptionY + 26, width, toolsY - descriptionY - 36);
            Fill(field, OzUi.GM950);
            Outline(field, EditingText ? OzUi.Amber : OzUi.GM600);
            GUI.SetNextControlName(DescriptionField);
            description = GUI.TextArea(field, description, 4000, textArea);
            if (!EditingText) HelpArea(field, descriptionHelp);

            GUI.Label(new Rect(x, toolsY, width, 24), "HIGHLIGHTS", reportHeading);

            var action = new Rect(x, highlightButtonsY, (width - 12) / 3, actionHeight);
            bool editable = GUI.enabled;
            GUI.enabled = editable && highlightHistoryPosition > 0;
            if (HelpButton(action, "UNDO", "Undo the last highlight change.")) UndoHighlightEdit();
            action.x += action.width + 6;
            GUI.enabled = editable && highlightHistoryPosition < highlightHistory.Count;
            if (HelpButton(action, "REDO", "Redo the last undone highlight change.")) RedoHighlightEdit();
            action.x += action.width + 6;
            GUI.enabled = editable && marks.Count > 0;
            if (HelpButton(action, "CLEAR", "Clear all highlights. Undo restores them."))
                ApplyHighlightEdit(marks.ToArray(), Array.Empty<DebugMark>());
            GUI.enabled = editable;

            var delivery = new Rect(x, deliveryY, width, deliveryHeight);
            GUI.Label(delivery, ReportDelivery, label);
            HelpArea(delivery, "The ZIP contains highlights and screenshots. The match is sent separately.");
            float footerWidth = (width - 8) / 2;
            bool keyboardEvent = Event.current.isKey;
            if (HelpButton(new Rect(x, submitY, footerWidth, actionHeight), "CANCEL", "Discard this draft and return to the match. You can also press Tab twice quickly.") && !keyboardEvent)
                Close(true);
            if (HelpButton(new Rect(x + footerWidth + 8, submitY, footerWidth, actionHeight), "SUBMIT REPORT",
                "Resume the match now. Save the ZIP locally and send it to ValKognito from a local menu when multiplayer is idle.", primaryButton) && !keyboardEvent)
                SubmitReport();
            GUI.Label(new Rect(x, discussionY, width, discussionHeight), ReportDiscussionText, label);
            GUI.enabled = true;
        }

        float ReportTextHeight(GUIContent text, float width) =>
            Mathf.Ceil(Mathf.Max(label.CalcHeight(text, width), label.lineHeight + label.padding.vertical)) + 4f;

        void DrawUnitOrders(DebugFrame frame)
        {
            var unit = frame.objects.FirstOrDefault(item => item.id == selectedUnit && !item.destroyed);
            if (unit == null) return;
            var panel = UnitOrders;
            DrawReplayPanel(panel);
            GUI.Label(new Rect(panel.x + 12, panel.y + 7, panel.width - 24, 28), "RECORDED ORDER", heading);
            string unitName = UnitInfo.Name(unit.type);
            var order = InspectedUnit(frame, unit).order switch
            {
                null => "Order unavailable",
                nameof(Sim.WpMode.None) => "No current order",
                _ => unit.order
            };
            string recordedOrder = $"{unitName} #{unit.id}: {order}";
            HelpLabel(new Rect(panel.x + 12, panel.y + 38, panel.width - 24, 34), recordedOrder, recordedOrder, label);
            if (unit.maxHp > 0)
                GUI.Label(new Rect(panel.x + 12, panel.y + 72, panel.width - 24, 21), $"HP  {unit.hp} / {unit.maxHp}", label);
            var groups = frame.aiGroups?.Where(group => Array.IndexOf(group.members, unit.id) >= 0)
                .Select(group => group.id).ToArray();
            if (groups?.Length > 0)
                GUI.Label(new Rect(panel.x + 12, panel.y + 96, panel.width - 24, 21),
                    "AI groups  " + string.Join(", ", groups), label);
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
        const float PlaybackPanelHeight = 88f, PlaybackToggleHeight = 28f, PlaybackMargin = 10f;
        readonly List<Rect> playbackObstacles = new List<Rect>(12);
        int playbackLayoutFrame = -1;
        Rect playbackBounds;
        int speedIndex;
        bool showControls;

        Rect PlaybackBounds
        {
            get
            {
                if (playbackLayoutFrame == Time.frameCount) return playbackBounds;
                playbackLayoutFrame = Time.frameCount;
                playbackObstacles.Clear();
                Rect command = default, factories = default;
                if (hud) hud.DebugPlaybackObstacles(playbackObstacles, Scale, out command, out factories);
                playbackBounds = PlacePlayback(command, factories);
                return playbackBounds;
            }
        }

        Rect PlacePlayback(Rect command, Rect factories)
        {
            const float minWidth = 342f, maxWidth = 720f, height = PlaybackPanelHeight + 6 + PlaybackToggleHeight;
            float bottom = command.height > 0 ? command.yMin - PlaybackMargin : Height - 68;
            float y = Mathf.Clamp(bottom - height, PlaybackMargin, Height - height - PlaybackMargin);
            float preferredX = Mathf.Max(PlaybackMargin, factories.xMax + PlaybackMargin);
            var preferred = FindRoomAt(y, preferredX);
            if (preferred.width >= minWidth) return preferred;
            var alternate = FindRoomAt(y, PlaybackMargin);
            if (alternate.width >= minWidth) return alternate;

            var best = default(Rect);
            float bestDistance = float.PositiveInfinity;
            foreach (var obstacle in playbackObstacles)
            {
                Consider(obstacle.yMin - height - PlaybackMargin);
                Consider(obstacle.yMax + PlaybackMargin);
            }
            return best;

            void Consider(float row)
            {
                float distance = Mathf.Abs(row - y);
                if (distance >= bestDistance || row < PlaybackMargin || row + height > Height - PlaybackMargin) return;
                var candidate = FindRoomAt(row, preferredX);
                if (candidate.width < minWidth) candidate = FindRoomAt(row, PlaybackMargin);
                if (candidate.width < minWidth) return;
                best = candidate;
                bestDistance = distance;
            }

            Rect FindRoomAt(float row, float left)
            {
                var result = From(left);
                if (result.width >= minWidth) return result;
                foreach (var obstacle in playbackObstacles)
                {
                    float x = obstacle.xMax + PlaybackMargin;
                    if (x < left || result.width >= minWidth && x >= result.xMin) continue;
                    var slot = From(x);
                    if (slot.width >= minWidth) result = slot;
                }
                return result;

                Rect From(float x)
                {
                    float right = Width - PlaybackMargin;
                    foreach (var obstacle in playbackObstacles)
                    {
                        if (row + height <= obstacle.yMin - PlaybackMargin || row >= obstacle.yMax + PlaybackMargin ||
                            x >= obstacle.xMax + PlaybackMargin) continue;
                        right = Mathf.Min(right, obstacle.xMin - PlaybackMargin);
                    }
                    return new Rect(x, row, Mathf.Clamp(right - x, 0, maxWidth), height);
                }
            }
        }

        Rect Timeline
        {
            get { var bounds = PlaybackBounds; bounds.height = PlaybackPanelHeight; return bounds; }
        }

        Rect PlaybackToggle(float left, float width)
        {
            var bounds = PlaybackBounds;
            float fit = Mathf.Min(1, bounds.width / 422f);
            return new Rect(bounds.x + left * fit, bounds.yMax - PlaybackToggleHeight, width * fit, PlaybackToggleHeight);
        }

        Rect ControlsToggle => PlaybackToggle(0, 150);
        Rect IntentToggle => PlaybackToggle(158, 128);
        Rect FogToggle => PlaybackToggle(294, 128);

        void ResetPlaybackControls()
        {
            showControls = true;
            speedIndex = Array.IndexOf(ReplayPlayback.Speeds, 1f);
        }

        void DrawPlayback()
        {
            if (!CanReviewHistory || PlaybackBounds.width == 0) return;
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
                var play = new Rect(x, y, 44, 29);
                var start = new Rect(x + 50, y, 90, 29);
                var trigger = new Rect(x + 146, y, 100, 29);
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
                if (ReplayButton(start, "FIRST FRAME", "Jump to the earliest captured moment.")) Seek(FirstReplayTick);
                if (ReplayButton(trigger, "TO INCIDENT", "Return to the incident and restore the camera position from that moment."))
                    BackToTrigger();

                float speedX = x + 256;
                float speedWidth = panel.xMax - speedX - 10;
                float sliderX = speedWidth >= 134 ? speedX + 52 : speedX;
                if (sliderX > speedX) GUI.Label(new Rect(speedX, y + 2, 52, 24), "SPEED", label);
                var speedTrack = new Rect(sliderX, y + 4, panel.xMax - sliderX - 48, 17);
                int lastSpeed = ReplayPlayback.Speeds.Length - 1;
                Fill(new Rect(speedTrack.x + 1, speedTrack.center.y - 2, speedTrack.width - 2, 4), OzUi.GM600);
                float handle = Mathf.Lerp(speedTrack.x + 1, speedTrack.xMax - 1, speedIndex / (float)lastSpeed);
                Fill(new Rect(handle - 3, speedTrack.center.y - 5, 6, 10), OzUi.Amber);
                if (TrackInput(speedTrack, lastSpeed) is long rate) speedIndex = (int)rate;
                HelpArea(new Rect(speedX, y, speedWidth, 25), "Set playback speed from 0.25x slow motion to 4x fast-forward. 1x is normal speed.");
                GUI.Label(new Rect(panel.xMax - 43, y + 2, 39, 24),
                    ReplayPlayback.RateLabel(ReplayPlayback.Speeds[speedIndex]), label);

                GUI.Label(new Rect(x, panel.y + 4, panel.width - 163, 23), "DEBUG PLAYBACK", reportHeading);
                HelpLabel(new Rect(panel.xMax - 151, panel.y + 4, 141, 23),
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
            if (Event.current.type == EventType.Repaint)
            {
                foreach (var frame in clip.Visuals.Frames)
                    Fill(new Rect(TickX(track, frame.Tick) - 1, track.center.y - 3, 2, 6), OzUi.GM600);
                foreach (var mark in marks)
                    if (!mark.removed) Fill(new Rect(TickX(track, mark.tick) - 2, track.y + 1, 4, track.height - 2), MarkColor);
            }
            DrawPlayhead(track);
            if (TrackInput(track, report.triggerTick - FirstReplayTick) is long offset) Seek(FirstReplayTick + offset);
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
            (float)((tick - FirstReplayTick) / (double)Math.Max(1L, report.triggerTick - FirstReplayTick)));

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
        const double DoubleClickSeconds = .4;
        Vector2 battlefieldPress, unitClickPosition;
        int battlefieldControl, lastClickedUnit = -1;
        double lastBattlefieldClickAt;
        bool draggedOnBattlefield, additiveClick;
        DebugMark pressedArea, lastClickedArea;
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
                DrawAiGroups(frame);
                foreach (var unit in frame.objects)
                {
                    if (!unit.mobile || unit.destroyed || !Project(unit, out var p)) continue;
                    if (!ShowingIncident && !HasHistoricalModel(unit))
                        Fill(new Rect(p.x - 4, p.y - 4, 8, 8), TeamColors.Of((Team)unit.owner));
                    if (IsRecordedSelected(unit.id)) DrawRecordedStatus(frame, unit, p);
                }
            }

            Vector2 screen = e.mousePosition * Scale;
            bool onUi = OverPanel(new Vector2(screen.x, Screen.height - screen.y));
            bool click = e.button == 0 && (e.type == EventType.MouseDown || e.type == EventType.MouseUp);
            DebugMark pointedArea = repaint || click && !onUi ? BattlefieldHighlights(frame, repaint) : null;
            if (repaint)
            {
                if (!onUi && saving == null && pointedArea != null)
                    hoverHelp = "Double-click to remove this area.";
                if (!onUi && areaStart is Vector2Int preview && GroundPoint(e.mousePosition, areaHeight, out var end))
                    DrawArea(preview.x, preview.y, end.x, end.y, areaHeight, out _);
            }
            ReadBattlefieldInput(control, frame, onUi, pointedArea);
        }

        void DrawAiGroups(DebugFrame frame)
        {
            if (frame.aiGroups == null) return;
            var screen = new Rect(0, 0, Width, Height);
            foreach (var group in frame.aiGroups)
            {
                var min = new Vector2(Width, Height);
                var max = Vector2.zero;
                int count = 0;
                foreach (var unit in frame.objects)
                {
                    if (unit.destroyed || Array.IndexOf(group.members, unit.id) < 0 ||
                        !reviewFogHidden && world.Get(unit.id) is Sim.ZObject live && OzFogOfWar.Covers(live) ||
                        !Project(unit, out var p) || !screen.Contains(p)) continue;
                    min = Vector2.Min(min, p);
                    max = Vector2.Max(max, p);
                    count++;
                }
                if (count < 2) continue;

                var a = min - new Vector2(16, 16);
                var b = max + new Vector2(16, 16);
                DrawGroupEdge(a, new Vector2(b.x, a.y));
                DrawGroupEdge(new Vector2(b.x, a.y), b);
                DrawGroupEdge(b, new Vector2(a.x, b.y));
                DrawGroupEdge(new Vector2(a.x, b.y), a);

                var chip = new Rect(Mathf.Clamp(a.x, 0, Width - 62), Mathf.Max(0, a.y - 20), 62, 20);
                Fill(chip, OzUi.GM950);
                GUI.Label(chip, group.id, label);
            }
        }

        static void DrawGroupEdge(Vector2 start, Vector2 end)
        {
            var edge = end - start;
            float length = edge.magnitude;
            var direction = edge.normalized;
            for (float offset = 0; offset < length; offset += 12)
            {
                var from = start + direction * offset;
                var to = start + direction * Mathf.Min(length, offset + 7);
                Line(from, to, Color.black, 4);
                Line(from, to, Color.white, 2);
            }
        }

        DebugMark BattlefieldHighlights(DebugFrame frame, bool repaint)
        {
            DebugMark pointedArea = null;
            int areaNumber = 0;
            foreach (var mark in marks.Where(item => item.tick <= selectedTick).GroupBy(item => item.number)
                .OrderBy(group => group.Key).Select(group => group.OrderByDescending(item => item.tick).First()))
            {
                if (mark.removed) continue;
                if (mark.unit < 0)
                {
                    areaNumber++;
                    if (DrawArea(mark.x, mark.y, mark.endX, mark.endY, mark.areaHeight, out var origin) &&
                        Marker(origin, areaNumber, repaint, "A"))
                        pointedArea = mark;
                    continue;
                }
                var unit = frame.objects.FirstOrDefault(item => item.id == mark.unit && !item.destroyed);
                if (unit == null || !Project(unit, out var p)) continue;
                if (repaint)
                {
                    Outline(new Rect(p.x - 17, p.y - 17, 34, 34), OzUi.GM950, 5);
                    Outline(new Rect(p.x - 16, p.y - 16, 32, 32), MarkColor, 3);
                }
                Marker(p + new Vector2(23, -19), mark.number, repaint);
            }
            return pointedArea;
        }

        void SelectRecordedUnit(DebugFrame frame, Vector2 position, bool addToSelection)
        {
            DebugUnit picked = null;
            float distance = 24 * 24;
            foreach (var unit in frame.objects)
            {
                if (!unit.mobile || unit.destroyed || !Project(unit, out var point)) continue;
                float square = (point - position).sqrMagnitude;
                if (square < distance) { picked = unit; distance = square; }
            }
            double now = Time.unscaledTimeAsDouble;
            if (picked != null && picked.id == lastClickedUnit && now - lastBattlefieldClickAt <= DoubleClickSeconds)
            {
                MarkUnit(picked);
                ResetBattlefieldClick();
                return;
            }
            lastClickedUnit = picked?.id ?? -1;
            lastClickedArea = null;
            lastBattlefieldClickAt = now;
            unitClickPosition = position;
            if (!addToSelection) selectedUnits.Clear();
            if (picked != null)
            {
                if (!selectedUnits.Remove(picked.id)) selectedUnits.Add(picked.id);
            }
            selectedUnit = selectedUnits.Count > 0 ? selectedUnits[selectedUnits.Count - 1] : -1;
            inspectionSelection++;
        }

        void DrawRecordedStatus(DebugFrame frame, DebugUnit unit, Vector2 point)
        {
            if (point.x < 0 || point.x > Width || point.y < 0 || point.y > Height) return;
            var bar = new Rect(point.x - 20, point.y - 19, 40, 5);
            if (unit.maxHp > 0)
            {
                Fill(bar, TrackBacking);
                Fill(new Rect(bar.x + 1, bar.y + 1, (bar.width - 2) * Mathf.Clamp01(unit.hp / (float)unit.maxHp), 3),
                    OzUi.HpBar);
            }
            if (!showIntents) return;
            var text = new GUIContent(InspectedUnit(frame, unit).intent ?? "Intent unavailable");
            float width = Mathf.Ceil(intentLabel.CalcSize(text).x) + 2;
            float height = Mathf.Ceil(intentLabel.CalcHeight(text, width)) + 3f;
            var chip = new Rect(Mathf.Clamp(point.x - width * .5f, 0, Width - width), bar.y - height - 3, width, height);
            GUI.Label(chip, text, intentLabel);
        }

        void ReadBattlefieldInput(int id, DebugFrame frame, bool onUi, DebugMark pointedArea)
        {
            var e = Event.current;
            if (e.type == EventType.MouseDown && (onUi || e.button != 0)) ResetBattlefieldClick();
            switch (e.GetTypeForControl(id))
            {
                case EventType.MouseDown when !onUi && saving == null && GUIUtility.hotControl == 0 && e.button == 0:
                    battlefieldControl = GUIUtility.hotControl = id;
                    battlefieldPress = e.mousePosition;
                    pressedArea = pointedArea;
                    additiveClick = OzBindings.AdditiveSelectionHeld(Keyboard.current);
                    GUI.FocusControl(null);
                    e.Use();
                    break;
                case EventType.MouseDrag when battlefieldControl == id && e.button == 0:
                    UpdateBattlefieldDrag(e.mousePosition);
                    e.Use();
                    break;
                case EventType.MouseUp when battlefieldControl == id && e.button == 0:
                    UpdateBattlefieldDrag(e.mousePosition);
                    if (!onUi && saving == null)
                    {
                        if (pressedArea != null)
                        {
                            if (!draggedOnBattlefield && pressedArea == pointedArea) ClickArea(pressedArea);
                            else ResetBattlefieldClick();
                        }
                        else if (draggedOnBattlefield) FinishArea(e.mousePosition);
                        else SelectRecordedUnit(frame, e.mousePosition, additiveClick);
                    }
                    else ResetBattlefieldClick();
                    ResetBattlefieldGesture();
                    e.Use();
                    break;
            }
        }

        void UpdateBattlefieldDrag(Vector2 position)
        {
            if (draggedOnBattlefield || (position - battlefieldPress).sqrMagnitude < AreaDragThreshold * AreaDragThreshold) return;
            draggedOnBattlefield = true;
            ResetBattlefieldClick();
            if (pressedArea != null || !StartArea(battlefieldPress, out var start)) return;
            reading = false;
            areaStart = start;
        }

        void ClickArea(DebugMark area)
        {
            double now = Time.unscaledTimeAsDouble;
            if (area == lastClickedArea && now - lastBattlefieldClickAt <= DoubleClickSeconds)
            {
                ApplyHighlightEdit(new[] { area }, Array.Empty<DebugMark>());
                ResetBattlefieldClick();
                return;
            }
            lastClickedUnit = -1;
            lastClickedArea = area;
            lastBattlefieldClickAt = now;
        }

        void ResetBattlefieldClick()
        {
            lastClickedUnit = -1;
            lastClickedArea = null;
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

        const int HighlightHistoryLimit = 50;
        readonly List<(DebugMark[] Removed, DebugMark[] Added)> highlightHistory = new(HighlightHistoryLimit);
        int highlightHistoryPosition;

        DebugMark CurrentUnitMark(int unit) => marks.Where(mark => mark.unit == unit && mark.tick <= selectedTick)
            .OrderByDescending(mark => mark.tick).FirstOrDefault();

        void MarkUnit(DebugUnit unit)
        {
            var current = CurrentUnitMark(unit.id);
            var reference = current ?? marks.FirstOrDefault(mark => mark.unit == unit.id);
            PutMark(new DebugMark { number = reference?.number ?? nextMark++, unit = unit.id, tick = selectedTick,
                label = unit.type, removed = current != null && !current.removed });
        }

        void PutMark(DebugMark mark)
        {
            reading = false;
            playTick = selectedTick;
            views[mark] = (cameraView.focus, cameraView.height, lens.transform.position,
                lens.transform.rotation, lens.fieldOfView, reviewFogHidden);
            ApplyHighlightEdit(marks.Where(item => item.number == mark.number && item.tick == mark.tick).ToArray(), new[] { mark });
        }

        void ApplyHighlightEdit(DebugMark[] removed, DebugMark[] added)
        {
            if (removed.Length == 0 && added.Length == 0) return;
            ReplaceHighlights(removed, added);
            highlightHistory.RemoveRange(highlightHistoryPosition, highlightHistory.Count - highlightHistoryPosition);
            if (highlightHistory.Count == HighlightHistoryLimit) highlightHistory.RemoveAt(0);
            highlightHistory.Add((removed, added));
            highlightHistoryPosition = highlightHistory.Count;
        }

        void UndoHighlightEdit()
        {
            var edit = highlightHistory[--highlightHistoryPosition];
            ReplaceHighlights(edit.Added, edit.Removed);
        }

        void RedoHighlightEdit()
        {
            var edit = highlightHistory[highlightHistoryPosition++];
            ReplaceHighlights(edit.Removed, edit.Added);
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

        bool Marker(Vector2 point, int number, bool repaint, string prefix = "#")
        {
            var rect = new Rect(point.x - 19, point.y - 12, 38, 24);
            if (repaint)
            {
                Fill(rect, Panel);
                Outline(rect, MarkColor, 2);
                marker.normal.textColor = MarkColor;
                GUI.Label(rect, $"{prefix}{number}", marker);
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

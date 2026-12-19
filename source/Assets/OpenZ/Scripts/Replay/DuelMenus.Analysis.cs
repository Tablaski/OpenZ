using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Threading.Tasks;
using OpenZ.Replay;
using OpenZ.Sim;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace OpenZ.Multiplayer
{
    public sealed partial class DuelMenus
    {
        string apiKey = "", apiModel = "", apiPrompt;
        AnalysisApi.Provider apiProvider;
        string apiBase = "";
        bool apiSettings;
        Task<AnalysisNotes> apiTask;
        System.Threading.CancellationTokenSource apiCancellation;

        void BuildApiSettings()
        {
            var panel = Panel("AI COMMENTARY", 72, 131, 1776, 810);
            Label(panel, matchAnalysis.Info.map + "   " + matchAnalysis.Info.id, 36, 82, 1550, 20, OzUi.Ink);
            bool custom = apiProvider == AnalysisApi.Provider.Compatible;
            bool edit = apiTask == null;
            void ProviderButton(string title, int x, int width, AnalysisApi.Provider provider) =>
                Button(panel, title, x, 137, width, () => ChangeProvider(provider), apiProvider == provider, enabled: edit);
            ProviderButton("OPENAI", 36, 245, AnalysisApi.Provider.OpenAI);
            ProviderButton("ANTHROPIC", 300, 248, AnalysisApi.Provider.Anthropic);
            ProviderButton("OPENAI COMPATIBLE", 567, 430, AnalysisApi.Provider.Compatible);
            InputField apiAddress = null;
            if (custom)
            {
                apiAddress = Input(panel, "BASE URL (INCLUDE VERSION) OR FULL CHAT COMPLETIONS URL", 36, 253, 1050, apiBase,
                    value => apiBase = value, 512);
                apiAddress.interactable = edit;
                void Preset(string title, int x, int y, string url) =>
                    Button(panel, title, x, y, 273, () => ChangeProvider(apiProvider, url), apiBase == url, enabled: edit);
                Preset("GEMINI", 1110, 198, "https://generativelanguage.googleapis.com/v1beta/openai");
                Preset("OPENROUTER", 1400, 198, "https://openrouter.ai/api/v1");
                Preset("OLLAMA", 1110, 270, "http://localhost:11434/v1");
                Preset("LM STUDIO", 1400, 270, "http://localhost:1234/v1");
            }
            Input(panel, "MODEL ID", 36, 382, 660, apiModel, value => apiModel = value, 100).interactable = edit;
            var password = Input(panel, custom ? "API KEY (OPTIONAL ON LOCALHOST)" : "API KEY (MEMORY ONLY)",
                720, 382, 953, "", value => apiKey = value, 512);
            password.contentType = UnityEngine.UI.InputField.ContentType.Password;
            password.SetTextWithoutNotify(apiKey);
            password.interactable = edit;
            if (custom) apiAddress.onValueChanged.AddListener(_ =>
            {
                apiKey = "";
                password.SetTextWithoutNotify("");
            });
            string provider = custom ? "the URL above" : apiProvider.ToString();
            Label(panel, $"Send {apiPrompt.Length:N0} characters to {provider} including rules, events and 15-second snapshots.",
                36, 470, 1670, 20, OzUi.Ink);
            Label(panel, "Your provider may charge for this request. The key is cleared when you leave this match.", 36, 515, 1670, 19, OzUi.Muted);
            Label(panel, apiTask == null ? analysisNotice : "Waiting for commentary...", 36, 589, 1670, 18, OzUi.Amber);
            Button(panel, "BACK", 36, 696, 212, () =>
            {
                apiSettings = false;
                apiPrompt = null;
                dirty = true;
            }, enabled: apiTask == null);
            Button(panel, "CLEAR KEY", 268, 696, 243, () => { apiKey = ""; dirty = true; }, enabled: apiTask == null);
            Button(panel, apiTask == null ? "SEND AND GENERATE" : "CANCEL REQUEST", 1098, 696, 560, () =>
            {
                if (apiTask != null) { apiCancellation.Cancel(); return; }
                apiCancellation = new System.Threading.CancellationTokenSource();
                apiTask = AnalysisApi.Request(apiProvider, apiBase, apiModel.Trim(), apiKey, apiPrompt, matchAnalysis, apiCancellation.Token);
                dirty = true;
            }, true);
        }

        void ChangeProvider(AnalysisApi.Provider provider, string url = "")
        {
            if (apiProvider == provider && (url == "" || apiBase == url)) return;
            apiProvider = provider;
            apiBase = url;
            analysisNotice = "";
            apiKey = apiModel = "";
            dirty = true;
        }

        bool analysisTab, analysisPlaying, commentary, mapOnly, summaryOpen;
        Vector2 analysisCenter = new Vector2(.5f, .5f);
        string bookmarkPath;
        readonly List<long> bookmarks = new();
        void ToggleBookmark()
        {
            long tick = matchAnalysis.Frames[analysisIndex].tick;
            if (!bookmarks.Remove(tick)) bookmarks.Add(tick);
            bookmarks.Sort();
            File.WriteAllLines(bookmarkPath, bookmarks.Select(t => t.ToString()));
            logFilter = bookmarks.Count > 0 ? Filters.Length - 1 : 0;
            FilterAnalysis();
            SwitchLog(false);
            eventPage = Math.Max(0, bookmarks.IndexOf(tick)) / Rows;
        }

        string analysisPath, deletePath, analysisNotice = "";
        FileInfo[] analysisFiles = Array.Empty<FileInfo>();
        AnalysisRecording matchAnalysis;
        Task<(AnalysisRecording match, (int width, int height, Color32[] pixels, MapLayer available) terrain)> analysisLoad;
        int analysisIndex, analysisPage, analysisSpeed = 1, eventPage;
        double analysisTime;
        Texture2D analysisTexture;
        Slider analysisSlider;
        RawImage analysisMap;
        int logFilter, focusUnit = -1;
        float mapZoom = 1;
        readonly List<(long tick, string text, int unit)> filteredEvents = new();
        static readonly string[] Filters = { "ALL", "KEY", "ORDERS", "CAPTURES", "GROUPS", "WARNINGS", "BOOKMARKS" };

        readonly bool[] hasFilter = new bool[Filters.Length];
        int LogCount => commentary ? comments.Length : filteredEvents.Count;
        int LogFrame(int i) => commentary ? FrameFor(comments[i].seconds, false) : FrameFor(filteredEvents[i].tick, true);

        void FilterAnalysis()
        {
            filteredEvents.Clear();
            eventPage = 0;
            Array.Clear(hasFilter,0,hasFilter.Length);
            foreach (var item in matchAnalysis.Events)
            {
                bool order = item.text.Contains("Order",StringComparison.Ordinal);
                bool group = item.text.StartsWith("Group ",StringComparison.Ordinal);
                int mask = 1;
                if (!order && !group) mask |= 2;
                if (order) mask |= 4;
                if (item.text.StartsWith("FlagCaptured") || item.text.StartsWith("Entered") || item.text.StartsWith("CannonPlaced")) mask |= 8;
                if (group) mask |= 16;
                if (item.text.StartsWith("Warning") || item.text.StartsWith("Error") || item.text.StartsWith("Exception")) mask |= 32;
                for (int i = 0; i < Filters.Length-1; i++) hasFilter[i] |= (mask & (1 << i)) != 0;
                if ((mask & (1 << logFilter)) != 0) filteredEvents.Add(item);
            }
            if (logFilter == Filters.Length-1)
                foreach (long tick in bookmarks) filteredEvents.Add((tick,"Bookmark",-1));
        }

        void FocusAnalysis(Vector2 center)
        {
            analysisCenter = center;
            float size = 1 / mapZoom;
            analysisMap.uvRect = new Rect(Mathf.Clamp(center.x - size / 2, 0, 1 - size),
                Mathf.Clamp(center.y - size / 2, 0, 1 - size), size, size);
        }

        void JumpEvent(int direction)
        {
            int total = LogCount;
            int low = 0, high = total;
            while (low < high)
            {
                int mid = (low + high) / 2;
                int frame = LogFrame(mid);
                if (frame < analysisIndex || (direction > 0 && frame == analysisIndex)) low = mid + 1;
                else high = mid;
            }
            int target = direction > 0 ? low : low - 1;
            if ((uint)target >= total) return;
            eventPage = target / Rows;
            SelectAnalysisEvent(target, LogFrame(target));
        }

        void SelectAnalysisEvent(int n, int frame)
        {
            analysisPlaying = false;
            focusedZone = -1;
            groupId = null;
            focusUnit = commentary ? -1 : filteredEvents[n].unit;
            SeekAnalysis(frame);
            analysisNotice = commentary ? comments[n].text : filteredEvents[n].text;
            dirty = true;
        }

        OzText timeLabel, analysisCaption;
        AnalysisNotes analysisNotes;
        AnalysisNotes.Comment[] comments => analysisNotes?.comments ?? Array.Empty<AnalysisNotes.Comment>();
        Task exportTask;
        string exportPath;
        AnalysisNotes pendingImport;
        static string MatchId(string path) => Path.GetFileNameWithoutExtension(path).Split('-').Last();
        const int Rows = 10;

        void CloseAnalysis()
        {
            apiCancellation?.Cancel();
            apiCancellation?.Dispose();
            apiCancellation = null;
            apiTask = null;
            apiSettings = false;
            apiKey = "";
            apiPrompt = null;
            if (analysisTexture) Destroy(analysisTexture);
            analysisTexture = null;
            if (symbols) Destroy(symbols);
            symbols = null;
            overlayMap = null;
            analysisPlaying = commentary = false;
            analysisIndex = eventPage = logFilter = 0;
            focusUnit = focusedZone = -1;
            groupId = null;
            mapZoom = 1;
            analysisCenter = new Vector2(.5f, .5f);
            mapOnly = summaryOpen = false;
            bookmarks.Clear();
            filteredEvents.Clear();
            analysisMap = null;
            matchAnalysis = null;
            analysisLoad = null;
            analysisPath = deletePath = null;
            analysisSlider = null;
            analysisNotes = null;
            pendingImport = null;
            analysisNotice = "";
        }

        void ShowAnalysisFiles()
        {
            CloseAnalysis();
            dirty = true;
            try
            {
                var folder = new DirectoryInfo(DebugSession.DebugDirectory);
                analysisFiles = folder.Exists ? folder.GetFiles("*.br").OrderByDescending(f => f.LastWriteTimeUtc).ToArray() : Array.Empty<FileInfo>();
                analysisPage = Math.Min(analysisPage, Math.Max(0, analysisFiles.Length - 1) / Rows);
            }
            catch (Exception ex) { analysisFiles = Array.Empty<FileInfo>(); analysisNotice = ex.Message; }
        }

        void LoadAnalysis(string path)
        {
            if (string.IsNullOrEmpty(path)) return;
            CloseAnalysis();
            analysisPath = path;
            var directory = Path.Combine(Application.streamingAssetsPath, DebugBrotli.FolderName);
            analysisLoad = Task.Run(() =>
            {
                var recording = AnalysisRecording.Load(path, directory);
                return (recording, AnalysisMap.Bake(recording));
            });
            dirty = true;
        }

        void BuildAnalysis()
        {
            if (apiSettings) { BuildApiSettings(); return; }
            if (summaryOpen && analysisNotes != null)
            {
                var summary = Panel("AI REVIEW", 72, 131, 1776, 810);
                Label(summary, analysisNotes.Identity, 32, 75, 1450, 21, OzUi.Amber);
                var content = Scroll(summary, 32, 124, 1700, 565, false, 600);
                var body = Hud.Label(content, "Summary", analysisNotes.summary, 20, OzUi.Ink).Body(0, 0, 1620);
                float height = Mathf.Ceil(body.preferredHeight) + 32;
                body.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height);
                content.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, Mathf.Max(600, height + 70));
                Button(summary, "BACK", 32, 713, 220, () => { summaryOpen = false; dirty = true; });
                return;
            }
            if (matchAnalysis != null) { BuildAnalysisPlayer(); return; }
            var panel = Panel("GAME ANALYSIS", 72, 131, 1776, 810);
            Label(panel, analysisLoad != null ? "Reading match..." : analysisNotice, 32, 66, 1690, 18, OzUi.Amber);
            if (deletePath != null)
            {
                Label(panel, File.Exists(deletePath + ".send") ? "Cancel the pending upload and delete this local recording and its notes?" : "Delete this local recording and its notes?", 42, 170, 1500, 23, OzUi.Ink);
                Label(panel, Path.GetFileName(deletePath), 42, 215, 1500, 18, OzUi.Muted);
                Button(panel, "CANCEL", 42, 290, 200, () => { deletePath = null; dirty = true; });
                Button(panel, "DELETE", 264, 290, 200, DeleteAnalysis);
                return;
            }
            if (analysisFiles.Length == 0) Label(panel, "No recordings yet. Enable Record game analysis in Gaming Options.", 32, 150, 1500, 20, OzUi.Ink);
            int i = 0;
            foreach (var file in analysisFiles.Skip(analysisPage * Rows).Take(Rows))
            {
                string path = file.FullName;
                int y = 110 + i++ * 57;
                var row = Button(panel, "", 32, y, 1502, () => LoadAnalysis(path), enabled: analysisLoad == null, height: 50);
                Label(row, file.LastWriteTime.ToString("yyyy-MM-dd HH:mm:ss"), 15, 13, 253, 18, OzUi.Ink);
                string title = file.Name;
                try
                {
                    var label = new FileInfo(path + ".label");
                    if (label.Exists && label.Length <= 1024) title = File.ReadAllText(label.FullName);
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { }
                ClipReplayText(Label(row, title, 284, 13, 515, 17, OzUi.Muted));
                Label(row, $"{file.Length / 1024.0:0.#} KiB", 1100, 13, 166, 17, OzUi.Ink);
                if (Guid.TryParseExact(MatchId(path), "N", out var id))
                {
                    string notes = AnalysisNotes.FileFor(DebugSession.DebugDirectory, id.ToString("N"));
                    if (File.Exists(notes))
                    {
                        try { ClipReplayText(Label(row, "AI  " + AnalysisNotes.Read(notes).Identity, 817, 13, 265, 16, OzUi.Amber)); }
                        catch (Exception) { Label(row, "Invalid notes", 817, 13, 240, 16, OzUi.Muted); }
                    }
                }
                bool pending = File.Exists(path + ".send");
                string state = pending ? "QUEUED" : File.Exists(path + ".sent") ? "SENT" :
                    File.Exists(path + ".private") ? "PRIVATE" : "LOCAL";
                Label(row, state, 1290, 13, 180, 17, OzUi.Amber);
                Button(panel, "DELETE", 1550, y, 184, () => { deletePath = path; dirty = true; }, enabled: analysisLoad == null, height: 50);
            }
            Button(panel, "PREVIOUS", 32, 713, 198, () => { analysisPage--; dirty = true; }, enabled: analysisPage > 0);
            Label(panel, $"{analysisPage + 1} / {Math.Max(1, (analysisFiles.Length + Rows - 1) / Rows)}", 258, 731, 110, 18, OzUi.Ink);
            Button(panel, "NEXT", 372, 713, 170, () => { analysisPage++; dirty = true; }, enabled: (analysisPage + 1) * Rows < analysisFiles.Length);
            Button(panel, "IMPORT AI JSON", 688, 713, 354, ImportCommentary, enabled: analysisLoad == null);
            Button(panel, "REFRESH", 1060, 713, 204, ShowAnalysisFiles);
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            Button(panel, "IMPORT .BR FILE", 1284, 713, 450, () => AnalysisAction(() =>
                LoadAnalysis(WindowsImportPicker.Open("Open analysis", "OpenZ analysis\0*.br\0").FirstOrDefault())));
#endif
        }

        void DeleteAnalysis()
        {
            string path = deletePath;
            deletePath = null;
            AnalysisAction(() =>
            {
                if (!analysisFiles.Any(f => f.FullName == path)) throw new IOException("Refresh the library.");
                if (!DebugReportDelivery.DeleteRecording(path)) throw new IOException("Upload in progress. Try again when it finishes.");
                if (Guid.TryParseExact(MatchId(path), "N", out var id))
                {
                    var noteFile = AnalysisNotes.FileFor(DebugSession.DebugDirectory, id.ToString("N"));
                    File.Delete(noteFile);
                    File.Delete(noteFile + ".previous");
                    File.Delete(noteFile + ".marks");
                }
                ShowAnalysisFiles();
            });
        }

        void AnalysisAction(Action action)
        {
            try { action(); }
            catch (Exception ex) { analysisNotice = ex.Message; }
            dirty = true;
        }

        void TickAnalysis()
        {
            if (apiTask?.IsCompleted == true)
            {
                var response = apiTask;
                apiTask = null;
                apiCancellation.Dispose();
                apiCancellation = null;
                AnalysisAction(() =>
                {
                    if (!response.IsCompletedSuccessfully)
                    {
                        analysisNotice = response.IsCanceled ? "Request cancelled or timed out." :
                            response.Exception?.GetBaseException() is IOException error ? error.Message :
                            "Request failed. Check credentials, model and JSON format.";
                        return;
                    }
                    response.Result.Save(DebugSession.DebugDirectory);
                    analysisNotes = response.Result;
                    apiSettings = false;
                    apiPrompt = null;
                    SwitchLog(true);
                });
            }
            if (exportTask?.IsCompleted == true)
            {
                analysisNotice = exportTask.IsCompletedSuccessfully ? "Saved " + exportPath : exportTask.Exception?.GetBaseException().Message;
                exportTask = null;
                dirty = true;
            }
            if (Keyboard.current?.escapeKey.wasPressedThisFrame == true)
            {
                if (mapOnly || summaryOpen || apiSettings && apiTask == null)
                {
                    mapOnly = summaryOpen = apiSettings = false;
                    dirty = true;
                    return;
                }
                if (deletePath != null || analysisLoad != null || matchAnalysis != null) ShowAnalysisFiles();
                else CloseOverlay();
                return;
            }
            if (analysisLoad?.IsCompleted == true)
            {
                var read = analysisLoad;
                analysisLoad = null;
                AnalysisAction(() =>
                {
                    var loaded = read.GetAwaiter().GetResult();
                    matchAnalysis = loaded.match;
                    if (!Guid.TryParseExact(matchAnalysis.Info.id, "N", out var recordingId))
                    {
                        matchAnalysis = null;
                        throw new IOException("Missing recording ID.");
                    }
                    analysisTime = matchAnalysis.Frames[0].gameTime;
                    FilterAnalysis();
                    var terrain = loaded.terrain;
                    availableLayers = terrain.available;
                    analysisTexture = new Texture2D(terrain.width, terrain.height, TextureFormat.RGBA32, true)
                        { filterMode = FilterMode.Trilinear, wrapMode = TextureWrapMode.Clamp };
                    analysisTexture.SetPixels32(terrain.pixels);
                    analysisTexture.Apply(true,true);
                    symbols = AnalysisMap.Symbols();
                    if (!analysisFiles.Any(f => f.FullName.Equals(analysisPath, StringComparison.OrdinalIgnoreCase)))
                    {
                        Directory.CreateDirectory(DebugSession.DebugDirectory);
                        var copy = Path.Combine(DebugSession.DebugDirectory, recordingId.ToString("N") + ".br");
                        var existing = analysisFiles.FirstOrDefault(f => MatchId(f.Name).Equals(recordingId.ToString("N"), StringComparison.OrdinalIgnoreCase));
                        if (existing == null && !File.Exists(copy))
                        {
                            File.Copy(analysisPath, copy);
                            analysisPath = copy;
                        }
                    }
                    if (!File.Exists(analysisPath + ".label") && Path.GetDirectoryName(analysisPath) == DebugSession.DebugDirectory)
                        AnalysisRecording.SaveLabel(analysisPath, matchAnalysis.Info.map, matchAnalysis.Info.mode, matchAnalysis.Info.utc);
                    string notesPath = AnalysisNotes.FileFor(DebugSession.DebugDirectory, matchAnalysis.Info.id);
                    bookmarkPath = notesPath + ".marks";
                    if (File.Exists(bookmarkPath))
                        foreach (var line in File.ReadLines(bookmarkPath).Take(10000))
                            if (long.TryParse(line, out long tick)) bookmarks.Add(tick);
                    bookmarks.Sort();
                    var imported = pendingImport;
                    pendingImport = null;
                    if (imported != null || File.Exists(notesPath))
                    {
                        var notes = imported ?? AnalysisNotes.Read(notesPath);
                        notes.Validate(matchAnalysis);
                        if (imported != null) notes.Save(DebugSession.DebugDirectory);
                        analysisNotes = notes;
                        SwitchLog(true);
                    }
                });
            }
            if (!analysisPlaying || matchAnalysis == null || !analysisSlider) return;
            var frames = matchAnalysis.Frames;
            analysisTime += Time.unscaledDeltaTime * analysisSpeed;
            int index = analysisIndex;
            while (index + 1 < frames.Length && frames[index + 1].gameTime <= analysisTime) index++;
            if (index != analysisIndex) DrawAnalysisFrame(index);
            if (index == frames.Length - 1) { analysisPlaying = false; dirty = true; }
        }

        static string AnalysisClock(double seconds) => $"{(int)seconds / 60:00}:{(int)seconds % 60:00}";
        sealed class AnalysisControl
        {
            readonly Button button;
            readonly OzText label;
            internal readonly RectTransform rect;
            internal AnalysisControl(Transform parent, string title, float x, float y, float width, Action action,
                bool active = false, bool enabled = true, float height = 34)
            {
                var image = Hud.Img(parent, title, Color.white);
                image.raycastTarget = true;
                rect = image.rectTransform.TL(x,y,width,height);
                label = Hud.Label(rect,"Title",title,16,Color.white,0,OzStyle.Plain).FillParent(OzH.C,4,0,4,0);
                ClipReplayText(label);
                button = rect.gameObject.AddComponent<Button>();
                button.targetGraphic = image;
                var colors = button.colors;
                colors.highlightedColor = new Color(.8f,.9f,1);
                colors.pressedColor = new Color(.6f,.7f,.8f);
                colors.disabledColor = Color.white;
                button.colors = colors;
                button.onClick.AddListener(() => action());
                State(active,enabled);
            }

            internal void Title(string text) => label.Set(text);

            internal void State(bool active, bool enabled)
            {
                button.interactable = enabled;
                button.targetGraphic.color = !enabled ? new Color32(31,37,44,255) :
                    active ? new Color32(255,182,79,255) : new Color32(44,61,76,255);
                label.color = !enabled ? new Color32(124,133,141,255) :
                    active ? new Color32(24,28,34,255) : new Color32(224,234,242,255);
            }
        }

        AnalysisControl previousJump, nextJump, rewind, advance, resetView;
        OzText unitDetails, balance;
        AnalysisControl groupFilter;
        string groupId;
        int focusedZone = -1;
        readonly List<(int frame,OzText label)> logRows = new();

        void CycleGroup()
        {
            var groups = matchAnalysis.Frames[analysisIndex].aiGroups;
            if (groups == null) return;
            int start = groupId == null ? 0 : Array.FindIndex(groups,g => g?.id == groupId)+1;
            groupId = null;
            for (int i = start; i < groups.Length; i++)
                if (groups[i]?.members?.Length > 0) { groupId = groups[i].id; break; }
            focusUnit = -1;
            DrawAnalysisFrame(analysisIndex);
        }
        AnalysisMap overlayMap;
        Texture2D symbols;
        MapLayer availableLayers, layers = ~MapLayer.Paths & ~MapLayer.Orders;

        void DrawAnalysisFrame(int index)
        {
            analysisIndex = index;
            var frame = matchAnalysis.Frames[index];
            analysisSlider.SetValueWithoutNotify(index);
            if (commentary && analysisCaption != null && analysisCaption.graphic)
            {
                var active = comments.LastOrDefault(note => note.seconds <= frame.gameTime && frame.gameTime - note.seconds < 10);
                analysisCaption.Set(active?.text ?? "");
            }
            timeLabel.Set(AnalysisClock(frame.gameTime) + " / " + AnalysisClock(matchAnalysis.Frames.Last().gameTime));
            var selected = focusUnit < 0 ? null : frame.objects.FirstOrDefault(u => u.id == focusUnit && !u.destroyed);
            if (selected != null)
            {
                FocusAnalysis(new Vector2(selected.x / (16f*matchAnalysis.Map.width), 1-selected.y / (16f*matchAnalysis.Map.height)));
                unitDetails.Set($"#{selected.id}   {UnitName(selected.type)}    Team {selected.owner}    HP {selected.hp}/{selected.maxHp}    " +
                    $"{selected.order}  {selected.reason}  {selected.wait}" + (selected.target >= 0 ? $"    Target #{selected.target}" : ""));
            }
            else if (focusedZone >= 0 && focusedZone < frame.territoryOwners.Length)
                unitDetails.Set($"Territory {focusedZone+1}    /    Team {frame.territoryOwners[focusedZone]}    /    Click its number to unpin");
            else unitDetails.Set("Click a unit to follow it   /   Click terrain to centre   /   Scroll to zoom");
            var group = groupId == null ? null : frame.aiGroups?.FirstOrDefault(g => g?.id == groupId && g?.members?.Length > 0);
            groupId = group?.id;
            groupFilter.Title(group == null ? "All groups" : $"{group.id}   {group.kind}");
            groupFilter.State(group != null,frame.aiGroups?.Any(g => g?.members?.Length > 0) == true);
            overlayMap.Render(matchAnalysis,frame,analysisMap.uvRect,analysisMap.rectTransform.sizeDelta,layers & availableLayers,focusUnit,focusedZone,group);
            balance.Set(overlayMap.Balance());
            foreach (var row in logRows) row.label.color = row.frame == index ? OzUi.Amber : OzUi.Ink;
            rewind.State(false,index > 0);
            advance.State(false,index < matchAnalysis.Frames.Length-1);
            previousJump.State(false,LogCount > 0 && LogFrame(0) < index);
            nextJump.State(false,LogCount > 0 && LogFrame(LogCount-1) > index);
            resetView.State(false,mapZoom != 1 || focusUnit >= 0 || focusedZone >= 0 || group != null || analysisCenter != new Vector2(.5f,.5f));
        }

        void SeekAnalysis(int index)
        {
            analysisTime = matchAnalysis.Frames[index].gameTime;
            DrawAnalysisFrame(index);
        }

        void BuildAnalysisPlayer()
        {
            var data = matchAnalysis;
            logRows.Clear();
            var surface = Hud.Img(root,"Analysis",new Color32(15,24,34,255));
            surface.raycastTarget = true;
            var panel = surface.rectTransform.TL(40,109,1840,940);
            ClipReplayText(Label(panel, "ANALYSIS    /    " + data.Info.map + "    /    " + data.Info.mode, 20,18,655,20,OzUi.Ink));
            new AnalysisControl(panel,"AI settings",690,10,140,() =>
            {
                analysisPlaying = false;
                apiPrompt = AnalysisApi.Prepare(data, Application.systemLanguage.ToString());
                analysisNotice = "";
                apiSettings = true;
                dirty = true;
            });
            new AnalysisControl(panel,"Export for AI",838,10,150,() => ExportAnalysis(false),enabled: exportTask == null);
            new AnalysisControl(panel,"Export HTML",996,10,150,() => ExportAnalysis(true),enabled: exportTask == null);
            new AnalysisControl(panel,mapOnly ? "Show log" : "Map only",1154,10,140,() => { mapOnly = !mapOnly; dirty = true; }, mapOnly);
            new AnalysisControl(panel,"Toggle mark",1302,10,160,() => AnalysisAction(ToggleBookmark));
            new AnalysisControl(panel,"Library",1676,10,144,ShowAnalysisFiles);
            int layerIndex = 0;
            foreach (MapLayer layer in Enum.GetValues(typeof(MapLayer)))
            {
                AnalysisControl toggle = null;
                toggle = new AnalysisControl(panel,layer.ToString(),20+layerIndex++*122,55,116,() =>
                {
                    layers ^= layer;
                    toggle.State((layers & layer) != 0,true);
                    DrawAnalysisFrame(analysisIndex);
                },(layers & layer) != 0,(availableLayers & layer) != 0);
            }
            float area = mapOnly ? 1800 : 1214;
            var backing = Hud.Img(panel,"Map background",new Color32(8,15,22,255));
            backing.rectTransform.TL(20,102,area,650);
            var map = Hud.Node("Tactical map", panel).gameObject.AddComponent<RawImage>();
            float scale = Mathf.Min(area / data.Map.width,650f / data.Map.height);
            float width = data.Map.width * scale, height = data.Map.height * scale;
            map.rectTransform.TL(20+(area-width)/2,102+(650-height)/2,width,height);
            map.texture = analysisTexture;
            analysisMap = map;
            map.gameObject.AddComponent<RectMask2D>();
            overlayMap = Hud.Node("Tactical overlays",map.transform).Fill().gameObject.AddComponent<AnalysisMap>();
            overlayMap.atlas = symbols;
            overlayMap.raycastTarget = false;
            FocusAnalysis(analysisCenter);
            var events = map.gameObject.AddComponent<EventTrigger>();
            void Pointer(EventTriggerType type, Action<PointerEventData,Vector2> action)
            {
                var entry = new EventTrigger.Entry { eventID = type };
                entry.callback.AddListener(input =>
                {
                    var pointer = (PointerEventData)input;
                    if (RectTransformUtility.ScreenPointToLocalPointInRectangle(map.rectTransform, pointer.position, pointer.enterEventCamera, out var point))
                        action(pointer, Rect.PointToNormalized(map.rectTransform.rect,point));
                });
                events.triggers.Add(entry);
            }
            Pointer(EventTriggerType.PointerClick, (pointer,uv) =>
            {
                if (pointer.dragging) return;
                int zone = overlayMap.TerritoryAt(uv);
                focusedZone = zone == focusedZone ? -1 : zone;
                focusUnit = zone < 0 ? overlayMap.Pick(uv) : -1;
                if (zone < 0) FocusAnalysis(Rect.NormalizedToPoint(map.uvRect,uv));
                DrawAnalysisFrame(analysisIndex);
            });
            Pointer(EventTriggerType.Drag,(pointer,uv) =>
            {
                pointer.eligibleForClick = false;
                focusUnit = -1;
                RectTransformUtility.ScreenPointToLocalPointInRectangle(map.rectTransform,pointer.position-pointer.delta,pointer.pressEventCamera,out var previous);
                FocusAnalysis(map.uvRect.center + (Rect.PointToNormalized(map.rectTransform.rect,previous)-uv)/mapZoom);
                DrawAnalysisFrame(analysisIndex);
            });
            void Zoom(float factor, Vector2 uv)
            {
                float zoom = Mathf.Clamp(mapZoom*factor,1,8);
                if (zoom == mapZoom) return;
                var point = Rect.NormalizedToPoint(map.uvRect,uv);
                mapZoom = zoom;
                FocusAnalysis(point + (new Vector2(.5f,.5f)-uv)/zoom);
                dirty = true;
            }
            Pointer(EventTriggerType.Scroll,(pointer,uv) => Zoom(pointer.scrollDelta.y > 0 ? 2 : .5f,uv));
            new AnalysisControl(panel,"-",1250,55,56,() => Zoom(.5f,Vector2.one*.5f),enabled: mapZoom > 1);
            Label(panel,mapZoom+"x",1322,62,60,17,OzUi.Ink);
            new AnalysisControl(panel,"+",1370,55,56,() => Zoom(2,Vector2.one*.5f),enabled: mapZoom < 8);
            resetView = new AnalysisControl(panel,"Reset view",1434,55,150,() =>
            {
                mapZoom = 1; focusUnit = focusedZone = -1; groupId = null; analysisCenter = new Vector2(.5f,.5f); dirty = true;
            });
            groupFilter = new AnalysisControl(panel,"All groups",1592,55,228,CycleGroup);
            balance = Label(panel,"",964,898,856,16,OzUi.Ink);
            ClipReplayText(balance);
            unitDetails = Label(panel,"",20,761,area,16,OzUi.Ink);
            ClipReplayText(unitDetails);
            analysisCaption = commentary ? Hud.Label(panel,"Comment","",17,OzUi.Amber).Body(20,788,area) : null;
            timeLabel = Label(panel,"",20,848,222,19,OzUi.Ink);
            var track = Hud.Img(panel,"Timeline",OzUi.GM950);
            track.rectTransform.TL(248,846,1572,24);
            track.raycastTarget = true;
            var knob = Hud.Img(track.transform,"Position",OzUi.Amber);
            knob.rectTransform.sizeDelta = new Vector2(16,0);
            analysisSlider = track.gameObject.AddComponent<Slider>();
            analysisSlider.handleRect = knob.rectTransform;
            analysisSlider.targetGraphic = knob;
            analysisSlider.wholeNumbers = true;
            analysisSlider.maxValue = data.Frames.Length-1;
            analysisSlider.onValueChanged.AddListener(value => SeekAnalysis((int)value));
            bool play = data.Frames.Length > 1;
            new AnalysisControl(panel,analysisPlaying ? "Pause" : "Play",20,888,144,() =>
            {
                if (analysisIndex == data.Frames.Length-1) SeekAnalysis(0);
                analysisPlaying = !analysisPlaying;
                dirty = true;
            },true,play);
            new AnalysisControl(panel,analysisSpeed+"x",172,888,92,() => { analysisSpeed = analysisSpeed == 32 ? 1 : analysisSpeed*2; dirty = true; },enabled: play);
            rewind = new AnalysisControl(panel,"-10 s",272,888,110,() => SeekTime(analysisTime-10));
            advance = new AnalysisControl(panel,"+10 s",390,888,110,() => SeekTime(analysisTime+10));
            previousJump = new AnalysisControl(panel,commentary ? "Previous comment" : "Previous event",520,888,208,() => JumpEvent(-1));
            nextJump = new AnalysisControl(panel,commentary ? "Next comment" : "Next event",736,888,208,() => JumpEvent(1));
            DrawAnalysisFrame(analysisIndex);
            if (commentary)
            {
                double start = data.Frames[0].gameTime;
                double duration = Math.Max(.001,data.Frames.Last().gameTime-start);
                foreach (var note in comments)
                {
                    var marker = Hud.Img(track.transform,"AI time",OzUi.Amber);
                    marker.rectTransform.TL(8+1556*(float)((note.seconds-start)/duration),-9,3,8);
                    marker.raycastTarget = false;
                }
            }
            if (mapOnly) return;
            new AnalysisControl(panel,"Events",1250,102,160,() => SwitchLog(false),!commentary,filteredEvents.Count > 0);
            new AnalysisControl(panel,"Commentary",1418,102,214,() => SwitchLog(true),commentary,comments.Length > 0);
            new AnalysisControl(panel,"Summary",1640,102,180,() => { analysisPlaying = false; summaryOpen = true; dirty = true; },
                enabled: !string.IsNullOrWhiteSpace(analysisNotes?.summary));
            for (int i = 0; i < Filters.Length; i++)
            {
                int filter = i;
                new AnalysisControl(panel,Filters[i],1250+i%4*144,144+i/4*36,138,() =>
                {
                    logFilter = filter;
                    FilterAnalysis();
                    SwitchLog(false);
                },!commentary && logFilter == i, i == Filters.Length-1 ? bookmarks.Count > 0 : hasFilter[i],30);
            }
            int total = LogCount;
            for (int i = 0; i < Rows && eventPage*Rows+i < total; i++)
            {
                int n = eventPage*Rows+i, frame = LogFrame(n);
                string text = commentary ? comments[n].text : filteredEvents[n].text;
                var row = new AnalysisControl(panel,"",1250,222+i*42,570,() => SelectAnalysisEvent(n,frame),height:38);
                var title = Label(row.rect,AnalysisClock(data.Frames[frame].gameTime)+"    "+text,10,12,550,16,frame == analysisIndex ? OzUi.Amber : OzUi.Ink);
                ClipReplayText(title);
                logRows.Add((frame,title));
            }
            new AnalysisControl(panel,"Previous",1250,654,150,() => { eventPage--; dirty = true; },enabled:eventPage > 0);
            Label(panel,$"{eventPage+1} / {Math.Max(1,(total+Rows-1)/Rows)}",1500,662,150,16,OzUi.Ink);
            new AnalysisControl(panel,"Next",1670,654,150,() => { eventPage++; dirty = true; },enabled:(eventPage+1)*Rows < total);
            Hud.Label(panel,"Analysis detail",analysisNotice,16,OzUi.Amber).Body(1250,706,570);
        }

        void SwitchLog(bool showComments)
        {
            commentary = showComments;
            eventPage = 0;
            analysisNotice = showComments ? analysisNotes?.Identity ?? "Import AI JSON from the library." : "";
            dirty = true;
        }

        int FrameFor(double point, bool tick)
        {
            var frames = matchAnalysis.Frames;
            int low = 0, high = frames.Length - 1;
            while (low < high)
            {
                int mid = (low + high) / 2;
                if ((tick ? frames[mid].tick : frames[mid].gameTime) < point) low = mid + 1;
                else high = mid;
            }
            return low;
        }

        void SeekTime(double point) => SeekAnalysis(FrameFor(point, false));

        void ExportAnalysis(bool html)
        {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            AnalysisAction(() =>
            {
                string ext = html ? "html" : "zip";
                string path = WindowsImportPicker.Save(html ? "Save offline replay" : "Save complete match for AI",
                    html ? "HTML\0*.html\0" : "ZIP\0*.zip\0", Path.GetDirectoryName(analysisPath),
                    "OpenZ-" + matchAnalysis.Info.id + "-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + "." + ext, ext);
                if (string.IsNullOrEmpty(path)) return;
                var match = matchAnalysis;
                var notes = analysisNotes;
                string file = analysisPath;
                string settings = Resources.Load<TextAsset>("OpenZ/default_settings")?.text ?? "";
                exportPath = path;
                analysisNotice = "Exporting...";
                exportTask = Task.Run(() => AnalysisExport.Save(path, file, match, notes, settings, html));
            });
#endif
        }

        void ImportCommentary()
        {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            AnalysisAction(() =>
            {
                var path = WindowsImportPicker.Open("Import commentary", "Commentary JSON\0*.json\0").FirstOrDefault();
                if (path == null) return;
                var notes = AnalysisNotes.Read(path);
                var match = analysisFiles.FirstOrDefault(file => MatchId(file.Name).Equals(notes.replayId, StringComparison.OrdinalIgnoreCase));
                if (match == null) throw new IOException("Match missing. Open its original .br file first.");
                LoadAnalysis(match.FullName);
                pendingImport = notes;
            });
#endif
        }
    }
}

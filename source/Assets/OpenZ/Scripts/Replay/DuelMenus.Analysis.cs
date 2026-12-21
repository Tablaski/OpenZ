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
            var modelInput = Input(panel, "MODEL ID", 36, 382, 660, apiModel, value => apiModel = value, 100);
            modelInput.interactable = edit;
            AnalysisHint(modelInput.transform,"Enter the model identifier supplied by the provider.");
            var password = Input(panel, custom ? "API KEY (OPTIONAL ON LOCALHOST)" : "API KEY (MEMORY ONLY)",
                720, 382, 953, "", value => apiKey = value, 512);
            AnalysisHint(password.transform,"Enter the provider key. It is cleared when you leave this match.");
            if (apiAddress) AnalysisHint(apiAddress.transform,"Enter your provider endpoint including the API version.");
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

        enum AnalysisPane { None, Highlights, Layers, More }
        AnalysisPane analysisPane;
        bool analysisTab, analysisPlaying, commentary, summaryOpen, showBookmarks;
        Material terrainMaterial;
        Vector2Int analysisScreen;
        Vector2 mapArea;
        Experimental.OzPortfolioKit.Preview overview;
        System.Collections.IEnumerator overviewWork;
        RenderTexture overviewTexture;

        void ReleaseOverview()
        {
            (overviewWork as IDisposable)?.Dispose();
            overviewWork = null;
            overview?.Dispose();
            overview = null;
        }

        void BuildAnalysisTerrain()
        {
            try
            {
                if (overviewWork.MoveNext()) return;
                overviewWork = null;
                overviewTexture = overview.Texture;
                overview.RenderSample(matchAnalysis.Frames[analysisIndex],null,matchAnalysis.Obstacles);
            }
            catch (Exception error)
            {
                Debug.LogWarning("Analysis terrain unavailable: " + error.Message);
                overviewTexture = null;
                ReleaseOverview();
            }
            dirty = true;
        }

        System.Collections.IEnumerator PrepareOverview(ZMapData map)
        {
            // Use the generated-map renderer even for grids recorded in authored scenes.
            var grid = new ZMapData { file = map.file, planet = map.planet, aiMap = true,
                width = map.width, height = map.height, classes = map.classes, tiles = map.tiles,
                lava = map.lava, zones = map.zones, objects = map.objects ?? new() };
            overview = new Experimental.OzPortfolioKit.Preview(grid,true);
            if (overview.RestoreTerrain(map)) { yield return null; yield break; }
            var work = overview.Build(terrainOnly:true);
            try { while (work.MoveNext()) yield return null; }
            finally { (work as IDisposable)?.Dispose(); }
            // Allow the GPU Resident Drawer to register the converted terrain before rendering.
            yield return null;
            yield return null;
            overview.RenderOverview();
            Experimental.OzPortfolioKit.CacheOverview(map,overview.Texture,true);
        }
        Vector2 analysisCenter = new Vector2(.5f, .5f);
        string bookmarkPath;
        readonly List<long> bookmarks = new();
        void ToggleBookmark()
        {
            long tick = matchAnalysis.Frames[analysisIndex].tick;
            if (!bookmarks.Remove(tick)) bookmarks.Add(tick);
            bookmarks.Sort();
            File.WriteAllLines(bookmarkPath, bookmarks.Select(t => t.ToString()));
            if (showBookmarks)
            {
                if (bookmarks.Count == 0) SwitchLog(false);
                else
                {
                    int index = bookmarks.BinarySearch(tick);
                    eventPage = index < 0 ? Math.Min(eventPage,(bookmarks.Count-1)/Rows) : index/Rows;
                }
            }
        }

        string analysisPath, deletePath, analysisNotice = "";
        FileInfo[] analysisFiles = Array.Empty<FileInfo>();
        AnalysisRecording matchAnalysis;
        Task<(AnalysisRecording match, (int width, int height, Color32[] pixels, MapLayer available) terrain)> analysisLoad;
        int analysisIndex, analysisPage, eventPage;
        float analysisSpeed = 1;
        double analysisTime;
        Texture2D analysisTexture;
        Slider analysisSlider;
        RawImage analysisMap;
        PortfolioMinimapNavigation analysisNavigator;
        int focusUnit = -1;
        readonly HashSet<int> selection = new();
        int anchorUnit = -1;

        void SelectAnalysisUnit(int id, bool fromList)
        {
            var keys = Keyboard.current;
            bool ctrl = keys?.ctrlKey.isPressed == true, shift = keys?.shiftKey.isPressed == true;
            int start = fromList && shift ? rosterMatches.FindIndex(u => u.id == anchorUnit) : -1;
            int end = start >= 0 ? rosterMatches.FindIndex(u => u.id == id) : -1;
            if (end >= 0)
            {
                if (!ctrl) selection.Clear();
                for (int i = Math.Min(start,end); i <= Math.Max(start,end); i++) selection.Add(rosterMatches[i].id);
                focusUnit = id;
                return;
            }
            if (id >= 0 && (ctrl || shift))
            {
                if (focusUnit >= 0) selection.Add(focusUnit);
                if (!selection.Add(id)) selection.Remove(id);
                focusUnit = selection.Contains(id) ? id : selection.Count == 0 ? -1 : selection.Min();
            }
            else
            {
                bool clear = id == focusUnit && selection.Count <= 1;
                selection.Clear();
                focusUnit = clear ? -1 : id;
                if (focusUnit >= 0) selection.Add(id);
            }
            anchorUnit = focusUnit;
        }
        float mapZoom = 1;
        int LogCount => commentary ? comments.Length : showBookmarks ? bookmarks.Count : matchAnalysis.Highlights.Count;
        int LogFrame(int i) => commentary ? FrameFor(comments[i].seconds,false) :
            FrameFor(showBookmarks ? bookmarks[i] : matchAnalysis.Highlights[i].tick,true);
        string LogText(int i) => commentary ? comments[i].text : showBookmarks ? "Bookmark " + (i+1) : matchAnalysis.Highlights[i].text;

        void FocusAnalysis(Vector2 center)
        {
            // At 1x show the entire battlefield. On zoom, expand into the unused margins
            // before cropping either axis. Screen and picking use the very same UV window.
            var map = matchAnalysis.Map;
            float scale = Mathf.Min(mapArea.x/map.width,mapArea.y/map.height)*mapZoom;
            Vector2 full = new(map.width*scale,map.height*scale);
            Vector2 shown = Vector2.Min(full,mapArea);
            float left = (mapArea.x-shown.x)/2;
            analysisMap.rectTransform.TL(left,(mapArea.y-shown.y)/2,shown.x,shown.y);
            Vector2 span = new(shown.x/full.x,shown.y/full.y);
            analysisMap.uvRect = new Rect(Mathf.Clamp(center.x-span.x/2,0,1-span.x),
                Mathf.Clamp(center.y-span.y/2,0,1-span.y),span.x,span.y);
            analysisCenter = analysisMap.uvRect.center;
            if (analysisNavigator) analysisNavigator.ShowArea(analysisMap.uvRect);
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
            selection.Clear(); anchorUnit = -1;
            focusUnit = commentary || showBookmarks ? -1 : matchAnalysis.Highlights[n].unit;
            analysisNotice = LogText(n);
            SeekAnalysis(frame);
            dirty = true;
        }

        OzText timeLabel, analysisCaption, zoomLabel;
        AnalysisNotes analysisNotes;
        AnalysisNotes.Comment[] comments => analysisNotes?.comments ?? Array.Empty<AnalysisNotes.Comment>();
        Task exportTask;
        string exportPrompt;
        void CopyAnalysisPrompt(string prompt)
        {
            try
            {
                GUIUtility.systemCopyBuffer = prompt;
                analysisNotice = "Prompt copied. Attach the ZIP to your AI chat and paste the prompt.";
            }
            catch (Exception) { analysisNotice = "Clipboard unavailable. Use START.txt inside the ZIP."; }
            dirty = true;
        }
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
            ReleaseOverview();
            guideStep = anchorUnit = -1;
            selection.Clear();
            overviewTexture = null;
            rosterOpen = rosterGroups = revealSelection = false;
            rosterRows.Clear();
            rosterMatches.Clear();
            rosterGroupRows.Clear();
            rosterInput = null;
            rosterSearch = "";
            rosterTerms = Array.Empty<string>();
            teamAnchor = kindAnchor = rosterTeam = rosterKind = rosterPage = 0;
            if (terrainMaterial) Destroy(terrainMaterial);
            terrainMaterial = null;
            if (analysisTexture) Destroy(analysisTexture);
            analysisTexture = null;
            if (symbols) Destroy(symbols);
            symbols = null;
            overlayMap = null;
            analysisPlaying = commentary = false;
            analysisIndex = eventPage = 0;
            analysisPane = AnalysisPane.None;
            focusUnit = focusedZone = -1;
            groupId = null;
            mapZoom = 1;
            analysisCenter = new Vector2(.5f, .5f);
            showBookmarks = summaryOpen = false;
            bookmarks.Clear();
            analysisMap = null;
            analysisNavigator = null;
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
            var settingsText = Resources.Load<TextAsset>("OpenZ/default_settings")?.text;
            var settings = string.IsNullOrEmpty(settingsText) ? null : ZSettings.Parse(settingsText);
            analysisLoad = Task.Run(() =>
            {
                var recording = AnalysisRecording.Load(path, directory);
                recording.Settings = settings;
                recording.Opening = AnalysisOpening.Estimate(recording,settings);
                return (recording, AnalysisMap.Bake(recording));
            });
            dirty = true;
        }

        readonly Dictionary<(string path,long stamp,long size),(string duration,int[] winners,string result)> libraryResults = new();
        Task pendingResult;
        (string path,long stamp,long size) pendingKey;
        (string duration,int[] winners,string result) pendingSummary;

        void DrawAnalysisResult(Transform row,FileInfo file)
        {
            var key = (file.FullName,file.LastWriteTimeUtc.Ticks,file.Length);
            if (!libraryResults.TryGetValue(key,out var summary))
            {
                Label(row,"...",630,13,90,17,OzUi.Muted);
                if (pendingResult != null) return;
                pendingKey = key;
                var directory = Path.Combine(Application.streamingAssetsPath,DebugBrotli.FolderName);
                pendingResult = Task.Run(() =>
                {
                    try
                    {
                        var (info,duration,winnerId) = AnalysisRecording.LibrarySummary(key.FullName,directory);
                        var winners = new SortedSet<int>();
                        if (winnerId is >= 1 and <= 8)
                        {
                            winners.Add(winnerId);
                            foreach (var seat in info.battle?.seats ?? Array.Empty<DebugBattleSeat>())
                                if (seat?.team == AnalysisRecording.Side(winnerId) && seat.allies != null)
                                    foreach (string name in seat.allies)
                                        if (Enum.TryParse<Team>(name,true,out var ally) && (int)ally is >= 1 and <= 8)
                                            winners.Add((int)ally);
                        }
                        pendingSummary = (AnalysisClock(duration),winners.ToArray(),
                            winnerId < 0 ? "Unfinished" : "No winner");
                    }
                    catch (Exception) { pendingSummary = ("--:--",Array.Empty<int>(),"Unavailable"); }
                });
                return;
            }
            Label(row,summary.duration,630,13,95,17,OzUi.Ink);
            if (summary.winners.Length <= 1)
            {
                int winner = summary.winners.FirstOrDefault();
                Label(row,winner > 0 ? AnalysisRecording.Side(winner)+" won" : summary.result,854,13,190,17,AnalysisMap.Team(winner));
            }
            else for (int i = 0; i < summary.winners.Length; i++)
                Hud.Img(row,"Winner "+AnalysisRecording.Side(summary.winners[i]),AnalysisMap.Team(summary.winners[i]))
                    .rectTransform.TL(854+i*24,15,20,20);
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
            var panel = Panel("GAME ANALYSIS", 72, 131, 1776, 810);
            Label(panel, analysisLoad != null ? "Reading match..." : analysisNotice, 32, 66, 1450, 18, OzUi.Amber);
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
                ClipReplayText(Label(row, title, 270, 13, 348, 17, OzUi.Muted));
                DrawAnalysisResult(row,file);
                Label(row, $"{file.Length / 1000000.0:0.00} MB", 733, 13, 110, 17, OzUi.Ink);
                if (Guid.TryParseExact(MatchId(path), "N", out var id))
                {
                    string notes = AnalysisNotes.FileFor(DebugSession.DebugDirectory, id.ToString("N"));
                    if (File.Exists(notes))
                    {
                        try { ClipReplayText(Label(row, "AI  " + AnalysisNotes.Read(notes).Identity, 1060, 13, 220, 16, OzUi.Amber)); }
                        catch (Exception) { Label(row, "Invalid notes", 1060, 13, 220, 16, OzUi.Muted); }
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
            Button(panel, "IMPORT AI JSON", 1090, 713, 318, ImportCommentary, enabled: analysisLoad == null);
            Button(panel, "REFRESH", 1530, 42, 204, ShowAnalysisFiles, height: 50);
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            Button(panel, "IMPORT .BR FILE", 1416, 713, 318, () => AnalysisAction(() =>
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
            if (pendingResult?.IsCompleted == true)
            {
                libraryResults[pendingKey] = pendingSummary;
                pendingResult = null;
                if (matchAnalysis == null && analysisLoad == null) dirty = true;
            }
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
                if (exportTask.IsCompletedSuccessfully && exportPrompt != null)
                    CopyAnalysisPrompt(exportPrompt);
                exportPrompt = null;
                exportTask = null;
                dirty = true;
            }
            if (guideStep != -1 && matchAnalysis != null)
            {
                if (analysisScreen.x != Screen.width || analysisScreen.y != Screen.height) dirty = true;
                if (Keyboard.current?.escapeKey.wasPressedThisFrame == true) ChangeGuide(-1);
                return;
            }
            if (Keyboard.current?.escapeKey.wasPressedThisFrame == true)
            {
                if (apiSettings && apiTask != null) return;
                if (summaryOpen || apiSettings)
                {
                    summaryOpen = apiSettings = false;
                    dirty = true;
                    return;
                }
                if (rosterInput && rosterInput.isFocused) return;
                if (analysisPane != AnalysisPane.None)
                {
                    analysisPane = AnalysisPane.None;
                    dirty = true;
                    return;
                }
                if (rosterOpen) { rosterOpen = false; dirty = true; return; }
                if (deletePath != null || analysisLoad != null || matchAnalysis != null) ShowAnalysisFiles();
                else CloseOverlay();
                return;
            }
            if (overviewWork != null) { BuildAnalysisTerrain(); return; }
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
                    var terrain = loaded.terrain;
                    availableLayers = terrain.available;
                    analysisTexture = new Texture2D(terrain.width, terrain.height, TextureFormat.RGBA32, false)
                        { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
                    analysisTexture.SetPixels32(terrain.pixels);
                    analysisTexture.Apply(false,true);
                    var shader = Resources.Load<Shader>("OzAnalysisTerrain");
                    if (shader && shader.isSupported) terrainMaterial = new Material(shader);
                    symbols = AnalysisMap.Symbols();
                    if (Math.Max(terrain.width,terrain.height) <= 512 && terrain.width*terrain.height <= 131072)
                        overviewWork = PrepareOverview(matchAnalysis.Map);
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
            if (matchAnalysis == null || summaryOpen || apiSettings || !analysisSlider) return;
            if (analysisScreen.x != Screen.width || analysisScreen.y != Screen.height) dirty = true;
            var keys = Keyboard.current;
            if (keys != null && !(rosterInput && rosterInput.isFocused) && matchAnalysis.Frames.Length > 1)
            {
                if (keys.spaceKey.wasPressedThisFrame) ToggleAnalysisPlayback();
                if (keys.leftArrowKey.wasPressedThisFrame) SeekTime(analysisTime-10);
                if (keys.rightArrowKey.wasPressedThisFrame) SeekTime(analysisTime+10);
            }
            if (!analysisPlaying) return;
            var frames = matchAnalysis.Frames;
            analysisTime += Time.unscaledDeltaTime * analysisSpeed;
            int index = analysisIndex;
            while (index > 0 && frames[index].gameTime > analysisTime) index--;
            while (index + 1 < frames.Length && frames[index + 1].gameTime <= analysisTime) index++;
            if (index != analysisIndex) DrawAnalysisFrame(index);
            if (analysisSpeed > 0 ? index == frames.Length - 1 : analysisTime <= frames[0].gameTime) { analysisPlaying = false; playButton.Title("Play"); }
        }

        static string AnalysisClock(double seconds) => $"{(int)seconds / 60:00}:{(int)seconds % 60:00}";
        static string AnalysisHelp(string title) => title switch
        {
            "PLAY REPLAY" => "Load the selected match and open the replay player.",
            "RENAME" => "Change the title shown in your library.",
            "IMPORT FILES" or "IMPORT" => "Add recordings to your replay library.",
            "EXPORT" => "Save a copy of the selected recording.",
            "SAVE" => "Save your changes to this recording.",
            "FILTER TEAMS" => "Choose the teams shown in both charts.",
            "HIDE COMMENTS" or "SHOW COMMENTS" => "Show or hide timed comments during playback.",
            "PAUSE AT NOTES ON" or "PAUSE AT NOTES OFF" => "Pause playback automatically when a visible comment is reached.",
            "CLOSE" => "Close the notes and return to playback.",
            "EDIT" => "Edit this bookmark or comment.",
            "Highlights" => "Browse match events, saved bookmarks and commentary.",
            "Layers" => "Choose which tactical information appears on the map.",
            "Export" => "Export a replay or prepare an AI review.",
            "To Library" => "Close this analysis and return to your recordings.",
            "Play" or "Pause" => "Play or pause the recording with Space.",
            "-10 s" => "Go back ten seconds with the left arrow.",
            "+10 s" => "Go forward ten seconds with the right arrow.",
            "Bookmark" => "Add or remove a bookmark at the current time.",
            "Units" => "Open or close the searchable unit list on the left.",
            "Close" => "Close the unit list to expand the map.",
            "-" => "Zoom out to see more of the map.",
            "+" => "Zoom in around the center of the view.",
            "Reset view" => "Fit the map and clear the unit, territory and group selection.",
            "Unit icons" => "Use distinct shapes for robots, vehicles, guns and buildings.",
            "Names" => "Label units and production buildings by type.",
            "Health" => "Show all health bars, including units at full health.",
            "Health (damaged)" => "Show only yellow bars at 50% or less and red bars at 25% or less.",
            "Gunfire" => "Show recent shots and impacts.",
            "Production" => "Show the unit in production and seconds remaining. Requires recorded production data.",
            "Ownership" => "Shade territories and draw borders in their owner's color.",
            "Territory numbers" => "Show clickable zone numbers to filter the unit list.",
            "Opening race" => "Compare estimated arrival times at flags from starting positions.",
            "All routes" => "Show recorded routes and waypoints for all units.",
            "Idle units" => "Mark mobile units without an active order.",
            "Orders" => "Display the current command beside each unit.",
            "Groups" => "Mark members of recorded AI groups.",
            "Export HTML" => "Save an offline replay to open in a browser.",
            "Export for AI" => "Save the ZIP and copy the prompt to the clipboard.",
            "AI settings" => "Choose a provider and review what will be sent for analysis.",
            "Summary" => "Read the imported or generated match review.",
            "Replays" or "REPLAYS" => "Browse playable match recordings.",
            "ANALYSIS" => "Open tactical analysis recordings and import commentary.",
            "Main menu" or "MAIN MENU" => "Leave the replay library and return to the main menu.",
            "Match" => "Jump to important moments detected in the match.",
            "Bookmarks" => "Browse the moments you marked in this recording.",
            "Commentary" => "Review timed commentary for this match.",
            "Previous" => "Jump to the previous event in this tab.",
            "Next" => "Jump to the next event in this tab.",
            "Back" or "PREVIOUS" => "Show the previous page.",
            "More" or "NEXT" => "Show the next page.",
            "BACK" => "Return to the current analysis.",
            "CANCEL" => "Keep this recording and return to the library.",
            "DELETE" => "Delete the selected local analysis recording.",
            "REFRESH" => "Rescan the local recordings folder.",
            "IMPORT AI JSON" => "Load commentary for the matching recording.",
            "IMPORT .BR FILE" => "Import a compressed analysis recording.",
            "CLEAR KEY" => "Remove the API key from memory.",
            "SEND AND GENERATE" => "Send match data to the selected provider to generate commentary.",
            "CANCEL REQUEST" => "Stop waiting for the current commentary request.",
            "OPENAI" or "ANTHROPIC" or "OPENAI COMPATIBLE" => "Choose the API provider for this review.",
            "GEMINI" or "OPENROUTER" or "OLLAMA" or "LM STUDIO" => "Fill in this provider's API address.",
            "" => "Jump to this moment and pause playback.",
            _ => "Change playback speed."
        };

        // SDF labels stay in screen space, independent of the map's render resolution.
        // Supersample the legacy bitmap fallback at the same displayed dimensions.
        static void SharpenReplayLabel(OzText label)
        {
            if (label.graphic is TMPro.TMP_Text tmp)
            {
                tmp.extraPadding = true;
                tmp.richText = false;
            }
            else if (label.graphic is Text bitmap)
            {
                var rect = bitmap.rectTransform;
                var size = rect.sizeDelta;
                var p = rect.anchoredPosition;
                label.FontSize *= 2;
                if (bitmap.horizontalOverflow == HorizontalWrapMode.Wrap)
                    label.Body(p.x,-p.y,size.x*2);
                else label.At(p.x,-p.y+size.y,OzH.L,true,size.x*2);
                rect.localScale = Vector3.one*.5f;
            }
        }

        static void AnalysisHint(Transform control, string help)
        {
            var hover = control.gameObject.AddComponent<ReplayPointerHover>();
            RectTransform box = null;
            hover.ClearOnDisable = true;
            hover.Changed = over =>
            {
                if (!over) { if (box) Destroy(box.gameObject); return; }
                var canvas = control.GetComponentInParent<Canvas>();
                if (!canvas || box) return;
                var parent = (RectTransform)canvas.rootCanvas.transform;
                var background = Hud.Img(parent,"Replay help",new Color32(12,22,32,252));
                background.raycastTarget = false;
                box = background.rectTransform;
                var text = Hud.Label(box,"Explanation",help,19,OzUi.Ink,0,OzStyle.Plain).Body(12,9,350);
                text.graphic.raycastTarget = false;
                float height = Mathf.Max(44,text.preferredHeight+22);
                SharpenReplayLabel(text);
                var rect = (RectTransform)control;
                Vector3 p = parent.InverseTransformPoint(rect.TransformPoint(rect.rect.center));
                float y = parent.rect.yMax-p.y;
                box.TL(Mathf.Clamp(p.x-parent.rect.xMin-187,0,Mathf.Max(0,parent.rect.width-374)),
                    y > height+34 ? y-height-32 : y+32,374,height);
            };
        }

        sealed class AnalysisControl
        {
            readonly Button button;
            readonly OzText label;
            internal readonly RectTransform rect;
            internal AnalysisControl(Transform parent, string title, float x, float y, float width, Action action,
                bool active = false, bool enabled = true, float height = 34, string help = null)
            {
                var image = Hud.Img(parent, title, Color.white);
                image.raycastTarget = true;
                rect = image.rectTransform.TL(x,y,width,height);
                label = Hud.Label(rect,"Title",title,16,Color.white,0,OzStyle.Plain).FillParent(OzH.C,4,0,4,0);
                ClipReplayText(label);
                button = rect.gameObject.AddComponent<Button>();
                button.targetGraphic = image;
                button.navigation = new Navigation { mode = Navigation.Mode.None };
                var colors = button.colors;
                colors.highlightedColor = new Color(.8f,.9f,1);
                colors.pressedColor = new Color(.6f,.7f,.8f);
                colors.disabledColor = Color.white;
                button.colors = colors;
                button.onClick.AddListener(() => action());
                State(active,enabled);
                AnalysisHint(rect,help ?? AnalysisHelp(title));
            }

            internal void Title(string text) => label.Set(text);
            internal void LeftTitle(float width)
            {
                label.FillParent(OzH.L);
                label.rectTransform.TL(8,1,width,22);
            }
            internal void TeamTitle(int team,bool active)
            {
                label.color = RosterTint(team,active);
            }

            internal void State(bool active, bool enabled)
            {
                button.interactable = enabled;
                button.targetGraphic.color = !enabled ? new Color32(31,37,44,255) :
                    active ? new Color32(255,182,79,255) : new Color32(44,61,76,255);
                label.color = !enabled ? new Color32(124,133,141,255) :
                    active ? new Color32(24,28,34,255) : new Color32(224,234,242,255);
            }
        }

        AnalysisControl previousJump, nextJump, rewind, advance, resetView, zoomIn, zoomOut, bookmarkButton, playButton;
        OzText unitDetails;
        AnalysisControl groupFilter;
        AnalysisBalance unitBar, flagBar, statusBar;
        bool showModels = true;
        string groupId;
        int focusedZone = -1;
        readonly List<(int frame,OzText label)> logRows = new();

        void ShowGroupList()
        {
            rosterOpen = true;
            rosterGroups = !rosterGroups;
            rosterPage = 0;
            groupId = null;
            selection.Clear(); anchorUnit = focusUnit = -1;
            dirty = true;
        }

        void JumpUnitDecision(int direction)
        {
            if (focusUnit < 0) return;
            var frames = matchAnalysis.Frames;
            DebugUnit Find(int index) => Array.Find(frames[index].objects,u => u.id == focusUnit && !u.destroyed);
            var current = Find(analysisIndex);
            for (int i = analysisIndex+direction; i >= 0 && i < frames.Length; i += direction)
            {
                var other = Find(i);
                if (other?.owner == current?.owner && other?.order == current?.order &&
                    other?.target == current?.target && other?.goalX == current?.goalX &&
                    other?.goalY == current?.goalY && other?.reason == current?.reason) continue;
                analysisPlaying = false;
                playButton.Title("Play");
                revealSelection = true;
                SeekAnalysis(i);
                return;
            }
        }
        AnalysisMap overlayMap;
        Texture2D symbols;
        MapLayer availableLayers, layers = MapLayer.Shapes | MapLayer.Names | MapLayer.Borders |
            MapLayer.Opening | MapLayer.Numbers | MapLayer.Health | MapLayer.Fire;

        void ToggleAnalysisPlayback()
        {
            if (!analysisPlaying && analysisSpeed > 0 && analysisIndex == matchAnalysis.Frames.Length-1) SeekAnalysis(0);
            if (!analysisPlaying && analysisSpeed < 0 && analysisIndex == 0) SeekAnalysis(matchAnalysis.Frames.Length-1);
            analysisPlaying = !analysisPlaying;
            playButton.Title(analysisPlaying ? "Pause" : "Play");
        }

        string RecentHighlight(DebugFrame frame)
        {
            var events = matchAnalysis.Highlights;
            int low = 0, high = events.Count;
            while (low < high)
            {
                int mid = (low+high)/2;
                if (events[mid].tick <= frame.tick) low = mid+1;
                else high = mid;
            }
            return low > 0 && frame.tick-events[low-1].tick < 5/ZConst.TICK ? events[low-1].text : null;
        }

        void DrawAnalysisFrame(int index)
        {
            analysisIndex = index;
            var frame = matchAnalysis.Frames[index];
            analysisSlider.SetValueWithoutNotify(index);
            if (analysisCaption != null && analysisCaption.graphic)
            {
                var active = commentary ? comments.LastOrDefault(note => note.seconds <= frame.gameTime && frame.gameTime-note.seconds < 10) : null;
                analysisCaption.Set(active?.text ?? "");
                analysisCaption.rectTransform.parent.gameObject.SetActive(active != null);
            }
            timeLabel.Set(AnalysisClock(frame.gameTime) + " / " + AnalysisClock(matchAnalysis.Frames.Last().gameTime));
            var selected = focusUnit < 0 ? null : frame.objects.FirstOrDefault(u => u.id == focusUnit && !u.destroyed);
            if (selected != null)
            {
                FocusAnalysis(new Vector2(selected.x / (16f*matchAnalysis.Map.width), 1-selected.y / (16f*matchAnalysis.Map.height)));
                string order = selected.order switch
                {
                    "Move" or "ForceMove" => "Moving", "Attack" or "Agro" => "Attacking", "Enter" => "Boarding",
                    "PickupGrenades" => "Collecting grenades", "UnitRepair" or "CraneRepair" => "Repairing",
                    "Dodge" => "Dodging", "EnterFort" => "Entering fort", _ => ""
                };
                string target = selected.target >= 0 ? "    Target #" + selected.target : "";
                string hp = selected.maxHp > 0 ? $"    HP {selected.hp}/{selected.maxHp}" : "";
                unitDetails.Set($"{AnalysisRecording.Side(selected.owner)}    {UnitName(selected.type)} #{selected.id}{hp}    {order}{target}");
            }
            else if (focusedZone >= 0 && focusedZone < frame.territoryOwners.Length)
            {
                int opening = matchAnalysis.Opening[focusedZone];
                string race = opening < 0 ? "" : "    Estimated opening: " + (opening == 0 ? "Disputed" : AnalysisRecording.Side(opening));
                unitDetails.Set($"Territory {focusedZone+1}    {AnalysisRecording.Side(frame.territoryOwners[focusedZone])}{race}");
            }
            else unitDetails.Set(groupId != null ? "Showing group " + groupId : RecentHighlight(frame) ??
                "Click to inspect   /   Drag to pan   /   Scroll to zoom   /   Space to play");
            var group = groupId == null ? null : frame.aiGroups?.FirstOrDefault(g => g?.id == groupId && g?.members?.Length > 0);
            if (groupId != null && group == null && rosterOpen) dirty = true;
            groupId = group?.id;
            groupFilter?.Title(group == null ? "Group list" : $"{group.id}   {group.kind}");
            groupFilter?.State(rosterGroups || group != null,(availableLayers & MapLayer.Groups) != 0);
            HashSet<int> models = null;
            if (overviewTexture && showModels)
            {
                try { models = overview.RenderSample(frame,group,matchAnalysis.Obstacles); }
                catch (Exception e)
                {
                    Debug.LogWarning("Replay models unavailable: "+e.Message);
                    overviewTexture = null;
                    ReleaseOverview();
                    dirty = true;
                }
            }
            overlayMap.Render(matchAnalysis,frame,analysisMap.uvRect,analysisMap.rectTransform.sizeDelta,layers & availableLayers,focusUnit,focusedZone,group,selection,models);
            if (rosterOpen && rosterInput) UpdateRoster(frame);
            unitBar.Update(overlayMap.Army);
            flagBar.Update(overlayMap.Flags);
            statusBar.Update(overlayMap.MilitaryStatus(matchAnalysis,frame));
            zoomLabel.Set(mapZoom+"x");
            zoomOut.State(false,mapZoom > 1);
            zoomIn.State(false,mapZoom < 8);
            bool marked = bookmarks.BinarySearch(frame.tick) >= 0;
            bookmarkButton.Title(marked ? "Unmark" : "Bookmark");
            bookmarkButton.State(marked,true);
            foreach (var row in logRows) row.label.color = row.frame == index ? OzUi.Amber : OzUi.Ink;
            rewind.State(false,index > 0);
            advance.State(false,index < matchAnalysis.Frames.Length-1);
            previousJump?.State(false,LogCount > 0 && LogFrame(0) < index);
            nextJump?.State(false,LogCount > 0 && LogFrame(LogCount-1) > index);
            resetView.State(false,mapZoom != 1 || focusUnit >= 0 || focusedZone >= 0 || group != null || analysisCenter != new Vector2(.5f,.5f));
        }

        void SeekAnalysis(int index)
        {
            analysisTime = matchAnalysis.Frames[index].gameTime;
            DrawAnalysisFrame(index);
        }

        // Segment lengths and counts come from the full frame, regardless of zoom or group filters.
        sealed class AnalysisBalance
        {
            readonly RectTransform[] bars = new RectTransform[9];
            readonly OzText[] values = new OzText[9];
            readonly int[] last = new int[9];
            readonly float left, width, top;
            readonly bool compact;
            internal AnalysisBalance(RectTransform panel, string title, float x, float y, float area, int[] teams)
            {
                Array.Fill(last,-1);
                var titleLabel = Label(panel,title,x,y,114,15,OzUi.Ink);
                if (title.StartsWith("Military",StringComparison.Ordinal))
                {
                    titleLabel.graphic.raycastTarget = true;
                    AnalysisHint(titleLabel.rectTransform,OzForceBarOption.StatusTip + "\nOlder and client recordings use an estimate from visible units.");
                }
                compact = teams.Length > 4;
                float slot = compact ? 48 : 82;
                left = x+118;
                width = area-123-slot*teams.Length;
                top = y+1;
                Hud.Img(panel,title+" track",new Color32(85,97,105,255)).rectTransform.TL(left,top,width,10);
                for (int i = 0; i < teams.Length; i++)
                {
                    int t = teams[i];
                    var tint = AnalysisMap.Team(t);
                    bars[t] = Hud.Img(panel,title+" share",tint).rectTransform;
                    float start = left+width+9+i*slot;
                    values[t] = Hud.Label(panel,title+" count","",15,tint,0,OzStyle.Plain).At(start,y,OzH.L,false,slot-4);
                }
            }

            internal void Update(int[] counts)
            {
                if (counts.AsSpan().SequenceEqual(last)) return;
                counts.CopyTo(last,0);
                int total = Math.Max(1,counts.Sum());
                float x = left;
                bool first = true;
                for (int t = 1; t < bars.Length; t++)
                {
                    if (!bars[t]) continue;
                    float span = width*counts[t]/total;
                    bars[t].TL(x,top,span,10);
                    x += span;
                    if (first) x += width*counts[0]/total;
                    first = false;
                    string name = AnalysisRecording.Side(t);
                    values[t].Set((compact ? name.Substring(0,3) : name)+" "+counts[t]);
                }
            }
        }

        bool rosterOpen, revealSelection, rosterGroups;
        readonly List<AiDecisionGroup> rosterGroupRows = new();
        AnalysisControl earlierDecision, laterDecision;
        int rosterTeam, rosterKind, rosterPage, teamAnchor, kindAnchor;
        static bool FilterActive(int mask,int value) => value == 0 ? mask == 0 : (mask & (1 << value)) != 0;
        static void ChangeRosterFilter(ref int mask,ref int anchor,int value)
        {
            var keys = Keyboard.current;
            bool add = keys?.ctrlKey.isPressed == true;
            if (value == 0) mask = anchor = 0;
            else if (keys?.shiftKey.isPressed == true && anchor > 0)
            {
                if (!add) mask = 0;
                for (int n = Math.Min(anchor,value); n <= Math.Max(anchor,value); n++) mask |= 1 << n;
            }
            else
            {
                mask = add ? mask ^ (1 << value) : 1 << value;
                anchor = value;
            }
        }
        const string FilterHint = " Ctrl + click toggles a filter. Shift + click selects a range.";
        string rosterSearch = "";
        string[] rosterTerms = Array.Empty<string>();
        InputField rosterInput;
        AnalysisControl rosterPrevious, rosterNext;
        OzText rosterCount, rosterDecision;
        readonly List<DebugUnit> rosterMatches = new();
        readonly List<(AnalysisControl button, OzText detail, OzText teamName)> rosterRows = new();
        static readonly string[] RosterKinds = { "All", "Robots", "Vehicles", "Guns", "Sites" };

        static Color RosterTint(int team,bool active) => !active ? AnalysisMap.Team(team) :
            team == 1 ? new Color32(116,12,12,255) : team == 2 ? new Color32(10,43,114,255) :
            Color.Lerp(AnalysisMap.Team(team),Color.black,.76f);

        void BuildRoster(RectTransform panel, float height)
        {
            var sidebar = Hud.Node("Unit list",panel).TL(10,255,332,height);
            rosterCount = Label(sidebar,"",0,8,244,17,OzUi.Ink);
            ClipReplayText(rosterCount);
            new AnalysisControl(sidebar,"Close",251,0,81,() => { rosterOpen = false; dirty = true; });
            var teams = matchAnalysis.Participants.OrderBy(t => t).ToArray();
            for (int i = 0; i <= teams.Length; i++)
            {
                int team = i == 0 ? 0 : teams[i-1];
                float width = 336f/(teams.Length+1);
                var tab = new AnalysisControl(sidebar,team == 0 ? "All" : teams.Length <= 3 ?
                    AnalysisRecording.Side(team) : team.ToString(),i*width,41,width-4,() =>
                {
                    ChangeRosterFilter(ref rosterTeam,ref teamAnchor,team); rosterPage = 0; dirty = true;
                },FilterActive(rosterTeam,team),help:team == 0 ? "Include every team and neutral equipment." :
                    "Show only " + AnalysisRecording.Side(team) + " units and buildings."+FilterHint);
                if (team > 0) tab.TeamTitle(team,FilterActive(rosterTeam,team));
                if (team > 0) Hud.Img(tab.rect,"Team",AnalysisMap.Team(team)).rectTransform.TL(0,31,width-4,3);
            }
            float x = 0;
            for (int i = 0; i < RosterKinds.Length; i++)
            {
                int kind = i;
                float width = i switch { 0 => 41, 1 => 74, 2 => 86, _ => 57 };
                new AnalysisControl(sidebar,RosterKinds[i],x,82,width,() =>
                {
                    rosterGroups = false; ChangeRosterFilter(ref rosterKind,ref kindAnchor,kind); rosterPage = 0; dirty = true;
                },FilterActive(rosterKind,kind),help:kind == 0 ? "Include every unit category." : "Filter the list by category."+FilterHint);
                x += width+4;
            }
            if (focusedZone < 0) Label(sidebar,rosterGroups ? "Search by group or ID" : "Search by name or ID",0,126,210,15,OzUi.Muted);
            else new AnalysisControl(sidebar,"Clear territory",0,120,210,() =>
            {
                focusedZone = -1; rosterPage = 0; dirty = true;
            },true,height:25,help:"Show matches in all territories.");
            new AnalysisControl(sidebar,rosterGroups || groupId != null ? "All units" : "Groups",222,120,110,() =>
            {
                if (groupId != null) { groupId = null; rosterPage = 0; dirty = true; }
                else ShowGroupList();
            },rosterGroups || groupId != null,(availableLayers & MapLayer.Groups) != 0,25,
                "Choose a group directly or show all units.");
            rosterInput = Input(sidebar,"",0,149,332,rosterSearch,value =>
            {
                rosterSearch = value;
                rosterTerms = value.Split(new[] { ' ', ',', '#' },StringSplitOptions.RemoveEmptyEntries);
                rosterPage = 0;
                UpdateRoster(matchAnalysis.Frames[analysisIndex]);
            },80,34,16);
            AnalysisHint(rosterInput.transform,"Enter one or more unit names or IDs separated by spaces.");
            rosterDecision = Hud.Label(sidebar,"Decision","",15,OzUi.Amber).Body(0,192,330);
            if (rosterDecision.graphic is TMPro.TMP_Text decisionText)
            {
                decisionText.richText = false;
                decisionText.overflowMode = TMPro.TextOverflowModes.Ellipsis;
            }
            else if (rosterDecision.graphic is Text decisionLegacy)
            {
                decisionLegacy.supportRichText = false;
                decisionLegacy.verticalOverflow = VerticalWrapMode.Truncate;
            }
            rosterDecision.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,54);
            earlierDecision = new AnalysisControl(sidebar,"Earlier order",0,249,162,() => JumpUnitDecision(-1),
                help:"Jump back to a change of orders, ownership or presence for the selected unit.");
            laterDecision = new AnalysisControl(sidebar,"Later order",170,249,162,() => JumpUnitDecision(1),
                help:"Jump forward to a change of orders, ownership or presence for the selected unit.");
            int count = Math.Max(1,(int)((height-341)/51));
            for (int i = 0; i < count; i++)
            {
                int row = i;
                var control = new AnalysisControl(sidebar,"",0,289+i*51,332,() =>
                {
                    int index = rosterPage*rosterRows.Count+row;
                    if (rosterGroups)
                    {
                        if (index >= rosterGroupRows.Count) return;
                        groupId = rosterGroupRows[index].id;
                        rosterGroups = false;
                        rosterSearch = "";
                        rosterTerms = Array.Empty<string>();
                        rosterPage = rosterKind = kindAnchor = 0;
                        dirty = true;
                        return;
                    }
                    if (index >= rosterMatches.Count) return;
                    int id = rosterMatches[index].id;
                    SelectAnalysisUnit(id,true);
                    DrawAnalysisFrame(analysisIndex);
                },height:47,help:rosterGroups ? "Show the members of this group." : "Click to follow a unit. Ctrl + click toggles a unit. Shift + click selects a range in this list. Ctrl + Shift + click adds a range.");
                control.LeftTitle(239);
                var teamName = Label(control.rect,"",253,4,71,15,OzUi.Ink);
                ClipReplayText(teamName);
                var detail = Label(control.rect,"",8,25,316,14,OzUi.Ink);
                ClipReplayText(detail);
                rosterRows.Add((control,detail,teamName));
            }
            rosterPrevious = new AnalysisControl(sidebar,"Previous",0,height-43,162,() =>
                { rosterPage--; UpdateRoster(matchAnalysis.Frames[analysisIndex]); },help:"Show the previous page of units.");
            rosterNext = new AnalysisControl(sidebar,"Next",170,height-43,162,() =>
                { rosterPage++; UpdateRoster(matchAnalysis.Frames[analysisIndex]); },help:"Show the next page of units.");
        }

        void UpdateRoster(DebugFrame frame)
        {
            if (rosterRows.Count == 0) return;
            rosterMatches.Clear();
            rosterGroupRows.Clear();
            AiDecisionGroup active = null;
            if (frame.aiGroups != null)
                foreach (var g in frame.aiGroups)
                {
                    if (g?.members == null || g.members.Length == 0) continue;
                    if (groupId == g.id) active = g;
                    if (rosterGroups && (rosterTeam == 0 || FilterActive(rosterTeam,g.team)) &&
                        (rosterTerms.Length == 0 || rosterTerms.Any(term =>
                            (g.id+" "+g.kind).IndexOf(term,StringComparison.OrdinalIgnoreCase) >= 0)))
                        rosterGroupRows.Add(g);
                }
            earlierDecision.State(false,focusUnit >= 0 && analysisIndex > 0);
            laterDecision.State(false,focusUnit >= 0 && analysisIndex+1 < matchAnalysis.Frames.Length);
            DebugUnit selected = null;
            foreach (var u in frame.objects)
            {
                if (u.destroyed || string.IsNullOrEmpty(u.type)) continue;
                if (u.id == focusUnit) selected = u;
                if (rosterGroups || active != null && Array.IndexOf(active.members,u.id) < 0) continue;
                int kind = !u.mobile ? 4 : ZBuildLists.IsRobot(u.type) ? 1 : ZBuildLists.IsCannon(u.type) ? 3 : 2;
                if (kind == 4 && !ZBuildLists.IsProducer(u.type) && u.type is not ("radar" or "repair" or "flag")) continue;
                if (rosterTeam != 0 && !FilterActive(rosterTeam,u.owner) || rosterKind != 0 && !FilterActive(rosterKind,kind) ||
                    focusedZone >= 0 && matchAnalysis.ZoneAt(u.x,u.y) != focusedZone) continue;
                bool found = rosterTerms.Length == 0;
                foreach (var term in rosterTerms)
                    if (int.TryParse(term,out var id) ? id == u.id : UnitName(u.type).IndexOf(term,StringComparison.OrdinalIgnoreCase) >= 0)
                    { found = true; break; }
                if (found) rosterMatches.Add(u);
            }
            rosterMatches.Sort((a,b) => a.id.CompareTo(b.id));
            int total = rosterGroups ? rosterGroupRows.Count : rosterMatches.Count;
            int count = rosterRows.Count, pages = Math.Max(1,(total+count-1)/count);
            if (revealSelection) rosterPage = Math.Max(0,rosterMatches.IndexOf(selected))/count;
            revealSelection = false;
            rosterPage = Math.Clamp(rosterPage,0,pages-1);
            rosterPrevious.State(false,rosterPage > 0);
            rosterNext.State(false,rosterPage+1 < pages);
            rosterCount.Set($"{(rosterGroups ? "Groups" : groupId ?? "Units")}  {total}    {rosterPage+1} / {pages}" + (focusedZone >= 0 ? $"    Zone {focusedZone+1}" : ""));
            rosterDecision.Set(rosterGroups ? "Select a group to inspect its members on the map." : selected == null ? (focusUnit >= 0 ? $"#{focusUnit} absent at this time" :
                "Select a unit or click a territory number to filter this list.") :
                $"#{selected.id}  {UnitName(selected.type)}  {selected.order}" +
                (selected.target >= 0 ? $"  Target #{selected.target}" : "") + "\n" + selected.reason);
            for (int i = 0; i < count; i++)
            {
                var (button,detail,teamName) = rosterRows[i];
                int index = rosterPage*count+i;
                button.rect.gameObject.SetActiveFast(index < total);
                if (index >= total) continue;
                if (rosterGroups)
                {
                    var g = rosterGroupRows[index];
                    button.Title($"{g.id}   {g.kind}");
                    teamName.Set(AnalysisRecording.Side(g.team));
                    teamName.color = AnalysisMap.Team(g.team);
                    button.State(false,true);
                    detail.color = AnalysisMap.Team(g.team);
                    detail.Set($"{g.members.Length} members" + (g.target >= 0 ? $"    Target #{g.target}" : ""));
                    continue;
                }
                var unit = rosterMatches[index];
                bool marked = unit == selected || selection.Contains(unit.id);
                button.Title($"#{unit.id}   {UnitName(unit.type)}");
                button.State(marked,true);
                teamName.Set(AnalysisRecording.Side(unit.owner));
                teamName.color = RosterTint(unit.owner,marked);
                detail.color = marked ? OzUi.GM950 : OzUi.Ink;
                detail.Set((unit.maxHp > 0 ? $"HP {unit.hp}/{unit.maxHp}    " : "") + unit.order +
                    (unit.target >= 0 ? $"  #{unit.target}" : ""));
            }
        }

        // -1 closed, -2 first visit, -3 help, otherwise a guided step.
        int guideStep = -1;
        bool guideRoster;
        AnalysisPane guidePane;
        static readonly (string title,string text)[] Tour =
        {
            ("Balance","Compare units, flags and military status. The status score also accounts for offensive power, production sites and fort health."),
            ("Navigator","Click the small map to zoom in or move to another part of the battlefield."),
            ("Units","Filter by team, category or ID. Ctrl + click toggles units or filters. Shift + click selects a range. Earlier order and Later order review decisions."),
            ("Battlefield","Scroll to zoom and drag to pan. Click a territory number to filter the list. Click a unit to inspect its route and orders."),
            ("Timeline","Click the timeline to seek. Space plays or pauses. The arrow keys jump ten seconds. Bookmark saves the current moment."),
            ("Highlights","Jump to match events, bookmarks or timed AI commentary. Previous and Next move through the selected list."),
            ("Layers","Choose 3D models or tactical icons. Toggle health, routes, production and territory information. Some layers require recorded data."),
            ("Export","Save an offline HTML replay or export a ZIP for AI review. Attach the ZIP and paste the copied prompt. Import the returned JSON in the library.")
        };

        void ChangeGuide(int next)
        {
            if (guideStep == -1)
            {
                guideRoster = rosterOpen;
                guidePane = analysisPane;
                analysisPlaying = false;
                if (rosterInput) rosterInput.DeactivateInputField();
            }
            if (guideStep == -2)
            {
                PlayerPrefs.SetInt(OzForkPreferences.AnalysisTutorialKey,1);
                PlayerPrefs.Save();
            }
            guideStep = next;
            rosterOpen = next < 0 ? guideRoster : next is 1 or 2;
            analysisPane = next switch
            {
                5 => AnalysisPane.Highlights, 6 => AnalysisPane.Layers, 7 => AnalysisPane.More,
                < 0 => guidePane, _ => AnalysisPane.None
            };
            dirty = true;
        }

        void DrawGuide(RectTransform panel,float w,float h,float barX,float barWidth,float rosterWidth)
        {
            if (guideStep == -1) return;
            bool help = guideStep == -3, tour = guideStep >= 0;
            var shield = Hud.Img(panel,"Guide",Color.clear);
            shield.rectTransform.TL(0,0,w,h);
            shield.raycastTarget = true;
            var root = shield.rectTransform;
            void Shade(float x,float y,float width,float height,Color color)
            {
                if (width > 0 && height > 0)
                    Hud.Img(root,"Mask",color).rectTransform.TL(x,y,width,height);
            }
            Color dim = new Color32(4,10,17,210);
            float width = help ? 920 : 654, height = help ? 756 : 298;
            float left = (w-width)/2, top = (h-height)/2;
            if (!tour) Shade(0,0,w,h,dim);
            else
            {
                Rect area = guideStep switch
                {
                    0 => new Rect(barX,0,barWidth,67),
                    1 => new Rect(8,72,rosterWidth-16,174),
                    2 => new Rect(6,250,rosterWidth-12,h-332),
                    3 => new Rect(rosterWidth,69,mapArea.x,mapArea.y),
                    4 => new Rect(0,h-80,w,80),
                    _ => new Rect(w-406,62,406,h-142)
                };
                Shade(0,0,w,area.y,dim);
                Shade(0,area.yMax,w,h-area.yMax,dim);
                Shade(0,area.y,area.x,area.height,dim);
                Shade(area.xMax,area.y,w-area.xMax,area.height,dim);
                Shade(area.x,area.y,area.width,3,OzUi.Amber);
                Shade(area.x,area.yMax-3,area.width,3,OzUi.Amber);
                Shade(area.x,area.y,3,area.height,OzUi.Amber);
                Shade(area.xMax-3,area.y,3,area.height,OzUi.Amber);
                if (guideStep == 2) left = rosterWidth+32;
                if (guideStep >= 5) left = w-438-width;
                if (guideStep == 3) { left = 12; top = h-height-90; }
            }
            var box = Hud.Img(root,"Replay guide",new Color32(27,40,53,255)).rectTransform.TL(left,top,width,height);
            void Copy(string message,float y,float size,Color color)
            {
                var text = Hud.Label(box,"Guide text",message,size,color,0,OzStyle.Plain).Body(28,y,width-56);
                text.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,Mathf.Ceil(text.preferredHeight)+4);
                SharpenReplayLabel(text);
            }
            Copy(tour ? (guideStep+1)+" / "+Tour.Length+"    "+Tour[guideStep].title : "Replay Analysis",22,30,OzUi.Amber);
            if (help)
            {
                for (int i = 0; i < Tour.Length; i++)
                {
                    string first = Tour[i].text.Split('.')[0]+".";
                    Copy(Tour[i].title+"    "+first,84+i*73,21,OzUi.Ink);
                }
            }
            else Copy(tour ? Tour[guideStep].text :
                "Would you like a guided tour of Replay Analysis? You can start the tutorial later from Help in the top right.",82,22,OzUi.Ink);
            new AnalysisControl(box,guideStep == -2 ? "Later" : "Close",28,height-68,138,() => ChangeGuide(-1),height:44,help:"Return to the replay.");
            if (tour) new AnalysisControl(box,"Previous",width-336,height-68,148,() => ChangeGuide(guideStep-1),enabled:guideStep>0,height:44,help:"Review the previous step.");
            bool last = guideStep == Tour.Length-1;
            new AnalysisControl(box,tour ? last ? "Finish" : "Next" : "Tutorial",width-176,height-68,148,
                () => ChangeGuide(last ? -1 : tour ? guideStep+1 : 0),true,height:44,help:"Continue the guided tour.");
        }

        void BuildAnalysisPlayer()
        {
            var data = matchAnalysis;
            logRows.Clear();
            previousJump = nextJump = groupFilter = null;
            analysisCaption = null;
            analysisScreen = new Vector2Int(Screen.width,Screen.height);
            float ratio = (float)Mathf.Max(1,Screen.width)/Mathf.Max(1,Screen.height);
            float w = Mathf.Max(1440,1080*ratio), h = w/ratio;
            rosterRows.Clear();
            rosterInput = null;
            var surface = Hud.Img(overlayRoot,"Analysis",new Color32(18,28,37,255));
            surface.raycastTarget = true;
            var panel = surface.rectTransform.TL(0,0,w,h);
            panel.localScale = Vector3.one*(1080/h);
            Label(panel,"OpenZ-VK",16,9,142,21,OzForkOptions.Brand);
            ClipReplayText(Label(panel,"ANALYSIS    /    "+data.Info.map+"    /    "+data.Info.mode,16,34,315,14,OzUi.Ink));
            var teams = data.Participants.OrderBy(t => t).ToArray();
            float barWidth = Mathf.Min(970,w-870);
            float barX = 337+(w-870-barWidth)/2;
            unitBar = new AnalysisBalance(panel,"Units",barX,5,barWidth,teams);
            flagBar = new AnalysisBalance(panel,"Flags",barX,26,barWidth,teams);
            statusBar = new AnalysisBalance(panel,"Military status",barX,47,barWidth,teams);
            void Pane(string title, AnalysisPane pane, float x, float width) =>
                new AnalysisControl(panel,title,w-x,10,width,() =>
                {
                    analysisPane = analysisPane == pane ? AnalysisPane.None : pane;
                    dirty = true;
                },analysisPane == pane);
            Pane("Highlights",AnalysisPane.Highlights,521,124);
            Pane("Layers",AnalysisPane.Layers,391,96);
            Pane("Export",AnalysisPane.More,289,87);
            var library = new AnalysisControl(panel,"To Library",w-196,10,104,ShowAnalysisFiles,true);
            new AnalysisControl(panel,"Help",w-86,10,74,() => ChangeGuide(-3),help:"Read the guide or start the tutorial.");
            library.rect.GetComponent<Image>().color = new Color32(255,218,75,255);

            float side = analysisPane == AnalysisPane.None ? 0 : 406;
            float rosterWidth = rosterOpen ? 352 : 210;
            mapArea = new Vector2(w-side-rosterWidth,h-149);
            if (rosterOpen) BuildRoster(panel,mapArea.y-200);
            var backing = Hud.Img(panel,"Map background",new Color32(8,15,22,255));
            backing.rectTransform.TL(rosterWidth,69,mapArea.x,mapArea.y);
            var map = Hud.Node("Tactical map",backing.transform).gameObject.AddComponent<RawImage>();
            map.texture = overviewTexture && showModels ? (Texture)overviewTexture : analysisTexture;
            map.material = overviewTexture && showModels ? null : terrainMaterial;
            analysisMap = map;
            var navigatorMap = DrawPortfolioImage(panel,map.texture,10,74,rosterWidth-20,168);
            navigatorMap.material = map.material;
            navigatorMap.raycastTarget = true;
            analysisNavigator = navigatorMap.gameObject.AddComponent<PortfolioMinimapNavigation>();
            analysisNavigator.Navigate = uv =>
            {
                focusUnit = -1;
                if (mapZoom <= 1) mapZoom = 2;
                FocusAnalysis(uv);
                DrawAnalysisFrame(analysisIndex);
            };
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
                int oldZone = focusedZone;
                focusedZone = zone == focusedZone ? -1 : zone;
                if (oldZone != focusedZone && rosterOpen) dirty = true;
                int hit = zone < 0 ? overlayMap.Pick(uv) : -1;
                SelectAnalysisUnit(hit,false);
                if ((focusUnit >= 0 || zone >= 0) && (!rosterOpen || rosterGroups))
                { rosterOpen = true; rosterGroups = false; dirty = true; }
                revealSelection = true;
                if (zone < 0) FocusAnalysis(Rect.NormalizedToPoint(map.uvRect,uv));
                DrawAnalysisFrame(analysisIndex);
            });
            Pointer(EventTriggerType.Drag,(pointer,uv) =>
            {
                pointer.eligibleForClick = false;
                focusUnit = -1;
                RectTransformUtility.ScreenPointToLocalPointInRectangle(map.rectTransform,pointer.position-pointer.delta,pointer.pressEventCamera,out var previous);
                FocusAnalysis(map.uvRect.center + Vector2.Scale(Rect.PointToNormalized(map.rectTransform.rect,previous)-uv,map.uvRect.size));
                DrawAnalysisFrame(analysisIndex);
            });
            void Zoom(float factor, Vector2 uv)
            {
                float zoom = Mathf.Clamp(mapZoom*factor,1,8);
                if (zoom == mapZoom) return;
                var point = Rect.NormalizedToPoint(map.uvRect,uv);
                mapZoom = zoom;
                FocusAnalysis(point + (map.uvRect.center-point)/factor);
                DrawAnalysisFrame(analysisIndex);
            }
            Pointer(EventTriggerType.Scroll,(pointer,uv) =>
            {
                if (pointer.scrollDelta.y != 0) Zoom(pointer.scrollDelta.y > 0 ? 2 : .5f,uv);
            });

            if (commentary)
            {
                float width = Mathf.Min(880,mapArea.x-24);
                var strip = Hud.Img(backing.transform,"Commentary",new Color(.025f,.055f,.09f,.91f));
                strip.rectTransform.TL((mapArea.x-width)/2,mapArea.y-65,width,56);
                analysisCaption = Hud.Label(strip.transform,"Comment","",17,OzUi.Ink).Body(12,5,width-24);
            }
            float y = h-46;
            timeLabel = Label(panel,"",16,h-70,148,17,OzUi.Ink);
            var track = Hud.Img(panel,"Timeline",new Color32(47,64,78,255));
            float length = w-208;
            track.rectTransform.TL(182,h-72,length,18);
            track.raycastTarget = true;
            var knob = Hud.Img(track.transform,"Position",OzUi.Amber);
            knob.rectTransform.sizeDelta = new Vector2(14,0);
            AnalysisHint(track.transform,"Click or drag to seek. Gold marks show saved moments.");
            analysisSlider = track.gameObject.AddComponent<Slider>();
            analysisSlider.navigation = new Navigation { mode = Navigation.Mode.None };
            analysisSlider.handleRect = knob.rectTransform;
            analysisSlider.targetGraphic = knob;
            analysisSlider.wholeNumbers = true;
            analysisSlider.maxValue = data.Frames.Length-1;
            analysisSlider.onValueChanged.AddListener(value => SeekAnalysis((int)value));
            bool play = data.Frames.Length > 1;
            var markedPixels = new HashSet<int>();
            void Marker(int index, Color color, int lane)
            {
                float x = length*index/Math.Max(1,data.Frames.Length-1);
                if (!markedPixels.Add(Mathf.RoundToInt(x/5)*3+lane)) return;
                Hud.Img(track.transform,"Marker",color).rectTransform.TL(x-1.5f,lane*6,3,6);
            }
            foreach (long tick in bookmarks) Marker(FrameFor(tick,true),OzUi.Amber,0);
            for (int i = 0; !showBookmarks && i < LogCount; i++)
                Marker(LogFrame(i),commentary ? OzUi.Amber : OzUi.Ink,2);
            knob.transform.SetAsLastSibling();

            playButton = new AnalysisControl(panel,analysisPlaying ? "Pause" : "Play",12,y,92,ToggleAnalysisPlayback,true,play);
            rewind = new AnalysisControl(panel,"-10 s",182,y,72,() => SeekTime(analysisTime-10));
            advance = new AnalysisControl(panel,"+10 s",260,y,72,() => SeekTime(analysisTime+10));
            AnalysisControl speed = null;
            speed = new AnalysisControl(panel,analysisSpeed+"x",110,y,66,() =>
            {
                analysisSpeed = analysisSpeed switch { 1 => 2, 2 => 4, 4 => 8, 8 => -2, -2 => -1, -1 => -.5f, -.5f => .5f, _ => 1 };
                speed.Title(analysisSpeed+"x");
            },enabled:play,help:"Cycle playback rates from -2x to 8x. Negative speeds play backward.");
            bookmarkButton = new AnalysisControl(panel,"Bookmark",344,y,114,() => AnalysisAction(ToggleBookmark));
            new AnalysisControl(panel,"Units",464,y,92,() => { rosterOpen = !rosterOpen; dirty = true; },rosterOpen);
            unitDetails = Label(panel,"",570,y+11,w-874,16,OzUi.Ink);
            ClipReplayText(unitDetails);
            zoomOut = new AnalysisControl(panel,"-",w-291,y,48,() => Zoom(.5f,Vector2.one*.5f));
            zoomLabel = Hud.Label(panel,"Zoom","",16,OzUi.Ink).At(w-216,y+17,OzH.C,true,50);
            zoomIn = new AnalysisControl(panel,"+",w-189,y,48,() => Zoom(2,Vector2.one*.5f));
            resetView = new AnalysisControl(panel,"Reset view",w-130,y,118,() =>
            {
                mapZoom = 1; selection.Clear(); anchorUnit = focusUnit = focusedZone = -1; groupId = null;
                if (rosterOpen) { rosterGroups = false; dirty = true; }
                FocusAnalysis(Vector2.one*.5f);
                DrawAnalysisFrame(analysisIndex);
            });

            if (side > 0)
            {
                var drawer = Hud.Node("Analysis panel",panel).TL(w-side+14,66,side-28,mapArea.y-22);
                if (analysisPane == AnalysisPane.Layers) BuildAnalysisLayers(drawer);
                else if (analysisPane == AnalysisPane.More) BuildAnalysisTools(drawer);
                else BuildHighlights(drawer);
            }
            DrawAnalysisFrame(analysisIndex);
            if (guideStep == -1 && !PlayerPrefs.HasKey(OzForkPreferences.AnalysisTutorialKey)) ChangeGuide(-2);
            DrawGuide(panel,w,h,barX,barWidth,rosterWidth);
        }

        void BuildAnalysisLayers(RectTransform panel)
        {
            Label(panel,"MAP LAYERS",0,10,180,17,OzUi.Ink);
            new AnalysisControl(panel,"3D models",192,3,186,() => { showModels = !showModels; dirty = true; },
                showModels && overviewTexture,overviewTexture,help:"Show static 3D models or switch to the tactical map with icons.");
            int i = 0;
            void Layer(MapLayer layer, string title)
            {
                AnalysisControl toggle = null;
                toggle = new AnalysisControl(panel,title,i%2*192,48+i/2*46,186,() =>
                {
                    layers ^= layer;
                    toggle.State((layers & layer) != 0,true);
                    DrawAnalysisFrame(analysisIndex);
                },(layers & layer) != 0,(availableLayers & layer) != 0,40);
                i++;
            }
            Layer(MapLayer.Shapes,"Unit icons"); Layer(MapLayer.Names,"Names");
            AnalysisControl all = null, damaged = null;
            bool healthAvailable = (availableLayers & MapLayer.Health) != 0;
            void Health(MapLayer mode)
            {
                layers = (layers & ~(MapLayer.Health | MapLayer.Damaged)) | mode;
                all.State(mode == MapLayer.Health,true);
                damaged.State(mode == MapLayer.Damaged,true);
                DrawAnalysisFrame(analysisIndex);
            }
            all = new AnalysisControl(panel,"Health",0,94,186,() => Health(MapLayer.Health),
                (layers & MapLayer.Health) != 0,healthAvailable,40);
            damaged = new AnalysisControl(panel,"Health (damaged)",192,94,186,() => Health(MapLayer.Damaged),
                (layers & MapLayer.Damaged) != 0,healthAvailable,40);
            i += 2;
            Layer(MapLayer.Fire,"Gunfire"); Layer(MapLayer.Production,"Production");
            Layer(MapLayer.Borders,"Ownership"); Layer(MapLayer.Numbers,"Territory numbers");
            Layer(MapLayer.Opening,"Opening race"); Layer(MapLayer.Paths,"All routes");
            Layer(MapLayer.Idle,"Idle units"); Layer(MapLayer.Orders,"Orders");
            Layer(MapLayer.Groups,"Groups");
            groupFilter = new AnalysisControl(panel,"Group list",192,324,186,ShowGroupList,height:40,help:"Choose a recorded group in the left panel or clear the group filter.");
            Label(panel,"READING THE MAP",0,380,370,16,OzUi.Ink);
            Hud.Label(panel,"Map key","Solid borders and shading show current control. Click a number to inspect a territory. Click a unit to follow it and see its route.",16,OzUi.Ink).Body(0,402,370);
            Label(panel,"ESTIMATED OPENING",0,523,370,16,OzUi.Ink);
            Hud.Label(panel,"Race key","Gold dots and diamonds mark disputed flags. Team dashes and circles show a lead of more than 20 seconds to a flag.",16,AnalysisMap.Disputed).Body(0,557,370);
            Hud.Label(panel,"Estimate","Estimates use starting positions, terrain and unit speeds. Unclassified flags have no marker.",16,OzUi.Muted).Body(0,680,370);
        }

        void BuildAnalysisTools(RectTransform panel)
        {
            Label(panel,"EXPORT",0,10,370,17,OzUi.Ink);
            new AnalysisControl(panel,"Export HTML",0,48,186,() => ExportAnalysis(true),enabled:exportTask == null,height:40);
            new AnalysisControl(panel,"Export for AI",192,48,186,() => ExportAnalysis(false),enabled:exportTask == null,height:40);
            new AnalysisControl(panel,"Copy prompt",192,96,186,() => CopyAnalysisPrompt(AnalysisExport.ZipPrompt(matchAnalysis.Info.id)),
                height:38,help:"Copy START.txt again. Attach the ZIP and paste this prompt into your AI chat.");
            Hud.Label(panel,"ZIP guide","Export for AI copies START.txt to the clipboard. Attach the ZIP and paste the prompt into your AI chat. Import the returned commentary.json from the library.",17,OzUi.Ink).Body(0,488,370);
            Label(panel,"AI COMMENTARY",0,148,370,17,OzUi.Ink);
            new AnalysisControl(panel,"AI settings",0,186,186,() =>
            {
                analysisPlaying = false;
                apiPrompt = AnalysisApi.Prepare(matchAnalysis,Application.systemLanguage.ToString());
                analysisNotice = "";
                apiSettings = true;
                dirty = true;
            },height:40);
            new AnalysisControl(panel,"Summary",192,186,186,() => { analysisPlaying = false; summaryOpen = true; dirty = true; },
                enabled: !string.IsNullOrWhiteSpace(analysisNotes?.summary),height:40);
            Hud.Label(panel,"Notes",analysisNotes?.Identity ?? "Import AI JSON from the library or generate commentary in AI settings.",16,OzUi.Ink).Body(0,250,370);
            Hud.Label(panel,"Export status",analysisNotice,16,OzUi.Amber).Body(0,376,370);
            new AnalysisControl(panel,"Replays",0,784,186,() => { CloseAnalysis(); analysisTab = false; dirty = true; });
            new AnalysisControl(panel,"Main menu",192,784,186,() => { replayStatus = ""; CloseOverlay(); });
        }

        void BuildHighlights(RectTransform panel)
        {
            new AnalysisControl(panel,"Match",0,0,112,() => SwitchLog(false),!commentary && !showBookmarks,matchAnalysis.Highlights.Count > 0);
            new AnalysisControl(panel,"Bookmarks",118,0,122,() => SwitchLog(false,true),showBookmarks,bookmarks.Count > 0);
            new AnalysisControl(panel,"Commentary",246,0,132,() => SwitchLog(true),commentary,comments.Length > 0);
            previousJump = new AnalysisControl(panel,"Previous",0,49,186,() => JumpEvent(-1));
            nextJump = new AnalysisControl(panel,"Next",192,49,186,() => JumpEvent(1));
            int total = LogCount;
            if (total == 0) Label(panel,"No highlights in this recording.",0,132,370,16,OzUi.Muted);
            for (int i = 0; i < Rows && eventPage*Rows+i < total; i++)
            {
                int n = eventPage*Rows+i, frame = LogFrame(n);
                var row = new AnalysisControl(panel,"",0,106+i*48,378,() => SelectAnalysisEvent(n,frame),height:44);
                Label(row.rect,AnalysisClock(matchAnalysis.Frames[frame].gameTime),10,16,58,15,OzUi.Muted);
                var title = Label(row.rect,LogText(n),76,16,292,16,OzUi.Ink);
                ClipReplayText(title);
                logRows.Add((frame,title));
            }
            if (total > Rows)
            {
                new AnalysisControl(panel,"Back",0,602,112,() => { eventPage--; dirty = true; },enabled:eventPage > 0);
                Hud.Label(panel,"Page",$"{eventPage+1} / {(total+Rows-1)/Rows}",16,OzUi.Ink).At(189,619,OzH.C,true,142);
                new AnalysisControl(panel,"More",266,602,112,() => { eventPage++; dirty = true; },enabled:(eventPage+1)*Rows < total);
            }
            Hud.Label(panel,"Analysis detail",analysisNotice,16,OzUi.Amber).Body(0,670,370);
        }

        void SwitchLog(bool showComments, bool marks = false)
        {
            commentary = showComments;
            showBookmarks = marks;
            eventPage = 0;
            analysisNotice = showComments ? analysisNotes?.Identity ?? "" : "";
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
                exportPrompt = html ? null : AnalysisExport.ZipPrompt(match.Info.id);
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

using System;
using System.IO;
using System.Globalization;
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

        bool planInitialized, showModels;
        int modelPage;
        string planEffort = "auto";
        AnalysisChatGPT.State planState = new();
        Task<AnalysisChatGPT.State> planTask;
        System.Threading.CancellationTokenSource planCancel;
        bool UsingPlan => apiProvider == AnalysisApi.Provider.ChatGPT;
        bool UsingClaude => apiProvider == AnalysisApi.Provider.Claude;
        Task<string> claudeSession;
        string claudeStatus = "";
        string claudeModel = "sonnet";

        void CheckClaude(bool login)
        {
            if (planCancel != null || apiTask != null) return;
            apiModel = "";
            claudeStatus = login ? "Complete sign-in in Claude Code and your browser." : "Checking Claude Code...";
            planCancel = new System.Threading.CancellationTokenSource(TimeSpan.FromSeconds(login ? 180 : 20));
            var token = planCancel.Token;
            claudeSession = Task.Run(() => AnalysisClaude.Connect(login, token));
            dirty = true;
        }

        void BuildClaude(RectTransform panel)
        {
            Label(panel, claudeStatus, 36, 224, 1680, 21, OzUi.Ink);
            if (claudeSession != null)
            {
                LibraryButton(panel, "CANCEL", 36, 696, 230, () => planCancel.Cancel());
                return;
            }
            LibraryButton(panel, "SIGN IN WITH CLAUDE CODE", 36, 282, 362, () => CheckClaude(true));
            LibraryButton(panel, "CHECK SESSION", 414, 282, 256, () => CheckClaude(false));
            LibraryButton(panel, "INSTALL GUIDE", 686, 282, 230,
                () => Application.OpenURL("https://code.claude.com/docs/en/setup"));
            Label(panel, "Use the native Windows installer. Claude Code manages your account and subscription.", 36, 345, 1680, 19, OzUi.Muted);
            void Model(string name, int x) => Button(panel, name.ToUpperInvariant(), x, 418, 240, () =>
            {
                claudeModel = name;
                if (apiModel.Length > 0) apiModel = name;
                dirty = true;
            }, claudeModel == name);
            Model("sonnet", 36);
            Model("opus", 292);
            Model("haiku", 548);
            Label(panel, $"GENERATE COMMENTS sends {apiPrompt.Length:N0} characters to Claude, including rules, events and 15-second snapshots.",
                36, 504, 1680, 20, OzUi.Ink);
            Label(panel, "Model availability and usage limits depend on your Claude plan.", 36, 554, 1680, 19, OzUi.Muted);
            LibraryButton(panel, "DONE", 36, 696, 212, () => { apiSettings = false; dirty = true; }, true);
        }

        void BeginPlan(AnalysisChatGPT.ActionType action)
        {
            if (planTask != null || apiTask != null) return;
            showModels = false;
            planCancel = new System.Threading.CancellationTokenSource(TimeSpan.FromMinutes(3));
            var token = planCancel.Token;
            var context = System.Threading.SynchronizationContext.Current;
            planTask = Task.Run(() => AnalysisChatGPT.Update(action,
                url => context.Post(_ => { if (!token.IsCancellationRequested) Application.OpenURL(url); }, null), token));
            dirty = true;
        }

        void TickPlan()
        {
            if (claudeSession?.IsCompleted == true)
            {
                var error = claudeSession.Exception?.GetBaseException();
                if (claudeSession.IsCompletedSuccessfully && !planCancel.IsCancellationRequested)
                {
                    apiModel = claudeModel;
                    claudeStatus = "Connected to your Claude subscription.";
                }
                else claudeStatus = error is IOException ? error.Message : "Session check failed or cancelled. Try CHECK SESSION.";
                claudeSession = null;
                planCancel.Dispose();
                planCancel = null;
                dirty = true;
            }
            if (planTask?.IsCompleted != true) return;
            planState = planTask.IsCompletedSuccessfully ? planTask.Result : new AnalysisChatGPT.State { Status = "Connection cancelled." };
            planTask = null;
            planCancel.Dispose();
            planCancel = null;
            if (UsingPlan)
            {
                string saved = PlayerPrefs.GetString("oz_vk_review_model", "");
                var model = planState.Models.FirstOrDefault(m => m.slug == saved) ?? planState.Models.FirstOrDefault();
                apiModel = model?.slug ?? "";
                string effort = PlayerPrefs.GetString("oz_vk_review_effort", "auto");
                planEffort = model != null && model.slug == saved && model.Levels.Contains(effort) ? effort : "auto";
            }
            dirty = true;
        }

        void BuildPlan(RectTransform panel)
        {
            void Control(string title, int x, int w, AnalysisChatGPT.ActionType action) =>
                Button(panel, title, x, 218, w, () => BeginPlan(action), centered: true);
            void Done() { apiSettings = false; showModels = false; dirty = true; }
            if (planTask != null)
            {
                Label(panel, "Connecting to ChatGPT. Complete any sign-in request in your browser.", 36, 302, 1620, 22, OzUi.Ink);
                LibraryButton(panel, "CANCEL", 36, 696, 230, () => planCancel.Cancel());
                return;
            }
            string Short(string value) => new string((value ?? "").Where(c => !char.IsControl(c) && c != '<' && c != '>').Take(52).ToArray());
            Control(planState.Connected ? "RECONNECT" : "CONTINUE WITH CHATGPT", 36, 416, AnalysisChatGPT.ActionType.Connect);
            if (planState.Connected) Control("REFRESH LIST", 468, 290, AnalysisChatGPT.ActionType.Refresh);
            if (planState.Client != null) Control("ADD ACCOUNT", 774, 278, AnalysisChatGPT.ActionType.Add);
            if (planState.Multiple) Control("NEXT ACCOUNT", 1068, 310, AnalysisChatGPT.ActionType.Next);
            if (planState.Connected) Control("SIGN OUT", 1394, 279, AnalysisChatGPT.ActionType.Logout);
            Label(panel, "ACCOUNT    " + Short(planState.Name), 36, 292, 1640, 20, OzUi.Ink);
            var models = planState.Models;
            var current = models.FirstOrDefault(m => m.slug == apiModel);
            string Name(AnalysisChatGPT.Model m) => Short(string.IsNullOrEmpty(m.display_name) ? m.slug : m.display_name);
            if (current != null)
            {
                Button(panel, "MODEL    " + Name(current) + (showModels ? "    [-]" : "    [+]"), 36, 345, 1020, () =>
                {
                    showModels = !showModels;
                    modelPage = Array.IndexOf(models, current) / 8;
                    dirty = true;
                }, centered: true);
                if (showModels)
                {
                    int i = 0;
                    foreach (var m in models.Skip(modelPage * 8).Take(8))
                    {
                        Button(panel, Name(m), 36 + i%2*842, 413 + i/2*60, 810, () =>
                        {
                            if (apiModel != m.slug) planEffort = "auto";
                            apiModel = m.slug;
                            PlayerPrefs.SetString("oz_vk_review_model", apiModel);
                            PlayerPrefs.SetString("oz_vk_review_effort", planEffort);
                            showModels = false;
                            dirty = true;
                        }, m == current, centered: true);
                        i++;
                    }
                    LibraryButton(panel, "PREVIOUS", 1080, 696, 255, () => { modelPage--; dirty = true; }, enabled: modelPage > 0);
                    LibraryButton(panel, "NEXT", 1350, 696, 255, () => { modelPage++; dirty = true; }, enabled: models.Length > (modelPage+1)*8);
                    LibraryButton(panel, "BACK", 36, 696, 215, () => { showModels = false; dirty = true; });
                    return;
                }
                var levels = current.Levels;
                Label(panel, "REASONING EFFORT", 36, 440, 325, 19, OzUi.Ink);
                int width = Math.Min(205, 1310 / levels.Length);
                int x = 363;
                foreach (string level in levels)
                {
                    Button(panel, level.ToUpperInvariant(), x, 426, width - 8, () =>
                    {
                        planEffort = level;
                        PlayerPrefs.SetString("oz_vk_review_model", apiModel);
                        PlayerPrefs.SetString("oz_vk_review_effort", level);
                        dirty = true;
                    }, level == planEffort, centered: true);
                    x += width;
                }
            }
            Label(panel, planState.Status ?? "", 36, 508, 1660, 20, OzUi.Amber);
            Label(panel, $"GENERATE COMMENTS sends {apiPrompt.Length:N0} characters to OpenAI including rules, events and 15-second snapshots.",
                36, 560, 1660, 19, OzUi.Ink);
            Label(panel, "Your session is encrypted for this Windows user. No automatic fallback to API billing.", 36, 605, 1660, 19, OzUi.Muted);
            LibraryButton(panel, "DONE", 36, 696, 215, Done, true);
        }

        void BuildApiSettings()
        {
            var panel = Panel("AI COMMENTARY", 72, 131, 1776, 810);
            Label(panel, matchAnalysis.Info.map + "   " + matchAnalysis.Info.id, 36, 82, 1550, 20, OzUi.Ink);
            bool custom = apiProvider == AnalysisApi.Provider.Compatible;
            bool edit = apiTask == null && planCancel == null;
            void ProviderButton(string title, int x, int width, AnalysisApi.Provider provider) =>
                Button(panel, title, x, 137, width, () => ChangeProvider(provider), apiProvider == provider, enabled: edit);
            ProviderButton("OPENAI", 36, 196, AnalysisApi.Provider.OpenAI);
            ProviderButton("ANTHROPIC API", 248, 240, AnalysisApi.Provider.Anthropic);
            ProviderButton("OPENAI COMPATIBLE", 504, 340, AnalysisApi.Provider.Compatible);
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            ProviderButton("CHATGPT SUBSCRIPTION", 860, 414, AnalysisApi.Provider.ChatGPT);
            ProviderButton("CLAUDE SUBSCRIPTION", 1290, 430, AnalysisApi.Provider.Claude);
            if (UsingClaude) { BuildClaude(panel); return; }
            if (UsingPlan) { BuildPlan(panel); return; }
#endif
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
            Label(panel, $"GENERATE COMMENTS will send {apiPrompt.Length:N0} characters to {provider} including rules, events and 15-second snapshots.",
                36, 470, 1670, 20, OzUi.Ink);
            Label(panel, "Your provider may charge for this request. The key is cleared when you leave this match.", 36, 515, 1670, 19, OzUi.Muted);
            LibraryButton(panel, "DONE", 36, 696, 212, () =>
            {
                apiSettings = false;
                dirty = true;
            }, true);
            LibraryButton(panel, "CLEAR KEY", 268, 696, 243, () => { apiKey = ""; dirty = true; });
        }

        sealed class ReviewProgress
        {
            internal volatile string Stage = "Preparing match data";
            internal readonly System.Diagnostics.Stopwatch Clock = System.Diagnostics.Stopwatch.StartNew();
        }

        ReviewProgress reviewProgress;
        OzText reviewStatus;
        string reviewMessage = "";

        void UpdateReviewProgress()
        {
            if (reviewProgress == null || reviewStatus == null || !reviewStatus.graphic) return;
            string stage = apiCancellation?.IsCancellationRequested == true ? "Cancelling request" : reviewProgress.Stage;
            reviewStatus.Set($"{stage}   {AnalysisClock(reviewProgress.Clock.Elapsed.TotalSeconds)}");
        }

        void GenerateReview()
        {
            if (apiTask != null)
            {
                apiCancellation.Cancel();
                UpdateReviewProgress();
                return;
            }
            analysisPlaying = false;
            apiCancellation = new System.Threading.CancellationTokenSource();
            var token = apiCancellation.Token;
            var progress = reviewProgress = new ReviewProgress();
            var match = matchAnalysis;
            var provider = apiProvider;
            string url = apiBase, model = apiModel.Trim(), key = apiKey;
            string account = UsingPlan ? planState.Client : null, effort = planEffort;
            apiTask = Task.Run(async () =>
            {
                string prompt = AnalysisApi.Prepare(match);
                token.ThrowIfCancellationRequested();
                return await AnalysisApi.Request(provider, url, model, key, prompt, match, token,
                    progress: stage => progress.Stage = stage, account: account, effort: effort).ConfigureAwait(false);
            }, token);
            dirty = true;
        }

        void SaveReview(AnalysisNotes notes)
        {
            notes.Validate(matchAnalysis);
            notes.Save(DebugSession.DebugDirectory);
            analysisNotes = notes;
            SwitchLog();
        }

        void FinishReview()
        {
            var response = apiTask;
            bool cancelled = apiCancellation.IsCancellationRequested;
            apiTask = null;
            apiCancellation.Dispose();
            apiCancellation = null;
            reviewProgress = null;
            dirty = true;
            if (cancelled || response.IsCanceled)
            {
                reviewMessage = cancelled ? "Request cancelled." : "Request timed out.";
                return;
            }
            if (!response.IsCompletedSuccessfully)
            {
                var error = response.Exception?.GetBaseException();
                reviewMessage = error is IOException or InvalidDataException ? error.Message :
                    "Request failed. Check the connection, provider settings and response format.";
                return;
            }
            try
            {
                SaveReview(response.Result);
                reviewMessage = $"Saved {analysisNotes.comments.Length} comments for this replay.";
            }
            catch (Exception ex) { reviewMessage = "Could not save this review. " + ex.Message; }
        }

        void ChangeProvider(AnalysisApi.Provider provider, string url = "")
        {
            if (apiProvider == provider && (url == "" || apiBase == url)) return;
            apiProvider = provider;
            showModels = false;
            PlayerPrefs.SetInt("oz_vk_review_subscription", UsingClaude ? 2 : UsingPlan ? 1 : 0);
            if (UsingPlan) BeginPlan(AnalysisChatGPT.ActionType.Refresh);
            if (UsingClaude) CheckClaude(false);
            apiBase = url;
            analysisNotice = "";
            apiKey = apiModel = "";
            dirty = true;
        }

        enum AnalysisPane { None, Stats, Comments, Bookmarks, Layers, More }
        AnalysisPane analysisPane;
        bool analysisTab, analysisPlaying, commentary, showBookmarks;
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
                if (overviewWork.MoveNext())
                {
                    if (analysisLoadFill) analysisLoadFill.fillAmount = overview.ConversionProgress;
                    return;
                }
                overviewWork = null;
                overviewTexture = overview.Texture;
                overview.RenderSample(matchAnalysis.Frames[analysisIndex],null,matchAnalysis.Obstacles,analysisMotion);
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
            int edge = Mathf.Min(SystemInfo.maxTextureSize,SystemInfo.graphicsMemorySize >= 4096 ? 4096 : 3072);
            overview = new Experimental.OzPortfolioKit.Preview(grid,true,edge);
            if (overview.RestoreTerrain(map)) { yield return null; overview.RenderOverview(); yield break; }
            var work = overview.Build(terrainOnly:true);
            try { while (work.MoveNext()) yield return null; }
            finally { (work as IDisposable)?.Dispose(); }
            // Allow the GPU Resident Drawer to register the converted terrain before rendering.
            yield return null;
            yield return null;
            overview.RenderOverview();
            overview.CacheAnalysisTerrain(map);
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
                if (bookmarks.Count == 0) eventPage = 0;
                else
                {
                    int index = bookmarks.BinarySearch(tick);
                    eventPage = index < 0 ? Math.Min(eventPage,(bookmarks.Count-1)/Rows) : index/Rows;
                }
            }
        }

        string analysisLogDetail = "";
        string analysisPath, deletePath, analysisNotice = "";
        FileInfo[] analysisFiles = Array.Empty<FileInfo>();
        AnalysisRecording matchAnalysis;
        Task<(AnalysisRecording match, (int width, int height, Color32[] pixels, MapLayer available) terrain)> analysisLoad;
        int analysisIndex, analysisPage, eventPage;
        float analysisSpeed = 1;
        double analysisTime;
        AnalysisMotion analysisMotion = new();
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
        int LogCount => showBookmarks ? bookmarks.Count : comments.Length;
        int LogFrame(int i) => showBookmarks ? FrameFor(bookmarks[i],true) : FrameFor(comments[i].seconds,false);
        string LogText(int i) => showBookmarks ? "Bookmark " + (i+1) : comments[i].text;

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
            if (analysisNavigator)
            {
                analysisNavigator.gameObject.SetActiveFast(rosterOpen || mapZoom > 1);
                if (rosterOpen || mapZoom > 1) analysisNavigator.ShowArea(analysisMap.uvRect);
            }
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
            selection.Clear(); anchorUnit = -1;
            focusUnit = -1;
            analysisLogDetail = LogText(n);
            chosenComment = showBookmarks ? null : comments[n];
            if (chosenComment?.Marked == true)
            {
                mapZoom = 1;
                FocusAnalysis(Vector2.one * .5f);
            }
            SeekAnalysis(frame);
            dirty = true;
        }

        OzText timeLabel, analysisCaption, zoomLabel;
        AnalysisNotes analysisNotes;
        [Serializable] sealed class PersonalComments { public List<AnalysisNotes.Comment> items = new(); }
        PersonalComments personal = new();
        string personalPath, draftComment;
        AnalysisNotes.Comment[] comments = Array.Empty<AnalysisNotes.Comment>();
        void MergeComments()
        {
            bool first = comments.Length == 0;
            comments = (analysisNotes?.comments ?? Array.Empty<AnalysisNotes.Comment>())
                .Concat(personal.items).OrderBy(n => n.seconds).ToArray();
            if (first && comments.Length > 0) commentary = true;
        }

        AnalysisNotes.Comment activeComment, chosenComment;
        AnalysisNotes.Comment draftHighlights;
        AnalysisMap mapEffects, navigatorEffects;
        OzText highlightCount;
        int lastHighlightUnit = -1;
        double lastHighlightClick;
        Vector2? editorPosition;

        void BeginComment()
        {
            analysisPlaying = false;
            draftComment = "";
            draftHighlights = new AnalysisNotes.Comment
            {
                seconds = matchAnalysis.Frames[analysisIndex].gameTime,
                unitIds = Array.Empty<int>(), areas = Array.Empty<AnalysisNotes.Area>()
            };
            editorPosition = null;
            lastHighlightUnit = -1;
            analysisNotice = "";
            dirty = true;
        }

        void DrawCommentEffects()
        {
            var note = draftComment != null ? draftHighlights : activeComment;
            mapEffects.Effects(matchAnalysis, overlayMap, analysisMap.uvRect, analysisTime, analysisFog, note, false);
            if (navigatorEffects)
                navigatorEffects.Effects(matchAnalysis, overlayMap, new Rect(0,0,1,1), analysisTime, analysisFog, note, true);
            if (draftComment != null && highlightCount != null && highlightCount.graphic)
                highlightCount.Set($"{draftHighlights.unitIds.Length} units   /   {draftHighlights.areas.Length} areas");
        }

        void MarkUnit(int id)
        {
            double now = Time.unscaledTimeAsDouble;
            if (id >= 0 && id == lastHighlightUnit && now - lastHighlightClick <= .4)
            {
                var ids = draftHighlights.unitIds.ToList();
                if (!ids.Remove(id)) ids.Add(id);
                draftHighlights.unitIds = ids.ToArray();
                lastHighlightUnit = -1;
                DrawCommentEffects();
                return;
            }
            lastHighlightClick = now;
            lastHighlightUnit = id;
        }

        void MarkArea(Vector2 lo, Vector2 hi)
        {
            int width = matchAnalysis.Map.width * 16, height = matchAnalysis.Map.height * 16;
            var a = Rect.NormalizedToPoint(analysisMap.uvRect, lo);
            var b = Rect.NormalizedToPoint(analysisMap.uvRect, hi);
            int x = Mathf.RoundToInt(Mathf.Clamp01(a.x) * width);
            int y = Mathf.RoundToInt(Mathf.Clamp01(1 - b.y) * height);
            var area = new AnalysisNotes.Area
            {
                x = x, y = y, w = Mathf.RoundToInt(Mathf.Clamp01(b.x) * width) - x,
                h = Mathf.RoundToInt(Mathf.Clamp01(1 - a.y) * height) - y
            };
            if (!area.Within(width, height)) return;
            draftHighlights.areas = draftHighlights.areas.Append(area).ToArray();
            lastHighlightUnit = -1;
            DrawCommentEffects();
        }

        void DrawCommentEditor(RectTransform panel, float w, float h, float rosterWidth)
        {
            // Keep the battlefield interactive while locking the timeline and other panels.
            void Block(float x, float y, float width, float height)
            {
                if (width <= 0 || height <= 0) return;
                var blocker = Hud.Img(panel, "Paused controls", new Color(0,0,0,.4f));
                blocker.rectTransform.TL(x,y,width,height);
                blocker.raycastTarget = true;
            }
            Block(0,0,w,69);
            Block(0,h-80,w,80);
            Block(0,69,rosterWidth,h-149);
            Block(rosterWidth+mapArea.x,69,w-rosterWidth-mapArea.x,h-149);

            const int width = 550, height = 294;
            var box = Hud.Img(panel,"Comment editor", LibrarySurface);
            box.raycastTarget = true;
            void Move(Vector2 pos)
            {
                pos.x = Mathf.Clamp(pos.x, 0, w - width);
                pos.y = Mathf.Clamp(pos.y, 0, h - height);
                box.rectTransform.TL(pos.x, pos.y, width, height);
                editorPosition = pos;
            }
            Move(editorPosition ?? new Vector2(w - width - 18, h - height - 90));
            var rect = box.rectTransform;
            Hud.Border(rect, LibraryMuted, 1);
            var handle = Hud.Img(rect, "Drag comment window", LibraryRaised);
            handle.rectTransform.TL(1,1,width-2,42);
            handle.raycastTarget = true;
            LibraryText(rect, "ADD COMMENT   /   " + AnalysisClock(draftHighlights.seconds), 16, 0, 330, 44, 18, LibraryInk);
            LibraryText(rect, "DRAG TO MOVE", 374, 0, 160, 44, 14, LibraryMuted, OzH.R);
            var drag = new EventTrigger.Entry { eventID = EventTriggerType.Drag };
            drag.callback.AddListener(input =>
            {
                var pointer = (PointerEventData)input;
                if (RectTransformUtility.ScreenPointToLocalPointInRectangle(panel, pointer.position, pointer.pressEventCamera, out var current) &&
                    RectTransformUtility.ScreenPointToLocalPointInRectangle(panel, pointer.position - pointer.delta, pointer.pressEventCamera, out var previous))
                    Move(editorPosition.Value + Vector2.Scale(current - previous, new Vector2(1,-1)));
            });
            handle.gameObject.AddComponent<EventTrigger>().triggers.Add(drag);
            LibraryText(rect, "Double-click units to highlight or unmark them.", 16, 49, 518, 24, 16, LibraryInk);
            LibraryText(rect, "Drag on the map to highlight an area. Save to keep both.", 16, 73, 518, 24, 16, LibraryInk);
            var input = Input(rect, "", 16, 105, 518, "", s => draftComment = s, 160, 82, 17);
            input.lineType = InputField.LineType.MultiLineNewline;
            input.textComponent.alignment = TextAnchor.UpperLeft;
            input.textComponent.horizontalOverflow = HorizontalWrapMode.Wrap;
            input.textComponent.rectTransform.Fill(12, 8, 12, 8);
            input.text = draftComment;
            input.ActivateInputField();
            highlightCount = LibraryText(rect, "", 16, 191, 265, 36, 16, OzUi.Amber);
            DrawCommentEffects();
            LibraryButton(rect, "UNDO AREA", 282, 192, 126, () =>
            {
                int count = draftHighlights.areas.Length;
                if (count > 0) Array.Resize(ref draftHighlights.areas, count - 1);
                DrawCommentEffects();
            }, height: 34);
            LibraryButton(rect, "CLEAR ALL", 414, 192, 120, () =>
            {
                draftHighlights.areas = Array.Empty<AnalysisNotes.Area>();
                draftHighlights.unitIds = Array.Empty<int>();
                DrawCommentEffects();
            }, height: 34);
            LibraryText(rect, analysisNotice, 16, 239, 250, 40, 15, OzUi.AlertText);
            LibraryButton(rect, "CANCEL", 280, 239, 122, () => { draftComment = null; dirty = true; });
            LibraryButton(rect, "SAVE", 412, 239, 122, () => AnalysisAction(() =>
            {
                if (string.IsNullOrWhiteSpace(draftComment)) { analysisNotice = "Enter a comment."; return; }
                var note = draftHighlights;
                note.text = draftComment.Trim();
                var updated = new PersonalComments { items = new List<AnalysisNotes.Comment>(personal.items) { note } };
                File.WriteAllText(personalPath + ".tmp", JsonUtility.ToJson(updated));
                if (File.Exists(personalPath)) File.Replace(personalPath + ".tmp", personalPath, null);
                else File.Move(personalPath + ".tmp", personalPath);
                personal = updated;
                draftComment = null;
                SwitchLog();
                chosenComment = note;
                analysisPane = AnalysisPane.Comments;
                eventPage = Array.IndexOf(comments, note) / Rows;
                analysisLogDetail = note.text;
            }), true);
        }

        Task exportTask;
        string exportPrompt;
        void CopyAnalysisPrompt(string prompt, string savedZip = null)
        {
            try
            {
                GUIUtility.systemCopyBuffer = prompt;
                analysisNotice = savedZip == null ? "Prompt copied. Attach the ZIP to your AI chat and paste the prompt." :
                    "Prompt copied. ZIP saved to " + savedZip;
            }
            catch (Exception) { analysisNotice = "Clipboard unavailable. Use START.txt inside the ZIP."; }
            dirty = true;
        }
        string exportPath;
        AnalysisNotes pendingImport;
        static string MatchId(string path) => Path.GetFileNameWithoutExtension(path).Split('-').Last();
        const int Rows = 10;

        readonly HashSet<string> checkedMatches = new(StringComparer.OrdinalIgnoreCase);
        string checkedAnchor, exportFolder;
        string[] deleteSelection;
        LibraryItem[] sendSelection;

        static OzText AnalysisCell(Transform row,string value,float x,float y,float width,float size,Color color,float height=50)
        {
            var cell = Hud.Node("Cell",row).TL(x,y,width,height);
            var text = Hud.Label(cell,"Value",value,size,color,0,OzStyle.Plain).FillParent(OzH.L);
            text.graphic.raycastTarget = false;
            ClipReplayText(text);
            return text;
        }

        void MatchCheckbox(Transform panel,int y,string path,bool marked,bool enabled)
        {
            var hit = Hud.Img(panel,"Select match",Color.clear);
            hit.rectTransform.TL(24,y,52,50);
            hit.raycastTarget = true;
            var square = Hud.Img(hit.transform,"Box",marked ? OzUi.Amber : OzUi.GM950);
            square.rectTransform.TL(15,14,22,22);
            Hud.Border(square.transform,marked ? OzUi.Amber : OzUi.Muted,1.5f);
            if (marked)
            {
                void Stroke(float x,float top,float length,float angle)
                {
                    var line = Hud.Img(square.transform,"Check",OzUi.GM950).rectTransform;
                    line.Anchor(new Vector2(0,1),new Vector2(0,.5f),new Vector2(x,-top),new Vector2(length,3));
                    line.localRotation = Quaternion.Euler(0,0,angle);
                }
                Stroke(4,11,7,-45);
                Stroke(8,16,14,49);
            }
            var button = hit.gameObject.AddComponent<Button>();
            button.targetGraphic = square;
            button.interactable = enabled;
            button.onClick.AddListener(()=>CheckMatch(path));
        }
        Task<string> libraryExport;

        void CheckMatch(string path)
        {
            var keys = Keyboard.current;
            bool ctrl = keys?.ctrlKey.isPressed == true;
            bool shift = keys?.shiftKey.isPressed == true;
            int anchor = shift ? Array.FindIndex(visibleAnalysis, f => f.FullName == checkedAnchor) : -1;
            if (anchor >= 0)
            {
                int end = Array.FindIndex(visibleAnalysis, f => f.FullName == path);
                if (!ctrl) checkedMatches.Clear();
                for (int i = Math.Min(anchor,end); i <= Math.Max(anchor,end); i++)
                    checkedMatches.Add(visibleAnalysis[i].FullName);
            }
            else
            {
                if (!checkedMatches.Add(path)) checkedMatches.Remove(path);
                checkedAnchor = path;
            }
            dirty = true;
        }

        void ExportRecordings(string[] files)
        {
            string folder = Path.Combine(Application.persistentDataPath, "OpenZ-VK", "Replay Exports",
                DateTime.Now.ToString("yyyyMMdd-HHmmss-fff"));
            exportFolder = folder;
            libraryExport = Task.Run(() => AnalysisExport.SaveSelection(files, folder));
            dirty = true;
        }

        void CloseAnalysis()
        {
            planCancel?.Cancel();
            apiCancellation?.Cancel();
            apiCancellation?.Dispose();
            apiCancellation = null;
            apiTask = null;
            reviewProgress = null;
            reviewStatus = null;
            reviewMessage = "";
            apiSettings = false;
            apiKey = "";
            apiPrompt = null;
            ReleaseOverview();
            guideStep = anchorUnit = -1;
            selection.Clear();
            overviewTexture = null;
            rosterOpen = true;
            revealSelection = false;
            rosterRows.Clear();
            rosterMatches.Clear();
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
            analysisMotion = new();
            analysisFog.Release();
            layers = (layers & ~MapLayer.Fog) | MapLayer.Orders;
            analysisPane = AnalysisPane.None;
            focusUnit = focusedZone = -1;
            mapZoom = 1;
            analysisCenter = new Vector2(.5f, .5f);
            showBookmarks = false;
            bookmarks.Clear();
            personal = new(); comments = Array.Empty<AnalysisNotes.Comment>(); draftComment = null; analysisStats = null;
            analysisMap = null;
            analysisNavigator = null;
            matchAnalysis = null;
            analysisLoad = null;
            analysisPath = deletePath = null;
            deleteSelection = null;
            sendSelection = null;
            analysisSlider = null;
            analysisNotes = null;
            activeComment = chosenComment = draftHighlights = null;
            pendingImport = null;
            analysisLogDetail = analysisNotice = "";
        }

        void ShowAnalysisFiles()
        {
            CloseAnalysis();
            dirty = true;
            try
            {
                var folder = new DirectoryInfo(DebugSession.DebugDirectory);
                analysisFiles = folder.Exists ? folder.GetFiles("*.br").OrderByDescending(f => f.LastWriteTimeUtc).ToArray() : Array.Empty<FileInfo>();
                var files = analysisFiles;
                var directory = Path.Combine(Application.streamingAssetsPath, DebugBrotli.FolderName);
                var cache = analysisItems.Where(item => item.DefaultLabel != null).ToDictionary(item => item.File.FullName);
                pendingLibrary = Task.Run(() => files.Select(file =>
                    ReadAnalysisItem(file, directory, cache.TryGetValue(file.FullName, out var item) ? item : null))
                    .Where(item => item != null).ToArray());
                checkedMatches.IntersectWith(analysisFiles.Select(f => f.FullName));
                analysisPage = Math.Min(analysisPage, Math.Max(0, analysisFiles.Length - 1) / Rows);
            }
            catch (Exception ex) { pendingLibrary = null; analysisItems = Array.Empty<LibraryItem>(); analysisFiles = Array.Empty<FileInfo>(); analysisNotice = ex.Message; }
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
                return (recording, AnalysisMap.Bake(recording));
            });
            dirty = true;
        }

        FileInfo[] visibleAnalysis = Array.Empty<FileInfo>();
        LibraryItem[] analysisItems = Array.Empty<LibraryItem>();
        Task<LibraryItem[]> pendingLibrary;

        static LibraryItem ReadAnalysisItem(FileInfo file, string directory, LibraryItem cached)
        {
            string path = file.FullName;
            var item = new LibraryItem
            {
                File = file, Bytes = file.Length, Recorded = file.LastWriteTime, Map = "Unknown",
                Mode = "Unknown", Result = "Unavailable", Duration = -1,
                Status = File.Exists(path + ".send") ? "QUEUED" : File.Exists(path + ".sent") ? "SENT TO VK" :
                    File.Exists(path + ".private") ? "PRIVATE" : "LOCAL"
            };
            if (cached != null && cached.Bytes == file.Length && cached.File.LastWriteTimeUtc == file.LastWriteTimeUtc)
            {
                item.Map = cached.Map;
                item.Mode = cached.Mode;
                item.Recorded = cached.Recorded;
                item.Duration = cached.Duration;
                item.Result = cached.Result;
                item.Winners = cached.Winners;
                item.DefaultLabel = cached.DefaultLabel;
            }
            else try
            {
                var (info, duration, winner) = AnalysisRecording.LibrarySummary(path, directory);
                item.DefaultLabel = AnalysisRecording.DefaultLabel(info.map, info.mode, info.utc);
                if (!string.IsNullOrWhiteSpace(info.map)) item.Map = info.map;
                if (!string.IsNullOrWhiteSpace(info.mode)) item.Mode = info.mode.Split('/')[0].Trim();
                if (DateTime.TryParseExact(info.utc, "yyyyMMdd-HHmmss", CultureInfo.InvariantCulture,
                    DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var utc))
                    item.Recorded = utc.ToLocalTime();
                item.Duration = duration;
                var winners = new SortedSet<int>();
                if (winner is >= 1 and <= 8)
                {
                    winners.Add(winner);
                    foreach (var seat in info.battle?.seats ?? Array.Empty<DebugBattleSeat>())
                        if (seat?.team == AnalysisRecording.Side(winner) && seat.allies != null)
                            foreach (string name in seat.allies)
                                if (Enum.TryParse<Team>(name, true, out var ally) && (int)ally is >= 1 and <= 8)
                                    winners.Add((int)ally);
                }
                item.Winners = winners.ToArray();
                item.Result = winners.Count > 0 ? string.Join(", ", winners.Select(AnalysisRecording.Side)) + " won" :
                    winner < 0 ? "Unfinished" : "No winner";
            }
            catch (Exception) { /* Keep unreadable recordings available for export and deletion. */ }

            if (AnalysisRecording.DisplaysZeroTime(item.Duration))
            {
                try
                {
                    if (DebugReportDelivery.DeleteRecording(path)) return null;
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
                { /* Keep the entry visible and retry on refresh. */ }
            }
            item.Title = item.DefaultLabel == null ? file.Name : DefaultLibraryTitle(item.Mode, item.Recorded);
            try
            {
                var label = new FileInfo(path + ".label");
                if (label.Exists && label.Length <= 1024)
                {
                    string title = File.ReadAllText(label.FullName);
                    if (!string.IsNullOrWhiteSpace(title) && title != item.DefaultLabel) item.Title = title;
                }
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { }
            if (Guid.TryParseExact(MatchId(path), "N", out var id))
            {
                string notes = AnalysisNotes.FileFor(file.DirectoryName, id.ToString("N"));
                if (File.Exists(notes))
                {
                    try { item.Notes = AnalysisNotes.Read(notes).Identity; }
                    catch (Exception) { item.Notes = "Invalid notes"; }
                }
            }
            return item;
        }

        void BuildAnalysis()
        {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            if (!planInitialized)
            {
                planInitialized = true;
                int subscription = PlayerPrefs.GetInt("oz_vk_review_subscription", 0);
                if (subscription == 1) ChangeProvider(AnalysisApi.Provider.ChatGPT);
                if (subscription == 2) ChangeProvider(AnalysisApi.Provider.Claude);
            }
#endif
            if (apiSettings) { BuildApiSettings(); return; }
            var panel = LibrarySurfaceAt(root, "GAME ANALYSIS", 72, 117, 1776, 852);
            bool canExport = analysisLoad == null && libraryExport == null && exportTask == null;
            LibraryText(panel, analysisLoad != null ? "Reading match..." : libraryExport != null ?
                "Exporting matches..." : analysisNotice, 545, 6, 770, 48, 17, OzUi.Amber);
            if (libraryExport == null && exportFolder != null && Directory.Exists(exportFolder))
                LibraryButton(panel, "OPEN FOLDER", 1330, 14, 200, () => Application.OpenURL(new Uri(exportFolder).AbsoluteUri));
            string DisplayName(string path) => analysisItems.FirstOrDefault(item => item.File.FullName == path)?.Title
                ?? Path.GetFileName(path);
            if (sendSelection != null)
            {
                BuildSendConfirmation(panel);
                return;
            }
            if (deleteSelection != null)
            {
                Label(panel,$"Delete {deleteSelection.Length} selected recordings, their notes and bookmarks? Pending uploads will be cancelled.",42,155,1680,20,OzUi.Ink);
                ClipReplayText(Label(panel,string.Join("    /    ",deleteSelection.Take(3).Select(DisplayName)),42,209,1650,16,OzUi.Muted));
                LibraryButton(panel,"CANCEL",42,280,200,()=>{ deleteSelection=null; dirty=true; });
                LibraryButton(panel,"DELETE SELECTED",260,280,275,DeleteAnalysis);
                return;
            }
            if (deletePath != null)
            {
                Label(panel, File.Exists(deletePath + ".send") ? "Cancel the pending upload and delete this local recording and its notes?" : "Delete this local recording and its notes?", 42, 170, 1500, 23, OzUi.Ink);
                LibraryText(panel, DisplayName(deletePath), 42, 215, 1500, 40, 18, LibraryMuted);
                LibraryButton(panel, "CANCEL", 42, 290, 200, () => { deletePath = null; dirty = true; });
                LibraryButton(panel, "DELETE", 264, 290, 200, DeleteAnalysis);
                return;
            }
            LibraryButton(panel, "REFRESH", 1550, 14, 202, ShowAnalysisFiles, enabled: canExport && pendingLibrary == null);
            if (pendingLibrary != null)
            {
                LibraryText(panel, "Reading match details...", 24, 292, 1728, 50, 21, LibraryMuted, OzH.C);
                return;
            }
            BuildLibraryTable(panel, analysisItems, (body, items) => BuildAnalysisRows(body, items, canExport));
            if (saveLibraryTitle != null) BuildLibraryRename();
        }

        void BuildAnalysisRows(RectTransform panel, LibraryItem[] items, bool canExport)
        {
            visibleAnalysis = items.Select(item => item.File).ToArray();
            checkedMatches.IntersectWith(visibleAnalysis.Select(file => file.FullName));
            analysisPage = Math.Min(analysisPage, Math.Max(0, items.Length - 1) / Rows);
            bool bulk = checkedMatches.Count > 0;
            int i = 0;
            foreach (var item in items.Skip(analysisPage * Rows).Take(Rows))
            {
                string path = item.File.FullName;
                int y = 190 + i * 53;
                bool marked = checkedMatches.Contains(path);
                MatchCheckbox(panel, y, path, marked, canExport);
                LibraryRow(panel, y, i++, item, true, marked, canExport, () => CheckMatch(path), () =>
                {
                    if (Keyboard.current?.ctrlKey.isPressed == true || Keyboard.current?.shiftKey.isPressed == true)
                        CheckMatch(path);
                    else RenameLibraryItem(item);
                });
                LibraryButton(panel, "EXPORT", 1544, y + 5, 100, () => ExportRecordings(new[] { path }),
                    enabled: canExport && !bulk, height: 40);
                LibraryButton(panel, "DELETE", 1650, y + 5, 102, () => { deletePath = path; dirty = true; },
                    enabled: canExport && !bulk, height: 40);
            }
            LibraryButton(panel, "PREVIOUS", 32, 764, 198, () => { analysisPage--; dirty = true; }, enabled: analysisPage > 0);
            AnalysisCell(panel, $"{analysisPage + 1} / {Math.Max(1, (visibleAnalysis.Length + Rows - 1) / Rows)}", 258, 764, 110, 18, OzUi.Ink,46);
            LibraryButton(panel, "NEXT", 372, 764, 170, () => { analysisPage++; dirty = true; }, enabled: (analysisPage + 1) * Rows < visibleAnalysis.Length);
            LibraryButton(panel, "PLAY", 762, 764, 164, () =>
            {
                if (checkedMatches.Count == 1) LoadAnalysis(checkedMatches.First());
            }, enabled: canExport && checkedMatches.Count == 1);
            bool all = visibleAnalysis.Length > 0 && checkedMatches.Count == visibleAnalysis.Length;
            LibraryButton(panel,"SELECT ALL",558,764,192,() =>
            {
                checkedAnchor = null;
                checkedMatches.Clear();
                checkedMatches.UnionWith(visibleAnalysis.Select(f => f.FullName));
                dirty = true;
            },enabled:canExport && visibleAnalysis.Length > 0 && !all);
            if (bulk)
            {
                AnalysisCell(panel,$"{checkedMatches.Count} selected",558,810,192,17,OzUi.Amber,36);
                string[] SelectedFiles() => visibleAnalysis.Where(f=>checkedMatches.Contains(f.FullName)).Select(f=>f.FullName).ToArray();
                LibraryButton(panel,"EXPORT SELECTED",938,764,216,() => ExportRecordings(SelectedFiles()),true,canExport);
                LibraryButton(panel,"SEND TO VK",1166,764,186,() =>
                {
                    sendSelection = items.Where(item => checkedMatches.Contains(item.File.FullName)).ToArray();
                    dirty = true;
                }, enabled: canExport && DebugReportDelivery.CanShareRecordings);
                if (!DebugReportDelivery.CanShareRecordings)
                    LibraryText(panel, "To send recordings, choose Every match, even without a report in Bug Reports.",
                        770, 810, 980, 36, 15, LibraryMuted);
                LibraryButton(panel,"DELETE SELECTED",1364,764,218,()=>{ deleteSelection=SelectedFiles(); dirty=true; },enabled:canExport);
                LibraryButton(panel,"CLEAR",1594,764,140,()=>{ checkedMatches.Clear(); checkedAnchor=null; dirty=true; });
            }
            else
            {
                AnalysisCell(panel,"Select a match",938,764,140,15,OzUi.Muted,46);
                LibraryButton(panel, "IMPORT AI JSON", 1090, 764, 318, ImportCommentary, enabled: canExport);
            }
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            if (!bulk) LibraryButton(panel, "IMPORT .BR", 1416, 764, 318, () => AnalysisAction(() =>
                LoadAnalysis(WindowsImportPicker.Open("Open analysis", "OpenZ analysis\0*.br\0").FirstOrDefault())), enabled: canExport);
#endif
        }

        void BuildSendConfirmation(RectTransform panel)
        {
            var ready = new List<LibraryItem>();
            int sent = 0, pending = 0, unavailable = 0;
            foreach (var item in sendSelection)
            {
                if (item.DefaultLabel == null) { unavailable++; continue; }
                switch (DebugReportDelivery.CheckRecording(item.File))
                {
                    case DebugReportDelivery.RecordingState.Available: ready.Add(item); break;
                    case DebugReportDelivery.RecordingState.Pending: pending++; break;
                    case DebugReportDelivery.RecordingState.Sent: sent++; break;
                    default: unavailable++; break;
                }
            }
            bool allowed = DebugReportDelivery.CanShareRecordings;
            string prompt = !allowed ? "Sending is disabled in Bug Reports." :
                ready.Count == 0 ? "No selected recordings are available to send." :
                ready.Count == 1 ? "Send this match recording to Valkognito?" :
                $"Send {ready.Count} match recordings to Valkognito?";
            LibraryText(panel, prompt, 42, 140, 1680, 48, 23, LibraryInk);
            LibraryText(panel, $"{sendSelection.Length} selected    /    {pending} already queued    /    {sent} already sent    /    {unavailable} imported or unavailable",
                42, 196, 1680, 40, 17, LibraryMuted);
            LibraryText(panel, string.Join("    /    ", ready.Take(3).Select(item => item.Title)) +
                (ready.Count > 3 ? $"    +{ready.Count - 3} more" : ""), 42, 244, 1680, 40, 17, LibraryInk);
            LibraryButton(panel, "CANCEL", 42, 310, 200, () => { sendSelection = null; dirty = true; });
            if (!allowed || ready.Count == 0) return;
            LibraryButton(panel, "SEND TO VALKOGNITO", 258, 310, 300, () =>
            {
                if (sendSelection == null) return;
                int queued = DebugReportDelivery.QueueRecordings(ready.Select(item => item.File));
                int skipped = sendSelection.Length - queued;
                checkedMatches.Clear();
                checkedAnchor = null;
                ShowAnalysisFiles();
                analysisNotice = $"Queued for Valkognito: {queued}    /    Skipped: {skipped}";
            }, true);
        }

        void DeleteAnalysis()
        {
            var files = deleteSelection ?? new[] { deletePath };
            deleteSelection = null;
            deletePath = null;
            int failed = 0;
            string error = "";
            foreach (string path in files)
            {
                try
                {
                    if (!analysisFiles.Any(f => f.FullName == path)) throw new IOException("Refresh the library.");
                    if (!DebugReportDelivery.DeleteRecording(path)) throw new IOException("Upload in progress.");
                    checkedMatches.Remove(path);
                    if (!Guid.TryParseExact(MatchId(path),"N",out var id)) continue;
                    var noteFile = AnalysisNotes.FileFor(DebugSession.DebugDirectory,id.ToString("N"));
                    foreach (string suffix in new[] { "", ".previous", ".marks", ".personal" }) File.Delete(noteFile+suffix);
                }
                catch (Exception ex) { failed++; error=ex.Message; }
            }
            ShowAnalysisFiles();
            if (failed > 0) analysisNotice = $"{failed} deletion(s) incomplete. {error}";
        }

        void AnalysisAction(Action action)
        {
            try { action(); }
            catch (Exception ex) { analysisNotice = ex.Message; }
            dirty = true;
        }

        void TickAnalysis()
        {
            TickPlan();
            if (libraryExport?.IsCompleted == true)
            {
                analysisNotice = libraryExport.IsCompletedSuccessfully ? libraryExport.Result : libraryExport.Exception?.GetBaseException().Message;
                libraryExport = null;
                dirty = true;
            }
            if (pendingLibrary?.IsCompleted == true)
            {
                analysisItems = pendingLibrary.IsCompletedSuccessfully ? pendingLibrary.Result : Array.Empty<LibraryItem>();
                analysisFiles = analysisItems.Select(item => item.File).ToArray();
                if (pendingLibrary.IsFaulted) analysisNotice = pendingLibrary.Exception.GetBaseException().Message;
                pendingLibrary = null;
                if (matchAnalysis == null && analysisLoad == null) dirty = true;
            }
            if (apiTask?.IsCompleted == true) FinishReview();
            else UpdateReviewProgress();
            if (exportTask?.IsCompleted == true)
            {
                analysisNotice = exportTask.IsCompletedSuccessfully ? "Saved " + exportPath : exportTask.Exception?.GetBaseException().Message;
                if (exportTask.IsCompletedSuccessfully && exportPrompt != null)
                    CopyAnalysisPrompt(exportPrompt, exportPath);
                exportPrompt = null;
                exportTask = null;
                dirty = true;
            }
            if (draftComment != null)
            {
                if (analysisScreen.x != Screen.width || analysisScreen.y != Screen.height) dirty = true;
                if (Keyboard.current?.escapeKey.wasPressedThisFrame == true) { draftComment=null; dirty=true; }
                return;
            }
            if (guideStep != -1 && matchAnalysis != null)
            {
                if (analysisScreen.x != Screen.width || analysisScreen.y != Screen.height) dirty = true;
                if (Keyboard.current?.escapeKey.wasPressedThisFrame == true) ChangeGuide(-1);
                return;
            }
            if (Keyboard.current?.escapeKey.wasPressedThisFrame == true)
            {
                if (apiSettings)
                {
                    planCancel?.Cancel();
                    showModels = false;
                    apiSettings = false;
                    dirty = true;
                    return;
                }
                if (rosterInput && rosterInput.isFocused) return;
                if (matchAnalysis != null)
                {
                    ShowAnalysisFiles();
                    dirty = true;
                    return;
                }
                if (sendSelection != null) { sendSelection=null; dirty=true; return; }
                if (deleteSelection != null) { deleteSelection=null; dirty=true; return; }
                if (deletePath != null || analysisLoad != null) ShowAnalysisFiles();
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
                    fogPlayer = matchAnalysis.Participants.Contains(matchAnalysis.Info.seat) ? matchAnalysis.Info.seat :
                        matchAnalysis.Participants.OrderBy(t => t).FirstOrDefault();
                    analysisTexture = new Texture2D(terrain.width, terrain.height, TextureFormat.RGBA32, false)
                        { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
                    analysisTexture.SetPixels32(terrain.pixels);
                    analysisTexture.Apply(false,true);
                    var shader = Resources.Load<Shader>("OzAnalysisTerrain");
                    if (shader && shader.isSupported)
                    {
                        terrainMaterial = new Material(shader);
                        var profile = Experimental.OzTerrainV8.For(matchAnalysis.Map.planet);
                        if (profile != null)
                            terrainMaterial.SetTexture("_V8Relief",profile.ReliefSource);
                    }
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
                    personalPath = notesPath + ".personal";
                    if (File.Exists(personalPath))
                    {
                        personal = JsonUtility.FromJson<PersonalComments>(File.ReadAllText(personalPath)) ?? new();
                        personal.items ??= new();
                        personal.items.RemoveAll(n => n == null || string.IsNullOrEmpty(n.text));
                        MergeComments();
                    }
                    bookmarkPath = notesPath + ".marks";
                    if (File.Exists(bookmarkPath))
                        foreach (var line in File.ReadLines(bookmarkPath).Take(10000))
                            if (long.TryParse(line, out long tick)) bookmarks.Add(tick);
                    bookmarks.Sort();
                    var imported = pendingImport;
                    pendingImport = null;
                    if (imported != null)
                    {
                        try
                        {
                            SaveReview(imported);
                            analysisPane = AnalysisPane.Comments;
                            return;
                        }
                        catch (Exception ex)
                        {
                            analysisNotice = ex.Message;
                            analysisPane = AnalysisPane.More;
                        }
                    }
                    if (File.Exists(notesPath))
                    {
                        var notes = AnalysisNotes.Read(notesPath);
                        notes.Validate(matchAnalysis);
                        analysisNotes = notes;
                        SwitchLog();
                    }
                });
            }
            if (matchAnalysis == null || apiSettings || !analysisSlider) return;
            if (analysisScreen.x != Screen.width || analysisScreen.y != Screen.height) dirty = true;
            var keys = Keyboard.current;
            if (keys != null && !(rosterInput && rosterInput.isFocused) && matchAnalysis.Frames.Length > 1)
            {
                if (keys.spaceKey.wasPressedThisFrame) ToggleAnalysisPlayback();
                if (keys.leftArrowKey.wasPressedThisFrame) SeekTime(analysisTime-10);
                if (keys.rightArrowKey.wasPressedThisFrame) SeekTime(analysisTime+10);
            }
            bool redraw = hoverNeedsDraw;
            hoverNeedsDraw = false;
            if (overviewTexture && overview.AdjustReplayResolution(analysisPlaying, Time.unscaledDeltaTime)) redraw = true;
            if (!analysisPlaying)
            {
                if (redraw) DrawAnalysisFrame(analysisIndex);
                else if (overlayMap) overlayMap.AnimateOverlays(matchAnalysis, matchAnalysis.Frames[analysisIndex], focusUnit, selection);
                return;
            }
            var frames = matchAnalysis.Frames;
            analysisTime = Math.Clamp(analysisTime + Time.unscaledDeltaTime * analysisSpeed,
                frames[0].gameTime, frames[frames.Length - 1].gameTime);
            int index = analysisIndex;
            while (index > 0 && frames[index].gameTime > analysisTime) index--;
            while (index + 1 < frames.Length && frames[index + 1].gameTime <= analysisTime) index++;
            if (index != analysisIndex || redraw) DrawAnalysisFrame(index);
            else DrawAnalysisMap(index, motionOnly: true);
            if (analysisSpeed > 0 ? index == frames.Length - 1 : analysisTime <= frames[0].gameTime) { analysisPlaying = false; playButton.Title("Play"); }
        }

        static string AnalysisClock(double seconds) => $"{(int)seconds / 60:00}:{(int)seconds % 60:00}";
        static string AnalysisHelp(string title) => title switch
        {
            "PLAY REPLAY" => "Load the selected match and open the replay player.",
            "RENAME" => "Change the title shown in your library.",
            "IMPORT FILES" or "IMPORT" => "Add recordings to your replay library.",
            "[X]" or "[ ]" => "Toggle this match. Shift + click selects a range. Ctrl + Shift + click adds a range.",
            "SELECT ALL" => "Select matches across all pages.",
            "OPEN FOLDER" => "Show the files from the last export.",
            ".BR" => "Copy the original compressed recordings.",
            "EXPORT" => "Export this recording.",
            _ when title.StartsWith("EXPORT SELECTED") => "Copy the checked .br recordings to the export folder.",
            "SAVE" => "Save your changes to this recording.",
            "FILTER TEAMS" => "Choose the teams shown in both charts.",
            "HIDE COMMENTS" or "SHOW COMMENTS" => "Show or hide timed comments during playback.",
            "PAUSE AT NOTES ON" or "PAUSE AT NOTES OFF" => "Pause playback automatically when a visible comment is reached.",
            "CLOSE" => "Close the notes and return to playback.",
            "EDIT" => "Edit this bookmark or comment.",
            "Stats" => "Compare teams and seek on the charts.",
            "Comments" => "Read personal comments and AI commentary.",
            "Display" => "Choose which tactical information appears on the map.",
            "AI analysis" => "Import a manual AI review or generate comments through an API.",
            "To Library" => "Close this analysis and return to your recordings.",
            "Play" or "Pause" => "Play or pause the recording with Space.",
            "Bookmark" => "Add or remove a bookmark at the current time.",
            "Units" => "Open or close the searchable unit list on the left.",
            "Close" => "Close the unit list to expand the map.",
            "-" => "Zoom out to see more of the map.",
            "+" => "Zoom in around the center of the view.",
            "Reset view" => "Fit the map and clear the unit and territory selection.",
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
            "IMPORT .BR" => "Open an original .br recording.",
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
                if (hover.HelpRightOf)
                {
                    var sidebar = hover.HelpRightOf;
                    float right = parent.InverseTransformPoint(sidebar.TransformPoint(sidebar.rect.max)).x - parent.rect.xMin;
                    box.TL(Mathf.Min(right + 22, parent.rect.width - 374),
                        Mathf.Clamp(y - height / 2, 0, Mathf.Max(0, parent.rect.height - height)), 374, height);
                    return;
                }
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
                label = Hud.Label(rect,"Title",title,16,Color.white,0,OzStyle.Plain).FillParent(OzH.C,4,0,4,0,width);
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
                label.rectTransform.TL(54,2,width,23);
                ClipReplayText(label);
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

            internal void UnitState(bool active, int team)
            {
                State(active,true);
                if (active) button.targetGraphic.color = AnalysisMap.Team(team);
                if (active) label.color = OzUi.GM950;
            }
        }

        AnalysisControl previousJump, nextJump, resetView, zoomIn, zoomOut, bookmarkButton, playButton;
        int hoverUnit = -1;
        int hoverRow = -1;
        bool hoverNeedsDraw;
        AnalysisBalance unitBar, flagBar, statusBar;
        int focusedZone = -1;
        readonly List<(int frame,OzText label)> logRows = new();

        AnalysisMap overlayMap;
        Texture2D symbols;
        MapLayer availableLayers, layers = MapLayer.Orders | MapLayer.Labels | MapLayer.Ownership | MapLayer.Numbers |
            MapLayer.Damaged | MapLayer.FortHealth | MapLayer.Ranges;
        readonly AnalysisFog analysisFog = new();
        RawImage fogImage, navigatorFog;
        int fogPlayer;

        static RawImage FogImage(Transform parent)
        {
            var image = Hud.Node("Fog of war", parent).Fill().gameObject.AddComponent<RawImage>();
            image.raycastTarget = false;
            image.enabled = false;
            return image;
        }

        void ToggleAnalysisPlayback()
        {
            if (!analysisPlaying && analysisSpeed > 0 && analysisIndex == matchAnalysis.Frames.Length-1) SeekAnalysis(0);
            if (!analysisPlaying && analysisSpeed < 0 && analysisTime <= matchAnalysis.Frames[0].gameTime) SeekAnalysis(matchAnalysis.Frames.Length-1);
            analysisPlaying = !analysisPlaying;
            playButton.Title(analysisPlaying ? "Pause" : "Play");
        }

        void DrawAnalysisFrame(int index)
        {
            analysisIndex = index;
            var frame = matchAnalysis.Frames[index];
            analysisSlider.SetValueWithoutNotify(index);
            if (chosenComment != null && (analysisPlaying || FrameFor(chosenComment.seconds, false) != index))
                chosenComment = null;
            activeComment = commentary && draftComment == null ? chosenComment ??
                comments.LastOrDefault(note => note.seconds <= frame.gameTime && frame.gameTime - note.seconds < 10) : null;
            if (analysisCaption != null && analysisCaption.graphic)
            {
                analysisCaption.Set(activeComment?.text ?? "");
                if (activeComment != null)
                {
                    float height = Mathf.Clamp(Mathf.Ceil(analysisCaption.preferredHeight) + 12, 36, 118);
                    var strip = (RectTransform)analysisCaption.rectTransform.parent;
                    strip.TL((mapArea.x - strip.sizeDelta.x) / 2, mapArea.y - height - 8, strip.sizeDelta.x, height);
                    analysisCaption.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height - 8);
                }
                analysisCaption.rectTransform.parent.gameObject.SetActive(activeComment != null);
            }
            timeLabel.Set(AnalysisClock(frame.gameTime) + " / " + AnalysisClock(matchAnalysis.Frames.Last().gameTime));
            DrawAnalysisMap(index);
            if (rosterOpen && rosterInput) UpdateRoster(frame);
            UpdateAnalysisStats(frame);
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
            previousJump?.State(false,LogCount > 0 && LogFrame(0) < index);
            nextJump?.State(false,LogCount > 0 && LogFrame(LogCount-1) > index);
            resetView.State(false,mapZoom != 1 || selection.Count > 0 || focusUnit >= 0 || focusedZone >= 0 || analysisCenter != new Vector2(.5f,.5f));
        }

        void DrawAnalysisMap(int index, bool motionOnly = false)
        {
            var frames = matchAnalysis.Frames;
            var frame = frames[index];
            float previous = analysisMotion.Fraction;
            analysisMotion.Sample(frames, index, analysisTime);
            int perspective = (layers & availableLayers & MapLayer.Fog) != 0 ? fogPlayer : 0;
            analysisFog.Sample(matchAnalysis, index, perspective);
            if (motionOnly && previous == analysisMotion.Fraction &&
                (layers & (MapLayer.IdleTime | MapLayer.ProductionTime)) == 0)
            {
                overlayMap.AnimateOverlays(matchAnalysis, frame, focusUnit, selection);
                DrawCommentEffects();
                return;
            }
            var selected = focusUnit < 0 ? null : frame.objects.FirstOrDefault(u => u.id == focusUnit && !u.destroyed);
            if (selected != null && !analysisFog.Hidden.Contains(selected.id))
            {
                var point = analysisMotion.Position(selected);
                FocusAnalysis(new Vector2(point.x / (16f*matchAnalysis.Map.width), 1-point.y / (16f*matchAnalysis.Map.height)));
            }
            analysisFog.Draw(fogImage, analysisMap.uvRect);
            analysisFog.Draw(navigatorFog, new Rect(0, 0, 1, 1));
            HashSet<int> models = null;
            if (overviewTexture)
            {
                try { models = overview.RenderSample(frame,null,matchAnalysis.Obstacles,analysisMotion,perspective,analysisFog.Hidden); }
                catch (Exception e)
                {
                    Debug.LogWarning("Replay models unavailable: "+e.Message);
                    overviewTexture = null;
                    ReleaseOverview();
                    dirty = true;
                }
            }
            overlayMap.Render(matchAnalysis,frame,analysisMap.uvRect,analysisMap.rectTransform.sizeDelta,layers & availableLayers,focusUnit,hoverUnit,focusedZone,selection,models,analysisMotion,analysisFog);
            DrawCommentEffects();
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
                var titleLabel = Label(panel,title,x,y,145,15,OzUi.Ink);
                if (title.StartsWith("Military",StringComparison.Ordinal))
                {
                    titleLabel.graphic.raycastTarget = true;
                    AnalysisHint(titleLabel.rectTransform,OzForceBarOption.StatusTip + "\nOlder and client recordings use an estimate from visible units.");
                }
                compact = teams.Length > 4;
                float slot = compact ? 48 : 82;
                left = x+150;
                width = area-155-slot*teams.Length;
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

        bool rosterOpen, revealSelection;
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
        readonly List<(AnalysisControl button, RawImage portrait, Image health, OzText teamName)> rosterRows = new();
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
                    ChangeRosterFilter(ref rosterKind,ref kindAnchor,kind); rosterPage = 0; dirty = true;
                },FilterActive(rosterKind,kind),help:kind == 0 ? "Include every unit category." : "Filter the list by category."+FilterHint);
                x += width+4;
            }
            if (focusedZone < 0) Label(sidebar,"Search by name or ID",0,126,210,15,OzUi.Muted);
            else new AnalysisControl(sidebar,"Clear territory",0,120,210,() =>
            {
                focusedZone = -1; rosterPage = 0; dirty = true;
            },true,height:25,help:"Show matches in all territories.");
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
            int count = Math.Max(1,(int)((height-301)/51));
            for (int i = 0; i < count; i++)
            {
                int row = i;
                var control = new AnalysisControl(sidebar,"",0,249+i*51,332,() =>
                {
                    int index = rosterPage*rosterRows.Count+row;
                    if (index >= rosterMatches.Count) return;
                    int id = rosterMatches[index].id;
                    SelectAnalysisUnit(id,true);
                    DrawAnalysisFrame(analysisIndex);
                },height:47,help:"Hover to highlight the unit. Click to follow it. Ctrl + click toggles a unit. Shift + click selects a range in this list. Ctrl + Shift + click adds a range.");
                var rowHover = control.rect.gameObject.AddComponent<ReplayPointerHover>();
                rowHover.ClearOnDisable = true;
                rowHover.Changed = over =>
                {
                    if (!over && hoverRow != row) return;
                    hoverRow = over ? row : -1;
                    int index = rosterPage * rosterRows.Count + row;
                    int next = over && index < rosterMatches.Count ? rosterMatches[index].id : -1;
                    if (hoverUnit == next) return;
                    hoverUnit = next;
                    hoverNeedsDraw = true;
                };
                control.LeftTitle(190);
                var portrait = Hud.Node("Unit portrait", control.rect).TL(6,3,41,41).gameObject.AddComponent<RawImage>();
                portrait.raycastTarget = false;
                var teamName = AnalysisCell(control.rect,"",253,0,76,15,OzUi.Ink,47);
                var rail = Hud.Img(control.rect,"Health",OzUi.GM950);
                rail.rectTransform.TL(54,30,188,9);
                var health = Hud.Img(rail.transform,"Remaining health",Color.white);
                rosterRows.Add((control,portrait,health,teamName));
            }
            rosterPrevious = new AnalysisControl(sidebar,"Previous",0,height-43,162,() =>
                { rosterPage--; UpdateRoster(matchAnalysis.Frames[analysisIndex]); },help:"Show the previous page of units.");
            rosterNext = new AnalysisControl(sidebar,"Next",170,height-43,162,() =>
                { rosterPage++; UpdateRoster(matchAnalysis.Frames[analysisIndex]); },help:"Show the next page of units.");
            foreach (var hover in sidebar.GetComponentsInChildren<ReplayPointerHover>(true)) hover.HelpRightOf = sidebar;
        }

        string AnalysisOrderSummary(DebugUnit unit)
        {
            if (!unit.mobile || analysisFog.Hidden.Contains(unit.id) || (layers & MapLayer.Orders) == 0) return "";
            if (string.IsNullOrEmpty(unit.order) || unit.order == "None")
                return unit.route?.Length >= 2 ? "\nRecorded path" :
                    unit.order == "None" ? "\nNo queued order" : "\nOrder unavailable";
            string action = unit.order == "Agro" ? "Auto attack" :
                Enum.TryParse<WpMode>(unit.order, out var mode) ? ReplayOrderName(mode) : unit.order;
            if (unit.target >= 0)
                return analysisFog.Hidden.Contains(unit.target) ? $"\n{action}" : $"\n{action}  #{unit.target}";
            return $"\n{action}  ({unit.goalX}, {unit.goalY})";
        }

        void UpdateRoster(DebugFrame frame)
        {
            if (rosterRows.Count == 0) return;
            rosterMatches.Clear();
            DebugUnit selected = null;
            foreach (var u in frame.objects)
            {
                if (u.destroyed || string.IsNullOrEmpty(u.type) || u.type == "flag") continue;
                if (u.id == focusUnit) selected = u;
                int kind = !u.mobile ? 4 : ZBuildLists.IsRobot(u.StatsType) ? 1 : ZBuildLists.IsCannon(u.type) ? 3 : 2;
                if (kind == 4 && !ZBuildLists.IsProducer(u.type) && u.type is not ("radar" or "repair")) continue;
                if (rosterTeam != 0 && !FilterActive(rosterTeam,u.owner) || rosterKind != 0 && !FilterActive(rosterKind,kind) ||
                    focusedZone >= 0 && matchAnalysis.ZoneAt(u.x,u.y) != focusedZone) continue;
                bool found = rosterTerms.Length == 0;
                foreach (var term in rosterTerms)
                    if (int.TryParse(term,out var id) ? id == u.id : UnitName(u.type).IndexOf(term,StringComparison.OrdinalIgnoreCase) >= 0)
                    { found = true; break; }
                if (found) rosterMatches.Add(u);
            }
            rosterMatches.Sort((a,b) => a.id.CompareTo(b.id));
            int total = rosterMatches.Count;
            int count = rosterRows.Count, pages = Math.Max(1,(total+count-1)/count);
            if (revealSelection) rosterPage = Math.Max(0,rosterMatches.IndexOf(selected))/count;
            revealSelection = false;
            rosterPage = Math.Clamp(rosterPage,0,pages-1);
            if (hoverRow >= 0)
            {
                int hoveredIndex = rosterPage * count + hoverRow;
                int nextHover = hoveredIndex < total ? rosterMatches[hoveredIndex].id : -1;
                if (hoverUnit != nextHover) { hoverUnit = nextHover; hoverNeedsDraw = true; }
            }
            rosterPrevious.State(false,rosterPage > 0);
            rosterNext.State(false,rosterPage+1 < pages);
            rosterCount.Set($"Units  {total}    {rosterPage+1} / {pages}" + (focusedZone >= 0 ? $"    Zone {focusedZone+1}" : ""));
            rosterDecision.Set(selected == null ? (focusUnit >= 0 ? $"#{focusUnit} absent at this time" :
                "Select a unit or click a territory number to filter this list.") :
                $"#{selected.id}  {UnitName(selected.type)}{AnalysisOrderSummary(selected)}");
            for (int i = 0; i < count; i++)
            {
                var (button,portrait,health,teamName) = rosterRows[i];
                int index = rosterPage*count+i;
                button.rect.gameObject.SetActiveFast(index < total);
                if (index >= total) continue;
                var unit = rosterMatches[index];
                bool marked = unit == selected || selection.Contains(unit.id);
                button.Title($"#{unit.id}   {UnitName(unit.type)}");
                button.UnitState(marked,unit.owner);
                teamName.Set(AnalysisRecording.Side(unit.owner));
                teamName.color = marked ? OzUi.GM950 : AnalysisMap.Team(unit.owner);
                var owner = (Team)unit.owner;
                var picture = OzUeArt.Picture(unit.type, TeamColors.Shown(owner), false);
                bool tint = unit.owner > 2;
                portrait.texture = tint ? OzUeArt.Grey(picture) : picture;
                portrait.enabled = portrait.texture != null;
                portrait.color = tint ? AnalysisMap.Team(unit.owner) : Color.white;
                health.transform.parent.gameObject.SetActiveFast(unit.maxHp > 0);
                float hp = unit.maxHp > 0 ? Mathf.Clamp01((float)unit.hp / unit.maxHp) : 0;
                health.rectTransform.TL(2,2,184*hp,5);
                health.color = hp <= .25f ? new Color32(255,75,68,255) :
                    hp <= .5f ? new Color32(255,219,61,255) : new Color32(98,229,119,255);
            }
        }

        // -1 closed, -2 first visit, -3 help, otherwise a guided step.
        int guideStep = -1;
        bool guideRoster;
        AnalysisPane guidePane;
        static readonly (string title,string text)[] Tour =
        {
            ("Balance and stats","Open Stats to compare territories, units and the military situation over time. The military situation also weighs firepower, production sites and fort health."),
            ("Navigator","Use the small map above the unit list to find a fight. Click once to zoom in, then click elsewhere to move the camera. Reset view shows the whole battlefield and clears your selection."),
            ("Find and track units","Filter the list by team, category or unit ID. Enable Orders in Display to trace selected units’ routes. Ctrl + click toggles individual units or filters. Shift + click selects a range in the list."),
            ("Battlefield controls","Scroll over the map to zoom around the pointer. Drag with the right or middle mouse button to pan. Drag a box with the left button to select a group. Hold Ctrl and Shift to add to it."),
            ("Timeline and speed","Press Space to play or pause. Click or drag on the timeline to seek, or use the left and right arrows to jump ten seconds. Lower Speed to watch a short exchange one move at a time."),
            ("Add a comment","Choose ADD COMMENT to pause. You can only add highlights while the comment window is open. Drag its title to move it. Double-click units to mark or unmark them."),
            ("Highlight an area","While writing a comment, left-drag on the map to mark areas. Use UNDO AREA or CLEAR ALL to make changes. SAVE keeps all unit and area highlights with your comment."),
            ("Replay comments","Open Comments and click a note to jump to it. Rings follow marked units and boxes show the areas discussed. AI reviews use the same highlights. Bookmark saves a time without a note."),
            ("Display and overlays","Open Display to see orders for selected units or health to check damage. If a layer is unavailable, the replay may lack the required data."),
            ("Export and AI analysis","Open AI analysis to export a ZIP for a web chat and import its commentary.json, or set up an API and generate comments directly. Both methods save the review locally.")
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
                7 => AnalysisPane.Comments, 8 => AnalysisPane.Layers, 9 => AnalysisPane.More,
                < 0 => guidePane, _ => AnalysisPane.None
            };
            if (analysisPane == AnalysisPane.Comments || analysisPane == AnalysisPane.Bookmarks)
                SwitchLog(analysisPane == AnalysisPane.Bookmarks);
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
            float width = help ? 1320 : 710, height = help ? 940 : 342;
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
                    5 => new Rect(654,h-52,160,50),
                    6 => new Rect(rosterWidth,69,mapArea.x,mapArea.y),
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
                if (guideStep >= 7) left = w-438-width;
                if (guideStep is 3 or 6) { left = 12; top = h-height-90; }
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
                Copy("Use this reference during playback or start Replay Tutorial for a guided tour.",68,19,OzUi.Ink);
                float column = (width-100)/2;
                for (int i = 0; i < Tour.Length; i++)
                {
                    float x = 28 + i / 5 * (column+44), y = 113 + i % 5 * 147;
                    var heading = Hud.Label(box,"Topic",Tour[i].title,22,OzUi.Amber).Body(x,y,column);
                    var body = Hud.Label(box,"Instructions",Tour[i].text,17,OzUi.Ink,0,OzStyle.Plain).Body(x,y+32,column);
                    SharpenReplayLabel(heading);
                    SharpenReplayLabel(body);
                }
            }
            else Copy(tour ? Tour[guideStep].text :
                "Would you like a guided tour of Replay Analysis? You can start the tutorial later from Help in the top right.",82,22,OzUi.Ink);
            new AnalysisControl(box,guideStep == -2 ? "Later" : "Close",width-166,height-68,138,() => ChangeGuide(-1),height:44,help:"Return to the replay.");
            if (tour) new AnalysisControl(box,"Previous",28,height-68,148,() => ChangeGuide(guideStep-1),enabled:guideStep>0,height:44,help:"Review the previous step.");
            bool last = guideStep == Tour.Length-1;
            new AnalysisControl(box,tour ? last ? "Finish" : "Next" : "Replay Tutorial",tour ? 188 : 28,height-68,tour ? 148 : 210,
                () => ChangeGuide(last ? -1 : tour ? guideStep+1 : 0),true,height:44,help:"Continue the guided tour.");
        }

        void BuildAnalysisPlayer()
        {
            hoverUnit = -1;
            hoverRow = -1;
            hoverNeedsDraw = false;
            var data = matchAnalysis;
            reviewStatus = null;
            territoryChart = forceChart = militaryChart = null;
            logRows.Clear();
            previousJump = nextJump = null;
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
            statusBar = new AnalysisBalance(panel,"Military situation",barX,47,barWidth,teams);
            float tabs = w-520;
            void Pane(string title, AnalysisPane pane, float x, float y, float width) =>
                new AnalysisControl(panel,title,tabs+x,y,width,() =>
                {
                    analysisPane = analysisPane == pane ? AnalysisPane.None : pane;
                    if (pane == AnalysisPane.Comments || pane == AnalysisPane.Bookmarks)
                        SwitchLog(pane == AnalysisPane.Bookmarks);
                    dirty = true;
                },analysisPane == pane,height:28);
            Pane("Stats",AnalysisPane.Stats,0,4,104);
            Pane("Comments",AnalysisPane.Comments,110,4,130);
            Pane("Bookmarks",AnalysisPane.Bookmarks,246,4,130);
            Pane("Display",AnalysisPane.Layers,0,36,104);
            Pane("AI analysis",AnalysisPane.More,110,36,266);
            new AnalysisControl(panel,"Help",tabs+382,4,126,() => ChangeGuide(-3),height:28,help:"Read the guide or start the tutorial.");
            var exit = new AnalysisControl(panel,"To Library",tabs+382,36,126,ShowAnalysisFiles,true,height:28);
            exit.rect.GetComponent<Image>().color = new Color32(255, 224, 69, 255);

            float side = analysisPane == AnalysisPane.None ? 0 : 406;
            float rosterWidth = rosterOpen ? 352 : 0;
            mapArea = new Vector2(w-side-rosterWidth,h-149);
            if (rosterOpen) BuildRoster(panel,mapArea.y-200);
            var backing = Hud.Img(panel,"Map background",new Color32(8,15,22,255));
            backing.rectTransform.TL(rosterWidth,69,mapArea.x,mapArea.y);
            var map = Hud.Node("Tactical map",backing.transform).gameObject.AddComponent<RawImage>();
            map.texture = overviewTexture ? (Texture)overviewTexture : analysisTexture;
            map.material = map.texture == analysisTexture ? terrainMaterial : null;
            analysisMap = map;
            analysisNavigator = null;
            AnalysisMap EffectsLayer(Transform parent)
            {
                var effects = Hud.Node("Replay effects", parent).Fill().gameObject.AddComponent<AnalysisMap>();
                effects.atlas = symbols;
                effects.raycastTarget = false;
                return effects;
            }
            navigatorEffects = null;
            navigatorFog = null;
            // The navigator floats over the battlefield while the roster is collapsed.
            {
                var navigatorMap = DrawPortfolioImage(panel,map.texture,10,74,332,168);
                navigatorMap.material = map.material;
                navigatorMap.raycastTarget = true;
                navigatorFog = FogImage(navigatorMap.transform);
                if (data.Map.planet == "arctic" && data.Map.zones != null)
                    foreach (var zone in data.Map.zones)
                    {
                        if (zone == null) continue;
                        var border = Hud.Node("Territory", navigatorMap.transform);
                        border.anchorMin = new Vector2((float)zone.x / data.Map.width, 1 - (float)(zone.y + zone.h) / data.Map.height);
                        border.anchorMax = new Vector2((float)(zone.x + zone.w) / data.Map.width, 1 - (float)zone.y / data.Map.height);
                        border.offsetMin = border.offsetMax = Vector2.zero;
                        Hud.Border(border, AnalysisMap.ArcticBorder, 1);
                    }
                navigatorMap.gameObject.AddComponent<RectMask2D>();
                navigatorEffects = EffectsLayer(navigatorMap.transform);
                analysisNavigator = navigatorMap.gameObject.AddComponent<PortfolioMinimapNavigation>();
                analysisNavigator.Navigate = uv =>
                {
                    focusUnit = -1;
                    if (mapZoom <= 1) mapZoom = 2;
                    FocusAnalysis(uv);
                    DrawAnalysisFrame(analysisIndex);
                };
            }
            map.gameObject.AddComponent<RectMask2D>();
            fogImage = FogImage(map.transform);
            overlayMap = Hud.Node("Tactical overlays",map.transform).Fill().gameObject.AddComponent<AnalysisMap>();
            overlayMap.atlas = symbols;
            overlayMap.raycastTarget = false;
            mapEffects = EffectsLayer(map.transform);
            FocusAnalysis(analysisCenter);
            var events = map.gameObject.AddComponent<EventTrigger>();
            var selectionBox = Hud.Img(map.transform,"Selection",new Color(1f,.72f,.28f,.16f));
            selectionBox.raycastTarget = false;
            Hud.Border(selectionBox.rectTransform,OzUi.Amber,1f);
            selectionBox.gameObject.SetActive(false);
            Vector2 selectionStart = default;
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
                if (pointer.button != PointerEventData.InputButton.Left || pointer.dragging) return;
                int hit = overlayMap.Pick(uv, includeFlags: draftComment != null);
                if (draftComment != null) { MarkUnit(hit); return; }
                int zone = hit < 0 ? overlayMap.TerritoryAt(uv) : -1;
                int oldZone = focusedZone;
                focusedZone = zone == focusedZone ? -1 : zone;
                if (oldZone != focusedZone && rosterOpen) dirty = true;
                SelectAnalysisUnit(hit,false);
                if ((focusUnit >= 0 || zone >= 0) && !rosterOpen)
                { rosterOpen = true; dirty = true; }
                revealSelection = true;
                DrawAnalysisFrame(analysisIndex);
            });
            Pointer(EventTriggerType.BeginDrag,(pointer,uv) =>
            {
                if (pointer.button != PointerEventData.InputButton.Left) return;
                selectionStart = Rect.PointToNormalized(map.rectTransform.rect,
                    RectTransformUtility.ScreenPointToLocalPointInRectangle(map.rectTransform, pointer.pressPosition,
                        pointer.pressEventCamera, out var pressed) ? pressed : Rect.NormalizedToPoint(map.rectTransform.rect, uv));
                selectionBox.gameObject.SetActive(true);
            });
            Pointer(EventTriggerType.Drag,(pointer,uv) =>
            {
                pointer.eligibleForClick = false;
                if (pointer.button == PointerEventData.InputButton.Left)
                {
                    Vector2 lo = Vector2.Min(selectionStart,uv), hi = Vector2.Max(selectionStart,uv);
                    var dimensions = map.rectTransform.rect.size;
                    selectionBox.rectTransform.TL(lo.x*dimensions.x,(1-hi.y)*dimensions.y,
                        (hi.x-lo.x)*dimensions.x,(hi.y-lo.y)*dimensions.y);
                    return;
                }
                if (pointer.button != PointerEventData.InputButton.Right && pointer.button != PointerEventData.InputButton.Middle) return;
                focusUnit = -1;
                RectTransformUtility.ScreenPointToLocalPointInRectangle(map.rectTransform,pointer.position-pointer.delta,pointer.pressEventCamera,out var previous);
                FocusAnalysis(map.uvRect.center + Vector2.Scale(Rect.PointToNormalized(map.rectTransform.rect,previous)-uv,map.uvRect.size));
                DrawAnalysisFrame(analysisIndex);
            });
            Pointer(EventTriggerType.EndDrag,(pointer,uv) =>
            {
                if (pointer.button != PointerEventData.InputButton.Left) return;
                selectionBox.gameObject.SetActive(false);
                Vector2 lo = Vector2.Min(selectionStart,uv), hi = Vector2.Max(selectionStart,uv);
                if (draftComment != null) { MarkArea(lo, hi); return; }
                var keys = Keyboard.current;
                if (!(keys?.ctrlKey.isPressed == true && keys?.shiftKey.isPressed == true)) selection.Clear();
                overlayMap.SelectUnits(Rect.MinMaxRect(lo.x,lo.y,hi.x,hi.y),matchAnalysis.Frames[analysisIndex],selection);
                focusUnit = anchorUnit = -1;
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

            if (commentary && draftComment == null)
            {
                float width = Mathf.Min(880,mapArea.x-24);
                var strip = Hud.Img(backing.transform,"Commentary",new Color(.025f,.055f,.09f,.91f));
                strip.rectTransform.TL((mapArea.x-width)/2,mapArea.y-65,width,56);
                analysisCaption = Hud.Label(strip.transform,"Comment","",17,OzUi.Ink).Body(12,5,width-24);
                if (analysisCaption.graphic is TMPro.TMP_Text caption) caption.richText = false;
                else if (analysisCaption.graphic is Text legacy) legacy.supportRichText = false;
            }
            float y = h-46;
            timeLabel = Label(panel,"",16,h-70,148,17,OzUi.Ink);
            var track = Hud.Img(panel,"Timeline",new Color32(47,64,78,255));
            float length = w-208;
            track.rectTransform.TL(182,h-72,length,18);
            track.raycastTarget = true;
            var knob = Hud.Img(track.transform,"Position",OzUi.Amber);
            knob.rectTransform.sizeDelta = new Vector2(14,0);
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
            foreach (var note in comments) Marker(FrameFor(note.seconds,false),OzUi.Ink,2);
            knob.transform.SetAsLastSibling();

            playButton = new AnalysisControl(panel,analysisPlaying ? "Pause" : "Play",12,y,92,ToggleAnalysisPlayback,true,play);
            float[] speeds = { -2, -1, -.5f, .5f, 1, 2, 4, 8 };
            Hud.Label(panel, "Speed label", "Speed", 16, OzUi.Ink2).At(120, y + 17, OzH.L, true, 54);
            var speedText = Hud.Label(panel, "Speed value", analysisSpeed + "x", 16, OzUi.Ink)
                .At(227, y + 17, OzH.R, true, 51);
            var speedTrack = Hud.Img(panel,"Playback speed",new Color32(47,64,78,255));
            speedTrack.rectTransform.TL(244, y + 9, 174, 16);
            speedTrack.raycastTarget = true;
            var speedHandle = Hud.Img(speedTrack.transform,"Handle",OzUi.Amber);
            speedHandle.rectTransform.sizeDelta = new Vector2(12,0);
            var speedSlider = speedTrack.gameObject.AddComponent<Slider>();
            speedSlider.navigation = new Navigation { mode = Navigation.Mode.None };
            speedSlider.handleRect = speedHandle.rectTransform;
            speedSlider.targetGraphic = speedHandle;
            speedSlider.wholeNumbers = true;
            speedSlider.maxValue = speeds.Length-1;
            speedSlider.interactable = play;
            speedSlider.SetValueWithoutNotify(Mathf.Max(0,Array.IndexOf(speeds,analysisSpeed)));
            speedSlider.onValueChanged.AddListener(value => { analysisSpeed = speeds[(int)value]; speedText.Set(analysisSpeed+"x"); });
            AnalysisHint(speedTrack.transform,"Drag to choose playback speed. Negative speeds play backward.");
            bookmarkButton = new AnalysisControl(panel,"Bookmark",436,y,114,() => AnalysisAction(ToggleBookmark));
            new AnalysisControl(panel,"Units",556,y,92,() => { rosterOpen = !rosterOpen; dirty = true; },rosterOpen);
            new AnalysisControl(panel,"ADD COMMENT",660,y,148,BeginComment,
                help:"Pause and add a comment with unit or area highlights.");
            zoomOut = new AnalysisControl(panel,"-",w-291,y,48,() => Zoom(.5f,Vector2.one*.5f));
            zoomLabel = Hud.Label(panel,"Zoom","",16,OzUi.Ink).At(w-216,y+17,OzH.C,true,50);
            zoomIn = new AnalysisControl(panel,"+",w-189,y,48,() => Zoom(2,Vector2.one*.5f));
            resetView = new AnalysisControl(panel,"Reset view",w-130,y,118,() =>
            {
                mapZoom = 1; selection.Clear(); anchorUnit = focusUnit = focusedZone = -1;
                if (rosterOpen) dirty = true;
                FocusAnalysis(Vector2.one*.5f);
                DrawAnalysisFrame(analysisIndex);
            });

            if (side > 0)
            {
                var drawer = Hud.Node("Analysis panel",panel).TL(w-side+14,90,side-28,mapArea.y-22);
                if (analysisPane == AnalysisPane.Layers) BuildAnalysisLayers(drawer);
                else if (analysisPane == AnalysisPane.More) BuildAnalysisTools(drawer);
                else if (analysisPane == AnalysisPane.Stats) BuildAnalysisStats(drawer,teams);
                else BuildAnalysisLog(drawer);
            }
            DrawAnalysisFrame(analysisIndex);
            if (guideStep == -1 && !PlayerPrefs.HasKey(OzForkPreferences.AnalysisTutorialKey)) ChangeGuide(-2);
            DrawGuide(panel,w,h,barX,barWidth,rosterWidth);
            if (draftComment != null) DrawCommentEditor(panel,w,h,rosterWidth);
        }

        void BuildAnalysisLayers(RectTransform panel)
        {
            var controls = new Dictionary<MapLayer, AnalysisControl>();
            var players = new Dictionary<int, AnalysisControl>();
            void UpdateControls()
            {
                foreach (var pair in controls)
                {
                    bool enabled = (availableLayers & pair.Key) != 0;
                    pair.Value.State(enabled && (layers & pair.Key) != 0, enabled);
                }
                bool fog = (layers & availableLayers & MapLayer.Fog) != 0;
                foreach (var pair in players)
                {
                    bool selected = fog && pair.Key == fogPlayer;
                    pair.Value.State(selected, fog);
                    if (fog) pair.Value.UnitState(selected, pair.Key);
                }
            }
            void Section(string title, int y)
            {
                LibraryText(panel, title, 0, y, 378, 30, 16, OzUi.Amber);
                Hud.Img(panel, "Divider", LibraryRaised).rectTransform.TL(0, y + 31, 378, 1);
            }
            void Layer(MapLayer layer, string title, int column, int y, string help)
            {
                if ((availableLayers & layer) == 0 && (layer is MapLayer.Product or MapLayer.ProductionTime))
                    help = matchAnalysis.Frames.Any(f => f.production != null)
                        ? "No active production was recorded in this match."
                        : "This recording has no production history.";
                controls[layer] = new AnalysisControl(panel, title, column * 192, y, 186, () =>
                {
                    layers ^= layer;
                    if (layer == MapLayer.Health) layers &= ~MapLayer.Damaged;
                    if (layer == MapLayer.Damaged) layers &= ~MapLayer.Health;
                    UpdateControls();
                    DrawAnalysisFrame(analysisIndex);
                }, height: 40, help: help);
            }
            Section("UNITS", 0);
            Layer(MapLayer.Orders, "ORDERS", 0, 42, "Show orders, destinations and paths only for selected units.");
            Layer(MapLayer.Ranges, "RANGE RINGS", 1, 42, "Keep attack ranges visible for selected units.");
            Layer(MapLayer.Health, "HEALTH BAR (ALL)", 0, 88, "Show health even at full strength. Fort health has its own switch.");
            Layer(MapLayer.Damaged, "HEALTH BAR (DAMAGED)", 1, 88, "Show health only below full strength.");
            Layer(MapLayer.Idle, "IDLE UNITS", 0, 134, "White rings blink after more than 10 seconds without orders.");
            Layer(MapLayer.IdleTime, "IDLE TIME", 1, 134, "Show elapsed idle time after 10 seconds without orders.");

            Section("TERRITORIES", 194);
            Layer(MapLayer.Ownership, "OWNERSHIP", 0, 236, "Shade controlled territory. Borders remain visible.");
            Layer(MapLayer.Numbers, "TERRITORY NUMBERS", 1, 236, "Click a territory number to filter the unit list.");
            Layer(MapLayer.Fog, "FOG OF WAR", 0, 282, (availableLayers & MapLayer.Fog) != 0
                ? "Reconstruct one side's sight from recorded positions, allies and radar control."
                : "This recording has no fog of war.");
            Layer(MapLayer.FortHealth, "FORT HEALTH", 1, 282, "Show a larger health bar in each fort owner's color.");
            int row = 0;
            if ((availableLayers & MapLayer.Fog) != 0)
            {
                foreach (int side in matchAnalysis.Participants.OrderBy(t => t))
                {
                    string name = AnalysisRecording.Side(side);
                    players[side] = new AnalysisControl(panel, name.ToUpperInvariant(), row % 4 * 96, 330 + row / 4 * 38, 90, () =>
                    {
                        fogPlayer = side;
                        UpdateControls();
                        DrawAnalysisFrame(analysisIndex);
                    }, height: 32, help: "View fog of war for " + name + " and its allies.");
                    row++;
                }
            }
            int top = 342 + (row + 3) / 4 * 38;
            Section("PRODUCTION", top);
            Layer(MapLayer.ProductionTime, "PRODUCTION TIME", 0, top + 42, "Show seconds remaining at each active production site.");
            Layer(MapLayer.Product, "PRODUCED ITEMS", 1, top + 42, "Show the item currently in production.");
            Section("LABELS", top + 102);
            Layer(MapLayer.FortTurrets, "FORT TURRETS", 0, top + 144, "Label guns mounted on fort towers.");
            Layer(MapLayer.Guns, "GUNS", 1, top + 144, "Label guns outside forts.");
            Layer(MapLayer.Buildings, "BUILDINGS", 0, top + 190, "Label factories, repair facilities, radars and bridges.");
            Layer(MapLayer.Vehicles, "VEHICLES", 1, top + 190, "Label vehicles by type.");
            Layer(MapLayer.Robots, "ROBOTS", 0, top + 236, "Label robots by type.");
            UpdateControls();
        }

        void BuildAnalysisTools(RectTransform panel)
        {
            bool busy = apiTask != null || exportTask != null;
            void Detail(string text, int y, int height, Color color)
            {
                var label = Hud.Label(panel, "Instructions", text, 16, color, 0, OzStyle.Plain).Body(0, y, 378);
                label.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height);
                if (label.graphic is TMPro.TMP_Text tmp)
                {
                    tmp.richText = false;
                    tmp.overflowMode = TMPro.TextOverflowModes.Ellipsis;
                }
                else if (label.graphic is Text legacy)
                {
                    legacy.supportRichText = false;
                    legacy.verticalOverflow = VerticalWrapMode.Truncate;
                }
            }
            void Section(string title, int y)
            {
                Hud.Img(panel, "Divider", LibraryRaised).rectTransform.TL(0, y, 378, 1);
                LibraryText(panel, title, 0, y + 6, 378, 32, 17, OzUi.Amber);
            }

            Section("MANUAL REVIEW  /  WEB AI", 0);
            Detail("Export the ZIP and attach it to your AI chat. The prompt is copied automatically.", 46, 60, LibraryInk);
            LibraryButton(panel, "EXPORT ZIP", 0, 112, 186, ExportAnalysis, enabled: !busy);
            LibraryButton(panel, "COPY PROMPT", 192, 112, 186,
                () => CopyAnalysisPrompt(AnalysisExport.ZipPrompt(matchAnalysis.Info.id)), enabled: !busy);
            Detail("Paste the prompt, then download commentary.json from the reply and import it here.", 166, 62, LibraryInk);
            LibraryButton(panel, "IMPORT JSON", 0, 234, 378, ImportCommentary, enabled: !busy);
            Detail(analysisNotice, 286, 65, OzUi.Amber);

            Hud.Img(panel, "Alternative left", LibraryMuted).rectTransform.TL(0, 366, 162, 1);
            LibraryText(panel, "OR", 162, 351, 54, 30, 15, LibraryMuted, OzH.C);
            Hud.Img(panel, "Alternative right", LibraryMuted).rectTransform.TL(216, 366, 162, 1);
            LibraryText(panel, UsingPlan || UsingClaude ? "AUTOMATED REVIEW  /  PLAN" : "AUTOMATED REVIEW  /  API", 0, 381, 378, 26, 17, OzUi.Amber);
            string provider = apiProvider == AnalysisApi.Provider.Compatible ? apiBase : apiProvider.ToString();
            bool ready = planTask == null && !string.IsNullOrWhiteSpace(apiModel) && !string.IsNullOrWhiteSpace(provider);
            LibraryText(panel, ready ? provider + "  /  " + apiModel : "Choose a provider and model in AI Settings.",
                0, 408, 378, 28, 16, LibraryInk);
            Detail(UsingClaude ? "Sends rules, events and snapshots through Claude Code using your Claude plan." :
                UsingPlan ? "Sends rules, events and snapshots to OpenAI using your ChatGPT plan." :
                "Generation sends rules, events and periodic snapshots to the provider. Charges may apply.", 443, 64, LibraryMuted);
            LibraryButton(panel, "AI SETTINGS", 0, 512, 154, () =>
            {
                analysisPlaying = false;
                apiPrompt = AnalysisApi.Prepare(matchAnalysis);
                reviewMessage = "";
                apiSettings = true;
                dirty = true;
            }, enabled: !busy);
            LibraryButton(panel, apiTask == null ? "GENERATE COMMENTS" : "CANCEL REQUEST", 160, 512, 218,
                GenerateReview, active: ready && !busy, enabled: ready && exportTask == null);
            if (apiTask != null)
            {
                reviewStatus = LibraryText(panel, "", 0, 566, 378, 40, 16, OzUi.Amber);
                UpdateReviewProgress();
            }
            else Detail(reviewMessage, 566, 66, OzUi.Amber);

            Section("SAVED REVIEW", 648);
            bool saved = analysisNotes != null;
            LibraryText(panel, saved ? analysisNotes.Identity : "No AI review for this replay yet.",
                0, 690, 378, 28, 16, LibraryInk);
            Detail(saved ? $"{analysisNotes.comments.Length} timed comments. This review loads automatically when you reopen the replay." :
                "Both methods save the review locally with this replay.", 724, 64, LibraryMuted);
        }

        ReplayStatistics analysisStats;
        readonly bool[] chartTeams = new bool[9];
        readonly double[] idleAverage = new double[9];
        readonly OzText[] chartCounts = new OzText[9];
        ReplayTrackGraphic territoryChart, forceChart, militaryChart;
        bool estimatedMilitary;
        OzText statsTime;

        void PrepareAnalysisStats()
        {
            analysisStats = new ReplayStatistics();
            estimatedMilitary = false;
            Array.Fill(chartTeams,true);
            Array.Clear(idleAverage,0,idleAverage.Length);
            var units = new HashSet<(int team,int id)>();
            var missing = new bool[9];
            var frames = matchAnalysis.Frames;
            int stride = Math.Max(1,(frames.Length+399)/400);
            for (int i = 0; i < frames.Length; i++)
            {
                var frame = frames[i];
                double dt = i+1 < frames.Length ? Math.Max(0,frames[i+1].gameTime-frame.gameTime) : 0;
                var sample = i%stride == 0 || i == frames.Length-1 ?
                    new ReplayStatistics.Sample { Tick = AnalysisMilliseconds(frame) } : null;
                if (sample != null)
                {
                    foreach (int owner in frame.territoryOwners)
                        if (owner is >= 1 and <= 8) sample.Territories[owner]++;
                    estimatedMilitary |= frame.status == null;
                    sample.Military = (int[])overlayMap.MilitaryStatus(matchAnalysis, frame).Clone();
                    analysisStats.Samples.Add(sample);
                }
                foreach (var u in frame.objects)
                {
                    if (!u.mobile || u.destroyed || u.owner is < 1 or > 8) continue;
                    if (sample != null) sample.Units[u.owner]++;
                    if (dt <= 0 || ZBuildLists.IsCannon(u.type)) continue;
                    units.Add((u.owner,u.id));
                    if (string.IsNullOrEmpty(u.order)) missing[u.owner] = true;
                    if (u.order == "None") idleAverage[u.owner] += dt;
                }
            }
            foreach (int t in matchAnalysis.Participants)
            {
                analysisStats.Teams[t] = true;
                int count = units.Count(pair => pair.team == t);
                idleAverage[t] = count == 0 || missing[t] ? -1 : idleAverage[t]/count;
            }
        }

        long AnalysisMilliseconds(DebugFrame frame) =>
            (long)Math.Round((frame.gameTime-matchAnalysis.Frames[0].gameTime)*1000);

        void BuildAnalysisStats(RectTransform panel,int[] teams)
        {
            if (analysisStats == null) PrepareAnalysisStats();
            var frames = matchAnalysis.Frames;
            long duration = AnalysisMilliseconds(frames.Last());
            Label(panel,"STATS",0,6,104,17,OzUi.Ink);
            statsTime = Label(panel,"",112,6,264,16,OzUi.Amber);
            ReplayTrackGraphic Chart(string title,int y,int field)
            {
                Label(panel,title,0,y,370,15,OzUi.Muted);
                var graph = Hud.Node(title,panel).TL(0,y+23,378,96).gameObject.AddComponent<ReplayTrackGraphic>();
                graph.BindAnalysis(analysisStats,chartTeams,field,duration,fraction =>
                {
                    analysisPlaying = false;
                    playButton.Title("Play");
                    SeekTime(frames[0].gameTime+fraction*duration/1000d);
                });
                return graph;
            }
            territoryChart = Chart("Territories",38,1);
            forceChart = Chart("Units",169,2);
            militaryChart = Chart(estimatedMilitary ? "Military situation (estimated)" : "Military situation",300,3);
            Label(panel,"Click a curve to seek. Toggle teams below.",0,430,378,14,OzUi.Muted);
            Label(panel,"Player",0,462,102,14,OzUi.Ink);
            Label(panel,"Land / Units",108,462,91,14,OzUi.Ink);
            Label(panel,"Lost / Cancels",202,462,105,14,OzUi.Ink);
            Label(panel,"Avg idle",309,462,69,14,OzUi.Ink);
            var cancelled = frames.Last().status?.cancelledBuilds;
            var lost = frames.Last().status?.cancelledBuildSeconds;
            bool timed = lost?.Length == 9;
            bool known = cancelled?.Length == 9;
            double most = timed ? lost.Max() : known ? cancelled.Max() : 0;
            double longest = idleAverage.Max();
            int y = 488;
            foreach (int team in teams)
            {
                int t = team;
                var tab = new AnalysisControl(panel,AnalysisRecording.Side(t),0,y,100,() =>
                { chartTeams[t] = !chartTeams[t]; dirty = true; },chartTeams[t],height:32,help:"Toggle this team on all three charts.");
                tab.UnitState(chartTeams[t],t);
                chartCounts[t] = AnalysisCell(panel,"",108,y,90,15,AnalysisMap.Team(t),32);
                string count = known ? cancelled[t].ToString() : "N/A";
                string loss = timed ? AnalysisClock(Math.Round(lost[t], MidpointRounding.AwayFromZero)) : "N/A";
                AnalysisCell(panel,loss + " / " + count,202,y,102,15,
                    most > 0 && (timed ? lost[t] : cancelled[t]) == most ? OzUi.Amber : OzUi.Ink,32);
                AnalysisCell(panel,idleAverage[t] < 0 ? "N/A" : AnalysisClock(idleAverage[t]),309,y,69,15,
                    longest > 0 && idleAverage[t] == longest ? OzUi.Amber : OzUi.Ink,32);
                y += 39;
            }
            Hud.Label(panel,"Totals","Land and units follow the cursor. Lost time sums work on cancelled builds across all factories (mm:ss). Cancels and average idle time are match totals. N/A means unavailable.",15,OzUi.Muted).Body(0,y+10,376);
        }

        readonly int[] currentLand = new int[9];
        void UpdateAnalysisStats(DebugFrame frame)
        {
            if (!territoryChart || !forceChart || !militaryChart || analysisPane != AnalysisPane.Stats) return;
            long time = AnalysisMilliseconds(frame);
            territoryChart.SetAnalysisTime(time);
            forceChart.SetAnalysisTime(time);
            militaryChart.SetAnalysisTime(time);
            statsTime.Set(AnalysisClock(frame.gameTime)+" / "+AnalysisClock(matchAnalysis.Frames.Last().gameTime));
            Array.Clear(currentLand,0,9);
            foreach (int owner in frame.territoryOwners)
                if (owner is >= 1 and <= 8) currentLand[owner]++;
            foreach (int t in matchAnalysis.Participants)
                chartCounts[t].Set(currentLand[t]+" / "+overlayMap.Army[t]);
        }

        void BuildAnalysisLog(RectTransform panel)
        {
            Label(panel,showBookmarks ? "BOOKMARKS" : "COMMENTS",0,10,136,17,OzUi.Ink);
            if (!showBookmarks)
                new AnalysisControl(panel, commentary ? "HIDE COMMENTS" : "SHOW COMMENTS", 154, 2, 224,
                    () => { commentary = !commentary; dirty = true; }, height: 36,
                    help: "Show or hide timed comments and their highlights on the map.");
            previousJump = new AnalysisControl(panel,"Previous",0,49,186,() => JumpEvent(-1));
            nextJump = new AnalysisControl(panel,"Next",192,49,186,() => JumpEvent(1));
            int total = LogCount;
            if (total == 0) Label(panel,showBookmarks ? "Use Bookmark to save a moment." : "Use Add comment to save a note.",0,132,370,16,OzUi.Muted);
            for (int i = 0; i < Rows && eventPage*Rows+i < total; i++)
            {
                int n = eventPage*Rows+i, frame = LogFrame(n);
                var row = new AnalysisControl(panel,"",0,106+i*48,378,() => SelectAnalysisEvent(n,frame),height:44);
                AnalysisCell(row.rect,AnalysisClock(matchAnalysis.Frames[frame].gameTime),10,0,58,15,OzUi.Muted,44);
                if (!showBookmarks && comments[n].Marked)
                    Hud.Img(row.rect, "Highlights", OzUi.Amber).rectTransform.TL(0, 4, 3, 36);
                var title = AnalysisCell(row.rect,LogText(n),76,0,292,16,OzUi.Ink,44);
                logRows.Add((frame,title));
            }
            if (total > Rows)
            {
                new AnalysisControl(panel,"Back",0,602,112,() => { eventPage--; dirty = true; },enabled:eventPage > 0);
                Hud.Label(panel,"Page",$"{eventPage+1} / {(total+Rows-1)/Rows}",16,OzUi.Ink).At(189,619,OzH.C,true,142);
                new AnalysisControl(panel,"More",266,602,112,() => { eventPage++; dirty = true; },enabled:(eventPage+1)*Rows < total);
            }
            Hud.Label(panel,"Analysis detail",analysisLogDetail,16,OzUi.Amber).Body(0,670,370);
        }

        void SwitchLog(bool marks = false)
        {
            MergeComments();
            chosenComment = null;
            showBookmarks = marks;
            eventPage = 0;
            analysisLogDetail = "";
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

        void ExportAnalysis()
        {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            AnalysisAction(() =>
            {
                string path = WindowsImportPicker.Save("Save complete match for AI",
                    "ZIP\0*.zip\0", Path.GetDirectoryName(analysisPath),
                    "OpenZ-" + matchAnalysis.Info.id + "-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".zip", "zip");
                if (string.IsNullOrEmpty(path)) return;
                var match = matchAnalysis;
                string file = analysisPath;
                string settings = Resources.Load<TextAsset>("OpenZ/default_settings")?.text ?? "";
                exportPrompt = AnalysisExport.ZipPrompt(match.Info.id);
                exportPath = path;
                analysisNotice = "Exporting...";
                exportTask = Task.Run(() => AnalysisExport.Save(path, file, match, settings));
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
                if (matchAnalysis != null)
                {
                    SaveReview(notes);
                    analysisNotice = $"Saved {notes.comments.Length} comments for this replay.";
                    return;
                }
                var match = analysisFiles.FirstOrDefault(file => MatchId(file.Name).Equals(notes.replayId, StringComparison.OrdinalIgnoreCase));
                if (match == null) throw new IOException("Match missing. Open its original .br file first.");
                LoadAnalysis(match.FullName);
                pendingImport = notes;
            });
#endif
        }
    }
}

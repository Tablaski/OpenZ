// OpenZ-VK (GPL-3.0).
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using OpenZ.Experimental;
using OpenZ.Sim;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace OpenZ.Multiplayer
{
    public sealed partial class DuelMenus
    {
        enum PortfolioPage { Library, Setup, Draw, Build, Observe }
        readonly Dictionary<string, Texture2D> portfolioPosters = new Dictionary<string, Texture2D>();
        readonly List<string> portfolioPosterOrder = new();
        readonly Dictionary<(string Id, bool Detailed), Texture2D> portfolioMinimaps = new();
        readonly List<(string Id, bool Detailed)> portfolioMinimapOrder = new();
        int portfolioLayers = OzPortfolioMinimap.AllLayers;
        Texture2D portfolioFilteredImage;
        OzPortfolioMinimap.TerrainCache portfolioTerrain;
        ZMapData portfolioExpandedExample;
        OzPortfolioKit.Preview portfolioOverview;
        Coroutine portfolioOverviewJob, portfolioRenderJob;
        PortfolioMapZoom.State portfolioZoom;
        Texture2D portfolioBorderOverlay;
        bool portfolioOverviewReady, portfolioOverviewFailed;
        int portfolioOverviewLayers = -1;
        readonly HashSet<string> portfolioSelected = new HashSet<string>();
        readonly HashSet<string> portfolioKeep = new HashSet<string>();
        readonly Queue<OzPortfolioMap> portfolioBuildQueue = new Queue<OzPortfolioMap>();
        readonly OzPortfolioMap[] portfolioDraw = new OzPortfolioMap[5];
        readonly float[] portfolioLandedAt = new float[5];
        Texture2D[] portfolioReelFrames;
        static readonly string ReelTimeout = $"No playable map found in {OzPortfolioGenerator.ReelSeconds} seconds. Hold your favorites and spin again.";
        readonly string[] portfolioErrors = new string[5];
        PortfolioPage portfolioPage, portfolioObserveBack;
        OzPortfolioKit.Preview portfolioObserver, portfolioBuildingView;
        Coroutine portfolioBuilder, portfolioRoll;
        string portfolioActive, portfolioStatus = "", portfolioPath = "", portfolioName = "";
        string portfolioJob, portfolioDefaultTab;
        string[] portfolioJobIds = Array.Empty<string>();
        int portfolioIndex, portfolioInspection, portfolioQueuePage;
        int portfolioDefaultSlot = -1;
        internal const string PortfolioObserverFlagPref = "oz_vk_observe_flag_size";
        internal const string PortfolioObserverCameraPref = "oz_vk_observe_camera";
        float portfolioObserverFlagSize;
        int observerBorderMode;
        bool portfolioRename, portfolioImport, portfolioExport, portfolioMinimapMaximized, portfolioObserverReady;
        bool portfolioDelete;
        CancellationTokenSource portfolioDrawCancellation;
        int portfolioProgress;
        float portfolioRollStart;

        internal void ShowPortfolio() => OpenPortfolioPage(PortfolioPage.Library);

        void OpenPortfolioPage(PortfolioPage next)
        {
            portfolioReferenceGallery = false;
            if (next != PortfolioPage.Draw && portfolioSoundSource) portfolioSoundSource.Stop();
            if (next != PortfolioPage.Observe) ClosePortfolioObserver();
            SetPortfolioMinimapMaximized(false);
            portfolioPage = next;
            page = Page.Portfolio;
            ReleaseLobbyFlyby();
            dirty = true;
        }

        void ClosePortfolioObserver()
        {
            SavePortfolioObserverCamera();
            portfolioObserver?.Dispose();
            portfolioObserver = null;
            portfolioObserverReady = false;
            observerProgressFill = null;
            observerProgressText = null;
        }

        void SavePortfolioObserverCamera()
        {
            if (!portfolioObserverReady || portfolioObserver == null || portfolioObserveBack == PortfolioPage.Build) return;
            string camera = portfolioObserver.SaveCamera();
            if (camera == PlayerPrefs.GetString(PortfolioObserverCameraPref)) return;
            PlayerPrefs.SetString(PortfolioObserverCameraPref, camera);
            PlayerPrefs.Save();
        }

        void HandlePortfolioBack()
        {
            if (portfolioReferenceGallery) ClosePortfolioReferenceGallery();
            else if (portfolioMinimapMaximized) SetPortfolioMinimapMaximized(false);
            else if (portfolioPage == PortfolioPage.Setup && portfolioEditingDraw) ReturnToPortfolioDraw();
            else if (portfolioDefaultSlot >= 0)
            {
                portfolioDefaultSlot = -1;
                dirty = true;
            }
            else if (portfolioImport || portfolioExport || portfolioRename || portfolioDelete || portfolioDefaultTab != null)
            {
                if (portfolioDelete) portfolioDelete = false;
                else portfolioImport = portfolioExport = portfolioRename = false;
                portfolioDefaultTab = null;
                dirty = true;
            }
            else LeavePortfolio();
        }

        void LeavePortfolio()
        {
            SetPortfolioMinimapMaximized(false);
            if (portfolioSoundSource) portfolioSoundSource.Stop();
            portfolioDrawCancellation?.Cancel();
            ClosePortfolioObserver();
            CloseOverlay();
        }

        void ReleasePortfolioViews()
        {
            ClosePortfolioOverview();
            ClosePortfolioObserver();
            portfolioDrawCancellation?.Cancel();
            portfolioDrawCancellation?.Dispose();
            portfolioDrawCancellation = null;
            if (portfolioReferencePreview) Destroy(portfolioReferencePreview);
            if (portfolioFilteredImage) Destroy(portfolioFilteredImage);
            foreach (var snapshot in portfolioHD.Values) Destroy(snapshot);
            portfolioHD.Clear();
            portfolioHDOrder.Clear();
            portfolioHDFailed.Clear();
            portfolioExamples.Clear();
            if (portfolioSoundSource) Destroy(portfolioSoundSource);
            foreach (var clip in portfolioSounds.Values)
                Destroy(clip);
            portfolioBuildingView?.Dispose();
            portfolioBuildingView = null;
            foreach (var texture in portfolioPosters.Values.Concat(portfolioMinimaps.Values))
                if (texture) Destroy(texture);
        }

        Texture2D PortfolioPreview(string id)
        {
            if (portfolioPosters.TryGetValue(id, out var preview))
                portfolioPosterOrder.Remove(id);
            else
            {
                if (portfolioPosterOrder.Count == 6) ForgetPortfolioPoster(portfolioPosterOrder[0]);
                portfolioPosters[id] = preview = OzPortfolioLibrary.LoadPreview(id);
                if (preview && preview.width < OzPortfolioKit.Preview.PreviewWidth)
                {
                    Destroy(preview);
                    portfolioPosters[id] = preview = null;
                }
            }
            portfolioPosterOrder.Add(id);
            return preview;
        }

        void ForgetPortfolioPoster(string id)
        {
            portfolioPosterOrder.Remove(id);
            if (portfolioPosters.Remove(id, out var poster) && poster) Destroy(poster);
        }

        void PortfolioRefresh()
        {
            if (page == Page.Portfolio) dirty = true;
        }

        void BuildPortfolio()
        {
            if (portfolioPage == PortfolioPage.Library)
            {
                Label(root, "Maps Portfolio", 324, 120, 226, 26, OzUi.Ink);
                PortfolioButton(root, "Create Maps", 1620, 111, 240, BeginPortfolioSetup, true);
            }
            else PortfolioButton(root, "BACK TO PORTFOLIO", 1620, 111, 240, ShowPortfolio, highlight: true);
            if (portfolioPage is PortfolioPage.Setup or PortfolioPage.Draw or PortfolioPage.Build)
            {
                string[] steps = { "Map Setup", "Draw Maps", "Build 3D" };
                int current = (int)portfolioPage - (int)PortfolioPage.Setup;
                for (int i = 0; i < steps.Length; i++)
                {
                    float x = 706 + i * 172;
                    Label(root, steps[i], x, 124, 166, 22, i == current ? OzUi.Ink : OzUi.Muted);
                    if (i == current) ReelLine(root, "Current step", x, 154, 142, 3, OzForkOptions.Accent);
                }
            }
            PortfolioButton(root, "Main Menu", 60, 111, 240, LeavePortfolio);
            if (portfolioMinimapMaximized && portfolioPage == PortfolioPage.Library && OzPortfolioLibrary.Find(portfolioActive) is OzPortfolioMap selected)
                BuildPortfolioMaximizedMinimap(selected);
            else switch (portfolioPage)
            {
                case PortfolioPage.Library: BuildPortfolioLibrary(); break;
                case PortfolioPage.Setup: BuildPortfolioSetup(); break;
                case PortfolioPage.Draw: BuildPortfolioDraw(); break;
                case PortfolioPage.Build: BuildPortfolioQueue(); break;
                case PortfolioPage.Observe: BuildPortfolioObserver(); break;
            }
            if (!string.IsNullOrEmpty(portfolioStatus))
                Label(root, portfolioStatus, 60, 1024, 1760, 18, OzUi.Amber);
            if (portfolioReferenceGallery) DrawOnlineGallery(chooseReference: ChoosePortfolioReference);
        }

        static readonly Color32 PortfolioSurface = new Color32(27, 31, 26, 255);
        static readonly Color32 PortfolioBorder = new Color32(72, 77, 65, 255);
        static readonly Color32 PortfolioWell = new Color32(18, 22, 18, 255);

        RectTransform PortfolioPanel(string title, float x, float y, float width, float height, bool modal = false)
        {
            if (modal)
            {
                var backdrop = Hud.Img(root, "Dialog backdrop", new Color(.035f, .045f, .035f, .82f));
                backdrop.rectTransform.Fill();
                backdrop.raycastTarget = true;
            }
            var shell = Hud.Img(root, title, PortfolioBorder);
            var rect = shell.rectTransform.TL(x, y, width, height);
            shell.raycastTarget = false;
            var surface = Hud.Img(rect, "Panel surface", PortfolioSurface);
            surface.rectTransform.Fill(1, 1, 1, 1);
            surface.raycastTarget = modal;
            Label(rect, title, 24, 15, width - 48, 21, OzUi.Ink);
            ReelLine(rect, "Header rule", 24, 45, width - 48, 1, PortfolioBorder);
            if (modal) ReelLine(rect, "Dialog accent", 0, 0, width, 3, OzForkOptions.Accent);
            return rect;
        }

        static Image PortfolioMat(Transform parent, string name, float x, float y, float w, float h)
        {
            var mat = Hud.Img(parent, name, PortfolioWell);
            mat.rectTransform.TL(x, y, w, h);
            mat.raycastTarget = false;
            return mat;
        }

        RectTransform PortfolioButton(Transform parent, string title, float x, float y, float width, Action action,
            bool primary = false, bool enabled = true, float height = 46, bool selectedChoice = false, bool highlight = false)
        {
            primary |= highlight && enabled;
            bool selected = selectedChoice || primary && (title.Length == 0 || title == "HELD");
            var border = Hud.Img(parent, title, selected ? OzForkOptions.Accent : primary ? (Color)OzUi.Amber : PortfolioBorder);
            border.raycastTarget = true;
            var rect = border.rectTransform.TL(x, y, width, height);
            var face = Hud.Img(rect, "Button face", selectedChoice ? new Color32(66, 50, 70, 255) :
                selected ? new Color32(64, 53, 48, 255) :
                highlight && enabled ? new Color32(255, 218, 73, 255) : primary ? new Color32(217, 168, 92, 255) : new Color32(44, 49, 40, 255));
            face.rectTransform.Fill(1, 1, 1, 1);
            face.raycastTarget = false;
            var label = Hud.Label(rect, "Caption", title, width < 125 ? 15 : 18, enabled ? primary && !selected ? PortfolioWell : OzUi.Ink : OzUi.Muted);
            label.FillParent(OzH.C, 8, 0, 8, 0);
            if (height >= 73) label.rectTransform.TL(8, height - 23, width - 16, 20);
            var control = rect.gameObject.AddComponent<Button>();
            control.targetGraphic = face;
            control.interactable = enabled;
            control.colors = new ColorBlock { normalColor = Color.white, highlightedColor = new Color(1.17f, 1.17f, 1.17f),
                pressedColor = new Color(.82f, .82f, .82f), selectedColor = new Color(1.13f, 1.13f, 1.13f),
                disabledColor = new Color(.62f, .62f, .60f), colorMultiplier = 1, fadeDuration = .08f };
            control.onClick.AddListener(() => PortfolioAction(action));
            return rect;
        }

        void BuildPortfolioLibrary()
        {
            var list = PortfolioPanel("Saved Maps", 60, 185, 538, 812);
            var details = PortfolioPanel("Selected Map", 620, 185, 1240, 812);
            var maps = OzPortfolioLibrary.Entries.OrderByDescending(m => m.favorite).ThenBy(m => m.title, StringComparer.OrdinalIgnoreCase).ToArray();
            var active = maps.FirstOrDefault(m => m.id == portfolioActive) ?? maps.FirstOrDefault();
            portfolioActive = active?.id;
            PortfolioButton(list, "Import Maps", 24, 57, 145, PickPortfolioMapsToImport, height: 36);
            if (portfolioBuilder != null)
                PortfolioButton(list, "Build Queue", 177, 57, 148, () => OpenPortfolioPage(PortfolioPage.Build), height: 36);
            if (portfolioSelected.Count > 0)
            {
                PortfolioButton(list, $"Clear ({portfolioSelected.Count})", 333, 57, 181, portfolioSelected.Clear, height: 36);
                var buildable = maps.Where(map => !map.Playable && portfolioSelected.Contains(map.id)).ToArray();
                PortfolioButton(list, $"Build 3D ({buildable.Length})", 24, 102, 168,
                    () => QueuePortfolioMaps(buildable), enabled: buildable.Length > 0, height: 38);
                PortfolioButton(list, "Export", 200, 102, 153,
                    () => { portfolioPath = Path.Combine(Application.persistentDataPath, "OpenZ-VK-Maps.ozmap"); portfolioExport = true; }, height: 38);
                PortfolioButton(list, "Delete", 361, 102, 153, () => portfolioDelete = true, height: 38);
            }
            else if (maps.Length > 0)
                Label(list, "Check maps to build, export or delete them.", 24, 112, 490, 17, OzUi.Ink2);
            const int perPage = 7;
            portfolioIndex = Mathf.Clamp(portfolioIndex, 0, Mathf.Max(0, (maps.Length - 1) / perPage));
            int row = 0;
            foreach (var map in maps.Skip(portfolioIndex * perPage).Take(perPage))
            {
                int y = 161 + row++ * 78;
                bool marked = portfolioSelected.Contains(map.id);
                var check = PortfolioButton(list, "", 24, y + 15, 36, () =>
                {
                    if (!portfolioSelected.Add(map.id)) portfolioSelected.Remove(map.id);
                }, height: 36, selectedChoice: marked);
                check.name = "Select " + map.title;
                if (marked) ReelLine(check, "Checked", 9, 9, 18, 18, OzForkOptions.Accent);
                var entry = PortfolioButton(list, "", 68, y, 446, () =>
                {
                    portfolioActive = map.id; portfolioRename = false;
                }, active?.id == map.id, height: 66);
                PortfolioMat(entry, "Thumbnail well", 7, 5, 76, 56);
                DrawPortfolioImage(entry, PortfolioCandidateImage(map), 10, 7, 70, 52);
                PortfolioStar(entry, map, 389, 11);
                Hud.Label(entry, "Map name", map.title, 19, OzUi.Ink).At(92, 22, OzH.L, true, 285);
                Hud.Label(entry, "Map details", PortfolioMapMeta(map) + "  |  " + map.matches + (map.matches == 1 ? " match" : " matches"),
                    14, OzUi.Ink2).At(92, 44, OzH.L, true, 165);
                Hud.Label(entry, "Map status", map.Playable ? "Ready to Play" : "Minimap Only", 14,
                    map.Playable ? OzUi.Go : OzUi.Ink2).At(263, 44, OzH.L, true, 123);
            }
            if (maps.Length == 0)
            {
                Label(list, "Your saved maps will appear here", 26, 169, 488, 25, OzUi.Ink);
                Hud.Label(list, "Getting started", "Use Create Maps above to draw five maps, or import an .ozmap package.", 20, OzUi.Ink2)
                    .Body(26, 206, 488);
                var example = PortfolioExample("Planet-1");
                if (example != null)
                {
                    var texture = PortfolioHD(example, example);
                    if (texture) AttachPortfolioProbe(DrawPortfolioImage(details, texture, 24, 68, 1192, 650), example);
                    else Label(details, "Preparing 3D terrain...", 24, 380, 1192, 20, OzUi.Amber);
                    Label(details, "Example minimap", 24, 742, 1192, 20, OzUi.Muted);
                }
                BuildPortfolioDialog(null);
                return;
            }
            PortfolioButton(list, "PREVIOUS", 24, 718, 145, () => portfolioIndex--, enabled: portfolioIndex > 0);
            PortfolioButton(list, "NEXT", 369, 718, 145, () => portfolioIndex++, enabled: (portfolioIndex + 1) * perPage < maps.Length);
            if (portfolioSelected.Count > 0)
                Hud.Label(list, "Selected count", portfolioSelected.Count + " selected", 19, OzUi.Muted)
                    .At(269, 740, OzH.C, true, 180);
            if (active == null) return;

            if (portfolioRename)
            {
                Input(details, "", 24, 55, 810, portfolioName, name => portfolioName = name, 48);
                PortfolioButton(details, "SAVE NAME", 846, 55, 180, () =>
                {
                    var clean = portfolioName.Trim();
                    if (clean.Length == 0 || clean.Any(char.IsControl)) throw new InvalidDataException("Enter a map name.");
                    active.title = clean; OzPortfolioLibrary.Save(active); portfolioRename = false;
                });
                PortfolioButton(details, "CANCEL", 1038, 55, 178, () => portfolioRename = false);
            }
            else
            {
                Label(details, active.title, 24, 54, 995, 30, OzUi.Ink);
                Label(details, $"{PortfolioMapMeta(active)}  |  {active.grid.width} x {active.grid.height} tiles  |  {active.grid.zones.Count} territories", 24, 89, 995, 16, OzUi.Ink2);
                PortfolioButton(details, "RENAME", 1038, 57, 178, () => { portfolioName = active.title; portfolioRename = true; }, height: 38);
            }
            const int left = 24, width = 1192, gap = 8, controlsY = 647, buttonHeight = 38;
            PortfolioMat(details, "Map frame", left, 112, width, controlsY - 112 - gap);
            DrawPortfolioMinimap(details, active, left + 6, 118, width - 12, controlsY - 132);
            const int actionWidth = (width - gap) / 2;
            PortfolioButton(details, "EXAMINE MAP", left, controlsY, actionWidth, () => StartCoroutine(ObservePortfolio(active)),
                enabled: active.Playable && portfolioBuilder == null, height: buttonHeight);
            PortfolioExpandButton(details, left + actionWidth + gap, controlsY, actionWidth, true, height: buttonHeight);
            PortfolioDefaultButtons(details, active, controlsY + buttonHeight + gap, left, (width - 2 * gap) / 3f, gap, buttonHeight);

            ReelLine(details, "Map stats divider", left, 741, width, 1, PortfolioBorder);
            Label(details, $"Matches played: {active.matches}", left, 757, 193, 17, OzUi.Ink);
            Label(details, "Solo high scores", 226, 757, 146, 17, OzUi.Ink2);
            for (int i = 0; i < 3; i++)
                Label(details, new[] { "Easy", "Normal", "Hard" }[i] + ": " +
                    (active.scores[i] == 0 ? "-" : active.scores[i].ToString()), 381 + 156 * i, 757, 148, 17, OzUi.Ink2);
            if (active.Playable)
                PortfolioButton(details, "Play in Skirmish", 938, 753, 278, () =>
                {
                    pendingPortfolioSelection = active.id;
                    ShowSkirmish(fromGenerator: true);
                }, true, height: buttonHeight);
            else
                PortfolioButton(details, "Build 3D", 938, 753, 278,
                    () => QueuePortfolioMaps(new[] { active }), true, height: buttonHeight);
            BuildPortfolioDialog(active);
        }

        static string PortfolioMapMeta(OzPortfolioMap map) => char.ToUpperInvariant(map.grid.planet[0]) + map.grid.planet.Substring(1);

        void PortfolioStar(Transform parent, OzPortfolioMap map, float x, float y)
        {
            var control = PortfolioButton(parent, "", x, y, 44, () =>
            {
                map.favorite = !map.favorite; OzPortfolioLibrary.Save(map);
            }, height: 44);
            var art = Hud.Node(map.favorite ? "Remove favorite" : "Add favorite", control).gameObject.AddComponent<PortfolioStarGraphic>();
            art.color = map.favorite ? OzUi.Amber : OzUi.Muted;
            art.raycastTarget = false;
            art.rectTransform.TL(13, 14, 18, 18);
        }

        Texture2D[] PortfolioReelFrames()
        {
            return portfolioReelFrames ??= Enumerable.Range(1, OzPortfolioGenerator.Planets.Length)
                .Select(index => Resources.Load<Texture2D>(PortfolioExamplePath + "Planet-" + index))
                .Where(texture => texture).ToArray();
        }
        void StartPortfolioDraw(bool spinAgain)
        {
            if (portfolioRoll != null || portfolioKeep.Count == portfolioDraw.Length) return;
            var settings = (spinAgain ? portfolioAppliedSettings : portfolioSettings).Copy();
            var mode = spinAgain ? portfolioAppliedReferenceMode : portfolioReferenceMode;
            var selected = spinAgain ? portfolioAppliedReference : portfolioReference;
            string conflict = settings.Conflict();
            if (conflict != null) throw new InvalidOperationException(conflict);
            string requested = portfolioSeed.Trim();
            string seed = !spinAgain && requested.Length != 0 ? requested : NewPortfolioSeed();
            if (!TryResolvePortfolioReference(seed, settings, mode, selected, out var reference))
            {
                portfolioStatus = "No two-player data is available for that reference. Choose another map or use None.";
                OpenPortfolioPage(PortfolioPage.Setup);
                return;
            }
            var rolling = new List<int>(portfolioDraw.Length);
            for (int i = 0; i < portfolioDraw.Length; i++)
            {
                var candidate = portfolioDraw[i];
                if (candidate != null && portfolioKeep.Contains(candidate.id)) continue;
                portfolioDraw[i] = null;
                portfolioErrors[i] = null;
                portfolioLandedAt[i] = 0;
                rolling.Add(i);
            }
            if (rolling.Count == 0) return;
            portfolioAppliedSettings = settings;
            portfolioAppliedReferenceMode = mode;
            portfolioAppliedReference = selected;
            portfolioEditingDraw = false;
            portfolioDrawReference = reference;
            portfolioRollStart = Time.unscaledTime;
            portfolioStatus = "";
            OpenPortfolioPage(PortfolioPage.Draw);
            PlayPortfolioSound(PortfolioSound.Spin);
            portfolioDrawCancellation = new CancellationTokenSource();
            portfolioRoll = StartCoroutine(DrawPortfolioBatch(seed, settings, rolling, portfolioDrawCancellation));
        }

        IEnumerator DrawPortfolioBatch(string seed, OzPortfolioGenerator.DrawOptions settings, List<int> rolling, CancellationTokenSource cancellation)
        {
            var clock = System.Diagnostics.Stopwatch.StartNew();
            using var budget = CancellationTokenSource.CreateLinkedTokenSource(cancellation.Token);
            budget.CancelAfter(TimeSpan.FromSeconds(OzPortfolioGenerator.ReelSeconds));
            var stop = budget.Token;
            var alternatives = new OzPortfolioMap[portfolioDraw.Length];
            var tasks = rolling.Select(slot => Task.Run(() =>
            {
                try
                {
                    var map = OzPortfolioGenerator.GenerateDraw(seed, slot, settings, stop, keepSearching: true,
                        keepAlternative: candidate =>
                        {
                            if (clock.Elapsed.TotalSeconds < OzPortfolioGenerator.ReelSeconds)
                                Volatile.Write(ref alternatives[slot], candidate);
                        });
                    return (Map: map, Error: (string)null);
                }
                catch (OperationCanceledException) { return (Map: (OzPortfolioMap)null, Error: "Draw cancelled."); }
                catch (Exception error) { return (Map: (OzPortfolioMap)null, Error: error.Message); }
            })).ToArray();
            float nextTick = portfolioRollStart + .12f;
            int alternativesUsed = 0;
            int remaining = rolling.Count;
            while (remaining > 0)
            {
                float now = Time.unscaledTime;
                bool timedOut = !cancellation.IsCancellationRequested &&
                    (stop.IsCancellationRequested || clock.Elapsed.TotalSeconds >= OzPortfolioGenerator.ReelSeconds);
                if (timedOut) budget.Cancel();
                bool landed = false;
                for (int i = 0; i < rolling.Count; i++)
                {
                    var task = tasks[i];
                    if (task == null) continue;
                    if (!timedOut && !cancellation.IsCancellationRequested && !task.IsCompleted) continue;
                    int slot = rolling[i];
                    if (task.IsCompleted && task.Result.Error != "Draw cancelled.")
                    {
                        var result = task.Result;
                        portfolioDraw[slot] = result.Map;
                        portfolioErrors[slot] = result.Error;
                        if (result.Map != null) portfolioLandedAt[slot] = now;
                    }
                    else if (timedOut)
                    {
                        var alternative = Volatile.Read(ref alternatives[slot]);
                        portfolioDraw[slot] = alternative;
                        if (alternative != null) alternativesUsed++;
                        else portfolioErrors[slot] = ReelTimeout;
                        portfolioLandedAt[slot] = now;
                    }
                    else portfolioErrors[slot] = "Draw cancelled.";
                    portfolioDraw[slot]?.ApplyDeploymentTech();
                    tasks[i] = null;
                    remaining--;
                    landed = true;
                }
                if (landed)
                {
                    nextTick = now + .10f;
                    if (page == Page.Portfolio && portfolioPage == PortfolioPage.Draw && (timedOut || !stop.IsCancellationRequested))
                        PlayPortfolioSound(PortfolioSound.ReelStop);
                    PortfolioRefresh();
                }
                if (remaining > 0 && !stop.IsCancellationRequested && now >= nextTick &&
                    page == Page.Portfolio && portfolioPage == PortfolioPage.Draw)
                {
                    PlayPortfolioSound(PortfolioSound.ReelTick);
                    nextTick = now + .10f;
                }
                if (remaining > 0) yield return null;
            }
            if (alternativesUsed > 0)
                portfolioStatus = alternativesUsed == 1 ? "One map uses the best playable layout found before timeout." :
                    $"{alternativesUsed} maps use the best playable layouts found before timeout.";
            cancellation.Dispose();
            portfolioDrawCancellation = null;
            portfolioRoll = null;
            PortfolioRefresh();
        }

        void BuildPortfolioDraw()
        {
            var inspected = portfolioDraw[portfolioInspection];
            if (portfolioMinimapMaximized && inspected != null)
            {
                BuildPortfolioMaximizedMinimap(inspected);
                return;
            }

            var panel = PortfolioPanel("Hold the maps to keep", 60, 185, 1800, 805);
            Hud.Label(panel, "Reel result count", portfolioDraw.Count(map => map != null) + " of 5 ready", 19, OzUi.Ink2)
                .At(1774, 20, OzH.R, false, 300);
            if (portfolioDrawReference != null)
                Label(panel, "Reference: " + portfolioDrawReference.Name, 24, 78, 880, 18, OzUi.Ink2);
            const int cardY = 157, cardWidth = 326, gap = 20;
            const int reelTop = 8, reelWidth = 294, reelHeight = 323, reelPadding = 12;
            const int reelBottom = reelTop + reelHeight, captionY = reelBottom + 9, cardHeight = captionY + 54;
            const int startX = (1800 - 5 * cardWidth - 4 * gap) / 2;
            for (int i = 0; i < portfolioDraw.Length; i++)
            {
                int slot = i, x = startX + i * (cardWidth + gap);
                var map = portfolioDraw[i];
                bool held = map != null && portfolioKeep.Contains(map.id);
                var card = PortfolioMat(panel, "Map reel", x, cardY, cardWidth, cardHeight).rectTransform;
                var window = Hud.Img(card, "Reel window", OzUi.GM950);
                window.raycastTarget = false;
                var reel = window.rectTransform.TL(16, reelTop, reelWidth, reelHeight);
                reel.gameObject.AddComponent<RectMask2D>();
                var brass = held ? OzForkOptions.Accent : new Color(125 / 255f, 102 / 255f, 62 / 255f);
                ReelLine(card, "Top brass edge", 14, reelTop - 2, reelWidth + 4, 2, brass);
                ReelLine(card, "Bottom brass edge", 14, reelBottom, reelWidth + 4, 2, brass);
                ReelLine(card, "Left reel index", 12, reelTop + reelHeight / 2, 10, 2, brass);
                ReelLine(card, "Right reel index", 304, reelTop + reelHeight / 2, 10, 2, brass);
                if (map != null)
                {
                    var thumbnail = DrawPortfolioImage(reel, PortfolioCandidateImage(map, detailed: true), reelPadding, reelPadding,
                        reelWidth - 2 * reelPadding, reelHeight - 2 * reelPadding);
                    if (thumbnail) AttachPortfolioProbe(thumbnail, PortfolioMinimapGrid(map));

                    if (thumbnail && Time.unscaledTime - portfolioLandedAt[i] < .24f)
                        thumbnail.gameObject.AddComponent<PortfolioReelLanding>().Launch(thumbnail.rectTransform, portfolioLandedAt[i]);
                    Label(card, map.title, 19, captionY, 286, 21, OzUi.Ink);
                    Label(card, PortfolioDrawDetail(map), 19, captionY + 26, 286, 16, OzUi.Muted);
                }
                else if (portfolioRoll != null && portfolioErrors[i] == null)
                {
                    var frames = PortfolioReelFrames();
                    if (frames.Length > 0)
                    {
                        reel.gameObject.AddComponent<PortfolioReelMotion>().StartReel(frames, i, portfolioRollStart, reelPadding);
                        var shade = Hud.Node("Curved reel shading", reel).gameObject.AddComponent<PortfolioReelShade>();
                        shade.rectTransform.Fill();
                        shade.raycastTarget = false;
                    }
                    Label(card, "DRAWING", 19, captionY, 286, 17, OzUi.Muted);
                }
                else if (portfolioErrors[i] == ReelTimeout)
                {
                    var symbol = Hud.Node("Respin symbol", reel).TL(0, 0, reelWidth, reelHeight);
                    var portrait = OzZodLoadingArt.Load(true);
                    if (portrait) OzZodLoadingArt.AddFitted(Hud.Node("Portrait area", symbol).TL(8, 6, 278, 216), portrait);
                    var band = Hud.Node("Respin band", symbol).TL(24, 228, 246, 89);
                    ReelLine(band, "Gold rim", 0, 0, 246, 89, OzUi.Amber);
                    ReelLine(band, "Red enamel", 4, 4, 238, 81, new Color(.55f, .09f, .08f));
                    for (int bulb = 0; bulb < 10; bulb++)
                    {
                        ReelLine(band, "Upper light", 12 + bulb * 24, 11, 6, 6, OzUi.Amber);
                        ReelLine(band, "Lower light", 12 + bulb * 24, 72, 6, 6, OzUi.Amber);
                    }
                    Hud.Label(band, "Respin", "RE-SPIN", 34, Color.white).FillParent(OzH.C);
                    if (Time.unscaledTime - portfolioLandedAt[i] < .24f)
                        symbol.gameObject.AddComponent<PortfolioReelLanding>().Launch(symbol, portfolioLandedAt[i]);
                    Label(card, "TIME OUT", 19, captionY, 286, 18, OzUi.Amber);
                }
                else Label(card, portfolioErrors[i] == "Draw cancelled." ? "CANCELLED" : "DRAW ERROR", 19, captionY, 286, 18, OzUi.Muted);
                const int holdWidth = 122;
                PortfolioButton(panel, held ? "HELD" : "HOLD", x, cardY + cardHeight + 10, holdWidth, () =>
                {
                    bool locked = portfolioKeep.Add(map.id);
                    if (!locked) portfolioKeep.Remove(map.id);
                    PlayPortfolioSound(locked ? PortfolioSound.Hold : PortfolioSound.Release);
                    dirty = true;
                }, held, map != null);
                PortfolioExpandButton(panel, x + holdWidth + 8, cardY + cardHeight + 10, cardWidth - holdWidth - 8,
                    true, map != null, () => portfolioInspection = slot);
            }
            var error = portfolioErrors.FirstOrDefault(message => message != null);
            if (error != null) Label(panel, error, startX, 650, 1700, 19, OzUi.Muted);
            if (portfolioRoll != null)
                PortfolioButton(panel, "CANCEL DRAW", 24, 743, 240, () => portfolioDrawCancellation?.Cancel());
            else
                PortfolioButton(panel, "SPIN AGAIN", 24, 743, 240, () => StartPortfolioDraw(true),
                    enabled: portfolioKeep.Count < portfolioDraw.Length);
            PortfolioButton(panel, "EDIT SETUP", 278, 743, 211, () =>
            {
                portfolioDrawCancellation?.Cancel();
                EditPortfolioDraw();
            });
            Label(panel, portfolioKeep.Count + " held", 508, 757, 220, 20, OzUi.Muted);
            PortfolioButton(panel, "KEEP FOR LATER", 1148, 743, 292, () => SavePortfolioDraw(false), enabled: portfolioKeep.Count > 0);
            PortfolioButton(panel, "BUILD HELD MAPS IN 3D", 1454, 743, 314, () => SavePortfolioDraw(true), true, portfolioKeep.Count > 0);
        }

        void SetPortfolioMinimapMaximized(bool maximized)
        {
            if (maximized && portfolioSoundSource) portfolioSoundSource.Stop();
            ClosePortfolioOverview();
            portfolioOverviewFailed = false;
            portfolioMinimapMaximized = maximized;
            portfolioZoom = maximized ? new PortfolioMapZoom.State() : null;
            portfolioTerrain = maximized ? new OzPortfolioMinimap.TerrainCache() : null;
            if (!maximized) portfolioExpandedExample = null;
            SetPortfolioLayers(OzPortfolioMinimap.AllLayers);
            dirty = true;
        }

        void PortfolioExpandButton(Transform parent, float x, float y, float width, bool expand,
            bool enabled = true, Action beforeToggle = null, float height = 46)
        {
            var button = PortfolioButton(parent, expand ? "MAXIMIZE" : "RESTORE", x, y, width,
                () => { beforeToggle?.Invoke(); SetPortfolioMinimapMaximized(expand); }, enabled: enabled, height: height);
            var center = new Vector2(25, height / 2);
            var color = enabled ? OzUi.Ink : OzUi.Muted;
            foreach (int side in new[] { -1, 1 })
            {
                var inner = center + new Vector2(2 * side, 2 * side);
                var outer = center + new Vector2(8 * side, 8 * side);
                var tip = expand ? outer : inner;
                float arm = 6 * side * (expand ? -1 : 1);
                Stroke(inner, outer);
                Stroke(tip, tip + new Vector2(arm, 0));
                Stroke(tip, tip + new Vector2(0, arm));
            }

            void Stroke(Vector2 start, Vector2 end)
            {
                var line = Hud.Img(button, "Expansion arrow", color);
                var delta = end - start;
                line.rectTransform.TL(start.x, start.y, delta.magnitude + 1, 2);
                line.rectTransform.pivot = new Vector2(0, .5f);
                line.rectTransform.anchoredPosition = new Vector2(start.x, -start.y);
                line.rectTransform.localRotation = Quaternion.Euler(0, 0, -Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg);
                line.raycastTarget = false;
            }
        }

        void SetPortfolioLayers(int layers)
        {
            portfolioLayers = layers;
            if (portfolioFilteredImage) Destroy(portfolioFilteredImage);
            portfolioFilteredImage = null;
        }

        readonly Dictionary<object, Texture> portfolioHD = new();
        readonly List<object> portfolioHDOrder = new();
        readonly HashSet<object> portfolioHDFailed = new();
        object portfolioBaking;

        void ForgetPortfolioHD(object key)
        {
            portfolioHDOrder.Remove(key);
            portfolioHDFailed.Remove(key);
            if (portfolioHD.Remove(key, out var image)) Destroy(image);
            if (Equals(portfolioBaking, key)) ClosePortfolioOverview();
        }

        bool RestorePortfolioHD(object key,ZMapData grid)
        {
            if (portfolioHD.ContainsKey(key)) return true;
            var texture = OzPortfolioKit.CachedImage(grid);
            if (!texture) return false;
            if (portfolioHDOrder.Count >= 6) ForgetPortfolioHD(portfolioHDOrder[0]);
            portfolioHD.Add(key,texture);
            portfolioHDOrder.Add(key);
            return true;
        }

        Texture PortfolioHD(object key, ZMapData grid)
        {
            if (!grid.aiMap || portfolioHDFailed.Contains(key)) return null;
            if (RestorePortfolioHD(key,grid))
            {
                portfolioHDOrder.Remove(key);
                portfolioHDOrder.Add(key);
                return portfolioHD[key];
            }
            if (portfolioOverviewJob == null && portfolioBaking == null && portfolioBuilder == null && !portfolioMinimapMaximized)
            {
                portfolioBaking = key;
                portfolioOverviewJob = StartCoroutine(PreparePortfolioOverview(grid));
            }
            return null;
        }

        void ClosePortfolioOverview()
        {
            if (portfolioRenderJob != null) StopCoroutine(portfolioRenderJob);
            portfolioRenderJob = null;
            if (portfolioOverviewJob != null) StopCoroutine(portfolioOverviewJob);
            portfolioOverviewJob = null;
            portfolioBaking = null;
            portfolioOverview?.Dispose();
            portfolioOverview = null;
            portfolioOverviewReady = false;
            portfolioOverviewLayers = -1;
            if (portfolioBorderOverlay) Destroy(portfolioBorderOverlay);
            portfolioBorderOverlay = null;
        }

        void FailPortfolioOverview(Exception error)
        {
            Debug.LogWarning("[Maps Portfolio] 3D overview unavailable: " + error);
            if (portfolioBaking != null) portfolioHDFailed.Add(portfolioBaking);
            else portfolioOverviewFailed = true;
            portfolioOverviewJob = null;
            ClosePortfolioOverview();
            PortfolioRefresh();
        }

        IEnumerator PreparePortfolioOverview(ZMapData grid)
        {
            yield return null;
            // The build queue uses the same isolated camera layer.
            while (portfolioBuilder != null) yield return null;
            IEnumerator work = null;
            try
            {
                portfolioOverview = new OzPortfolioKit.Preview(grid, overview: true);
                work = portfolioOverview.Build();
            }
            catch (Exception error) { FailPortfolioOverview(error); }
            if (work == null) yield break;
            using (work as IDisposable)
            {
                while (true)
                {
                    bool more;
                    try { more = work.MoveNext(); UpdatePreviewProgress(); }
                    catch (Exception error) { FailPortfolioOverview(error); yield break; }
                    if (!more) break;
                    yield return work.Current;
                }
            }
            portfolioOverviewJob = null;
            if (portfolioBaking != null)
            {
                portfolioOverview.SetOverviewLayers(OzPortfolioMinimap.AllLayers);
                portfolioRenderJob = StartCoroutine(RenderPortfolioOverview());
                yield break;
            }
            portfolioOverviewReady = true;
            PortfolioRefresh();
        }

        IEnumerator RenderPortfolioOverview()
        {
            // Let the GPU Resident Drawer synchronize visibility before taking the snapshot.
            yield return null;
            yield return null;
            portfolioRenderJob = null;
            try
            {
                portfolioOverview.RenderOverview();
                if (portfolioBaking == null) PortfolioRefresh();
                else
                {
                    var source = portfolioOverview.Texture;
                    OzPortfolioKit.CacheOverview(portfolioOverview.Grid,source);
                    var snapshot = new RenderTexture(source.width, source.height, 0, source.format)
                        { useMipMap = true, filterMode = FilterMode.Trilinear };
                    Graphics.Blit(source, snapshot);
                    if (portfolioHDOrder.Count >= 6) ForgetPortfolioHD(portfolioHDOrder[0]);
                    portfolioHD.Add(portfolioBaking, snapshot);
                    portfolioHDOrder.Add(portfolioBaking);
                    ClosePortfolioOverview();
                    PortfolioRefresh();
                }
            }
            catch (Exception error) { FailPortfolioOverview(error); }
        }

        RectTransform previewProgressFill;
        OzText previewProgressText;

        void ShowPreviewProgress(RectTransform viewport)
        {
            Label(viewport, "Generating 3D preview...", 297, 324, 650, 25, OzUi.Ink);
            previewProgressText = Hud.Label(viewport, "Progress", "", 23, OzUi.Amber).At(1077, 324, OzH.R, false, 110);
            var track = PortfolioMat(viewport, "Preview progress", 297, 374, 780, 16).rectTransform;
            previewProgressFill = Hud.Img(track, "Completed", OzUi.Amber).rectTransform;
            previewProgressFill.Fill();
            UpdatePreviewProgress();
        }

        void UpdatePreviewProgress()
        {
            if (!previewProgressFill) return;
            float fraction = Mathf.Clamp01(portfolioOverview?.ConversionProgress ?? 0);
            previewProgressFill.anchorMax = new Vector2(fraction, 1);
            previewProgressText.Set(Mathf.FloorToInt(fraction * 100) + "%");
        }

        void BuildPortfolioMaximizedMinimap(OzPortfolioMap map)
        {
            var grid = portfolioExpandedExample ?? portfolioTerrain.Grid ?? PortfolioMinimapGrid(map);
            var panel = PortfolioPanel(map?.title ?? "Map Setup / Example", 60, 185, 1800, 805);
            PortfolioMat(panel, "Expanded minimap frame", 18, 54, 1382, 737);
            object key = map?.id ?? (object)grid;
            bool available = grid.aiMap && !portfolioOverviewFailed && !portfolioHDFailed.Contains(key);
            bool cached = available && (portfolioLayers | OzPortfolioMinimap.Borders) == OzPortfolioMinimap.AllLayers && RestorePortfolioHD(key,grid);
            if (!cached && available && !portfolioOverviewReady && portfolioOverviewJob == null)
                portfolioOverviewJob = StartCoroutine(PreparePortfolioOverview(grid));
            int models = portfolioLayers & ~OzPortfolioMinimap.Borders;
            if (portfolioOverviewReady && portfolioOverviewLayers != models)
            {
                try
                {
                    portfolioOverview.SetOverviewLayers(models);
                    if (portfolioRenderJob != null) StopCoroutine(portfolioRenderJob);
                    portfolioRenderJob = StartCoroutine(RenderPortfolioOverview());
                    portfolioOverviewLayers = models;
                }
                catch (Exception error) { FailPortfolioOverview(error); }
            }
            bool rendered = cached || portfolioOverviewReady && portfolioRenderJob == null;
            Label(panel, "Scroll to zoom / Drag to move", 524, 15, 320, 16, OzUi.Ink2);
            PortfolioButton(panel, "Fit map", 855, 6, 124, () => portfolioZoom.Reset(), height: 34);
            if (portfolioOverviewJob != null || portfolioRenderJob != null || portfolioOverviewFailed)
                Label(panel, portfolioOverviewFailed ? "3D terrain unavailable" :
                    portfolioBuilder != null ? "Waiting for build queue" : "Preparing 3D terrain...", 1020, 14, 375, 17, OzUi.Amber);
            Texture texture = cached ? portfolioHD[key] : rendered ? portfolioOverview.Texture : null;
            if (!available)
            {
                if (!portfolioFilteredImage)
                    portfolioFilteredImage = OzPortfolioMinimap.Build(grid, 2560, portfolioLayers, portfolioTerrain);
                texture = portfolioFilteredImage;
            }
            var viewport = Hud.Node("Map viewport", panel).TL(22, 58, 1374, 729);
            viewport.gameObject.AddComponent<RectMask2D>();
            if (available && !rendered) ShowPreviewProgress(viewport);
            var image = DrawPortfolioImage(viewport, texture, 0, 0, 1374, 729);
            var zoom = image ? image.gameObject.AddComponent<PortfolioMapZoom>() : null;
            if (zoom) zoom.Configure(portfolioZoom, viewport);
            if (rendered && (portfolioLayers & OzPortfolioMinimap.Borders) != 0)
            {
                if (!portfolioBorderOverlay) portfolioBorderOverlay = OzPortfolioMinimap.BorderOverlay(grid);
                DrawTerritoryBorders(image, portfolioBorderOverlay);
            }
            if (image) AttachPortfolioProbe(image, grid, portfolioLayers);
            var legend = PortfolioMat(panel, "Map layers", 1416, 54, 366, 737).rectTransform;
            Label(legend, "Map filters", 16, 14, 330, 21, OzUi.Ink);
            Label(legend, $"{grid.planet}  |  {grid.width} x {grid.height}  |  {grid.zones.Count} territories", 16, 47, 334, 16, OzUi.Ink2);
            PortfolioButton(legend, "Show all", 16, 81, 161, () => SetPortfolioLayers(OzPortfolioMinimap.AllLayers), height: 36);
            PortfolioButton(legend, "Hide all", 187, 81, 161, () => SetPortfolioLayers(0), height: 36);
            DrawPortfolioLegend(legend);
            if (zoom)
            {
                var small = DrawPortfolioImage(legend,texture,16,515,332,155);
                if (rendered && (portfolioLayers & OzPortfolioMinimap.Borders) != 0)
                    DrawTerritoryBorders(small, portfolioBorderOverlay);
                small.raycastTarget = true;
                var navigator = small.gameObject.AddComponent<PortfolioMinimapNavigation>();
                zoom.BindNavigator(navigator);
            }
            PortfolioExpandButton(legend, 16, 679, 332, false, height: 40);
        }

        static void ReelLine(Transform parent, string name, float x, float y, float width, float height, Color color)
        {
            var line = Hud.Img(parent, name, color);
            line.rectTransform.TL(x, y, width, height);
            line.raycastTarget = false;
        }

        void SavePortfolioDraw(bool build) => PortfolioAction(() =>
        {
            var saved = portfolioDraw.Where(m => m != null && portfolioKeep.Contains(m.id)).Select(map =>
            {
                var known = OzPortfolioLibrary.Find(map.id);
                if (known != null) return known;
                OzPortfolioLibrary.Save(map);
                return map;
            }).ToArray();
            if (saved.Length == 0) return;
            portfolioActive = saved[0].id;
            if (build) QueuePortfolioMaps(saved);
            else ShowPortfolio();
        });

        void QueuePortfolioMaps(IEnumerable<OzPortfolioMap> maps, bool previewOnly = false)
        {
            var candidates = maps.Where(map => !map.Playable || previewOnly && !PortfolioPreview(map.id)).Distinct().ToArray();
            foreach (var map in candidates)
                if (portfolioJob != map.id && !portfolioBuildQueue.Any(entry => entry.id == map.id)) portfolioBuildQueue.Enqueue(map);
            portfolioJobIds = (portfolioBuilder == null ? Enumerable.Empty<string>() : portfolioJobIds)
                .Concat(candidates.Select(map => map.id)).Distinct().ToArray();
            portfolioQueuePage = 0;
            portfolioStatus = "";
            OpenPortfolioPage(PortfolioPage.Build);
            if (portfolioBuilder == null && portfolioBuildQueue.Count > 0) portfolioBuilder = StartCoroutine(BuildPortfolioMaps());
        }

        IEnumerator BuildPortfolioMaps()
        {
            yield return null;
            while (portfolioBuildQueue.Count > 0)
            {
                var map = portfolioBuildQueue.Dequeue();
                if (OzPortfolioLibrary.Find(map.id) != map) continue;
                bool alreadyPlayable = map.Playable;
                portfolioJob = map.id; portfolioProgress = 0; PortfolioRefresh();
                yield return null;
                OzPortfolioKit.Preview preview = null;
                IEnumerator work = null;
                try
                {
                    if (OzPortfolioLibrary.Find(map.id) == map)
                    {
                        portfolioBuildingView = preview = new OzPortfolioKit.Preview(PortfolioMinimapGrid(map),overview:true);
                        work = preview.Build();
                    }
                }
                catch (Exception error) { PortfolioFailure(error); }
                bool success = work != null;
                while (work != null && OzPortfolioLibrary.Find(map.id) == map)
                {
                    bool next;
                    try { next = work.MoveNext(); }
                    catch (Exception error) { PortfolioFailure(error); success = next = false; }
                    if (!next) break;
                    portfolioProgress = Mathf.RoundToInt(80 * preview.ConversionProgress); PortfolioRefresh();
                    yield return work.Current;
                }
                (work as IDisposable)?.Dispose();
                success &= OzPortfolioLibrary.Find(map.id) == map;
                if (success && !alreadyPlayable)
                {
                    try
                    {
                        map.builtWith = OzPortfolioMap.TerrainVersion;
                        OzPortfolioLibrary.Save(map);
                    }
                    catch (Exception error) { map.builtWith = 0; PortfolioFailure(error); success = false; }
                }
                if (success)
                {
                    portfolioProgress = 85; PortfolioRefresh();
                    yield return null;
                    try
                    {
                        if (OzPortfolioLibrary.Find(map.id) == map)
                        {
                            preview.SetOverviewLayers(OzPortfolioMinimap.AllLayers);
                            preview.RenderOverview();
                            OzPortfolioKit.CacheOverview(preview.Grid,preview.Texture);
                            ForgetPortfolioMinimaps(map.id);
                            OzPortfolioLibrary.SavePreview(map, preview.Capture());
                            preview.HideModels();
                            preview.RenderOverview();
                            OzPortfolioKit.CacheOverview(preview.Grid,preview.Texture,true);
                            ForgetPortfolioPoster(map.id);
                        }
                    }
                    catch (Exception error) { PortfolioFailure(error); }
                }
                preview?.Dispose();
                portfolioBuildingView = null;
                portfolioJob = null; PortfolioRefresh();
            }
            portfolioBuilder = null;
            PortfolioRefresh();
        }

        void BuildPortfolioQueue()
        {
            var panel = PortfolioPanel("Build Queue", 60, 185, 1800, 805);
            int i = 0;
            var maps = portfolioJobIds.Select(OzPortfolioLibrary.Find).Where(map => map != null).ToArray();
            portfolioQueuePage = Mathf.Clamp(portfolioQueuePage, 0, Mathf.Max(0, (maps.Length - 1) / 5));
            Hud.Label(panel, "Maps ready", maps.Count(map => map.Playable) + " of " + maps.Length + " playable", 20, OzUi.Ink2)
                .At(1772, 20, OzH.R, false, 290);
            foreach (var map in maps.Skip(portfolioQueuePage * 5).Take(5))
            {
                int y = 59 + i++ * 129;
                PortfolioMat(panel, "Build card", 24, y, 1752, 119);
                DrawPortfolioImage(panel, PortfolioCandidateImage(map), 38, y + 8, 132, 103);
                Label(panel, map.title, 190, y + 10, 527, 27, OzUi.Ink);
                string status = portfolioJob == map.id ? (portfolioProgress >= 85 ? "GENERATING PREVIEW" : "BUILDING TERRAIN AND OBJECTS") :
                    map.Playable ? "READY TO PLAY" : portfolioBuildQueue.Contains(map) ? "QUEUED" : "MINIMAP ONLY";
                Label(panel, status, 190, y + 51, 550, 20, map.Playable && portfolioJob != map.id ? OzUi.Go : OzUi.Ink2);
                if (portfolioJob == map.id)
                {
                    var track = Hud.Img(panel, "Conversion progress", OzUi.GM500);
                    track.rectTransform.TL(190, y + 88, 610, 7);
                    track.raycastTarget = false;
                    var fill = Hud.Img(track.transform, "Completed progress", OzUi.Amber);
                    fill.rectTransform.TL(0, 0, 610 * portfolioProgress / 100f, 7);
                    fill.raycastTarget = false;
                    Label(panel, portfolioProgress + "%", 746, y + 55, 170, 20, OzUi.Amber);
                }
                PortfolioDefaultButtons(panel, map, y + 37, 894);
                if (map.Playable)
                    PortfolioButton(panel, "EXAMINE", 1559, y + 36, 197, () => StartCoroutine(ObservePortfolio(map)), enabled: portfolioBuilder == null, highlight: true);
            }
            if (maps.Length > 5)
            {
                PortfolioButton(panel, "Previous", 24, 742, 160, () => portfolioQueuePage--, enabled: portfolioQueuePage > 0);
                Label(panel, $"Page {portfolioQueuePage + 1} of {(maps.Length + 4) / 5}", 201, 753, 186, 19, OzUi.Ink2);
                PortfolioButton(panel, "Next", 395, 742, 160, () => portfolioQueuePage++, enabled: (portfolioQueuePage + 1) * 5 < maps.Length);
            }
            Label(panel, "You can return to the portfolio while your maps build.", 931, 753, 805, 20, OzUi.Ink2);
            if (!string.IsNullOrEmpty(portfolioDefaultTab)) BuildPortfolioDialog(OzPortfolioLibrary.Find(portfolioActive));
        }

        RectTransform observerProgressFill;
        OzText observerProgressText;
        bool observerFailed;

        void UpdateObserverProgress()
        {
            if (!observerProgressFill) return;
            float fraction = Mathf.Clamp01(portfolioObserver?.ConversionProgress ?? 0);
            observerProgressFill.anchorMax = new Vector2(fraction,1);
            observerProgressText.Set(Mathf.FloorToInt(fraction*100)+"%");
        }

        IEnumerator ObservePortfolio(OzPortfolioMap map)
        {
            if (portfolioObserver != null || portfolioBuilder != null) yield break;
            observerFailed = false;
            portfolioObserveBack = portfolioPage;
            portfolioActive = map.id;
            OpenPortfolioPage(PortfolioPage.Observe);
            yield return null;
            if (page != Page.Portfolio || portfolioPage != PortfolioPage.Observe) yield break;
            IEnumerator work = null;
            try { portfolioObserver = new OzPortfolioKit.Preview(PortfolioMinimapGrid(map)); work = portfolioObserver.Build(); }
            catch (Exception error) { PortfolioFailure(error); }
            while (work != null && page == Page.Portfolio && portfolioPage == PortfolioPage.Observe)
            {
                bool next;
                try { next = work.MoveNext(); UpdateObserverProgress(); }
                catch (Exception error) { PortfolioFailure(error); break; }
                if (!next)
                {
                    PortfolioAction(() =>
                    {
                        float flags = PlayerPrefs.GetFloat(PortfolioObserverFlagPref, 1);
                        portfolioObserverFlagSize = Array.IndexOf(OzMapReadabilityOptions.FlagSizes, flags) >= 0 ? flags : 1;
                        portfolioObserver.SetFlagSize(portfolioObserverFlagSize);
                        portfolioObserver.Reset();
                        observerBorderMode = OzTerritoryBorders.Mode;
                        StartCoroutine(portfolioObserver.ShowBorders(observerBorderMode));
                        portfolioObserverReady = true;
                    });
                    break;
                }
                yield return work.Current;
            }
            (work as IDisposable)?.Dispose();
            observerFailed = !portfolioObserverReady;
            if (observerFailed) ClosePortfolioObserver();
            PortfolioRefresh();
        }

        void BuildPortfolioObserver()
        {
            var map = OzPortfolioLibrary.Find(portfolioActive);
            var panel = PortfolioPanel(map?.title ?? "Examine Map", 60, 185, 1800, 805);
            PortfolioMat(panel, "Observation viewport", 24, 58, 1376, 664);
            if (portfolioObserverReady && portfolioObserver != null)
            {
                var image = DrawPortfolioImage(panel, portfolioObserver.Texture, 29, 63, 1366, 654);
                if (image)
                {
                    image.raycastTarget = true;
                    image.gameObject.AddComponent<PortfolioCameraInput>().cameraView = portfolioObserver;
                    AttachPortfolioProbe(image, portfolioObserver.Grid, observer: portfolioObserver);
                }
            }
            else if (observerFailed)
                Label(panel,"Unable to prepare the battlefield. Return to the portfolio and try again.",51,339,1280,24,OzUi.Amber);
            else
            {
                Label(panel,"Preparing the battlefield view",322,339,650,25,OzUi.Ink);
                observerProgressText = Hud.Label(panel,"Progress","",23,OzUi.Amber).At(1102,339,OzH.R,false,110);
                var track = PortfolioMat(panel,"Loading progress",322,389,780,16).rectTransform;
                observerProgressFill = Hud.Img(track,"Completed",OzUi.Amber).rectTransform;
                observerProgressFill.Fill();
                UpdateObserverProgress();
            }
            var sidebar = PortfolioMat(panel, "Observer controls", 1422, 58, 354, 664).rectTransform;
            Label(sidebar, "Examine Mode", 20, 19, 315, 25, OzUi.Ink);
            if (map != null)
            {
                Label(sidebar, PortfolioMapMeta(map) + "  |  " + map.grid.zones.Count + " territories", 20, 60, 315, 18, OzUi.Ink2);
                var minimap = DrawPortfolioImage(sidebar, PortfolioCandidateImage(map), 22, 97, 310, 205);
                if (minimap && portfolioObserverReady && portfolioObserver != null)
                {
                    AttachPortfolioProbe(minimap, PortfolioMinimapGrid(map));
                    var frame = Hud.Node("Camera area", minimap.transform).gameObject.AddComponent<PortfolioObserverMinimap>();
                    frame.rectTransform.Fill();
                    frame.raycastTarget = false;
                    frame.CameraView = portfolioObserver;
                    minimap.gameObject.AddComponent<PortfolioMinimapNavigation>().CameraView = portfolioObserver;
                }
            }
            Label(sidebar, "Click or drag on the minimap to move", 20, 313, 314, 17, OzUi.Ink2);
            Label(sidebar, "Left or middle drag to pan", 20, 335, 314, 17, OzUi.Ink2);
            Label(sidebar, "Right drag to rotate and tilt", 20, 357, 314, 17, OzUi.Ink2);
            Label(sidebar, "Mouse wheel to zoom", 20, 379, 314, 17, OzUi.Ink2);

            Label(sidebar, OzMapReadabilityOptions.FlagLabel, 20, 446, 314, 16, OzUi.Ink2);
            for (int i = 0; i < OzMapReadabilityOptions.FlagSizes.Length; i++)
            {
                float size = OzMapReadabilityOptions.FlagSizes[i];
                PortfolioButton(sidebar, OzMapReadabilityOptions.FormatChoice(size) + "x", 20 + i * 64, 469, 57, () =>
                {
                    portfolioObserverFlagSize = size;
                    portfolioObserver.SetFlagSize(size);
                    portfolioObserver.Render();
                    PlayerPrefs.SetFloat(PortfolioObserverFlagPref, size);
                    PlayerPrefs.Save();
                    dirty = true;
                }, enabled: portfolioObserverReady, height: 34, selectedChoice: portfolioObserverFlagSize == size);
            }
            Label(sidebar, OzTerritoryBorders.Label, 20, 519, 314, 16, OzUi.Ink2);
            int[] modes = { OzTerritoryBorders.None, OzTerritoryBorders.Dotted, OzTerritoryBorders.VkDots };
            for (int i = 0; i < modes.Length; i++)
            {
                int mode = modes[i];
                PortfolioButton(sidebar, OzTerritoryBorders.NameOf(mode), 20 + i * 106, 546, 102, () =>
                {
                    observerBorderMode = mode;
                    StartCoroutine(portfolioObserver.ShowBorders(mode));
                    dirty = true;
                }, enabled: portfolioObserverReady, height: 36, selectedChoice: observerBorderMode == mode);
            }
            PortfolioButton(sidebar, "Zoom Out", 20, 605, 100, () => portfolioObserver.Move(0, 0, .14f, Vector2.zero), enabled: portfolioObserverReady, height: 38);
            PortfolioButton(sidebar, "Zoom In", 127, 605, 100, () => portfolioObserver.Move(0, 0, -.14f, Vector2.zero), enabled: portfolioObserverReady, height: 38);
            PortfolioButton(sidebar, "Reset View", 234, 605, 100, () => portfolioObserver.Reset(), enabled: portfolioObserverReady, height: 38);
            PortfolioButton(panel, portfolioObserveBack == PortfolioPage.Build ? "Return to Build Queue" : "Return to Portfolio",
                1490, 740, 284, () => OpenPortfolioPage(portfolioObserveBack), highlight: portfolioObserveBack == PortfolioPage.Build);
        }

        void PortfolioDefaultButtons(Transform panel, OzPortfolioMap map, int y, int x, float width = 206, float gap = 12, float height = 46)
        {
            string[] labels = { "FACTORY TECH", "FORT TURRETS", "STARTING ARMY" };
            bool canEdit = portfolioJob != map.id && !portfolioBuildQueue.Contains(map);
            for (int i = 0; i < labels.Length; i++)
            {
                int choice = i;
                PortfolioButton(panel, labels[i], x + i * (width + gap), y, width, () =>
                {
                    portfolioActive = map.id; portfolioDefaultTab = labels[choice];
                    portfolioDefaultSlot = -1; dirty = true;
                }, enabled: canEdit, height: height);
            }
        }

        void PickPortfolioMapsToImport()
        {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            var paths = WindowsImportPicker.Open("Import maps", "OpenZ-VK map packages (*.ozmap)\0*.ozmap\0", multiple: true);
            if (paths.Length == 0) return;
            int imported = 0, failed = 0;
            string firstError = null;
            foreach (string path in paths)
            {
                try
                {
                    if (!Path.GetExtension(path).Equals(".ozmap", StringComparison.OrdinalIgnoreCase))
                        throw new InvalidDataException("Choose an .ozmap package.");
                    imported += OzPortfolioLibrary.Import(path);
                }
                catch (Exception error) when (error is IOException || error is ArgumentException || error is UnauthorizedAccessException)
                {
                    failed++;
                    firstError ??= Path.GetFileName(path) + ": " + error.Message;
                    Debug.LogWarning("[Maps Portfolio] " + path + ": " + error.Message);
                }
            }
            portfolioStatus = "Imported maps: " + imported;
            if (failed > 0) portfolioStatus += $" | Packages with errors: {failed} | {firstError}";
#else
            portfolioPath = "";
            portfolioImport = true;
#endif
        }

        void DeletePortfolioSelection()
        {
            portfolioDelete = false;
            int deleted = 0, failed = 0;
            foreach (string id in portfolioSelected.ToArray())
            {
                try
                {
                    if (OzPortfolioLibrary.Delete(id)) deleted++;
                    portfolioSelected.Remove(id);
                    portfolioKeep.Remove(id);
                    portfolioJobIds = portfolioJobIds.Where(existing => existing != id).ToArray();
                    ForgetPortfolioPoster(id);
                    ForgetPortfolioMinimaps(id);
                    foreach (bool fixedColors in new[] { false, true })
                        if (skirmishGeneratedMinimaps.Remove((id, fixedColors), out var minimap) && minimap) Destroy(minimap);
                    if (portfolioActive == id)
                    {
                        portfolioActive = null;
                        portfolioRename = false;
                    }
                    if (skirmishPortfolioSelection == id) skirmishPortfolioSelection = null;
                    if (pendingPortfolioSelection == id) pendingPortfolioSelection = null;
                }
                catch (Exception error) when (error is IOException || error is UnauthorizedAccessException)
                {
                    failed++;
                    Debug.LogWarning("[Maps Portfolio] Unable to delete " + id + ": " + error.Message);
                }
            }
            portfolioStatus = deleted == 1 ? "Deleted 1 map." : $"Deleted {deleted} maps.";
            if (failed > 0) portfolioStatus += $" Unable to delete {failed}.";
        }

        void BuildPortfolioDialog(OzPortfolioMap active)
        {
            if (portfolioDelete)
            {
                var panel = PortfolioPanel("Delete Selected Maps", 425, 350, 1070, 330, modal: true);
                int count = portfolioSelected.Count;
                string message = count == 1 ? "Permanently delete the selected map and its local high scores?" :
                    $"Permanently delete {count} selected maps and their local high scores?";
                Hud.Label(panel, "Delete confirmation", message, 22, OzUi.Ink).Body(30, 96, 1005);
                PortfolioButton(panel, "CANCEL", 616, 234, 188, () => portfolioDelete = false);
                PortfolioButton(panel, count == 1 ? "DELETE MAP" : "DELETE MAPS", 818, 234, 216, DeletePortfolioSelection, true);
                return;
            }
            if (portfolioImport || portfolioExport)
            {
                bool import = portfolioImport;
                var panel = PortfolioPanel(import ? "Import Maps" : "Export Selected Maps", 425, 350, 1070, 350, modal: true);
                Input(panel, "Package path", 30, 78, 1005, portfolioPath, text => portfolioPath = text, 400);
                Hud.Label(panel, "Package details", import ? "Paste the path to an .ozmap package to add its minimaps to your collection."
                    : $"{portfolioSelected.Count} maps selected. The package includes their layouts and match defaults.", 21, OzUi.Ink2).Body(30, 145, 1005);
                PortfolioButton(panel, "CANCEL", 616, 252, 188, () => { portfolioImport = portfolioExport = false; dirty = true; });
                PortfolioButton(panel, import ? "IMPORT" : "EXPORT", 818, 252, 216, () => PortfolioAction(() =>
                {
                    if (string.IsNullOrWhiteSpace(portfolioPath)) throw new InvalidDataException("Enter a map package path.");
                    portfolioStatus = import ? "Imported maps: " + OzPortfolioLibrary.Import(portfolioPath.Trim()) :
                        "Exported to " + OzPortfolioLibrary.Export(portfolioSelected, portfolioPath.Trim());
                    portfolioImport = portfolioExport = false;
                }), true);
                return;
            }
            if (active == null || string.IsNullOrEmpty(portfolioDefaultTab)) return;
            var defaults = PortfolioPanel(portfolioDefaultTab, 335, 242, 1250, 562, modal: true);
            Action reset;
            if (portfolioDefaultTab == "FACTORY TECH")
            {
                var original = active.grid.FactoryTech();
                var selected = active.FactoryOverrides;
                Label(defaults, "MAP DEFAULT", 336, 85, 180, 17, OzUi.Muted);
                Label(defaults, "TECH LEVEL", 533, 85, 650, 17, OzUi.Muted);
                TechRow("FORT", 118, original.Fort, selected.Fort, (map, value) => map.fortLevel = value);
                TechRow("ROBOT FACTORIES", 183, original.Robots, selected.Robots, (map, value) => map.robotFactoryLevel = value);
                TechRow("VEHICLE FACTORIES", 248, original.Vehicles, selected.Vehicles, (map, value) => map.vehicleFactoryLevel = value);
                Label(defaults, "Changing tech clears starting units and turrets that no fort or factory can build.",24,342,1190,18,OzUi.Ink2);
                reset = () => SaveDefaults(map => map.vehicleFactoryLevel = map.robotFactoryLevel = map.fortLevel = 0);
            }
            else
            {
                bool fort = portfolioDefaultTab == "FORT TURRETS";
                var production = active.ProductionChoices();
                var red = fort ? active.FortTurretChoices() : active.StartingVehicleChoices();
                var blue = fort ? active.FortTurretChoices(true) : active.StartingVehicleChoices(true);
                var choices = red.Concat(blue).ToArray();
                Label(defaults, fort ? "Choose up to four turrets per fort. Only turrets unlocked by map tech are available." :
                    "Choose up to four squads or vehicles per team. Only units unlocked by map tech are available.",
                    24, 67, 1170, 19, OzUi.Ink2);
                Label(defaults, "RED", 24, 107, 240, 18, OzUi.TeamText(Team.Red));
                Label(defaults, "BLUE", 24, 279, 240, 18, OzUi.TeamText(Team.Blue));
                PortfolioButton(defaults, "COPY RED TO BLUE", 482, 258, 286,
                    () => SaveDefaults(map => Store(map, OzPortfolioMap.AvailableSlots(red.Concat(red).ToArray(),production))), height: 36);
                const int cardWidth = 290;
                for (int i = 0; i < choices.Length; i++)
                {
                    int slot = i;
                    string type = choices[i];
                    var card = PortfolioButton(defaults, UnitName(type), 24 + (i % 4) * (cardWidth + 12), i < 4 ? 134 : 308, cardWidth,
                        () => portfolioDefaultSlot = slot, height: 110, selectedChoice: portfolioDefaultSlot == i);
                    Portrait(card, type, (cardWidth - 66) / 2f, 9, 66);
                }
                reset = () => SaveDefaults(map =>
                {
                    if (fort) map.fortTurretSlots = OzPortfolioMap.AvailableSlots(DuelMissionDefaults.FortTurrets(),production);
                    else map.startingVehicleSlots = DuelMissionDefaults.OutsideUnits();
                });
                if (portfolioDefaultSlot >= 0)
                {
                    int slot = portfolioDefaultSlot;
                    BuildArmyGallery(fort, slot, choices[slot], type => production.Contains(type) && (fort || OzPortfolioMap.StartingArmyTypes.Contains(type)), type => PortfolioAction(() =>
                    {
                        if (string.Equals(choices[slot] ?? "", type, StringComparison.Ordinal))
                        {
                            portfolioDefaultSlot = -1;
                            return;
                        }
                        SaveDefaults(map =>
                        {
                            var updated = (string[])choices.Clone();
                            updated[slot] = type;
                            Store(map, updated);
                        });
                    }), () => { portfolioDefaultSlot = -1; dirty = true; });
                }

                void Store(OzPortfolioMap map, string[] slots)
                {
                    if (fort) map.fortTurretSlots = slots;
                    else map.startingVehicleSlots = slots;
                }
            }
            PortfolioButton(defaults, portfolioDefaultTab == "FACTORY TECH" ? "RESTORE MAP DEFAULTS" : "RESTORE DEFAULTS",
                24, 482, 285, reset);
            PortfolioButton(defaults, "Done", 1010, 482, 210,
                () => { portfolioDefaultSlot = -1; portfolioDefaultTab = null; dirty = true; }, true);

            void TechRow(string name, int y, int original, int selected, Action<OzPortfolioMap, int> apply)
            {
                Label(defaults, name, 24, y + 13, 290, 20, OzUi.Ink);
                Label(defaults, original == 0 ? "NOT ON MAP" : TechLabel(original), 336, y + 13, 180, 20, OzUi.Ink2);
                for (int level = 1; level <= 6; level++)
                {
                    int value = level;
                    PortfolioButton(defaults, TechLabel(level), 533 + (level - 1) * 109, y, 100,
                        () => SaveDefaults(map => apply(map, value)), level == (selected == 0 ? original : selected), original != 0);
                }
            }

            void SaveDefaults(Action<OzPortfolioMap> apply)
            {
                var saved = active.CopyForDefaults();
                apply(saved);
                if (portfolioDefaultTab == "FACTORY TECH" && saved.FactoryOverrides != active.FactoryOverrides)
                    saved.ApplyDeploymentTech();
                OzPortfolioLibrary.Save(saved);
                portfolioDefaultSlot = -1;
                ForgetPortfolioPoster(saved.id);
                OzPortfolioLibrary.InvalidatePreview(saved);
                ForgetPortfolioHD(saved.id);
                ForgetPortfolioMinimaps(saved.id);
                if (roomTechMap == saved.id) roomTechMap = null;
                ClearMapCards();
            }
        }

        Texture2D PortfolioCandidateImage(OzPortfolioMap entry, bool detailed = false)
        {
            if (entry == null) return null;
            var key = (entry.id, detailed);
            if (portfolioMinimaps.TryGetValue(key, out var texture))
                portfolioMinimapOrder.Remove(key);
            else
            {
                if (portfolioMinimapOrder.Count(candidate => candidate.Detailed == detailed) >= (detailed ? 5 : 24))
                {
                    var oldest = portfolioMinimapOrder.First(candidate => candidate.Detailed == detailed);
                    Destroy(portfolioMinimaps[oldest]);
                    portfolioMinimapOrder.Remove(oldest);
                    portfolioMinimaps.Remove(oldest);
                }
                var grid = PortfolioMinimapGrid(entry);
                texture = OzPortfolioKit.CachedImage(grid,detailed ? ".jpg" : ".small.jpg");
                portfolioMinimaps[key] = texture = texture ? texture : OzPortfolioMinimap.Build(grid,detailed ? 2048 : 1080);
            }
            portfolioMinimapOrder.Add(key);
            return texture;
        }

        static ZMapData PortfolioMinimapGrid(OzPortfolioMap entry) => OzPortfolioKit.PreviewGrid(entry);

        void ForgetPortfolioMinimaps(string id)
        {
            foreach (bool detailed in new[] { false, true })
            {
                var key = (id, detailed);
                portfolioMinimapOrder.Remove(key);
                if (portfolioMinimaps.Remove(key, out var image) && image) Destroy(image);
            }
        }

        RawImage DrawPortfolioHD(Transform parent, OzPortfolioMap map, float x, float y, float w, float h)
        {
            var grid = PortfolioMinimapGrid(map);
            var texture = PortfolioHD(map.id, grid);
            if (!grid.aiMap || portfolioHDFailed.Contains(map.id)) texture = PortfolioCandidateImage(map);
            if (!texture)
            {
                Label(parent, "Preparing 3D terrain...", x, y + h / 2, w, 18, OzUi.Amber);
                return null;
            }
            var display = DrawPortfolioImage(parent, texture, x, y, w, h);
            AttachPortfolioProbe(display, grid);
            return display;
        }

        void DrawPortfolioMinimap(Transform parent, OzPortfolioMap map, float x, float y, float w, float h)
        {
            DrawPortfolioHD(parent, map, x, y, w, h);
        }

        void AttachPortfolioProbe(RawImage display, ZMapData grid, int layers = OzPortfolioMinimap.AllLayers, OzPortfolioKit.Preview observer = null)
        {
            if (!display) return;
            var tooltip = Hud.Img(root, "Minimap tooltip", PortfolioWell);
            tooltip.raycastTarget = false;
            tooltip.gameObject.SetActive(false);
            var caption = Hud.Label(tooltip.transform, "Map item", "", 19, OzUi.Ink,0,OzStyle.Plain)
                .At(10, 21, OzH.L, true, 360);
            SharpenReplayLabel(caption);
            caption.graphic.raycastTarget = false;
            display.raycastTarget = true;
            display.gameObject.AddComponent<PortfolioMapProbe>().Configure(grid, display.rectTransform, tooltip.rectTransform, caption, layers, observer);
        }

        void DrawPortfolioLegend(Transform parent)
        {
            string[] names = { "Forts", "Flags", "Factories", "Radar", "Repair centers", "Vehicles", "Cannons", "Squads", "Supplies", "Bridges", "Rocks", "Territory borders" };
            var tip = PortfolioLegendTip(parent, 6, 37, 354);
            for (int i = 0; i < names.Length; i++)
            {
                int bit = 1 << i;
                bool visible = (portfolioLayers & bit) != 0;
                float top = 124 + i * 32;
                var toggle = PortfolioButton(parent, "", 16, top, 332, () => SetPortfolioLayers(portfolioLayers ^ bit),
                    height: 30, selectedChoice: visible);
                toggle.name = names[i];
                AddLobbyTip(toggle, tip.Caption, bit == OzPortfolioMinimap.Borders ? "Dashes separate territories." :
                    PortfolioMarkerHelp((OzPortfolioMinimap.Marker)i), tip.Popup);
                Hud.Label(toggle, "Layer", names[i], 16, visible ? OzUi.Ink : OzUi.Muted).At(12, 15, OzH.L, true, 260);
                Hud.Label(toggle, "State", visible ? "On" : "Off", 14, visible ? OzUi.Ink : OzUi.Muted).At(282, 15, OzH.L, true, 38);
            }
        }

        static void DrawTerritoryBorders(RawImage image, Texture2D borders)
        {
            var overlay = Hud.Node("Territory borders", image.transform).gameObject.AddComponent<RawImage>();
            overlay.rectTransform.Fill();
            overlay.raycastTarget = false;
            overlay.texture = borders;
        }

        static RawImage DrawPortfolioImage(Transform parent, Texture texture, float x, float y, float w, float h)
        {
            if (!texture) return null;
            var plot = Hud.Node("Map picture", parent).gameObject.AddComponent<RawImage>();
            plot.texture = texture;
            plot.raycastTarget = false;
            FitPortfolioImage(plot, x, y, w, h);
            return plot;
        }

        static void FitPortfolioImage(RawImage plot, float x, float y, float w, float h)
        {
            var texture = plot.texture;
            float scale = Mathf.Min(w / texture.width, h / texture.height);
            plot.rectTransform.TL(x + (w - texture.width * scale) / 2, y + (h - texture.height * scale) / 2, texture.width * scale, texture.height * scale);
        }

        void PortfolioAction(Action action)
        {
            try { action(); }
            catch (Exception error) { PortfolioFailure(error); }
            PortfolioRefresh();
        }

        void PortfolioFailure(Exception error)
        {
            Debug.LogException(error);
            portfolioStatus = error.Message;
            PortfolioRefresh();
        }
    }

    internal sealed class PortfolioStarGraphic : MaskableGraphic
    {
        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            var rect = rectTransform.rect;
            mesh.AddVert(rect.center, color, Vector2.zero);
            for (int i = 0; i < 10; i++)
            {
                float angle = Mathf.PI * (.5f - i / 5f), size = (i % 2 == 0 ? .50f : .22f) * rect.width;
                mesh.AddVert(rect.center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * size, color, Vector2.zero);
                mesh.AddTriangle(0, i + 1, (i + 1) % 10 + 1);
            }
        }
    }

    internal sealed class PortfolioReelMotion : MonoBehaviour
    {
        readonly RawImage[] cards = new RawImage[2];
        Texture2D[] frames;
        Vector2 viewport;
        float started, offset, padding;

        internal void StartReel(Texture2D[] textures, int slot, float startedAt, float inset)
        {
            frames = textures;
            started = startedAt;
            offset = slot * 2.71f;
            viewport = ((RectTransform)transform).rect.size;
            padding = inset;
            for (int i = 0; i < cards.Length; i++)
            {
                var card = Hud.Node("Rolling minimap", transform).gameObject.AddComponent<RawImage>();
                card.raycastTarget = false;
                card.rectTransform.TL(0, 0, 0, 0);
                cards[i] = card;
            }
            Update();
        }

        void Update()
        {
            float time = Mathf.Max(0, Time.unscaledTime - started);
            float phase = time * 5 + offset, travel = (phase - Mathf.Floor(phase)) * viewport.y;
            int frame = Mathf.FloorToInt(phase);
            for (int i = 0; i < cards.Length; i++)
            {
                var card = cards[i];
                var texture = frames[(frame + i) % frames.Length];
                if (card.texture != texture)
                {
                    card.texture = texture;
                    float scale = Mathf.Min((viewport.x - 2 * padding) / texture.width, (viewport.y - 2 * padding) / texture.height);
                    card.rectTransform.sizeDelta = new Vector2(texture.width * scale, texture.height * scale);
                }
                var inset = (viewport - card.rectTransform.sizeDelta) * .5f;
                card.rectTransform.anchoredPosition = new Vector2(inset.x, travel - i * viewport.y - inset.y);
            }
        }
    }

    internal sealed class PortfolioReelLanding : MonoBehaviour
    {
        RectTransform tile;
        Vector2 resting;
        float started;
        internal void Launch(RectTransform target, float startedAt)
        {
            tile = target; resting = tile.anchoredPosition; started = startedAt;
            Update();
        }
        void Update()
        {
            float t = Mathf.Clamp01((Time.unscaledTime - started) / .24f);
            tile.anchoredPosition = resting + Vector2.up * (14 * (1 - t) * (1 - t) * Mathf.Cos(t * Mathf.PI * 2));
            if (t >= 1) enabled = false;
        }
    }

    internal sealed class PortfolioReelShade : MaskableGraphic
    {
        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            var rect = rectTransform.rect;
            for (int i = 0; i < 4; i++)
            {
                float y = Mathf.Lerp(rect.yMin, rect.yMax, i == 1 ? .23f : i == 2 ? .77f : i / 3f);
                var dark = new Color32(12, 13, 9, (byte)(i == 0 || i == 3 ? 202 : 0));
                mesh.AddVert(new Vector2(rect.xMin, y), dark, Vector2.zero);
                mesh.AddVert(new Vector2(rect.xMax, y), dark, Vector2.zero);
                if (i == 0) continue;
                int v = 2 * i;
                mesh.AddTriangle(v - 2, v, v + 1);
                mesh.AddTriangle(v - 2, v + 1, v - 1);
            }
        }
    }

    internal sealed class PortfolioCameraInput : MonoBehaviour, IDragHandler, IScrollHandler
    {
        internal OzPortfolioKit.Preview cameraView;
        public void OnDrag(PointerEventData e)
        {
            if (e.button == PointerEventData.InputButton.Right) cameraView?.Move(e.delta.x * .25f, e.delta.y * .25f, 0, Vector2.zero);
            else cameraView?.Move(0, 0, 0, -e.delta * .3f);
        }
        public void OnScroll(PointerEventData e) => cameraView?.Move(0, 0, -e.scrollDelta.y * .06f, Vector2.zero);
    }

    internal sealed class PortfolioMinimapNavigation : MonoBehaviour, IPointerDownHandler, IDragHandler
    {
        internal OzPortfolioKit.Preview CameraView;
        internal Action<Vector2> Navigate;
        RectTransform outline;

        internal void ShowArea(Rect area)
        {
            if (!outline)
            {
                outline = Hud.Node("Visible map area",transform);
                Hud.Border(outline,Color.black,4);
                Hud.Border(outline,OzUi.Amber,2);
                foreach (var graphic in outline.GetComponentsInChildren<Graphic>()) graphic.raycastTarget = false;
            }
            outline.anchorMin = area.min;
            outline.anchorMax = area.max;
            outline.offsetMin = outline.offsetMax = Vector2.zero;
        }

        public void OnPointerDown(PointerEventData e) => MoveCamera(e);
        public void OnDrag(PointerEventData e) => MoveCamera(e);

        void MoveCamera(PointerEventData e)
        {
            var area = (RectTransform)transform;
            if (e.button != PointerEventData.InputButton.Left ||
                !RectTransformUtility.ScreenPointToLocalPointInRectangle(area, e.position, e.pressEventCamera, out var point) ||
                !area.rect.Contains(point)) return;
            var uv = Rect.PointToNormalized(area.rect, point);
            if (Navigate != null) Navigate(uv);
            else CameraView.CenterOn(uv);
        }
    }

    internal sealed class PortfolioObserverMinimap : MaskableGraphic
    {
        static readonly Vector2[] Corners = { Vector2.zero, Vector2.right, Vector2.one, Vector2.up };
        readonly List<Vector2> footprint = new(8);
        readonly List<Vector2> clipped = new(8);
        internal OzPortfolioKit.Preview CameraView;
        int revision = -1;

        void LateUpdate()
        {
            if (CameraView == null || revision == CameraView.ViewRevision) return;
            revision = CameraView.ViewRevision;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            if (CameraView == null) return;
            footprint.Clear();
            foreach (var corner in Corners) footprint.Add(CameraView.MapPointAt(corner));
            Clip(Vector2.right, 0);
            Clip(Vector2.left, -1);
            Clip(Vector2.up, 0);
            Clip(Vector2.down, -1);
            if (footprint.Count < 3) return;
            DrawOutline(OzUi.GM950, 3.5f);
            DrawOutline(OzUi.AmberHi, 1.8f);

            void Clip(Vector2 inward, float edge)
            {
                if (footprint.Count == 0) return;
                clipped.Clear();
                var previous = footprint[footprint.Count - 1];
                float last = Vector2.Dot(previous, inward) - edge;
                foreach (var next in footprint)
                {
                    float distance = Vector2.Dot(next, inward) - edge;
                    if ((distance >= 0) != (last >= 0))
                        clipped.Add(Vector2.Lerp(previous, next, last / (last - distance)));
                    if (distance >= 0) clipped.Add(next);
                    previous = next;
                    last = distance;
                }
                footprint.Clear();
                footprint.AddRange(clipped);
            }

            void DrawOutline(Color32 tint, float width)
            {
                var rect = rectTransform.rect;
                for (int i = 0; i < footprint.Count; i++)
                {
                    var a = Rect.NormalizedToPoint(rect, footprint[i]);
                    var b = Rect.NormalizedToPoint(rect, footprint[(i + 1) % footprint.Count]);
                    var delta = b - a;
                    if (delta.sqrMagnitude < .01f) continue;
                    var normal = Vector2.Perpendicular(delta.normalized) * (width * .5f);
                    int start = mesh.currentVertCount;
                    mesh.AddVert(a - normal, tint, Vector2.zero);
                    mesh.AddVert(a + normal, tint, Vector2.zero);
                    mesh.AddVert(b + normal, tint, Vector2.zero);
                    mesh.AddVert(b - normal, tint, Vector2.zero);
                    mesh.AddTriangle(start, start + 1, start + 2);
                    mesh.AddTriangle(start, start + 2, start + 3);
                }
            }
        }
    }

    internal sealed class PortfolioMapZoom : MonoBehaviour, IScrollHandler, IDragHandler
    {
        internal sealed class State
        {
            internal float Scale = 1;
            internal Vector2 Offset;
            internal void Reset() { Scale = 1; Offset = Vector2.zero; }
        }

        State state;
        RectTransform viewport, content;
        PortfolioMinimapNavigation navigator;

        internal void BindNavigator(PortfolioMinimapNavigation control)
        {
            navigator = control;
            navigator.Navigate = uv =>
            {
                if (state.Scale <= 1) state.Scale = 2;
                state.Offset = Vector2.Scale(Vector2.one*.5f-uv,content.sizeDelta*state.Scale);
                Apply();
            };
            Apply();
        }

        internal void Configure(State state, RectTransform viewport)
        {
            this.state = state;
            this.viewport = viewport;
            content = (RectTransform)transform;
            content.anchorMin = content.anchorMax = content.pivot = new Vector2(.5f, .5f);
            Apply();
        }

        void Apply()
        {
            var limit = Vector2.Max(Vector2.zero, (content.sizeDelta * state.Scale - viewport.rect.size) * .5f);
            state.Offset = Vector2.Max(-limit, Vector2.Min(limit, state.Offset));
            content.anchoredPosition = state.Offset;
            content.localScale = Vector3.one * state.Scale;
            if (navigator)
            {
                var size = content.sizeDelta * state.Scale;
                var span = Vector2.Min(Vector2.one,viewport.rect.size / size);
                navigator.ShowArea(new Rect((Vector2.one-span)*.5f-state.Offset/size,span));
            }
        }

        public void OnScroll(PointerEventData e)
        {
            if (e.scrollDelta.y == 0 || !RectTransformUtility.ScreenPointToLocalPointInRectangle(
                viewport, e.position, e.enterEventCamera, out var point)) return;
            var cursor = point - viewport.rect.center;
            float next = Mathf.Clamp(state.Scale * (e.scrollDelta.y > 0 ? 1.25f : .8f), 1, 5);
            state.Offset = cursor + (state.Offset - cursor) * (next / state.Scale);
            state.Scale = next;
            Apply();
            GetComponent<PortfolioMapProbe>()?.OnPointerMove(e);
        }

        public void OnDrag(PointerEventData e)
        {
            if (e.button != PointerEventData.InputButton.Left ||
                !RectTransformUtility.ScreenPointToLocalPointInRectangle(viewport, e.position, e.pressEventCamera, out var now) ||
                !RectTransformUtility.ScreenPointToLocalPointInRectangle(viewport, e.position - e.delta, e.pressEventCamera, out var previous)) return;
            state.Offset += now - previous;
            Apply();
            GetComponent<PortfolioMapProbe>()?.OnPointerExit(e);
        }
    }

    internal sealed class PortfolioMapProbe : MonoBehaviour, IPointerEnterHandler, IPointerMoveHandler, IPointerExitHandler
    {
        ZMapData grid;
        OzPortfolioMinimap.Site[] sites;
        RectTransform area;
        RectTransform tooltip;
        OzText caption;
        OzPortfolioKit.Preview observer;
        internal void Configure(ZMapData grid, RectTransform area, RectTransform tooltip, OzText caption, int layers, OzPortfolioKit.Preview observer)
        {
            this.grid = grid; this.area = area; this.tooltip = tooltip; this.caption = caption;
            this.observer = observer;
            sites = observer == null ? OzPortfolioMinimap.Sites(grid).Where(site => OzPortfolioMinimap.Visible(layers, site.Kind)).ToArray()
                : Array.Empty<OzPortfolioMinimap.Site>();
        }
        public void OnPointerEnter(PointerEventData e) => OnPointerMove(e);
        public void OnPointerMove(PointerEventData e)
        {
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(area, e.position, e.enterEventCamera, out var p)) return;
            var rect = area.rect;
            var tile = new Vector2((p.x - rect.xMin) / rect.width * grid.width, (rect.yMax - p.y) / rect.height * grid.height);
            ZMapData.Obj item = observer?.PickItem(Rect.PointToNormalized(rect, p));
            float best = float.MaxValue;
            foreach (var site in sites)
            {
                var delta = new Vector2(site.X, site.Y) - tile;
                if (site.Kind == OzPortfolioMinimap.Marker.Bridge)
                {
                    float halfSpan = (5 + site.Item.extra_links) * .5f;
                    if (site.Item.oid == 6) delta.y = Mathf.Max(0, Mathf.Abs(delta.y) - halfSpan);
                    else delta.x = Mathf.Max(0, Mathf.Abs(delta.x) - halfSpan);
                }
                float distance = delta.sqrMagnitude;
                float radius = site.Kind == OzPortfolioMinimap.Marker.Bridge ? 1.15f : Mathf.Max(.85f, site.Size * .6f);
                if (distance > radius * radius || distance >= best) continue;
                best = distance;
                item = site.Item;
            }
            if (item == null) { tooltip.gameObject.SetActive(false); return; }
            string owner = Enum.TryParse(item.owner, true, out Team team) && team != Team.Neutral ? team + " " :
                (item.ot == 3 || item.ot == 4 ? "Unclaimed " : "");
            string name = item.kind == "map_item:flag" ? "Territory flag" :
                item.kind == "map_item:rock" ? "Rock" :
                item.kind == "map_item:grenades" ? "Grenade crate" :
                item.kind == "map_item:rockets" ? "Rocket crate" :
                item.Type.StartsWith("fort_", StringComparison.Ordinal) ? "Fort" :
                item.Type.StartsWith("bridge_", StringComparison.Ordinal) ? (item.health_percent == 0 ? "Destroyed bridge" : "Bridge") :
                UnitInfo.Name(item.Type);
            if (item.ot == 2 && (item.Type.EndsWith("_factory", StringComparison.Ordinal) || item.Type.StartsWith("fort_", StringComparison.Ordinal)))
                name += "  |  Tech " + (item.blevel + 1);
            var canvas = (RectTransform)tooltip.parent;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(canvas, e.position, e.enterEventCamera, out p)) return;
            const float width = 380, height = 42, offset = 16;
            rect = canvas.rect;
            float left = p.x - rect.xMin, top = rect.yMax - p.y;
            float x = left + width + offset <= rect.width ? left + offset : left - width - offset;
            float y = top + height + offset <= rect.height ? top + offset : top - height - offset;
            tooltip.TL(Mathf.Clamp(x, 0, Mathf.Max(0, rect.width - width)), Mathf.Clamp(y, 0, Mathf.Max(0, rect.height - height)), width, height);
            caption.Set(owner + name);
            tooltip.SetAsLastSibling();
            tooltip.gameObject.SetActive(true);
        }
        public void OnPointerExit(PointerEventData e) { if (tooltip) tooltip.gameObject.SetActive(false); }
    }
}

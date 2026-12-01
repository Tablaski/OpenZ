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
        readonly OzPortfolioGenerator.Settings portfolioSettings = new OzPortfolioGenerator.Settings();
        readonly Dictionary<string, Texture2D> portfolioPosters = new Dictionary<string, Texture2D>();
        readonly HashSet<string> portfolioSelected = new HashSet<string>();
        readonly HashSet<string> portfolioKeep = new HashSet<string>();
        readonly Queue<OzPortfolioMap> portfolioBuildQueue = new Queue<OzPortfolioMap>();
        readonly OzPortfolioMap[] portfolioDraw = new OzPortfolioMap[5];
        readonly OzText[] portfolioReels = new OzText[5];
        readonly string[] portfolioErrors = new string[5];
        PortfolioPage portfolioPage, portfolioObserveBack;
        OzPortfolioKit.Preview portfolioObserver;
        Coroutine portfolioBuilder, portfolioRoll;
        string portfolioActive, portfolioStatus = "", portfolioPath = "", portfolioName = "";
        string portfolioJob, portfolioDefaultTab;
        string[] portfolioJobIds = Array.Empty<string>();
        int portfolioIndex, portfolioTab, portfolioInspection;
        bool portfolioSelectMode, portfolioShowPreview, portfolioRename, portfolioImport, portfolioExport;
        int portfolioProgress;
        float portfolioRollStart;

        internal void ShowPortfolio() => OpenPortfolioPage(PortfolioPage.Library);

        void OpenPortfolioPage(PortfolioPage next)
        {
            if (next != PortfolioPage.Observe) ClosePortfolioObserver();
            portfolioPage = next;
            page = Page.Portfolio;
            ReleaseLobbyFlyby();
            dirty = true;
        }

        void ClosePortfolioObserver()
        {
            portfolioObserver?.Dispose();
            portfolioObserver = null;
        }

        Texture2D PortfolioPreview(string id)
        {
            if (!portfolioPosters.TryGetValue(id, out var preview))
                portfolioPosters[id] = preview = OzPortfolioLibrary.LoadPreview(id);
            return preview;
        }

        void PortfolioRefresh()
        {
            if (page == Page.Portfolio) dirty = true;
        }

        void BuildPortfolio()
        {
            Button(root, "MAPS PORTFOLIO", 60, 110, 266, ShowPortfolio, portfolioPage == PortfolioPage.Library);
            var stage = portfolioPage == PortfolioPage.Library ? "" : portfolioPage == PortfolioPage.Setup ?
                "MAP SETUP" : portfolioPage == PortfolioPage.Draw ? "DRAW MAPS" : portfolioPage == PortfolioPage.Build ?
                "BUILD 3D" : "OBSERVE MAP";
            if (stage.Length > 0) Label(root, stage, 350, 123, 480, 23, OzUi.Ink);
            Button(root, "MAIN MENU", 1620, 110, 240, () => { ClosePortfolioObserver(); CloseOverlay(); });
            switch (portfolioPage)
            {
                case PortfolioPage.Library: BuildPortfolioLibrary(); break;
                case PortfolioPage.Setup: BuildPortfolioSetup(); break;
                case PortfolioPage.Draw: BuildPortfolioDraw(); break;
                case PortfolioPage.Build: BuildPortfolioQueue(); break;
                case PortfolioPage.Observe: BuildPortfolioObserver(); break;
            }
            if (!string.IsNullOrEmpty(portfolioStatus))
                Label(root, portfolioStatus, 60, 1024, 1760, 18, OzUi.Amber);
        }

        void BuildPortfolioLibrary()
        {
            var list = Panel("SAVED MAPS", 60, 185, 720, 812);
            var details = Panel("SELECTED MAP", 800, 185, 1060, 812);
            var maps = OzPortfolioLibrary.Entries.OrderByDescending(m => m.favorite).ThenBy(m => m.title, StringComparer.OrdinalIgnoreCase).ToArray();
            var active = maps.FirstOrDefault(m => m.id == portfolioActive) ?? maps.FirstOrDefault();
            portfolioActive = active?.id;
            Button(list, "CREATE MAPS", 24, 54, 194, () => OpenPortfolioPage(PortfolioPage.Setup), true);
            Button(list, "IMPORT MAPS", 230, 54, 194, () => { portfolioPath = ""; portfolioImport = true; dirty = true; });
            Button(list, portfolioSelectMode ? "DONE SELECTING" : "SELECT MAPS", 436, 54, 251,
                () => { portfolioSelectMode = !portfolioSelectMode; portfolioSelected.Clear(); dirty = true; });
            if (portfolioRoll != null) Button(list, "RESUME DRAW", 24, 106, 194, () => OpenPortfolioPage(PortfolioPage.Draw));
            const int perPage = 7;
            portfolioIndex = Mathf.Clamp(portfolioIndex, 0, Mathf.Max(0, (maps.Length - 1) / perPage));
            int row = 0;
            foreach (var map in maps.Skip(portfolioIndex * perPage).Take(perPage))
            {
                int y = 161 + row++ * 78;
                bool selected = portfolioSelectMode ? portfolioSelected.Contains(map.id) : active?.id == map.id;
                Button(list, map.title, 102, y, 501, () =>
                {
                    if (portfolioSelectMode && !portfolioSelected.Add(map.id)) portfolioSelected.Remove(map.id);
                    portfolioActive = map.id; portfolioRename = false; portfolioShowPreview = map.Playable; dirty = true;
                }, selected, height: 66);
                DrawPortfolioImage(list, GeneratedSkirmishMinimap(map.id, true), 23, y, 70, 65);
                PortfolioStar(list, map, 615, y);
                Label(list, map.Playable ? "READY TO PLAY" : "MINIMAP ONLY", 108, y + 51, 365, 15, OzUi.Muted);
            }
            if (maps.Length == 0) Label(list, "Create or import a map to start your collection.", 24, 220, 670, 24, OzUi.Muted);
            Button(list, "PREVIOUS", 24, 718, 160, () => { portfolioIndex--; dirty = true; }, enabled: portfolioIndex > 0);
            Button(list, "NEXT", 524, 718, 162, () => { portfolioIndex++; dirty = true; }, enabled: (portfolioIndex + 1) * perPage < maps.Length);
            if (portfolioSelectMode)
                Label(list, portfolioSelected.Count + " selected", 240, 727, 245, 20, OzUi.Muted);
            if (active == null) return;

            if (portfolioRename)
            {
                Input(details, "Map name", 24, 56, 605, portfolioName, name => portfolioName = name, 48);
                Button(details, "SAVE NAME", 668, 53, 180, () => PortfolioAction(() =>
                {
                    var clean = portfolioName.Trim();
                    if (clean.Length == 0 || clean.Any(char.IsControl)) throw new InvalidDataException("Enter a map name.");
                    active.title = clean; OzPortfolioLibrary.Save(active); portfolioRename = false;
                }));
                Button(details, "CANCEL", 858, 53, 170, () => { portfolioRename = false; dirty = true; });
            }
            else
            {
                Label(details, active.title, 24, 57, 744, 32, OzUi.Ink);
                Button(details, "RENAME", 849, 54, 180, () => { portfolioName = active.title; portfolioRename = true; dirty = true; });
            }
            var show3d = portfolioShowPreview && active.Playable && PortfolioPreview(active.id);
            if (show3d) DrawPortfolioImage(details, PortfolioPreview(active.id), 24, 114, 1004, 380);
            else DrawPortfolioMinimap(details, active, 24, 113, 1004, 380);
            int controlsY = 548;
            Button(details, show3d ? "SHOW MINIMAP" : "SHOW 3D PREVIEW", 24, controlsY, 212, () =>
                { portfolioShowPreview = !portfolioShowPreview; dirty = true; }, enabled: active.Playable && PortfolioPreview(active.id));
            Button(details, "OBSERVE MAP", 247, controlsY, 194, () => StartCoroutine(ObservePortfolio(active)), enabled: active.Playable && portfolioBuilder == null);
            if (portfolioSelectMode)
                Button(details, "EXPORT SELECTED", 454, controlsY, 248,
                    () => { portfolioPath = Path.Combine(Application.persistentDataPath, "OpenZ-VK-Maps.ozmap"); portfolioExport = true; dirty = true; },
                    enabled: portfolioSelected.Count > 0);
            PortfolioDefaultButtons(details, active, 604);

            Label(details, $"Matches played: {active.matches}", 26, 676, 234, 21, OzUi.Ink);
            Label(details, "Solo high scores", 26, 709, 234, 19, OzUi.Muted);
            for (int i = 0; i < 3; i++)
                Label(details, new[] { "Easy", "Normal", "Hard" }[i] + ": " +
                    (active.scores[i] == 0 ? "-" : active.scores[i].ToString()), 265 + 200 * i, 710, 190, 19, OzUi.Muted);
            var buildable = portfolioSelectMode ? maps.Where(map => !map.Playable && portfolioSelected.Contains(map.id)).ToArray() : new[] { active };
            if (active.Playable && !portfolioSelectMode)
                Button(details, "PLAY IN SKIRMISH", 747, 653, 278, () =>
                {
                    pendingPortfolioSelection = active.id;
                    ShowSkirmish();
                }, true);
            else
                Button(details, portfolioSelectMode ? "BUILD SELECTED IN 3D" : "BUILD 3D", 746, 653, 280,
                    () => QueuePortfolioMaps(buildable), true, buildable.Length > 0);
            BuildPortfolioDialog(active);
        }

        void PortfolioStar(Transform parent, OzPortfolioMap map, float x, float y)
        {
            var control = Button(parent, "", x, y, 67, () => PortfolioAction(() =>
            {
                map.favorite = !map.favorite; OzPortfolioLibrary.Save(map);
            }), height: 60);
            var art = Hud.Node(map.favorite ? "Remove favorite" : "Add favorite", control).gameObject.AddComponent<PortfolioStarGraphic>();
            art.color = map.favorite ? OzUi.Amber : OzUi.Muted;
            art.raycastTarget = false;
            art.rectTransform.TL(20, 15, 27, 27);
        }

        void BuildPortfolioSetup()
        {
            var settings = portfolioSettings;
            var panel = Panel("GENERATION SETTINGS", 60, 185, 1800, 805);
            Button(panel, "BASIC", 24, 52, 200, () => { settings.advanced = false; dirty = true; }, !settings.advanced);
            Button(panel, "ADVANCED", 235, 52, 200, () => { settings.advanced = true; dirty = true; }, settings.advanced);
            if (settings.advanced)
                for (int i = 0; i < 5; i++)
                {
                    int tab = i;
                    Button(panel, new[] { "MAP", "TERRAIN", "ROCKS AND RELIEF", "EQUIPMENT", "BUILDINGS" }[i],
                        24 + i * 237, 110, 224, () => { portfolioTab = tab; dirty = true; }, portfolioTab == i);
                }
            int y = 174;
            void Row(string title, string labels, int active, Action<int> save, bool multi = false)
            {
                Label(panel, title, 26, y + 10, 340, 23, OzUi.Ink);
                var options = labels.Split('|');
                int width = Math.Min(222, 1300 / options.Length);
                for (int i = 0; i < options.Length; i++)
                {
                    int option = i;
                    Button(panel, options[i], 384 + i * (width + 9), y, width, () =>
                    {
                        save(multi ? active ^ (1 << option) : option); dirty = true;
                    }, multi ? (active & 1 << i) != 0 : active == i, height: 43);
                }
                y += 54;
            }
            if (!settings.advanced || portfolioTab == 0)
            {
                Row("Planet", "Random|Desert|Volcanic|Arctic|Jungle|City", settings.planet + 1, i => settings.planet = i - 1);
                Row("Map size", "Small|Medium|Large|Extra Large", settings.size, i => settings.size = i);
                Row("Map shape", "Mixed|Square|Wide|Tall", settings.shape, i => settings.shape = i);
                Row("Fort distance", "Mixed|Close|Medium|Far|Opposite Corners", settings.forts, i => settings.forts = i);
                Row("Territory density", "Few|Standard|Many", settings.sectors, i => settings.sectors = i);
                Row("Strategic axes", "Central|Flags|Crossing|Flanks|Distributed", settings.axes, i => settings.axes = i, true);
                Row("Bridges", "Auto|None|Intact|Some Destroyed|All Destroyed", settings.bridges, i => settings.bridges = i);
                if (settings.advanced)
                {
                    Row("Opening objectives", "Early Flag|Equipment Race|Breach|Bridge Repair", settings.openings, i => settings.openings = i, true);
                    Row("Territory variety", "Regular|Mixed|Patchwork", settings.territoryVariety, i => settings.territoryVariety = i);
                }
            }
            else if (portfolioTab == 1)
            {
                Row("Wet terrain", "Auto|Low|Medium|High", settings.wet + 1, i => settings.wet = i - 1);
                Row("Wet terrain patterns", "Pools|Main Channel|Side Branches", settings.wetPatterns, i => settings.wetPatterns = i, true);
                Row("Roads", "Auto|Sparse|Standard|Dense", settings.roads + 1, i => settings.roads = i - 1);
                Row("Vehicle route", "Mixed|Direct|Detour", settings.route, i => settings.route = i);
                Row("Central space", "Auto|Compact|Medium|Wide", settings.center + 1, i => settings.center = i - 1);
                if (settings.planet == 1) Label(panel, "Infantry-only objectives are unavailable on Volcanic maps.", 26, y, 1100, 23, OzUi.Muted);
                else Row("Infantry-only objectives", "Auto|Off|Low|Medium|High", settings.infantry + 1, i => settings.infantry = i - 1);
            }
            else if (portfolioTab == 2)
            {
                Row("Destroyable rocks", "Auto|None|Low|Medium|High|Very High", settings.rocks + 1, i => settings.rocks = i - 1);
                Row("Permanent obstacles", "Auto|Low|Medium|High", settings.cliffs + 1, i => settings.cliffs = i - 1);
                Row("Rock formations", "Belts|Chokepoints|Ringed Objectives", settings.formations, i => settings.formations = i, true);
                Row("Passage width", "Narrow|Standard|Wide", settings.passage, i => settings.passage = i);
                Row("Rock gates", "Auto|Off|Single Breach|Staged Breach", settings.gates, i => settings.gates = i);
            }
            else if (portfolioTab == 3)
            {
                Row("Collectible guns", "Auto|None|Few|Standard|Many", settings.guns + 1, i => settings.guns = i - 1);
                Row("Collectible tanks", "Auto|None|Few|Standard|Many", settings.vehicles + 1, i => settings.vehicles = i - 1);
                Row(settings.planet == 4 ? "Car parks" : "Vehicle depots", "Auto|None|Few|Many|Car Park Focus", settings.depots + 1, i => settings.depots = i - 1);
                Row("Grenade supplies", "Auto|Few|Standard|Many", settings.grenades + 1, i => settings.grenades = i - 1);
            }
            else
            {
                Row("Radars", "One per Side|Add Neutral Pair", settings.radars, i => settings.radars = i);
                Row("Repair centers", "Auto|None|One per Side|Several per Side", settings.repairs + 1, i => settings.repairs = i - 1);
                Row("Factory density", "Auto|Few|Standard|Many", settings.factories + 1, i => settings.factories = i - 1);
                Row("Infrastructure placement", "Rear Sites|Contested Sites", settings.infrastructure, i => settings.infrastructure = i, true);
            }
            Label(panel, settings.advanced ? "Unchecked groups use a random mix." : "Other generation settings are randomized.", 24, 738, 1040, 22, OzUi.Muted);
            Button(panel, "GENERATE 5 MAPS", 1468, 731, 300, BeginPortfolioDraw, true, portfolioRoll == null, height: 53);
        }

        void BeginPortfolioDraw()
        {
            Array.Clear(portfolioDraw, 0, portfolioDraw.Length);
            Array.Clear(portfolioErrors, 0, portfolioErrors.Length);
            portfolioKeep.Clear(); portfolioInspection = 0;
            portfolioRollStart = Time.unscaledTime;
            portfolioStatus = "";
            OpenPortfolioPage(PortfolioPage.Draw);
            portfolioRoll = StartCoroutine(DrawPortfolioBatch(Guid.NewGuid().ToString("N"), portfolioSettings.Copy()));
        }

        IEnumerator DrawPortfolioBatch(string seed, OzPortfolioGenerator.Settings settings)
        {
            for (int i = 0; i < portfolioDraw.Length; i++)
            {
                string candidate = seed + "-" + (i + 1).ToString();
                var task = Task.Run(() => OzPortfolioGenerator.Generate(candidate, settings, CancellationToken.None));
                while (!task.IsCompleted)
                {
                    if (page == Page.Portfolio && portfolioPage == PortfolioPage.Draw && portfolioReels[i] != null)
                    {
                        var reel = portfolioReels[i];
                        reel.Set(new[] { "DESERT", "VOLCANIC", "ARCTIC", "JUNGLE", "CITY" }[(int)((Time.unscaledTime - portfolioRollStart) * 7) % 5]);
                    }
                    yield return null;
                }
                if (task.Status == TaskStatus.RanToCompletion) portfolioDraw[i] = task.Result;
                else portfolioErrors[i] = task.Exception?.GetBaseException().Message ?? "Generation interrupted.";
                PortfolioRefresh();
            }
            portfolioRoll = null;
            PortfolioRefresh();
        }

        void BuildPortfolioDraw()
        {
            var panel = Panel("CHOOSE WHAT TO KEEP", 60, 185, 1800, 805);
            for (int i = 0; i < portfolioDraw.Length; i++)
            {
                int slot = i, x = 25 + i * 352;
                var map = portfolioDraw[i];
                Button(panel, map?.title ?? (portfolioErrors[i] == null ? "" : "NO VALID MAP"),
                    x, 63, 326, () => { portfolioInspection = slot; dirty = true; }, i == portfolioInspection, map != null, height: 174);
                portfolioReels[i] = null;
                if (map != null)
                {
                    DrawPortfolioImage(panel, PortfolioCandidateImage(map), x + 24, 70, 276, 111);
                    Button(panel, portfolioKeep.Contains(map.id) ? "SELECTED" : "KEEP THIS MAP", x, 244, 326,
                        () => { if (!portfolioKeep.Add(map.id)) portfolioKeep.Remove(map.id); dirty = true; }, portfolioKeep.Contains(map.id));
                }
                else if (portfolioErrors[i] == null)
                    portfolioReels[i] = Hud.Label(panel, "Generating", 28, OzUi.Muted).At(x + 24, 117, width: 280);
            }
            var inspected = portfolioDraw[portfolioInspection];
            if (inspected != null)
            {
                DrawPortfolioMinimap(panel, inspected, 25, 300, 1270, 383);
                Label(panel, inspected.title, 1320, 341, 435, 29, OzUi.Ink);
                Label(panel, $"{inspected.grid.width} x {inspected.grid.height} tiles", 1320, 392, 435, 23, OzUi.Muted);
                Label(panel, $"{inspected.grid.zones.Count} territories", 1320, 427, 435, 23, OzUi.Muted);
            }
            else if (portfolioErrors[portfolioInspection] != null)
                Label(panel, portfolioErrors[portfolioInspection], 30, 351, 1500, 22, OzUi.Amber);
            Button(panel, "DRAW AGAIN", 24, 743, 240, BeginPortfolioDraw, enabled: portfolioRoll == null);
            Button(panel, "KEEP FOR LATER", 1148, 743, 292, () => SavePortfolioDraw(false), enabled: portfolioKeep.Count > 0);
            Button(panel, "BUILD SELECTED IN 3D", 1454, 743, 314, () => SavePortfolioDraw(true), true, portfolioKeep.Count > 0);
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

        void QueuePortfolioMaps(IEnumerable<OzPortfolioMap> maps)
        {
            var candidates = maps.Where(map => !map.Playable).Distinct().ToArray();
            foreach (var map in candidates)
                if (portfolioJob != map.id && !portfolioBuildQueue.Any(entry => entry.id == map.id)) portfolioBuildQueue.Enqueue(map);
            portfolioJobIds = candidates.Select(map => map.id).ToArray();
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
                portfolioJob = map.id; portfolioProgress = 0; PortfolioRefresh();
                yield return null;
                OzPortfolioKit.Preview preview = null;
                IEnumerator work = null;
                try { preview = new OzPortfolioKit.Preview(map.MatchGrid()); work = preview.Build(); }
                catch (Exception error) { PortfolioFailure(error); }
                bool success = work != null;
                while (work != null)
                {
                    bool next;
                    try { next = work.MoveNext(); }
                    catch (Exception error) { PortfolioFailure(error); success = next = false; }
                    if (!next) break;
                    portfolioProgress = Mathf.Min(70, portfolioProgress + 8); PortfolioRefresh();
                    yield return work.Current;
                }
                (work as IDisposable)?.Dispose();
                if (success)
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
                        OzPortfolioLibrary.SavePreview(map, preview.Capture());
                        if (portfolioPosters.Remove(map.id, out var previous) && previous) Destroy(previous);
                    }
                    catch (Exception error) { PortfolioFailure(error); }
                }
                preview?.Dispose();
                portfolioJob = null; PortfolioRefresh();
            }
            portfolioBuilder = null;
            PortfolioRefresh();
        }

        void BuildPortfolioQueue()
        {
            var panel = Panel("BUILD QUEUE", 60, 185, 1800, 805);
            int i = 0;
            foreach (var map in portfolioJobIds.Select(OzPortfolioLibrary.Find).Where(map => map != null).Take(5))
            {
                int y = 67 + i++ * 135;
                DrawPortfolioImage(panel, GeneratedSkirmishMinimap(map.id, true), 24, y, 130, 105);
                Label(panel, map.title, 176, y + 8, 420, 26, OzUi.Ink);
                string status = portfolioJob == map.id ? (portfolioProgress >= 85 ? "GENERATING PREVIEW" : "BUILDING V5 TERRAIN AND OBJECTS") :
                    map.Playable ? "READY TO PLAY" : portfolioBuildQueue.Contains(map) ? "QUEUED" : "MINIMAP ONLY";
                Label(panel, status, 176, y + 55, 550, 20, OzUi.Muted);
                if (portfolioJob == map.id) Label(panel, portfolioProgress + "%", 746, y + 55, 170, 20, OzUi.Amber);
                PortfolioDefaultButtons(panel, map, y + 13, 894);
                if (map.Playable)
                    Button(panel, "OBSERVE", 1559, y + 15, 197, () => StartCoroutine(ObservePortfolio(map)), enabled: portfolioBuilder == null);
            }
            if (!string.IsNullOrEmpty(portfolioDefaultTab)) BuildPortfolioDialog(OzPortfolioLibrary.Find(portfolioActive));
        }

        IEnumerator ObservePortfolio(OzPortfolioMap map)
        {
            if (portfolioObserver != null || portfolioBuilder != null) yield break;
            portfolioObserveBack = portfolioPage;
            portfolioActive = map.id;
            OpenPortfolioPage(PortfolioPage.Observe);
            yield return null;
            IEnumerator work = null;
            try { portfolioObserver = new OzPortfolioKit.Preview(map.MatchGrid()); work = portfolioObserver.Build(); }
            catch (Exception error) { PortfolioFailure(error); }
            while (work != null && page == Page.Portfolio && portfolioPage == PortfolioPage.Observe)
            {
                bool next;
                try { next = work.MoveNext(); }
                catch (Exception error) { PortfolioFailure(error); break; }
                if (!next) { PortfolioAction(portfolioObserver.Render); break; }
                yield return work.Current;
            }
            (work as IDisposable)?.Dispose();
            PortfolioRefresh();
        }

        void BuildPortfolioObserver()
        {
            var panel = Panel("OBSERVE MAP", 60, 185, 1800, 805);
            if (portfolioObserver != null)
            {
                var image = DrawPortfolioImage(panel, portfolioObserver.Texture, 24, 52, 1740, 624);
                if (image)
                {
                    image.raycastTarget = true;
                    image.gameObject.AddComponent<PortfolioCameraInput>().cameraView = portfolioObserver;
                }
            }
            Label(panel, "Drag to pan. Right-drag to orbit. Scroll to zoom.", 24, 704, 900, 20, OzUi.Muted);
            Button(panel, "RETURN", 1490, 715, 274, () => OpenPortfolioPage(portfolioObserveBack));
        }

        void PortfolioDefaultButtons(Transform panel, OzPortfolioMap map, int y, int x = 24)
        {
            string[] labels = { "FACTORY TECH", "FORT TURRETS", "STARTING VEHICLES" };
            for (int i = 0; i < labels.Length; i++)
            {
                int choice = i;
                Button(panel, labels[i], x + i * 218, y, 206, () =>
                {
                    portfolioActive = map.id; portfolioDefaultTab = labels[choice]; dirty = true;
                }, height: 43);
            }
        }

        void BuildPortfolioDialog(OzPortfolioMap active)
        {
            if (portfolioImport || portfolioExport)
            {
                bool import = portfolioImport;
                var panel = Panel(import ? "IMPORT MAPS" : "EXPORT SELECTED MAPS", 425, 350, 1070, 350);
                Input(panel, "Package path", 30, 78, 1005, portfolioPath, text => portfolioPath = text, 400);
                Button(panel, "CANCEL", 616, 252, 188, () => { portfolioImport = portfolioExport = false; dirty = true; });
                Button(panel, import ? "IMPORT" : "EXPORT", 818, 252, 216, () => PortfolioAction(() =>
                {
                    if (string.IsNullOrWhiteSpace(portfolioPath)) throw new InvalidDataException("Enter a map package path.");
                    portfolioStatus = import ? "Imported maps: " + OzPortfolioLibrary.Import(portfolioPath.Trim()) :
                        "Exported to " + OzPortfolioLibrary.Export(portfolioSelected, portfolioPath.Trim());
                    portfolioImport = portfolioExport = false;
                }), true);
                return;
            }
            if (active == null || string.IsNullOrEmpty(portfolioDefaultTab)) return;
            var defaults = Panel(portfolioDefaultTab, 335, 268, 1250, 510);
            if (portfolioDefaultTab == "FACTORY TECH")
            {
                Choices(122, new[] { "MAP DEFAULT", "1", "2", "3", "4", "5", "6" },
                    new[] { "", "jeep", "light", "medium", "heavy", "missile_launcher", "heavy" }, active.factoryLevel,
                    option => active.factoryLevel = option);
            }
            else if (portfolioDefaultTab == "STARTING VEHICLES")
                Choices(122, new[] { "MAP DEFAULT", "NONE", "JEEP", "LIGHT TANK" }, new[] { "", "", "jeep", "light" },
                    active.vehicleChoice, option => active.vehicleChoice = option);
            else
                for (int i = 0; i < 4; i++)
                {
                    int mount = i;
                    Label(defaults, new[] { "FRONT LEFT", "FRONT RIGHT", "REAR LEFT", "REAR RIGHT" }[i], 24, 113 + 85 * i, 200, 17, OzUi.Muted);
                    Choices(96 + 85 * i, new[] { "MAP DEFAULT", "NONE", "GATLING", "GUN", "HOWITZER", "MISSILE" },
                        new[] { "", "", "gatling", "gun", "howitzer", "missile_cannon" }, active.fortTurrets[i],
                        option => active.fortTurrets[mount] = option);
                }
            Button(defaults, "DONE", 1010, 448, 210, () => { portfolioDefaultTab = null; dirty = true; });

            void Choices(int y, string[] captions, string[] types, int selected, Action<int> save)
            {
                for (int i = 0; i < captions.Length; i++)
                {
                    int option = i;
                    var tile = Button(defaults, captions[i], 225 + i * 139, y, 132,
                        () => PortfolioAction(() => { save(option); OzPortfolioLibrary.Save(active); }), selected == i, height: 74);
                    if (!string.IsNullOrEmpty(types[i])) Portrait(tile, types[i], 44, 3, 43);
                }
            }
        }

        Texture2D PortfolioCandidateImage(OzPortfolioMap entry)
        {
            var key = (entry.id, true);
            if (!skirmishGeneratedMinimaps.TryGetValue(key, out var texture))
            {
                var settings = Resources.Load<TextAsset>("OpenZ/default_settings");
                var world = ZWorld.Create(settings.text, JsonUtility.ToJson(entry.grid), 1);
                skirmishGeneratedMinimaps[key] = texture = OzLevelInfo.Bake(world, entry.id, includeUnits: true, fixedTeamColors: true);
            }
            return texture;
        }

        void DrawPortfolioMinimap(Transform parent, OzPortfolioMap map, float x, float y, float w, float h)
        {
            var display = DrawPortfolioImage(parent, PortfolioCandidateImage(map), x, y, w, h);
            if (!display) return;
            var tooltip = Hud.Label(parent, "", 18, OzUi.Ink).At(x, y + h + 18, width: w);
            display.raycastTarget = true;
            display.gameObject.AddComponent<PortfolioMapProbe>().Configure(map, display.rectTransform, tooltip);
            Label(parent, "Forts  |  Flags  |  Factories  |  Radar  |  Repair  |  Units and neutral pickups", x, y + h, w, 15, OzUi.Muted);
        }

        static RawImage DrawPortfolioImage(Transform parent, Texture texture, float x, float y, float w, float h)
        {
            if (!texture) return null;
            float scale = Mathf.Min(w / texture.width, h / texture.height);
            var plot = Hud.Node("Map picture", parent).gameObject.AddComponent<RawImage>();
            plot.texture = texture;
            plot.raycastTarget = false;
            plot.rectTransform.TL(x + (w - texture.width * scale) / 2, y + (h - texture.height * scale) / 2, texture.width * scale, texture.height * scale);
            return plot;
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

    internal sealed class PortfolioMapProbe : MonoBehaviour, IPointerMoveHandler, IPointerExitHandler
    {
        OzPortfolioMap map;
        RectTransform area;
        OzText tooltip;
        internal void Configure(OzPortfolioMap map, RectTransform area, OzText tooltip)
        { this.map = map; this.area = area; this.tooltip = tooltip; }
        public void OnPointerMove(PointerEventData e)
        {
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(area, e.position, e.enterEventCamera, out var p)) return;
            var rect = area.rect;
            var tile = new Vector2((p.x - rect.xMin) / rect.width * map.grid.width, (rect.yMax - p.y) / rect.height * map.grid.height);
            var item = map.grid.objects.Where(o => o.kind != "map_item:rock")
                .OrderBy(o => Distance(o, tile)).FirstOrDefault();
            tooltip.Set(item != null && Distance(item, tile) < 10 ?
                (item.owner == "neutral" && (item.ot == 3 || item.ot == 4) ? "UNCLAIMED " : "") + UnitInfo.Name(item.Type) : "");
        }
        public void OnPointerExit(PointerEventData e) => tooltip.Set("");
        static float Distance(ZMapData.Obj item, Vector2 p)
        {
            float n = item.Type.StartsWith("fort_", StringComparison.Ordinal) ? 5 : item.ot == 2 ? 2 : 1;
            return (new Vector2(item.x + n, item.y + n) - p).sqrMagnitude;
        }
    }
}

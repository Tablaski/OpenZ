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
        readonly List<string> portfolioPosterOrder = new();
        readonly Dictionary<(string Id, bool Detailed), Texture2D> portfolioMinimaps = new();
        readonly List<(string Id, bool Detailed)> portfolioMinimapOrder = new();
        readonly Dictionary<OzPortfolioMinimap.Marker, Texture2D> portfolioLegendIcons = new();
        readonly HashSet<string> portfolioSelected = new HashSet<string>();
        readonly HashSet<string> portfolioKeep = new HashSet<string>();
        readonly Queue<OzPortfolioMap> portfolioBuildQueue = new Queue<OzPortfolioMap>();
        readonly OzPortfolioMap[] portfolioDraw = new OzPortfolioMap[5];
        readonly float[] portfolioLandedAt = new float[5];
        Texture2D[] portfolioReelFrames;
        readonly Dictionary<(string, int), Texture2D> portfolioExamples = new Dictionary<(string, int), Texture2D>();
        readonly string[] portfolioErrors = new string[5];
        PortfolioPage portfolioPage, portfolioObserveBack;
        OzPortfolioKit.Preview portfolioObserver, portfolioBuildingView;
        Coroutine portfolioBuilder, portfolioRoll;
        string portfolioActive, portfolioStatus = "", portfolioPath = "", portfolioName = "";
        string portfolioJob, portfolioDefaultTab;
        string[] portfolioJobIds = Array.Empty<string>();
        int portfolioIndex, portfolioTab, portfolioInspection, portfolioQueuePage;
        bool portfolioSelectMode, portfolioShowPreview, portfolioRename, portfolioImport, portfolioExport, portfolioMinimapMaximized, portfolioObserverReady;
        int portfolioProgress;
        float portfolioRollStart;

        internal void ShowPortfolio() => OpenPortfolioPage(PortfolioPage.Library);

        void OpenPortfolioPage(PortfolioPage next)
        {
            if (next != PortfolioPage.Observe) ClosePortfolioObserver();
            portfolioMinimapMaximized = false;
            portfolioPage = next;
            page = Page.Portfolio;
            ReleaseLobbyFlyby();
            dirty = true;
        }

        void ClosePortfolioObserver()
        {
            portfolioObserver?.Dispose();
            portfolioObserver = null;
            portfolioObserverReady = false;
        }

        void HandlePortfolioBack()
        {
            if (portfolioMinimapMaximized) SetPortfolioMinimapMaximized(false);
            else if (portfolioImport || portfolioExport || portfolioRename || portfolioDefaultTab != null)
            {
                portfolioImport = portfolioExport = portfolioRename = false;
                portfolioDefaultTab = null;
                dirty = true;
            }
            else LeavePortfolio();
        }

        void LeavePortfolio()
        {
            ClosePortfolioObserver();
            CloseOverlay();
        }

        void ReleasePortfolioViews()
        {
            ClosePortfolioObserver();
            portfolioBuildingView?.Dispose();
            portfolioBuildingView = null;
            foreach (var texture in portfolioPosters.Values.Concat(portfolioExamples.Values)
                .Concat(portfolioMinimaps.Values).Concat(portfolioLegendIcons.Values))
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
            PortfolioButton(root, portfolioPage == PortfolioPage.Library ? "Maps Portfolio" : "Back to Portfolio", 60, 111, 240,
                ShowPortfolio, portfolioPage == PortfolioPage.Library);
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
            PortfolioButton(root, "Main Menu", 1620, 111, 240, LeavePortfolio);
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
            Label(rect, title, 24, 17, width - 48, 25, OzUi.Ink);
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
            bool primary = false, bool enabled = true, float height = 46)
        {
            bool selected = primary && (title.Length == 0 || title == "HELD");
            var border = Hud.Img(parent, title, selected ? OzForkOptions.Accent : primary ? (Color)OzUi.Amber : PortfolioBorder);
            border.raycastTarget = true;
            var rect = border.rectTransform.TL(x, y, width, height);
            var face = Hud.Img(rect, "Button face", selected ? new Color32(64, 53, 48, 255) :
                primary ? new Color32(217, 168, 92, 255) : new Color32(44, 49, 40, 255));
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
            var list = PortfolioPanel("Saved Maps", 60, 185, 670, 812);
            var details = PortfolioPanel("Selected Map", 752, 185, 1108, 812);
            var maps = OzPortfolioLibrary.Entries.OrderByDescending(m => m.favorite).ThenBy(m => m.title, StringComparer.OrdinalIgnoreCase).ToArray();
            var active = maps.FirstOrDefault(m => m.id == portfolioActive) ?? maps.FirstOrDefault();
            portfolioActive = active?.id;
            PortfolioButton(list, "Create Maps", 454, 60, 192, () => OpenPortfolioPage(PortfolioPage.Setup), true);
            PortfolioButton(list, "Import Maps", 24, 60, 182, () => { portfolioPath = ""; portfolioImport = true; dirty = true; });
            PortfolioButton(list, portfolioSelectMode ? "Done Selecting" : "Select Maps", 217, 60, 221,
                () => { portfolioSelectMode = !portfolioSelectMode; portfolioSelected.Clear(); dirty = true; });
            if (portfolioRoll != null || portfolioDraw.Any(map => map != null && OzPortfolioLibrary.Find(map.id) == null))
                PortfolioButton(list, "RESUME DRAW", 24, 106, 194, () => OpenPortfolioPage(PortfolioPage.Draw));
            if (portfolioBuilder != null)
                PortfolioButton(list, "VIEW BUILD QUEUE", 230, 106, 212, () => OpenPortfolioPage(PortfolioPage.Build));
            const int perPage = 7;
            portfolioIndex = Mathf.Clamp(portfolioIndex, 0, Mathf.Max(0, (maps.Length - 1) / perPage));
            int row = 0;
            foreach (var map in maps.Skip(portfolioIndex * perPage).Take(perPage))
            {
                int y = 161 + row++ * 78;
                bool selected = portfolioSelectMode ? portfolioSelected.Contains(map.id) : active?.id == map.id;
                PortfolioButton(list, "", 24, y, 622, () =>
                {
                    if (portfolioSelectMode && !portfolioSelected.Add(map.id)) portfolioSelected.Remove(map.id);
                    portfolioActive = map.id; portfolioRename = false; portfolioShowPreview = map.Playable; dirty = true;
                }, selected, height: 66);
                PortfolioMat(list, "Thumbnail well", 31, y + 5, 76, 56);
                DrawPortfolioImage(list, PortfolioCandidateImage(map), 34, y + 7, 70, 52);
                PortfolioStar(list, map, 576, y + 3);
                Label(list, map.title, 124, y + 7, 320, 24, OzUi.Ink);
                Label(list, PortfolioMapMeta(map) + "  |  " + map.matches + (map.matches == 1 ? " match" : " matches"), 124, y + 36, 342, 16, OzUi.Ink2);
                Label(list, map.Playable ? "Ready to Play" : "Minimap Only", 440, y + 22, 126, 16, map.Playable ? OzUi.Go : OzUi.Ink2);
            }
            if (maps.Length == 0)
            {
                Label(list, "Your saved maps will appear here", 26, 169, 594, 25, OzUi.Ink);
                Hud.Label(list, "Getting started", "Draw five candidates to start your collection, or import an .ozmap package.", 20, OzUi.Ink2)
                    .Body(26, 206, 570);
                DrawPortfolioImage(details, PortfolioExample("Draw", 1), 24, 68, 1058, 615);
                Label(details, "Example minimap", 24, 716, 1058, 20, OzUi.Muted);
                BuildPortfolioDialog(null);
                return;
            }
            PortfolioButton(list, "PREVIOUS", 24, 718, 160, () => { portfolioIndex--; dirty = true; }, enabled: portfolioIndex > 0);
            PortfolioButton(list, "NEXT", 484, 718, 162, () => { portfolioIndex++; dirty = true; }, enabled: (portfolioIndex + 1) * perPage < maps.Length);
            if (portfolioSelectMode)
                Label(list, portfolioSelected.Count + " selected", 240, 727, 245, 20, OzUi.Muted);
            if (active == null) return;

            if (portfolioRename)
            {
                Input(details, "Map name", 24, 56, 605, portfolioName, name => portfolioName = name, 48);
                PortfolioButton(details, "SAVE NAME", 668, 53, 180, () => PortfolioAction(() =>
                {
                    var clean = portfolioName.Trim();
                    if (clean.Length == 0 || clean.Any(char.IsControl)) throw new InvalidDataException("Enter a map name.");
                    active.title = clean; OzPortfolioLibrary.Save(active); portfolioRename = false;
                }));
                PortfolioButton(details, "CANCEL", 858, 53, 170, () => { portfolioRename = false; dirty = true; });
            }
            else
            {
                Label(details, active.title, 24, 57, 750, 32, OzUi.Ink);
                Label(details, $"{PortfolioMapMeta(active)}  |  {active.grid.width} x {active.grid.height} tiles  |  {active.grid.zones.Count} territories", 25, 95, 750, 17, OzUi.Ink2);
                PortfolioButton(details, "RENAME", 849, 54, 180, () => { portfolioName = active.title; portfolioRename = true; dirty = true; });
            }
            var show3d = portfolioShowPreview && active.Playable && PortfolioPreview(active.id);
            PortfolioMat(details, "Map frame", 24, 124, 1060, 367);
            if (show3d) DrawPortfolioImage(details, PortfolioPreview(active.id), 30, 128, 1048, 359);
            else DrawPortfolioMinimap(details, active, 34, 128, 1040, 359);
            int controlsY = 548;
            PortfolioButton(details, show3d ? "SHOW MINIMAP" : "SHOW 3D PREVIEW", 24, controlsY, 212, () =>
            {
                if (!PortfolioPreview(active.id)) { QueuePortfolioMaps(new[] { active }, previewOnly: true); return; }
                portfolioShowPreview = !portfolioShowPreview; dirty = true;
            }, enabled: active.Playable);
            PortfolioButton(details, "OBSERVE MAP", 247, controlsY, 194, () => StartCoroutine(ObservePortfolio(active)), enabled: active.Playable && portfolioBuilder == null);
            if (portfolioSelectMode)
                PortfolioButton(details, "EXPORT SELECTED", 454, controlsY, 248,
                    () => { portfolioPath = Path.Combine(Application.persistentDataPath, "OpenZ-VK-Maps.ozmap"); portfolioExport = true; dirty = true; },
                    enabled: portfolioSelected.Count > 0);
            if (!show3d) PortfolioButton(details, "<->  Maximize", 862, controlsY, 222, () => SetPortfolioMinimapMaximized(true));
            PortfolioDefaultButtons(details, active, 604);

            ReelLine(details, "Map stats divider", 26, 664, 1056, 1, PortfolioBorder);
            Label(details, $"Matches played: {active.matches}", 26, 680, 234, 21, OzUi.Ink);
            Label(details, "Solo high scores", 26, 724, 234, 19, OzUi.Ink2);
            for (int i = 0; i < 3; i++)
                Label(details, new[] { "Easy", "Normal", "Hard" }[i] + ": " +
                    (active.scores[i] == 0 ? "-" : active.scores[i].ToString()), 265 + 170 * i, 724, 156, 19, OzUi.Ink2);
            var buildable = portfolioSelectMode ? maps.Where(map => !map.Playable && portfolioSelected.Contains(map.id)).ToArray() : new[] { active };
            if (active.Playable && !portfolioSelectMode)
                PortfolioButton(details, "Play in Skirmish", 806, 752, 278, () =>
                {
                    pendingPortfolioSelection = active.id;
                    ShowSkirmish();
                }, true);
            else
                PortfolioButton(details, portfolioSelectMode ? "Build Selected in 3D" : "Build 3D", 804, 752, 280,
                    () => QueuePortfolioMaps(buildable), true, buildable.Length > 0);
            BuildPortfolioDialog(active);
        }

        static string PortfolioMapMeta(OzPortfolioMap map) => char.ToUpperInvariant(map.grid.planet[0]) + map.grid.planet.Substring(1);

        void PortfolioStar(Transform parent, OzPortfolioMap map, float x, float y)
        {
            var control = PortfolioButton(parent, "", x, y, 67, () => PortfolioAction(() =>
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
            var panel = PortfolioPanel("GENERATION SETTINGS", 60, 185, 1800, 805);
            PortfolioButton(panel, "BASIC", 24, 52, 200, () => { settings.advanced = false; dirty = true; }, !settings.advanced);
            PortfolioButton(panel, "ADVANCED", 235, 52, 200, () => { settings.advanced = true; dirty = true; }, settings.advanced);
            Label(panel, "2 players", 1250, 64, 250, 22, OzUi.Muted);
            if (settings.advanced)
                for (int i = 0; i < 5; i++)
                {
                    int tab = i;
                    PortfolioButton(panel, new[] { "MAP", "TERRAIN", "ROCKS AND RELIEF", "EQUIPMENT", "BUILDINGS" }[i],
                        24 + i * 237, 110, 224, () => { portfolioTab = tab; dirty = true; }, portfolioTab == i);
                }
            var help = PortfolioMat(panel, "Setting details", 1245, 170, 522, 538).rectTransform;
            var helpTitle = Label(help, "Settings guide", 14, 17, 494, 25, OzUi.Ink);
            var helpBody = Hud.Label(help, "Effect of the selected setting", "Point to a setting to see how it changes a map.", 20, OzUi.Muted).Body(14, 455, 494);
            var example = DrawPortfolioImage(help, PortfolioExample("Draw", Math.Max(0, settings.planet)), 13, 61, 494, 355);
            Label(help, "Example map. Layout varies with the seed.", 14, 429, 494, 16, OzUi.Muted);
            int y = 174;
            void Row(string title, string labels, int active, Action<OzPortfolioGenerator.Settings, int> save, bool multi = false)
            {
                Label(panel, title, 26, y + 10, 340, 23, OzUi.Ink);
                ReelLine(panel, title + " divider", 26, y + 48, 1170, 1, PortfolioBorder);
                var options = labels.Split('|');
                var helpText = PortfolioSettingHelp(title);
                void ShowHelp(string option)
                {
                    helpTitle.Set(title + " / " + option);
                    helpBody.Set(helpText);
                    int index = Array.IndexOf(options, option);
                    var sample = new OzPortfolioGenerator.Settings { advanced = true, planet = settings.planet, rocks = 2 };
                    save(sample, multi ? 1 << index : index);
                    example.texture = PortfolioExample(title, index, sample);
                    FitPortfolioImage(example, 13, 61, 494, 355);
                }
                if (title == "Territory density")
                {
                    var row = Hud.Node(title + " control", panel).TL(384, y, 810, 53);
                    LobbySlider(row, title, 0, 0, 548, 0, options.Length - 1, active, options[0], options[options.Length - 1],
                        value => options[value], 591, true, value => save(settings, value));
                    row.gameObject.AddComponent<PortfolioSettingHover>().show = () => ShowHelp(options[settings.sectors]);
                    y += 63;
                    return;
                }
                int width = Math.Min(198, 812 / options.Length - 9);
                for (int i = 0; i < options.Length; i++)
                {
                    int option = i;
                    int x = 384 + i * (width + 9);
                    if (multi)
                    {
                        var box = Hud.Img(panel, options[i] + " checkbox", OzUi.GM500);
                        box.rectTransform.TL(x, y + 10, 24, 24);
                        box.raycastTarget = true;
                        var mark = Hud.Img(box.transform, "Checked", OzUi.Amber);
                        mark.rectTransform.Fill(4, 4, 4, 4);
                        mark.raycastTarget = false;
                        var toggle = box.gameObject.AddComponent<Toggle>();
                        toggle.transition = Selectable.Transition.None;
                        toggle.targetGraphic = box; toggle.graphic = mark;
                        toggle.isOn = (active & 1 << option) != 0;
                        toggle.onValueChanged.AddListener(_ => { save(settings, active ^ (1 << option)); dirty = true; });
                        var label = Label(panel, options[i], x + 31, y + 10, width - 25, 16, OzUi.Ink);
                        label.graphic.raycastTarget = true;
                        var labelHit = label.gameObject.AddComponent<PortfolioSettingHover>();
                        labelHit.show = () => ShowHelp(options[option]);
                        labelHit.click = () => { toggle.isOn = !toggle.isOn; };
                        box.gameObject.AddComponent<PortfolioSettingHover>().show = () => ShowHelp(options[option]);
                    }
                    else
                    {
                        var control = PortfolioButton(panel, options[i], x, y, width, () => { save(settings, option); dirty = true; }, active == i, height: 43);
                        control.gameObject.AddComponent<PortfolioSettingHover>().show = () => ShowHelp(options[option]);
                    }
                }
                y += 54;
            }
            if (!settings.advanced || portfolioTab == 0)
            {
                Row("Planet", "Random|Desert|Volcanic|Arctic|Jungle|City", settings.planet + 1, (target, i) => target.planet = i - 1);
                Row("Map size", "Small|Medium|Large|Extra Large", settings.size, (target, i) => target.size = i);
                Row("Map shape", "Mixed|Square|Wide|Tall", settings.shape, (target, i) => target.shape = i);
                Row("Fort distance", "Mixed|Close|Medium|Far|Opposite Corners", settings.forts, (target, i) => target.forts = i);
                Row("Territory density", "Few|Standard|Many", settings.sectors, (target, i) => target.sectors = i);
                Row("Strategic axes", "Central|Flags|Crossing|Flanks|Distributed", settings.axes, (target, i) => target.axes = i, true);
                Row("Bridges", "Auto|None|Intact|Some Destroyed|All Destroyed", settings.bridges, (target, i) => target.bridges = i);
                if (settings.advanced)
                {
                    Row("Opening objectives", "Early Flag|Equipment Race|Breach|Bridge Repair", settings.openings, (target, i) => target.openings = i, true);
                    Row("Territory variety", "Regular|Mixed|Patchwork", settings.territoryVariety, (target, i) => target.territoryVariety = i);
                }
            }
            else if (portfolioTab == 1)
            {
                Row("Wet terrain", "Auto|Low|Medium|High", settings.wet + 1, (target, i) => target.wet = i - 1);
                Row("Wet terrain patterns", "Pools|Main Channel|Side Branches", settings.wetPatterns, (target, i) => target.wetPatterns = i, true);
                Row("Roads", "Auto|Sparse|Standard|Dense", settings.roads + 1, (target, i) => target.roads = i - 1);
                Row("Vehicle route", "Mixed|Direct|Detour", settings.route, (target, i) => target.route = i);
                Row("Central space", "Auto|Compact|Medium|Wide", settings.center + 1, (target, i) => target.center = i - 1);
                if (settings.planet == 1) Label(panel, "Infantry-only objectives are unavailable on Volcanic maps.", 26, y, 1100, 23, OzUi.Muted);
                else Row("Infantry-only objectives", "Auto|Off|Low|Medium|High", settings.infantry + 1, (target, i) => target.infantry = i - 1);
            }
            else if (portfolioTab == 2)
            {
                Row("Destroyable rocks", "Auto|None|Low|Medium|High|Very High", settings.rocks + 1, (target, i) => target.rocks = i - 1);
                Row("Permanent obstacles", "Auto|Low|Medium|High", settings.cliffs + 1, (target, i) => target.cliffs = i - 1);
                Row("Rock formations", "Belts|Chokepoints|Ringed Objectives", settings.formations, (target, i) => target.formations = i, true);
                Row("Passage width", "Narrow|Standard|Wide", settings.passage, (target, i) => target.passage = i);
                Row("Rock gates", "Auto|Off|Single Breach|Staged Breach", settings.gates, (target, i) => target.gates = i);
            }
            else if (portfolioTab == 3)
            {
                Row("Collectible guns", "Auto|None|Few|Standard|Many", settings.guns + 1, (target, i) => target.guns = i - 1);
                Row("Collectible tanks", "Auto|None|Few|Standard|Many", settings.vehicles + 1, (target, i) => target.vehicles = i - 1);
                Row(settings.planet == 4 ? "Car parks" : "Vehicle depots", "Auto|None|Few|Many|Car Park Focus", settings.depots + 1, (target, i) => target.depots = i - 1);
                Row("Grenade supplies", "Auto|Few|Standard|Many", settings.grenades + 1, (target, i) => target.grenades = i - 1);
            }
            else
            {
                Row("Radars", "One per Side|Add Neutral Pair", settings.radars, (target, i) => target.radars = i);
                Row("Repair centers", "Auto|None|One per Side|Several per Side", settings.repairs + 1, (target, i) => target.repairs = i - 1);
                Row("Factory density", "Auto|Few|Standard|Many", settings.factories + 1, (target, i) => target.factories = i - 1);
                Row("Infrastructure placement", "Rear Sites|Contested Sites", settings.infrastructure, (target, i) => target.infrastructure = i, true);
            }
            Label(panel, settings.advanced ? "Unchecked groups use a random mix." : "Other generation settings are randomized.", 24, 738, 1040, 22, OzUi.Muted);
            PortfolioButton(panel, "GENERATE 5 MAPS", 1468, 731, 300, BeginPortfolioDraw, true, portfolioRoll == null, height: 53);
        }

        static string PortfolioSettingHelp(string title) => title switch
        {
            "Planet" => "Selects the biome, surfaces and obstacle palette.",
            "Map size" => "Changes travel distances and room for objectives.",
            "Map shape" => "Changes the proportions of the battlefield.",
            "Fort distance" => "Changes the starting distance. Both sides have equivalent starts.",
            "Territory density" => "More territories create more capture points.",
            "Strategic axes" => "Combine several reasons to contest the map.",
            "Bridges" => "Sets whether crossing points are intact or need a crane.",
            "Opening objectives" => "Combine early captures, pickups, breaches and crane work.",
            "Territory variety" => "Varies territory sizes within a fair layout.",
            "Wet terrain" => "Changes the total amount of water or volcanic terrain.",
            "Wet terrain patterns" => "Combine isolated pools and connected shapes.",
            "Roads" => "Adds more fast routes across the battlefield.",
            "Vehicle route" => "Favors a direct crossing or a longer dry approach.",
            "Central space" => "Changes how much room is kept open near the middle.",
            "Infantry-only objectives" => "Increases the number of flags reached through water.",
            "Destroyable rocks" => "Adds obstacles that units can clear.",
            "Permanent obstacles" => "Adds terrain that redirects units around it.",
            "Rock formations" => "Combine belts, narrow routes and sheltered flags.",
            "Passage width" => "Changes the amount of room around terrain obstacles.",
            "Rock gates" => "Adds one breach or several successive breaks in the rocks.",
            "Collectible guns" => "Changes the number of unclaimed defensive weapons.",
            "Collectible tanks" => "Changes the total number of unclaimed vehicles.",
            "Vehicle depots" or "Car parks" => "Groups the same pickups into parking areas.",
            "Grenade supplies" => "Changes how many grenade caches are available.",
            "Radars" => "Keeps one per side, with an optional neutral pair.",
            "Repair centers" => "Adds matching repair sites for both sides.",
            "Factory density" => "Changes the number of capturable factories.",
            _ => "Moves infrastructure toward the forts or contested ground."
        };

        Texture2D[] PortfolioReelFrames()
        {
            if (portfolioReelFrames == null)
                portfolioReelFrames = Enumerable.Range(0, 10).Select(i => PortfolioExample("Draw", i)).ToArray();
            return portfolioReelFrames;
        }

        Texture2D PortfolioExample(string title, int option, OzPortfolioGenerator.Settings settings = null)
        {
            settings ??= new OzPortfolioGenerator.Settings
            {
                planet = option % OzPortfolioGenerator.Planets.Length,
                rocks = 2, infantry = 0, advanced = true
            };
            var key = (title + "/" + settings.planet, option);
            if (portfolioExamples.TryGetValue(key, out var existing)) return existing;
            OzPortfolioMap example;
            try
            {
                example = OzPortfolioGenerator.Generate("portfolio-example/" + title + "/" + option, settings, CancellationToken.None);
            }
            catch (InvalidOperationException)
            {
                if (title == "Draw") throw;
                return PortfolioReelFrames()[Math.Max(0, settings.planet)];
            }
            if (portfolioExamples.Count >= 30)
            {
                var old = portfolioExamples.First(pair => !pair.Key.Item1.StartsWith("Draw/", StringComparison.Ordinal));
                Destroy(old.Value);
                portfolioExamples.Remove(old.Key);
            }
            return portfolioExamples[key] = OzPortfolioMinimap.Build(example.grid, title == "Draw" ? 512 : 768);
        }
         void BeginPortfolioDraw() => StartPortfolioDraw(false);

        void StartPortfolioDraw(bool keepHeld)
        {
            if (portfolioRoll != null) return;
            if (!keepHeld) portfolioKeep.Clear();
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
            if (!keepHeld || portfolioDraw[portfolioInspection] == null) portfolioInspection = rolling[0];
            portfolioRollStart = Time.unscaledTime;
            portfolioStatus = "";
            OpenPortfolioPage(PortfolioPage.Draw);
            portfolioRoll = StartCoroutine(DrawPortfolioBatch(Guid.NewGuid().ToString("N"), portfolioSettings.Copy(), rolling));
        }

        IEnumerator DrawPortfolioBatch(string seed, OzPortfolioGenerator.Settings settings, List<int> rolling)
        {
            var tasks = rolling.Select(slot =>
            {
                string candidate = seed + "-" + (slot + 1);
                return Task.Run(() => OzPortfolioGenerator.Generate(candidate, settings, CancellationToken.None));
            }).ToArray();
            for (int i = 0; i < rolling.Count; i++)
            {
                var task = tasks[i];
                while (!task.IsCompleted || Time.unscaledTime < portfolioRollStart + 1.05f + i * .42f)
                    yield return null;
                int slot = rolling[i];
                if (task.Status == TaskStatus.RanToCompletion)
                {
                    portfolioDraw[slot] = task.Result;
                    portfolioLandedAt[slot] = Time.unscaledTime;
                }
                else portfolioErrors[slot] = task.Exception?.GetBaseException().Message ?? "Generation interrupted.";
                PortfolioRefresh();
            }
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
            const int cardY = 63, cardWidth = 326;
            const int reelTop = 8, reelWidth = 294, reelHeight = 252, reelPadding = 16;
            const int reelBottom = reelTop + reelHeight, captionY = reelBottom + 9, cardHeight = captionY + 27;
            for (int i = 0; i < portfolioDraw.Length; i++)
            {
                int slot = i, x = 25 + i * 352;
                var map = portfolioDraw[i];
                bool held = map != null && portfolioKeep.Contains(map.id);
                var card = PortfolioButton(panel, "", x, cardY, cardWidth, () =>
                    { portfolioInspection = slot; dirty = true; }, i == portfolioInspection, map != null, height: cardHeight);
                var window = Hud.Img(card, "Reel window", OzUi.GM950);
                window.raycastTarget = false;
                var reel = window.rectTransform.TL(16, reelTop, reelWidth, reelHeight);
                reel.gameObject.AddComponent<RectMask2D>();
                var brass = new Color32(125, 102, 62, 255);
                ReelLine(card, "Top brass edge", 14, reelTop - 2, reelWidth + 4, 2, brass);
                ReelLine(card, "Bottom brass edge", 14, reelBottom, reelWidth + 4, 2, brass);
                ReelLine(card, "Left reel index", 12, reelTop + reelHeight / 2, 10, 2, brass);
                ReelLine(card, "Right reel index", 304, reelTop + reelHeight / 2, 10, 2, brass);
                if (map != null)
                {
                    var thumbnail = DrawPortfolioImage(reel, PortfolioCandidateImage(map), reelPadding, reelPadding,
                        reelWidth - 2 * reelPadding, reelHeight - 2 * reelPadding);
                    if (thumbnail && Time.unscaledTime - portfolioLandedAt[i] < .24f)
                        thumbnail.gameObject.AddComponent<PortfolioReelLanding>().Launch(thumbnail.rectTransform, portfolioLandedAt[i]);
                    Label(card, map.title, 19, captionY, 286, 21, OzUi.Ink);
                }
                else if (portfolioErrors[i] == null)
                {
                    reel.gameObject.AddComponent<PortfolioReelMotion>().StartReel(PortfolioReelFrames(), i, portfolioRollStart, reelPadding);
                    var shade = Hud.Node("Curved reel shading", reel).gameObject.AddComponent<PortfolioReelShade>();
                    shade.rectTransform.Fill();
                    shade.raycastTarget = false;
                    Label(card, "DRAWING", 19, captionY, 286, 18, OzUi.Muted);
                }
                else Label(card, "NO VALID MAP", 19, captionY, 286, 18, OzUi.Muted);
                PortfolioButton(panel, held ? "HELD" : "HOLD", x, cardY + cardHeight + 7, cardWidth, () =>
                    { if (!portfolioKeep.Add(map.id)) portfolioKeep.Remove(map.id); dirty = true; }, held, map != null);
            }
            if (inspected != null)
            {
                PortfolioMat(panel, "Selected minimap frame", 25, 435, 1137, 287);
                DrawPortfolioMinimap(panel, inspected, 42, 442, 1103, 244);
                var facts = PortfolioMat(panel, "Selected minimap information", 1182, 435, 586, 287).rectTransform;
                Label(facts, inspected.title, 19, 18, 548, 31, OzUi.Ink);
                Label(facts, $"{PortfolioMapMeta(inspected)}  |  {inspected.grid.width} x {inspected.grid.height} tiles", 19, 60, 548, 22, OzUi.Ink2);
                Label(facts, $"{inspected.grid.zones.Count} territories  |  {inspected.grid.objects.Count(o => o.kind.StartsWith("building:bridge_"))} bridges",
                    19, 97, 548, 20, OzUi.Ink2);
                PortfolioButton(facts, "<->  Maximize", 19, 143, 237, () => SetPortfolioMinimapMaximized(true));
            }
            else
                Label(panel, portfolioErrors[portfolioInspection] ?? "Choose a finished reel to inspect its minimap.",
                    30, 466, 1500, 23, OzUi.Ink2);
            PortfolioButton(panel, "SPIN AGAIN", 24, 743, 240, () => StartPortfolioDraw(true),
                enabled: portfolioRoll == null && portfolioKeep.Count < portfolioDraw.Length);
            Label(panel, portfolioKeep.Count + " held", 290, 757, 220, 20, OzUi.Muted);
            PortfolioButton(panel, "KEEP FOR LATER", 1148, 743, 292, () => SavePortfolioDraw(false), enabled: portfolioKeep.Count > 0);
            PortfolioButton(panel, "BUILD HELD MAPS IN 3D", 1454, 743, 314, () => SavePortfolioDraw(true), true, portfolioKeep.Count > 0);
        }

        void SetPortfolioMinimapMaximized(bool maximized)
        {
            portfolioMinimapMaximized = maximized;
            dirty = true;
        }

        void BuildPortfolioMaximizedMinimap(OzPortfolioMap map)
        {
            var panel = PortfolioPanel(map.title, 60, 185, 1800, 805);
            PortfolioMat(panel, "Expanded minimap frame", 24, 60, 1278, 705);
            DrawPortfolioMinimap(panel, map, 39, 68, 1248, 650, compactLegend: false);
            PortfolioButton(panel, "<->  RESTORE", 1505, 57, 245, () => SetPortfolioMinimapMaximized(false));
            var legend = PortfolioMat(panel, "Legend and dimensions", 1326, 127, 424, 615).rectTransform;
            Label(legend, "Minimap Legend", 20, 19, 385, 27, OzUi.Ink);
            Label(legend, $"{map.grid.width} x {map.grid.height} tiles  |  {map.grid.zones.Count} territories", 20, 60, 382, 21, OzUi.Ink2);
            DrawPortfolioLegend(legend, 20, 111, 380, 1, 25);
            Hud.Label(legend, "Minimap inspection", "Point to a marker for its name, owner and bridge condition.", 19, OzUi.Ink2).Body(20, 540, 380);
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
                bool alreadyPlayable = map.Playable;
                portfolioJob = map.id; portfolioProgress = 0; PortfolioRefresh();
                yield return null;
                OzPortfolioKit.Preview preview = null;
                IEnumerator work = null;
                try { portfolioBuildingView = preview = new OzPortfolioKit.Preview(map.MatchGrid()); work = preview.Build(); }
                catch (Exception error) { PortfolioFailure(error); }
                bool success = work != null;
                while (work != null)
                {
                    bool next;
                    try { next = work.MoveNext(); }
                    catch (Exception error) { PortfolioFailure(error); success = next = false; }
                    if (!next) break;
                    portfolioProgress = Mathf.RoundToInt(80 * preview.ConversionProgress); PortfolioRefresh();
                    yield return work.Current;
                }
                (work as IDisposable)?.Dispose();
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
                        OzPortfolioLibrary.SavePreview(map, preview.Capture());
                        ForgetPortfolioPoster(map.id);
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
            Hud.Label(panel, "Maps ready", maps.Count(map => map.Playable) + " of " + maps.Length + " playable", 20, OzUi.Ink2)
                .At(1772, 20, OzH.R, false, 290);
            foreach (var map in maps.Skip(portfolioQueuePage * 5).Take(5))
            {
                int y = 59 + i++ * 129;
                PortfolioMat(panel, "Build card", 24, y, 1752, 119);
                DrawPortfolioImage(panel, PortfolioCandidateImage(map), 38, y + 8, 132, 103);
                Label(panel, map.title, 190, y + 10, 527, 27, OzUi.Ink);
                string status = portfolioJob == map.id ? (portfolioProgress >= 85 ? "GENERATING PREVIEW" : "BUILDING V5 TERRAIN AND OBJECTS") :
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
                    PortfolioButton(panel, "Observe", 1559, y + 36, 197, () => StartCoroutine(ObservePortfolio(map)), enabled: portfolioBuilder == null);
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

        IEnumerator ObservePortfolio(OzPortfolioMap map)
        {
            if (portfolioObserver != null || portfolioBuilder != null) yield break;
            portfolioObserveBack = portfolioPage;
            portfolioActive = map.id;
            OpenPortfolioPage(PortfolioPage.Observe);
            yield return null;
            if (page != Page.Portfolio || portfolioPage != PortfolioPage.Observe) yield break;
            IEnumerator work = null;
            try { portfolioObserver = new OzPortfolioKit.Preview(map.MatchGrid()); work = portfolioObserver.Build(); }
            catch (Exception error) { PortfolioFailure(error); }
            while (work != null && page == Page.Portfolio && portfolioPage == PortfolioPage.Observe)
            {
                bool next;
                try { next = work.MoveNext(); }
                catch (Exception error) { PortfolioFailure(error); break; }
                if (!next)
                {
                    PortfolioAction(() =>
                    {
                        portfolioObserver.Render();
                        portfolioObserverReady = true;
                    });
                    break;
                }
                yield return work.Current;
            }
            (work as IDisposable)?.Dispose();
            PortfolioRefresh();
        }

        void BuildPortfolioObserver()
        {
            var map = OzPortfolioLibrary.Find(portfolioActive);
            var panel = PortfolioPanel(map?.title ?? "Observe Map", 60, 185, 1800, 805);
            PortfolioMat(panel, "Observation viewport", 24, 58, 1376, 664);
            if (portfolioObserverReady && portfolioObserver != null)
            {
                var image = DrawPortfolioImage(panel, portfolioObserver.Texture, 29, 63, 1366, 654);
                if (image)
                {
                    image.raycastTarget = true;
                    image.gameObject.AddComponent<PortfolioCameraInput>().cameraView = portfolioObserver;
                }
            }
            else Label(panel, "Preparing the battlefield view", 51, 339, 1100, 25, OzUi.Ink2);
            var sidebar = PortfolioMat(panel, "Observer controls", 1422, 58, 354, 664).rectTransform;
            Label(sidebar, "Observer Mode", 20, 19, 315, 25, OzUi.Ink);
            if (map != null)
            {
                Label(sidebar, PortfolioMapMeta(map) + "  |  " + map.grid.zones.Count + " territories", 20, 60, 315, 18, OzUi.Ink2);
                DrawPortfolioImage(sidebar, PortfolioCandidateImage(map), 22, 107, 310, 263);
            }
            Hud.Label(sidebar, "Camera controls", "Drag to pan. Right-drag to orbit. Scroll to zoom.", 20, OzUi.Ink2).Body(20, 398, 315);
            PortfolioButton(sidebar, "Zoom Out", 20, 480, 151, () => portfolioObserver.Move(0, 0, .14f, Vector2.zero), enabled: portfolioObserverReady);
            PortfolioButton(sidebar, "Zoom In", 182, 480, 151, () => portfolioObserver.Move(0, 0, -.14f, Vector2.zero), enabled: portfolioObserverReady);
            PortfolioButton(sidebar, "Reset View", 20, 541, 313, () => portfolioObserver.Reset(), enabled: portfolioObserverReady);
            PortfolioButton(panel, portfolioObserveBack == PortfolioPage.Build ? "Return to Build Queue" : "Return to Portfolio",
                1490, 740, 284, () => OpenPortfolioPage(portfolioObserveBack));
        }

        void PortfolioDefaultButtons(Transform panel, OzPortfolioMap map, int y, int x = 24)
        {
            string[] labels = { "FACTORY TECH", "FORT TURRETS", "STARTING VEHICLES" };
            bool canEdit = portfolioJob != map.id && !portfolioBuildQueue.Contains(map);
            for (int i = 0; i < labels.Length; i++)
            {
                int choice = i;
                PortfolioButton(panel, labels[i], x + i * 218, y, 206, () =>
                {
                    portfolioActive = map.id; portfolioDefaultTab = labels[choice]; dirty = true;
                }, enabled: canEdit, height: 43);
            }
        }

        void BuildPortfolioDialog(OzPortfolioMap active)
        {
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
            Label(defaults, active.title + "  |  Both sides use mirrored starts.", 24, 61, 1160, 23, OzUi.Ink2);
            if (portfolioDefaultTab == "FACTORY TECH")
            {
                Choices(122, new[] { "MAP DEFAULT", "1", "2", "3", "4", "5", "6" },
                    new[] { "", "jeep", "light", "medium", "heavy", "missile_launcher", "heavy" }, active.factoryLevel,
                    option => active.factoryLevel = option);
            }
            else if (portfolioDefaultTab == "STARTING VEHICLES")
                Choices(122, new[] { "MAP DEFAULT", "NONE", "JEEP", "LIGHT TANK", "MECH" }, new[] { "", "", "jeep", "light", "medium" },
                    active.vehicleChoice, option => active.vehicleChoice = option);
            else
                for (int i = 0; i < 4; i++)
                {
                    int mount = i;
                    Label(defaults, new[] { "FRONT LEFT", "FRONT RIGHT", "REAR LEFT", "REAR RIGHT" }[i], 24, 130 + 91 * i, 200, 19, OzUi.Ink2);
                    Choices(102 + 91 * i, new[] { "MAP DEFAULT", "NONE", "GATLING", "GUN", "HOWITZER", "MISSILE" },
                        new[] { "", "", "gatling", "gun", "howitzer", "missile_cannon" }, active.fortTurrets[i],
                        option => active.fortTurrets[mount] = option);
                }
            Label(defaults, "Skirmish options can override these defaults for the next match.", 24, 501, 935, 19, OzUi.Ink2);
            PortfolioButton(defaults, "Done", 1010, 482, 210, () => { portfolioDefaultTab = null; dirty = true; }, true);

            void Choices(int y, string[] captions, string[] types, int selected, Action<int> save)
            {
                for (int i = 0; i < captions.Length; i++)
                {
                    int option = i;
                    var tile = PortfolioButton(defaults, captions[i], 225 + i * 139, y, 132,
                        () =>
                        {
                            if (selected == option) return;
                            save(option);
                            OzPortfolioLibrary.Save(active);
                            ForgetPortfolioPoster(active.id);
                            OzPortfolioLibrary.InvalidatePreview(active);
                            foreach (bool detailed in new[] { false, true })
                            {
                                var key = (active.id, detailed);
                                portfolioMinimapOrder.Remove(key);
                                if (portfolioMinimaps.Remove(key, out var cached) && cached) Destroy(cached);
                            }
                        }, selected == i, height: 83);
                    if (!string.IsNullOrEmpty(types[i])) Portrait(tile, types[i], 35, 1, 62);
                }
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
                if (portfolioMinimapOrder.Count(candidate => candidate.Detailed == detailed) >= (detailed ? 3 : 24))
                {
                    var oldest = portfolioMinimapOrder.First(candidate => candidate.Detailed == detailed);
                    Destroy(portfolioMinimaps[oldest]);
                    portfolioMinimapOrder.Remove(oldest);
                    portfolioMinimaps.Remove(oldest);
                }
                portfolioMinimaps[key] = texture = OzPortfolioMinimap.Build(PortfolioMinimapGrid(entry), detailed ? 2048 : 512);
            }
            portfolioMinimapOrder.Add(key);
            return texture;
        }

        static ZMapData PortfolioMinimapGrid(OzPortfolioMap entry) =>
            entry.vehicleChoice != 0 || entry.factoryLevel != 0 || entry.fortTurrets.Any(choice => choice != 0)
                ? entry.MatchGrid() : entry.grid;

        void DrawPortfolioMinimap(Transform parent, OzPortfolioMap map, float x, float y, float w, float h, bool compactLegend = true)
        {
            var display = DrawPortfolioImage(parent, PortfolioCandidateImage(map, detailed: true), x, y, w, h);
            if (!display) return;
            var tooltip = Hud.Label(parent, "Map item", "", 18, OzUi.Ink).At(x, y + h + (compactLegend ? 27 : 14), width: w);
            display.raycastTarget = true;
            display.gameObject.AddComponent<PortfolioMapProbe>().Configure(PortfolioMinimapGrid(map), display.rectTransform, tooltip);
            if (compactLegend) DrawPortfolioLegend(parent, x, y + h + 4, w, 11, 16);
        }

        void DrawPortfolioLegend(Transform parent, float x, float y, float width, int columns, int size)
        {
            string[] names = { "Fort", "Flag", "Factory", "Radar", "Repair", "Vehicle", "Cannon", "Squad", "Supplies", "Bridge", "Rock" };
            for (int i = 0; i < names.Length; i++)
            {
                var kind = (OzPortfolioMinimap.Marker)i;
                if (!portfolioLegendIcons.TryGetValue(kind, out var icon)) portfolioLegendIcons[kind] = icon = OzPortfolioMinimap.Legend(kind);
                float column = width / columns, left = x + i % columns * column, top = y + i / columns * (size + 12);
                DrawPortfolioImage(parent, icon, left, top, size, size);
                Label(parent, names[i], left + size + 4, top, column - size - 5, size - 2, OzUi.Ink);
            }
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
                card.color = new Color(.79f, .74f, .62f, 1);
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

    internal sealed class PortfolioSettingHover : MonoBehaviour, IPointerEnterHandler, IPointerClickHandler
    {
        internal Action show, click;
        public void OnPointerEnter(PointerEventData e) => show?.Invoke();
        public void OnPointerClick(PointerEventData e) { show?.Invoke(); if (e.button == PointerEventData.InputButton.Left) click?.Invoke(); }
    }

    internal sealed class PortfolioMapProbe : MonoBehaviour, IPointerMoveHandler, IPointerExitHandler
    {
        ZMapData grid;
        OzPortfolioMinimap.Site[] sites;
        RectTransform area;
        OzText tooltip;
        internal void Configure(ZMapData grid, RectTransform area, OzText tooltip)
        {
            this.grid = grid; this.area = area; this.tooltip = tooltip;
            sites = OzPortfolioMinimap.Sites(grid).ToArray();
        }
        public void OnPointerMove(PointerEventData e)
        {
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(area, e.position, e.enterEventCamera, out var p)) return;
            var rect = area.rect;
            var tile = new Vector2((p.x - rect.xMin) / rect.width * grid.width, (rect.yMax - p.y) / rect.height * grid.height);
            ZMapData.Obj item = null;
            float best = float.MaxValue;
            foreach (var site in sites)
            {
                float distance = (new Vector2(site.X, site.Y) - tile).sqrMagnitude;
                float radius = Mathf.Max(1.45f, site.Size * .6f);
                if (distance > radius * radius || distance >= best) continue;
                best = distance;
                item = site.Item;
            }
            if (item == null) { tooltip.Set(""); return; }
            string owner = item.owner == "red" ? "Red " : item.owner == "blue" ? "Blue " :
                (item.ot == 3 || item.ot == 4 ? "Unclaimed " : "");
            string name = item.Type.StartsWith("fort_", StringComparison.Ordinal) ? "Fort" :
                item.Type.StartsWith("bridge_", StringComparison.Ordinal) ? (item.health_percent == 0 ? "Destroyed bridge" : "Bridge") :
                UnitInfo.Name(item.Type);
            if (item.Type.EndsWith("_factory", StringComparison.Ordinal)) name += "  |  Technology " + (item.blevel + 1);
            tooltip.Set(owner + name);
        }
        public void OnPointerExit(PointerEventData e) => tooltip.Set("");
    }
}

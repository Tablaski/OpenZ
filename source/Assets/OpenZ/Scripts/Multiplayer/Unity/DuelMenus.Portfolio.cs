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
        int portfolioIndex, portfolioTab, portfolioInspection;
        bool portfolioSelectMode, portfolioShowPreview, portfolioRename, portfolioImport, portfolioExport, portfolioMinimapMaximized;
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
        }

        void ReleasePortfolioViews()
        {
            ClosePortfolioObserver();
            portfolioBuildingView?.Dispose();
            portfolioBuildingView = null;
            foreach (var texture in portfolioPosters.Values.Concat(portfolioExamples.Values))
                if (texture) Destroy(texture);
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
            if (portfolioRoll != null || portfolioDraw.Any(map => map != null && OzPortfolioLibrary.Find(map.id) == null))
                Button(list, "RESUME DRAW", 24, 106, 194, () => OpenPortfolioPage(PortfolioPage.Draw));
            if (portfolioBuilder != null)
                Button(list, "VIEW BUILD QUEUE", 230, 106, 212, () => OpenPortfolioPage(PortfolioPage.Build));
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
            {
                if (!PortfolioPreview(active.id)) { QueuePortfolioMaps(new[] { active }, previewOnly: true); return; }
                portfolioShowPreview = !portfolioShowPreview; dirty = true;
            }, enabled: active.Playable);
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
            Label(panel, "2 players", 1250, 64, 250, 22, OzUi.Muted);
            if (settings.advanced)
                for (int i = 0; i < 5; i++)
                {
                    int tab = i;
                    Button(panel, new[] { "MAP", "TERRAIN", "ROCKS AND RELIEF", "EQUIPMENT", "BUILDINGS" }[i],
                        24 + i * 237, 110, 224, () => { portfolioTab = tab; dirty = true; }, portfolioTab == i);
                }
            var help = Hud.Node("Setting help", panel).TL(1245, 177, 522, 521);
            var helpTitle = Label(help, "Settings guide", 0, 0, 520, 25, OzUi.Ink);
            var helpBody = Hud.Label(help, "Effect of the selected setting", "Point to a setting to see how it changes a map.", 20, OzUi.Muted).Body(0, 322, 520);
            var example = DrawPortfolioImage(help, PortfolioReelFrames()[0], 0, 49, 520, 244);
            Label(help, "Illustrative example. Layout varies with the seed.", 0, 296, 520, 15, OzUi.Muted);
            int y = 174;
            void Row(string title, string labels, int active, Action<int> save, bool multi = false)
            {
                Label(panel, title, 26, y + 10, 340, 23, OzUi.Ink);
                var options = labels.Split('|');
                var helpText = PortfolioSettingHelp(title);
                void ShowHelp(string option)
                {
                    helpTitle.Set(title + " / " + option);
                    helpBody.Set(helpText);
                    example.texture = PortfolioExample(title, Array.IndexOf(options, option));
                }
                if (title == "Territory density")
                {
                    var row = Hud.Node(title + " control", panel).TL(384, y, 810, 53);
                    LobbySlider(row, title, 0, 0, 548, 0, options.Length - 1, active, options[0], options[options.Length - 1],
                        value => options[value], 591, true, value => save(value));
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
                        var mark = Hud.Img(box.transform, "Checked", OzUi.Amber);
                        mark.rectTransform.Fill(4, 4, 4, 4);
                        mark.raycastTarget = false;
                        var toggle = box.gameObject.AddComponent<Toggle>();
                        toggle.transition = Selectable.Transition.None;
                        toggle.targetGraphic = box; toggle.graphic = mark;
                        toggle.isOn = (active & 1 << option) != 0;
                        toggle.onValueChanged.AddListener(_ => { save(active ^ (1 << option)); dirty = true; });
                        var label = Label(panel, options[i], x + 31, y + 10, width - 25, 16, OzUi.Ink);
                        label.graphic.raycastTarget = true;
                        label.gameObject.AddComponent<PortfolioSettingHover>().show = () => ShowHelp(options[option]);
                        box.gameObject.AddComponent<PortfolioSettingHover>().show = () => ShowHelp(options[option]);
                    }
                    else
                    {
                        var control = Button(panel, options[i], x, y, width, () => { save(option); dirty = true; }, active == i, height: 43);
                        control.gameObject.AddComponent<PortfolioSettingHover>().show = () => ShowHelp(options[option]);
                    }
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

        Texture2D PortfolioExample(string title, int option)
        {
            var key = (title, option);
            if (portfolioExamples.TryGetValue(key, out var existing)) return existing;
            const int w = 100, h = 58;
            var grass = new Color32(93, 105, 63, 255);
            var boundary = new Color32(121, 127, 81, 255);
            var water = new Color32(57, 91, 124, 255);
            var cliff = new Color32(61, 58, 46, 255);
            var road = new Color32(177, 152, 100, 255);
            var flag = new Color32(242, 210, 135, 255);
            if (title == "Planet" || title == "Draw")
            {
                grass = new[] { grass, new Color32(161, 130, 77, 255), new Color32(116, 73, 58, 255),
                    new Color32(153, 182, 191, 255), new Color32(66, 104, 67, 255), new Color32(103, 105, 110, 255) }[option % 6];
                if (option % 6 == 2) water = new Color32(207, 89, 39, 255);
            }
            var cells = Enumerable.Repeat(grass, w * h).ToArray();
            void Pair(int x, int y, Color32 color)
            {
                if (x < 0 || y < 0 || x >= w || y >= h) return;
                int i = x + w * y;
                cells[i] = cells[cells.Length - 1 - i] = color;
            }
            void Blob(int x, int y, int rx, int ry, Color32 color)
            {
                for (int dy = -ry; dy <= ry; dy++)
                for (int dx = -rx; dx <= rx; dx++)
                    if (dx * dx * ry * ry + dy * dy * rx * rx <= rx * rx * ry * ry) Pair(x + dx, y + dy, color);
            }
            int columns = title == "Territory density" ? 3 + option : 5;
            int rows = title == "Territory density" && option == 2 ? 6 : 4;
            for (int y = 0; y < h / 2; y++)
            for (int x = 0; x < w; x++)
            {
                bool edge = x < 3 || y < 3 || x >= w - 3;
                if (edge) Pair(x, y, cliff);
                else if (x % (w / columns) == 0 || y % (h / rows) == 0) Pair(x, y, boundary);
            }
            if (title is "Wet terrain" or "Wet terrain patterns" or "Bridges" or "Draw" or "Planet" or "Infantry-only objectives" or "Opening objectives")
            {
                if (title != "Wet terrain patterns" || option != 0)
                    for (int x = 18; x < 82; x++) Blob(x, 27 + Mathf.RoundToInt(Mathf.Sin(x * .13f + option) * 2), 1,
                        title == "Wet terrain" ? 1 + option : 2, water);
                if (title != "Bridges") Blob(75, 12, 6 + option, 4, water);
                if (title is "Bridges" or "Draw")
                    for (int y = 21; y <= 34; y++)
                        if (option != 1 && (option < 3 || y < 25 || y > 32)) Pair(39, y, road);
            }
            if (title.Contains("rocks", StringComparison.OrdinalIgnoreCase) || title is "Rock formations" or "Rock gates" or "Permanent obstacles" or "Passage width")
            {
                for (int i = 0; i < 12 + option * 5; i++)
                {
                    if ((title == "Rock gates" || title == "Passage width") && Math.Abs(i - 6) <= option) continue;
                    if (title == "Rock formations" && option == 2)
                        Blob(48 + Mathf.RoundToInt(11 * Mathf.Cos(i * .36f)), 16 + Mathf.RoundToInt(8 * Mathf.Sin(i * .36f)), 2, 1, cliff);
                    else Blob(23 + i * 2, 21 + i % 3, 2, 1, cliff);
                }
            }
            if (title is "Strategic axes" or "Roads" or "Vehicle route" or "Central space" or "Draw")
                for (int x = 9; x < 92; x++)
                {
                    Pair(x, 12 + Mathf.RoundToInt(3 * Mathf.Sin(x * .09f + option)), road);
                    if (option >= 1 && x > 24 && x < 72) Pair(x, 22, road);
                }
            int count = title is "Car parks" or "Vehicle depots" ? 6 : title == "Territory density" ? 2 * columns : 3 + option % 4;
            for (int i = 0; i < count; i++)
            {
                bool grouped = title is "Car parks" or "Vehicle depots";
                int x = grouped && option > 1 ? 36 + i % 3 * 3 + (option < 4 ? i / 3 * 19 : 0) : 11 + i * 71 / count;
                int y = grouped && option > 1 ? 17 + i / 3 * 4 : 14 + i % 3 * 5;
                Blob(x, y, 1, 1, flag);
            }
            int fortX = title == "Fort distance" && option == 4 ? 12 : 32 + option % 4 * 3;
            int fortY = title == "Fort distance" && option == 1 ? 18 : 8;
            var blue = new Color32(102, 166, 242, 255);
            var red = new Color32(222, 107, 86, 255);
            for (int y = fortY; y < fortY + 4; y++)
            for (int x = fortX; x < fortX + 6; x++)
            {
                int i = x + w * y;
                cells[i] = blue; cells[cells.Length - 1 - i] = red;
            }
            var image = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
            image.SetPixels32(cells);
            image.Apply(false, true);
            return portfolioExamples[key] = image;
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
                if (candidate != null && OzPortfolioLibrary.Find(candidate.id) == null &&
                    skirmishGeneratedMinimaps.Remove((candidate.id, true), out var old) && old) Destroy(old);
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

            var panel = Panel("HOLD THE MAPS TO KEEP", 60, 185, 1800, 805);
            const int cardY = 63, cardWidth = 326;
            const int reelTop = 8, reelWidth = 294, reelHeight = 252, reelPadding = 16;
            const int reelBottom = reelTop + reelHeight, captionY = reelBottom + 9, cardHeight = captionY + 27;
            for (int i = 0; i < portfolioDraw.Length; i++)
            {
                int slot = i, x = 25 + i * 352;
                var map = portfolioDraw[i];
                bool held = map != null && portfolioKeep.Contains(map.id);
                var card = Button(panel, "", x, cardY, cardWidth, () =>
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
                Button(panel, held ? "HELD" : "HOLD", x, cardY + cardHeight + 7, cardWidth, () =>
                    { if (!portfolioKeep.Add(map.id)) portfolioKeep.Remove(map.id); dirty = true; }, held, map != null);
            }
            if (inspected != null)
            {
                DrawPortfolioMinimap(panel, inspected, 25, 435, 1270, 259);
                Label(panel, inspected.title, 1320, 457, 435, 29, OzUi.Ink);
                Label(panel, $"{inspected.grid.width} x {inspected.grid.height} tiles", 1320, 507, 435, 23, OzUi.Muted);
                Label(panel, $"{inspected.grid.zones.Count} territories", 1320, 542, 435, 23, OzUi.Muted);
                Button(panel, "<->  MAXIMIZE", 1320, 584, 237, () => SetPortfolioMinimapMaximized(true));
            }
            else if (portfolioErrors[portfolioInspection] != null)
                Label(panel, portfolioErrors[portfolioInspection], 30, 466, 1500, 22, OzUi.Amber);
            Button(panel, "SPIN AGAIN", 24, 743, 240, () => StartPortfolioDraw(true),
                enabled: portfolioRoll == null && portfolioKeep.Count < portfolioDraw.Length);
            Label(panel, portfolioKeep.Count + " held", 290, 757, 220, 20, OzUi.Muted);
            Button(panel, "KEEP FOR LATER", 1148, 743, 292, () => SavePortfolioDraw(false), enabled: portfolioKeep.Count > 0);
            Button(panel, "BUILD HELD MAPS IN 3D", 1454, 743, 314, () => SavePortfolioDraw(true), true, portfolioKeep.Count > 0);
        }

        void SetPortfolioMinimapMaximized(bool maximized)
        {
            portfolioMinimapMaximized = maximized;
            dirty = true;
        }

        void BuildPortfolioMaximizedMinimap(OzPortfolioMap map)
        {
            var panel = Panel(map.title, 60, 185, 1800, 805);
            DrawPortfolioMinimap(panel, map, 24, 59, 1290, 676, compactLegend: false);
            Button(panel, "<->  RESTORE", 1505, 57, 245, () => SetPortfolioMinimapMaximized(false));
            Label(panel, "MINIMAP LEGEND", 1360, 125, 390, 24, OzUi.Ink);
            Label(panel, $"{map.grid.width} x {map.grid.height} tiles  |  {map.grid.zones.Count} territories", 1360, 174, 390, 21, OzUi.Muted);

            void Key(string name, int y, Color fill, float width, float height, bool border = false)
            {
                if (border) ReelLine(panel, name + " outline", 1378 - width / 2 - 2, y + 13 - height / 2 - 2, width + 4, height + 4, OzUi.GM950);
                ReelLine(panel, name + " marker", 1378 - width / 2, y + 13 - height / 2, width, height, fill);
                Label(panel, name, 1406, y, 350, 21, OzUi.Ink);
            }

            Key("Blue start", 227, OzUi.OriginalMark(Team.Blue), 22, 16, true);
            Key("Red start", 264, OzUi.OriginalMark(Team.Red), 22, 16, true);
            Key("Neutral buildings", 321, new Color32(200, 194, 180, 255), 22, 16, true);
            Label(panel, "Factories, radars and repair centers", 1406, 350, 350, 16, OzUi.Muted);
            Key("Territory flags", 400, OzUi.Ink, 12, 12, true);
            Key("Unclaimed vehicles and guns", 449, OzUi.NeutralText, 8, 8);
            Hud.Label(panel, "Minimap inspection", "Point to a marker to identify the fort, building or unit.", 19, OzUi.Muted).Body(1360, 533, 390);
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
                        if (portfolioPosters.Remove(map.id, out var previous) && previous) Destroy(previous);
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
                if (portfolioJob == map.id)
                {
                    var track = Hud.Img(panel, "Conversion progress", OzUi.GM500);
                    track.rectTransform.TL(177, y + 89, 625, 7);
                    track.raycastTarget = false;
                    var fill = Hud.Img(track.transform, "Completed progress", OzUi.Amber);
                    fill.rectTransform.TL(0, 0, 625 * portfolioProgress / 100f, 7);
                    fill.raycastTarget = false;
                    Label(panel, portfolioProgress + "%", 746, y + 55, 170, 20, OzUi.Amber);
                }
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

        void DrawPortfolioMinimap(Transform parent, OzPortfolioMap map, float x, float y, float w, float h, bool compactLegend = true)
        {
            var display = DrawPortfolioImage(parent, PortfolioCandidateImage(map), x, y, w, h);
            if (!display) return;
            var tooltip = Hud.Label(parent, "Map item", "", 18, OzUi.Ink).At(x, y + h + 18, width: w);
            display.raycastTarget = true;
            display.gameObject.AddComponent<PortfolioMapProbe>().Configure(map, display.rectTransform, tooltip);
            if (compactLegend)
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
        internal Action show;
        public void OnPointerEnter(PointerEventData e) => show?.Invoke();
        public void OnPointerClick(PointerEventData e) => show?.Invoke();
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

// OpenZ-VK (GPL-3.0).
using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.IO.Compression;
using OpenZ.Sim;
using UnityEngine;
using static OpenZ.Sim.OzPortfolioGenerator;

namespace OpenZ.Multiplayer
{
    public sealed partial class DuelMenus
    {
        enum PortfolioReferenceMode { None, Random, Selected }
        enum PortfolioGuide { Planet, Size, Forts, Routes, Specialty, Bridges, Shape, Sectors, Rocks, Reference }

        static readonly string[] PortfolioSpecialties =
            { "Varied", "None", "Car Parks", "Bridge Works", "Island Outposts", "Factory Complexes" };
        const string PortfolioExamplePath = "OpenZ/AiMaps/GeneratorExamples/";
        DrawOptions portfolioSettings = new();
        DrawOptions portfolioAppliedSettings;
        bool portfolioMoreOptions, portfolioEditingDraw;
        string portfolioSeed = "";
        PortfolioGuide portfolioGuide;
        PortfolioReferenceMode portfolioReferenceMode, portfolioAppliedReferenceMode;
        bool portfolioReferenceGallery, portfolioReferenceSaved;
        readonly Dictionary<string, (ZMapData Grid, Texture2D Image)> portfolioExamples = new();
        TextAsset portfolioExampleData;
        int portfolioExampleIndex;
        ZMapData portfolioReferenceMap;
        PortfolioReference portfolioReference, portfolioAppliedReference, portfolioDrawReference;
        OzAiMap[] portfolioReferenceCatalog;
        Texture2D portfolioReferencePreview;
        string portfolioReferencePreviewId;
        ReferenceProfile portfolioReferenceProfile;

        sealed class PortfolioReference
        {
            internal readonly string Id, Name, Source;
            internal PortfolioReference(string id, string name, string source)
            {
                Id = id;
                Name = name;
                Source = source;
            }
        }

        void BeginPortfolioSetup()
        {
            portfolioKeep.Clear();
            portfolioEditingDraw = false;
            portfolioStatus = "";
            OpenPortfolioPage(PortfolioPage.Setup);
        }

        void BuildPortfolioSetup()
        {
            if (portfolioExpandedExample != null)
            {
                BuildPortfolioMaximizedMinimap(null);
                return;
            }
            var panel = PortfolioPanel("Map Setup", 60, 185, 1800, 805);
            Label(panel, "2 players", 1615, 17, 143, 20, OzUi.Muted);
            int y = 63;
            var settings = portfolioSettings;

            void Row(PortfolioGuide topic, string title, string[] values, int active, Action<int> save, int segmentsPerRow = 0)
            {
                Label(panel, title, 26, y + 10, 258, 18, OzUi.Ink);
                int columns = segmentsPerRow == 0 ? values.Length : segmentsPerRow;
                int rows = (values.Length + columns - 1) / columns;
                ReelLine(panel, title + " divider", 26, y + rows * 44 - 1, 1170, 1, PortfolioBorder);
                int gap = segmentsPerRow == 0 ? 8 : 0;
                int width = (900 - (columns - 1) * gap) / columns;
                for (int i = 0; i < values.Length; i++)
                {
                    int option = i;
                    PortfolioButton(panel, values[i], 296 + i % columns * (width + gap), y + i / columns * 44, width, () =>
                    {
                        portfolioGuide = topic;
                        portfolioExampleIndex = 0;
                        portfolioStatus = "";
                        save(option);
                    }, height: 39, selectedChoice: active == i);
                }
                y += 50 + (rows - 1) * 44;
            }

            Row(PortfolioGuide.Planet, "Planet", new[] { "Any", "Desert", "Volcanic", "Arctic", "Jungle", "City" },
                settings.Planet + 1, i => settings.Planet = i - 1);
            Row(PortfolioGuide.Size, "Map Size", new[] { "Any", "Small", "Medium", "Large", "Extra Large" },
                settings.Size + 1, i => settings.Size = i - 1);
            Row(PortfolioGuide.Forts, "Fort Distance", new[] { "Auto", "Close", "Medium", "Far", "Opposite Corners" },
                settings.Forts, i => settings.Forts = i);
            Row(PortfolioGuide.Routes, "Main Routes", new[] { "Varied", "Direct", "Crossroads", "Detours", "Island Links" },
                (int)settings.Routes, i => settings.Routes = (MainRoutes)i);
            Row(PortfolioGuide.Specialty, "Map Specialty", PortfolioSpecialties, (int)settings.Feature,
                i => settings.Feature = (Specialty)i, segmentsPerRow: 3);
            Row(PortfolioGuide.Bridges, "Bridges", new[] { "Auto", "None", "Intact", "Mixed", "Destroyed" },
                settings.Bridges, i => settings.Bridges = i);

            if (portfolioMoreOptions)
            {
                ReelLine(panel, "More options accent", 16, y, 3, 250, OzForkOptions.Accent);
                Row(PortfolioGuide.Shape, "Map Shape", new[] { "Auto", "Square", "Wide", "Tall" }, settings.Shape, i => settings.Shape = i);
                Row(PortfolioGuide.Sectors, "Territory Density", new[] { "Auto", "Few", "Standard", "Many" }, settings.Sectors + 1, i => settings.Sectors = i - 1);
                Row(PortfolioGuide.Rocks, "Rock Density", new[] { "Auto", "None", "Low", "Medium", "High" }, settings.Rocks + 1, i => settings.Rocks = i - 1);
                Label(panel, "Seed", 26, y + 9, 280, 21, OzUi.Ink);
                var input = Input(panel, "", 296, y, 645, portfolioSeed, value => portfolioSeed = value, 64);
                var placeholder = Label(input.transform, "Random", 12, 12, 612, 19, OzUi.Muted);
                placeholder.graphic.raycastTarget = false;
                input.placeholder = placeholder.graphic;
                PortfolioButton(panel, "Randomize", 949, y, 247, () =>
                {
                    portfolioSeed = NewPortfolioSeed();
                    dirty = true;
                }, height: 39);
                y += 50;
                Row(PortfolioGuide.Reference, "Reference Map", new[] { "None", "Random Reference", "Choose Map" }, (int)portfolioReferenceMode, i =>
                {
                    if (i == (int)PortfolioReferenceMode.Selected) OpenPortfolioReferenceGallery();
                    else portfolioReferenceMode = (PortfolioReferenceMode)i;
                });
            }

            BuildPortfolioSetupGuide(panel);
            PortfolioButton(panel, portfolioMoreOptions ? "Hide Options" : "More Options", 24, 733, 240,
                () =>
                {
                    portfolioMoreOptions = !portfolioMoreOptions;
                    if (!portfolioMoreOptions && portfolioGuide >= PortfolioGuide.Shape) portfolioGuide = PortfolioGuide.Planet;
                    dirty = true;
                }, height: 50, selectedChoice: portfolioMoreOptions);
            PortfolioButton(panel, "Full Random", 282, 733, 190, () =>
            {
                portfolioExampleIndex = 0;
                portfolioSettings = new DrawOptions();
                portfolioReferenceMode = PortfolioReferenceMode.None;
                portfolioReference = null;
                portfolioSeed = "";
                portfolioGuide = PortfolioGuide.Planet;
                portfolioStatus = "";
                dirty = true;
            }, height: 50);
            var conflict = settings.Conflict();
            string instruction = conflict ?? portfolioStatus;
            if (string.IsNullOrEmpty(instruction) && portfolioKeep.Count > 0)
                instruction = $"{portfolioKeep.Count} held / {portfolioDraw.Length - portfolioKeep.Count} open";
            if (!string.IsNullOrEmpty(instruction))
                Label(panel, instruction, 490, 748, portfolioEditingDraw ? 704 : 956, 17, conflict == null ? OzUi.Muted : OzUi.Amber);
            if (portfolioEditingDraw)
                PortfolioButton(panel, "BACK TO DRAW", 1208, 733, 240, ReturnToPortfolioDraw, height: 50);
            PortfolioButton(panel, portfolioKeep.Count > 0 ? "DRAW OPEN SLOTS" : "GENERATE 5 MAPS", 1468, 731, 300,
                () => StartPortfolioDraw(false), true, portfolioRoll == null && conflict == null &&
                portfolioKeep.Count < portfolioDraw.Length, height: 53);
        }

        void EditPortfolioDraw()
        {
            portfolioEditingDraw = true;
            OpenPortfolioPage(PortfolioPage.Setup);
        }

        void ReturnToPortfolioDraw()
        {
            portfolioEditingDraw = false;
            portfolioStatus = "";
            OpenPortfolioPage(PortfolioPage.Draw);
        }

        void BuildPortfolioSetupGuide(RectTransform panel)
        {
            var guide = PortfolioMat(panel, "Setup guide", 1245, 63, 522, 638).rectTransform;
            var settings = portfolioSettings;
            var topic = portfolioGuide;
            var (title, choice, help) = topic switch
            {
                PortfolioGuide.Size => ("Map Size", settings.Size + 1,
                    "Sets the size of the battlefield. Larger maps give armies more ground to cross between objectives. Dimensions are measured in tiles."),
                PortfolioGuide.Forts => ("Fort Distance", settings.Forts,
                    "Sets how far apart the players start. Compare the red and blue forts. Opposite Corners separates the bases along both axes."),
                PortfolioGuide.Routes => ("Main Routes", (int)settings.Routes,
                    "Direct links the fronts. Crossroads adds junctions. Detours go around obstacles. Island Links leads through island crossings."),
                PortfolioGuide.Specialty => ("Map Specialty", (int)settings.Feature, PortfolioSpecialtyHelp(settings.Feature)),
                PortfolioGuide.Bridges => ("Bridges", settings.Bridges,
                    "Intact bridges are usable at the start. A gap marks a destroyed bridge that needs a crane. Mixed allows both states in the same map."),
                PortfolioGuide.Shape => ("Map Shape", settings.Shape,
                    "Square keeps both axes similar. Wide extends the flanks. Tall adds depth between the ends. Read width before height."),
                PortfolioGuide.Sectors => ("Territory Density", settings.Sectors + 1,
                    "Few gives each sector more room. Many adds more capture points. Follow the dotted borders and count the flags."),
                PortfolioGuide.Rocks => ("Rock Density", settings.Rocks + 1,
                    "Low, Medium and High scale rock cover to dry land. Look for grenades on the approach and a faster route through the rocks."),
                PortfolioGuide.Reference => ("Reference Map", (int)portfolioReferenceMode,
                    "A reference guides road patterns, waterways, rock density and fort spacing. Explicit setup choices take priority."),
                _ => settings.Planet switch
                {
                    0 => ("Desert", 1, "Open sand leaves room to flank. Trace the roads around rock walls and look for dry approaches to the flags."),
                    1 => ("Volcanic", 2, "Lava blocks movement. Follow the solid ground between lava flows and check where bridges open a shorter route."),
                    2 => ("Arctic", 3, "Large lakes split the map. Look for pale ice along the shore and compare the routes around each bank."),
                    3 => ("Jungle", 4, "Marshes and winding channels break up the terrain. Look for narrow strips of dry ground between crossings."),
                    4 => ("City", 5, "Roads connect city blocks. Follow the canals to find bridges and check which junctions give access to both banks."),
                    _ => ("Any planet", 0, "The generator chooses a compatible planet from Desert, Volcanic, Arctic, Jungle and City. Click the example to inspect it.")
                }
            };
            Label(guide, title, 18, 15, 486, 22, OzUi.Ink);
            Hud.Label(guide, "What this setting does", help, 17, OzUi.Ink2).Body(18, 45, 486);
            PortfolioMat(guide, "Example frame", 16, 129, 490, 414);
            if (topic == PortfolioGuide.Reference && portfolioReferenceMode == PortfolioReferenceMode.Selected && portfolioReference != null)
            {
                var image = PortfolioReferenceImage(portfolioReference);
                if (image) DrawSetupExample(guide, image, portfolioReferenceMap);
                Label(guide, portfolioReference.Name + " / " + portfolioReference.Source, 18, 554, 486, 18, OzUi.Ink);
            }
            else
            {
                string key = $"{topic}-{choice}";
                if (settings.Planet >= 0 && topic != PortfolioGuide.Planet)
                {
                    bool islandExample = topic == PortfolioGuide.Routes && settings.Routes == MainRoutes.IslandLinks ||
                        topic == PortfolioGuide.Specialty && settings.Feature == Specialty.IslandOutposts;
                    if (topic == PortfolioGuide.Reference || islandExample && !IslandPlanet(settings.Planet))
                        key = $"Planet-{settings.Planet + 1}";
                    else if (settings.Planet > 0 || topic == PortfolioGuide.Bridges)
                    {
                        if (topic == PortfolioGuide.Size && choice == 0) key = "Size-2";
                        key += "-" + Planets[settings.Planet];
                    }
                }
                string[] variants = key switch
                {
                    "Planet-0" or "Reference-1" => new[] { "Planet-1", "Planet-2", "Planet-3", "Planet-4", "Planet-5" },
                    "Specialty-0" => new[] { "Specialty-2", "Specialty-3", "Specialty-4", "Specialty-5" },
                    _ => null
                };
                if (variants != null) key = variants[portfolioExampleIndex % variants.Length];
                if (key == "Reference-0") key = "Size-2";
                var example = PortfolioExample(key);
                if (example.Grid != null)
                {
                    DrawSetupExample(guide, example.Image, example.Grid);
                    string world = char.ToUpperInvariant(example.Grid.planet[0]) + example.Grid.planet.Substring(1);
                    Label(guide, world + " / Click to enlarge", 18, 554, 305, 16, OzUi.Ink2);
                    if (variants != null)
                        PortfolioButton(guide, "Next example", 331, 548, 172, () => portfolioExampleIndex++, height: 34);
                }
                else Label(guide, "Example unavailable", 34, 312, 454, 19, OzUi.Muted);
            }
            var markers = topic switch
            {
                PortfolioGuide.Bridges => new[] { (OzPortfolioMinimap.Marker.Bridge, "Bridge"), (OzPortfolioMinimap.Marker.Vehicle, "Vehicle") },
                PortfolioGuide.Rocks => new[] { (OzPortfolioMinimap.Marker.Rock, "Rock"), (OzPortfolioMinimap.Marker.Fort, "Fort") },
                PortfolioGuide.Specialty => settings.Feature switch
                {
                    Specialty.CarParks => new[] { (OzPortfolioMinimap.Marker.Vehicle, "Vehicle"), (OzPortfolioMinimap.Marker.Flag, "Flag") },
                    Specialty.BridgeWorks => new[] { (OzPortfolioMinimap.Marker.Bridge, "Bridge"), (OzPortfolioMinimap.Marker.Vehicle, "Vehicle") },
                    Specialty.IslandOutposts => new[] { (OzPortfolioMinimap.Marker.Flag, "Flag"), (OzPortfolioMinimap.Marker.Cannon, "Cannon") },
                    Specialty.FactoryComplexes => new[] { (OzPortfolioMinimap.Marker.Factory, "Factory"), (OzPortfolioMinimap.Marker.Repair, "Repair center") },
                    _ => new[] { (OzPortfolioMinimap.Marker.Flag, "Flag"), (OzPortfolioMinimap.Marker.Fort, "Fort") }
                },
                _ => new[] { (OzPortfolioMinimap.Marker.Fort, "Fort"), (OzPortfolioMinimap.Marker.Flag, "Flag") }
            };
            var tip = PortfolioLegendTip(guide, 14, 543, 494);
            for (int i = 0; i < markers.Length; i++)
            {
                var (marker, label) = markers[i];
                if (!portfolioLegendIcons.TryGetValue(marker, out var icon))
                    portfolioLegendIcons[marker] = icon = OzPortfolioMinimap.Legend(marker);
                var item = Hud.Img(guide, label, Color.clear);
                item.raycastTarget = true;
                var area = item.rectTransform.TL(18 + i * 242, 587, 230, 36);
                DrawPortfolioImage(area, icon, 0, 3, 30, 30);
                Label(area, label, 40, 9, 186, 16, OzUi.Ink2);
                AddLobbyTip(area, tip.Caption, PortfolioMarkerHelp(marker), tip.Popup);
            }
        }

        static (OzText Caption, GameObject Popup) PortfolioLegendTip(Transform parent, int x, int y, int width)
        {
            var popup = PortfolioMat(parent, "Symbol meaning", x, y, width, 40);
            var label = Hud.Label(popup.transform, "Meaning", "", 17, OzUi.Ink,0,OzStyle.Plain).At(10, 20, OzH.L, true, width - 20);
            SharpenReplayLabel(label);
            label.graphic.raycastTarget = false;
            popup.gameObject.SetActive(false);
            return (label, popup.gameObject);
        }

        static string PortfolioMarkerHelp(OzPortfolioMinimap.Marker marker) => marker switch
        {
            OzPortfolioMinimap.Marker.Fort => "A team starts here and must defend its fort.",
            OzPortfolioMinimap.Marker.Flag => "Capture this flag to control its territory.",
            OzPortfolioMinimap.Marker.Factory => "Produces robots or vehicles.",
            OzPortfolioMinimap.Marker.Radar => "Radar station.",
            OzPortfolioMinimap.Marker.Repair => "Repairs damaged vehicles.",
            OzPortfolioMinimap.Marker.Vehicle => "A vehicle. Neutral ones need a driver.",
            OzPortfolioMinimap.Marker.Cannon => "A stationary gun.",
            OzPortfolioMinimap.Marker.Squad => "A group of robots.",
            OzPortfolioMinimap.Marker.Grenades => "A crate of grenades or rockets.",
            OzPortfolioMinimap.Marker.Bridge => "A gap means the bridge needs repairs.",
            _ => "Rocks block movement until destroyed."
        };

        void DrawSetupExample(Transform parent, Texture2D image, ZMapData grid)
        {
            var texture = PortfolioHD(grid, grid);
            if (!grid.aiMap || portfolioHDFailed.Contains(grid)) texture = image;
            if (!texture)
            {
                Label(parent, "Preparing 3D terrain...", 24, 320, 474, 20, OzUi.Amber);
                return;
            }
            var display = DrawPortfolioImage(parent, texture, 24, 137, 474, 398);
            AttachPortfolioProbe(display, grid);
            var enlarge = display.gameObject.AddComponent<UnityEngine.UI.Button>();
            enlarge.transition = UnityEngine.UI.Selectable.Transition.None;
            enlarge.onClick.AddListener(() =>
            {
                portfolioExpandedExample = grid;
                SetPortfolioMinimapMaximized(true);
            });
        }

        (ZMapData Grid, Texture2D Image) PortfolioExample(string key)
        {
            if (portfolioExamples.TryGetValue(key, out var cached)) return cached;
            if (!portfolioExampleData) portfolioExampleData = Resources.Load<TextAsset>(PortfolioExamplePath + "GuideGrids");
            if (!portfolioExampleData) return default;
            using var stream = new MemoryStream(portfolioExampleData.bytes);
            using var reader = new BinaryReader(stream);
            while (stream.Position < stream.Length)
            {
                string name = reader.ReadString();
                int length = reader.ReadInt32();
                if (name != key) { stream.Position += length; continue; }
                using var gzip = new GZipStream(stream, CompressionMode.Decompress);
                using var json = new StreamReader(gzip);
                var grid = JsonUtility.FromJson<ZMapData>(json.ReadToEnd());
                if (portfolioExamples.Count >= 4)
                {
                    var oldest = portfolioExamples.First();
                    Destroy(oldest.Value.Image);
                    portfolioExamples.Remove(oldest.Key);
                }
                return portfolioExamples[key] = (grid, OzPortfolioMinimap.Build(grid, 1024));
            }
            return default;
        }

        static string PortfolioSpecialtyHelp(Specialty feature) => feature switch
        {
            Specialty.None => "Draw without a featured specialty.",
            Specialty.CarParks => "At least four neutral vehicles per park, with room to drive them out.",
            Specialty.BridgeWorks => "Repairable bridges, reachable cranes and useful shortcuts.",
            Specialty.IslandOutposts => "Island flags with a factory or neutral gun on the island.",
            Specialty.FactoryComplexes => "Contested sectors with a vehicle factory and a repair center.",
            _ => "Let the generator mix compatible map specialties."
        };

        OzAiMap[] PortfolioReferenceCatalog => portfolioReferenceCatalog ??=
            OzAiMapCatalog.OfficialSkirmishMaps.Concat(OzAiMapCatalog.SkirmishMaps)
                .Where(map => map.Starts == 2 && (!map.IsOfficial || OzAiMapCatalog.IsPreferredOfficialSelection(map.Id)) && HasSkirmishScene(map))
                .OrderBy(map => map.Id, StringComparer.Ordinal).ToArray();

        void OpenPortfolioReferenceGallery()
        {
            portfolioReferenceGallery = true;
            portfolioReferenceSaved = portfolioReference?.Source == "Maps Portfolio";
            onlineOfficial = portfolioReference == null || portfolioReference.Source == "OpenZ";
            onlineProposedMap = portfolioReference?.Id;
            onlineMapSize = 2;
            onlineMapPage = 0;
            onlineWorld = onlineMapSearch = "";
        }

        void ClosePortfolioReferenceGallery()
        {
            portfolioReferenceGallery = false;
            dirty = true;
        }

        void ChoosePortfolioReference(OzAiMap map) => PortfolioAction(() =>
        {
            var reference = new PortfolioReference(map.Id, map.Name, map.IsPortfolio ? "Maps Portfolio" : map.IsOfficial ? "OpenZ" : "AI Maps");
            if (!PortfolioReferenceImage(reference))
            {
                portfolioStatus = "That reference has no available two-player map data.";
                ClosePortfolioReferenceGallery();
                return;
            }
            portfolioReference = reference;
            portfolioReferenceMode = PortfolioReferenceMode.Selected;
            portfolioStatus = "";
            ClosePortfolioReferenceGallery();
        });
        IEnumerable<PortfolioReference> PortfolioReferences()
        {
            foreach (var map in PortfolioReferenceCatalog)
                yield return new PortfolioReference(map.Id, map.Name, map.IsOfficial ? "OpenZ" : "AI Maps");
        }

        static ZMapData PortfolioReferenceGrid(string id) => OzPortfolioLibrary.Find(id)?.grid ?? ReadRoomGrid(id);

        Texture2D PortfolioReferenceImage(PortfolioReference reference)
        {
            if (portfolioReferencePreviewId == reference.Id && portfolioReferencePreview) return portfolioReferencePreview;
            var grid = PortfolioReferenceGrid(reference.Id);
            var profile = ReferenceProfile.FromGrid(reference.Id, grid);
            if (profile == null) return null;
            if (portfolioReferencePreview) Destroy(portfolioReferencePreview);
            portfolioReferenceProfile = profile;
            portfolioReferencePreviewId = reference.Id;
            portfolioReferenceMap = grid;
            return portfolioReferencePreview = OzPortfolioMinimap.Build(grid, 1024);
        }

        bool TryResolvePortfolioReference(string seed, DrawOptions options, PortfolioReferenceMode mode,
            PortfolioReference selected, out PortfolioReference choice)
        {
            choice = null;
            if (mode == PortfolioReferenceMode.None) return true;
            if (mode == PortfolioReferenceMode.Selected)
            {
                choice = selected;
                if (choice == null || !PortfolioReferenceImage(choice)) return false;
                options.Reference = portfolioReferenceProfile;
                return true;
            }
            var catalog = PortfolioReferences().ToArray();
            if (catalog.Length == 0) return false;
            int start = ReferenceIndex(seed, catalog.Length);
            for (int i = 0; i < catalog.Length; i++)
            {
                var candidate = catalog[(start + i) % catalog.Length];
                options.Reference = ReferenceProfile.FromGrid(candidate.Id, PortfolioReferenceGrid(candidate.Id));
                if (options.Reference == null) continue;
                choice = candidate;
                return true;
            }
            return false;
        }

        static string NewPortfolioSeed() => Guid.NewGuid().ToString("N").Substring(0, 16);

        static string PortfolioDrawDetail(OzPortfolioMap map)
        {
            string world = char.ToUpperInvariant(map.grid.planet[0]) + map.grid.planet.Substring(1);
            string feature = map.generationFeature switch
            {
                "CarParks" => "Two vehicle parks",
                "BridgeWorks" => "Repairable bridges",
                "IslandOutposts" => "Island outposts",
                "FactoryComplexes" => "Factory and repair yards",
                _ => $"{map.grid.zones.Count} territories"
            };
            return world + " / " + feature;
        }
    }
}

// OpenZ-VK (GPL-3.0).
using System;
using System.Collections.Generic;
using System.Linq;
using System.Collections;
using System.Threading;
using System.Threading.Tasks;
using OpenZ.Sim;
using UnityEngine;
using static OpenZ.Sim.OzPortfolioGenerator;

namespace OpenZ.Multiplayer
{
    public sealed partial class DuelMenus
    {
        enum PortfolioReferenceMode { None, Random, Selected }
        enum PortfolioSetupPicker { None, Specialty, Reference }
        enum PortfolioGuide { Planet, Size, Forts, Routes, Specialty, Bridges, Shape, Sectors, Rocks, Reference }

        static readonly string[] PortfolioSpecialties =
            { "Varied", "None", "Car Parks", "Bridge Works", "Island Outposts", "Factory Complexes" };
        readonly DrawOptions portfolioSettings = new();
        DrawOptions portfolioAppliedSettings;
        bool portfolioMoreOptions, portfolioEditingDraw;
        string portfolioSeed = "";
        PortfolioGuide portfolioGuide;
        readonly Dictionary<(PortfolioGuide Topic, int Choice), (Texture2D Image, string Caption)> portfolioGuideExamples = new();
        Coroutine portfolioGuideWork;
        CancellationTokenSource portfolioGuideCancellation;
        (PortfolioGuide Topic, int Choice)? portfolioGuideRequest;
        PortfolioReferenceMode portfolioReferenceMode, portfolioAppliedReferenceMode;
        PortfolioSetupPicker portfolioSetupPicker;
        int portfolioReferencePage;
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
            var panel = PortfolioPanel("Map Setup", 60, 185, 1800, 805);
            Label(panel, "2 players", 1615, 17, 143, 20, OzUi.Muted);
            int y = 63;
            var settings = portfolioSettings;

            void GuideButton(PortfolioGuide topic, string title)
            {
                Label(panel, title, 26, y + 9, 280, 21, OzUi.Ink);
                PortfolioButton(panel, "?", 242, y + 5, 37, () => { portfolioGuide = topic; dirty = true; },
                    height: 29, selectedChoice: portfolioGuide == topic);
                ReelLine(panel, title + " divider", 26, y + 43, 1170, 1, PortfolioBorder);
            }

            void Row(PortfolioGuide topic, string title, string[] values, int active, Action<int> save)
            {
                GuideButton(topic, title);
                int width = (900 - (values.Length - 1) * 8) / values.Length;
                for (int i = 0; i < values.Length; i++)
                {
                    int option = i;
                    PortfolioButton(panel, values[i], 296 + i * (width + 8), y, width, () =>
                    {
                        save(option);
                        portfolioGuide = topic;
                        portfolioStatus = "";
                        dirty = true;
                    }, height: 39, selectedChoice: active == i);
                }
                y += 50;
            }

            void Picker(string title, string value, Action open)
            {
                GuideButton(PortfolioGuide.Specialty, title);
                PortfolioButton(panel, value + "  (Choose)", 296, y, 900, () =>
                {
                    portfolioGuide = PortfolioGuide.Specialty;
                    open();
                }, height: 39);
                y += 50;
            }

            Row(PortfolioGuide.Planet, "Planet", new[] { "Any", "Desert", "Volcanic", "Arctic", "Jungle", "City" },
                settings.Planet + 1, i => settings.Planet = i - 1);
            Row(PortfolioGuide.Size, "Map Size", new[] { "Any", "Small", "Medium", "Large", "Extra Large" },
                settings.Size + 1, i => settings.Size = i - 1);
            Row(PortfolioGuide.Forts, "Fort Distance", new[] { "Auto", "Close", "Medium", "Far", "Opposite Corners" },
                settings.Forts, i => settings.Forts = i);
            Row(PortfolioGuide.Routes, "Main Routes", new[] { "Varied", "Direct", "Crossroads", "Detours", "Island Links" },
                (int)settings.Routes, i => settings.Routes = (MainRoutes)i);
            Picker("Map Specialty", PortfolioSpecialties[(int)settings.Feature], () =>
            {
                portfolioSetupPicker = PortfolioSetupPicker.Specialty;
                dirty = true;
            });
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
                    if (i == (int)PortfolioReferenceMode.Selected)
                    {
                        portfolioReferencePage = 0;
                        portfolioSetupPicker = PortfolioSetupPicker.Reference;
                    }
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
            var conflict = settings.Conflict();
            string instruction = conflict ?? portfolioStatus;
            if (string.IsNullOrEmpty(instruction) && portfolioKeep.Count > 0)
                instruction = $"{portfolioKeep.Count} held / {portfolioDraw.Length - portfolioKeep.Count} open";
            if (!string.IsNullOrEmpty(instruction))
                Label(panel, instruction, 282, 748, portfolioEditingDraw ? 887 : 1040, 19, conflict == null ? OzUi.Muted : OzUi.Amber);
            if (portfolioEditingDraw)
                PortfolioButton(panel, "BACK TO DRAW", 1208, 733, 240, ReturnToPortfolioDraw, height: 50);
            PortfolioButton(panel, portfolioKeep.Count > 0 ? "DRAW OPEN SLOTS" : "GENERATE 5 MAPS", 1468, 731, 300,
                () => StartPortfolioDraw(false), true, portfolioRoll == null && conflict == null &&
                portfolioKeep.Count < portfolioDraw.Length, height: 53);
            if (portfolioSetupPicker != PortfolioSetupPicker.None) BuildPortfolioSetupPicker();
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
                    "Controls how many destructible rocks shape the battlefield. Dense clusters funnel traffic and give armies places to cut a new route."),
                PortfolioGuide.Reference => ("Reference Map", (int)portfolioReferenceMode,
                    "A reference guides road patterns, waterways, rock density and fort spacing. Explicit setup choices take priority."),
                _ => ("Planet", settings.Planet + 1,
                    "The biome shapes terrain and crossings. Look for lava on Volcanic maps, ice on Arctic maps, and canals on City maps.")
            };
            Label(guide, title, 18, 15, 486, 25, OzUi.Ink);
            Hud.Label(guide, "What this setting does", help, 19, OzUi.Ink2).Body(18, 49, 486);
            PortfolioMat(guide, "Example frame", 16, 129, 490, 414);
            if (topic == PortfolioGuide.Reference && portfolioReferenceMode == PortfolioReferenceMode.Selected && portfolioReference != null)
            {
                StopPortfolioGuide();
                DrawPortfolioImage(guide, PortfolioReferenceImage(portfolioReference), 24, 137, 474, 398);
                Label(guide, portfolioReference.Name + " / " + portfolioReference.Source, 18, 554, 486, 18, OzUi.Ink);
            }
            else
            {
                var key = topic == PortfolioGuide.Reference ? (PortfolioGuide.Planet, settings.Planet + 1) : (topic, choice);
                if (portfolioGuideExamples.TryGetValue(key, out var example))
                {
                    StopPortfolioGuide();
                    DrawPortfolioImage(guide, example.Image, 24, 137, 474, 398);
                    Label(guide, example.Caption, 18, 554, 486, 17, OzUi.Ink);
                }
                else
                {
                    if (portfolioGuideRequest != key)
                    {
                        StopPortfolioGuide();
                        portfolioGuideRequest = key;
                        portfolioGuideCancellation = new CancellationTokenSource();
                        portfolioGuideWork = StartCoroutine(BuildPortfolioExample(key, portfolioGuideCancellation.Token));
                    }
                    Label(guide, "Preparing example minimap", 34, 312, 454, 19, OzUi.Muted);
                }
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
            for (int i = 0; i < markers.Length; i++)
            {
                var (marker, label) = markers[i];
                if (!portfolioLegendIcons.TryGetValue(marker, out var icon))
                    portfolioLegendIcons[marker] = icon = OzPortfolioMinimap.Legend(marker);
                DrawPortfolioImage(guide, icon, 18 + i * 242, 590, 30, 30);
                Label(guide, label, 58 + i * 242, 596, 196, 16, OzUi.Muted);
            }
        }

        static DrawOptions PortfolioExampleOptions(PortfolioGuide topic, int choice)
        {
            var options = new DrawOptions { Planet = 0, Size = 1, Shape = 1, Sectors = 1, Rocks = 1, Feature = Specialty.None };
            switch (topic)
            {
                case PortfolioGuide.Planet: options.Planet = choice == 0 ? 0 : choice - 1; break;
                case PortfolioGuide.Size: options.Size = choice == 0 ? 1 : choice - 1; break;
                case PortfolioGuide.Forts: options.Forts = choice; break;
                case PortfolioGuide.Routes: options.Routes = (MainRoutes)choice; break;
                case PortfolioGuide.Specialty: options.Feature = choice == 0 ? Specialty.CarParks : (Specialty)choice; break;
                case PortfolioGuide.Bridges:
                    options.Planet = choice is 1 or 3 ? 0 : 4;
                    options.Bridges = choice == 0 ? 2 : choice;
                    if (choice >= 3) options.Feature = Specialty.BridgeWorks;
                    break;
                case PortfolioGuide.Shape: options.Shape = choice == 0 ? 1 : choice; break;
                case PortfolioGuide.Sectors:
                    options.Sectors = choice == 0 ? 1 : choice - 1;
                    if (options.Sectors == 2) options.Size = 2;
                    break;
                case PortfolioGuide.Rocks: options.Rocks = choice == 0 ? 2 : choice - 1; break;
            }
            return options;
        }

        static string PortfolioExampleSeed(PortfolioGuide topic, int choice) => (topic, choice) switch
        {
            (PortfolioGuide.Planet, 0 or 1) => "setup-guide-v2-2",
            (PortfolioGuide.Bridges, 3) => "setup-guide-v2-7",
            (PortfolioGuide.Sectors, 1) => "setup-guide-v2-3",
            (PortfolioGuide.Rocks, 0) => "setup-guide-v2-2",
            (PortfolioGuide.Rocks, 3) => "setup-guide-v2-29",
            _ => "setup-guide-v1"
        };

        IEnumerator BuildPortfolioExample((PortfolioGuide Topic, int Choice) key, CancellationToken stop)
        {
            var options = PortfolioExampleOptions(key.Topic, key.Choice);
            var task = Task.Run(() =>
            {
                try { return GenerateDraw(PortfolioExampleSeed(key.Topic, key.Choice), 0, options, stop); }
                catch (OperationCanceledException) { return null; }
                catch (Exception error) { Debug.LogException(error); return null; }
            });
            // Always yield before the coroutine can clear its own handle.
            do { yield return null; } while (!task.IsCompleted);
            Texture2D image = null;
            string caption = "Example unavailable";
            var map = task.Result;
            if (map != null)
            {
                var grid = map.grid;
                image = OzPortfolioMinimap.Build(grid, 1024);
                string detail = key.Topic switch
                {
                    PortfolioGuide.Rocks => grid.objects.Count(o => o.kind == "map_item:rock") + " rocks",
                    PortfolioGuide.Sectors => grid.zones.Count + " territories",
                    PortfolioGuide.Bridges => PortfolioBridgeSummary(grid),
                    _ => grid.width + " x " + grid.height + " tiles"
                };
                caption = "Example: " + PortfolioMapMeta(map) + "  |  " + detail;
            }
            if (portfolioGuideExamples.Count >= 8)
            {
                var old = portfolioGuideExamples.First();
                if (old.Value.Image) Destroy(old.Value.Image);
                portfolioGuideExamples.Remove(old.Key);
            }
            portfolioGuideExamples[key] = (image, caption);
            portfolioGuideWork = null;
            StopPortfolioGuide();
            PortfolioRefresh();
        }

        void StopPortfolioGuide()
        {
            if (portfolioGuideWork != null) StopCoroutine(portfolioGuideWork);
            portfolioGuideWork = null;
            portfolioGuideCancellation?.Cancel();
            portfolioGuideCancellation?.Dispose();
            portfolioGuideCancellation = null;
            portfolioGuideRequest = null;
        }

        static string PortfolioBridgeSummary(ZMapData grid)
        {
            var bridges = grid.objects.Where(o => o.ot == 2 && o.oid is 6 or 7).ToArray();
            int broken = bridges.Count(o => o.health_percent == 0);
            return bridges.Length == 0 ? "No bridges" : (bridges.Length - broken) + " intact / " + broken + " destroyed";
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

        void BuildPortfolioSetupPicker()
        {
            bool specialty = portfolioSetupPicker == PortfolioSetupPicker.Specialty;
            var modal = PortfolioPanel(specialty ? "Map Specialty" : "Choose a Reference Map", 405, 238, 1110, 638, true);
            if (specialty)
            {
                for (int i = 0; i < PortfolioSpecialties.Length; i++)
                {
                    var option = (Specialty)i;
                    int top = 60 + i * 72;
                    PortfolioButton(modal, PortfolioSpecialties[i], 24, top, 300, () =>
                    {
                        portfolioSettings.Feature = option;
                        portfolioSetupPicker = PortfolioSetupPicker.None;
                        dirty = true;
                    }, height: 51, selectedChoice: portfolioSettings.Feature == option);
                    Label(modal, PortfolioSpecialtyHelp(option), 350, top + 15, 726, 19, OzUi.Ink);
                }
            }
            else
            {
                var references = PortfolioReferences(includeSaved: true)
                    .OrderBy(item => item.Name, StringComparer.OrdinalIgnoreCase).ThenBy(item => item.Source, StringComparer.Ordinal)
                    .ThenBy(item => item.Id, StringComparer.Ordinal).ToArray();
                const int perPage = 8;
                int pages = Math.Max(1, (references.Length + perPage - 1) / perPage);
                portfolioReferencePage = Math.Min(portfolioReferencePage, pages - 1);
                var visible = references.Skip(portfolioReferencePage * perPage).Take(perPage).ToArray();
                for (int i = 0; i < visible.Length; i++)
                {
                    var reference = visible[i];
                    PortfolioButton(modal, reference.Name + "  /  " + reference.Source, 24, 61 + i * 56, 1060, () =>
                    {
                        if (!PortfolioReferenceImage(reference))
                        {
                            portfolioStatus = "That reference has no available two-player map data.";
                            portfolioSetupPicker = PortfolioSetupPicker.None;
                            dirty = true;
                            return;
                        }
                        portfolioReference = reference;
                        portfolioReferenceMode = PortfolioReferenceMode.Selected;
                        portfolioStatus = "";
                        portfolioSetupPicker = PortfolioSetupPicker.None;
                        dirty = true;
                    }, height: 47, selectedChoice: portfolioReference?.Id == reference.Id);
                }
                if (references.Length == 0) Label(modal, "No two-player maps are available.", 24, 74, 1062, 22, OzUi.Muted);
                PortfolioButton(modal, "Previous", 24, 551, 162, () => { portfolioReferencePage--; dirty = true; },
                    enabled: portfolioReferencePage > 0, height: 48);
                Label(modal, $"Page {portfolioReferencePage + 1} / {pages}", 208, 565, 207, 19, OzUi.Muted);
                PortfolioButton(modal, "Next", 414, 551, 162, () => { portfolioReferencePage++; dirty = true; },
                    enabled: portfolioReferencePage + 1 < pages, height: 48);
            }
            PortfolioButton(modal, "Cancel", 910, 551, 174,
                () => { portfolioSetupPicker = PortfolioSetupPicker.None; dirty = true; }, height: 48);
        }

        IEnumerable<PortfolioReference> PortfolioReferences(bool includeSaved)
        {
            portfolioReferenceCatalog ??= OzAiMapCatalog.OfficialSkirmishMaps.Concat(OzAiMapCatalog.SkirmishMaps)
                .Where(map => map.Starts == 2 && HasSkirmishScene(map))
                .OrderBy(map => map.Id, StringComparer.Ordinal).ToArray();
            foreach (var map in portfolioReferenceCatalog)
                yield return new PortfolioReference(map.Id, map.Name, map.IsOfficial ? "OpenZ" : "AI Maps");
            if (!includeSaved) yield break;
            foreach (var map in OzPortfolioLibrary.Entries)
                yield return new PortfolioReference(map.id, map.title, "Maps Portfolio");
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
            return portfolioReferencePreview = OzPortfolioMinimap.Build(grid, 512);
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
            var catalog = PortfolioReferences(includeSaved: false).ToArray();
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

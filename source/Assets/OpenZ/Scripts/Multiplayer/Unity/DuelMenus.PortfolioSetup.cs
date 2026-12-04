// OpenZ-VK (GPL-3.0).
using System;
using System.Collections.Generic;
using System.Linq;
using OpenZ.Sim;
using UnityEngine;
using static OpenZ.Sim.OzPortfolioGenerator;

namespace OpenZ.Multiplayer
{
    public sealed partial class DuelMenus
    {
        enum PortfolioReferenceMode { None, Random, Selected }
        enum PortfolioSetupPicker { None, Specialty, Reference }

        static readonly string[] PortfolioSpecialties =
            { "Varied", "None", "Car Parks", "Bridge Works", "Island Outposts", "Factory Complexes" };
        readonly DrawOptions portfolioSettings = new();
        DrawOptions portfolioAppliedSettings;
        bool portfolioMoreOptions, portfolioEditingDraw;
        string portfolioSeed = "", portfolioDrawSeed;
        string portfolioSeedNotice;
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

            void Row(string title, string[] values, int active, Action<int> save)
            {
                Label(panel, title, 26, y + 9, 280, 21, OzUi.Ink);
                ReelLine(panel, title + " divider", 26, y + 43, 1170, 1, PortfolioBorder);
                int width = (900 - (values.Length - 1) * 8) / values.Length;
                for (int i = 0; i < values.Length; i++)
                {
                    int option = i;
                    PortfolioButton(panel, values[i], 296 + i * (width + 8), y, width, () =>
                    {
                        save(option);
                        portfolioStatus = "";
                        dirty = true;
                    }, height: 39, selectedChoice: active == i);
                }
                y += 50;
            }

            void Picker(string title, string value, Action open)
            {
                Label(panel, title, 26, y + 9, 280, 21, OzUi.Ink);
                ReelLine(panel, title + " divider", 26, y + 43, 1170, 1, PortfolioBorder);
                PortfolioButton(panel, value + "  (Choose)", 296, y, 900, open, height: 39);
                y += 50;
            }

            Row("Planet", new[] { "Any", "Desert", "Volcanic", "Arctic", "Jungle", "City" },
                settings.Planet + 1, i => settings.Planet = i - 1);
            Row("Map Size", new[] { "Any", "Small", "Medium", "Large", "Extra Large" },
                settings.Size + 1, i => settings.Size = i - 1);
            Row("Fort Distance", new[] { "Auto", "Close", "Medium", "Far", "Opposite Corners" },
                settings.Forts, i => settings.Forts = i);
            Row("Main Routes", new[] { "Varied", "Direct", "Crossroads", "Detours", "Island Links" },
                (int)settings.Routes, i => settings.Routes = (MainRoutes)i);
            Picker("Map Specialty", PortfolioSpecialties[(int)settings.Feature], () =>
            {
                portfolioSetupPicker = PortfolioSetupPicker.Specialty;
                dirty = true;
            });
            Row("Bridges", new[] { "Auto", "None", "Intact", "Mixed", "Destroyed" },
                settings.Bridges, i => settings.Bridges = i);

            if (portfolioMoreOptions)
            {
                ReelLine(panel, "More options accent", 16, y, 3, 250, OzForkOptions.Accent);
                Row("Map Shape", new[] { "Auto", "Square", "Wide", "Tall" }, settings.Shape, i => settings.Shape = i);
                Row("Territory Density", new[] { "Auto", "Few", "Standard", "Many" }, settings.Sectors + 1, i => settings.Sectors = i - 1);
                Row("Rock Density", new[] { "Auto", "None", "Low", "Medium", "High" }, settings.Rocks + 1, i => settings.Rocks = i - 1);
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
                Row("Reference Map", new[] { "None", "Random Reference", "Choose Map" }, (int)portfolioReferenceMode, i =>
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
                () => { portfolioMoreOptions = !portfolioMoreOptions; dirty = true; }, height: 50, selectedChoice: portfolioMoreOptions);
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
            var guide = PortfolioMat(panel, "Setup guide", 1245, 63, 522, 455).rectTransform;
            if (portfolioReferenceMode == PortfolioReferenceMode.Selected && portfolioReference != null)
            {
                var reference = portfolioReference;
                Label(guide, "Reference Preview", 14, 14, 494, 25, OzUi.Ink);
                Hud.Label(guide, "Reference description", "New layouts vary the terrain, routes and positions around the reference idea.",
                    20, OzUi.Muted).Body(14, 49, 494);
                var preview = PortfolioReferenceImage(reference);
                if (preview) DrawPortfolioImage(guide, preview, 13, 114, 494, 290);
                Label(guide, reference.Name + " / " + reference.Source, 14, 416, 494, 18, OzUi.Ink);
                return;
            }
            if (portfolioReferenceMode == PortfolioReferenceMode.Random)
            {
                Label(guide, "Random Reference", 14, 14, 494, 25, OzUi.Ink);
                Hud.Label(guide, "Reference description", "The draw uses a seed to pick an existing two-player map as inspiration.",
                    20, OzUi.Muted).Body(14, 49, 494);
                DrawPortfolioImage(guide, PortfolioExample("Planet", portfolioSettings.Planet + 1), 13, 114, 494, 290);
                return;
            }
            var feature = portfolioSettings.Feature;
            Label(guide, feature is Specialty.Varied or Specialty.None ? "Map Specialty" : PortfolioSpecialties[(int)feature],
                14, 14, 494, 25, OzUi.Ink);
            Hud.Label(guide, "Specialty description", PortfolioSpecialtyHelp(feature), 20, OzUi.Muted).Body(14, 49, 494);
            var (setting, example) = feature switch
            {
                Specialty.CarParks => ("Car parks", 4),
                Specialty.BridgeWorks => ("Bridges", 4),
                Specialty.IslandOutposts => ("Infantry-only objectives", 3),
                Specialty.FactoryComplexes => ("Factory density", 3),
                _ => ("Planet", portfolioSettings.Planet + 1)
            };
            DrawPortfolioImage(guide, PortfolioExample(setting, example), 13, 114, 494, 290);
            Label(guide, "Example layout", 14, 416, 494, 17, OzUi.Muted);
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

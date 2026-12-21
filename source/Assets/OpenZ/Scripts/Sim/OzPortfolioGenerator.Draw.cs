// OpenZ-VK (GPL-3.0).
using System;
using System.Linq;
using System.Threading;

namespace OpenZ.Sim
{
    internal static partial class OzPortfolioGenerator
    {
        internal enum MainRoutes { Varied, Direct, Crossroads, Detours, IslandLinks }
        internal enum Specialty { Varied, None, CarParks, BridgeWorks, IslandOutposts, FactoryComplexes }

        internal sealed class DrawOptions
        {
            internal int Planet = -1, Size = -1, Forts, Bridges, Shape, Sectors = -1, Rocks = -1;
            internal MainRoutes Routes;
            internal Specialty Feature;
            internal ReferenceProfile Reference;

            internal bool RequiresIslands => Routes == MainRoutes.IslandLinks || Feature == Specialty.IslandOutposts;
            internal DrawOptions Copy() => (DrawOptions)MemberwiseClone();
            internal string Conflict()
            {
                if (Feature == Specialty.BridgeWorks && Bridges is 1 or 2)
                    return "Bridge Works requires Auto, Mixed or Destroyed bridges.";
                if (Routes == MainRoutes.IslandLinks && Feature == Specialty.BridgeWorks)
                    return "Island Links need intact bridges. Choose a different specialty for this route.";
                if (!RequiresIslands) return null;
                if (Planet >= 0 && !IslandPlanet(Planet))
                    return "Island Links and Island Outposts are available on Desert, Arctic and City maps.";
                if (Forts == 1)
                    return "Island Links and Island Outposts need more room between forts. Choose Auto, Medium, Far or Opposite Corners.";
                if (Bridges != 0 && Bridges != 2)
                    return "Island Links and Island Outposts require Auto or Intact bridges.";
                if (Sectors == 2 || Size == 0 || Size == 1 && Shape == 3)
                    return "Island routes need more land. Increase map size or reduce territory density.";
                return null;
            }
        }

        internal sealed class ReferenceProfile
        {
            internal readonly string Id;
            internal readonly int Roads, Rocks, Forts, Wet, WetPattern;
            internal readonly bool Junctions;
            internal readonly Specialty Feature;

            ReferenceProfile(string id, int roads, int rocks, int forts, int wet, int wetPattern, bool junctions, Specialty feature)
            {
                Id = id;
                Roads = roads;
                Rocks = rocks;
                Forts = forts;
                Wet = wet;
                WetPattern = wetPattern;
                Junctions = junctions;
                Feature = feature;
            }

            internal static ReferenceProfile FromGrid(string id, ZMapData grid)
            {
                if (grid?.objects == null || grid.zones == null || grid.classes == null ||
                    grid.width <= 0 || grid.height <= 0 || (long)grid.width * grid.height != grid.classes.Length) return null;
                var forts = grid.objects.Where(item => item.ot == 2 && item.oid <= 1).ToArray();
                if (forts.Length != 2) return null;
                int roadShare = grid.classes.Count(tile => tile == (int)ZClass.Road) * 100 / grid.classes.Length;
                int dry = grid.classes.Count(tile => tile <= (int)ZClass.Road);
                int rockShare = grid.objects.Count(item => item.ot == 7 && item.oid == 1) * 10000 / Math.Max(1, dry);
                var wetRows = new int[grid.height];
                var wetColumns = new int[grid.width];
                int junctions = 0;
                for (int tile = 0; tile < grid.classes.Length; tile++)
                {
                    int x = tile % grid.width, y = tile / grid.width;
                    if (grid.classes[tile] is (int)ZClass.Water or (int)ZClass.DeepWater || grid.HasLava && grid.lava[tile] > 0)
                    {
                        wetRows[y]++;
                        wetColumns[x]++;
                    }
                    if (x >= 4 && x < grid.width - 4 && y >= 4 && y < grid.height - 4 &&
                        grid.classes[tile] == (int)ZClass.Road && grid.classes[tile - 4] == (int)ZClass.Road &&
                        grid.classes[tile + 4] == (int)ZClass.Road && grid.classes[tile - 4 * grid.width] == (int)ZClass.Road &&
                        grid.classes[tile + 4 * grid.width] == (int)ZClass.Road)
                        junctions++;
                }
                int wetShare = wetRows.Sum() * 100 / grid.classes.Length;
                bool channel = wetRows.Max() * 2 > grid.width || wetColumns.Max() * 2 > grid.height;
                double dx = (forts[0].x - forts[1].x) / (double)grid.width;
                double dy = (forts[0].y - forts[1].y) / (double)grid.height;
                double separation = Math.Sqrt(dx * dx + dy * dy);
                var pickups = grid.objects.Where(item => item.ot == 4 && item.oid != 6 &&
                    ZMapData.ParseOwner(item.owner) == Team.Neutral).ToArray();
                bool InZone(ZMapData.Zone zone, ZMapData.Obj item) => item.x >= zone.x && item.y >= zone.y &&
                    item.x < zone.x + zone.w && item.y < zone.y + zone.h;
                var feature = Specialty.None;
                if (grid.zones.Any(zone => pickups.Count(item => InZone(zone, item)) >= 4))
                    feature = Specialty.CarParks;
                else if (grid.objects.Count(item => item.ot == 2 && item.oid is 6 or 7 && item.health_percent == 0) >= 2 &&
                    grid.objects.Any(item => item.ot == 4 && item.oid == 6))
                    feature = Specialty.BridgeWorks;
                else if (grid.zones.Any(zone => grid.objects.Count(item => item.ot == 2 && item.oid is >= 2 and <= 5 &&
                    InZone(zone, item)) >= 2))
                    feature = Specialty.FactoryComplexes;
                return new ReferenceProfile(id, roadShare < 6 ? 0 : roadShare < 10 ? 1 : 2,
                    rockShare < 180 ? 1 : rockShare < 380 ? 2 : 3,
                    separation < .46 ? 1 : separation < .7 ? 2 : separation < .98 ? 3 : 4,
                    wetShare < 8 ? 0 : wetShare < 17 ? 1 : 2, channel ? 2 : 1, junctions >= 12, feature);
            }
        }

        internal const int ReelSeconds = 20;

        internal static OzPortfolioMap GenerateDraw(string seed, int slot, DrawOptions options, CancellationToken stop,
            bool keepSearching = false, Action<OzPortfolioMap> keepAlternative = null)
        {
            if (keepSearching && !stop.CanBeCanceled) throw new ArgumentException("An interactive draw needs cancellation.", nameof(stop));
            string conflict = options.Conflict();
            if (conflict != null) throw new ArgumentException(conflict, nameof(options));
            var reference = options.Reference;
            string recipe = FormattableString.Invariant(
                $"portfolio-draw-v3/{slot}/{options.Planet}/{options.Size}/{options.Forts}/{(int)options.Routes}/{(int)options.Feature}/{options.Bridges}/{options.Shape}/{options.Sectors}/{options.Rocks}");
            if (reference != null) recipe += FormattableString.Invariant(
                $"/{reference.Id}/{reference.Roads}/{reference.Rocks}/{reference.Forts}/{reference.Wet}/{reference.WetPattern}/{reference.Junctions}/{(int)reference.Feature}");
            // Use one seeded permutation for the batch, including independent rerolls of a slot.
            // Avoid bias towards biomes whose plans are cheaper to satisfy.
            int preferredPlanet = -1;
            if (options.Planet < 0 && reference == null)
            {
                var planets = Enumerable.Range(0, Planets.Length).Where(p => !options.RequiresIslands || IslandPlanet(p)).ToArray();
                var shuffle = new RandomSeed(seed + "/portfolio-worlds-v1");
                for (int i = planets.Length - 1; i > 0; i--)
                {
                    int j = shuffle.Next(i + 1);
                    (planets[i], planets[j]) = (planets[j], planets[i]);
                }
                preferredPlanet = planets[slot % planets.Length];
            }
            int offset = new RandomSeed(seed + "/portfolio-fronts-v1").Next(5);
            var map = Generate(seed + "/" + recipe, null, stop, false, slot == 0, options, preferredPlanet,
                (Front)((slot + offset) % 5), keepSearching, keepAlternative == null ? null : candidate =>
                {
                    candidate.generationBatchSeed = seed;
                    keepAlternative(candidate);
                });
            map.generationBatchSeed = seed;
            return map;
        }

        internal static int ReferenceIndex(string seed, int count) =>
            new RandomSeed(seed + "/portfolio-reference-v1").Next(count);

        internal static bool IslandPlanet(int planet) => Planets[planet] is "desert" or "arctic" or "city";

        static Settings DrawSettings(RandomSeed random, DrawOptions options, int preferredPlanet)
        {
            var settings = RandomSettings(random);
            settings.portfolioDraw = true;
            settings.automaticRocks = options.Rocks < 0 && options.Reference == null;
            settings.planet = options.Planet >= 0 ? options.Planet : preferredPlanet >= 0 ? preferredPlanet : settings.planet;
            settings.size = options.Size >= 0 ? options.Size : settings.size;
            settings.shape = options.Shape == 0 ? settings.shape : options.Shape;
            if (options.Sectors >= 0) settings.sectors = options.Sectors;
            else if (settings.size == 0) settings.sectors = Math.Min(1, settings.sectors);
            settings.rocks = options.Rocks < 0 ? settings.rocks : options.Rocks;
            settings.mainRoutes = options.Routes;
            if (options.Routes == MainRoutes.Direct) settings.route = 1;
            if (options.Routes == MainRoutes.Detours) settings.route = 2;
            settings.bridges = options.Bridges != 0 ? options.Bridges : Planets[settings.planet] switch
            {
                "city" => random.Next(3) == 0 ? 4 : 2,
                "jungle" => random.Next(4) switch { 0 => 1, 1 => 2, _ => 4 },
                _ => new[] { 1, 2, 4 }[random.Next(3)]
            };

            var reference = options.Reference;
            if (reference == null && Planets[settings.planet] == "arctic")
            {
                // Leave two dry banks around the large lakes. Prefer fewer, wider
                // sectors where automatic choices would divide a lake into empty parcels.
                if (options.Sectors < 0 && settings.sectors == 2 && random.Next(4) != 0) settings.sectors = 1;
                if (options.Size < 0 && settings.size == 0 && random.Next(3) != 0) settings.size = 1 + random.Next(3);
                if (options.Bridges == 0 && settings.bridges == 4 && random.Next(2) == 0) settings.bridges = 2;
            }
            if (reference != null)
            {
                if (random.Next(4) != 0) settings.roads = Vary(reference.Roads, 0, 2);
                if (options.Forts == 0 && random.Next(4) != 0) settings.forts = Vary(reference.Forts, 1, 4);
                if (options.Rocks < 0 && random.Next(4) != 0) settings.rocks = Vary(reference.Rocks, 2, 4);
                if (random.Next(4) != 0)
                {
                    settings.wet = Vary(reference.Wet, 0, 2);
                    settings.wetPatterns = reference.WetPattern | (random.Next(2) == 0 ? 4 : 0);
                }
                settings.referenceJunctions = reference.Junctions && random.Next(4) != 0;
            }
            if (options.Forts != 0) settings.forts = options.Forts;
            var feature = options.Feature;
            if (feature == Specialty.Varied)
            {
                var available = new[] { Specialty.None, Specialty.CarParks, Specialty.BridgeWorks, Specialty.IslandOutposts, Specialty.FactoryComplexes }
                    .Where(CanUse).ToArray();
                feature = reference?.Feature is Specialty preferred && preferred != Specialty.None && CanUse(preferred)
                    ? preferred : random.Next(3) == 0 ? available[random.Next(available.Length)] : Specialty.None;
            }
            settings.specialty = feature;
            if (feature == Specialty.BridgeWorks && options.Bridges == 0)
                settings.bridges = 4;
            if (options.RequiresIslands || feature == Specialty.IslandOutposts)
            {
                if (!IslandPlanet(settings.planet))
                    settings.planet = new[] { 0, 2, 4 }[random.Next(3)];
                if (options.Size < 0) settings.size = Math.Max(1, settings.size);
                if (options.Shape == 0 && settings.size == 1 && settings.shape == 3) settings.shape = 1 + random.Next(2);
                settings.sectors = Math.Min(1, settings.sectors);
                settings.bridges = 2;
                settings.forts = Math.Max(2, settings.forts);
            }
            settings.shoreYards = feature == Specialty.CarParks && reference?.Feature == Specialty.CarParks;
            return settings;

            int Vary(int value, int minimum, int maximum) =>
                Math.Max(minimum, Math.Min(maximum, value + random.Next(3) - 1));
            bool CanUse(Specialty candidate) => candidate switch
            {
                Specialty.BridgeWorks => options.Bridges is 0 or 3 or 4 && !options.RequiresIslands,
                Specialty.IslandOutposts => IslandPlanet(settings.planet) &&
                    options.Bridges is 0 or 2 && options.Sectors < 2 && options.Size != 0 && options.Forts != 1 &&
                    (options.Size != 1 || options.Shape != 3),
                _ => true
            };
        }

        sealed partial class Layout
        {
            ZMapData.Zone featuredSector;
            internal string Feature => settings.portfolioDraw ? settings.specialty switch
            {
                Specialty.CarParks => "CarParks",
                Specialty.BridgeWorks => "BridgeWorks",
                Specialty.IslandOutposts => "IslandOutposts",
                Specialty.FactoryComplexes => "FactoryComplexes",
                _ => ""
            } : null;

            bool ValidateSpecialty()
            {
                switch (settings.specialty)
                {
                    case Specialty.CarParks:
                        return featuredSector != null && PairedFeatureSectors().All(zone => map.objects.Count(item =>
                            item.ot == 4 && item.oid != 6 && item.owner == "neutral" && Inside(zone, item.x, item.y)) >= 4);
                    case Specialty.BridgeWorks:
                        return Bridges.Any(bridge => bridge.health_percent == 0);
                    case Specialty.IslandOutposts:
                        return UsesIslandHubs && islandHubs.Any(hub =>
                            map.objects.Any(item => item.kind == "map_item:flag" && hub.Contains(item.x, item.y)) &&
                            map.objects.Any(item => (item.kind == "building:robot_factory" || item.ot == 3 && item.owner == "neutral") &&
                                hub.Contains(item.x, item.y)));
                    case Specialty.FactoryComplexes:
                        return featuredSector != null && PairedFeatureSectors().All(zone =>
                            map.objects.Any(item => item.kind == "building:vehicle_factory" && Inside(zone, item.x, item.y)) &&
                            map.objects.Any(item => item.kind == "building:repair" && Inside(zone, item.x, item.y)));
                    default:
                        return true;
                }
            }

            ZMapData.Zone[] PairedFeatureSectors() => new[]
            {
                featuredSector,
                new ZMapData.Zone { x = w - featuredSector.x - featuredSector.w, y = h - featuredSector.y - featuredSector.h,
                    w = featuredSector.w, h = featuredSector.h }
            };
        }
    }
}

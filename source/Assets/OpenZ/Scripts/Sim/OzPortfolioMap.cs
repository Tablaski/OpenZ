// OpenZ-VK (GPL-3.0).
using System;
using System.Collections.Generic;
using System.Linq;
using OpenZ.Multiplayer;

namespace OpenZ.Sim
{
    [Serializable]
    internal sealed class OzPortfolioMap
    {
        internal const int CurrentSchema = 1;
        internal const int TerrainVersion = 5;
        internal const int GeneratedIceTile = 246;
        internal const int GeneratedJungleRavineFloor = -2;
        internal const int JungleForest = -3;
        // Stable portfolio-only tile codes. The order of buttons is independent of saved IDs.
        internal sealed class Detail
        {
            internal readonly int Code, Plant;
            internal readonly string Label, Model;
            internal readonly float Scale;
            internal Detail(int code,string label,string model,float scale=1,int plant=-1)
            {Code=code;Label=label;Model=model;Scale=scale;Plant=plant;}
        }
        static readonly Dictionary<string,Detail[]> Palettes=new()
        {
            ["desert"]=new Detail[]{
                new(-100,"Shrub","SD1_Shrub"),new(-101,"Cactus A","SD1_CactusA"),
                new(-102,"Cactus B","SD1_CactusB"),new(-103,"Palm","SD1_PalmA"),
                new(-104,"Stone A","SD1_StoneA"),new(-105,"Stone B","SD1_StoneB")},
            ["volcanic"]=new Detail[]{
                new(-110,"V01","V01",.56f),new(-111,"V02","V02",.56f),
                new(-112,"Cone","L07_BrownCone_1",.39f),new(-113,"Pillars","L07_GreyPillars_1",.39f)},
            ["arctic"]=new Detail[]{
                new(-120,"Pine","pine",.75f),new(-121,"Low pine","small",.57f),new(-122,"Boulder","boulder",.57f)},
            ["city"]=new Detail[]{
                new(-130,"Concrete","slab"),new(-131,"C04","C04",.86f),new(-132,"C06","C06",.86f),
                new(-133,"C09","C09",.86f),new(-134,"Container A","L18C_Container_A"),new(-135,"Container B","L18C_Container_B")},
            ["jungle"]=new Detail[]{
                new(-140,"Reeds",null,.57f,2),new(-141,"Foliage A",null,.44f,3),
                new(-142,"Foliage B",null,.44f,4),new(-143,"Bush",null,.52f,7),
                new(-144,"Tree A",null,.52f,9),new(-145,"Tree B",null,.52f,10)}
        };
        internal static Detail[] Palette(string planet)=>planet!=null&&Palettes.TryGetValue(planet,out var items)?items:Array.Empty<Detail>();
        internal static Detail DetailAt(ZMapData map,int index)
        {
            if(map.tiles?.Length!=map.classes.Length||map.tiles[index]>-100)return null;
            foreach(var item in Palette(map.planet))if(item.Code==map.tiles[index])return item;
            return null;
        }
        public int schema = CurrentSchema;
        public string id, title, seed;
        public string generationStyle;
        public string generationPlan;
        public string generationFeature, generationReference, generationBatchSeed;
        public CannonGuard[] cannonGuards;
        public ZMapData grid;
        public int builtWith, matches;
        public bool favorite;
        public bool authoredPickups;
        public bool fromGameMap;

        // ReadRoomGrid returns a fresh grid. Keep the draft outside the library until Save As.
        internal static OzPortfolioMap GameDraft(string sourceId, string title, ZMapData grid)
        {
            if (grid == null) throw new InvalidOperationException("Map data unavailable.");
            grid.file = "PMdraft";
            grid.aiMap = grid.skirmish = true;
            grid.heroes = null;
            grid.objects.RemoveAll(o => o.kind.StartsWith("map_item:map_object", StringComparison.Ordinal));
            foreach (var o in grid.objects)
            {
                // Original maps leave unused building fields uninitialized.
                if (o.ot != 2) o.blevel = 0;
                if (o.kind != "building:bridge_vert" && o.kind != "building:bridge_horz") o.extra_links = 0;
                if (o.owner == "null") o.owner = "neutral";
                if (o.kind == "vehicle:mtank") o.kind = "vehicle:medium";
            }
            // Native tile indices are not portfolio brush codes.
            grid.tiles = new int[grid.classes.Length];
            if (grid.HasIce)
                for (int i = 0; i < grid.tiles.Length; i++)
                    if (grid.ice[i] == 3) grid.tiles[i] = ZMapData.FreshIce;
            if (!ValidGrid(grid, true))
            {
                if (grid.objects.Any(o => o.extra_links > 30))
                    throw new InvalidOperationException("A bridge exceeds the portfolio length limit.");
                if (grid.objects.Any(o => o.kind == "building:fort_front" && o.owner != "blue" ||
                    o.kind == "building:fort_back" && o.owner != "red"))
                    throw new InvalidOperationException("Fort orientations are incompatible with Maps Portfolio.");
                throw new InvalidOperationException("The territory or object layout is incompatible with Maps Portfolio.");
            }
            return new OzPortfolioMap { title = title, seed = sourceId, grid = grid,
                authoredPickups = true, fromGameMap = true };
        }
        public int factoryLevel, vehicleChoice;
        public int vehicleFactoryLevel, robotFactoryLevel, fortLevel;
        public int[] startingVehicles;
        public int[] fortTurrets = new int[4];
        public bool fixedTurretMounts;
        public string[] fortTurretSlots, startingVehicleSlots;
        public int[] scores = new int[3];

        internal static readonly string[] CannonTypes = { "gatling", "gun", "howitzer", "missile_cannon" };
        internal static readonly int[] CannonAttackRadius = { 120, 128, 200, 144 };
        [Serializable]
        internal sealed class CannonGuard
        {
            public int cannonX, cannonY, engagementX, engagementY, protectedX, protectedY;
            public bool besideFlag;
        }
        internal static readonly string[] VehicleTypes = { "jeep", "light", "medium", "heavy", "apc", "missile_launcher", "crane" };
        internal static readonly string[] StartingVehicleTypes = DuelRules.AllowedExtras.Where(type =>
            !ZBuildLists.IsRobot(type) && !ZBuildLists.IsCannon(type) && type != "heroes").ToArray();
        internal static readonly string[] StartingArmyTypes = DuelRules.AllowedExtras.Where(type =>
            !ZBuildLists.IsCannon(type)).ToArray();
        internal static bool HasArmySlots(string[] slots) => slots?.Length is 4 or 8;
        internal static string[] TeamSlots(string[] slots, bool blue) =>
            slots.Skip(blue && slots.Length == 8 ? 4 : 0).Take(4).ToArray();
        internal bool HasFortTurretSlots => HasArmySlots(fortTurretSlots);
        internal bool HasStartingVehicleSlots => HasArmySlots(startingVehicleSlots);
        internal bool SuppressedBySlots(ZMapData.Obj obj) => HasStartingVehicleSlots &&
            (obj.ot == 4 || startingVehicleSlots.Length == 8 && obj.Category == "robot") &&
            (obj.owner == "red" || obj.owner == "blue");
        internal bool EditorOnly => grid?.objects?.Count(o => o?.ot == 2 && o.oid < 2) > 2;
        internal bool Playable => builtWith == TerrainVersion && !EditorOnly;
        internal bool HasSeparateDefaults => vehicleFactoryLevel != 0 || robotFactoryLevel != 0 || fortLevel != 0 ||
            startingVehicles?.Any(choice => choice != 0) == true;

        internal (int Vehicles, int Robots, int Fort) FactoryOverrides =>
            (vehicleFactoryLevel == 0 ? factoryLevel : vehicleFactoryLevel,
             robotFactoryLevel == 0 ? factoryLevel : robotFactoryLevel, fortLevel);

        internal HashSet<string> ProductionChoices(int vehicleTech = 0, int robotTech = 0)
        {
            var levels = grid.FactoryTech();
            var tech = FactoryOverrides;
            // Match the lobby overrides applied by ZWorld.ApplyMapFactoryTech.
            if (vehicleTech > 0 && levels.Vehicles > 0) tech.Vehicles = tech.Fort = vehicleTech;
            if (robotTech > 0 && levels.Robots > 0) tech.Robots = robotTech;
            var units = new HashSet<string>(StringComparer.Ordinal);
            void Add(string producer, int original, int level)
            {
                if (original > 0) units.UnionWith(ZBuildLists.For(producer,(level > 0 ? level : original) - 1));
            }
            Add("fort_front",levels.Fort,tech.Fort);
            Add("robot_factory",levels.Robots,tech.Robots);
            Add("vehicle_factory",levels.Vehicles,tech.Vehicles);
            return units;
        }

        internal static string[] AvailableSlots(string[] slots, HashSet<string> production) =>
            slots?.Select(type => production.Contains(type) ? type : "").ToArray();

        internal void ApplyDeploymentTech()
        {
            var production = ProductionChoices();
            fortTurretSlots = AvailableSlots(fortTurretSlots,production);
            startingVehicleSlots = AvailableSlots(startingVehicleSlots,production);
        }

        internal OzPortfolioMap CopyForDefaults()
        {
            var copy = (OzPortfolioMap)MemberwiseClone();
            (copy.vehicleFactoryLevel, copy.robotFactoryLevel, copy.fortLevel) = FactoryOverrides;
            copy.factoryLevel = 0;
            copy.fortTurrets = (int[])fortTurrets.Clone();
            copy.startingVehicles = startingVehicles == null ? null : (int[])startingVehicles.Clone();
            return copy;
        }

        internal static (int Blue, int Red)[] VehicleSlots(ZMapData map)
        {
            var slots = new List<(int Blue, int Red)>();
            var red = Enumerable.Range(0, map.objects.Count)
                .Where(i => map.objects[i].ot == 4 && map.objects[i].owner == "red").ToList();
            for (int i = 0; i < map.objects.Count; i++)
            {
                var vehicle = map.objects[i];
                if (vehicle.ot != 4 || vehicle.owner != "blue") continue;
                int match = red.FindIndex(j => map.objects[j].x == map.width - vehicle.x - 2 &&
                    map.objects[j].y == map.height - vehicle.y - 2);
                slots.Add((i, match < 0 ? -1 : red[match]));
                if (match >= 0) red.RemoveAt(match);
            }
            foreach (int i in red) slots.Add((-1, i));
            return slots.ToArray();
        }

        internal int VehicleOverride(int slot) => startingVehicles != null && slot < startingVehicles.Length
            ? startingVehicles[slot] : vehicleChoice;

        internal static (int X, int Y) TurretTile(ZMapData.Obj fort, int slot)
        {
            // The blue fort faces south and the red fort faces north.
            int mount = fort.kind == "building:fort_front" ? 3 - slot : slot;
            return (fort.x + (mount % 2 == 0 ? 1 : 7), fort.y + (mount < 2 ? 0 : 3));
        }

        internal int OriginalTurret(string owner, int slot)
        {
            var fort = grid.objects.First(obj => obj.ot == 2 && obj.kind.StartsWith("building:fort_", StringComparison.Ordinal) && obj.owner == owner);
            var (x, y) = TurretTile(fort, slot);
            var cannon = grid.objects.FirstOrDefault(obj => obj.ot == 3 && obj.x == x && obj.y == y);
            return cannon == null ? 1 : cannon.oid + 2;
        }

        internal string[] DeploymentTurrets(int vehicleTech = 0, int robotTech = 0) =>
            AvailableSlots(fortTurretSlots, ProductionChoices(vehicleTech, robotTech));

        internal string[] FortTurretChoices(bool blue = false) => HasFortTurretSlots ? TeamSlots(DeploymentTurrets(), blue) :
            Enumerable.Range(0, 4).Select(slot =>
            {
                int choice = fortTurrets[slot];
                if (choice == 0) choice = OriginalTurret(blue ? "blue" : "red", slot);
                return choice > 1 ? CannonTypes[choice - 2] : "";
            }).ToArray();

        internal string[] StartingVehicleChoices(bool blue = false)
        {
            if (HasStartingVehicleSlots) return TeamSlots(startingVehicleSlots, blue);
            var choices = DuelMissionDefaults.OutsideUnits();
            var slots = VehicleSlots(grid);
            for (int i = 0; i < Math.Min(choices.Length, slots.Length); i++)
            {
                int choice = VehicleOverride(i);
                int index = blue ? slots[i].Blue : slots[i].Red;
                if (choice == 0 && index >= 0) choice = grid.objects[index].oid + 2;
                if (choice > 1) choices[i] = VehicleTypes[choice - 2];
            }
            return choices;
        }

        internal ZMapData MatchGrid(int vehicleTech = 0, int robotTech = 0)
        {
            // Filter the match copy only. Keep saved slots and replay fingerprints intact.
            var deployment = this;
            if (HasFortTurretSlots)
            {
                deployment = (OzPortfolioMap)MemberwiseClone();
                deployment.fortTurretSlots = DeploymentTurrets(vehicleTech, robotTech);
            }
            var map = deployment.RecordingGrid();
            if (!authoredPickups || FactoryOverrides != (0, 0, 0) || vehicleTech > 0 || robotTech > 0)
                AdaptPickups(map, vehicleTech, robotTech);
            return map;
        }

        // Match a recording from before the player edited their defaults.
        // Never mutate the library entry or use a different underlying grid.
        internal OzPortfolioMap OriginalRecordingLayout()
        {
            var copy = (OzPortfolioMap)MemberwiseClone();
            copy.factoryLevel = copy.vehicleFactoryLevel = copy.robotFactoryLevel = copy.fortLevel = 0;
            copy.vehicleChoice = 0;
            copy.startingVehicles = Array.Empty<int>();
            copy.startingVehicleSlots = copy.fortTurretSlots = null;
            copy.fortTurrets = new int[4];
            copy.authoredPickups = true;
            return copy;
        }

        internal string RecordingFingerprintInput()
        {
            string json = UnityEngine.JsonUtility.ToJson(RecordingGrid());
            return HasStartingVehicleSlots && startingVehicleSlots.Any(type => !string.IsNullOrEmpty(type))
                ? json + "\n" + string.Join(",", startingVehicleSlots)
                : json;
        }

        // The replay checkpoint stores the actual units. Keep the map fingerprint
        // tied to the saved layout and its defaults, including for older recordings.
        internal ZMapData RecordingGrid()
        {
            var map = ZMapData.FromJson(UnityEngine.JsonUtility.ToJson(grid));
            var tech = FactoryOverrides;
            foreach (var obj in map.objects)
            {
                int level = obj.kind switch
                {
                    "building:vehicle_factory" => tech.Vehicles,
                    "building:robot_factory" => tech.Robots,
                    "building:fort_front" or "building:fort_back" => tech.Fort,
                    _ => 0
                };
                if (level > 0) obj.blevel = level - 1;
            }
            if (HasStartingVehicleSlots)
                map.objects.RemoveAll(SuppressedBySlots);
            else if (vehicleChoice != 0 || startingVehicles?.Length > 0)
            {
                var slots = VehicleSlots(map);
                var originalObjects = map.objects.ToArray();
                for (int i = 0; i < slots.Length; i++)
                {
                    int choice = VehicleOverride(i);
                    ApplyVehicle(slots[i].Blue, choice);
                    ApplyVehicle(slots[i].Red, choice);
                }

                void ApplyVehicle(int index, int choice)
                {
                    if (index < 0 || choice == 0) return;
                    var vehicle = originalObjects[index];
                    if (choice == 1) map.objects.Remove(vehicle);
                    else
                    {
                        vehicle.kind = "vehicle:" + VehicleTypes[choice - 2];
                        vehicle.oid = choice - 2;
                    }
                }
            }
            var forts = map.objects.Where(o => (o.owner == "blue" || o.owner == "red") && o.kind.StartsWith("building:fort_", StringComparison.Ordinal)).ToArray();
            if (HasFortTurretSlots)
            {
                foreach (var fort in forts)
                {
                    var turrets = ZWorld.OrderedFortTurrets(TeamSlots(fortTurretSlots, fort.owner == "blue")).ToArray();
                    for (int slot = 0; slot < 4; slot++)
                    {
                        var (x, y) = TurretTile(fort, slot);
                        map.objects.RemoveAll(obj => obj.ot == 3 && obj.x == x && obj.y == y);
                    }
                    if (fixedTurretMounts)
                    {
                        var choices = TeamSlots(fortTurretSlots, fort.owner == "blue");
                        for (int slot = 0; slot < choices.Length; slot++)
                        {
                            int id = Array.IndexOf(CannonTypes, choices[slot]);
                            if (id < 0) continue;
                            var (x, y) = TurretTile(fort, slot);
                            map.objects.Add(new ZMapData.Obj { x = x, y = y, owner = fort.owner,
                                kind = "cannon:" + choices[slot], ot = 3, oid = id, health_percent = 100 });
                        }
                        continue;
                    }
                    if (turrets.Length == 0) continue;
                    var mounts = ZWorld.FortTurretMounts(map, fort.x * ZConst.TILE, fort.y * ZConst.TILE,
                        fort.kind == "building:fort_back", map.objects
                            .Where(obj => obj.health_percent > 0 && (obj.kind == "building:bridge_vert" || obj.kind == "building:bridge_horz"))
                            .Select(obj =>
                            {
                                var (width, height) = ZWorld.BuildingSize(obj.Type, obj.extra_links);
                                return (obj.x * ZConst.TILE, obj.y * ZConst.TILE, width * ZConst.TILE, height * ZConst.TILE);
                            }));
                    for (int i = 0; i < turrets.Length; i++)
                        map.objects.Add(new ZMapData.Obj { x = mounts[i].x / ZConst.TILE, y = mounts[i].y / ZConst.TILE,
                            owner = fort.owner, kind = "cannon:" + turrets[i], ot = 3,
                            oid = Array.IndexOf(CannonTypes, turrets[i]), health_percent = 100 });
                }
                return map;
            }
            foreach (var fort in forts)
            for (int i = 0; i < fortTurrets.Length; i++)
            {
                int choice = fortTurrets[i];
                if (choice == 0) continue;
                var (x, y) = TurretTile(fort, i);
                map.objects.RemoveAll(o => o.x == x && o.y == y && o.kind.StartsWith("cannon:", StringComparison.Ordinal));
                if (choice > 1)
                    map.objects.Add(new ZMapData.Obj { x = x, y = y, owner = fort.owner, kind = "cannon:" + CannonTypes[choice - 2],
                        ot = 3, oid = choice - 2, health_percent = 100 });
            }
            return map;
        }

        static readonly string[][] PickupVehicles =
        {
            new[] { "jeep" },
            new[] { "jeep", "light", "light" },
            new[] { "jeep", "light", "light", "medium", "medium" },
            new[] { "light", "light", "medium", "medium", "medium" },
            new[] { "light", "medium", "medium", "heavy", "heavy", "heavy" },
            new[] { "light", "medium", "heavy", "heavy", "heavy", "missile_launcher", "missile_launcher" }
        };

        void AdaptPickups(ZMapData map, int vehicleOverride, int robotOverride)
        {
            var (vehicles, robots, fort) = map.FactoryTech();
            if (vehicleOverride > 0 && vehicles > 0) vehicles = fort = vehicleOverride;
            if (robotOverride > 0 && robots > 0) robots = robotOverride;
            var random = new OzPortfolioGenerator.RandomSeed(seed ?? id ?? "");
            var tanks = PickupVehicles[Math.Max(1, vehicles > 0 ? vehicles : fort) - 1];
            var cannons = CannonTypes.Where(type =>
                ZBuildLists.InList("vehicle_factory", vehicles - 1, type) ||
                ZBuildLists.InList("robot_factory", robots - 1, type) ||
                ZBuildLists.InList("fort_front", fort - 1, type)).ToArray();
            var roadRocks = map.objects.Where(obj => obj.kind == "map_item:rock" &&
                map.ClassAt(obj.x, obj.y + 2) == ZClass.Road).ToArray();
            var narrowFlags = map.objects.Where(obj => obj.kind == "map_item:flag" &&
                HasNarrowFlagApproach(map, obj.x, obj.y)).ToArray();
            Redistribute(4, VehicleTypes, tanks, obj => obj.Type != "crane" && obj.Type != "apc");
            Redistribute(3, CannonTypes, cannons, _ => true);

            void Redistribute(int category, string[] types, string[] pool, Func<ZMapData.Obj, bool> eligible)
            {
                if (pool.Length == 0) return;
                int PairKey(ZMapData.Obj obj) => Math.Min(obj.y * map.width + obj.x,
                    (map.height - 2 - obj.y) * map.width + map.width - 2 - obj.x);
                var previous = "";
                bool hasGateGun = false;
                foreach (var pair in map.objects.Where(obj => obj.ot == category && obj.owner == "neutral" && eligible(obj))
                    .GroupBy(PairKey).OrderBy(group => group.Key))
                {
                    var choices = pool.Where(type => type != previous).ToArray();
                    if (choices.Length == 0) choices = pool;
                    if (category == 3 && cannonGuards?.Length > 0)
                    {
                        var guard = cannonGuards.FirstOrDefault(site => site != null &&
                            pair.Any(obj => obj.x == site.cannonX && obj.y == site.cannonY));
                        if (guard != null)
                        {
                            var covering = pool.Where(candidate => WithinCannonReach(Array.IndexOf(CannonTypes, candidate),
                                guard.cannonX + 1, guard.cannonY + 1, guard.engagementX, guard.engagementY)).ToArray();
                            if (covering.Length > 0) choices = covering;
                        }
                    }
                    string type = choices[random.Next(choices.Length)];
                    if (category == 3 && !hasGateGun &&
                        (cannonGuards?.Length > 0 ? choices : pool).Contains("howitzer") &&
                        pair.Any(obj => obj.Type == "howitzer" && (roadRocks.Any(rock => CoversRoadGate(obj, rock)) ||
                            narrowFlags.Any(flag => CoversFlag(obj, flag)))))
                    {
                        type = "howitzer";
                        hasGateGun = true;
                    }
                    foreach (var obj in pair)
                    {
                        obj.kind = obj.Category + ":" + type;
                        obj.oid = Array.IndexOf(types, type);
                    }
                    previous = type;
                }
            }

            static bool CoversRoadGate(ZMapData.Obj cannon, ZMapData.Obj rock)
            {
                double dx = cannon.x + .5 - rock.x, dy = cannon.y - 1.5 - rock.y;
                double distanceSquared = dx * dx + dy * dy;
                return distanceSquared >= 10 * 10 && distanceSquared <= 12.5 * 12.5;
            }

            static bool CoversFlag(ZMapData.Obj cannon, ZMapData.Obj flag)
            {
                int dx = cannon.x + 1 - flag.x, dy = cannon.y + 1 - flag.y;
                int distanceSquared = dx * dx + dy * dy;
                return distanceSquared >= 6 * 6 && distanceSquared <= 8 * 8;
            }
        }

        internal static bool WithinCannonReach(int type, int x, int y, int targetX, int targetY, bool effectiveEdge = false)
        {
            int dx = 16 * (targetX - x) + 8, dy = 16 * (targetY - y) + 8;
            int range = CannonAttackRadius[type], distance = dx * dx + dy * dy;
            return distance <= range * range && (!effectiveEdge || distance * 25 >= range * range * 16);
        }

        internal bool ValidCannonGuards()
        {
            if (cannonGuards == null || cannonGuards.Length == 0) return true;
            if (cannonGuards.Length > grid.zones.Count / 2) return false;
            var sites = new HashSet<(int X, int Y)>();
            foreach (var guard in cannonGuards)
            {
                if (guard == null || !InBounds(guard.engagementX, guard.engagementY) ||
                    !InBounds(guard.protectedX, guard.protectedY) || !sites.Add((guard.cannonX, guard.cannonY))) return false;
                var cannon = grid.objects.FirstOrDefault(o =>
                    o.ot == 3 && o.owner == "neutral" && o.x == guard.cannonX && o.y == guard.cannonY);
                if (cannon == null || !WithinCannonReach(cannon.oid, cannon.x + 1, cannon.y + 1,
                    guard.engagementX, guard.engagementY, effectiveEdge: true)) return false;
            }
            return true;

            bool InBounds(int x, int y) => x >= 0 && x < grid.width && y >= 0 && y < grid.height;
        }

        internal static bool HasNarrowFlagApproach(ZMapData map, int x, int y)
        {
            for (int offset = -5; offset <= 5; offset++)
            {
                if (map.ClassAt(x, y + offset) <= ZClass.Road && map.ClassAt(x - 3, y + offset) > ZClass.Road &&
                    map.ClassAt(x + 3, y + offset) > ZClass.Road) return true;
                if (map.ClassAt(x + offset, y) <= ZClass.Road && map.ClassAt(x + offset, y - 3) > ZClass.Road &&
                    map.ClassAt(x + offset, y + 3) > ZClass.Road) return true;
            }
            return false;
        }

        internal static bool ValidGrid(ZMapData map, bool allowMargins = false, bool editorForts = false)
        {
            if (map == null || !OzPortfolioGenerator.Planets.Contains(map.planet) ||
                map.width < 64 || map.width > 192 || map.height < 64 || map.height > 192 ||
                map.classes?.Length != map.width * map.height || map.classes.Any(c => c < 0 || c > 4) ||
                !ValidTerrainArt(map) ||
                map.heroes != null && map.heroes.Count != 0 ||
                map.lava != null && map.lava.Length != 0 && (map.lava.Length != map.classes.Length || map.lava.Any(l => l < 0 || l > 2)) ||
                map.objects == null || map.objects.Count > 5000 || map.zones == null || map.zones.Count < 2 || map.zones.Count > 64)
                return false;
            var covered = new bool[map.classes.Length];
            foreach (var zone in map.zones)
            {
                if (zone == null || zone.x < 0 || zone.y < 0 || zone.w < 1 || zone.h < 1 ||
                    zone.x >= map.width || zone.y >= map.height || zone.w > map.width - zone.x || zone.h > map.height - zone.y)
                    return false;
                for (int y = zone.y; y < zone.y + zone.h; y++)
                for (int x = zone.x; x < zone.x + zone.w; x++)
                {
                    int i = x + y * map.width;
                    if (covered[i]) return false;
                    covered[i] = true;
                }
            }
            if (!allowMargins && covered.Any(cell => !cell)) return false;
            var forts = new HashSet<string>();
            foreach (var obj in map.objects)
            {
                if (obj == null || obj.kind == null || !OzPortfolioGenerator.KnownObject(obj) ||
                    obj.x < 0 || obj.y < 0 || obj.x >= map.width || obj.y >= map.height ||
                    obj.owner != "blue" && obj.owner != "red" && obj.owner != "neutral" &&
                    !(editorForts && obj.ot == 2 && obj.oid < 2 && ZMapData.ParseOwner(obj.owner) != Team.Neutral) ||
                    obj.blevel < 0 || obj.blevel > 5 || obj.extra_links < 0 || obj.extra_links > 30 ||
                    obj.health_percent < 0 || obj.health_percent > 100)
                    return false;
                var (width, height) = obj.ot == 2 ? ZWorld.BuildingSize(obj.Type, obj.extra_links) :
                    obj.ot == 4 || obj.ot == 3 ? (2, 2) : obj.kind == "map_item:rock" ? (1, 3) : (1, 1);
                if (width > map.width - obj.x || height > map.height - obj.y) return false;
                if (obj.kind.StartsWith("building:fort_", StringComparison.Ordinal))
                {
                    if (obj.owner == "neutral" ||
                        (obj.owner == "blue" || obj.owner == "red") && obj.owner != (obj.kind == "building:fort_front" ? "blue" : "red") ||
                        !forts.Add(obj.owner))
                        return false;
                }
            }
            return forts.Contains("blue") && forts.Contains("red");
        }

        static bool ValidTerrainArt(ZMapData map)
        {
            if (map.tiles == null || map.tiles.Length == 0) return true;
            if (map.tiles.Length != map.classes.Length) return false;
            for (int tile = 0; tile < map.tiles.Length; tile++)
            {
                int art = map.tiles[tile];
                if (art == 0) continue;
                if(art==ZMapData.FreshIce)
                {
                    if(map.planet!="arctic"||map.classes[tile]!=(int)ZClass.Water)return false;
                    continue;
                }
                if(DetailAt(map,tile)!=null)
                {
                    if(map.classes[tile]!=(int)ZClass.Ground || map.LavaAt(tile%map.width,tile/map.width))return false;
                    continue;
                }
                if(map.planet is not ("arctic" or "jungle"))return false;
                bool valid = map.planet == "arctic" ? art == GeneratedIceTile && map.classes[tile] == (int)ZClass.Ground :
                    art == JungleForest ? map.classes[tile] == (int)ZClass.Ground :
                    art is GeneratedJungleRavineFloor or 75 or 70 or 77 or 74 && map.classes[tile] == (int)ZClass.Impassable;
                if (!valid) return false;
            }
            if(map.PaintedIce)
            {
                var layout=new ZMapData{planet=map.planet,file=map.file,width=map.width,height=map.height,classes=map.classes,tiles=map.tiles};
                return layout.BuildPaintedIce();
            }
            return true;
        }
    }
}

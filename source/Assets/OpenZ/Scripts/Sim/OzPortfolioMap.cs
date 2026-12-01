// OpenZ-VK (GPL-3.0).
using System;
using System.Collections.Generic;
using System.Linq;

namespace OpenZ.Sim
{
    [Serializable]
    internal sealed class OzPortfolioMap
    {
        internal const int CurrentSchema = 1;
        internal const int TerrainVersion = 5;
        public int schema = CurrentSchema;
        public string id, title, seed;
        public ZMapData grid;
        public int builtWith, matches;
        public bool favorite;
        public int factoryLevel, vehicleChoice;
        public int[] fortTurrets = new int[4];
        public int[] scores = new int[3];

        internal bool Playable => builtWith == TerrainVersion;

        internal ZMapData MatchGrid()
        {
            var map = ZMapData.FromJson(UnityEngine.JsonUtility.ToJson(grid));
            if (factoryLevel > 0)
                foreach (var obj in map.objects.Where(o => o.kind == "building:robot_factory" || o.kind == "building:vehicle_factory"))
                    obj.blevel = factoryLevel - 1;
            if (vehicleChoice > 0)
            {
                string kind = vehicleChoice == 2 ? "vehicle:jeep" : vehicleChoice == 3 ? "vehicle:light" : "vehicle:medium";
                foreach (var vehicle in map.objects.Where(o => o.kind.StartsWith("vehicle:", StringComparison.Ordinal) && o.owner != "neutral").ToArray())
                {
                    if (vehicleChoice == 1) map.objects.Remove(vehicle);
                    else
                    {
                        vehicle.kind = kind;
                        vehicle.oid = vehicleChoice - 2;
                    }
                }
            }
            var forts = map.objects.Where(o => o.kind.StartsWith("building:fort_", StringComparison.Ordinal)).ToArray();
            var mountTypes = new[] { "", "", "gatling", "gun", "howitzer", "missile_cannon" };
            foreach (var fort in forts)
            for (int i = 0; i < fortTurrets.Length; i++)
            {
                int choice = fortTurrets[i];
                if (choice == 0) continue;
                int mount = fort.kind == "building:fort_front" ? 3 - i : i;
                int x = fort.x + (mount % 2 == 0 ? 1 : 7), y = fort.y + (mount < 2 ? 0 : 3);
                map.objects.RemoveAll(o => o.x == x && o.y == y && o.kind.StartsWith("cannon:", StringComparison.Ordinal));
                if (choice > 1)
                    map.objects.Add(new ZMapData.Obj { x = x, y = y, owner = fort.owner, kind = "cannon:" + mountTypes[choice],
                        ot = 3, oid = choice - 2, health_percent = 100 });
            }
            return map;
        }

        internal static bool ValidGrid(ZMapData map)
        {
            if (map == null || !OzPortfolioGenerator.Planets.Contains(map.planet) ||
                map.width < 64 || map.width > 192 || map.height < 64 || map.height > 192 ||
                map.classes?.Length != map.width * map.height || map.classes.Any(c => c < 0 || c > 4) ||
                map.tiles != null && map.tiles.Length != 0 ||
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
            if (covered.Any(cell => !cell)) return false;
            var forts = new HashSet<string>();
            foreach (var obj in map.objects)
            {
                if (obj == null || obj.kind == null || !OzPortfolioGenerator.KnownObject(obj) ||
                    obj.x < 0 || obj.y < 0 || obj.x >= map.width || obj.y >= map.height ||
                    obj.owner != "blue" && obj.owner != "red" && obj.owner != "neutral" ||
                    obj.blevel < 0 || obj.blevel > 5 || obj.extra_links < 0 || obj.extra_links > 30 ||
                    obj.health_percent < 0 || obj.health_percent > 100)
                    return false;
                var (width, height) = obj.ot == 2 ? ZWorld.BuildingSize(obj.Type, obj.extra_links) :
                    obj.ot == 4 || obj.ot == 3 ? (2, 2) : obj.kind == "map_item:rock" ? (1, 3) : (1, 1);
                if (width > map.width - obj.x || height > map.height - obj.y) return false;
                if (obj.kind.StartsWith("building:fort_", StringComparison.Ordinal))
                {
                    if (obj.owner != (obj.kind == "building:fort_front" ? "blue" : "red") ||
                        !forts.Add(obj.owner))
                        return false;
                }
            }
            return forts.Count == 2;
        }
    }
}

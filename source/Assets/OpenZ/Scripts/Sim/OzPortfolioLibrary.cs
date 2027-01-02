// OpenZ-VK (GPL-3.0).
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;

namespace OpenZ.Sim
{
    internal static class OzPortfolioLibrary
    {
        const long MaximumPackageBytes = 12 * 1024 * 1024;
        const int MaximumEntriesPerPackage = 20;
        const int PackageSchemaWithSeparateDefaults = 2;
        const int PackageSchemaWithArmySlots = 3;
        const int PackageSchemaWithTeamArmies = 4;
        static Dictionary<string, OzPortfolioMap> entries;
#if UNITY_EDITOR
        // Exercise the real atomic save, cold read and preview paths in a private
        // batch-only directory. Never replace the installation's portfolio cache.
        internal static string CheckRoot { get; private set; }
        internal static void InCheckLibrary(Action<Action> test)
        {
            if(!Application.isBatchMode||CheckRoot!=null)
                throw new InvalidOperationException("Run the portfolio disk check in a dedicated Unity batch.");
            var saved=entries;
            var folder=Path.GetFullPath(Path.Combine(Application.dataPath,"../../.local","retouch-disk-"+Guid.NewGuid().ToString("N")));
            if(Directory.Exists(folder))throw new IOException("Unexpected existing test directory.");
            Directory.CreateDirectory(folder);
            try
            {
                CheckRoot=folder;
                entries=null;
                Debug.Log("[Retouch disk] "+folder);
                test(()=>entries=null);
            }
            finally
            {
                entries=saved;
                CheckRoot=null;
            }
        }
#endif
        static string Folder => Path.Combine(
#if UNITY_EDITOR
            CheckRoot ??
#endif
            Application.persistentDataPath, "OpenZ-VK", "Maps Portfolio");
        static string MapPath(string id) => Path.Combine(Folder, id + ".json");
        static string PreviewPath(string id) => Path.Combine(Folder, id +
            (Experimental.OzAiTerrainV5.BiomesV8 ? ".v8.jpg" : ".rocks-lava.jpg"));
        internal static IEnumerable<OzPortfolioMap> Entries => EnsureLoaded().Values;
        internal static OzPortfolioMap Find(string id) =>
            ValidId(id) && EnsureLoaded().TryGetValue(id, out var map) ? map : null;

        [Serializable]
        sealed class Package
        {
            public int schema = OzPortfolioMap.CurrentSchema;
            public OzPortfolioMap[] maps;
        }

        internal static void Save(OzPortfolioMap map)
        {
            if (!ValidEntry(map)) throw new InvalidDataException("This map contains unsupported data.");
            var all = EnsureLoaded();
            AtomicWrite(MapPath(map.id), Encoding.UTF8.GetBytes(JsonUtility.ToJson(map)));
            all[map.id] = map;
        }

        internal static bool Delete(string id)
        {
            var map = Find(id);
            if (map == null) return false;
            File.Delete(MapPath(id));
            entries.Remove(id);
            InvalidatePreview(map);
            return true;
        }

        internal static void SavePreview(OzPortfolioMap map, byte[] jpg) => AtomicWrite(PreviewPath(map.id), jpg);

        internal static void InvalidatePreview(OzPortfolioMap map)
        {
            try
            {
                File.Delete(Path.Combine(Folder, map.id + ".v8.jpg"));
                File.Delete(Path.Combine(Folder, map.id + ".rocks-lava.jpg"));
                File.Delete(Path.Combine(Folder, map.id + ".jpg"));
            }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException)
            {
                Debug.LogWarning("[Maps Portfolio] " + error.Message);
            }
        }

        internal static void RecordMatch(string id, int difficulty, int score)
        {
            var map = Find(id);
            if (map == null) return;
            map.matches++;
            map.scores[difficulty] = Math.Max(map.scores[difficulty], score);
            try { Save(map); }
            catch (Exception error) { Debug.LogWarning("[Maps Portfolio] " + error.Message); }
        }

        internal static Texture2D LoadPreview(string id)
        {
            if (!ValidId(id)) return null;
            try
            {
                string path = PreviewPath(id);
                var file = new FileInfo(path);
                if (!file.Exists || file.Length <= 0 || file.Length > 2 * 1024 * 1024) return null;
                var image = new Texture2D(2, 2, TextureFormat.RGB24, false);
                if (image.LoadImage(File.ReadAllBytes(path), true)) return image;
                UnityEngine.Object.Destroy(image);
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            return null;
        }

        static OzPortfolioMap[] ReadMaps(string path, bool allowSingle = false)
        {
            var file = new FileInfo(path);
            if (!file.Exists || file.Length <= 0 || file.Length > MaximumPackageBytes)
                throw new InvalidDataException("The selected map package has an invalid size.");
            string json = File.ReadAllText(file.FullName);
            if (allowSingle && file.Extension.Equals(".json", StringComparison.OrdinalIgnoreCase))
            {
                var single = JsonUtility.FromJson<OzPortfolioMap>(json);
                if (!ValidEntry(single)) throw new InvalidDataException("Choose a portfolio map or an .ozmap package.");
                return new[] { single };
            }
            var package = JsonUtility.FromJson<Package>(json);
            if (package == null || (package.schema != OzPortfolioMap.CurrentSchema && package.schema != PackageSchemaWithSeparateDefaults &&
                package.schema != PackageSchemaWithArmySlots && package.schema != PackageSchemaWithTeamArmies) ||
                package.maps == null ||
                package.maps.Length == 0 || package.maps.Length > MaximumEntriesPerPackage ||
                package.maps.Any(map => !ValidEntry(map)) ||
                package.maps.Select(map => map.id).Distinct().Count() != package.maps.Length)
                throw new InvalidDataException("Unsupported or damaged map package.");
            return package.maps;
        }

        internal static OzPortfolioMap[] ReadDrafts(string path)
        {
            var maps = ReadMaps(path, allowSingle: true);
            foreach (var map in maps)
            {
                map.id = null;
                map.grid.file = "PMdraft";
                map.builtWith = 0;
            }
            return maps;
        }

        internal static int Import(string path)
        {
            int imported = 0;
            foreach (var map in ReadMaps(path))
            {
                if (Find(map.id) != null) continue;
                map.builtWith = map.matches = 0;
                map.favorite = false;
                map.scores = new int[3];
                Save(map);
                imported++;
            }
            return imported;
        }

        internal static string Export(IEnumerable<string> ids, string destination)
        {
            var maps = ids.Distinct().Select(Find).Where(map => map != null).Select(entry =>
                new OzPortfolioMap { id = entry.id, title = entry.title, seed = entry.seed, grid = entry.grid,
                    // Preserve the validated opening. Without this flag MatchGrid
                    // rerolls neutral equipment on import even with default settings.
                    authoredPickups = entry.authoredPickups, fromGameMap = entry.fromGameMap, cannonGuards = entry.cannonGuards,
                    generationStyle = entry.generationStyle, generationPlan = entry.generationPlan,
                    generationFeature = entry.generationFeature, generationBatchSeed = entry.generationBatchSeed,
                    factoryLevel = entry.factoryLevel, vehicleFactoryLevel = entry.vehicleFactoryLevel,
                    robotFactoryLevel = entry.robotFactoryLevel, fortLevel = entry.fortLevel,
                    vehicleChoice = entry.vehicleChoice, startingVehicles = entry.startingVehicles, fortTurrets = entry.fortTurrets,
                    fixedTurretMounts = entry.fixedTurretMounts, fortTurretSlots = entry.fortTurretSlots, startingVehicleSlots = entry.startingVehicleSlots }).ToArray();
            if (maps.Length == 0 || maps.Length > MaximumEntriesPerPackage)
                throw new InvalidDataException("Select between one and twenty maps.");
            string path = Path.GetFullPath(destination);
            if (!Path.GetExtension(path).Equals(".ozmap", StringComparison.OrdinalIgnoreCase)) path += ".ozmap";
            if (File.Exists(path)) throw new IOException("A map package already exists at that location.");
            var package = new Package { maps = maps };
            if (maps.Any(map => map.fortTurretSlots?.Length == 8 || map.startingVehicleSlots?.Length == 8)) package.schema = PackageSchemaWithTeamArmies;
            else if (maps.Any(map => map.HasFortTurretSlots || map.HasStartingVehicleSlots)) package.schema = PackageSchemaWithArmySlots;
            else if (maps.Any(map => map.HasSeparateDefaults)) package.schema = PackageSchemaWithSeparateDefaults;
            var bytes = Encoding.UTF8.GetBytes(JsonUtility.ToJson(package));
            if (bytes.LongLength > MaximumPackageBytes) throw new InvalidDataException("The selected maps exceed the package limit.");
            AtomicWrite(path, bytes, replace: false);
            return path;
        }

        static Dictionary<string, OzPortfolioMap> EnsureLoaded()
        {
            if (entries != null) return entries;
            var found = new Dictionary<string, OzPortfolioMap>(StringComparer.Ordinal);
            if (Directory.Exists(Folder))
                foreach (string path in Directory.EnumerateFiles(Folder, "PM*.json"))
                {
                    try
                    {
                        if (new FileInfo(path).Length > MaximumPackageBytes) continue;
                        var map = JsonUtility.FromJson<OzPortfolioMap>(File.ReadAllText(path));
                        if (ValidEntry(map) && Path.GetFileNameWithoutExtension(path) == map.id) found[map.id] = map;
                    }
                    catch (Exception ex) when (ex is IOException || ex is ArgumentException || ex is UnauthorizedAccessException)
                    {
                        Debug.LogWarning("[Maps Portfolio] Unable to read " + Path.GetFileName(path) + ": " + ex.Message);
                    }
                }
            return entries = found;
        }

        static bool ValidId(string id) => id?.Length == 22 && id.StartsWith("PM", StringComparison.Ordinal) &&
            id.Skip(2).All(c => c >= '0' && c <= '9' || c >= 'a' && c <= 'f');

        static bool ValidEntry(OzPortfolioMap entry) => entry?.schema == OzPortfolioMap.CurrentSchema &&
            ValidId(entry.id) && !string.IsNullOrWhiteSpace(entry.title) && entry.title.Length <= 48 &&
            !entry.title.Any(char.IsControl) && entry.grid?.file == entry.id && entry.grid.aiMap && entry.grid.skirmish &&
            entry.matches >= 0 && ValidTech(entry.factoryLevel) && ValidTech(entry.vehicleFactoryLevel) &&
            ValidTech(entry.robotFactoryLevel) && ValidTech(entry.fortLevel) &&
            entry.vehicleChoice >= 0 && entry.vehicleChoice <= 4 && entry.fortTurrets?.Length == 4 &&
            entry.fortTurrets.All(turret => turret >= 0 && turret <= 5) &&
            ValidSlots(entry.fortTurretSlots, OzPortfolioMap.CannonTypes) &&
            ValidSlots(entry.startingVehicleSlots, OzPortfolioMap.StartingArmyTypes) &&
            entry.scores?.Length == 3 && entry.scores.All(score => score >= 0) && OzPortfolioMap.ValidGrid(entry.grid, entry.fromGameMap, editorForts: true) &&
            entry.ValidCannonGuards() &&
            (entry.startingVehicles == null || entry.startingVehicles.Length == 0 ||
                entry.startingVehicles.All(choice => choice >= 0 && choice <= OzPortfolioMap.VehicleTypes.Length + 1) &&
                entry.startingVehicles.Length == OzPortfolioMap.VehicleSlots(entry.grid).Length);

        static bool ValidTech(int level) => level >= 0 && level <= 6;

        static bool ValidSlots(string[] slots, string[] allowed) => slots == null || slots.Length == 0 ||
            OzPortfolioMap.HasArmySlots(slots) && slots.All(type => string.IsNullOrEmpty(type) || allowed.Contains(type));

        static void AtomicWrite(string path, byte[] bytes, bool replace = true)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                File.WriteAllBytes(temp, bytes);
                if (replace && File.Exists(path)) File.Replace(temp, path, null);
                else File.Move(temp, path);
            }
            finally { if (File.Exists(temp)) File.Delete(temp); }
        }
    }
}

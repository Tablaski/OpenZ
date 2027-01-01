using System;
using System.Collections.Generic;
using System.Linq;
using OpenZ.Experimental;
using OpenZ.Sim;

namespace OpenZ
{
    /// <summary>Pure data shared by the menus, converter and authoritative duel validation.</summary>
    public sealed class OzAiMap
    {
        public readonly string Id, Name, World, File;
        public readonly int Number, Starts;
        public readonly bool Solo, Duel, Balanced, SoloException, ForkOriginal;
        readonly string officialScene;
        readonly string portfolioTemplate;
        public string Scene => officialScene ?? (portfolioTemplate ?? Id) + "_Converted";
        public string ScenePath => (IsOfficial ? "Assets/OpenZ/Scenes/" : "Packages/org.openz.aimaps/Scenes/") + Scene + ".unity";
        public bool IsOfficial => officialScene != null;
        internal bool IsPortfolio => portfolioTemplate != null;
        public string Group => ForkOriginal ? "OPENZ-VK" : Number == 0 ? "MULTIPLAYER" : Number > 20 ? "Z EXPANSION" : "Z ORIGINAL";
        public string Title => (Number > 0 ? Number.ToString("00") + " · " : "") + Name;
        public string Variant
        {
            get
            {
                if (IsOfficial) return "OPENZ";
                if (OzAiTerrainV5.ForV8(World)) return "V8";
                if (IsPortfolio) return OzAiTerrainV5.ForV7(World) ? "V7" : "V5";
                if (!OzAiTerrainV4.Active(World)) return "V3";
                if (!OzAiTerrainV5.Active) return "V4";
                if (OzAiTerrainV5.ForV7(World)) return "V7";
                return World == "arctic" && OzAiTerrainV5.ArcticV6 ? "V6" : "V5";
            }
        }
        public OzAiMap(string id, string name, string world, string file, int number, bool solo, bool duel, bool balanced, bool soloException, bool forkOriginal = false, int starts = 2, string officialScene = null, string portfolioTemplate = null)
        { Id=id; Name=name; World=world; File=file; Number=number; Solo=solo; Duel=duel; Balanced=balanced; SoloException=soloException; ForkOriginal=forkOriginal; Starts=starts; this.officialScene=officialScene; this.portfolioTemplate=portfolioTemplate; }
    }

    public static partial class OzAiMapCatalog
    {
        public static readonly OzAiMap[] VolcanicV2 =
        {
            new OzAiMap("SM07V2", "Pyro Technics", "volcanic", "p02_bb_orig07.map", 7, true, false, false, false),
            new OzAiMap("SM08V2", "Molten Kombat", "volcanic", "p02_bb_orig08.map", 8, true, false, false, false)
        };
        public static readonly OzAiMap[] LandV2 =
        {
            new OzAiMap("SM16V2", "Jungle", "jungle", "p02_bb_orig16.map", 16, true, false, false, false),
            new OzAiMap("SM17V2", "Car Park", "city", "p02_bb_orig17.map", 17, true, false, false, false),
            new OzAiMap("SM02V2", "Desert", "desert", "p02_bb_orig02.map", 2, true, false, false, false)
        };
        public static readonly OzAiMap ChillyWillyV2 = new OzAiMap(
            "SMChillyWillyV2", "Chilly Willy V2", "arctic", "vk_chilly_willy.map", 0, true, false, false, false, forkOriginal: true);
        public static OzAiMap ThreePlayerSkirmish => Find("SMP03M01");
        public static IEnumerable<OzAiMap> V2 => LandV2.Concat(VolcanicV2).Append(ChillyWillyV2);
        public static IEnumerable<OzAiMap> Playable => All.Append(ChillyWillyV2);

        public static IEnumerable<OzAiMap> SkirmishMaps => Playable.Concat(MultiplayerMaps);
        internal static readonly OzAiMap[] OfficialSkirmishMaps =
        {
            Official("L01", "Virgin Soldiers", "desert", "L01_VirginSoldiers", 1),
            Official("L02", "Desert", "desert", "L02_Desert", 2),
            Official("L03", "Death Valley", "desert", "L03_DeathValley", 3),
            Official("L04", "Desert Islands", "desert", "L04_DesertIslands", 4),
            Official("L05", "Hot Nuts", "volcanic", "L05_Volcanic", 5),
            Official("L06", "Sooty Bolts", "volcanic", "L06_Volcanic", 6),
            Official("L07", "Pyro Technics", "volcanic", "L07_Volcanic", 7),
            Official("L08", "Molten Kombat", "volcanic", "L08_Volcanic", 8),
            Official("L09", "Slippery Jim", "arctic", "L09_Arctic", 9),
            Official("L10", "The Wall", "arctic", "L10_TheWall", 10),
            Official("L11", "Chilly Willy", "arctic", "L11_Arctic", 11),
            Official("L12", "Heavy Metal", "arctic", "L12_Arctic", 12),
            Official("L13", "Hot n Steamy", "jungle", "L13_Jungle", 13),
            Official("L14", "Restoration", "jungle", "L14_Jungle", 14),
            Official("L15", "Swamp Fever", "jungle", "L15_Jungle", 15),
            Official("L16", "The Jungle", "jungle", "L16_Jungle", 16),
            Official("L17", "The Car Park", "city", "L17_CarPark", 17),
            Official("L18", "Bridge Game", "city", "L18_BridgeGame", 18),
            Official("L19", "Mayhem", "city", "L19_Mayhem", 19),
            Official("L20", "Z", "city", "L20_Z", 20)
        };

        static OzAiMap Official(string id, string name, string world, string scene, int number) =>
            new OzAiMap(id, name, world, $"p02_bb_orig{number:00}.map", number, true, true, false, false, officialScene: scene);

        public static OzAiMap Find(string id) => Playable.FirstOrDefault(map => map.Id == id) ?? Array.Find(MultiplayerMaps, map => map.Id == id);
        internal static string RestoreSelection(string id) => id switch
        {
            "SM01" => "L01",
            "SM03" => "L03",
            "SM04" => "L04",
            "SM05" => "L05",
            "SM06" => "L06",
            "SM08" => "L08",
            "SM09" => "L09",
            "SM11" => "L11",
            "SM12" => "L12",
            "SM13" => "L13",
            "SM14" => "L14",
            "SM15" => "L15",
            "SM02" => "L02",
            "SM07" => "L07",
            "SM10" => "L10",
            "SM16" => "L16",
            "SM17" => "L17",
            "SM18" or "SM18F" => "L18",
            "SM19" or "SM19F" => "L19",
            "SM20" or "SM20F" => "L20",
            _ when id?.Length == 4 && id.StartsWith("SM", StringComparison.Ordinal) &&
                int.TryParse(id.Substring(2), out int number) && number >= 21 && number <= 35 => id + "F",
            _ => id
        };

        // Keep converted layouts addressable for old matches and replays.
        internal static bool LobbyChoice(OzAiMap map) =>
            map.IsOfficial || map.Number == 0 || !OfficialSkirmishMaps.Any(level => level.Number == map.Number);

        internal static OzAiMap FindOfficialMap(string id)
        {
            foreach (var map in OfficialSkirmishMaps)
                if (map.Id == id) return map;
            return null;
        }
        internal static OzAiMap FindSkirmishMap(string id) =>
            Find(id) ?? FindOfficialMap(id) ??
            PortfolioEntry(OzPortfolioLibrary.Find(id));

        internal static OzAiMap PortfolioEntry(OzPortfolioMap map) =>
            map != null && map.Playable && OzPortfolioKit.Instance ?
                new OzAiMap(map.id, map.title, map.grid.planet, map.id, 0, true, false, false, false,
                    portfolioTemplate: OzPortfolioKit.Instance.For(map.grid.planet).MatchTemplate) : null;
        public static bool IsDuelMap(string id) => Find(id)?.Duel == true;
        internal static bool SupportsLobbySize(OzAiMap map, int players) =>
            map.Starts == players;
        public static OzAiMap[] SelectMultiplayer(int starts, string group, string world, int sort) => starts == 2
            ? Select(false, group, world, sort).Where(LobbyChoice).ToArray()
            : Sort(MultiplayerMaps.Where(m => m.Starts == starts && (world == "all" || m.World == world)), sort);

        public static OzAiMap[] Select(bool solo, string group = "ALL", string world = "all", int sort = 0)
        {
            var maps = Playable.Where(m => (solo ? m.Solo : m.Duel) && (group == "ALL" || m.Group == group) && (world == "all" || m.World == world));
            return Sort(maps, sort);
        }

        internal static OzAiMap[] Sort(IEnumerable<OzAiMap> maps, int sort) =>
            (sort == 1 ? maps.OrderBy(m => m.Name, StringComparer.OrdinalIgnoreCase).ThenBy(m => m.Number)
                : sort == 2 ? maps.OrderBy(m => m.World).ThenBy(m => m.Number == 0 ? 999 : m.Number).ThenBy(m => m.Name)
                : maps.OrderBy(m => m.Number == 0 ? 999 : m.Number).ThenBy(m => m.Name)).ToArray();
    }
}

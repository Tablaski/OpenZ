// OpenZ-VK (GPL-3.0).
using System;
using OpenZ.Sim;

namespace OpenZ.Experimental
{
    internal static class OzAiTerrainV5
    {
        public static readonly bool Active = Array.IndexOf(Environment.GetCommandLineArgs(), "-oz-ai-maps-v4") < 0;
        public static readonly bool ArcticV6 = Enabled("-oz-ai-arctic-v5");
        public static readonly bool JungleV7 = !Enabled("-oz-ai-jungle-v7");
        static readonly bool BiomesV7 = Enabled("-oz-ai-maps-no-v7");
        internal static readonly bool BiomesV8 = Enabled("-oz-ai-maps-no-v8");
        internal static bool ForV8(string world) => BiomesV8 && Active && OzAiTerrainV4.Active(world) && ForV7(world);
        public static bool ForV7(string world) =>
            world == "jungle" ? BiomesV7 || JungleV7 :
            BiomesV7 && (world != "arctic" || ArcticV6) && OzAiTerrainV4.Profile(world) > 0;

        public static readonly bool BiomeAmbience = Enabled("-oz-ai-maps-no-biome-ambience");
        public static readonly bool CityStorms = Enabled("-oz-ai-maps-no-city-storms");
        public static readonly bool FlyingBirds = Enabled("-oz-ai-maps-no-flying-birds");
        public static readonly bool PortfolioOutfalls = Enabled("-oz-ai-maps-no-portfolio-outfalls");
        public static readonly bool RopeSway = Enabled("-oz-ai-maps-no-rope-sway");

        static bool Enabled(string disableFlag) => Array.IndexOf(Environment.GetCommandLineArgs(), disableFlag) < 0;

        // Some native crossings are baked into the tile art and never appear
        // in the building list. They carry traffic but cannot take damage.
        internal readonly struct FixedCrossing
        {
            public readonly int x, y, tiles;
            public readonly bool vertical;
            public FixedCrossing(int x, int y, int tiles, bool vertical)
            {
                this.x = x; this.y = y; this.tiles = tiles; this.vertical = vertical;
            }
            public string Name => $"FixedRoad_{x}_{y}";
            public int CenterX => 2 * x + (vertical ? 4 : tiles);
            public int CenterZ => 2 * y + (vertical ? tiles : 4);
            public OzAiTerrainV4.Bridge Envelope => new OzAiTerrainV4.Bridge(2*x, 2*y, 2*tiles, vertical);
        }

        internal static FixedCrossing[] FixedCrossings(ZMapData map)
        {
            bool desert = map.planet == "desert";
            if ((!desert && map.planet != "city" && map.planet != "arctic") || map.tiles == null || map.tiles.Length != map.width * map.height)
                return Array.Empty<FixedCrossing>();
            var uprightEnds = desert ? (365,368,445,448) : map.planet == "city" ? (376,379,474,477) : (260,262,340,342);
            var horizontalEnds = desert ? (390,450,394,454) : map.planet == "city" ? (400,460,404,464) : (176,195,179,199);
            var result = new System.Collections.Generic.List<FixedCrossing>();
            int w = map.width, h = map.height;
            // The four terminal rail tiles are biome-specific. Repeated middle
            // plates can vary, but both blocked rails must flank two road lanes.
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int start = y*w+x;
                bool vertical = map.tiles[start] == uprightEnds.Item1;
                if (!vertical && map.tiles[start] != horizontalEnds.Item1) continue;
                if (vertical ? x+3 >= w : y+3 >= h) continue;
                int across = vertical ? 1 : w, step = vertical ? w : 1;
                var (_, firstRight, lastLeft, lastRight) = vertical ? uprightEnds : horizontalEnds;
                if (map.tiles[start+3*across] != firstRight) continue;
                // Desert art includes a fifth shadow strip. On horizontal spans
                // the blocked edge moves onto that strip below the middle panels.
                int farBank = desert ? 5 : 4;
                bool water = false;
                for (int j = 0; j < (vertical ? h-y : w-x); j++)
                {
                    int i = start+j*step;
                    bool shadowRail = desert && !vertical && y+4<h && map.tiles[i+3*w] == 452 &&
                        map.tiles[i+4*w] == 472 && map.classes[i+4*w] == (int)ZClass.Impassable;
                    if (map.classes[i] != (int)ZClass.Impassable || (!shadowRail && map.classes[i+3*across] != (int)ZClass.Impassable) ||
                        map.classes[i+across] != (int)ZClass.Road || map.classes[i+2*across] != (int)ZClass.Road) break;
                    if (map.tiles[i] == lastLeft && map.tiles[i+3*across] == lastRight)
                    {
                        if (j < 4 || !water) break;
                        int right = x+(vertical ? 4 : j+1), bottom = y+(vertical ? j+1 : 4);
                        bool placed = false;
                        foreach (var obj in map.objects)
                        {
                            bool upright = obj.kind == "building:bridge_vert";
                            if (!upright && obj.kind != "building:bridge_horz") continue;
                            int length = 5+(obj.extra_links < 100 ? obj.extra_links : 0);
                            if (obj.x < right && obj.y < bottom && obj.x+(upright ? 4 : length) > x &&
                                obj.y+(upright ? length : 4) > y) { placed = true; break; }
                        }
                        if (!placed) result.Add(new FixedCrossing(x,y,j+1,vertical));
                        break;
                    }
                    bool Wet(int n) => map.classes[n] == (int)ZClass.Water || map.classes[n] == (int)ZClass.DeepWater;
                    if (j > 0 && (vertical ? x > 0 && x+farBank < w : y > 0 && y+farBank < h) &&
                        Wet(i-across) && Wet(i+farBank*across)) water = true;
                }
            }
            return result.ToArray();
        }

        // Fractured-ice artwork in the Arctic atlas. These identifiers carry no movement rule.
        public static bool ArcticIceArt(int tile) => tile is >= 246 and <= 248 or >= 264 and <= 268 or 284 or 285 or 288 or 289
            or >= 449 and <= 453 or 459 or >= 468 and <= 477;

        public static bool ArcticIceAt(ZMapData map, int index) =>
            map.tiles != null && index < map.tiles.Length && ArcticIceArt(map.tiles[index]) && map.classes[index] == (int)ZClass.Ground;

        // Native City layouts leave a single unpainted tile between each road and ramp.
        public static bool[] CityBridgeApproachRoads(ZMapData map)
        {
            var roads = new bool[map.width * map.height];
            foreach (var bridge in map.objects)
            {
                bool vertical = bridge.Type == "bridge_vert";
                if (!vertical && bridge.Type != "bridge_horz") continue;
                int length = 5 + (bridge.extra_links < 100 ? bridge.extra_links : 0);
                Join(-1, 1);
                Join(length, -1);

                void Join(int along, int towardDeck)
                {
                    for (int across = 1; across <= 2; across++)
                    {
                        int x = bridge.x + (vertical ? across : along);
                        int y = bridge.y + (vertical ? along : across);
                        int dx = vertical ? 0 : towardDeck, dy = vertical ? towardDeck : 0;
                        if (map.ClassAt(x, y) == ZClass.Ground && map.ClassAt(x - dx, y - dy) == ZClass.Road &&
                            map.ClassAt(x + dx, y + dy) == ZClass.Road)
                            roads[y * map.width + x] = true;
                    }
                }
            }
            return roads;
        }

        // The native deck tiles are road and solid. Reconnect the visible lava sheet only
        // where both banks of a bridge row lead into the same crossing.
        public static byte[] VolcanicBridgeLava(ZMapData map)
        {
            var coverage = new byte[map.width * map.height];
            foreach (var bridge in map.objects)
            {
                bool vertical = bridge.Type == "bridge_vert";
                if (!vertical && bridge.Type != "bridge_horz") continue;
                int length = 5 + (bridge.extra_links < 100 ? bridge.extra_links : 0);
                for (int along = 1; along < length - 1; along++)
                {
                    int left = Flank(-1, -2, along), right = Flank(4, 5, along);
                    if (left == 0 || right == 0) continue;
                    int first = Kind(-1, along) == 0 ? -1 : 0;
                    int last = Kind(4, along) == 0 ? 4 : 3;
                    for (int across = first; across <= last; across++)
                    {
                        var (x, y) = Tile(across, along);
                        if (x >= 0 && x < map.width && y >= 0 && y < map.height)
                            coverage[y * map.width + x] = (byte)Math.Min(left, right);
                    }
                }

                (int x, int y) Tile(int across, int along) =>
                    (bridge.x + (vertical ? across : along), bridge.y + (vertical ? along : across));

                int Kind(int across, int along)
                {
                    var (x, y) = Tile(across, along);
                    return map.LavaKind(x, y);
                }

                int Flank(int side, int outside, int along)
                {
                    var (x, y) = Tile(side, along);
                    int kind = map.LavaKind(x, y);
                    return kind == 0 && map.ClassAt(x, y) == ZClass.Impassable ? Kind(outside, along) : kind;
                }
            }
            return coverage;
        }

        // Where the atlas draws the pouring lip, in native tile coordinates.
        public static (int X, int Y) CityOutfallDirection(int tile) => tile switch
        {
            >= 240 and <= 243 => (0, 1),
            >= 244 and <= 247 => (-1, 0),
            >= 264 and <= 267 => (1, 0),
            _ => (0, 0)
        };
    }
}

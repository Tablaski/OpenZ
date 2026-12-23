using System;
using System.Collections.Generic;

namespace OpenZ.Sim
{
    /// <summary>
    /// The decoded original Zod map (Resources/OpenZ/Maps/Lxx_grid.json, written from p02_bb_origNN.map): tile classes,
    /// palette tiles, zones and the object list with Zod's own tile coordinates (object loc = tile * 16, zserver.cpp:831-833).
    /// </summary>
    [Serializable]
    public sealed class ZMapData
    {
        [Serializable] public sealed class Zone { public int x, y, w, h; }
        [Serializable]
        public sealed class Obj
        {
            public int x, y; public string owner, kind; public int ot, oid, blevel, extra_links, health_percent;
                                                                                                                                          
                                                                                                                                                             
            public string squad, start; public int[] at, camp;
            public string Category => kind.Split(':')[0];
            public string Type => kind.Split(':')[1];
        }

        public string file, planet;
        public int width, height;
        public int[] classes, tiles;
        public List<Zone> zones;
        public List<Obj> objects;
                                                                                                                                                             
        public List<Obj> heroes;
        /// <summary>DV152 (Sim/ZWorld.Lava.cs), level 7 only: per tile, row by row, 0 = no lava, 1 = lava crust, 2 = hot lava pool (the
        /// volcanic tileset's lava tiles, written by the level 7 import tool). Every lava tile keeps class Impassable as in Zod; only the
        /// lava rule, the sight grid and the view read this. Null or empty on every other map.</summary>
        public int[] lava;

        /// <summary>DV152: this map has lava tiles.</summary>
        public bool HasLava => lava != null && width > 0 && lava.Length == width * height;
        /// <summary>DV152: lava under tile (tx, ty): 0 none (also off the map and on maps without lava), 1 crust, 2 hot pool.</summary>
        public int LavaKind(int tx, int ty) => !HasLava || tx < 0 || ty < 0 || tx >= width || ty >= height ? 0 : lava[ty * width + tx];
        public bool LavaAt(int tx, int ty) => LavaKind(tx, ty) > 0;
        /// <summary>DV213 (Sim/ZWorld.Ice.cs), L10 or the L09 ice rule: per tile, row by row, 0 = none, 1 = open water, 2 = ice sheet, 3 = crossing; and the
        /// slab number (1..N) of a crossing tile. Every such tile keeps class Water as in Zod. Null or empty on every other map.</summary>
        public int[] ice, iceSlab;
        public bool HasIce => ice != null && iceSlab != null && width > 0 && ice.Length == width * height && iceSlab.Length == width * height;
        public int IceKind(int tx, int ty) => !HasIce || tx < 0 || ty < 0 || tx >= width || ty >= height ? 0 : ice[ty * width + tx];
        public int IceSlabAt(int tx, int ty) => !HasIce || tx < 0 || ty < 0 || tx >= width || ty >= height ? 0 : iceSlab[ty * width + tx];

        public int WidthPix => width * ZConst.TILE;
        public int HeightPix => height * ZConst.TILE;

        public static ZMapData FromJson(string json) => UnityEngine.JsonUtility.FromJson<ZMapData>(json);

        public ZClass ClassAt(int tx, int ty) =>
            tx < 0 || ty < 0 || tx >= width || ty >= height ? ZClass.Impassable : (ZClass)classes[ty * width + tx];

                                                                                                                                      
                                                                                                                                          
                                     
        public double TileWalkSpeed(int px, int py)
        {
            if (px < 0 || py < 0) return 0;
            int tx = px >> 4, ty = py >> 4;
            if (tx >= width || ty >= height) return 0;
            switch (ClassAt(tx, ty))
            {
                case ZClass.Impassable: return ZWorld.LavaDeviation && LavaAt(tx, ty) ? ZWorld.LavaWalkSpeed : 0;   // DV152 (Sim/ZWorld.Lava.cs)
                case ZClass.DeepWater: return 0;
                case ZClass.Road: return ZConst.ROAD_SPEED;
                case ZClass.Water: return ZConst.WATER_SPEED;
                default: return 1.0;
            }
        }
    }
}

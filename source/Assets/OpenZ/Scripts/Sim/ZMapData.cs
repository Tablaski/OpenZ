using System;
using System.Collections.Generic;
using System.Linq;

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
            /// <summary>DV108 (Sim/ZHeroSquad.cs), entries of <see cref="ZMapData.heroes"/> only: the hero squad kind, its members' start
            /// tiles (x0, y0, x1, y1, ...), how the view starts it ("lounger") and the tile of the campfire beside them; empty in every Zod entry.</summary>
            public string squad, start; public int[] at, camp;
            public string Category => kind.Split(':')[0];
            public string Type => kind.Split(':')[1];
        }

        public string file, planet;
        public bool aiMap, skirmish;
        public int width, height;
        public int[] classes, tiles;
        public List<Zone> zones;
        public List<Obj> objects;
        /// <summary>DV108 (Sim/ZHeroSquad.cs): extra hero squads placed on top of <see cref="objects"/> while the switch is on (Zod's maps: none).</summary>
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
        internal int[] ice, iceSlab;
        public bool HasIce => ice != null && iceSlab != null && width > 0 && height > 0 && ice.Length == (long)width * height && iceSlab.Length == ice.Length;
        public int IceKind(int tx, int ty) => !HasIce || tx < 0 || ty < 0 || tx >= width || ty >= height ? 0 : ice[ty * width + tx];
        public int IceSlabAt(int tx, int ty) => !HasIce || tx < 0 || ty < 0 || tx >= width || ty >= height ? 0 : iceSlab[ty * width + tx];

        public int WidthPix => width * ZConst.TILE;
        public int HeightPix => height * ZConst.TILE;

        const string WallMapFile = "p02_bb_orig10.map";

        // Keep custom-map serialization compatible with recordings made before ice was added.
        [Serializable]
        sealed class IceLayout
        {
            public int[] ice = null, iceSlab = null;
        }

        // Serialized in portfolio tiles. Recreate pristine slabs on every load,
        // never serialize wear, holes or vehicle state into an edited level.
        internal const int FreshIce = -4;
        internal bool PaintedIce => planet=="arctic" && file!=null && file.StartsWith("PM",StringComparison.Ordinal)
            && tiles!=null && classes!=null && tiles.Length==classes.Length && Array.IndexOf(tiles,FreshIce)>=0;
        internal bool BuildPaintedIce()
        {
            if(!PaintedIce)return true;
            if(width<=0||height<=0||(long)width*height!=classes.Length)return false;
            var kinds=new int[tiles.Length];
            for(int i=0;i<tiles.Length;i++)
                if(classes[i]==(int)ZClass.Water)kinds[i]=tiles[i]==FreshIce?3:1;
            var queue=new Queue<int>();
            // OzL10IceView has 64 shader columns. Widen local plates on large lakes.
            for(int span=2;span<2*Math.Max(width,height);span*=2)
            {
                var ids=new int[tiles.Length];
                int id=0;
                for(int start=0;start<ids.Length;start++)
                {
                    if(kinds[start]!=3||ids[start]!=0)continue;
                    ids[start]=++id;
                    int col=start%width/span,row=start/width/span;
                    void Enqueue(int x,int y)
                    {
                        if(x<0||y<0||x>=width||y>=height||x/span!=col||y/span!=row)return;
                        int k=y*width+x;
                        if(kinds[k]!=3||ids[k]!=0)return;
                        ids[k]=id;queue.Enqueue(k);
                    }
                    queue.Enqueue(start);
                    while(queue.Count>0)
                    {
                        int k=queue.Dequeue(),x=k%width,y=k/width;
                        Enqueue(x-1,y);Enqueue(x+1,y);Enqueue(x,y-1);Enqueue(x,y+1);
                    }
                }
                if(id>64)continue;
                ice=kinds;iceSlab=ids;return true;
            }
            return false;
        }
        public static ZMapData FromJson(string json)
        {
            var map = UnityEngine.JsonUtility.FromJson<ZMapData>(json);
            if (map != null && map.file == WallMapFile && !map.aiMap)
            {
                var layout = UnityEngine.JsonUtility.FromJson<IceLayout>(json);
                map.ice = layout?.ice;
                map.iceSlab = layout?.iceSlab;
            }
            else if(map!=null)map.BuildPaintedIce();
            return map;
        }

        public (int Vehicles, int Robots, int Fort) FactoryTech()
        {
            int Maximum(string kind) => objects.Where(obj => obj.kind == kind)
                .Select(obj => obj.blevel >= 0 && obj.blevel < 6 ? obj.blevel + 1 : 1).DefaultIfEmpty(0).Max();
            return (Maximum("building:vehicle_factory"), Maximum("building:robot_factory"),
                Math.Max(Maximum("building:fort_front"), Maximum("building:fort_back")));
        }

        public static Team ParseOwner(string owner) => owner switch
        {
            "red" => Team.Red, "blue" => Team.Blue, "green" => Team.Green, "yellow" => Team.Yellow,
            "purple" => Team.Purple, "teal" => Team.Teal, "white" => Team.White, "black" => Team.Black,
            _ => Team.Neutral,
        };

        public ZClass ClassAt(int tx, int ty) =>
            tx < 0 || ty < 0 || tx >= width || ty >= height ? ZClass.Impassable : (ZClass)classes[ty * width + tx];

        /// <summary>zmap.cpp:598-615 GetTileWalkSpeed at a pixel: impassable 0, road 1.689, water 0.7, else 1. DV152: a lava tile (an
        /// Impassable tile in Zod) walks at <see cref="ZWorld.LavaWalkSpeed"/> while the lava rule is on (only a robot the player sent in
        /// is ever there).</summary>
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

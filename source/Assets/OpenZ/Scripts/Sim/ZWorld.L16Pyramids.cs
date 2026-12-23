using System;
using System.Collections.Generic;

namespace OpenZ.Sim
{
                 
                                                                                                                                   
                                                                                                                             
                                                                                                                             
                                                                                                                                  
                                                                                                                        
                                          
                                                                                                                                   
                                                                                                          
                                                                                                                                    
                                                                                                                                 
                                                                                                                        
                                                                                                                                 
                                                                                                                            
                                                                                                                                 
                                                                                                                                  
                                                                                                             
                                                                                                       
                                                                                                                                  
                                                                                                                                    
                                                                                                                                
                                                                                                                                   
                                                                                                                            
                                                                                                                       
                                                                                                                 
                  
    public sealed partial class ZWorld
    {
        /// <summary>DV89 switch (off = the pyramids are scenery on closed tiles: nothing to target, nothing breaks; every closed
        /// tile of the level is a cliff for direct fire, the low pieces' tiles included).</summary>
        public static bool L16PyramidsDeviation = true;
        public const string L16MapFile = "p02_bb_orig16.map";
        /// <summary>Hit points of the big and of the small pyramid (a map object has 1666). Set so that ONE heavy tank with the attack
        /// order needs 35 to 45 s for the big one and 18 to 25 s for the small one: a heavy tank's two shells of a 4.09 s cycle take
        /// about 1870 points each off a pyramid (counted: 1839 and 1891 a hit) (2500 at the middle of its square, less with the shot's scatter of 16 px).</summary>
        public static readonly int[] L16PyramidHitPoints = { 35400, 20800 };
        /// <summary>uid (= the drawn pyramid's object name) and footprint (first tile x, y, tiles wide, tiles deep).</summary>
        public static readonly string[] L16PyramidUids = { "L16_PyramidBig", "L16_PyramidSmall" };
        public static readonly int[][] L16PyramidTiles = { new[] { 93, 17, 8, 8 }, new[] { 96, 88, 6, 6 } };
                                                                                                                               
                                                                                                                 
        public static readonly int[] L16LowTiles = { 4, 4, 5, 42, 5, 43, 5, 44, 6, 42, 6, 43, 6, 44, 6, 48, 6, 102, 6, 103, 6, 104, 7, 42, 7, 43, 7, 44, 7, 46, 7, 47, 7, 48, 7, 102, 7, 103, 7, 104, 8, 46, 8, 47, 8, 48, 8, 104, 39, 0, 41, 0, 63, 90, 64, 90, 65, 90, 68, 86, 68, 88, 68, 89, 69, 88, 69, 89, 95, 41, 95, 43, 95, 125, 95, 126, 96, 43, 96, 125, 96, 126, 97, 43, 97, 81, 97, 86, 97, 87, 97, 126, 98, 40, 98, 79, 98, 81, 98, 86, 98, 87, 99, 81, 102, 40, 102, 41, 102, 42 };
        /// <summary>The pyramids created at map load (read only for the view, the sight grid and the checks).</summary>
        public readonly List<ZObject> L16Pyramids = new List<ZObject>();

        void AddL16Pyramids()
        {
            if (!L16PyramidsDeviation || Map == null || !string.Equals(Map.file, L16MapFile, StringComparison.OrdinalIgnoreCase)) return;
            for (int k = 0; k < L16PyramidUids.Length; k++)
            {
                var t = L16PyramidTiles[k];
                var o = CreateObject("map_item", DetailPropType, t[0] * 16, t[1] * 16, Team.Neutral);
                o.WidthPix = t[2] * 16; o.HeightPix = t[3] * 16; o.SetCords(t[0] * 16, t[1] * 16);
                o.MaxHealth = o.Health = L16PyramidHitPoints[k];
                o.BlockTiles = new int[0];                                             // its tiles are closed by the level data and stay closed in every stage
                o.IsDestroyableImpass = false;
                DetailProps.Add(o); DetailPropUid[o.Id] = L16PyramidUids[k]; L16Pyramids.Add(o);
            }
            sight = null;                                                              // a sight grid built before this point (none today) is built again with the pyramids in it
        }

                                                                                                                                     
                                                                                                                                      
                                                                                                                                  
                                                                                                               
        internal void L16SightTiles(int[] tileObj, List<ZObject> blockers)
        {
            if (L16Pyramids.Count == 0 || Map == null) return;
            int w = Map.width, h = Map.height;
            foreach (var p in L16Pyramids)
            {
                for (int ty = p.LocY >> 4; ty < (p.LocY + p.HeightPix) >> 4; ty++)
                    for (int tx = p.LocX >> 4; tx < (p.LocX + p.WidthPix) >> 4; tx++)
                        if (tx >= 0 && ty >= 0 && tx < w && ty < h) tileObj[ty * w + tx] = p.Id;
                blockers.Add(p);
            }
            for (int i = 0; i + 1 < L16LowTiles.Length; i += 2)
            {
                int lx = L16LowTiles[i], ly = L16LowTiles[i + 1];
                if (lx >= 0 && ly >= 0 && lx < w && ly < h && tileObj[ly * w + lx] == -1) tileObj[ly * w + lx] = 0;
            }
        }

        /// <summary>How many tiles of a pyramid's footprint a robot or a vehicle can still enter (0 when the level data closes them all).</summary>
        public int L16PyramidOpenTiles(int k)
        {
            if (k < 0 || k >= L16PyramidTiles.Length) return 0;
            var t = L16PyramidTiles[k]; int open = 0;
            for (int x = t[0]; x < t[0] + t[2]; x++)
                for (int y = t[1]; y < t[1] + t[3]; y++)
                    if (Path.TilePassable(x, y, true) || Path.TilePassable(x, y, false)) open++;
            return open;
        }
    }
}

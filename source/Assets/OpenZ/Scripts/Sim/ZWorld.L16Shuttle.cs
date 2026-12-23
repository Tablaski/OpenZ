using System;
using System.Collections.Generic;

namespace OpenZ.Sim
{
                 
                                                                                                                                   
                                                                                                                                    
                                                                                                                  
                                                                                                                               
                                                                                                          
                                                                                                                                   
                                                                                                                                
                                                                                             
                                                                                                                                 
                                                                                                                       
                                                                                                                                  
                                                                                                                             
                                             
                                                                                                                      
                                                                                                                                    
                                                                                                                                  
                                                                                                                                  
                                                                                                                             
                                                                                                                                
                                                                                                       
                                                                                                                            
                                                                                                                               
                                                                                                                                   
                                                                                                                              
                                                                                                                                  
                                                                                                                               
                                                                                         
                                                                                                                                
                                                                             
                  
    public sealed partial class ZWorld
    {
        /// <summary>DV95 switch (off = the map as it is: the hut on its tile, no shuttle in the rules).</summary>
        public static bool L16ShuttleDeviation = true;
        /// <summary>uid = the drawn ship's object name (the detail hub binds by it).</summary>
        public const string L16ShuttleUid = "L16_Shuttle";
        /// <summary>The ship's square: first tile x, y, tiles wide, tiles deep.</summary>
        public static readonly int[] L16ShuttleSquare = { 59, 115, 4, 4 };
        /// <summary>The tile the view's searchlight stands on, south-east of the square (nothing in the rules: the tile stays open).</summary>
        public static readonly int[] L16ShuttleSearchlightTile = { 63, 119 };
        /// <summary>The number of tiles of the ship's square (16).</summary>
        public static int L16ShuttleTiles => L16ShuttleSquare[2] * L16ShuttleSquare[3];
        /// <summary>The hut of the map the ship stands in the place of (tile x, y).</summary>
        public static readonly int[] L16ShuttleHutTile = { 61, 117 };
                                                                                                                                      
                                                                                                                                      
        public static readonly int[] L16CampHutTile = { 67, 119 };
        /// <summary>True when that hut was found and taken out of the rules at map load.</summary>
        public bool L16CampHutRemoved { get; private set; }
        /// <summary>Hit points as a number of huts: one hut for each tile of its square.</summary>
        public const int L16ShuttleHutsOfHealth = 16;
        /// <summary>The standing ship blocks direct fire and sight across its square, as the hut it replaces did on its tile
        /// (false = a shot at a rock or hut behind it, and a unit's eyes, pass over it as over any other detail).</summary>
        public static bool L16ShuttleBlocksFire = true;
        /// <summary>The shuttle created at map load (null on any other level or with the switch off).</summary>
        public ZObject L16Shuttle { get; private set; }
        /// <summary>True when the hut of the map was found on its tile and taken out of the rules at map load.</summary>
        public bool L16ShuttleHutRemoved { get; private set; }
        /// <summary>How many tiles the shuttle closed at map load (16 on the map as it is).</summary>
        public int L16ShuttleTilesClosed { get; private set; }
                                                                                                                                 
        public int L16ShuttleHitPoints => (int)(S.hut_item_health * ZConst.MAX_UNIT_HEALTH) * L16ShuttleHutsOfHealth;

        /// <summary>ZWorld.Create hook, right after the pyramids.</summary>
        void AddL16Shuttle()
        {
            if (!L16ShuttleDeviation || Map == null || !string.Equals(Map.file, L16MapFile, StringComparison.OrdinalIgnoreCase)) return;
            // the hut of the map leaves the rules; its tile opens as a destroyed hut's does
            ZObject hut = null;
            foreach (var o in Objects)
                if (o.Kind == ZKind.MapItem && o.Type == "hut" && !o.Destroyed && o.LocX == L16ShuttleHutTile[0] * 16 && o.LocY == L16ShuttleHutTile[1] * 16) { hut = o; break; }
            if (hut != null) { DeleteObject(hut); L16ShuttleHutRemoved = true; }
            ZObject camp = null;                                                       // item 174: the hut beside the start camp leaves the rules too
            foreach (var o in Objects)
                if (o.Kind == ZKind.MapItem && o.Type == "hut" && !o.Destroyed && o.LocX == L16CampHutTile[0] * 16 && o.LocY == L16CampHutTile[1] * 16) { camp = o; break; }
            if (camp != null) { DeleteObject(camp); L16CampHutRemoved = true; }
            if (L16ShuttleReplaced()) return;                                          // DV118: the playable shuttle instead of the decoration, or none at all with the option SHUTTLE off (ZWorld.Shuttle.cs)
            var q = L16ShuttleSquare;
            var s = CreateObject("map_item", DetailPropType, q[0] * 16, q[1] * 16, Team.Neutral);
            s.WidthPix = q[2] * 16; s.HeightPix = q[3] * 16; s.SetCords(q[0] * 16, q[1] * 16);
            s.MaxHealth = s.Health = L16ShuttleHitPoints;
            var block = new List<int>();
            for (int y = q[1]; y < q[1] + q[3]; y++)
                for (int x = q[0]; x < q[0] + q[2]; x++)
                    if (Path.TilePassable(x, y, true) && !TileTakenByProp(x, y) && !TileHasObject(x, y, s)) { block.Add(x); block.Add(y); }
            s.BlockTiles = block.ToArray();
            s.IsDestroyableImpass = s.BlockTiles.Length > 0;
            if (s.IsDestroyableImpass) SetMapImpassables(s);
            L16ShuttleTilesClosed = s.BlockTiles.Length / 2; DetailPropBlockedTiles += L16ShuttleTilesClosed;
            DetailProps.Add(s); DetailPropUid[s.Id] = L16ShuttleUid; L16Shuttle = s;
            sight = null;                                                              // a sight grid built before this point (none today) is built again: without the hut, with the ship
        }

        /// <summary>ZSight hook (its constructor, beside the pyramids' line). Level 16 with the switch on: the ship's square is
        /// entered under the ship's id, standing or destroyed (a destroyed one no longer blocks, whenever the grid is built).
        /// Any other level, or the switch off: there is no ship and nothing happens.</summary>
        internal void L16ShuttleSightTiles(int[] tileObj, List<ZObject> blockers)
        {
            var s = L16Shuttle; if (s == null || !L16ShuttleBlocksFire || Map == null) return;
            int w = Map.width, h = Map.height;
            for (int ty = s.LocY >> 4; ty < (s.LocY + s.HeightPix) >> 4; ty++)
                for (int tx = s.LocX >> 4; tx < (s.LocX + s.WidthPix) >> 4; tx++)
                    if (tx >= 0 && ty >= 0 && tx < w && ty < h) tileObj[ty * w + tx] = s.Id;
            blockers.Add(s);
        }

        /// <summary>How many tiles of the ship's square block direct fire and sight now (16 while it stands, 0 when it is destroyed).</summary>
        public int L16ShuttleSightBlocked()
        {
            var q = L16ShuttleSquare; int n = 0;
            for (int y = q[1]; y < q[1] + q[3]; y++)
                for (int x = q[0]; x < q[0] + q[2]; x++)
                    if (Sight.BlockedTile(x, y)) n++;
            return n;
        }

        /// <summary>How many tiles of the ship's square a robot or a vehicle can enter now (0 while it stands, 16 when it is destroyed).</summary>
        public int L16ShuttleOpenTiles()
        {
            var q = L16ShuttleSquare; int open = 0;
            for (int y = q[1]; y < q[1] + q[3]; y++)
                for (int x = q[0]; x < q[0] + q[2]; x++)
                    if (Path.TilePassable(x, y, true) || Path.TilePassable(x, y, false)) open++;
            return open;
        }
    }
}

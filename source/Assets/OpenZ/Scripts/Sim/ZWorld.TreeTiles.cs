using System.Collections.Generic;

namespace OpenZ.Sim
{
                 
                                                                                                                                     
                                                                                                                                    
                                                                                                                 
                                                                                                                                       
                                                                                                                                 
                                                                                                                                     
                                                                                                                                      
                                                 
                                                                                                                                 
                                                                                                                              
                                                                                                                        
                                                                                                         
                                                                                                                                      
                                                                                                                                      
                                                        
                                                                                                                                    
                                                                                                                                    
                                                                                                                                    
                                                                                                           
                                                                                                                                 
                                                                                                                                 
                                                                                            
                  
    public sealed partial class ZWorld
    {
        /// <summary>DV88 switch (off = no tree objects: the tiles under the trees are open, as the map file has them).</summary>
        public static bool TreeTilesDeviation = true;
        /// <summary>A tree's hit points as a share of a rock's: clearly weaker than a rock, the same class of health (map items).</summary>
        public const double TreeHealthOfRock = 0.5;
        /// <summary>The tree objects created at map load, in the list's order (read only for the view and the checks).</summary>
        public readonly List<ZObject> TreeTiles = new List<ZObject>();
        /// <summary>How many of them closed their tile at map load (the tile was open in the level data and nothing stood on it).</summary>
        public int TreeTilesClosed { get; private set; }
        readonly HashSet<int> treeTileIds = new HashSet<int>();

        /// <summary>Hit points of a tree (625 with Zod's settings).</summary>
        public int TreeHealth => (int)(S.rock_item_health * TreeHealthOfRock * ZConst.MAX_UNIT_HEALTH);
        /// <summary>Is this object one of the trees (standing or destroyed)?</summary>
        public bool IsTreeTile(ZObject o) => o != null && treeTileIds.Contains(o.Id);

        /// <summary>ZWorld.Create hook, right after the destructible details.</summary>
        void AddTreeTiles()
        {
            if (!TreeTilesDeviation || Map == null) return;
            var set = ZTreeTilesData.For(Map.file);
            if (set == null) return;
            bool spruce = set==ZTreeTilesData.L09 || set==ZTreeTilesData.L11;
            if(spruce && (!DetailPropsDeviation || Map.planet!="arctic"))return;
            bool spring = set == ZTreeTilesData.L12;
            bool grove = set == ZTreeTilesData.L13 || set==ZTreeTilesData.L14 || set==ZTreeTilesData.L15;
            if(grove && (!DetailPropsDeviation || Map.planet!="jungle"))return;
            if (spring && (!DetailPropsDeviation || Map.width!=94 || Map.height!=120 || Map.planet!="arctic")) return;
            for (int k = 0; k < set.Uids.Length && 2 * k + 1 < set.Tiles.Length; k++)
            {
                int x = set.Tiles[2 * k], y = set.Tiles[2 * k + 1];
                // Imported trees already have health, identity and one blocked tile.
                // Attach their visible crown to that target. Never double the target.
                if (grove || spruce || (spring && k<26))
                {
                    var existing=Objects.Find(a=>a.Kind==ZKind.MapItem && a.LocX==16*x && a.LocY==16*y &&
                        (grove ? a.Type=="map_object19" || a.Type=="map_object20" : a.Type=="map_object2" || a.Type=="map_object3"));
                    if(existing==null) continue;
                    treeTileIds.Add(existing.Id);
                    TreeTiles.Add(existing); DetailProps.Add(existing); DetailPropUid[existing.Id]=set.Uids[k];
                    continue;
                }
                var o = CreateObject("map_item", DetailPropType, x * 16, y * 16, Team.Neutral);
                o.MaxHealth = o.Health = TreeHealth;
                treeTileIds.Add(o.Id);
                bool closes = !spring && Path.TilePassable(x, y, true) && !TileTakenByProp(x, y) && !TileHasObject(x, y, o);   // as a detail prop: only a tile that was open at load
                o.BlockTiles = closes ? new[] { x, y } : new int[0];
                o.IsDestroyableImpass = closes;
                if (closes) { SetMapImpassables(o); TreeTilesClosed++; DetailPropBlockedTiles++; }
                TreeTiles.Add(o); DetailProps.Add(o); DetailPropUid[o.Id] = set.Uids[k];                          // the view binds the drawn tree by its name (DetailPropHub)
            }
        }

        /// <summary>SetMapImpassables for a tree tile (called from DetailPropImpassables). Set: a destroyable barrier like a rock's
        /// tile. Cleared: ground and road open as a rock's tile does; shallow water gets its own path rule back (vehicles never
        /// enter water, so Zod's SetImpassable(false) would be wrong there: ZWorld.Wrecks.cs).</summary>
        void TreeTileImpassables(ZObject o, bool set)
        {
            var b = o.BlockTiles; if (b == null || b.Length < 2) return;
            int x = b[0], y = b[1];
            if (set) { Path.SetImpassable(x, y, true, true); return; }
            var c = Map.ClassAt(x, y);
            if (c == ZClass.Ground || c == ZClass.Road) Path.SetImpassable(x, y, false);
            else Path.SetTileInfo(x, y, c == ZClass.Water ? PfTile.Water : PfTile.Impassable);
        }
    }
}

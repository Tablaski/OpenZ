using System;
using System.Collections.Generic;

namespace OpenZ.Sim
{
                 
                                                                                                                                    
                                                                                                                              
                                                                                                                             
                                                                                                                
                                                                                                                                   
                                                                                                                                 
                                                      
                                                                                                                                
                                                                                                                             
                                                                                                                       
                                                                                                                            
                                                                                                                               
                                                                                                 
                                                                                                             
                                                                                                                                  
                                                                                                                     
                                                                                                                              
                                                                                                                                
                                                               
                  
    public sealed partial class ZWorld
    {
        /// <summary>DV39 switch (off = Zod: no wreck objects, the harbour water is open everywhere).</summary>
        public static bool HarbourWrecksDeviation = true;
        public const string WreckType = "wreck";
        /// <summary>The harbour wrecks created at map load (read only for the view: HarbourDetails binds its models to them).</summary>
        public readonly List<ZObject> Wrecks = new List<ZObject>();

        /// <summary>ZWorld.Create hook, right after the map objects (so every Zod object keeps its id; the wrecks come next).</summary>
        void AddHarbourWrecks()
        {
            if (!HarbourWrecksDeviation || Map == null || !string.Equals(Map.file, ZWrecksData.MapFile, StringComparison.OrdinalIgnoreCase)) return;
            var t = ZWrecksData.Tiles;
            for (int k = 0; k + 3 < t.Length; k += 4)
            {
                int tx = t[k], ty = t[k + 1], w = t[k + 2], h = t[k + 3];
                if (!WreckSpotFree(tx, ty, w, h)) continue;                                   // defensive: never on land, a unit or an object
                var o = CreateObject("map_item", WreckType, tx * 16, ty * 16, Team.Neutral);
                o.WidthPix = w * 16; o.HeightPix = h * 16; o.SetCords(tx * 16, ty * 16);
                o.IsDestroyableImpass = true;                                                 // SetClassFlags gave AttackedByExplosives
                o.VehicleWreck = true;   // 1.5 DV192 / DV193 (kit sim_notes11): a car wreck the heavy tank, the Bizon and the Mammoth crush
                o.MaxHealth = o.Health = (int)(S.map_item_health * ZConst.MAX_UNIT_HEALTH);   // Zod map object HP (1667)
                SetMapImpassables(o);                                                         // the whole footprint, destroyable
                Wrecks.Add(o);
            }
        }

                                                                                                                                 
                                                                                                                         
                                                                                                                                  
                                                             
        void WreckImpassables(ZObject o, bool set)
        {
            BigTankWreckTiles(o, set);   // 1.5 DV192 / DV193 (kit sim_notes11): a car wreck opens for the crushing tanks (Sim/ZBigTanks.Ground.cs)
            int tx = o.LocX / 16, ty = o.LocY / 16, w = Math.Max(1, o.WidthPix / 16), h = Math.Max(1, o.HeightPix / 16);
            for (int i = tx; i < tx + w; i++)
                for (int j = ty; j < ty + h; j++)
                {
                    if (set) { Path.SetImpassable(i, j, true, true); continue; }
                    var c = Map.ClassAt(i, j);
                    Path.SetTileInfo(i, j, c == ZClass.Water ? PfTile.Water : c == ZClass.Road ? PfTile.Road : c == ZClass.Ground ? PfTile.Normal : PfTile.Impassable);
                }
        }

        bool WreckSpotFree(int tx, int ty, int w, int h)
        {
            for (int i = tx; i < tx + w; i++)
                for (int j = ty; j < ty + h; j++)
                    if (Map.ClassAt(i, j) != ZClass.Water || !Path.TilePassable(i, j, true)) return false;
            var probe = new ZObject { WidthPix = w * 16, HeightPix = h * 16 }; probe.SetCords(tx * 16, ty * 16);
            foreach (var o in Objects) if (!o.Destroyed && probe.IntersectsObject(o)) return false;
            return true;
        }

        /// <summary>ZObject.CausesImpassAtCoord for a wreck: any tile of its footprint (a rock blocks only its bottom tile).</summary>
        internal static bool WreckCausesImpassAt(ZObject o, int x, int y)
        {
            int tx = o.LocX >> 4, ty = o.LocY >> 4, px = x >> 4, py = y >> 4;
            return px >= tx && px < tx + Math.Max(1, o.WidthPix >> 4) && py >= ty && py < ty + Math.Max(1, o.HeightPix >> 4);
        }
    }
}

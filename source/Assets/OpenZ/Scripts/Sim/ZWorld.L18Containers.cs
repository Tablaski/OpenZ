using System;
using System.Collections.Generic;

namespace OpenZ.Sim
{
                 
                                                                                                                                           
                                                                                                                                               
                                                                                                                                               
                                                                     
                            
                                                                                                                                                 
                                                                                                                                              
                                                                                                                                                        
                                                                                                                                                
                                                                                                                                             
                                                                                                                                                  
                                                                                                                                            
                                                                                                                                    
               
                                                                                                                                               
                                                                                                                                          
                                                                                                                                               
                                                                                                                                                
                                                                                                                                              
                                                                                                                                             
                                                                                                                                              
                                                                                                                                             
                                                                                                                                   
                  
    public sealed partial class ZWorld
    {
        /// <summary>DV201 switch (off = Zod: level 18's water is open everywhere, no container).</summary>
        public static bool L18ContainersDeviation = false;
        /// <summary>Tile x, tile y, width, height (tiles) of each container's footprint (see View/OzL18Containers.cs for the drawn pose).</summary>
        public static readonly int[] L18ContainerTiles =
        {
            7, 29, 3, 1,      // N1 the north-west harbour mouth (west of the dry crossing), tilted
            92, 44, 1, 3,     // N2 the east side canal north of the river, nose down
            99, 28, 2, 3,     // N3 the north canal east of the fort: a pair leaning on each other (2 tiles wide: it leans out over its west tile) ...
            101, 28, 1, 3,    // N4 ... its partner
            47, 64, 3, 1,     // P1 the west pool beside the west bridge's span, rolled
            33, 70, 1, 3,     // S1 the west side canal south of the river, on its side
            27, 100, 1, 3,    // S2 the south-west canal arm, tilted
        };
        public static readonly string[] L18ContainerIds = { "N1", "N2", "N3", "N4", "P1", "S1", "S2" };
        /// <summary>The containers made at map load (read only for the view and the checks).</summary>
        public readonly List<ZObject> L18Containers = new List<ZObject>();
        /// <summary>Footprints refused at map load (a tile not open shallow water, or an object on it).</summary>
        public int L18ContainersRefused { get; private set; }

        /// <summary>ZWorld.Create hook, the last object step (after DV198's drivers): each container as a DV39-style wreck map item.</summary>
        void AddL18Containers()
        {
            L18Containers.Clear(); L18ContainersRefused = 0;
            if (!L18ContainersDeviation || !L18Map) return;
            var t = L18ContainerTiles;
            for (int k = 0; k + 3 < t.Length; k += 4)
            {
                int tx = t[k], ty = t[k + 1], w = t[k + 2], h = t[k + 3];
                if (!WreckSpotFree(tx, ty, w, h)) { L18ContainersRefused++; continue; }   // the harbour wrecks' own test: every tile shallow water, passable, no object
                var o = CreateObject("map_item", WreckType, tx * 16, ty * 16, Team.Neutral);
                o.WidthPix = w * 16; o.HeightPix = h * 16; o.SetCords(tx * 16, ty * 16);
                o.IsDestroyableImpass = true;                                                 // SetClassFlags gave AttackedByExplosives (a map item)
                o.VehicleWreck = false;                                                       // a steel container, not a car wreck: never crushed (DV193)
                o.MaxHealth = o.Health = (int)(S.map_item_health * ZConst.MAX_UNIT_HEALTH);   // Zod map object HP (1667)
                SetMapImpassables(o);                                                         // the whole footprint, destroyable (WreckImpassables)
                L18Containers.Add(o);
            }
        }

        /// <summary>DV201: the container index of a sim object (-1 = not one of them); the view and the checks.</summary>
        public int L18ContainerIndex(ZObject o)
        {
            if (o == null) return -1;
            var t = L18ContainerTiles;
            for (int k = 0; k + 3 < t.Length; k += 4)
                if (o.Type == WreckType && o.LocX == t[k] * 16 && o.LocY == t[k + 1] * 16 && o.WidthPix == t[k + 2] * 16 && o.HeightPix == t[k + 3] * 16) return k / 4;
            return -1;
        }

                                                                                                                             
        public static IDisposable L18ContainersOff() => new L18ContainersOffHold();
        sealed class L18ContainersOffHold : IDisposable
        {
            readonly bool a = L18ContainersDeviation;
            public L18ContainersOffHold() { L18ContainersDeviation = false; }
            public void Dispose() { L18ContainersDeviation = a; }
        }
    }
}

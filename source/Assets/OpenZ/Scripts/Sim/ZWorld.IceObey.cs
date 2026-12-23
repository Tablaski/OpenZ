using System;

namespace OpenZ.Sim
{
                 
                                                                                                                                             
                                                                                                                                         
                 
                                                                                                                                                
                                                                                                                                            
                                                                                                                                                
                                                                                                                          
                                                                                                                                            
                                                                                                                                       
                                                                                                                                             
                                                                                                                                            
                                                                                                                                
                                                                                                                                            
                                                                                                                                            
                                                                                                                                              
                                                                                                                                            
                                                                                                                                               
                                                                                                                                               
                                                                                                                                        
                                                                                                                                              
                                                                                                                                              
                                                                                                                    
                                                                                                                                               
                                                                                                                                           
                                                                                                                       
                  
    public sealed partial class ZWorld
    {
        /// <summary>N36 switch: a human player's own move / attack order paths over a cracked ford as over whole ice.</summary>
        public static bool IceObeyOrders = true;

        /// <summary>Counter (checks and the view's note only, never read by the rules): waypoints that kept the player-order mark.</summary>
        public int IceObeyMarked;

        /// <summary>SendWaypoints hook: the mark the order input gave this waypoint is kept only for a human team's MOVE or ATTACK.</summary>
        internal bool IceObeyMark(Team team, ZWaypoint w)
        {
            if (!w.humanOrder || !IceObeyOrders) return false;
            if (w.mode != WpMode.Move && w.mode != WpMode.Attack) return false;
            if (!IsHumanTeam(team)) return false;
            IceObeyMarked++;
            return true;
        }

        /// <summary>GridKindOf hook: grid kind k of vehicle o, or its player-order grid when o is a human team's vehicle on its player's own order
        /// on an ice map (k Zod's vehicle grid or the heavy grid only).</summary>
        int IceObeyKind(ZObject o, int k)
        {
            if (!IceObeyOrders || (k != ZPathFinder.GridZod && k != ZPathFinder.GridHeavy)) return k;
            if (!IceDeviation || iceSlabs.Count == 0 || o == null || o.Waypoints.Count == 0 || !o.Waypoints[0].humanOrder) return k;
            if (!IsHumanTeam(o.Owner)) return k;
            return Path.IceObeyKindFor(k);
        }

        /// <summary>Checks: vehicle o's path searches run on a player-order grid now.</summary>
        public bool IceObeyNow(ZObject o) => o != null && o.Kind == ZKind.Vehicle && !o.IsHovercraft && GridKindOf(o) >= ZPathFinder.GridZodOrder;
    }

    public sealed partial class ZPathFinder
    {
        /// <summary>Kit l10_ice_orders (N36): the player-order grids: Zod's vehicle grid / the heavy grid with a cracked slab weighed as whole.</summary>
        public const int GridZodOrder = 5, GridHeavyOrder = 6;

        Info[,] zordG, zordNR, hordG, hordNR;

        /// <summary>The player-order grids exist (an ice map, the switch on).</summary>
        public bool IceObeyLive => zordG != null;

        /// <summary>GridKindOf: the player-order kind for base kind k (k itself when the grids do not exist).</summary>
        public int IceObeyKindFor(int k) => zordG == null ? k : k == GridZod ? GridZodOrder : k == GridHeavy ? GridHeavyOrder : k;

        /// <summary>Kind(): a player-order kind is valid only while its grids exist.</summary>
        bool IceObeyKindOk(int kind) => (kind == GridZodOrder || kind == GridHeavyOrder) && zordG != null;

        /// <summary>GridKind (ZReach's component sets, the Bizon's tests): a player-order kind reads as its base kind (same passability).</summary>
        static int IceObeyBase(int kind) => kind == GridHeavyOrder ? GridHeavy : kind == GridZodOrder ? GridZod : kind;

        /// <summary>VG / VGN: the player-order grid of the kind now.</summary>
        Info[,] IceObeyGrid(bool noRocks) => gridKind == GridHeavyOrder ? (noRocks ? hordNR : hordG) : (noRocks ? zordNR : zordG);

        /// <summary>VR: a player-order grid's regions are its base grid's.</summary>
        int[,] IceObeyRegion() => gridKind == GridHeavyOrder ? heavyRegion : vehicleRegion;

        /// <summary>IceReset hook (IceInit, before the crossings are set): the copies, or none with the switch off.</summary>
        void IceObeyReset()
        {
            zordG = zordNR = hordG = hordNR = null;
            if (!ZWorld.IceObeyOrders || vehicle == null || heavyG == null) return;
            zordG = (Info[,])vehicle.Clone(); zordNR = (Info[,])vehicleNoRocks.Clone();
            hordG = (Info[,])heavyG.Clone(); hordNR = (Info[,])heavyNR.Clone();
        }

        /// <summary>IceMirror hook (KindPass): the tile as on Zod's vehicle grid / the heavy grid; a tile whose 2x2 touches a crossing gets the
        /// player-order weights again.</summary>
        void IceObeyMirror(int x, int y)
        {
            if (zordG == null) return;
            zordG[x, y] = vehicle[x, y]; zordNR[x, y] = vehicleNoRocks[x, y];
            hordG[x, y] = heavyG[x, y]; hordNR[x, y] = heavyNR[x, y];
            if (IceObeyNear(x, y)) IceObeyRewide(x, y);
        }

        bool IceObeyNear(int i, int j)
        {
            if (iceT == null) return false;
            if (iceT[i, j] != 0) return true;
            if (i + 1 < W && iceT[i + 1, j] != 0) return true;
            if (j + 1 < H && iceT[i, j + 1] != 0) return true;
            return i + 1 < W && j + 1 < H && iceT[i + 1, j + 1] != 0;
        }

        /// <summary>IceRewide hook (per tile of its box) and IceObeyMirror: Zod's 2x2 sums of the player-order weights. A crossing tile of any
        /// state weighs its plain base weight on both order grids (no crack weight, no heavy weight); a broken tile is closed by its
        /// passability (IceSetTile, KindPass), not by a weight.</summary>
        void IceObeyRewide(int i, int j)
        {
            if (zordG == null || iceT == null) return;
            int s = baseSide[i, j], d = baseDiag[i, j];
            if (i + 1 < W) { s += baseSide[i + 1, j]; d += baseDiag[i + 1, j]; }
            if (j + 1 < H) { s += baseSide[i, j + 1]; d += baseDiag[i, j + 1]; }
            if (i + 1 < W && j + 1 < H) { s += baseSide[i + 1, j + 1]; d += baseDiag[i + 1, j + 1]; }
            zordG[i, j].side = zordNR[i, j].side = s; zordG[i, j].diag = zordNR[i, j].diag = d;
            hordG[i, j].side = hordNR[i, j].side = s; hordG[i, j].diag = hordNR[i, j].diag = d;
        }

        /// <summary>Checks: the side weight of a tile on a player-order grid (0 off the map or without the grids).</summary>
        public int IceObeyWeight(int tx, int ty, bool heavy) => zordG == null || !TileOnMap(tx, ty) ? 0 : heavy ? hordG[tx, ty].side : zordG[tx, ty].side;
    }
}

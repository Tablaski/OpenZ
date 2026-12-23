namespace OpenZ.Sim
{
                 
                                                                                                                                  
                                                                                                                                 
                                                                                                                                
                                                                                                                              
                                                                                       
                                                                                                                                    
                  
    public sealed partial class ZWorld
    {
        /// <summary>true (default): no gun on water or on impassable ground. false: the Zod rule (no terrain check).</summary>
        public static bool GunGroundRule = true;

                                                                                     
        public enum GunSpot { Ok, NoZone, OutsideZone, Water, RoughGround, Blocked }

        /// <summary>The 2x2 spot stands on plain ground or road only (always true with the rule off, and on a fort tower spot).</summary>
        public bool GunGroundOk(int tx, int ty)
        {
            if (!GunGroundRule) return true;
            bool ground = true;
            for (int j = 0; j < 2; j++)
                for (int i = 0; i < 2; i++)
                {
                    var c = Map.ClassAt(tx + i, ty + j);
                    if (c != ZClass.Ground && c != ZClass.Road) ground = false;
                }
            return ground || AreaIsFortTurret(tx, ty);                      // a fort tower spot: the gun stands on the fort, not on the ground
        }

        /// <summary>The spot is one of a fort's four tower spots (bfort.cpp:534-548), as the placement rule sees it.</summary>
        public bool GunSpotOnFortPad(int tx, int ty) => AreaIsFortTurret(tx, ty);

                                                                                                                                   
                                                                                                                                  
                                                                                                        
        public GunSpot GunSpotState(ZObject b, int tx, int ty)
        {
            if (CannonPlacable(b, tx, ty)) return GunSpot.Ok;
            var z = ZoneOf(b);
            if (z == null) return GunSpot.NoZone;
            int x = tx * 16, y = ty * 16;
            if (tx < 0 || ty < 0 || tx > Map.width || ty > Map.height) return GunSpot.OutsideZone;
            if (x < z.X + 16 || y < z.Y + 16 || x + 32 > z.X + z.W - 16 || y + 32 > z.Y + z.H - 16) return GunSpot.OutsideZone;
            foreach (var o in Objects)
            {
                if (o.Kind == ZKind.Vehicle || o.Kind == ZKind.Robot) continue;
                if (CannonNotPlacable(o, x, x + 32, y, y + 32)) return GunSpot.Blocked;
            }
            if (!GunGroundOk(tx, ty))
            {
                for (int j = 0; j < 2; j++)
                    for (int i = 0; i < 2; i++)
                        if (Map.ClassAt(tx + i, ty + j) == ZClass.Impassable) return GunSpot.RoughGround;
                return GunSpot.Water;
            }
            return GunSpot.Blocked;
        }
    }
}

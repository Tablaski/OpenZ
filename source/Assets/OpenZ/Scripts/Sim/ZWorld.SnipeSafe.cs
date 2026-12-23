using System;

namespace OpenZ.Sim
{
                 
                                                                          
                                                                                                                                 
                                                                                                                                   
                                                                                                                               
                                                                                                                              
                                                                                                                                 
                                                                                                                                
                   
                                                                                                                                  
                                                                                                                               
                                                                                                                                  
                                                                                                                              
                                                                                                                               
                                                
                                                                                                                                 
                                                                                                            
                                                                                                                             
                                                                                                                                 
                                                                                                                                        
                                                                                                                                
                                                                                                                         
                  
    public sealed partial class ZWorld
    {
        public static bool SnipeSafeSpotDeviation = false;
        /// <summary>DV82: how far (px) before each end of a bridge the rule reaches along its axis: the pathing layer's keep-clear
        /// area of a bridge lane (ZPathing.LaneApproach 40 px + its 48 px margin, ZLanes.cs AddLane).</summary>
        public const int SnipeSafeBridgeReach = 88;
        /// <summary>DV82 statistics (checks): snipe rolls that passed and were turned into hull hits by the rule (all worlds).</summary>
        public static int SnipesHeld;

                                                                                                                                                       
                                                                                        
        public bool SnipeSafeSpot(ZObject v)
        {
            if (!SnipeSafeSpotDeviation || v == null || v.Kind != ZKind.Vehicle) return false;
            int x0 = v.LocX, y0 = v.LocY, x1 = v.LocX + v.WidthPix, y1 = v.LocY + v.HeightPix, reach = SnipeSafeBridgeReach;
            double r = ZPathing.VehicleRadiusOf(v.Type);
            foreach (var b in Objects)
            {
                if (b.Kind != ZKind.Building) continue;
                if (b.IsBridge)
                {
                    if (b.Destroyed) continue;
                    int ax = b.Type == "bridge_horz" ? reach : 0, ay = b.Type == "bridge_horz" ? 0 : reach;   // along its axis only
                    if (x0 < b.LocX + b.WidthPix + ax && b.LocX - ax < x1 && y0 < b.LocY + b.HeightPix + ay && b.LocY - ay < y1) return true;
                    continue;
                }
                int cx, cy, ex, ey;
                if (!ExitLine(b, out cx, out cy, out ex, out ey)) continue;                           // forts and factories only (DV66's exit line)
                double dx = ex - cx, dy = ey - cy, l = Math.Sqrt(dx * dx + dy * dy); if (l < 1e-6) continue;
                double ux = dx / l, uy = dy / l, len = l + ExitLaneReach;
                double t = Math.Max(0, Math.Min(len, (v.CenterX - cx) * ux + (v.CenterY - cy) * uy));
                double qx = cx + ux * t - v.CenterX, qy = cy + uy * t - v.CenterY, lim = ExitLaneHalf + r;
                if (qx * qx + qy * qy < lim * lim) return true;
            }
            return false;
        }

        /// <summary>DV82, ProcessAttackDamage: the snipe roll of a hit on t has passed; true = the rule turns it into a hull hit.</summary>
        internal bool SnipeHeld(ZObject t)
        {
            if (!SnipeSafeSpot(t)) return false;
            if (SnipesHeld < int.MaxValue) SnipesHeld++;
            return true;
        }
    }
}

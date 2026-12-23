using System;

namespace OpenZ.Sim
{
                 
                                                                                                                                                            
                                                                                                                                            
                                                                                                                                          
                                                                                                                                        
                                                                                                                                      
                                                                                                                                      
                                                                                                                                         
                                                                                                                                         
                                                                                                                                          
                                                              
                                                                                                                                    
                                                                                                                                       
                                                                                                                                        
                                                                                   
                                                                                                                                        
                                                                                                                                       
                                                                                                                                       
                                                                                                                                         
                                                                                                                                         
                                                                                                                                         
                                                                                                                                  
                                                                                                                                    
                                                                                                          
                                                                                                                                                             
                                                                                                  
                  
    public partial class ZObject
    {
                                                                                               
        public static int RepairSpotMoves;

        // A driverless vehicle can be crossed on a through route, but the
        // repair choreography must not park a second vehicle on top of it.
        // Keep the drop-off and the short reversing leg on the same lateral
        // line. Probe only when discovering a queue, never in the movement loop.
        int repairLane;

        static bool FreeServiceStrip(ZObject u, int x, int entrance)
        {
            // Centre line from a queue 40 px in front of the door to a stop
            // 12 px out. Check the full swept footprint, not just its ends.
            if (u.World.Path.WithinImpassable(x - (u.WidthPix >> 1) + 1,
                entrance + 12 - (u.HeightPix >> 1) + 1, u.WidthPix - 2,
                u.HeightPix + 26, out _, out _, false)) return false;
            foreach (var c in u.World.Objects)
            {
                if (c == u || c.Destroyed || c.KillAt >= 0) continue;
                if (c.Kind != ZKind.Cannon && !(c.Kind == ZKind.Vehicle && c.Owner == Team.Neutral)) continue;
                long dx = c.CenterX - x;
                long dy = c.CenterY - Math.Min(entrance + 40, Math.Max(entrance + 12, c.CenterY));
                long m = ZPathing.MinSpacing(u, c) + 4;
                if (dx * dx + dy * dy < m * m) return false;
            }
            return true;
        }

        static int ServiceLane(ZObject u, int x, int y)
        {
            if (!RepairApronFor(u)) return 0;
            foreach (var c in u.World.Objects)
            {
                if (c == u || c.Kind != ZKind.Vehicle || c.Owner != Team.Neutral || c.Destroyed || c.KillAt >= 0) continue;
                long dx = c.CenterX - x, dy = c.CenterY - Math.Min(y + 40, Math.Max(y, c.CenterY));
                if (Math.Abs(dx) > 80 || Math.Abs(dy) > 80) continue;
                long m = ZPathing.MinSpacing(u, c) + 1;
                if (dx * dx + dy * dy >= m * m) continue;
                int side = dx > 0 ? -1 : 1;
                for (int step = 24; step <= 56; step += 8)
                {
                    if (FreeServiceStrip(u, x + step * side, y)) return step * side;
                    if (FreeServiceStrip(u, x - step * side, y)) return -step * side;
                }
                break;
            }
            return 0;
        }

        void AlignServiceStop(ref int x, ref int y)
        {
            if (repairLane == 0) return;
            x += repairLane;
            y += 12;
        }
                                                                                                                                         
        public static int RepairWaitBack;

                                                                                                                                              
                                                                                                                                              
                                                                                                                                            
                                                    
        bool RepairWaitOffSpot(ZObject t)
        {
            if (World == null || (!World.IsHumanTeam(Owner) && repairLane == 0)) return false;                              // An occupied entrance needs exact alignment on both teams.
            if (!t.GetRepairEntrance(out int sx, out int sy)) return false;
            if (ZWorld.RepairInPlaceDeviation) RepairQueueSpot(t, this, out sx, out sy);
            if (CenterX == sx && CenterY == sy) return false;
            RepairWaitBack++;
            PathReissue();
            return true;
        }

        /// <summary>k67: the repair waypoint whose trip noted the way back (ZObject.RepairBay.cs RepairTripStart), until a new order.</summary>
        bool repairTripLive; ZWaypoint repairTripWp;
        /// <summary>k67: the steps tried from a blocked waiting spot, nearest first (then level with the doorway, then the left one first).</summary>
        static readonly (int dx, int dy)[] RepairSpotSteps = BuildRepairSpotSteps();

        static (int dx, int dy)[] BuildRepairSpotSteps()
        {
            var l = new System.Collections.Generic.List<(int dx, int dy)>();
            for (int dy = 0; dy <= 32; dy += 8)
                for (int dx = -32; dx <= 32; dx += 8)
                    if (dx != 0 || dy != 0) l.Add((dx, dy));
            l.Sort((a, b) =>
            {
                int c = (a.dx * a.dx + a.dy * a.dy).CompareTo(b.dx * b.dx + b.dy * b.dy);
                if (c != 0) return c;
                c = a.dy.CompareTo(b.dy);
                return c != 0 ? c : a.dx.CompareTo(b.dx);
            });
            return l.ToArray();
        }

                                                                                                                                                          
                                                                                  
        public static bool RepairSpotBlocked(ZObject u, int x, int y, int margin = 0)
        {
            if (u == null || u.World == null) return false;
            foreach (var c in u.World.Objects)
            {
                // The final repair waiting spot must be standable. Empty chassis
                // remain soft for through travel, but cannot host a parked unit.
                if (c == u || c.Destroyed || c.KillAt >= 0) continue;
                if (c.Kind != ZKind.Cannon && !(c.Kind == ZKind.Vehicle && c.Owner == Team.Neutral)) continue;
                long dx = c.CenterX - x, dy = c.CenterY - y, m = ZPathing.MinSpacing(u, c) + 1 + margin;
                if (dx * dx + dy * dy < m * m) return true;
            }
            return false;
        }

        /// <summary>k67: the waiting spot (x, y) of DV62, moved to a free point when a cannon or parked chassis keeps u off it.</summary>
        static void RepairSpotClear(ZObject u, ref int x, ref int y)
        {
            if (!RepairSpotBlocked(u, x, y)) return;
            foreach (var (dx, dy) in RepairSpotSteps)
            {
                int cx = x + dx, cy = y + dy;
                if (u.World.Path.WithinImpassable(cx - (u.WidthPix >> 1) + 1, cy - (u.HeightPix >> 1) + 1, u.WidthPix - 2, u.HeightPix - 2, out _, out _, false)) continue;
                if (RepairSpotBlocked(u, cx, cy, 1)) continue;
                x = cx; y = cy; RepairSpotMoves++;
                return;
            }
        }
    }
}

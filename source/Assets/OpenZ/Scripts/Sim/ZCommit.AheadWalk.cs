using System;

namespace OpenZ.Sim
{
                 
                                                                                                                                     
                                                                                                                             
                                                                                                                                            
                                                                                                                                             
                                                                                                                                           
                                                                                                                                          
                                                                                                                                               
                                                                                                                                            
                                                                                                                                             
                                                                                                                               
                                                                                                                                             
                                                                                                                                
                                                                                                                                       
                                                                                                                                            
                                                                                                                                    
                                                                                                                                         
                                                                                                                             
                                                                                                                                       
                                                                                                       
                  
    public sealed partial class ZWorld
    {
        /// <summary>DV166 switch (on in the game, View/ZGame.cs; off in 'Zod exact' and in every headless check that does not set it itself).</summary>
        public static bool AheadWalkDeviation = false;
        /// <summary>Statistics (checks, all worlds): squad members DV166 sent on their own path.</summary>
        public static int AheadWalks;
    }

    public sealed partial class ZPathing
    {
        /// <summary>DV166: a member level with / ahead of its leader leaves the follow beyond this distance (px; the reach of the follow's own
        /// side-step out of the leader's line, ClearLeaderLine), and keeps its own path until it is within AheadReach - AheadHysteresis.</summary>
        public const double AheadReach = 64, AheadHysteresis = 16;

                                                                                                                                              
                                                                                                                       
        bool AheadWalk(ZObject m, ZObject l, double mx, double my)
        {
            if (!ZWorld.AheadWalkDeviation || m.Waypoints.Count == 0) return false;
            var mc = m.PC;
            double reach = mc.ownPath && mc.ownWp.Equals(m.Waypoints[0]) ? AheadReach - AheadHysteresis : AheadReach;   // (hysteresis: no follow / own path flicker at the edge)
            double dx = mx - CX(l), dy = my - CY(l), d2 = dx * dx + dy * dy;
            bool far = d2 > reach * reach;
            if (!far && !StepBlocked(m, l, mx, my)) return false;
            if (m.InFormation || mc.noPath) ZWorld.AheadWalks++;                         // (counted when it really leaves the follow; on its own path already: no count)
            mc.why = far ? $"{Math.Sqrt(d2):0} px ahead of its leader: own path (DV166)" : "beside its leader, a wall or rock in front of it: own path (DV166)";
            return true;
        }

        /// <summary>DV166: the leader walks, the member stands beside his line (clear of it), but its step on beside him (FollowTarget's walk on,
        /// AimAhead px along his heading) runs into a wall or rock. The same test as that walk on; in his line it is the follow's own side-step.</summary>
        bool StepBlocked(ZObject m, ZObject l, double mx, double my)
        {
            double lvx = l.Dx, lvy = l.Dy, lvl = Math.Sqrt(lvx * lvx + lvy * lvy);
            if (!Walking(l) || lvl <= 1e-6 || l.PC.vF <= GoSpeed) return false;
            double ux = lvx / lvl, uy = lvy / lvl, lat = (mx - CX(l)) * -uy + (my - CY(l)) * ux;
            if (Math.Abs(lat) < MinSpacing(l, m) + 1) return false;
            return !LineFreeBetween(m, mx, my, mx + ux * AimAhead, my + uy * AimAhead, NoRocks(m));
        }
    }
}

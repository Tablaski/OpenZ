namespace OpenZ.Sim
{
                 
                                                                                                                                
                                                                                                                                   
                                                                                                                                 
                                                                                                                                 
                                                          
                                                                                                                              
                                                                                                                                  
                                                                                                                 
                                                                                                                                     
                                                                                                                                   
                                                                                                                                    
                                                                                                          
                                                                                                                                 
                                                                                                                                
                                                                                                                                  
                                                   
                  
    public sealed partial class ZWorld
    {
        /// <summary>DV81 switch (code; on by default). Off = Zod's order table, cursor and waypoint clean-up. The parity report
        /// switches it off for its Zod rows (Editor/OpenZParity.cs), like every other rule of the simulation that differs from Zod.</summary>
        public static bool CtrlAttackEmptyDeviation = true;

        /// <summary>Checks: waiting attack orders DropQueuedAttacksOnEmptied has dropped since the program started (all worlds).
        /// Only counted, never read by a rule.</summary>
        public static int StaleEmptyOrdersDropped;

                                                                                                                                  
                                                                                                                                 
                                                                                                                                    
                                                                                                                                   
                                                                                                                                
                                                
        void DropQueuedAttacksOnEmptied(ZObject v)
        {
            if (!CtrlAttackEmptyDeviation || v == null) return;
            foreach (var o in Objects)
            {
                if (o.Waypoints.Count < 2 || !IsHumanTeam(o.Owner)) continue;
                for (int i = o.Waypoints.Count - 1; i >= 1; i--)
                {
                    var q = o.Waypoints[i];
                    if ((q.mode == WpMode.Attack || q.mode == WpMode.Agro) && q.refId == v.Id) { o.Waypoints.RemoveAt(i); StaleEmptyOrdersDropped++; }
                }
            }
        }

        /// <summary>A vehicle or gun with nobody inside (the null team) that still stands.</summary>
        public static bool IsEmptyUnit(ZObject h) =>
            h != null && !h.Destroyed && h.Owner == Team.Neutral && (h.Kind == ZKind.Vehicle || h.Kind == ZKind.Cannon);

                                                                                                                         
                                                                                                                       
                                                                                                                                  
                                                                                                                  
                                                                                                                         
                                                            
        public static bool EmptyClickWaypoint(ZObject u, ZObject h, bool ctrl, ref ZWaypoint wp)
        {
            if (!CtrlAttackEmptyDeviation || u == null || !IsEmptyUnit(h)) return false;
            if (ctrl) { wp.mode = WpMode.Attack; wp.refId = h.Id; return true; }
            if (u.Kind == ZKind.Robot) return false;
            wp.mode = WpMode.Move; wp.refId = -1;
            return true;
        }

                                                                                                                                
                                                                                                                                   
                                                                                                                                  
                                                                    
        public static string EmptyClickCursor(ZObject h, bool ctrl, bool robots, bool canMove, bool canAttack, bool explosives)
        {
            if (!CtrlAttackEmptyDeviation || !IsEmptyUnit(h)) return null;
            if (ctrl) return !canAttack || (!explosives && h.AttackedByExplosives) ? "nono" : "attack";
            if (robots && canMove) return "enter";
            return canMove ? "move" : "cannon";
        }
    }
}

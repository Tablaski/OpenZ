namespace OpenZ.Sim
{
                 
                                                                                                                                      
                                                                                                   
                            
                                                                                                                                    
                                                                                                                                    
                                                                                                                                   
                                                                                                                                   
                                                                                                                                    
                                                                                                                                    
                                                                                                                                   
                                                                                                                                
                                                                                                                                     
                                                                                                                                      
                                                                                                                                 
                                                                                                                                      
                                                                                                     
                                                                    
                                                                                                                      
                                                                                                                                
                                                                                                                                   
                                                                                                                                     
                                                                                                                                   
                                                                                                                                  
               
                                                                                                                  
                                                                                                                                  
                                                                              
                  
    public sealed partial class ZWorld
    {
        /// <summary>DV158 switch: a human player's unit that cannot attack the clicked object walks to the clicked point (on in the game,
        /// View/ZGame.cs; off in 'Zod exact' and in every headless check that does not set it itself: Zod's refusal, the unit stops).</summary>
        public static bool OrderMoveFallbackDeviation = false;
        /// <summary>A/B switch of the counted check only (the game never sets it): off = the old ClearPending without the restart.</summary>
        public static bool OrderPendingRestart = true;
        /// <summary>Statistics (checks, all worlds): attack orders turned into moves (DV158); units restarted by OrderClearPending.</summary>
        public static int OrderMoveFallbacks, OrderPendingRestarts;

        /// <summary>SEND_WAYPOINTS' check of one waypoint (CheckWaypointCore, Zod's CheckWaypoint), plus the note of a refusal.</summary>
        bool CheckWaypoint(ZObject o, ref ZWaypoint wp)
        {
            var asked = wp;
            bool ok = CheckWaypointCore(o, ref wp);
            if (!ok) o.NoteOrderRefused(asked, Get(asked.refId), Time);
            return ok;
        }

        /// <summary>DV158, CheckWaypointCore's ATTACK row after Zod's own test failed: true = the waypoint is now a MOVE to the clicked
        /// point (it is kept); false = Zod's refusal.</summary>
        bool AttackOrderFallback(ZObject o, ref ZWaypoint wp)
        {
            if (!OrderMoveFallbackDeviation || !wp.playerGiven || o == null || !o.CanMove || !IsHumanTeam(o.Owner)) return false;
            if (wp.forceFire) return false;                                                                                                                                           
            var t = Get(wp.refId);
            if (t != null && (t.Owner == o.Owner || IsEmptyUnit(t))) return false;                       // (an own unit: never sent by the order table, a move there; an empty vehicle or gun: DV81's own rows)
            wp.mode = WpMode.Move; wp.refId = -1; wp.forceFire = false;                                   // the clicked point, the click's attack-move flag
            OrderMoveFallbacks++;
            return true;
        }
    }
}

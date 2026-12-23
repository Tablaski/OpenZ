using OpenZ.Sim;

namespace OpenZ
{
                 
                                                                                                                                             
                                                                                                                                               
                                                                                                                                              
                                                                                                                                              
                   
                                                                                                                                                 
                                                                                                                                               
                                                                                                                      
                                                                                                                          
                                                                                                                                             
                                                                                                                                              
                                                                                   
                                                                                                                                              
                                                                                                                                           
                                                                                                                                              
                 
                  
    public static class OzShuttleAirOffers
    {
        /// <summary>Test switch (the game: on). Off = the old offers (EXIT also up in the air where the rules would take it). Checks only.</summary>
        public static bool GroundOnly = true;

                                                                                                                                               
                                                                                   
        public static int AirExitHeld, AirExitOrdersRefused;

        /// <summary>A shuttle up in the air (the rules' ShuttleAirborne). False for every other unit and with the test switch off.</summary>
        public static bool InAir(ZObject u) => GroundOnly && u != null && u.IsShuttle && u.ShuttleAirborne;

        /// <summary>The player's side offers EXIT on u now: what the rules take (ZObject.CanEjectCrew), never a shuttle up in the air.</summary>
        public static bool Exit(ZObject u)
        {
            if (u == null || !u.CanEjectCrew()) return false;
            if (InAir(u)) { AirExitHeld++; return false; }
            return true;
        }

        /// <summary>View/PlayerInput.cs EjectUnit: the player's EXIT order on u may go to the rules. False = a shuttle up in the air (refused).</summary>
        public static bool ExitOrder(ZObject u)
        {
            if (!InAir(u)) return true;
            AirExitOrdersRefused++;
            return false;
        }

        /// <summary>The player's side offers boarding h to a robot of `team` (the ENTER cursor, a click's ENTER order, a tap): what the rules take
        /// (ZObject.CanTakePassengers, already only on the ground for a shuttle), never a shuttle up in the air.</summary>
        public static bool Board(ZObject h, Team team) => h != null && h.CanTakePassengers(team) && !InAir(h);
    }
}

                                                                                                                                     
                                                                                                                                        
                                                                          
using OpenZ.Sim;
using UnityEngine;

namespace OpenZ
{
                 
                                                                                                                                         
                                                                                                                                             
                                                                                                                                            
                                                                                                                          
                            
                                                                                                                                                
                                                                                                                                          
                                                                                                                                            
                                                                                                                                             
                               
                                                                                                                                              
                                                                   
                                                                                                                                             
                                                                                                                                             
                                                                                                      
               
                                                                                                                                             
                  
    public static class OzVehicleColourFill
    {
        /// <summary>Off = the change in one frame (1.4). The Play check's OFF run turns it off for its run only.</summary>
        public static bool On = true;
                                                                                                                                            
                                                                                                                       
        public static float Seconds = 0.4f;

        /// <summary>Check counters: fills started, binds (the one renderer walk a fill makes), frames written, ends, turned back half way,
        /// started again from a third team, changes drawn at once because the view was not drawn just before.</summary>
        public static int Fills, Binds, Steps, Ends, Reversals, Restarts, Snaps;
        public static string Last = "";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { On = true; Seconds = 0.4f; Fills = Binds = Steps = Ends = Reversals = Restarts = Snaps = 0; Last = ""; }

                                                                                                                                                   
        public static bool Begin(UnitView v, TeamPaint p, Team to)
        {                                                                                                                                                    
            bool on = p && p.BeginFill(to, v);
            if (on) PlacementPop.FillPop(v);
            return on;
        }

        internal static void Started(ZObject o, Team from, Team to)
        {
            Fills++;
            Last = $"{o.Type} #{o.Id}: {from} -> {to} over {Seconds:0.00} s at {Time.time:F2}";
        }

                                                                                                                                                 
                                                                                                                            
        public static bool LampTeamNow(bool lit, float power) => !On || lit || power <= 0f;

        public static string Status() => $"vehicle colour fill {(On ? "on" : "off")}, {Seconds:0.00} s: fills {Fills}, binds {Binds}, frames written {Steps}, ends {Ends}, "
                                         + $"turned back {Reversals}, restarted {Restarts}, drawn at once (view not drawn just before) {Snaps}; last: {(Last.Length > 0 ? Last : "-")}";
    }
}

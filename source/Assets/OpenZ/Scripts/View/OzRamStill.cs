using OpenZ.Sim;

namespace OpenZ
{
                 
                                                                                                                                                
                                                                                                                                                     
                                                                 
                            
                                                                                                                                                 
                                                                                                                                                 
                          
                                                                                                           
                                                                                                                    
                                                                                                                                                           
               
                                                                                                                                                 
                                                                                                                                               
                                                                              
                  
    public static class OzRamStill
    {
        public static bool On = true;
                                                                                   
        public static int CraneArmFrames;

        /// <summary>o is rammed / crushed (doomed by the rules, not destroyed yet): drawn standing still.</summary>
        public static bool Holds(ZObject o) => On && ZWorld.RamChainDeviation && o != null && o.RamDoomBy >= 0 && !o.Destroyed;

        public static string Status() => $"OzRamStill: on {On} (rules DV195 {ZWorld.RamChainDeviation}), crane arm frames held {CraneArmFrames}";
    }
}

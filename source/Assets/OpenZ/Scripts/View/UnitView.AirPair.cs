using OpenZ.Sim;

namespace OpenZ
{
                 
                                                                                                                                
                                                                                                                                      
                                                                                                                                
                                                                                                                              
                                                                      
                  
    public partial class UnitView
    {
                                                                                                            
        public static int AirPairsSkipped;

        static bool AirPair(ZObject a, ZObject b)
        {
            bool air = (a != null && a.IsShuttle && a.ShuttleAirborne) || (b != null && b.IsShuttle && b.ShuttleAirborne);
            if (air) AirPairsSkipped++;
            return air;
        }
    }
}

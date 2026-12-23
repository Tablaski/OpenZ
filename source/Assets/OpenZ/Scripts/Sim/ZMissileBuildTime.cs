using System;

namespace OpenZ.Sim
{
                 
                                                                                                                                            
                                                                                                                                        
                                                                                                                                          
                                                                                                                                             
                                                                                                                                             
                                                                                                                                      
                                                                                                                                         
                                                                                                                                             
                                                                                                                                            
                                                                                                                                        
                                                                                                                                
                                                                                                                                             
                                                                
                                                                                                 
                                                                                                                                           
                                                                                                                                   
                                                                                                                                               
                                                                                                                                             
                  
    public static class ZMissileBuildTime
    {
                                                                                                                         
        public const string Type = "missile_cannon", Base = "howitzer";
        /// <summary>The factor in tenths (14 = x 1.4), so the result stays a whole number of seconds.</summary>
        public const int Tenths = 14;

                                                                                                                                            
                                            
        public static int BuildTime(int howitzerSeconds) => (howitzerSeconds * Tenths + 5) / 10;

                                                                                                                                                
                                                                                                     
        public static bool Apply(ZSettings s)
        {
            if (!ZWorld.MissileTurretBuildTimeDeviation || s == null) return false;
            var m = s.Unit(Type); var h = s.Unit(Base);
            if (m == null || h == null || h.build_time <= 0) return false;
            m.build_time = BuildTime(h.build_time);
            Applied++;
            return true;
        }

                                                                                                                        
        public static int Applied;

                                                                                                                                             
                                                                                             
        public static ZSettings ParseZod(string text)
        {
            using (ZWorld.MissileTurretBuildTimeOff()) return ZGatlingBuff.ParseZod(text);
        }
    }

    public sealed partial class ZWorld
    {
                                                                                                                                            
                                                                                                                                              
                                                 
        public static bool MissileTurretBuildTimeDeviation = false;

                                                                                                                                                        
        public static IDisposable MissileTurretBuildTimeOff() => new MissileTurretBuildTimeHold();
        sealed class MissileTurretBuildTimeHold : IDisposable
        {
            readonly bool was = MissileTurretBuildTimeDeviation;
            public MissileTurretBuildTimeHold() { MissileTurretBuildTimeDeviation = false; }
            public void Dispose() { MissileTurretBuildTimeDeviation = was; }
        }
    }
}

using System;

namespace OpenZ.Sim
{
                 
                                                                                                                            
                                                                                                                                       
                                                                                                                                         
                                                                                                                                      
                          
                            
                                                                                                                                    
                                                                                                                                      
                                                                                                                                        
                                                                                                                                    
                                                                           
                                                                                                                                          
                                                                                                              
               
                                                                                                                                    
                          
                  
    public sealed partial class ZWorld
    {
        /// <summary>K443 switch (code switch, on). Off = a shuttle starts with the light tank's hit points, as before.</summary>
        public static bool ShuttleMoreHpOn = true;
        /// <summary>K443: the shuttle's hit points as a multiple of the light tank's.</summary>
        public const double ShuttleHpFactor = 1.2;
        /// <summary>The light tank's hit points when the settings have no light tank (unit.light.health 0.337838 x 10000).</summary>
        public const int ShuttleBaseHp = 3378;

                                                                                                                                        
                                                                                                                  
        public static int ShuttleHpFrom(int lightTankHp) =>
            ShuttleMoreHpOn ? (int)Math.Round(lightTankHp * ShuttleHpFactor, MidpointRounding.AwayFromZero) : lightTankHp;

                                                                                                                                             
        public int ShuttleMaxHp => ShuttleHpFrom(S?.Unit("light")?.MaxHealth ?? ShuttleBaseHp);
    }
}

using System;

namespace OpenZ.Sim
{
                 
                                                                                                                                                 
                                                                                                        
                                                                                                                                        
                                                                                                                                               
                                                                                                                                                  
                                                                                
                                                                                                                                                 
                                                                                                                                              
                                                                                                                                           
                                                                                                                                                    
                                                                                                                                                   
                                                          
                                                                                                                                            
                                                                                                                                               
                                                                                                                                                 
                                                            
                  
    public sealed partial class ZWorld
    {
        /// <summary>DV207 switch (static like the others). View/ZGame.cs sets it at every level start (off in 'Zod exact').</summary>
        public static bool BridgeHealthDeviation = false;

        /// <summary>DV207: a bridge's hit points with the rule on: 83333 x (62 / 74) / (360 / 240) = 46546 (Z's 5.6 MLRS missiles per bridge).</summary>
        public const int BridgeHitPoints = 46546;

        /// <summary>Zod's bridge hit points (the rule off): 2000 / 240 x 10000, truncated as zobject.cpp does.</summary>
        public const int ZodBridgeHitPoints = 83333;

        public static IDisposable BridgeHealthOff() => new BridgeHealthHold(false);
        public static IDisposable BridgeHealthOn() => new BridgeHealthHold(true);
        sealed class BridgeHealthHold : IDisposable
        {
            readonly bool was = BridgeHealthDeviation;
            public BridgeHealthHold(bool on) { BridgeHealthDeviation = on; }
            public void Dispose() { BridgeHealthDeviation = was; }
        }

                                                                                                                                                
                                                                                     
        static int BridgeMaxHealth(string type, int zod) =>
            BridgeHealthDeviation && (type == "bridge_vert" || type == "bridge_horz") ? BridgeHitPoints : zod;
    }
}

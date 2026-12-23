using System;

namespace OpenZ.Sim
{
                 
                                                                                                                                         
                                                                                                                                     
                                                                                                                                     
                                                                                                                                        
                                                                                                                                    
                                                                                                                                      
                                                                                                                          
                                                                                                                                       
                                                                                                                                     
                                                                                                                                        
                                                                                                                                    
                                                                                                                                          
                                                                                                                                      
                                                                                                                                     
                                                                                                                                        
                                                                    
                                                                                                                                    
                                                                                                                                      
                                                
                  
    public partial class ZObject
    {
        /// <summary>DV123 applies to this unit: a Tough on foot, the switch on.</summary>
        public bool ToughSteady => ZWorld.ToughSteadyDeviation && Kind == ZKind.Robot && Type == "tough" && !IsFortDefender;

        /// <summary>DV123: the squad-fired hold of a Tough (ZWorld.ToughHoldSecs), DV120's (ZWorld.SniperHoldSecs) for every other unit.</summary>
        static double SteadyHoldSecs(ZObject o) => o.ToughSteady ? ZWorld.ToughHoldSecs : ZWorld.SniperHoldSecs;
    }

    public sealed partial class ZWorld
    {
        /// <summary>DV123 switch (see ZObject.ToughSteady.cs). View/ZGame.cs sets it at every start (off in 'Zod exact'); headless default off.</summary>
        public static bool ToughSteadyDeviation = false;
                                                                                                                                              
                                                                                                                                                 
                                                                                                                                              
                                                                      
        public static double ToughHoldSecs = 2.5;

                                                                                                                                 
                                                                                                              
        public sealed class ToughSteadyHold : IDisposable
        {
            readonly bool was;
            internal ToughSteadyHold() { was = ToughSteadyDeviation; ToughSteadyDeviation = false; }
            public void Dispose() { ToughSteadyDeviation = was; }
        }
        public static ToughSteadyHold ToughSteadyOff() => new ToughSteadyHold();
    }
}

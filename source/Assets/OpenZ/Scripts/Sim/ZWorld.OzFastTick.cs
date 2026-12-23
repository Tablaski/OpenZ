                                                                                                                                        
                                                                                                                             
                                                                                                                                 
                                                  
                                                                                                                                 
                                                                                                                                      
                                                                                                                                      
                                                                    
                                                                                                                                         
                                                                                                                   
                                                                                                                                        
                                                                                       
                                                                                                                                    
                                                                                                                                     
                                               
                                                                                                                                     
                                                                                                                                    
                                                                                
using System;

namespace OpenZ.Sim
{
    public sealed partial class ZWorld
    {
        /// <summary>1.6 kit perf16_simfast master switch: the bit-for-bit faster rule tick. False = the 1.5 path exactly.</summary>
        public static bool OzFastTick = false;
    }

    public sealed partial class ZPathing
    {
        /// <summary>The distance test before the pair rules in Blocker, PushApart, Unstack (ZWorld.OzFastTick must be on too).</summary>
        public static bool OzFastPairs = true;

        bool kfOn;                 // this tick's switch (set in BuildHash)
        int kfMaxR;                // the largest Radius among this tick's units

                                                                                         
        void KfBegin()
        {
            kfOn = ZWorld.OzFastTick && OzFastPairs;
            if (!kfOn) return;
            int mr = 0;
            foreach (var o in units) { int r = Radius(o); if (r > mr) mr = r; }
            kfMaxR = mr;
        }

        /// <summary>Blocker: the squared bound of GateSpacing(a, b) * CloseShare(a, b) for every b of this tick's cells; +inf when off.</summary>
        double KfGateBound2(ZObject a)
        {
            if (!kfOn) return double.PositiveInfinity;
            int g = Math.Max((int)Math.Round(SquadSpacing * ZFormation.BodyScale(a.Type)), Radius(a) + kfMaxR + 1);   // GateSpacing's two terms, Radius(b) <= kfMaxR
            return (double)g * g;
        }

        /// <summary>PushApart: the squared bound of |PushStart(a, b, MinSpacing * CloseShare)|; +inf when off.</summary>
        double KfPushBound2(ZObject a)
        {
            if (!kfOn) return double.PositiveInfinity;
            double g = Radius(a) + kfMaxR + PushClear + DeadBand;                        // PushStart in [min - DeadBand, min + PushClear], min <= Ra + Rb
            return g * g;
        }
    }
}

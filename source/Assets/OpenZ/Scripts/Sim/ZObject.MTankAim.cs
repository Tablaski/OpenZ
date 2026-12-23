using System;

namespace OpenZ.Sim
{
                 
                                                                                                                                          
                                                                                                                         
                                                                                                                                            
                                                                                                                                             
                                                                                                                                          
                                                                                                                                               
                                                                                                                                            
                  
    public partial class ZObject
    {
        /// <summary>DV151: the scatter offset of this shooter's shell after DV12 (veterans) and DV151 (a medium tank that is not a veteran).</summary>
        internal int AimScatter(int offset)
        {
            int s = Scatter(offset);
            double f = MTankScatterFactor();
            return f == 1.0 ? s : (int)Math.Floor(s * f);   // run 11 fix: rounded down, so the x1.10 widening takes 2 of the 32 draws per axis off the hull (not 1 or 3)
        }

        /// <summary>DV151: the medium tank's scatter factor: x MTankGreenScatter when it is not a veteran; 1.0 for a veteran medium tank,
        /// any other unit, or the switch off.</summary>
        public double MTankScatterFactor()
        {
            if (!ZWorld.MTankAimDeviation || Kind != ZKind.Vehicle || Type != ZMTank.Type || Veteran) return 1.0;
            return ZWorld.MTankGreenScatter;
        }
    }

    public sealed partial class ZWorld
    {
        /// <summary>DV151 switch (code switch; ZGame: with DV145, off in 'Zod exact'; headless default off).</summary>
        public static bool MTankAimDeviation = false;
                                                                                                                                                   
                                                                                                                                             
                                                                                                                                           
                                                                                                                                        
                                                                 
        public static double MTankGreenScatter = 1.10;

                                                                                                                                               
        public static IDisposable MTankAimOff() => new MTankAimOffHold();
        sealed class MTankAimOffHold : IDisposable
        {
            readonly bool was = MTankAimDeviation;
            public MTankAimOffHold() { MTankAimDeviation = false; }
            public void Dispose() { MTankAimDeviation = was; }
        }
    }
}

using System;

namespace OpenZ.Sim
{
                 
                                                                                                                                     
                                                                                                                                    
                                                                                                       
                                                                                                                             
                                                                                                                                  
                                                                                                                          
                                                                                                                                      
                                                                                             
                            
                                                                                                                                    
                                                                                                                                  
                                                                                                                                
                                                                                                                                  
                                     
                                                                                                                               
                                                                                                                                      
                              
                                                                                                                                       
                                                                                              
                                                                                                                                   
                                                                                                                                 
                       
               
                                                                                                                                      
                                                                                                                                      
                                                                                                                                  
                                                       
                  
    public partial class ZObject
    {
        /// <summary>DV143: the lone driver of this APC is up in the roof hatch (DV87 part C: a target now, or one within the last
        /// CraneGunLinger s), he is not a veteran, and the APC can be sniped. An APC emptied while he was up and entered again later
        /// shows nobody up until it has a target again.</summary>
        public bool ApcDriverExposed => ZWorld.ApcSnipeDeviation && ZWorld.SnipeDeviation && ApcDriverUp && !VeteranActive && World != null && World.Time < dfUpUntil;
    }

    public sealed partial class ZWorld
    {
        /// <summary>DV143: the APC's lone driver can be sniped while he is up in the roof hatch (Sim/ZObject.ApcSnipe.cs). The game turns
        /// it on at every start (off in 'Zod exact'); headless default off.</summary>
        public static bool ApcSnipeDeviation = false;
        /// <summary>DV143: the HP one driver hit on the APC removes at least: the crane driver's floor (DV141, DC2's jeep floor: a 3-grunt
        /// squad needs about 19 driver hits; a sniper's hit is x SniperDriverFactor = 210, 6 hits).</summary>
        public const int ApcDriverHitFloor = CraneDriverHitFloor;

        /// <summary>DV143, ZWorld.DriverHitDamage after the crane's floor: a driver hit on the APC removes at least ApcDriverHitFloor HP
        /// (before the sniper factor). Every other target: d as it is.</summary>
        internal static int ApcDriverHit(ZObject target, int d) =>
            ApcSnipeDeviation && target != null && target.IsApc && d < ApcDriverHitFloor ? ApcDriverHitFloor : d;

        /// <summary>DV143: holds the rule off (the parity report's Deviations block, counted checks), puts it back on Dispose.</summary>
        public sealed class ApcSnipeHold : IDisposable
        {
            readonly bool was;
            internal ApcSnipeHold(bool on) { was = ApcSnipeDeviation; ApcSnipeDeviation = on; }
            public void Dispose() { ApcSnipeDeviation = was; }
        }
        public static ApcSnipeHold ApcSnipeOff() => new ApcSnipeHold(false);
        public static ApcSnipeHold ApcSnipeOn() => new ApcSnipeHold(true);
    }
}

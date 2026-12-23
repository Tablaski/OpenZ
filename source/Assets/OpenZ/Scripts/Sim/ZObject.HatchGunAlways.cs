namespace OpenZ.Sim
{
                 
                                                                                                                                           
                                                                                                                                           
                                                                                             
                            
                                                                                                                                           
                                                                                                                                         
                                                                                                                            
                                                                                                                                      
                                                                                                             
                                                                                                                                
                                                                                                                                        
                                                                                                                                           
                                                                                                   
               
                                                                                                                                             
                                                                                                                                        
                                                                         
                  
    public partial class ZObject
    {
        /// <summary>1.6: the driver of this lid tank is up in the hatch for the hatch-gun rule: Zod's open lid (not a calm rest), or a
        /// rest an enemy has woken. Without the switch: DV87's own test (open lid, no rest).</summary>
        bool HatchGunUpNow => ZWorld.HatchGunAlways ? (LidOpen || Resting) && (!Resting || restWakeAt >= 0) : LidOpen && !Resting;

                                                                                                                                        
                                                                                                                                         
                                                                                                        
        bool HatchGunRankOk => !VeteranActive || VeteranLidRuled || (ZWorld.HatchGunAlways && btHeld);

        /// <summary>DriverFireStep, with each shot of the hatch driver: the 1.6 counters (checks and the look file).</summary>
        void HatchGunAlwaysCount()
        {
            if (!ZWorld.HatchGunAlways) return;
            if (VeteranActive && ZWorld.HatchGunVeteranShots < int.MaxValue) ZWorld.HatchGunVeteranShots++;
            if (Resting && ZWorld.HatchGunRestShots < int.MaxValue) ZWorld.HatchGunRestShots++;
        }
    }

    public sealed partial class ZWorld
    {
        /// <summary>1.6 kit rules16_driver_guns: a hatch driver who is shown up fires (veteran Mammoth / Bizon crews while held up, a
        /// woken resting crew). Default on; false = DV87 as in 1.5.</summary>
        public static bool HatchGunAlways = true;
        /// <summary>1.6 counters (all worlds): hatch-driver shots by a veteran crew; by a woken resting crew.</summary>
        public static int HatchGunVeteranShots, HatchGunRestShots;
    }
}

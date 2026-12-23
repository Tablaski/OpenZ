namespace OpenZ.Sim
{
                 
                                                                                                                                
                                                                                                                                  
                                                     
                            
                                                                                                                                   
                                                                                                                                      
                                                                                                                                     
                                                                                                                                     
                                                                                     
                                                                                                                                          
                                                                                                                                      
                                                                                                                                      
                                                                                                                                          
                                                                                                                                    
                                                                                                                                  
                                                                                                                                    
                                                                                                                                    
                                                                                                                                    
                                                               
                                                                                                                                                
                                                                                                                                        
                                                                                                                                          
                                                                                                                       
               
                  
    public sealed partial class ZWorld
    {
        /// <summary>Cure 1 switch: a vehicle at exactly 40 % health is damaged (slowed). Off = Zod's strict test (full speed at 40.000 %).</summary>
        public static bool DamagedAt40Deviation = true;

                                                                                                                                                     
        public static bool ApcPyroBurnDeviation = true;

                                                                                                                                           
                                                                         
        public static bool FortBlastSparesTowersDeviation = true;                                                                                                                  

        /// <summary>Statistics (checks only, no rule reads it): tower guns cure 3 kept out of a blast aimed at their fort.</summary>
        public static int FortBlastTowersSpared;

                                                                                                                                      
        bool FortBlastSparesTower(ZMissile m, ZObject o)
        {
            if (!FortBlastSparesTowersDeviation || !TowerDrawnReachDeviation || m == null || o == null || m.nuke || m.targetId < 0) return false;
            if (!o.IsTowerGun || o.Id == m.targetId) return false;
            var t = Get(m.targetId);
            if (t == null || !t.IsFort) return false;
            if (FortBlastTowersSpared < int.MaxValue) FortBlastTowersSpared++;
            return true;
        }

                                                                                                                                               
                                                                                   
                                                                                                                                             
                                                                                                                                                 
                                                                                                                                            
                                                                                           
        public static bool CraneExitDeviation = true;

        /// <summary>Cure 4: the crane driver's getting-out hold (DV132, ticks at 100 Hz): the view's cab-door exit (View/BoardingView.cs:
        /// doorExit 0.8 s: the hop out of the cab door, then the walk to his spot) + 0.2 s for the walk round the cab to a spot on the far
        /// side. Fixed: integer ticks, no view input.</summary>
        public const int CraneExitHoldTicks = 100;

        /// <summary>Cure 4: CanExitDriver's reason for a crane at work or in a ruin (the HUD's tooltip names it).</summary>
        public const string DriverWhyCraneWork = "the crane is at work";
    }

    public partial class ZObject
    {
        /// <summary>Cure 4: a crane whose driver EXIT DRIVER may let out (both switches on). A pure read.</summary>
        public bool IsCraneExit => ZWorld.CraneExitDeviation && ZWorld.VehicleExitDeviation && Kind == ZKind.Vehicle && Type == "crane";

                                                                                                                                               
                                                                                                                                                         
        public bool IsDriverExitVehicle => IsHatchVehicle || IsCraneExit || IsHovercraft;

        /// <summary>Cure 4: a crane that must keep its driver now: its repair job has begun (its crane order past the drive to the entrance:
        /// a new order waits for the job's end, CanOverwriteWP; DV141 keeps the driver inside then too, so no crane is ever emptied in the
        /// middle of a job, no job is left half done by an EXIT and no CraneAnim stays on), or it stands in a ruin it could rebuild
        /// (CraneInRuin, DV141: an empty crane there could stand where no robot can reach it). On its way to a job (stage GotoEntrance) the
        /// EXIT is taken and the order ends with the rest of its orders, nothing repaired yet. A pure read of sim state.</summary>
        public bool CraneExitBusy => IsCraneExit && ((Waypoints.Count > 0 && Waypoints[0].mode == WpMode.CraneRepair && !CanOverwriteWP()) || (World != null && CraneInRuin()));
    }
}

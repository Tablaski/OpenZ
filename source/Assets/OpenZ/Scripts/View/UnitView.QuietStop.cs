using UnityEngine;

namespace OpenZ
{
                 
                                                                                                                                                  
                                                                                                                                                    
                                                                                                                                            
                                                                                                                                            
                                                                                                                                            
                                                                                                                                      
                                                                           
                                                                                                                                               
                                                                                                                                               
                                                                                                                                                  
                                                                                                                     
                  
    public partial class UnitView
    {
        bool quietStopped;
                                                                                                
        public static int QuietStops;

        /// <summary>Sync, right before ApplyRecoil (one anchored line in View/UnitView.cs): a vehicle emptied this frame: its recoil and suspension
        /// springs to rest, once.</summary>
        void QuietStop()
        {
            if (Obj == null || Obj.Kind != OpenZ.Sim.ZKind.Vehicle) return;
            if (OzVehicleQuiet.EmptiedFrame(Obj) < 0) { quietStopped = false; return; }
            if (quietStopped) return;
            quietStopped = true; QuietStops++;
            shotAge = 2f;                                                                                // ApplyRecoil's envelope kick over (Recoil(age > 1) = 0)
            if (heavyRecoil) heavyRecoil.Still();
            if (motion) motion.Still();
        }

        /// <summary>OnFire (its first line, one anchored line in View/UnitView.cs): a shot of a vehicle nobody is in any more (a held shot drawn in
        /// its emptied frame): the barrel's own slide only, no hull jolt or rock. True = done.</summary>
        bool QuietStopFire()
        {
            if (Obj == null || Obj.Kind != OpenZ.Sim.ZKind.Vehicle || !OzVehicleQuiet.Quiet(Obj)) return false;
            LastFireAt = Time.time;
            if (gunAim) gunAim.OnFire();
            return true;
        }
    }

    public partial class HeavyRecoil
    {
        /// <summary>vehicle_exit_jump2 part A: every spring at rest now (the body's slide and rock, the head's slide and rock): the next
        /// StepAndPlace draws no offset, LateUpdate puts the head back on its pose.</summary>
        public void Still()
        {
            pushX = pushZ = rockX = rockZ = headS = headQ = default;
            BodyPushNow = 0f; BodyRockNow = 0f;
        }
    }

    public partial class VehicleMotion
    {
        /// <summary>vehicle_exit_jump2 part A: the squat (from the speed's change), the lean into turns and the kick springs at rest now.</summary>
        public void Still()
        {
            speedSmooth = prevSpeed = accel = lean = 0f;
            kRoll = kRollV = kPitch = kPitchV = 0f;
        }
    }
}

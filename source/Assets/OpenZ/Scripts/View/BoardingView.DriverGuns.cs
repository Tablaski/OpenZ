using OpenZ.Sim;
using UnityEngine;

namespace OpenZ
{
                 
                                                                                                               
                            
                                                                                                                                        
                                                                                                                                      
                                                                                                                                         
                                                                                                                                         
                                                                                
                                                                                                                                             
                                                                                                                                              
                                                                                                                                           
                                                                                                                                      
                                                                                              
               
                                                                
                  
    public partial class BoardingView
    {
        /// <summary>Check round of kit rules16_driver_guns: the light tank v2's resting driver holds his gun (the shooting pose and its
        /// lift). False = the arms-down rest without a drawn gun of 1.2 to 1.5.</summary>
        public static bool LightV2RestGun = true;

        /// <summary>ShowHatchDriver: a veteran crane driver who is up in the rules is drawn up (switch: ZWorld.HatchGunAlways).</summary>
        static bool VeteranCraneUp(ZObject v) => ZWorld.HatchGunAlways && v.CraneGunUp;

        /// <summary>PlaceCommander: the light tank v2's driver holds his gun up when he is engaged and (check round) while his crew rests in
        /// the open hatch, and (veteran check round) whenever the lid is open with no target (the 0 to 1.4 s of Zod's close after his last
        /// target, a lid that stays open between targets): before, his arms went into the opening there and no gun was drawn. Rising and
        /// sinking through the opening still keep the arms in (1.2's plate clearance). Every other vehicle: engaged as before (their idle
        /// driver already holds his gun).</summary>
        static bool LightV2GunReady(Rig r, bool engaged) =>
            engaged || (LightV2RestGun && r != null && r.obj != null && (r.obj.Resting || r.obj.LidOpen) && IsLightV2Hatch(r));

                                                                                                                                                                     
                                                                                                                                         
                                                                                                                                             
                                                                                                                                       
                                                                                                                                 
                                                                                                                                         
                                                                                                                                             
                                                                                                                                            
                                                                                                                                         
                                                                                                                     
        public static bool ElectroHatchGun = true;
        /// <summary>Hatch figures of the Electrobot that got the gun pose (checks / look file).</summary>
        public static int ElectroHatchArmed;

                                                                                                                                           
                                                                                                                             
                                                                                 
        static bool CrewGunShown(Rig r, GameObject go)
        {
            if (FigureType(go) != "electrobot") return true;
            if (!ElectroHatchGun || r == null || !r.lid || !go) return false;
            var an = go.GetComponentInChildren<Animator>();
            if (an && an.runtimeAnimatorController is AnimatorOverrideController aoc && aoc.runtimeAnimatorController)
                an.runtimeAnimatorController = aoc.runtimeAnimatorController;                             // RobotBS01: the plain rifle clips (shooting)
            ElectroHatchHold.For(go);                                                                     // check exe 22 fix: the gun at his shoulder, clear of the rim (View/ElectroHatchHold.cs)
            ElectroHatchArmed++;
            return true;
        }

        /// <summary>SpawnCrew (lid rig): the muzzle node of the hatch figure: the usual names; an armed Electrobot: his gun's ElectroMuzzle.</summary>
        static Transform HatchMuzzle(GameObject go)
        {
            var m = FindMuzzle(go);
            if (m || !ElectroHatchGun || FigureType(go) != "electrobot") return m;
            foreach (var t in go.GetComponentsInChildren<Transform>(true)) if (t.name == "ElectroMuzzle" || t.name == "EmitterTip") return t;
            return null;
        }

                                                                                                                                            
                                                                                                                                               
        static string ElectroHatchClip => ElectroHatchGun ? "shooting" : "electro_hatch";
    }
}

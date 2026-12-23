// OpenZ (GPL-3.0) - version 1.5 kit hatch_lid: a tank's hatch lid never disappears.
using System;
using UnityEngine;

namespace OpenZ
{
                 
                                                                                                                                             
                                                                                                               
                                                                                                                                              
                                                                                                                                               
                                                                                                                                              
                                                                                                                                       
                                                                                                                                          
                                                                                                                                              
                                                                                                                                              
                                                                                                                                                
                                                                                                                                             
                                                                                                                                             
                                                                                                                                          
                                                                                                                                             
                                                                                                                                           
                  
    public static class OzHatchLid
    {
        /// <summary>On = the hatch parts of the four hatch vehicles are never knocked off (the fix). Off = the 1.4 knock-off (the check's before run).</summary>
        public static bool KeepLidOn = true;
        /// <summary>On = the guard keeps each shown hatch vehicle's lid drawn and on its hinge (closed .. open). Off = no guard (the check's before run).</summary>
        public static bool GuardOn = true;
                                                                                                                           
        public static int PassedOver;

        static Transform lastRoot; static bool lastHatch;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { KeepLidOn = true; GuardOn = true; PassedOver = 0; lastRoot = null; lastHatch = false; }   // a check's before run never carries into the next Play

        /// <summary>RobotPopDeath.KnockOff, for each candidate part: true = keep this part on the model (a part of the hatch of a hatch vehicle).
        /// `root` is the unit's view (HeavyChips: the UnitView's transform).</summary>
        public static bool KeepOn(Transform part, Transform root)
        {
            if (!KeepLidOn || !part || !root) return false;
            if (root != lastRoot)
            {
                lastRoot = root;
                var v = root.GetComponent<UnitView>();
                lastHatch = v && v.Obj != null && v.Obj.IsHatchVehicle;
            }
            if (!lastHatch) return false;
            for (var t = part; t && t != root; t = t.parent)
                if (t.name.IndexOf("hatch", StringComparison.OrdinalIgnoreCase) >= 0) { PassedOver++; return true; }
            return false;
        }
    }
}

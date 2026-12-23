using System.Collections.Generic;
using OpenZ.Sim;
using UnityEngine;

namespace OpenZ
{
                 
                                                                                                                                             
                                                                                                                                           
                                                                                                                                               
                                                                                                                                              
                                                                                                                                            
                                                                                                                          
                                                                                                                                              
                                                                                                                                            
                                                                                                                                           
                  
    public partial class UnitView
    {
        /// <summary>The switch (off = a placement starts at its prefab's turn, the barrel toward the camera, as before).</summary>
        public static bool SideFacingOn = true;
        /// <summary>The facing such a placement takes (deg, UnitView space: front = (sin, cos) on the ground; 90 = east, the screen's right).</summary>
        public const float SideYaw = 90f;
        /// <summary>The check: the units turned so far (their ids).</summary>
        public static readonly HashSet<int> SideFacedIds = new HashSet<int>();

        /// <summary>The hull's drawn facing (deg, front = (sin, cos)); the check reads it.</summary>
        public float DrawnYaw => yaw;

                                                                                                                                   
        public void FaceSide()
        {
            if (!SideFacingOn || Obj == null || Obj.Destroyed || death != Death.None) return;
            if (Obj.Kind != ZKind.Vehicle && Obj.Kind != ZKind.Cannon) return;
            yaw = heading = prevYaw = SideYaw;
            transform.rotation = Quaternion.Euler(0f, yaw + modelYaw, 0f);
            if (hullSteer != null) hullSteer.Adopt(yaw);                                                // made later from yaw when not there yet (SteerHull)
            if (slip != null) slip.Reset(transform.position.x, transform.position.z, yaw);             // made later from yaw when not there yet (NoCrab)
            turretInit = false;                                                                        // the turret starts along the new hull (Sync)
            SideFacedIds.Add(Obj.Id);
        }
    }
}

using UnityEngine;

namespace OpenZ
{
                 
                                                                                                                                                
                                                                                                                                          
                                                                                                                                      
                                                                                                                                       
                                                                                                                                              
                                                                                                                                              
                                                 
                                                                                                                                         
                                                                                                                                    
                                                                                                                                         
                                                                                                                 
                  
    public static class GunV2Seat
    {
        /// <summary>CannonGunnerSeat's place under CannonTurretYaw (the turn joint, 0.6 m up; +z = the back): his hips 1.58 m over the ground,
        /// 1.72 m behind the turn axis, behind the box's closed back, on the seat (0.16 m higher and 0.36 m further back than the place the
        /// smaller gunner had: the bigger gunner's hands clear the box's back plate, his feet the neck and the base ring).</summary>
        public static readonly Vector3 SeatYawLocal = new Vector3(0f, 0.98f, 1.72f);
        /// <summary>The turret reaches 1.94 m behind its turn axis (the gunner's seat pan; the box and its neck 0.91 m; the red block reached
        /// 1.52 m, the old chair rail 2.57 m).</summary>
        public const float BackReachMax = 2.0f;
        /// <summary>The parity's spacing radius (menu OpenZ/Gun v2/2): the gun v2's own may exceed v1's by this much (m), the seat and the
        /// bigger gunner behind the box reaching further back (UnitView's radius and OzGun.KeepClear read the turret with its seat). View only.</summary>
        public const float SpacingGiveM = 0.4f;

                                                                                                                               
                                                                                                                                            
        public static bool NoChairModel(GameObject v2, out string what)
        {
            what = "not found"; if (!v2) return false;
            Transform yaw = null; MeshFilter mf = null;
            foreach (var t in v2.GetComponentsInChildren<Transform>(true))
            {
                if (!yaw && t.name == "CannonTurretYaw") yaw = t;
                if (!mf && t.name == "CannonTurretYaw_Surface") mf = t.GetComponent<MeshFilter>();
            }
            if (!yaw || !mf || !mf.sharedMesh || !mf.sharedMesh.isReadable) return false;
            float back = float.NegativeInfinity;
            foreach (var p in mf.sharedMesh.vertices) back = Mathf.Max(back, yaw.InverseTransformPoint(mf.transform.TransformPoint(p)).z);
            what = $"no chair rail and no red back block: the turret reaches {back:0.00} m behind its turn axis (the gunner's small seat; within {BackReachMax:0.00}; the red block reached 1.52 m, the old chair 2.57 m), nothing breaks off it at the death (GunV2Seat.NoChair: the seat goes with the turret)";
            return back <= BackReachMax;
        }

        /// <summary>CannonPolish.GunChairDebris.BreakOff: a gun v2 turret has no chair to break off (the whole turret is tossed, as before).</summary>
        public static bool NoChair(Transform turret, string type)
        {
            if (!turret || type != OzGun.Type) return false;
            var v = turret.GetComponentInParent<UnitView>();
            return v && OzGun.Models.IsV2(v.transform);
        }
    }
}

using UnityEngine;

namespace OpenZ
{
                 
                                                                                                                                      
                                                                                  
       
                                                                                                                                      
                                                                                                                                      
                                                                                                                                        
                                                                                                                                        
                                                                                                                                            
                                                                                                                                       
                                                                                              
       
                                                                                                                                         
                                                                                                                                         
                                                                                                                                 
                  
    public partial class UnitAim
    {
                                                                                                                          
        public static bool BehindFixOn = true;
                                                                                                                                       
        public static int BehindFixed;

        /// <summary>A barrel's signed yaw error `a` taken on the same side of +-180 as the first barrel's `first`.</summary>
        static float SameSide(float a, float first)
        {
            if (!BehindFixOn) return a;
            if (a - first > 180f) { BehindFixed++; return a - 360f; }
            if (a - first < -180f) { BehindFixed++; return a + 360f; }
            return a;
        }

                                                                                                                                                                 
        public bool ProofBarrelHeading(out float heading)
        {
            heading = 0f;
            if (robot || muzzles.Count == 0) return false;
            Vector3 s = Vector3.zero;
            foreach (var m in muzzles) if (m.t) s += MuzzleDir(m);
            s.y = 0f;
            if (s.sqrMagnitude < 1e-6f) return false;
            heading = Mathf.Atan2(s.x, s.z) * Mathf.Rad2Deg;
            return true;
        }

                                                                                                                                                   
        public bool ProofSetHeading(float heading)
        {
            if (robot || yawJ == null || !yawJ.t || !yawJ.t.parent) return false;
            for (int i = 0; i < 3; i++)
            {
                if (!ProofBarrelHeading(out float h)) return false;
                yawJ.ang = Wrap(yawJ.ang + Mathf.DeltaAngle(h, heading)); yawJ.vel = 0f;
                Pose(yawJ.ang, pitchJ != null ? pitchJ.ang : 0f, 0f);
            }
            return true;
        }

                                                                                                                                         
        public bool ProofTarget(out Vector3 p) => Target(out p, out _, out _, out _);

                                                                                                
        public Vector3 ProofPivot => yawJ != null && yawJ.t ? yawJ.t.position : transform.position;

                                                                    
        public float ProofTolerance => slew.tol;
    }
}

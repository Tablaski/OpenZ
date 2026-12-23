                                                                                                                                                                 
using UnityEngine;

namespace OpenZ
{
                 
                                                                                                                                                
                                                                                                                                               
                                                                                                                                                  
                                                                                                    
                                                                                                                                      
                                                                                                                                             
                                                                                                                                             
                                                                                                                                               
                                                                                                                                              
                                                                                                                                          
                                                                                                                                              
                                                                                                                        
                  
    public partial class FortGunView
    {
        public static bool TossPathOn = true;
        /// <summary>The cannon's real lowest vertex this far over the ground on its landing frame (m): the break-up's own 2 cm.</summary>
        public const float LandClear = 0.02f;
        /// <summary>Play check: flights planned, arcs moved, the last arc's move (m) and the last correction's size (deg).</summary>
        public static int TossPaths, TossAims; public static float LastAimMove, LastFixDeg;
        Quaternion tossFix = Quaternion.identity; bool tossPathPlanned;

        /// <summary>Play check: the cannon has landed (its landing frame came).</summary>
        public bool TossLandedNow => landed;
        /// <summary>Play check: the arc's end and the landing pose.</summary>
        public Vector3 TossToNow => tossTo;
        public Quaternion TossEndNow => tossEndRot;

        /// <summary>StartToss, once the landing place, the landing pose, the spin axis and the cannon's renderers are set.</summary>
        void TossPathPlan()
        {
            tossPathPlanned = false;
            if (!TossPathOn || !yaw) return;
            if (!OzWaterLanding.OpenWaterAt(tossTo, out _))
            {
                float gap = OzHeavyLanding.AimGap(yaw, tossTo, tossEndRot, out bool ok);
                if (ok) { LastAimMove = LandClear - gap; tossTo.y += LastAimMove; TossAims++; }
            }
            var spinEnd = Quaternion.AngleAxis(tossSpin * tossDuration, tossAxis) * tossStartRot;
            tossFix = tossEndRot * Quaternion.Inverse(spinEnd);
            LastFixDeg = Quaternion.Angle(Quaternion.identity, tossFix);
            tossPathPlanned = true; TossPaths++;
        }

        bool TossPathUse => TossPathOn && tossPathPlanned;

        /// <summary>UpdateToss: the turn drawn at flight share k for the free spin `spin` (exactly tossEndRot on the landing frame).</summary>
        Quaternion TossPathRot(Quaternion spin, float k)
        {
            if (k >= 1f) return tossEndRot;
            return Quaternion.Slerp(Quaternion.identity, tossFix, Mathf.SmoothStep(0f, 1f, k)) * spin;
        }
    }
}

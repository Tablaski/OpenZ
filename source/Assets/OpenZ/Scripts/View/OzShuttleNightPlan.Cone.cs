// OpenZ (GPL-3.0) - the playable shuttle's nose searchlight (rule DV118, view only): how far it may turn without its beam meeting its own
// ship. Plain numbers (nothing of the engine), so the same code is also counted outside the editor.
using System;

namespace OpenZ
{
                 
                                                                                                                      
                                                                                                                                     
                                                                                     
                            
                                                                                                                                        
                                                                                                                                     
                                                                                                                                          
                                                                                                                                              
                                                                                                                                            
                                                                                                                                   
                                                                                                                                       
                                                                                                      
                                                                                                                                              
                                                                                                                                       
                                                                                                                                           
                                                                                                                                         
               
                  
    public sealed partial class OzShuttleNightPlan
    {
        /// <summary>K256d2: the turn (deg) before the edge where the easing into it begins; how far past the edge (deg) a followed enemy
        /// may walk before the light lets go of it.</summary>
        public static float ConeKneeDeg = 6f, ConeHoldDeg = 15f;
                                                                                                                             
        public static bool ConeLimitOn = true;

        float yawFree, pitchFree = 62f;
        /// <summary>K256d2: the drum's aim before the clear cone (what it follows; degrees).</summary>
        public float YawFree => yawFree;
        public float PitchFree => pitchFree;

        /// <summary>K256d2: the clear cone's edge (deg of turn from the nose) on the side of `yaw` (+ right) at this drop (deg under the
        /// horizon; read between the table's whole degrees on a straight line).</summary>
        public static float ConeEdgeDeg(float yaw, float pitchDeg)
        {
            var t = yaw < 0f ? ConeLeftDeg : ConeRightDeg;
            float f = (pitchDeg - ConeTablePitch0) / ConeTableStep;
            if (!(f > 0f)) return t[0];
            int n = t.Length;
            if (f >= n - 1) return t[n - 1];
            int i = (int)f; float k = f - i;
            return t[i] + (t[i + 1] - t[i]) * k;
        }

        static float ConePitch(float pitchDeg) => pitchDeg < PitchMin ? PitchMin : pitchDeg > PitchMax ? PitchMax : pitchDeg;

        /// <summary>K256d2: may the light take an enemy it sees at this turn and drop (inside the clear cone)?</summary>
        public static bool InClearCone(float yaw, float pitchDeg) => !ConeLimitOn || Math.Abs(yaw) <= ConeEdgeDeg(yaw, ConePitch(pitchDeg));

                                                                                                                                                       
        public static bool KeptByCone(float yaw, float pitchDeg) => !ConeLimitOn || Math.Abs(yaw) <= ConeEdgeDeg(yaw, ConePitch(pitchDeg)) + ConeHoldDeg;

                                                                                                                                         
                                                                                                                
        public static float ConeTurn(float yaw, float pitchDeg)
        {
            if (!ConeLimitOn) return yaw;
            float e = ConeEdgeDeg(yaw, pitchDeg), k = Math.Max(0.5f, Math.Min(ConeKneeDeg, e * 0.5f)), s = e - k, a = Math.Abs(yaw);
            if (a <= s) return yaw;
            float v = s + k * (float)Math.Tanh((a - s) / k);
            return yaw < 0f ? -v : v;
        }

                                                                                                                                              
                                                                                   
        void ConeFollow(float tYaw, float tPitch, float a)
        {
            if (!ConeLimitOn)
            {   // as before this fix (tests only)
                YawNow += Delta(YawNow, tYaw) * a; PitchNow += (tPitch - PitchNow) * a;
                yawFree = YawNow; pitchFree = PitchNow;
                return;
            }
            yawFree += (tYaw - yawFree) * a; pitchFree += (tPitch - pitchFree) * a;                 // every aim within +-180: the short way is the front
            PitchNow = pitchFree; YawNow = ConeTurn(yawFree, pitchFree);
        }
    }
}

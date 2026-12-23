                                                                                                                                            
                                              
using UnityEngine;

namespace OpenZ
{
                 
                                                                                                                                                
                                                                                                                                                 
                                                                                                                                           
                                                                                                                                               
                                                                                                                                            
                                                                                                                                             
                                 
                                                                                                                              
                                                                                                                                                 
                                              
                                                                                                                                               
                                                                                                                                             
                                                                                                                                         
                                                                                                                                              
                                                                       
                                                                                                                                         
                                                                                                                                     
                                   
                  
    public static class OzFpsLook
    {
        /// <summary>Switch for a before / after look (on in the game).</summary>
        public static bool On = true;

        /// <summary>The easing's time constant (s).</summary>
        public const float Tau = 0.04f;

        /// <summary>A lag under this (deg) is 0: the drawn look ends exactly on the look.</summary>
        public const float SnapDeg = 0.001f;

        /// <summary>The largest lag of the last frame (deg; 0 = the drawn look is the look). For the Play check and the log.</summary>
        public static float LagDeg { get; private set; }

        /// <summary>The easing is used now: on, not in a 1.4 Play check, not during the glide.</summary>
        public static bool Smooths => On && !OzFpsFeel.Legacy && !OzFpsFeel.Gliding;

                                                                                                                                                  
                                                                               
        public static void Trail(ref float lagYaw, ref float lagPitch, float dYaw, float dPitch)
        {
            if (!Smooths) { lagYaw = lagPitch = 0f; return; }
            lagYaw += dYaw; lagPitch += dPitch;
        }

        /// <summary>OzFpsView.PlaceCamera, once a frame (dt unscaled): the lag falls off. snap = the view's first pose (no lag).</summary>
        public static void Ease(ref float lagYaw, ref float lagPitch, float dt, bool snap)
        {
            if (snap || !Smooths) { lagYaw = lagPitch = 0f; LagDeg = 0f; return; }
            float keep = Mathf.Exp(-Mathf.Max(0f, dt) / Tau);
            lagYaw *= keep; lagPitch *= keep;
            if (Mathf.Abs(lagYaw) < SnapDeg) lagYaw = 0f;
            if (Mathf.Abs(lagPitch) < SnapDeg) lagPitch = 0f;
            LagDeg = Mathf.Max(Mathf.Abs(lagYaw), Mathf.Abs(lagPitch));
        }
    }
}

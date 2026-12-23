// OpenZ (GPL-3.0) - 1.3, open_fixes_2nov wreck_toss_landing update 1: the fort cannon's break-up pieces never fly off faster than they can be followed.
using UnityEngine;

namespace OpenZ
{
                 
                                                                                                                                             
                                                                                                                                             
                                                                                                                                        
                                                                                                                                                
                                                                                                                                        
                                                                                                                                            
                                                                                                               
                                                                
                  
    public partial class OzFortGunBreakup
    {
        public static bool PieceSpeedCapOn = true;
        public static float PieceSpeedCap = 9f, PieceSpeedCapSeconds = 2f;
        /// <summary>Play check: pieces made with the cap.</summary>
        public static int SpeedCapped;
        bool speedCapOn; float speedCapWas;

                                                                                                         
        void SpeedCapBegin()
        {
            if (!PieceSpeedCapOn || !rb) return;
            speedCapWas = rb.maxLinearVelocity; rb.maxLinearVelocity = PieceSpeedCap; speedCapOn = true; SpeedCapped++;
        }

        /// <summary>Update, at PieceSpeedCapSeconds: the body's own top speed back.</summary>
        void SpeedCapEnd()
        {
            speedCapOn = false;
            if (rb) rb.maxLinearVelocity = speedCapWas;
        }
    }
}

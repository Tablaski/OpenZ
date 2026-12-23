using UnityEngine;

namespace OpenZ
{
                 
                                                                                                                                              
                                                                                                                                         
                                                                                                                                         
                                                                                                                                  
                                                                                                                                          
                                                                                                                                     
                                                                                                                          
                  
    public partial class UnitView
    {
        float settleUntil = -1f;
                                                                     
        public static int Settles;

        /// <summary>The drawn spacing offset drifts back onto the rules place for the next sec seconds, also while the robot stands.</summary>
        public void SettleOnSimSpot(float sec)
        {
            settleUntil = Mathf.Max(settleUntil, Time.time + Mathf.Max(0f, sec)); Settles++;
        }

        bool SettleNow() => settleUntil > Time.time;
    }
}

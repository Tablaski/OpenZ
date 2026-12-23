                                                                                                                                            
                                                                                                                    
                                                                                                                                       
                                                                                                                                          
                                                                                                                                         
                                                                                                                                  
                                                                                                                                      
                                              
                                                                                                                                       
                                                                                                                                       
                                                                          
using UnityEngine;

namespace OpenZ
{
    public partial class OpenZFxPlayer
    {
                                                                     
        public static bool WinterDayBlastSoft = false;                                                                                                                                                           
        /// <summary>Share of the blast light's intensity kept on the snow level by full day. LIVE.</summary>
        public static float WinterDayBlastPower = 0.35f;
        /// <summary>Share of the blast's ADDITIVE glow clouds (leg_cloud, 3-4 big orange billboards) kept on the snow level by full day:
        /// added onto white snow they saturate to a white blob that blooms (bisected in Play: legGlow off = no white spike). LIVE.</summary>
        public static float WinterDayCloudGain = 0.3f;
                                                                                                                                           
                                                                                                                                    
                                                                                                                                             
        public static float WinterDayGroundGain = 0.3f;

        /// <summary>0 = as before; 1 = full day on the snow level (no white-hot start, WinterDayBlastPower of the intensity).</summary>
        static float WinterDayBlastK()
        {
            if (!WinterDayBlastSoft || !ZGame.I || !OzWinter.Is(ZGame.I.level)) return 0f;
            return Mathf.Clamp01(1f - NightGrade.NightK * 3f);
        }
    }
}

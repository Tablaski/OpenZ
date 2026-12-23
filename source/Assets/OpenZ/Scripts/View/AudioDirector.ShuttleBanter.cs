using UnityEngine;

namespace OpenZ
{
                 
                                                                                                                                             
                                                                                                                                      
                                                                                                                                           
                                                      
                  
    public partial class AudioDirector
    {
        /// <summary>A robot line on the main channel would start now (nothing speaking there, the gap after the last one over).</summary>
        public static bool RobotLineFree => I && I.RobotLineFreeImpl();

        bool RobotLineFreeImpl()
        {
            if (alanMain != null && alanMain.busy && alanMain.src && alanMain.src.isPlaying) return false;
            return Time.unscaledTime >= alanMainUntil + AlanMainGap && !RobotLineWouldWait();      // 1.4 radar_voice_fix: and a robot line would not have to wait for the voice floor
        }
    }
}

using UnityEngine;

namespace OpenZ
{
                 
                                                                                                                                               
                                                                                                                                               
                                                                 
                                                                                                                                               
                                                                                                                                                
                                                                                                                                             
                                                                                                                                                  
                                                                                                                                               
                                                                                       
                  
    public sealed partial class OzPlayableShuttle
    {
        /// <summary>N20: the engine mouths' least glow by day while the ship stands crewed on the ground (the kit's 1.2 x).</summary>
        public static float IdleEngineDayGain = 2.4f;

        /// <summary>N20: the engine glow's gains (day, night) on the ground: the kit's, the day's lifted to IdleEngineDayGain.</summary>
        Vector2 IdleEngineGain() => new Vector2(Mathf.Max(engineGain0.x, IdleEngineDayGain), engineGain0.y);
    }
}

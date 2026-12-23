using UnityEngine;

namespace OpenZ
{
                 
                                                                                                                                     
                                                                          
                            
                                                                                                  
                                                                                                                                    
                                                                                                                                     
                                                                                                                                   
                                                                   
               
                                                                                                                                    
                                                                       
                  
    public sealed partial class OzPlayableShuttle
    {
        [Tooltip("the drawn climb's top speed (m/s); the most the hull rises per second on the screen, the hover bob included (m/s)")]
        public float climbMaxMps = 3.2f, climbTotalMps = 3.8f;
                                                                                                                                               
        public float BobClockLag { get; private set; }
        public float BobPaceNow { get; private set; } = 1f;
        public float BobPaceMin { get; set; } = 1f;
        float climbLastY; bool climbHaveY;

        /// <summary>The bob's top up-and-down speed (m/s) at its own pace: its two waves rising together.</summary>
        public float BobTopMps => bobM * 2f * Mathf.PI * (bobSlowShare * bobHz + (1f - bobSlowShare) * bobHz2);

        /// <summary>Pose: the bob and the drift on a clock that runs slower while the hull climbs (yNoBob: the drawn height before the
        /// bob, bw: how much of the bob).</summary>
        void ClimbBob(float bw, float dt, float yNoBob, out float rollDrift, out float pitchDrift)
        {
            float climb = climbHaveY && dt > 1e-5f ? (yNoBob - climbLastY) / dt : 0f;
            climbLastY = yNoBob; climbHaveY = true;
            float top = BobTopMps * Mathf.Clamp01(bw);
            float pace = top > 1e-4f ? Mathf.Clamp01((climbTotalMps - Mathf.Max(0f, climb)) / top) : 1f;
            BobPaceNow = pace; if (pace < BobPaceMin) BobPaceMin = pace;
            if (dt > 0f) BobClockLag += (1f - pace) * dt;
            float keep = t; t = keep - BobClockLag;
            try { Bob(bw, out rollDrift, out pitchDrift); }
            finally { t = keep; }
        }
    }
}

                                                                                                                                             
                                                                                                                                           
                                                                                                                                        
                                                                                                                                            
                                                                                                                                          
                                                                                                                                         
                                                                                                                                 
                                                                                                                                        
                                              
using UnityEngine;

namespace OpenZ
{
    public sealed partial class OzShuttleLights
    {
                                                                       
        public static int FilmFrames;

                                                                                                                                           
                                                                                                                                             
                                                                                                                                           
                                                                                                                                           
                                                                                     
        public static float FilmEngineBoost = 2.2f, FilmNeonBoost = 1.5f;
                                                                                                                                                
                                                                                                                                             
                                                                                                                                             
                                                            
        public static float FilmEngineMin = 2.0f;
                                                                                                                                          
                                                                                                                                          
        public static float FilmEngineMinLanded = 3.6f;

        /// <summary>One frame of the lights at clock t (seconds), exactly as Update writes them at the game clock (mode 0; a dark or damaged
        /// ship is left to Update). Call it after this component's Update (any LateUpdate).</summary>
        public void FilmTick(double t, float landed = 0f)
        {
            if (!Application.isPlaying || Mode != 0 || !isActiveAndEnabled) return;
            Night = Mathf.Clamp01(Shader.GetGlobalFloat(NightId));
            float a = LampLevel(t, 0f), b = LampLevel(t, 0.5f), s = SteadyLevel(t), e = EngineLevel(t);
            float n0 = NeonRunLevel(t, 0), n1 = NeonRunLevel(t, 1), n2 = NeonRunLevel(t, 2), nb = NeonBlinkLevel(t);
            float pw = power;
            float eb = Mathf.Max(0f, FilmEngineBoost), nk = Mathf.Max(0f, FilmNeonBoost);                 // round 4b: the ring glows (blooms) in the film, in flight and landed
            float g = Mathf.Max(0.01f, Mathf.Lerp(engineGain.x, engineGain.y, Night));                    // Write multiplies the engine level by this
            float ef = e * eb + Mathf.Max(0f, Mathf.Lerp(FilmEngineMin, Mathf.Max(FilmEngineMin, FilmEngineMinLanded), Mathf.Clamp01(landed))) / g;                                         // never under FilmEngineMin of emission, the pulse on top; not x power
            float np = Mathf.Max(pw, 1f) * nk;                                                            // the ring's neon strips keep full power in a film
            Write(a * pw, b * pw, s * pw, ef, n0 * np, n1 * np, n2 * np, nb * pw);
            FilmFrames++;
        }
    }
}

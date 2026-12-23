using UnityEngine;

namespace OpenZ
{
                 
                                                                                                                                            
                                                                                                                                                
                                                                    
                  
    public partial class AudioDirector
    {
        public static AudioSource FireTracked(string id, Vector3 pos, int emitter = -1, float volMul = 1f, float pitchMul = 1f)
        {
            if (!I) return null;
            I.lastStarted = null;
            bool played = I.Play(id, pos, emitter, volMul, pitchMul);
            var v = I.lastStarted;
            return played && v != null && v.src ? v.src : null;
        }
    }
}

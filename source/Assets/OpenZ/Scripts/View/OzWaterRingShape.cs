                                                                                                                                        
using UnityEngine;

namespace OpenZ
{
                 
                                                                                                                                             
                                                                                                                                                
                                                                                                                                         
                                                                                                                                           
                                                                                                                                              
                                                                                                                    
                                                                                                                                                   
                                                                                                    
                  
    public static class OzWaterRingShape
    {
        static readonly int BoxyId = Shader.PropertyToID("_OZContactBoxy");
        static bool organic = true;

                                                                                                                     
        public static bool Organic
        {
            get => organic;
            set { organic = value; Shader.SetGlobalFloat(BoxyId, value ? 0f : 1f); }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Boot() { organic = true; Shader.SetGlobalFloat(BoxyId, 0f); }                                                        

        public static string Status() => "water contact ring: " + (organic ? "organic waterline (1.5 notes N1)" : "old rounded box (proof)");
    }
}

                                                                                                                            
                                                                                                                                   
                                                                                                                                      
                                                                              
                                                                                                    
                                                                                      
                                                                                                  
                                                                                                                                              
namespace OpenZ
{
    public static class OzProofBuild
    {
                                                                                                                                  
                                                                                     
        public static bool Allow = true;

                                                                                                                                 
        public static bool On => Allow && !UnityEngine.Application.isEditor && LookKitIn;

        static readonly bool LookKitIn = typeof(OzProofBuild).Assembly.GetType("OpenZ.OzLook", false) != null;
    }
}

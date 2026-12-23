using UnityEngine;

namespace OpenZ
{
                 
                                                                                                                                   
                                                                                                                                       
                                                                                                                                         
                                                                                                                                        
                                                                                                                   
                  
    public partial class OpenZFxPlayer
    {
                                                                                                                                             
        bool e2Air;
                                                                              
        public static int Exp2AirTotal;

        /// <summary>One exp2 explosion in its air form (see the class). Returns false when it could not play (the player off, not built).</summary>
        public bool Exp2Air(Vector3 at, float U, Exp2Kind k, int id, float s, FxBlastKind kind, bool vehicle)
        {
            e2Air = true;
            try
            {
                bool ok = Exp2(at, U, k, id, s, kind, false, vehicle);
                if (ok) Exp2AirTotal++;
                return ok;
            }
            finally { e2Air = false; }
        }
    }
}

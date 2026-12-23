using UnityEngine;

namespace OpenZ
{
                 
                                                                                                                                              
                                                                                                                                             
                                                                                                                                                 
                                                                                                                                               
                                                                                                                                             
                                                                                                                                           
                  
    public partial class OpenZFxPlayer
    {
        static FxWeapon nextTubeW = FxWeapon.Mlrs;

        /// <summary>The tube (its muzzle and the muzzle's firing axis in its own space) that the next rocket of weapon `w` leaves this frame.</summary>
        public static void NoteTube(Transform muzzle, Vector3 dirL, FxWeapon w)
        {
            NoteTube(muzzle, dirL); nextTubeW = w;
        }
    }
}

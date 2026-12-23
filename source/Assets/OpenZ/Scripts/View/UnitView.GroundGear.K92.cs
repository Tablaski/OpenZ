using UnityEngine;

namespace OpenZ
{
    public partial class UnitView
    {
                                                                                                                                                  
                                                                                                                                                      
        public bool ProofGearPlace(out Vector3 place, out float yawDeg)
        {
            place = gearLastP; yawDeg = gearLastYaw;
            return gearInit && gearValid;
        }
    }
}

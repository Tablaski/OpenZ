using UnityEngine;

namespace OpenZ
{
                                                                                                                                           
                                                                                                                                         
                                                                                                                                         
                                                                                                                                   
                                                                                                  
    public partial class VehicleMotion
    {
        public static bool SpringClamp = true;
        public static float MaxSpringDt = 0.05f;
        public static int NanResets;

        static bool BadF(float f) => float.IsNaN(f) || float.IsInfinity(f);
        static bool Bad(Vector3 v) => BadF(v.x) || BadF(v.y) || BadF(v.z);
        static bool Bad(Quaternion q) => BadF(q.x) || BadF(q.y) || BadF(q.z) || BadF(q.w);

        void ResetSprings()
        {
            kRoll = kRollV = kPitch = kPitchV = 0f;
            accel = 0f; speedSmooth = 0f; prevSpeed = 0f; lean = 0f; rideHold = 0f;
        }

        /// <summary>Any spring state NaN / infinite: back to zero.</summary>
        void NanGuard()
        {
            if (BadF(kRoll) || BadF(kRollV) || BadF(kPitch) || BadF(kPitchV) || BadF(accel) || BadF(speedSmooth) || BadF(prevSpeed) || BadF(lean) || BadF(rideHold))
            { ResetSprings(); NanResets++; }
            if (BadF(travel)) travel = 0f;
            if (BadF(yawTravel)) yawTravel = 0f;
            if (BadF(motionAge)) motionAge = 0f;
        }
    }
}

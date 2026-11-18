using UnityEngine;

namespace OpenZ
{
    /// <summary>1.6 kit vehmotion16_nan (critic 28 Nov: NaN rotation errors from VehicleMotion 'TankSuspension' at large frame steps, e.g.
    /// the 280-unit bench at 12-17 fps or the game at double speed). SpringClamp on: the body-rock spring (Kick) and the suspension take
    /// at most MaxSpringDt s per step (the semi-implicit spring at k 64 / c 9 blows up past about 0.2 s), and a guard: any spring value,
    /// the suspension offset or rotation, or the whole-model rotation that reads NaN / infinite resets the springs to zero and the
    /// suspension node to its rest pose (NanResets counts it). Off = exactly as before.</summary>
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

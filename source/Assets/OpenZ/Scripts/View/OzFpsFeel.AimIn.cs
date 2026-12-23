using UnityEngine;

namespace OpenZ
{
    // Fly around the subject when necessary. The eye heading always comes
    // from the displayed unit, independent of the overhead camera position.
    public sealed partial class OzFpsFeel
    {
        /// <summary>N15: the glide aims at the unit (on).</summary>
        public static bool AimOn = true;
        /// <summary>N15: the aim point lies this far (m) past the eye along the eye's look; the share of the way (0..1) over which the RTS
        /// camera's own rotation eases into the aim.</summary>
        public static float AimLeadM = 4f, AimEaseShare = 0.15f;
        /// <summary>N15 proof: glides in whose first look was set along the way in; the last approach yaw (deg).</summary>
        Quaternion AimRot(Pose a, Pose e, Vector3 gp, float s)
        {
            var fwd = e.rotation * Vector3.forward;
            if (routeHeading != 0f)
            {
                float sweep = OrbitShare(s);
                fwd = Quaternion.AngleAxis(-routeHeading * (1f - sweep), Vector3.up) * fwd;
            }
            var d = e.position + fwd * AimLeadM - gp;
            if (d.sqrMagnitude < 1e-6f) return e.rotation;
            var aim = Quaternion.LookRotation(d, Vector3.up);
            float w = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(s / Mathf.Max(1e-3f, AimEaseShare)));
            return Quaternion.Slerp(a.rotation, aim, w);
        }
    }
}

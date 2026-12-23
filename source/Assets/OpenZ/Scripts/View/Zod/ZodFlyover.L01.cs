using UnityEngine;

namespace OpenZ
{
    public sealed partial class ZodShotList
    {
        // Blue looks south from the blue fort. Keep the left of the frame clear for the villain's live feed.
        public static readonly ZodShotList VirginBlue = new ZodShotList
        {
            level = "L01B", open = 0.9f, lastMin = 2.4f, maxTotal = 28f,
            shots = new[]
            {
                new ZodCineShotDef { name = "blue_base_dawn", subject = ZodCineSubject.Free, seconds = 3.8f,
                    camA = new Vector3(40, 23, -8), camB = new Vector3(46, 19, -11),
                    lookA = new Vector3(68, 3, -36), lookB = new Vector3(69, 3, -36), fovA = 42f, fovB = 40f, floor = 10f },
                new ZodCineShotDef { name = "the_world", subject = ZodCineSubject.Free, seconds = 4.2f,
                    camA = new Vector3(44, 66, -33), camB = new Vector3(49, 61, -51),
                    lookA = new Vector3(69, 0, -82), lookB = new Vector3(68, 0, -94), fovA = 40f, fovB = 42f, floor = 18f, cutCue = 2 },
                new ZodCineShotDef { name = "red_fort", subject = ZodCineSubject.Free, seconds = 3.6f,
                    camA = new Vector3(87, 30, -101), camB = new Vector3(78, 20, -111),
                    lookA = new Vector3(68, 4, -141), lookB = new Vector3(68, 4, -141), fovA = 36f, fovB = 34f, floor = 12f,
                    dip = 0.22f, whoosh = true, cutCue = 3 },
                new ZodCineShotDef { name = "blue_home", subject = ZodCineSubject.OwnBaseHome, seconds = 2.6f,
                    yawA = -9f, pitchA = 32f, distA = 48f, fovA = 36f, aimUp = 3f, ease = ZodCineEase.InOut, cutCue = 4 }
            }
        };
    }

    public sealed partial class ZodFlyover
    {
        // Same camera lease and FlybySky as the other missions. The chase, ramp and seated gaze
        // share one clock with the shuttle and actors, so a dropped frame cannot separate them.
        internal void BeginHoliday()
        {
            rts.Place();
            homeFocus = rts.focus; homeHeight = rts.height; homePos = camT.position; homeRot = camT.rotation;
            camC = rts.GetComponent<Camera>(); homeFov = camC.fieldOfView;
            rts.enabled = false;
            goalName = "shuttle_chase";
            Active = true; Live = this; FlybySky.Ensure();
        }

        internal void HolidayPose(string shot, Vector3 eye, Vector3 subject, float lens, float bank, float home)
        {
            goalName = home > 0.2f ? "home" : shot;
            Quaternion angle = Quaternion.LookRotation(subject - eye, Vector3.up);
            if (!OzMotion.Reduced) angle *= Quaternion.AngleAxis(bank, Vector3.forward);
            camT.SetPositionAndRotation(Vector3.Lerp(eye, homePos, home), Quaternion.Slerp(angle, homeRot, home));
            camC.fieldOfView = Mathf.Lerp(lens, homeFov, home);
            rts.focus = Vector3.Lerp(new Vector3(subject.x, 0f, subject.z), homeFocus, home);
            rts.height = Mathf.Clamp(camT.position.y, rts.minHeight, rts.maxHeight);
        }

        internal void EndHoliday()
        {
            if (camC) camC.fieldOfView = homeFov;
            End();
        }
    }
}

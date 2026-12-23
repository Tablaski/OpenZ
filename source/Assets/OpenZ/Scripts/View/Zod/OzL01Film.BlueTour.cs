using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace OpenZ
{
    public sealed partial class OzL01Film
    {
        // Blue only, after the landing. The cuts follow the passport exchange.
        const float MillCut = 4.20f, WindCut = 7.70f, StampCut = 11.55f;
        DepthOfField tourFocus;
        Transform tourBrush;
        bool triedBrush;

        void BlueTour(float t, float total)
        {
            float s = t - Radio;
            if (flightVolume) flightVolume.weight = 1f - Ease(total - 1.15f, total - .25f, t);
            if (!tourFocus && flightProfile)
            {
                if (!flightProfile.TryGet(out tourFocus)) tourFocus = flightProfile.Add<DepthOfField>(false);
                tourFocus.mode.Override(DepthOfFieldMode.Bokeh);
                tourFocus.bladeCount.Override(6);
                tourFocus.focalLength.Override(125f);
            }
            if (tourFocus)
            {
                tourFocus.active = s >= MillCut && s < StampCut;
                tourFocus.aperture.Override(s >= MillCut && s < WindCut ? 4.5f : 1.7f);
            }
            if (tourBrush && (s < WindCut || s >= StampCut) && tourBrush.gameObject.activeSelf)
                tourBrush.gameObject.SetActive(false);

            if (s < MillCut)
            {
                // Skim the western crest. Frame the actual drawn sun, leaving
                // the reverse shot in the upper left clear of our focal point.
                float u = U(0f, MillCut, s);
                var light = RenderSettings.sun;
                Vector3 sun = FlybySky.VisualSun(light ? -light.transform.forward : new Vector3(.94f,.16f,-.3f).normalized);
                float yaw = Mathf.Atan2(sun.x, sun.z) * Mathf.Rad2Deg - Mathf.Lerp(12f, 8.5f, u);
                var eye = Vector3.Lerp(new Vector3(-2, 26, -50.7f), new Vector3(13.8f, 30, -53.5f), u);
                Vector3 ray = Quaternion.Euler(8.5f + 4f*u, yaw, 0) * Vector3.forward;
                shot.HolidayPose("blue_sunrise", eye, eye + ray*95f, 43f + 3f*u, -.65f + .9f*u, 0f);
            }
            else if (s < WindCut)
            {
                // Boom up around the southern D03 wind pump. Its wheel holds
                // the right third while the road and west factory swing clear.
                float u = U(MillCut, WindCut, s);
                u -= .022f * Mathf.Sin(2f * Mathf.PI * u);
                var hub = new Vector3(36.246f, 8.638f, -144.218f);
                float bearing = 14f - 33f*u;
                float radius = 12.15f - 1.25f*u;
                var eye = hub - Quaternion.Euler(0, bearing, 0) * Vector3.forward * radius;
                eye.y = 7f + 2.85f*u;
                float pitch = Mathf.Atan2(eye.y - hub.y, radius) * Mathf.Rad2Deg + 5.3f - 1.5f*u;
                var ray = Quaternion.Euler(pitch, bearing - 10f - 2.6f*u, 0) * Vector3.forward;
                if (tourFocus) tourFocus.focusDistance.Override(Vector3.Dot(ray, hub - eye));
                shot.HolidayPose("blue_windmill", eye, eye + ray*radius, 44f - 2f*u, .75f - .95f*u, 0f);
            }
            else if (s < StampCut)
            {
                                                                              
                float u = U(WindCut, StampCut, s);
                var eye = Vector3.Lerp(new Vector3(12.3f, 1.36f, -94.2f), new Vector3(13.4f, 1.22f, -94.9f), u);
                Vector3 ray = Quaternion.Euler(-2.85f, 166f - 17f*u, 0) * Vector3.forward;
                var brush = BlueBrush(s - WindCut, u);
                if (tourFocus) tourFocus.focusDistance.Override(Vector3.Dot(ray, brush - eye));
                shot.HolidayPose("blue_crosswind", eye, eye + ray*14f, 45f, 0f, 0f);
            }
            else
            {
                // The stamp cuts back to the whole arrival site. Let the rig
                // finish the move at the player's exact starting pose.
                float u = U(Radio + StampCut, total, t);
                float home = Ease(total - 2.85f, total - .22f, t);
                var eye = Vector3.Lerp(new Vector3(27, 26, -80), new Vector3(41, 37, -83), u);
                shot.HolidayPose("blue_home", eye, new Vector3(52 + 6f*u, 3, -30), 43f, 0f, home);
            }
        }

        static float BrushHop(float sec, float start, float length)
        {
            float t = Mathf.Clamp(sec - start, 0f, length);
            return 4.905f * t * (length - t);
        }

        Vector3 BlueBrush(float sec, float u)
        {
            // Only clone D12's model. Leave all spawners, ambient audio, random
            // state and gameplay events alone. Position and roll are seekable.
            if (!triedBrush)
            {
                triedBrush = true;
                var kit = Resources.Load<GameObject>("OpenZ/DetailsV2/DV2_D12");
                Transform model = kit ? kit.transform.Find("Template") : null;
                if (model) tourBrush = Instantiate(model, transform);
                else Debug.LogWarning("[OpenZ] L01 missing desert D12 model");
            }
            const float radius = .57f;
            Vector3 lane = new Vector3(10.8f, 0, 4.7f);
            float drift = u - .032f * Mathf.Sin(u * Mathf.PI * 2f);
            var p = new Vector3(12.1f, 0, -107f) + lane * drift;
            float lift = BrushHop(sec, .46f, .34f) + BrushHop(sec, 1.49f, .54f)
                       + BrushHop(sec, 2.03f, .31f) + BrushHop(sec, 2.34f, .17f)
                       + BrushHop(sec, 3.23f, .33f);
            p.y = Ground(p) + radius + lift;
            if (tourBrush)
            {
                var axis = Vector3.Cross(Vector3.up, lane).normalized;
                var roll = Quaternion.AngleAxis(lane.magnitude * drift * Mathf.Rad2Deg / radius, axis);
                tourBrush.SetPositionAndRotation(p, roll * Quaternion.Euler(17, 9f*Mathf.Sin(7f*sec), 39));
                tourBrush.localScale = Vector3.one * (radius / .55f);
                if (!tourBrush.gameObject.activeSelf) tourBrush.gameObject.SetActive(true);
            }
            return p;
        }

        void EndBlueTour()
        {
            if (tourBrush)
            {
                tourBrush.gameObject.SetActive(false);
                Destroy(tourBrush.gameObject);
                tourBrush = null;
            }
            // ReleaseOrbit owns the flight profile and its components.
            triedBrush = false;
            tourFocus = null;
        }
    }
}

using UnityEngine;

namespace OpenZ
{
    public sealed partial class OzL01Film
    {
        // Negative time is a single continuous prologue. At zero the old inbound
        // shot takes over with exactly the same track, thrust, bank and lens.
        const float RedLead = 7.50f, RedOrbitRate = .81f;
        const float RedBurnIn = Join / RedOrbitRate - RedLead;
        static readonly Quaternion RedBearing = Quaternion.Euler(0f, -96f, 0f);
        static readonly Vector3 RedCloudGate = new Vector3(148f, 69f, 48f);
        static readonly Vector3 RedCanyonGate = new Vector3(86f, 35f, -12f);
        static readonly Vector3 RedCanyonSpeed = new Vector3(-22f, -6f, -37f);
        bool hasRedOrbit;

        void BuildRedOrbit(RtsCamera rig = null)
        {
            lens = rig ? rig.GetComponent<Camera>() : Camera.main;
            if (!lens) throw new System.InvalidOperationException("No red briefing camera");
            hasRedOrbit = true;
            var view = GameObject.CreatePrimitive(PrimitiveType.Quad);
            view.name = "Desert orbit";
            view.GetComponent<Collider>().enabled = false;
            veil = view.transform; veil.SetParent(transform, false);
            var rd = view.GetComponent<Renderer>();
            planet = new Material(Need<Material>("OpenZ/Shaders/OzDescent01"));
            if (!planet.shader || !planet.shader.isSupported) throw new System.InvalidOperationException("Orbital shader unavailable");
            planet.SetTexture("_CloudMask", Need<Texture2D>("OpenZ/FX/OzCloudShadow"));
            blueFill = FlightLight("Cold cockpit fill", new Color(.56f, .75f, 1f));
            sunsetEdge = FlightLight("Sunward edge", new Color(1f, .76f, .54f));
            rd.sharedMaterial = planet;
            // A second moving layer briefly passes between camera and shuttle.
            var vapor = new GameObject("High vapour");
            vapor.transform.SetParent(veil,false);
            vapor.AddComponent<MeshFilter>().sharedMesh = view.GetComponent<MeshFilter>().sharedMesh;
            cloudRenderer = vapor.AddComponent<MeshRenderer>();
            cloudLayer = new Material(Need<Shader>("OpenZ/Shaders/OzHighCloud")) { hideFlags=HideFlags.DontSave };
            cloudLayer.SetTexture("_CloudMask",planet.GetTexture("_CloudMask"));
            cloudRenderer.sharedMaterial=cloudLayer;
            cloudRenderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            cloudRenderer.receiveShadows=false; cloudRenderer.allowOcclusionWhenDynamic=false;
            cloudRenderer.enabled=false;
            rd.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            rd.receiveShadows = false;
            rd.allowOcclusionWhenDynamic = false;
        }

        // The spherical pass, its lighting and both cloud planes are the same as
        // the Blue approach. Rotate the whole shot about the ship to enter from NE.
        static void TurnRed(Transform part, Vector3 pivot)
        {
            part.SetPositionAndRotation(pivot + RedBearing * (part.position - pivot),
                RedBearing * part.rotation);
        }

        Vector3 RedFlightPath(float t)
        {
            if (t <= RedBurnIn)
                return RedCloudGate + RedBearing * (BluePath((t + RedLead) * RedOrbitRate) - Entry);
            return Arc(t, RedBurnIn, 0f, RedCloudGate, RedCanyonGate,
                RedBearing * (EntrySpeed * RedOrbitRate), RedCanyonSpeed);
        }

        void ShowRedOrbit()
        {
            float phase = Mathf.Max(0f, (now + RedLead) * RedOrbitRate);
            if (phase < 3.71f) SpacePass(); else RestoreAir();
            Vector3 p = RedFlightPath(now);
            velocity = (Course(now + .01f) - Course(now - .01f)) * 50f;
            float bearing = Mathf.Atan2(velocity.x, velocity.z) * Mathf.Rad2Deg;
            float level = Ease(2.22f, Join, phase);
            float pitch = Mathf.Lerp(-7.5f + 12.5f * Ease(.18f, 2.55f, phase), 17f, level);
            float bank = 10f + 17f * Mathf.Sin(Mathf.PI * U(0f, Join, phase))
                         - 17f * Ease(.10f, 1.01f, phase) * (1f - Ease(1.48f, 2.45f, phase));
            float roll = Mathf.Lerp(bank, -7f, level);
            pitch -= 9f * Ease(RedBurnIn, -.16f, now);
            roll += 15f * Ease(RedBurnIn, -1.50f, now) - 14f * Ease(-1.5f, -.06f, now);
            var attitude = Quaternion.Euler(pitch, bearing, roll);
            if (phase < ThroughClouds)
            {
                // Solve the existing OrbitCamera once in its native basis, then move
                // camera, volume and lighting together. No second render or time reset.
                ship.SetPositionAndRotation(p, Quaternion.Inverse(RedBearing) * attitude);
                OrbitCamera(phase);
                TurnRed(lens.transform, p);
                TurnRed(veil, p);
                TurnRed(blueFill.transform, p);
                TurnRed(sunsetEdge.transform, p);
            }
            else
            {
                if (veil.gameObject.activeSelf)
                {
                    veil.gameObject.SetActive(false);
                    blueFill.enabled = sunsetEdge.enabled = false;
                }
                                                                                    
                                                                                    
                Vector3 diveEye = p + RedBearing * Vector3.Lerp(new Vector3(7, 37, -14),
                    new Vector3(4, 8, -14), Ease(2.3f, 4.92f, phase));
                Vector3 diveLook = p + RedBearing * new Vector3(-1, -2, 3);
                Chase(0f, out var endEye, out var endLook);
                float blend = Ease(ThroughClouds, RedLead * RedOrbitRate, phase);
                float dive = U(2.45f, 4.92f, phase);
                var eye = Vector3.Lerp(diveEye, p + (endEye - RedCanyonGate), blend);
                var aim = Vector3.Lerp(diveLook, p + (endLook - RedCanyonGate), blend);
                shot.HolidayPose("red_canyon_entry", eye, aim,
                    Mathf.Lerp(39f + 5f*dive, 53f, blend), (-8f + 11f*dive) * (1f - blend), 0);
            }
            ship.SetPositionAndRotation(p, attitude);
            PoseFilmJets(now, 1f, 0f, 74f - 14f * Ease(3.21f, 5.86f, phase),
                .84f + .16f * Ease(3.49f, 5.82f, phase));
            DressLanding();
            float warmth = Ease(3.59f, ThroughClouds, phase);
            bounceKey.intensity *= warmth;
            skyEdge.intensity *= warmth;
        }

        // Idempotent for a skip in space, the normal handover and release on shutdown.
        // ReleaseOrbit owns the two materials and shared film volume.
        void ReleaseRedOrbit()
        {
            if (!hasRedOrbit) return;
            hasRedOrbit = false;
            RestoreAir();
            if (veil) veil.gameObject.SetActive(false);
            if (blueFill) blueFill.enabled = false;
            if (sunsetEdge) sunsetEdge.enabled = false;
        }
    }
}

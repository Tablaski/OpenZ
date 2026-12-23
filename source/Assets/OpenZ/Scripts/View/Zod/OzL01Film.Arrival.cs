using OpenZ.Sim;
using UnityEngine;

namespace OpenZ
{
    public sealed partial class ZodFlyover
    {
        internal void BeginDescent()
        {
            BlueBeforeBegin();
            BeginHoliday();
        }
    }

    public sealed partial class OzL01Film
    {
        internal const float Radio = 9.55f;
        const float Contact = 7.58f, OpenRamp = 8.07f;
        Transform veil;
        UnityEngine.Rendering.Volume flightVolume;
        UnityEngine.Rendering.VolumeProfile flightProfile;
        static readonly int AtmosphericPass = Shader.PropertyToID("_AtmoEnabled");
        bool spaceHold;
        float oldAir;
        void SpacePass()
        {
            // The fullscreen horizon reads the land depth, even behind the orbital quad.
            // Suppress it only during space flight. Hand it back behind opaque cloud.
            if (planet && !released && now < 3.71f)
            {
                if (!spaceHold) { oldAir=Shader.GetGlobalFloat(AtmosphericPass); spaceHold=true; }
                Shader.SetGlobalFloat(AtmosphericPass,0f);
            }
            else RestoreAir();
        }
        void RestoreAir()
        {
            if (!spaceHold) return;
            spaceHold=false;
            Shader.SetGlobalFloat(AtmosphericPass,oldAir);
        }
        void FlightExposure()
        {
            // The engine motion-vector pass was doubling the silhouette in the tracking shot.
            flightProfile=ScriptableObject.CreateInstance<UnityEngine.Rendering.VolumeProfile>();
            flightProfile.hideFlags=HideFlags.DontSave;
            var blur=flightProfile.Add<UnityEngine.Rendering.Universal.MotionBlur>(false);
            blur.intensity.Override(0f);
            flightVolume=gameObject.AddComponent<UnityEngine.Rendering.Volume>();
            flightVolume.isGlobal=true;
            flightVolume.priority=990f;
            flightVolume.sharedProfile=flightProfile;
        }
        Camera lens;
        Material planet, cloudLayer;
        MeshRenderer cloudRenderer;
        AudioSource approach, arrivalScore, landing, hatch;
        float nextMask;
        bool swapped;
        static readonly int Travel = Shader.PropertyToID("_Travel");

        internal void BuildArrival(ZGame g, RtsCamera rig, bool basalt=false)
        {
            game = g;
            onBasalt=basalt; approachTeam=basalt?g.player:Team.Blue;
            var live = game.World.PlayableShuttle;
            bool exists = live != null && !live.Destroyed && live.Owner == approachTeam;
            pad = exists ? game.CenterWorldSmooth(live) : !basalt ? new Vector3(47f, 0f, -29f) :
                approachTeam==Team.Blue ? new Vector3(36.8f,0,-111.1f) : new Vector3(118f,0,-115f);
            pad.y = Ground(pad);
            heading = exists ? Mathf.DeltaAngle(0f, live.ShuttleHeadingDeg + 90f) : 180f;
            BuildShip(approachTeam);
            FitFilmJets();
            FlightExposure();
            approach = Source(Sfx+"oz_01_approach",1f);
            arrivalScore = Source(basalt && approachTeam==Team.Blue ?
                "OpenZ/Audio/Music/M7_battle_volcano_Caldera_Charge" : "OpenZ/Audio/Music/oz_01_blue_score",1f);
            landing = Source(Shuttle+"shuttle_landing",1.14f);
            hatch = Source(Shuttle+"shuttle_door_open",1.12f);
            var view = GameObject.CreatePrimitive(PrimitiveType.Quad);
            view.name = basalt ? "Volcanic orbit" : "Desert orbit";
            view.GetComponent<Collider>().enabled = false;
            veil = view.transform; veil.SetParent(transform, false);
            var rd = view.GetComponent<Renderer>();
            planet = new Material(Need<Material>("OpenZ/Shaders/OzDescent01"));
            if (!planet.shader || !planet.shader.isSupported) throw new System.InvalidOperationException("Orbital shader unavailable");
            planet.SetTexture("_CloudMask", Need<Texture2D>("OpenZ/FX/OzCloudShadow"));
            if(basalt) MagmaWorld(planet);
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
            lens = rig.GetComponent<Camera>();
            shot = new ZodFlyover(rig, game);
            shot.BeginDescent();
            Arrival(0, 0, Radio + 10f);
        }

        void ReleaseOrbit()
        {
            EndBlueTour();
            RestoreAir();
            if (plumeSkin) Destroy(plumeSkin);
            if (flightVolume) { flightVolume.enabled=false; flightVolume.sharedProfile=null; }
            if (flightProfile)
            {
                foreach (var comp in flightProfile.components) if(comp) Destroy(comp);
                flightProfile.components.Clear();
                Destroy(flightProfile);
            }
            if (planet) Destroy(planet);
            if (cloudLayer) Destroy(cloudLayer);
        }

        const float Join = 3.78f, ThroughClouds = 4.38f;
        const float OrbitSpeed = 40.2f;
        static readonly int PlanetView = Shader.PropertyToID("_PlanetView");
        Light blueFill, sunsetEdge;

        Light FlightLight(string label, Color tint)
        {
            var light = new GameObject(label).AddComponent<Light>();
            light.transform.SetParent(transform, false);
            light.type = LightType.Point;
            light.color = tint;
            light.range = 11f;
            light.intensity = 0f;
            light.shadows = LightShadows.None;
            return light;
        }

        // Join the existing approach at its exact height, track and speed. A constant
        // horizontal turn, winding back from that tangent, carries the hull from a
        // three-quarter front view through broadside to a rear chase without a cut.
        Vector3 BluePath(float t)
        {
            if (t >= Join) return Approach(t);
            var p = Approach(Join);
            var v = onBasalt ? Quaternion.Euler(0,heading,0)*new Vector3(-8.6f,-20.97f,19.4f) : EntrySpeed;
            float w = OrbitSpeed * Mathf.Deg2Rad;
            float a = Mathf.Atan2(v.x, v.z), b = a + w * (Join - t);
            float r = new Vector2(v.x, v.z).magnitude / w;
            float dh = v.y * (t - Join) * (1f - .107f * (Join - t));
            return p + new Vector3(r * (Mathf.Cos(b) - Mathf.Cos(a)), dh, r * (Mathf.Sin(a) - Mathf.Sin(b)));
        }

        void OrbitCamera(float t)
        {
            // Lens-space projection of an inclined orbit. The ship is the actual
            // blue kit, in front of the ray/sphere pass. Only the sky is procedural.
            float capture = Ease(2.46f, 4.18f, t);
            float follow = Ease(.68f, 2.85f, t);
            float theta = (-106f + 55f * t) * Mathf.Deg2Rad;
            float sn = Mathf.Sin(theta), cs = Mathf.Cos(theta);
            float distance = 31.5f - 10.6f * cs;
            float planetX = .16f - .57f * follow - .26f * Ease(2.6f, 3.58f, t);
            float planetY = -.084f - .4f * Ease(1.13f, 2.63f, t) - .56f * Ease(2.27f, 3.44f, t)
                              + .85f * Ease(3.24f, 4.14f, t);
            float scale = Mathf.Min(1f, lens.aspect / 1.69f);
            float x = (planetX + 1.01f * sn * 31.5f / distance) * scale;
            float y = -.068f + .258f * cs * 31.5f / distance - .055f * sn - .20f * follow;
            float dive = U(2.45f, 4.92f, t);
            float fov = Mathf.Lerp(39f - 2f * follow, 39f + 5f * dive, capture);
            float half = Mathf.Tan(fov * .5f * Mathf.Deg2Rad);

            var p = ship.position;
            var center = p + ship.up * 2.44f;
            var bearing = onBasalt ? Quaternion.Euler(0,heading,0) : Quaternion.identity;
            var diveEye = p + bearing * Vector3.Lerp(new Vector3(7, 37, -14), new Vector3(4, 8, -14), Ease(2.3f, 4.92f, t));
            var diveLook = p + bearing * new Vector3(-1, -2, 3) - diveEye;
            var diveRotation = Quaternion.LookRotation(diveLook, Vector3.up);
            var rotation = Quaternion.Slerp(bearing * Quaternion.Euler(8f + 8f * follow, -4f + 9f * follow, 0), diveRotation, capture);
            var lever = Vector3.Lerp(new Vector3(x * half, y * half, 1f) * distance,
                                    Quaternion.Inverse(diveRotation) * (center - diveEye), capture);
            float roll = Mathf.Lerp(-3.2f + 6.4f * follow, -8f + 11f * dive, capture);
            if(onBasalt) GateTrack(t,roll,half,ref rotation,ref lever);
            var eye = center - rotation * lever;
            var look = eye + rotation * Vector3.forward * Mathf.Lerp(distance, diveLook.magnitude, capture);
            shot.HolidayPose(t < 2.58f ? "shuttle_orbit" : "orbital_dive", eye, look, fov, roll, 0);

            if (t < ThroughClouds)
            {
                var cam = lens.transform;
                float descent = Ease(2.22f, 3.96f, t);
                float z = Mathf.Max(1.014f, 3.91f - .22f * t - 2.025f * descent);
                float alpha = 1f - Ease(3.60f, ThroughClouds, t);
                // Depth-test behind the whole hull and both jets. The world becomes
                // visible through the cloud layer, never through the ship itself.
                veil.SetPositionAndRotation(eye + cam.forward * (lever.z + 8.8f), cam.rotation);
                var globe = new Vector4(planetX * scale, planetY, z, half);
                var pass = new Vector4(t, lens.aspect, OzMotion.Reduced ? 0f : roll * Mathf.Deg2Rad, alpha);
                planet.SetVector(PlanetView, globe);
                planet.SetVector(Travel, pass);
                cloudRenderer.enabled=t>3.23f;
                if (cloudRenderer.enabled)
                {
                    // Use the identical limb and projection for the density volume
                    // as for the rotating planet, including the red pre-roll.
                    cloudLayer.SetVector(PlanetView,globe);
                    cloudLayer.SetVector(Travel,pass);
                }
                blueFill.transform.position = center + rotation * new Vector3(-3.7f, 4.5f, -4.4f);
                sunsetEdge.transform.position = center + rotation * new Vector3(4.5f, 3.5f, 3.7f);
                blueFill.intensity = 22f * alpha;
                sunsetEdge.intensity = 27f * alpha;
            }
            else if (veil.gameObject.activeSelf)
            {
                veil.gameObject.SetActive(false);
                blueFill.enabled = sunsetEdge.enabled = false;
            }
        }

        // Keep the original orbital tangent while crossing high over the central canyon.
        static readonly Vector3 Entry = new Vector3(78.59862f, 35.10177f, -68.78813f);
        static readonly Vector3 EntrySpeed = new Vector3(-7.16598f, -11.09653f, 19.64941f);

        Vector3 Approach(float t)
        {
            if(onBasalt) return GatePath(t);
            var b = new Vector3(72f, 18f, -32f);
            var vb = new Vector3(-17f, -10f, 25f);
            if (t <= 4.92f) return Arc(t, Join, 4.92f, Entry, b, EntrySpeed, vb);
            // The final track bends around the north end of the fort. Its transverse
            // offset decays cubically and reaches zero with zero lateral acceleration.
            var align = Quaternion.Euler(0f, heading, 0f);
            var c = pad + align * new Vector3(-5.8f, 8f, -11.5f);
            var vc = align * new Vector3(13.59375f, -6.8f, 11f);
            if (t <= 6.30f) return Arc(t, 4.92f, 6.30f, b, c, vb, vc);
            return Arc(t, 6.30f, Contact, c, pad, vc, Vector3.down * 2.35f);
        }

        void BlueFlight(float dt)
        {
            Vector3 p = BluePath(now);
            velocity = (BluePath(now + .01f) - BluePath(now - .01f)) * 50f;
            float brake = Ease(4.44f, 6.93f, now);
            // Use the physical track, never a 180 degree blend against forward motion.
            float yaw = Mathf.Atan2(velocity.x, velocity.z) * Mathf.Rad2Deg;
            yaw = Mathf.LerpAngle(yaw, heading, Ease(7.43f, Contact, now));
            float flare = Ease(5.83f, 6.89f, now);
            float pitch = (17f - 10f * Ease(3.43f, 5.17f, now) - 15f * flare) * (1f - Ease(6.89f, Contact, now));
            float roll = -7f * (1f - Ease(3.78f, 4.55f, now))
                         + 23f * Ease(4.22f, 5.84f, now) * (1f - Ease(5.99f, 7.30f, now));
            if (now < Join)
            {
                float level = Ease(2.22f, Join, now);
                pitch = Mathf.Lerp(-7.5f + 12.5f * Ease(.18f, 2.55f, now), pitch, level);
                roll = Mathf.Lerp(10f + 17f * Mathf.Sin(Mathf.PI * U(0, Join, now)) - 17f * Ease(.1f, 1.01f, now) * (1f - Ease(1.48f, 2.45f, now)), roll, level);
            }
            // Drive the real hydraulic rig. Extend the landing struts in the air and
            // let the hull settle on planted feet after contact without a Y step.
            float fold = 1f - U(5.37f, 6.63f, now);
            float j = Mathf.Max(0f, now - Contact);
            float stroke = now < Contact ? .25f * Ease(5.37f, 6.63f, now) :
                .25f * Mathf.Exp(-8.5f*j) * Mathf.Cos(12f*j) * (1f - Ease(.32f,.48f,j));
            p.y += stroke;
            if (now >= Contact) { yaw = heading; pitch = roll = 0f; }
            ship.SetPositionAndRotation(p, Quaternion.Euler(pitch, yaw, roll));
            float tilt = 74f * (1f - Ease(2.84f, 5.82f, now));
            float power = (.84f + .16f * Ease(3.82f, 6.1f, now)) * (1f - Ease(Contact-.09f, Contact+.34f, now));
            PoseFilmJets(now, fold, stroke, tilt, power);
            // Carry some of the sky and sand back into the hull as it passes into fort shade.
            if (now >= 4.92f)
            {
                float k = Ease(4.92f, 5.48f, now) * (1f - Ease(8.68f, Radio, now));
                blueFill.enabled = sunsetEdge.enabled = k > .001f;
                blueFill.transform.position = p + new Vector3(-3.9f, 5.55f, -2.7f);
                sunsetEdge.transform.position = p + new Vector3(1.6f, 4.8f, 3.6f);
                blueFill.intensity = 14.5f * k;
                sunsetEdge.intensity = 15f * k;
            }
            // Downwash reaches the sand before the four pads do. Carry the grains outward
            // from each moving outlet, leaving the planted feet and the ramp in view.
            if (now > Contact - .78f && now < Contact + .28f && now - lastPuff >= .066f)
            {
                lastPuff = now;
                float drive = Ease(Contact-.78f, Contact-.13f, now) * (1f - Ease(Contact, Contact+.28f, now));
                var sand = Color.Lerp(OpenZFxCatalog.M12Dust.color, new Color(.93f, .66f, .38f), .46f);
                for (int i = -1; i <= 1; i += 2)
                {
                    Vector3 side = ship.right * i;
                    var q = p + side * 2.36f;
                    q.y = Ground(q) + .10f;
                    if (OpenZFxPlayer.I) OpenZFxPlayer.I.Dust(q, .27f + .86f * drive);
                    if (DustTrails.Active && drive > .03f)
                    {
                        for (int n = 0; n < 3; ++n)
                        {
                            float a = now * 19f + i * 2.71f + n * 2.0944f;
                            Vector3 spray = side * (.88f + .52f*Mathf.Cos(a)) + ship.forward * Mathf.Sin(a);
                            Vector3 wind = spray * (2.05f + 2.3f * drive) - ship.forward * .9f + Vector3.up * (.52f + .18f*n);
                            DustTrails.I.Emit(q + spray * .26f, wind, .52f + .16f*n, .76f + .09f*n, .66f * drive, sand);
                        }
                    }
                }
            }
            if (Crossed(Contact) && DustTrails.Active)
            {
                var sand = Color.Lerp(OpenZFxCatalog.M12Dust.color, new Color(.94f, .73f, .48f), .31f);
                for (int k = 0; k < 30; ++k)
                {
                    float a = k * 2.399963f;
                    Vector3 radial = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                    Vector3 at = pad + radial * (1.66f + (k%4)*.26f);
                    at.y = Ground(at) + .10f;
                    DustTrails.I.Emit(at, radial * (3.15f + .57f*(k%6)) + Vector3.up*(.45f + .24f*(k%5)),
                        .54f + .08f*(k%3), .86f + .07f*(k%5), .70f, sand);
                }
            }
            if (Crossed(Contact-.27f)) { landing.volume = WorldBus * .31f; landing.Play(); }
            if (Crossed(OpenRamp)) { hatch.volume = WorldBus * .11f; hatch.Play(); }
            if (now >= OpenRamp) ramp.BriefingRamp(Ease(OpenRamp, OpenRamp + .82f, now));
        }

        internal void Arrival(float t, float dt, float total)
        {
            last = now;
            now = t;
            if (approach) approach.volume = WorldBus*.88f;
            float baseMusic = FlightScoreGain;
            if (arrivalScore) arrivalScore.volume = Mathf.Clamp01(baseMusic *
                (onBasalt && approachTeam==Team.Blue ? GateScore(t,total) : Mathf.Lerp(.70f,.60f,Ease(7.85f,8.52f,t))));
            if (last <= 0f && t > 0f)
            {
                if (arrivalScore) arrivalScore.Play();
                if (approach) approach.Play();
            }
            if (now < Radio && now >= nextMask)
            {
                nextMask = now + .4f;
                var live = game.World.PlayableShuttle;
                if (live != null && live.Owner == approachTeam && game.Views.TryGetValue(live.Id, out var unit) && unit)
                    Hide(unit.transform);
            }
            if (flightVolume) flightVolume.weight=1f-Ease(7.5f,8.5f,t);
            if (t < Radio) BlueFlight(dt);
            else if (!swapped)
            {
                swapped = true;
                Reveal();
                ship.gameObject.SetActive(false);
            }
            if (t < 4.92f) OrbitCamera(t);
            else if(onBasalt && t<Radio) GateCamera(t);
            else if(onBasalt) GateSurvey(t,total);
            else if (t < Radio)
            {
                // A single tracking lens through gear extension, flare, contact and settle.
                Vector3 side = ship.position + Vector3.Lerp(new Vector3(-18f, 6.4f, 10.1f),
                    new Vector3(-17f, 2.8f, -9.5f), Ease(4.92f, 6.66f, t));
                Vector3 parked = pad + Vector3.Lerp(new Vector3(-15.84f, 4.9f, -8.7f),
                    new Vector3(-14.35f, 3.81f, 6.85f), Ease(6.7f, Radio, t));
                var eye = Vector3.Lerp(side, parked, Ease(5.98f, 7.21f, t));
                float a = Mathf.Max(t - Contact, 0f);
                float shudder = OzMotion.Reduced ? 0f : Mathf.Sin(a * 31f) * Mathf.Exp(-7.1f * a);
                eye += new Vector3(.053f, .218f, .036f) * shudder;
                var look = ship.position + Vector3.up * (2.35f + .17f * (1f - Ease(5.1f, 7.1f, t)));
                shot.HolidayPose(t < 6.66f ? "blue_braking_turn" : "blue_touchdown", eye, look,
                    38f + 2f * Ease(5.4f, Radio, t), 2.4f * (1f - Ease(4.92f, 6.66f, t)) + .61f * shudder, 0);
            }
            else BlueTour(t, total);
        }
    }
}

using UnityEngine;
using OpenZ.Sim;

namespace OpenZ
{
    public sealed partial class OzL01Film
    {
        Transform ship;
        ShuttleRearDoor ramp;
        OzShuttleJets jets;
        OzShuttleExhaust exhaust;
        Vector3 velocity;
        float lastPuff = -1f;

        void BuildShip(Team tint = Team.Red)
        {
            // Assemble cold, as in OzPlayableShuttle.SpawnView, with no simulation binding.
            var hold = new GameObject("Shuttle rig");
            hold.transform.SetParent(transform, false); hold.SetActive(false);
            var go = Instantiate(Need<GameObject>(OzPlayableShuttle.UnitPrefabPath), hold.transform);
            ship = go.transform;
            ship.SetPositionAndRotation(pad, Quaternion.Euler(0, heading, 0));
            var decoration = go.GetComponent<L16Shuttle>();
            if (decoration)
            {
                foreach (var piece in decoration.pieces)
                    if (piece) foreach (var r in piece.GetComponentsInChildren<Renderer>(true)) r.enabled = false;
                if (decoration.wreck) decoration.wreck.gameObject.SetActive(false);
                DestroyImmediate(decoration);
            }
            var detail = go.GetComponent<DetailProp>();
            if (detail) DestroyImmediate(detail);
            foreach (var c in go.GetComponentsInChildren<Collider>(true)) c.enabled = false;
            var shell = go.AddComponent<UnitView>(); shell.enabled = false;
            ramp = go.AddComponent<ShuttleRearDoor>();
            if (!ramp.FitForBriefing(shell)) throw new System.InvalidOperationException("L01 ramp kit did not fit");
            Destroy(shell);
            var paint = go.GetComponent<TeamPaint>(); if (paint) paint.Team = tint;
            var lamps = go.GetComponent<OzShuttleLights>(); if (lamps) lamps.SetTeam(TeamColors.Shown(tint));
            var lights = new Light[2];
            for (int i = 0; i < 2; i++)
            {
                var socket = new GameObject("Engine glow");
                socket.transform.SetParent(ship, false);
                lights[i] = socket.AddComponent<Light>(); lights[i].type = LightType.Point;
            }
            exhaust = go.GetComponent<OzShuttleExhaust>(); if (exhaust) exhaust.enabled = false;
            hold.SetActive(true);
            jets = new OzShuttleJets(ship, ramp, lights); jets.TakeOff();
            if (tint == Team.Red) FitFilmJets();
        }

        // Shared position and velocity at the join between approach sections.
        static Vector3 Arc(float t, float a, float b, Vector3 start, Vector3 end, Vector3 va, Vector3 vb)
        {
            float u = U(a, b, t), v = 1f - u;
            return start * (v * v * (1f + 2f * u)) + end * (u * u * (1f + 2f * v)) +
                   (va * v - vb * u) * ((b - a) * u * v);
        }

        // Local retime only. The ridge cut, contact, stop and the briefing clock stay fixed.
        // Rate eases from 1 through a short rush to .32 at impact, then recovers on the skid.
        static float FlightTime(float t)
        {
            float weight = t < Impact ? Ease(4.80f, Impact, t) : 1f - Ease(Impact, Stop, t);
            return t + (Impact - t) * (0.68f * weight);
        }

        // All final approach points are relative to the actual pad and landing direction.
        // MK_Front is local +Z, MK_Foot is -Z. Come around the western lip of the basin
        // and straighten out south of the pad so the shuttle coasts forward into its mark.
        Vector3 Course(float t)
        {
            if (t < 0f) return RedFlightPath(t);
            var a = RedCanyonGate;
            var b = new Vector3(29f, 18f, -111f);
            var vb = new Vector3(-5f, -4f, -34f);
            if (t <= 2.64f) return Arc(t, 0f, 2.64f, a, b, RedCanyonSpeed, vb);
            var align = Quaternion.Euler(0f, heading, 0f);
            var c = new Vector3(-24f, 12.4f, -18f);
            var vc = new Vector3(25f, -3f, -1f);
            if (t <= 4.65f) return Arc(t, 2.64f, 4.65f, b, pad + align * c, vb, align * vc);
            var d = Vector3.back * 8.5f;
            if (t < Impact)
            {
                var vd = new Vector3(0f, -8f, 17f / (Stop - Impact));
                var q = Arc(t, 4.65f, Impact, c, d, vc, vd);
                // Leave the turn with zero lateral speed AND acceleration. No yaw snap.
                float u = U(4.65f, Impact, t), v = 1f - u;
                q.x = c.x * v * v * v * (1f + (3f + vc.x * (Impact - 4.65f) / c.x) * u);
                return pad + align * q;
            }
            float e = t - Impact;
            float w = 1f - U(Impact, Stop, t);
            Vector3 p = pad + align * (d * (w * w));
            float hop = e < 0.70f ? e * (0.70f - e) : Mathf.Max(0f, (e - 0.70f) * (1.03f - e));
            p.y = Ground(p) + 4.905f * hop;
            return p;
        }

        void Flight(float dt)
        {
            if (hasRedOrbit) ReleaseRedOrbit();
            if (last >= Stop + 1.4f) return;
            float t = FlightTime(now);
            if (flightVolume) flightVolume.weight = 1f - Ease(7.6f, Stop, now);
            Vector3 p = Course(t);
            velocity = (Course(FlightTime(now + 0.01f)) - Course(FlightTime(now - 0.01f))) * 50f;
            // Do not blend signed degrees through a wrap. Follow the actual tangent.
            float yaw = t < Impact ? Mathf.Atan2(velocity.x, velocity.z) * Mathf.Rad2Deg : heading;
            float flare = Ease(5.04f, 5.94f, t);
            float level = 1f - Ease(5.94f, Impact, t);
            float pitch = (8f - 3.2f * Ease(1.55f, 2.75f, t) - 10.6f * flare) * level;
            float roll = (-6f * (1f - Ease(0.35f, 1.8f, t)) + 11f * Ease(1.1f, 2.9f, t)
                + 6f * Ease(3.2f, 4.5f, t)) * (1f - Ease(5.25f, 6.17f, t));
            // Cushion the first rebound with a little nose lift. Feet level at each contact.
            float j = t - Impact;
            if (j > 0f && j < 0.70f)
            {
                float lift = Mathf.Sin(j * (Mathf.PI / 0.70f));
                pitch -= 4.6f * lift;
                roll += 2.7f * lift * Mathf.Cos(j * (Mathf.PI / 0.70f));
            }
            ship.SetPositionAndRotation(p, Quaternion.Euler(pitch, yaw, roll));
            PoseFilmJets(t, 1f-U(4.65f,5.75f,t), 0f, 60f*(1f-Ease(2.84f,5.57f,t)), 1f-Ease(Impact-.09f, Impact+.34f,t));
            if (t > 5.91f && t < Stop && t - lastPuff > 0.084f)
            {
                lastPuff = t;
                float scale = Mathf.Lerp(1.05f, 0.26f, U(Impact, Stop, t));
                for (int i = -1; i <= 1; i += 2)
                {
                    var q = p + ship.right * i * 1.9f;
                    q.y = Ground(q) + 0.07f;
                    if (OpenZFxPlayer.I) OpenZFxPlayer.I.Dust(q, scale);
                }
            }
        }

        readonly Transform[] cans = new Transform[3];
        readonly Vector3[] canStart = new Vector3[3], canVelocity = new Vector3[3];

        void BuildCans()
        {
            var kit = AnticKit.Get();
            if (!kit || !kit.can || !kit.canMat) throw new System.InvalidOperationException("Missing Rocket Fuel kit");
            for (int i = 0; i < cans.Length; i++)
            {
                Transform can = cans[i] = AnticFx.Make(kit.can, "Rocket Fuel " + i, kit.canMat);
                can.SetParent(transform, true);
                var mesh = can.GetComponentInChildren<MeshFilter>(true);
                if (mesh && mesh.sharedMesh)
                {
                    Vector3 size = Vector3.Scale(mesh.sharedMesh.bounds.size, mesh.transform.lossyScale);
                    float h = Mathf.Max(Mathf.Abs(size.x), Mathf.Max(Mathf.Abs(size.y), Mathf.Abs(size.z)));
                    if (h > 0.001f) can.localScale *= 0.225f / h;
                }
                can.gameObject.SetActive(false);
            }
        }

        void Chase(float t, out Vector3 eye, out Vector3 look)
        {
            float u = U(0f, 2.64f, t);
            Vector3 p = Course(t), d = Course(t + 0.01f) - Course(t - 0.01f); d.y = 0;
            d.Normalize();
            eye = p - d * (17f - 3.8f * u) + Vector3.Cross(Vector3.up, d) * Mathf.Lerp(-3f, 2f, u) + Vector3.up * 7.5f;
            look = p + d * 7f + Vector3.up * 1.4f;
        }

        // Three stragglers from GoodHoliday's orbit. Solve each arc in world space once,
        // with a different near miss and angular velocity. No collider or gameplay pickup.
        void FollowCans()
        {
            if (last > 2.64f) return;
            for (int i = 0; i < cans.Length; i++)
            {
                float release = 0.32f + i * 0.44f;
                float age = now - release;
                if (age < 0f) continue;
                var can = cans[i];
                float pass = 0.62f + i * 0.05f;
                if (age > pass + 0.25f || now >= 2.64f)
                {
                    if (can.gameObject.activeSelf) can.gameObject.SetActive(false);
                    continue;
                }
                if (!can.gameObject.activeSelf)
                {
                    can.gameObject.SetActive(true);
                    Chase(release + pass, out var eye, out var look);
                    float side = i == 1 ? -1f : 1f;
                    var aim = eye + Quaternion.LookRotation(look - eye) * new Vector3(side * (2.35f + i * .12f), i == 0 ? .43f : -.42f, 4.01f);
                    canStart[i] = Course(release) + ship.right * side * 0.96f - ship.forward * 3.6f + Vector3.up * 2.24f;
                    canVelocity[i] = (aim - canStart[i]) / pass + Vector3.up * (4.905f * pass);
                }
                var pos = canStart[i] + canVelocity[i] * age + Vector3.down * (4.905f * age * age);
                can.SetPositionAndRotation(pos, Quaternion.Euler(age * (310f + i * 55f), i * 84f + 245f * age, age * 195f));
            }
        }

        void FrameShot()
        {
            Vector3 p = ship.position;
            if (now < 2.10f)
            {
                float u = U(0f, 2.64f, now);
                Chase(now, out var eye, out var aim);
                shot.HolidayPose("inbound", eye, aim, 53f, -4f * Mathf.Sin(u * Mathf.PI), 0);
            }
            else if (now < 4.80f)
            {
                // Pick up Chase at the same position, bank, speed and lens. Open
                // the trailing angle to keep the fort left of the shuttle, with
                // the rising sun between them. The real ship never leaves frame.
                float swing = Ease(2.10f,3.54f,now);
                float settle = Ease(3.55f,4.87f,now);
                float tail = 1f - U(2.42f,2.86f,now);
                float u = now <= 2.42f ? now/2.64f : 1f - (.22f/2.64f)*tail*tail;
                float span = Mathf.Lerp(.01f,.14f,Ease(2.10f,2.50f,now));
                var along = Course(now+span) - Course(now-span);
                along.y = 0f;
                var forward = Quaternion.Euler(0,-16f*swing+12f*settle,0) * along.normalized;
                var right = Vector3.Cross(Vector3.up,forward);
                var eye = p - forward*(17f-3.8f*u+6.6f*swing)
                            + right*(-3f+5f*u-2f*swing) + Vector3.up*(7.5f+1.6f*swing+.75f*settle);
                var aim = p + forward*(7f-3f*swing) + right*(-6.15f*swing+2.25f*settle)
                            + Vector3.up*(1.4f+2.85f*swing-2.95f*settle);
                float roll = -4f*Mathf.Sin(u*Mathf.PI) + 1.8f*swing - 3.5f*settle;
                shot.HolidayPose(now < 2.64f ? "inbound" : "over_the_ridge",eye,aim,53f+3f*swing-settle,roll,0f);
            }
            else if (now < Door)
            {
                float clock = FlightTime(now);
                float slide = U(4.80f, Door, clock);
                // Truck down the runway. Keep watching the nose as the gear hits twice.
                var eye = pad + Vector3.Lerp(new Vector3(15.8f, 6.7f, 4.5f), new Vector3(14.1f, 2.45f, -6.8f), slide);
                float shock = Jolts(Impact, 1f) + Jolts(7.36f,.42f) + Jolts(7.61f,.20f);
                eye += new Vector3(.14f*shock, .41f*shock, -.24f*shock);
                var center = p + Vector3.up * (2.18f - .16f*shock) + ship.forward*.58f;
                shot.HolidayPose("sand_skid", eye, center, Mathf.Lerp(37, 45, slide), 1.65f*shock, 0);
            }
            else if (now < 11.56f)
            {
                float u = U(Door, 12.23f, now);
                var eye = pad + Vector3.Lerp(new Vector3(2.62f,1.76f,-11.32f),new Vector3(7.93f,2.62f,-8.60f),u);
                var center = pad + Vector3.Lerp(new Vector3(0,1.99f,-2.66f),new Vector3(-.08f,1.32f,-4.46f),Ease(9.87f,11.73f,now));
                shot.HolidayPose("ramp",eye,center,33.2f+.8f*u,0,0);
            }
            else if (now < Lounge)
            {
                float u = U(11.56f, Lounge, now);
                var eye = pad + Vector3.Lerp(new Vector3(2.12f,1.77f,-11.66f),new Vector3(.08f,1.76f,-11.53f),u);
                var center = pad + Vector3.Lerp(new Vector3(0,1.55f,-4.35f),new Vector3(-.07f,1.43f,-5.63f),Ease(11.56f,13.50f,now));
                shot.HolidayPose("jet_lag",eye,center,31.8f - u*2.7f,0,0);
            }
            else if (now < 16.13f)
            {
                // Establish the two chairs from can height, toward the sunset.
                float u = U(Lounge, 16.13f, now);
                var eye = chairs + Vector3.Lerp(new Vector3(-1.40f,1.39f,-4.95f),new Vector3(-.84f,1.33f,-4.69f),u);
                shot.HolidayPose("rocket_fuel",eye,chairs + new Vector3(-.12f,1.05f,-.21f),28.4f,0,0);
            }
            else if (now < 19.27f)
            {
                float u = U(16.13f,19.27f,now);
                var eye = chairs + Vector3.Lerp(new Vector3(1.03f,1.43f,-3.48f),new Vector3(.76f,1.36f,-3.26f),u);
                var subject = chairs + new Vector3(-.95f,1.19f,-.30f);
                shot.HolidayPose("alan_question",eye,subject,24.8f - 1.8f*u,0,0);
            }
            else if (now < Signal)
            {
                float u = U(19.27f,Signal,now);
                var eye = chairs + Vector3.Lerp(new Vector3(-1.25f,1.60f,-3.55f),new Vector3(-.83f,1.53f,-3.25f),u);
                shot.HolidayPose("hazy",eye,chairs+new Vector3(1.11f,1.10f,-.05f),22.2f - .85f*u,0,0);
            }
            else if (Clock < ReverseAt)
            {
                DirectCampReveal();
            }
            else if (now < 22.835f)
            {
                // Cut past the other chair into Alan's startled look back.
                float u = Ease(.57f,ReplyDelay-.18f,CampExtra);
                var eye = chairs + Vector3.Lerp(new Vector3(.54f,1.54f,.80f),new Vector3(.46f,1.53f,.62f),u);
                var target = chairs + Vector3.Lerp(new Vector3(-1.06f,1.66f,-.09f),new Vector3(-1.07f,1.69f,-.09f),u);
                shot.HolidayPose("general_sir",eye,target,46f-1.6f*u,0,0);
            }
            else if (now < Order-.06f)
            {
                // Let the grumble play on the General. Truck in from below his
                // eyeline, leaving room above the brim and on his prop side.
                float u = Ease(22.84f,Order,now);
                var eye = chairs + Vector3.Lerp(new Vector3(-.66f,1.39f,-3.2f),new Vector3(-.41f,1.47f,-2.61f),u);
                shot.HolidayPose("in_gear",eye,chairs + new Vector3(-.09f,1.96f+.09f*u,1.27f),25.6f-2.0f*u,0,0);
            }
            else if (now < PullBack)
            {
                float u = U(Order,PullBack,now);
                var eye = chairs + Vector3.Lerp(new Vector3(-.12f,1.22f,-5.51f),new Vector3(-.67f,1.40f,-6.24f),u);
                shot.HolidayPose("orders",eye,chairs + new Vector3(0,1.39f,.27f),28.6f,0,0);
            }
            else
            {
                // A hard cut on the last order. Return the real squads, closed hatch and beach
                // furniture on the same frame, then crane out to the untouched strategy view.
                float u = Ease(PullBack,Duration-.12f,now);
                Vector3 center = pad + new Vector3(-7f,1.5f,1.4f);
                shot.HolidayPose("command",center + new Vector3(4.4f,19.5f,-18f),center,44f,0,u);
            }
        }

        float Jolts(float at, float magnitude)
        {
            if (OzMotion.Reduced || now < at) return 0f;
            float t = now - at + (at == Burst ? CampExtra : 0f);
            return magnitude * Mathf.Exp(-6.3f*t) * (.8f*Mathf.Sin(34f*t) + .42f*Mathf.Sin(57f*t));
        }
    }
}

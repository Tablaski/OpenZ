// OpenZ (GPL-3.0). The fork pivots on the raked headstock. Roll is local to
// each hub and never rotates the fender, handlebars, lamp or grip targets.
using UnityEngine;

namespace OpenZ
{
    public sealed partial class OzGeneralBikeView
    {
        public Transform SteeringHead { get; private set; }
        public float SteeringDegrees { get; private set; }

        // Axial direction of the column in the imported mesh, 31 degrees from vertical.
        static readonly Vector3 ColumnAxis = new Vector3(0f, .8571673f, -.5150381f);
        Vector3 frontRest, rearRest, columnOrigin;

        void BindSteering(GameObject art)
        {
            SteeringHead = art.transform.Find("SteeringHead");
            frontRest = Frame.InverseTransformPoint(WheelFront.position);
            rearRest = Frame.InverseTransformPoint(WheelRear.position);
            columnOrigin = SteeringHead ? Frame.InverseTransformPoint(SteeringHead.position) : frontRest;
        }

        float displayYawRate;
        // The rear damper and the raked fork transfer load in opposite directions.
        // Keep this entirely visual. A route change must never curve a move order.
        float wheelSpeed, sprungSpeed, cornerSpeed, transfer, transferRate;
        float ForkTravel => transfer < 0f ? -.072f * transfer : -.032f * transfer;
        float RearTravel => transfer > 0f ? .037f * transfer : .017f * transfer;
        const float MaxLean = 12f;
        void ResetRide()
        {
            displayYawRate = steer = steeringBank = 0f;
            wheelSpeed = sprungSpeed = cornerSpeed = transfer = transferRate = 0f;
        }

        void Suspension(float drive, float travel, float dt)
        {
            // Drive ramps in sim time. Travel shuts off the load on a blocked
            // bike. The two time constants bridge quantised movement at high fps.
            float rolling = Mathf.Clamp01(travel * .35f + drive * .65f);
            int steps = Mathf.Clamp(Mathf.CeilToInt(dt * 120f), 1, 60);
            float h = dt / steps;
            float tire = 1f - Mathf.Exp(-h * 24f);
            float chassis = 1f - Mathf.Exp(-h * 4.6f);
            for (int i = 0; i < steps; i++)
            {
                wheelSpeed += (rolling - wheelSpeed) * tire;
                sprungSpeed += (wheelSpeed - sprungSpeed) * chassis;
                float change = wheelSpeed - sprungSpeed;
                float load = Mathf.Clamp(change * (change > 0f ? 3.65f : 2f), -1f, 1f);
                // Mild rebound, integrated in small steps even on fast forward.
                transferRate += ((load - transfer) * 484f - transferRate * 27.5f) * h;
                transfer = Mathf.Clamp(transfer + h * transferRate, -1.04f, 1.04f);
            }
            // Retain momentum through the first part of a pivot, then stand
            // the bike upright. A stationary turn of the bars carries no lean.
            cornerSpeed = Mathf.Max(wheelSpeed, cornerSpeed * Mathf.Exp(-dt * 3.8f));
        }

        // Follow each shortest arc as a moving target, not a series of
        // new stationary targets. Analytic critical damping keeps the
        // response consistent when two or four sim ticks arrive together.
        // Steer the fork first. Keep the centre on the exact path and let
        // the frame settle into the turn before supporting both tyres.
        void FollowBikeArc(float yaw, float advance, float ride, float step)
        {
            float ahead = Mathf.DeltaAngle(filteredHeading, yaw);
            float duration = Mathf.Max(.0005f, step);
            float input = advance / duration;
            // Faster angular catch-up when actually rolling. A stationary
            // pivot gets the full ease-in even if the engine is still loud.
            float omega = 20.6f + 9.4f * ride;
            float offset = advance - ahead + 2f * input / omega;
            float relativeRate = displayYawRate - input;
            float slope = relativeRate + omega * offset;
            float decay = Mathf.Exp(-omega * duration);
            float motion = ahead + (offset + duration * slope) * decay - 2f * input / omega;
            float velocity = input + (relativeRate - omega * duration * slope) * decay;
            // A new order can reverse a turn before it finishes. Neither
            // overshoot the new aim nor keep swinging the old way.
            float sign = Mathf.Sign(ahead);
            float left = Mathf.Abs(ahead) - Mathf.Clamp(sign * motion, 0f, Mathf.Abs(ahead));
            if (left < .003f) left = 0f;
            displayYawRate = left == 0f || sign * velocity < 0f ? 0f : velocity;
            filteredHeading = yaw - sign * left;

            float target = Mathf.Clamp(.00226f * input + .00170f * displayYawRate
                + .019f * sign * left, -1f, 1f);
            float follow = Mathf.Abs(target) > Mathf.Abs(steer) ? 18.5f : 16.4f;
            steer = Mathf.Lerp(steer, target, 1f - Mathf.Exp(-follow * duration));
            float curve = Mathf.Clamp((displayYawRate + 90f * steer) / 210f, -1f, 1f);
            float lean = curve * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.035f, .84f, cornerSpeed));
            steeringBank = Mathf.Lerp(steeringBank, lean, 1f - Mathf.Exp(-11.5f * duration));
        }

        // Two soft contact patches share one tiny quad and one project material.
        // They are children of the visible bike, never part of the parked props.
        static Mesh contactQuad;
        static Material contactMaterial;
        static MaterialPropertyBlock contactStyle;
        MeshRenderer frontTread, rearTread;

        void OnDisable() => ClearTreads();

        void ClearTreads()
        {
            if (frontTread && frontTread.enabled) frontTread.enabled = false;
            if (rearTread && rearTread.enabled) rearTread.enabled = false;
        }

        MeshRenderer MakeTread(string label)
        {
            var pad = new GameObject(label) { layer = Frame.gameObject.layer, hideFlags = HideFlags.DontSave };
            pad.transform.SetParent(transform, false);
            pad.AddComponent<MeshFilter>().sharedMesh = contactQuad;
            var draw = pad.AddComponent<MeshRenderer>();
            draw.enabled = false;
            draw.sharedMaterial = contactMaterial;
            draw.SetPropertyBlock(contactStyle);
            draw.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            draw.receiveShadows = false;
            draw.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            draw.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
            return draw;
        }

        bool TreadsVisible()
        {
            if (wreck || !view || !Frame || !body || !body.enabled || !body.isVisible ||
                body.forceRenderingOff || !body.gameObject.activeInHierarchy || OzFpsView.On) return false;
            var cam = Camera.main;
            if (!cam || !cam.isActiveAndEnabled || (cam.cullingMask & (1 << Frame.gameObject.layer)) == 0 ||
                (cam.transform.position - Frame.position).sqrMagnitude > 64f * 64f) return false;
            var p = cam.WorldToViewportPoint(Frame.position);
            return p.z > 0f && p.x >= -.2f && p.x <= 1.2f && p.y >= -.2f && p.y <= 1.2f;
        }

        void ShowTreads(Quaternion front, Quaternion rear, float radius)
        {
            var marks = TrackMarks.I;
            if (!TreadsVisible() || !marks || marks.Surface == null)
            {
                ClearTreads();
                return;
            }
            if (!contactMaterial)
            {
                contactMaterial = Resources.Load<Material>("OpenZ/FX/M_OzSoftGroundBlob");
                if (!contactMaterial) { ClearTreads(); return; }
            }
            if (!contactQuad)
            {
                contactQuad = new Mesh
                {
                    name = "General bike tread contact",
                    hideFlags = HideFlags.DontSaveInEditor | HideFlags.DontSaveInBuild,
                    vertices = new[] { new Vector3(-1,0,-1), new Vector3(-1,0,1), new Vector3(1,0,1), new Vector3(1,0,-1) },
                    uv = new[] { new Vector2(-1,-1), new Vector2(-1,1), new Vector2(1,1), new Vector2(1,-1) },
                    colors = new[] { Color.white, Color.white, Color.white, Color.white },
                    triangles = new[] { 0,1,2, 0,2,3 }
                };
                contactQuad.UploadMeshData(true);
                contactStyle = new MaterialPropertyBlock();
                contactStyle.SetColor("_Tint", new Color(.028f,.018f,.012f,1f));
                contactStyle.SetFloat("_Strength", .79f);
                contactStyle.SetFloat("_Scale", 1f);
                contactStyle.SetFloat("_Core", .07f);
            }
            if (!frontTread) frontTread = MakeTread("Front tyre contact");
            if (!rearTread) rearTread = MakeTread("Rear tyre contact");
            DrawTread(marks.Surface, frontTread, front * Vector3.forward, FrontContact, radius);
            DrawTread(marks.Surface, rearTread, rear * Vector3.forward, RearContact, radius);
        }

        static bool TreadHeight(TrackSurface surface, Vector3 p, bool deck, out float y)
        {
            if (!deck && surface.RenderY(p.x, p.z, out y))
            {
                y += CraterField.DentRender(p.x, p.z);
                return true;
            }
            return surface.Sample(p.x, p.z, out y, out bool onDeck) && onDeck == deck;
        }

        static bool TreadNormal(TrackSurface surface, Vector3 contact, float extent, out Vector3 normal)
        {
            normal = Vector3.up;
            if (!surface.Sample(contact.x, contact.z, out float y, out bool deck) || Mathf.Abs(contact.y - y) > .035f)
                return false;
            if (!deck && !OzUeDust.Here)
            {
                // A bridge is solid above the river. Reject exposed water alone.
                surface.Classes(contact.x, contact.z, out _, out float water, out _);
                if (water >= .48f) return false;
            }
            var x = Vector3.right * extent;
            var z = Vector3.forward * extent;
            if (!TreadHeight(surface, contact + x, deck, out float right) ||
                !TreadHeight(surface, contact - x, deck, out float left) ||
                !TreadHeight(surface, contact + z, deck, out float front) ||
                !TreadHeight(surface, contact - z, deck, out float back)) return false;
            float dx = right - left, dz = front - back;
            if (dx * dx + dz * dz > extent * extent ||
                Mathf.Abs(right + left - 2f*y) > .095f || Mathf.Abs(front + back - 2f*y) > .095f)
                return false;
            normal = new Vector3(-dx, 2f * extent, -dz).normalized;
            return true;
        }

        void DrawTread(TrackSurface surface, MeshRenderer draw, Vector3 forward, Vector3 contact, float radius)
        {
            if (!TreadNormal(surface, contact, .39f * radius, out var normal))
            {
                if (draw.enabled) draw.enabled = false;
                return;
            }
            var basis = Quaternion.LookRotation(Vector3.ProjectOnPlane(forward, normal), normal);
            float k = Mathf.Max(.0001f, transform.lossyScale.x);
            draw.transform.SetPositionAndRotation(contact + normal * .028f, basis);
            draw.transform.localScale = new Vector3(.66f * radius, 1f, 1.03f * radius) / k;
            if (!draw.enabled) draw.enabled = true;
        }

        void SteerAndGround(Vector3 centre, float yaw, float steeringDegrees, float bankDegrees)
        {
            SteeringDegrees = Mathf.Clamp(steeringDegrees, -32f, 32f);
            var turnPose = Quaternion.AngleAxis(SteeringDegrees, ColumnAxis);
            var spin = Quaternion.AngleAxis(RollDegrees, Vector3.right);
            // Old editor previews can still be open while the new prefab is baking.
            var fork = SteeringHead ? ColumnAxis * ForkTravel : Vector3.zero;
            var axle = Vector3.up * RearTravel;
            if (SteeringHead) SteeringHead.SetLocalPositionAndRotation(columnOrigin + fork, turnPose);
            WheelRear.localPosition = rearRest + axle;
            WheelFront.localRotation = (SteeringHead ? Quaternion.identity : turnPose) * spin * frontBasis;
            WheelRear.localRotation = spin * rearBasis;

            float k = Frame.lossyScale.x;
            if (k < .0001f) return;
            float radius = spinRadius * k;
            var middle = (frontRest + rearRest) * .5f;
            var front = (columnOrigin + fork + turnPose * (frontRest - columnOrigin) - middle) * k;
            var rear = (rearRest + axle - middle) * k;
            var heading = Quaternion.AngleAxis(yaw, Vector3.up);
            var bank = Quaternion.AngleAxis(bankDegrees, Vector3.forward);
            var span = bank * (front - rear);
            float length = Mathf.Max(.0001f, Mathf.Sqrt(span.y * span.y + span.z * span.z));
            float restPitch = Mathf.Atan2(span.y, span.z);
            var step = heading * Vector3.forward * (halfWheelbase * k);
            float rise = FloorAt(centre + step) - FloorAt(centre - step);
            // A turn moves the front hub a few centimetres off the centre line.
            // Solve pitch without yawing the frame towards this offset or sliding
            // the wheel off its axle. Only resample when the contact plane changes.
            for (int pass = 0; pass < 3; pass++)
            {
                float pitch = restPitch - Mathf.Asin(Mathf.Clamp(rise / length, -.999f, .999f));
                var pose = heading * Quaternion.AngleAxis(pitch * Mathf.Rad2Deg, Vector3.right) * bank;
                var a = pose * front;
                var b = pose * rear;
                float af = Support(centre + a, pose * turnPose, k, radius, out var ac, out var ao);
                float bf = Support(centre + b, pose, k, radius, out var bc, out var bo);
                rise = af - bf;
                if (pass < 2 && Mathf.Abs(rise - (a.y - b.y)) > .0005f) continue;

                centre.y = Mathf.Max(af - a.y, bf - b.y);
                Frame.SetPositionAndRotation(centre - pose * (middle * k), pose);
                FrontContact = ac;
                RearContact = bc;
                FrontGap = WheelFront.position.y + ao.y - ac.y;
                RearGap = WheelRear.position.y + bo.y - bc.y;
                ShowTreads(pose * turnPose, pose, radius);
                break;
            }
        }
    }
}

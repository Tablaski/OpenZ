// OpenZ (GPL-3.0). The desert field briefing is a set on the existing comms stage.
// No world actors, lights, audio listeners or cinematics survive the transmission.
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace OpenZ
{
    public sealed partial class ZodStage
    {
        RedDesertOrders redOrders;
        OzPoseRig orderZod;
        Transform orderSet;
        AudioSource orderVoice;
        Vector3 orderPosition, orderScale;
        Quaternion orderRotation;
        float orderChew, orderBob, orderGain, orderFocus, orderAperture, orderLens;
        bool orderFallback;
        // A shared stage also hosts the rest of the campaign. Keep every
        // lighting edit local to these two transmissions.
        struct SavedKey
        {
            readonly Light source;
            readonly Vector3 pos;
            readonly Quaternion orientation;
            readonly float watts, inner, outer;
            public SavedKey(Light target)
            {
                source = target;
                pos = target.transform.localPosition;
                orientation = target.transform.localRotation;
                watts = target.intensity;
                outer = target.spotAngle;
                inner = target.innerSpotAngle;
            }
            public void Restore()
            {
                if (!source) return;
                source.transform.SetLocalPositionAndRotation(pos, orientation);
                source.intensity = watts;
                if (source.type != LightType.Spot) return;
                source.spotAngle = outer;
                source.innerSpotAngle = inner;
            }
        }
        SavedKey oldKey34, oldFill34, oldBounce34, oldRim34, oldWall34;
        ColorAdjustments orderGrade;
        float oldStops34;
        // Victory reports reuse the HQ lights with no mission briefing active.
        void LightOrders(bool city)
        {
            oldKey34 = new SavedKey(key); oldFill34 = new SavedKey(fill);
            oldBounce34 = new SavedKey(bounce); oldRim34 = new SavedKey(rim);
            oldWall34 = city ? new SavedKey(wall) : default;
            if (city)
            {
                // Keep the fill on the crew, without a hotspot tangential to the hand.
                wall.transform.localPosition = new Vector3(-1.28f, .52f, -.96f);
                wall.intensity = 1.18f;
            }
            // Put a warm catch light under the General's brim; the cool return
            // faces Alan. Keep the hardware rim without lighting the background.
            var lampPos = new Vector3(.84f,2.38f,2.62f);
            key.transform.SetLocalPositionAndRotation(lampPos,
                Quaternion.LookRotation(new Vector3(-.25f,1.81f,0f)-lampPos));
            key.spotAngle = 65f;
            key.innerSpotAngle = 39f;
            key.intensity = 13.95f;
            fill.transform.localPosition = new Vector3(-1.28f,2.06f,2.04f);
            fill.intensity = 5.85f;
            bounce.intensity = 1.36f;
            rim.intensity = 13.5f;
            if (vol && vol.sharedProfile && vol.sharedProfile.TryGet(out orderGrade))
            {
                oldStops34 = orderGrade.postExposure.value;
                orderGrade.postExposure.value = oldStops34 + .58f;
            }
        }
        DepthOfFieldMode orderDof;
        float orderTalkLength, orderClaspLength, orderFoldLength;
        Quaternion fieldWristR, fieldWristL;
        int orderGesture;
        Transform[] orderMix;
        Quaternion[] orderFrom;
        Vector3[] orderPos;

        internal bool BeginRedOrders(RedDesertOrders o)
        {
            if (o == null || !model || !anim || !rig || !FrontReady || !alanB.anim || !alanB.head || !alanB.mouth ||
                !bradB.anim || !bradB.head || !bradB.spine || !bradB.mouth) return false;
            orderFoldLength = ClipLen(bradB, "ArmsCrossed");
            if (orderFoldLength <= 0f) return false;
            orderTalkLength = ClipLen(alanB, "Talk");
            orderClaspLength = ClipLen(alanB, "HandsClasped");
            ResetBoys();
            // The keyed bed supplies a planted pose; pose the upper body
            // over it, sampling our own clock even when the game is paused.
            anim.Update(0f);
            var body = new OzPoseRig(model);
            if (!body.Ok || !body.Spine || !body.Spine2) return false;
            fieldWristR = NaturalFieldFist(body.HandR, body.ForeArmR);
            fieldWristL = NaturalFieldFist(body.HandL, body.ForeArmL);
            orderZod = body;
            redOrders = o;
            orderGesture = 0;
            orderPosition = model.localPosition;
            orderScale = model.localScale;
            orderRotation = model.localRotation;
            model.localPosition = new Vector3(-.575f, 0f, -.11f);
            model.localRotation = Quaternion.Euler(0, 27f, 0);
            orderVoice = rig.voice;
            orderChew = rig.idleChew;
            orderBob = rig.headBob;
            orderGain = rig.jawGain;
            orderFallback = rig.liveFallback;
            rig.voice = null;
            rig.idleChew = 0f;
            rig.headBob = .54f;
            rig.jawGain = 1.49f;
            rig.liveFallback = false;
            Place(alanB, new Vector3(.713f, 0f, .026f));
            alanB.face = Quaternion.Euler(0, -50f, 0) * Vector3.forward;
            alanB.baseRot = Quaternion.LookRotation(-alanB.face, Vector3.up);
            alanB.t.localRotation = alanB.baseRot;
            alanB.t.localScale = Vector3.one * .834f;
            Cans(alanB, false);
            PlayAt(alanB, "HandsClasped", .4f, 0f);
            // Brad listens from a half pace behind Alan, clear of the map,
            // the front row's gestures and the hard light above the desk.
            Place(bradB, new Vector3(1.735f, 0f, -.467f));
            bradB.face = Quaternion.Euler(0, -36f, 0) * Vector3.forward;
            bradB.baseRot = Quaternion.LookRotation(-bradB.face, Vector3.up);
            bradB.t.localRotation = bradB.baseRot;
            bradB.t.localScale = Vector3.one * .717f;
            Cans(bradB, false);
            PlayAt(bradB, "ArmsCrossed", .39f, 0f);
            bradJaw = BradMouth01 = 0f;
            bradB.mouth.localRotation = bradB.mouthRest;
            orderMix = alanB.t.GetComponentsInChildren<Transform>(true);
            orderFrom = new Quaternion[orderMix.Length];
            orderPos = new Vector3[orderMix.Length];
            if (dof != null)
            {
                orderDof = dof.mode.value; orderFocus = dof.focusDistance.value;
                orderLens = dof.focalLength.value; orderAperture = dof.aperture.value;
                dof.mode.Override(DepthOfFieldMode.Bokeh);
                dof.focalLength.Override(54f);
                dof.aperture.Override(5.35f);
            }
            LightOrders(o.city);
            BuildFieldDesk();
            return true;
        }

        void RestoreOrderLights()
        {
            oldKey34.Restore(); oldFill34.Restore(); oldBounce34.Restore(); oldRim34.Restore(); oldWall34.Restore();
            if (orderGrade) orderGrade.postExposure.value = oldStops34;
            orderGrade = null;
        }

        void EndRedOrders()
        {
            if (redOrders == null) return;
            redOrders = null;
            RestoreOrderLights();
            if (boysSfx) boysSfx.Stop();
            if (orderSet) { orderSet.gameObject.SetActive(false); Destroy(orderSet.gameObject); }
            orderSet = null;
            orderZod?.ResetToRest();
            orderZod = null;
            if (model) { model.localPosition = orderPosition; model.localRotation = orderRotation; model.localScale = orderScale; }
            if (rig)
            {
                rig.extraMouth = rig.gazeYaw = rig.gazePitch = 0f;
                rig.voice = orderVoice;
                rig.jawGain = orderGain; rig.idleChew = orderChew; rig.headBob = orderBob;
                rig.liveFallback = orderFallback;
            }
            orderVoice = null;
            if (alanB != null)
            {
                if (alanB.anim) alanB.anim.speed = 1f;
                alanB.speed = 1f;
                if (alanB.mouth) alanB.mouth.localRotation = alanB.mouthRest;
            }
            if (bradB != null)
            {
                if (bradB.anim) bradB.anim.speed = 1f;
                bradB.speed = 1f;
                if (bradB.mouth) bradB.mouth.localRotation = bradB.mouthRest;
            }
            bradJaw = BradMouth01 = 0f;
            alanJaw = AlanMouth01 = 0f;
            orderMix = null; orderFrom = null; orderPos = null;
            if (dof != null)
            {
                dof.mode.Override(orderDof);
                dof.focusDistance.Override(orderFocus);
                dof.focalLength.Override(orderLens);
                dof.aperture.Override(orderAperture);
            }
        }

        static float Rise34(float t, float a, float b) => Smoother(Mathf.InverseLerp(a, b, t));
        static float Shape34(float t, float a, float b, float c, float d)
            => Rise34(t, a, b) * (1f - Rise34(t, c, d));
        static float Beat34(float t, float peak, float inTime, float outTime)
            => Shape34(t, peak - inTime, peak, peak, peak + outTime);

        void PerformRedOrders(float dt)
        {
            float t = redOrders.now;
            bool valley = redOrders.valley;
            float q = t - redOrders.lines[valley ? 1 : 0].start;
            float order = t - redOrders.lines[valley ? 2 : 1].start;
            float move = t - redOrders.captions[valley ? 5 : 2].start;
            float read = redOrders.city ? Shape34(t, .78f, 1.53f, 2.67f, 3.13f) : valley ? Shape34(t, 1.36f, 2.1f, 5.86f, 6.51f) : 1f - Rise34(q, 1.91f, 2.63f);
            float voiceZ = redOrders.alan ? 0f : redOrders.jaw;
            rig.extraMouth = voiceZ;
            float targetA = redOrders.alan ? redOrders.jaw : 0f;
            alanJaw = Mathf.Lerp(alanJaw, targetA, 1f - Mathf.Exp(-dt * (targetA > alanJaw ? 40f : 24f)));
            AlanMouth01 = alanJaw;
            GeneralOrders(t, q, order, move, read, valley);
            SoldierQuestion(t, q, order, move, read, valley);
            ListeningBrad(t, q, order, move, read, valley);
            if (!frozen) OrdersFoley(t, q, order, move, valley);
            if (cam && cam.enabled) FrameOrders(t, q, order, move, valley);

        }

        void GeneralOrders(float t, float q, float order, float move, float read, bool valley)
        {
            var z = orderZod;
            z.ResetToRest();
            float breath = Mathf.Sin(2.07f * t + .37f);
            float one = redOrders.city ? Shape34(t, 1.48f, 2.16f, 2.41f, 3.29f) : valley ? Shape34(t, 1.67f, 2.25f, 2.64f, 3.27f) : 0f;
            float no = redOrders.city ? 0f : valley ? Shape34(t, 2.75f, 3.45f, 3.85f, 4.65f) : 0f;
            float two = redOrders.city ? 0f : valley ? Shape34(t, 4.24f, 5.03f, 5.85f, 6.76f) : 0f;
            float table = redOrders.city ? Shape34(order, .71f, 1.16f, 1.57f, 2.35f) : valley ? 0f : Shape34(order, -.19f, .33f, .90f, 1.52f);
            float hold = Rise34(q, -.41f, .33f) * (1f - Rise34(order, .37f, .85f));
            float death = valley ? Beat34(order, .36f, .49f, .59f) : 0f;
            float snap = Beat34(order, redOrders.city ? 2.25f : valley ? 1.36f : 1.42f, .401f, .464f);
            float go = Shape34(move, -.15f, .46f, valley ? 2.02f : 1.42f, valley ? 2.94f : 2.38f);
            float both = Beat34(move, valley ? 1.71f : .91f, .448f, .746f);
            float nod = redOrders.city ? Beat34(t, 2.4f, .29f, .4f) : valley ? Beat34(t, .93f, .31f, .42f) + .8f * Beat34(t, 5.1f, .31f, .45f) : 0f;
            float lift = valley ? Shape34(t, -.68f, .30f, .90f, 1.55f) : 0f;
            float lean = 1.6f + .38f * breath + 1.35f * read + 2.8f * table + 6.6f * death + 2.28f * snap + 1.85f * go;
            float turn = -4f * read + 6.1f * hold + 2.7f * death - 8.5f * go - 2f * two - 4.7f * table;
            z.Spine.rotation = Quaternion.AngleAxis(lean, model.right) * z.Spine.rotation;
            z.Spine2.rotation = Quaternion.AngleAxis(turn, model.up) * z.Spine2.rotation;
            rig.gazeYaw = 3f + 19f * hold + 5.25f * death - 12f * read - 22f * go - 6f * two + 1.25f * breath;
            rig.gazePitch = 1.5f + 4f * hold + 6.7f * read - 10.25f * two + 4.65f * table + 4.5f * nod
                - 2.5f * death - 3.8f * go + 3.4f * both + 3.9f * snap - .92f * breath;
            // Put the right hand in the negative space above the table. The
            // other arm hangs clear of the hip until both routes are named.
            Vector3 right = new Vector3(.457f, 1.266f, .203f);
            right = Vector3.Lerp(right, new Vector3(.32f, 1.43f, .50f), lift);
            right = Vector3.Lerp(right, new Vector3(.528f, 1.72f, .421f), one);
            right = Vector3.Lerp(right, new Vector3(.19f, 1.32f, .507f), no);
            right = Vector3.Lerp(right, new Vector3(.612f, 1.532f, .39f), two);
            right = Vector3.Lerp(right, new Vector3(.161f, 1.437f, .596f), table);
            right = Vector3.Lerp(right, new Vector3(.315f, 1.58f, .455f), .73f * death + .66f * snap);
            right = Vector3.Lerp(right, new Vector3(.418f, 1.586f + .092f * both, .521f + .052f * both), go);
            right.y += .011f * breath;
            z.IkArm(true, FieldReach(z, true, right), Vector3.down + model.right * .74f - model.forward * .37f);
            var left = Vector3.Lerp(new Vector3(-.449f, 1.243f, .194f),
                new Vector3(-.644f, 1.585f, .352f), .82f * two + .93f * both);
            z.IkArm(false, FieldReach(z, false, left), Vector3.down - model.right * .73f - model.forward * .379f);
            z.HandR.localRotation = fieldWristR;
            z.HandL.localRotation = fieldWristL;
        }

        // The idle take carries a bent hand-on-hip pose. It is not a neutral
        // basis after retargeting the elbows. Keep each mesh's own cuff roll.
        // The local knuckle axis is +Y on both hero palms. Align that axis to
        // the lower arm once, so the elbow carries the fist through every beat.
        Quaternion NaturalFieldFist(Transform handBone, Transform forearm)
        {
            Quaternion pose = handBone.localRotation;
            foreach (var skin in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                var mesh = skin.sharedMesh;
                if (!mesh || !mesh.isReadable) continue;
                var bones = skin.bones;
                int wrist = System.Array.IndexOf(bones, handBone);
                int elbow = System.Array.IndexOf(bones, forearm);
                if (wrist < 0 || elbow < 0) continue;
                var bind = mesh.bindposes;
                if (bind.Length <= Mathf.Max(wrist, elbow)) continue;
                pose = Quaternion.Inverse(bind[elbow].inverse.rotation) * bind[wrist].inverse.rotation;
                break;
            }
            Vector3 axis = forearm.InverseTransformDirection(handBone.position - forearm.position);
            return Quaternion.FromToRotation(pose * Vector3.up, axis.normalized) * pose;
        }

        // Keep a live bend in either elbow at full emphasis. Ease the final
        // inches of travel instead of locking the joint on the solver's limit.
        static Vector3 FieldReach(OzPoseRig z, bool right, Vector3 local)
        {
            Transform a = right ? z.ArmR : z.ArmL;
            Transform b = right ? z.ForeArmR : z.ForeArmL;
            Transform c = right ? z.HandR : z.HandL;
            float span = Vector3.Distance(a.position, b.position) + Vector3.Distance(b.position, c.position);
            Vector3 p = z.Local(local.x, local.y, local.z);
            Vector3 v = p - a.position;
            float reach = v.magnitude / Mathf.Max(.001f, span);
            const float soft = .83f, reserve = .129f;
            if (reach <= soft) return p;
            float d = soft + reserve * (float)System.Math.Tanh((reach - soft) / reserve);
            return a.position + v * (d / reach);
        }

        void SoldierQuestion(float t, float q, float order, float move, float read, bool valley)
        {
            var b = alanB;
            // Scrub both poses off the same clock. Blend only in the two
            // transitions, so no Animator state, framerate or turn can pop.
            float blend = redOrders.city
                ? Rise34(q, -.63f, -.135f) * (1f - Rise34(q, .98f, 1.78f))
                : Rise34(q, -.41f, -.038f) * (1f - Rise34(order, -.19f, .29f));
            if (blend < 1f)
            {
                b.anim.Play("HandsClasped", 0, Mathf.Repeat((t + 1.12f) / Mathf.Max(.1f, orderClaspLength), 1f));
                b.anim.Update(0f);
                if (blend > 0f)
                    for (int i = 1; i < orderMix.Length; ++i)
                    {
                        orderFrom[i] = orderMix[i].localRotation;
                        orderPos[i] = orderMix[i].localPosition;
                    }
            }
            if (blend > 0f)
            {
                float a = Mathf.Max(0f, q + (redOrders.city ? .691f : .365f));
                b.anim.Play("Talk", 0, Mathf.Min(.988f, a * (valley ? .90f : .77f) / Mathf.Max(.1f, orderTalkLength)));
                b.anim.Update(0f);
                if (blend < 1f)
                    for (int i = 1; i < orderMix.Length; ++i)
                    {
                        orderMix[i].localRotation = Quaternion.Slerp(orderFrom[i],orderMix[i].localRotation,blend);
                        orderMix[i].localPosition = Vector3.Lerp(orderPos[i],orderMix[i].localPosition,blend);
                    }
            }
            float ask = Shape34(q, -.41f, .69f, valley ? 1.25f : 2.12f, valley ? 2f : 2.97f);
            float look = valley ? 1f - read : Rise34(q, .72f, 2.30f) * (1f - Shape34(order, .16f, .81f, 1.07f, 1.74f));
            float flinch = Beat34(order, valley ? .49f : 1.49f, .18f, .54f);
            float agree = Beat34(move, valley ? 1.07f : .62f, .28f, .23f) + .68f * Beat34(move, valley ? 1.58f : 1.09f, .25f, .22f);
            float outLook = Rise34(move, valley ? 1.75f : 1.22f, valley ? 2.58f : 2.02f);
            float s = Mathf.Sin(2.67f * t);
            float pitch = 9f - 19f * look - 4.9f * ask - 4.4f * flinch + 12f * agree + 1.7f * s;
            float yaw = 23f - 43f * look + 7f * ask + 35f * outLook;
            Vector3 axis = transform.TransformDirection(Vector3.Cross(Vector3.up, b.face)).normalized;
            Vector3 forward = transform.TransformDirection(b.face);
            if (b.spine)
                b.spine.rotation = Quaternion.AngleAxis(3.7f + 3f * ask - 5f * flinch + 2f * agree, axis) * b.spine.rotation;
            b.head.rotation = Quaternion.AngleAxis(yaw, transform.up) * Quaternion.AngleAxis(pitch, axis)
                * Quaternion.AngleAxis(9f * ask - 3.5f * flinch + .75f * s, forward) * b.head.rotation;
            b.mouth.localRotation = b.mouthRest * Quaternion.Euler(AlanMouth01 * alanJawDeg * b.jawSign, 0f, 0f);
        }

        void ListeningBrad(float t, float q, float order, float move, float read, bool valley)
        {
            var b = bradB;
            // Do not run up against the ends of the idle take, which are not
            // an authored loop. This clock holds when the transmission pauses.
            float life = .514f + .373f * Mathf.Sin((t + .87f) * .763f);
            b.anim.Play("ArmsCrossed", 0, life);
            b.anim.Update(0f);
            float glance = Shape34(q, -.032f, .54f, valley ? 1.447f : 2.21f, valley ? 1.944f : 2.976f);
            float map = valley ? read : Shape34(q, .414f, 1.248f, 1.97f, 2.818f);
            float check = redOrders.city ? Beat34(q, .6f, .41f, .56f) : valley ? Beat34(t, 3.547f, .521f, .748f) : 0f;
            float register = Beat34(order, valley ? .444f : 1.627f, .183f, .384f);
            float cue = redOrders.city ? Beat34(t, .98f, .21f, .36f) : valley ? Beat34(t, 1.31f, .238f, .341f) + .61f * Beat34(t, 5.39f, .214f, .285f) :
                .63f * Beat34(order, .631f, .211f, .342f);
            float agree = Beat34(move, valley ? 2.01f : .905f, .204f, .308f);
            float exit = Rise34(move, valley ? 2.215f : 1.39f, valley ? 2.78f : 2.19f);
            float breathe = Mathf.Sin(2.316f * t + .913f);
            float inclination = -2.96f + 13.2f * map + 7.72f * glance + 8.53f * cue +
                10.96f * agree - 6.37f * register + .874f * breathe;
            float yaw = -11.9f + 6.8f * glance + 13.26f * map - 4.12f * check + 21.95f * exit + 1.237f * breathe;
            float roll = -1.59f - 6.913f * glance + 4.777f * check + 2.356f * register;
            Vector3 face = transform.TransformDirection(b.face);
            Vector3 across = Vector3.Cross(transform.up, face).normalized;
            b.spine.rotation = Quaternion.AngleAxis(1.1f + 1.992f * map + 2.47f * glance + 1.45f * agree
                - 3.6f * register + .387f * breathe, across) * b.spine.rotation;
            b.head.rotation = Quaternion.AngleAxis(yaw, transform.up) * Quaternion.AngleAxis(inclination, across)
                * Quaternion.AngleAxis(roll, face) * b.head.rotation;
            b.mouth.localRotation = b.mouthRest;
            bradJaw = BradMouth01 = 0f;
        }

        void OrdersFoley(float t, float q, float order, float move, bool valley)
        {
            void Motor(int bit, float time)
            {
                if ((orderGesture & bit) != 0 || time < 0) return;
                orderGesture |= bit;
                if (time < .11f) BoysSound(ServoClips, boysServoDb - 6f, "field_hq_servo");
            }
            if (redOrders.city) { Motor(1, t - 1.72f); Motor(2, order - .95f); }
            else if (valley) { Motor(1, t - 1.88f); Motor(2, t - 4.68f); }
            Motor(4, q - .18f);
            Motor(8, order - .305f);
            Motor(16, move - .26f);
        }
    }
}

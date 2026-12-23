// OpenZ (GPL-3.0). L01 mounted General. UnitView owns the world transform,
// terrain, visibility, selection and wreck lifetime. Motion here is cosmetic.
using System;
using UnityEngine;
using OpenZ.Sim;

namespace OpenZ
{
    [DefaultExecutionOrder(72)]
    public sealed partial class OzGeneralBikeView : MonoBehaviour
    {
        public Transform Frame, Rider, WheelFront, WheelRear, Prop, GripL, FootL, FootR, Seat, ExhaustL, ExhaustR;
        public float RollDegrees { get; private set; }
        public int Cues { get; private set; }
        public int FlashCount { get; private set; }
        public int ExhaustPuffs { get; private set; }
        public float Throttle => speed;
        public float EngineVolume => Engine ? Engine.volume : 0f;
        AudioSource Engine => view && LegacyEngineAudio.I ? LegacyEngineAudio.I.BikeSource(view.Obj.Id) : null;
        public bool EngineRunning => Engine;
        public float EnginePitch => Engine ? Engine.pitch : 0f;
        public bool HeadlightOn => VehicleLights.I && VehicleLights.I.BikeLamp(view, false);
        public bool SpotOn => VehicleLights.I && VehicleLights.I.BikeLamp(view, true);
        static Texture2D portrait;
        public static Texture2D Portrait => portrait ? portrait : (portrait =
            Resources.Load<Texture2D>("OpenZ/UI/PortraitsHero/portrait_zod_red") ??
            Resources.Load<Texture2D>("OpenZ/Zod/Bike/Portrait"));
        const string BikePath = "OpenZ/Zod/Bike/GeneralBike";
        // Keep the hero the height of the campaign cast. The chassis gets the long cruiser silhouette.
        const float Size = .866f;
        float filteredHeading, steeringBank;
        Quaternion propBase;
        bool startFoley;
        public float ShowAngle { get; private set; }
        public float GrabError { get; private set; }
        public float FootError { get; private set; }
        public int Touchdowns { get; private set; }
        public int SpinSounds { get; private set; }
        UnitView view;
        OzPoseRig rig;
        ZodTalkRig face;
        Transform headlight, rearLamp;
        Renderer body;
        Quaternion frontBasis, rearBasis, wristPose;
        Vector3 last, tip;
        internal static readonly Vector3 PropEnd = new Vector3(1.0164f, -.0049f, .2030f);
        internal Vector3 PropPoint => Prop.TransformPoint(tip);
        Vector3 focus;
        bool holdFocus;
        float lastYaw, steer, speed, spinRadius, active, puff, turn, clock;
        bool wreck, side, pending;
        static readonly Quaternion Base = Quaternion.Euler(0, 180f, 0);
        static readonly Quaternion LeftWrist = Quaternion.LookRotation(new Vector3(0, -.92f, -.37f), new Vector3(-.06f, -.37f, .92f));

        // The imported bike faces +Z. UnitView's vehicle convention faces -Z.
        internal static UnitView Spawn(ZGame g, ZObject o)
        {
            var parent = OzViewScans.ZodRoot();
            var root = new GameObject($"{o.Type}_rt{o.Id}");
            root.transform.SetParent(parent ? parent.transform : null, false);
            root.transform.SetPositionAndRotation(g.CenterWorld(o, false), Quaternion.Euler(0, o.BikeYaw + 180f, 0));
            var b = root.AddComponent<OzGeneralBikeView>();
            try
            {
                b.Frame = new GameObject("Bike frame").transform;
                b.Frame.SetParent(root.transform, false);
                b.Frame.localRotation = Base;
                b.Frame.localScale = Vector3.one * FrameSize;
                var art = Instantiate(Need<GameObject>(BikePath), b.Frame, false);
                b.BindChassis(art);
                // Bind before the v3 actor exists. Its disabled Animator and
                // sockets do not belong to generic vehicle motion or aiming.
                var v = b.view = root.AddComponent<UnitView>();
                v.Bind(g, o);
                b.BuildRider();
                b.last = root.transform.position;
                b.filteredHeading = b.lastYaw = o.BikeYaw;
                b.GroundWheels(b.last, b.lastYaw);
                b.Pose(0);
                g.Views[o.Id] = v;
                return v;
            }
            catch (Exception ex)
            {
                Debug.LogError("[OpenZ] General bike prefab error " + ex);
                root.SetActive(false);
                Destroy(root);
                return null;
            }
        }

        static T Need<T>(string key) where T : UnityEngine.Object
        {
            var a = Resources.Load<T>(key);
            if (!a) throw new InvalidOperationException("Missing " + key);
            return a;
        }

#if UNITY_EDITOR
        // Build once into the editor preview scene. No runtime camera or UI RT.
        public static Transform PortraitPose(GameObject holder)
        {
            if (Application.isPlaying) throw new InvalidOperationException("Run the portrait bake outside play mode");
            var b = holder.AddComponent<OzGeneralBikeView>();
            b.Frame = holder.transform;
            b.BindChassis(Instantiate(Need<GameObject>(BikePath), b.Frame, false));
            b.BuildRider();
            b.Pose(0);
            b.rig.Head.rotation = Quaternion.Euler(-14f, 5f, 0) * b.rig.Head.rotation;
            return b.rig.Head;
        }
#endif

        void BindChassis(GameObject art)
        {
            var all = art.GetComponentsInChildren<Transform>(true);
            Transform Find(string key)
            {
                foreach (var t in all) if (t.name == key) return t;
                throw new InvalidOperationException("Missing bike marker " + key);
            }
            WheelFront = Find("WheelFront"); WheelRear = Find("WheelRear");
            FootL = Find("FootL"); FootR = Find("FootR"); GripL = Find("GripL"); Seat = Find("Seat");
            ExhaustL = Find("ExhaustL"); ExhaustR = Find("ExhaustR");
            headlight = Find("Headlight"); rearLamp = Find("RearLamp");
            foreach (var col in art.GetComponentsInChildren<Collider>(true)) col.enabled = false;
            frontBasis = Quaternion.Inverse(Frame.rotation) * WheelFront.rotation;
            rearBasis = Quaternion.Inverse(Frame.rotation) * WheelRear.rotation;
            spinRadius = Mathf.Clamp(Frame.InverseTransformPoint(WheelRear.position).y, .22f, .62f);
            BindSteering(art);
            halfWheelbase = .5f * Mathf.Abs(Frame.InverseTransformPoint(WheelFront.position).z - Frame.InverseTransformPoint(WheelRear.position).z);
        }

        // Use the same lens shaders, road pool, brake signal, day/night fade,
        // fog gates, distance and real-light budget as the other vehicles.
        internal VLVehicle LightSpec()
        {
            VLSocket Socket(Transform t, string kind, float z, float size, float halo, float[] rgb)
            {
                var p = Frame.InverseTransformPoint(t.position) + new Vector3(0, 0, z * .010f);
                return new VLSocket { node = Frame.name, nodeScale = 1f, id = t.name,
                    kind = kind, colour = kind, size = size, halo = halo, directional = true, rgb = rgb,
                    pos = new[] {p.x, p.y, p.z}, nrm = new[] {0f,0f,z},
                    root = new[] {-p.x, p.y, -p.z}, rootNrm = new[] {0f,0f,-z} };
            }
            // The marker is beyond the guard. On Fork_LOD0 the glass centre
            // is (.018, 1.117, .801). Seat the emission 8 mm above that face
            // in the steered mount so the grille depth-tests in front of it.
            var head = Socket(headlight, "head", 1f, .139f, .265f, new[] {1f, .79f, .48f});
            var lens = new Vector3(.018f, .007f, -.084f);
            var centre = Frame.InverseTransformPoint(headlight.TransformPoint(lens));
            head.node = headlight.name;
            head.pos = new[] {lens.x, lens.y, lens.z};
            head.root = new[] {-centre.x, centre.y, -centre.z};
            head.lensNormal = new[] {-.134f, .20f, 1f};
            var tail = Socket(rearLamp, "tail", -1f, .073f, .38f, new[] {1f, .026f, .009f});
            return new VLVehicle { type = ZGeneralBike.Type, label = "General Zod", brake = true,
                sockets = new[] {head, tail}, headlight = new VLHeadlight {
                    node = head.node, sockets = new[] {head.id}, root = head.root, rgb = head.rgb,
                    colour = "head", pitch = 12f, spotAngle = 73f, range = 15f, intensity = 20f,
                    beamLength = 5.3f, beamAngle = 14f, pitchBeam = 7f,
                    pool = new VLPool { z = -4.7f, width = 3.5f, length = 6.7f, height = 2.4f }
                } };
        }

        internal static void Preview(GameObject go)
        {
            var b=go.AddComponent<OzGeneralBikeView>();
            b.enabled=false;
            b.Frame=go.transform;
            b.Frame.localScale=Vector3.one*FrameSize;
            b.BindChassis(go);
            b.BuildRider(true);
            b.Pose(0);
        }
        void BuildRider(bool preview=false)
        {
            var actor = Instantiate(Need<GameObject>(ZodStage.PrefabPathV3), Frame, false);
            actor.name = "General Zod - rider";
            Rider = actor.transform;
            Rider.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
            Rider.localScale = Vector3.one * Size;
            foreach (var t in actor.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = 0;
            foreach (var c in actor.GetComponentsInChildren<Collider>(true)) c.enabled = false;
            foreach (var a in actor.GetComponentsInChildren<Animator>(true))
            {
                a.enabled = false; a.runtimeAnimatorController = null; a.applyRootMotion = false;
            }
            face = actor.GetComponentInChildren<ZodTalkRig>(true);
            if (!face || (!preview && Application.isPlaying && !face.HasJaw)) throw new InvalidOperationException("Missing v3 performer");
            if (preview) face.enabled=false;
            face.idleChew = .14f; face.liveFallback = false; face.headBob = .55f;
            SkinnedMeshRenderer skin = null;
            foreach (var r in actor.GetComponentsInChildren<Renderer>(true))
            {
                r.renderingLayerMask = 1u;
                r.motionVectorGenerationMode = MotionVectorGenerationMode.Camera;
                if (r is SkinnedMeshRenderer sk)
                {
                    if (sk.sharedMesh && sk.sharedMesh.name == "Zod_v3_BodySkin") skin = sk;
                    // The standing bind bounds already enclose the bent pose.
                    sk.updateWhenOffscreen = false;
                }
                // Cool only v3 steel. Leave the cap, trim, cigar and paint alone.
                var slots = r.sharedMaterials;
                for (int i = 0; i < slots.Length; ++i)
                {
                    if (!slots[i] || !slots[i].name.StartsWith("Zod3_Body", StringComparison.Ordinal)) continue;
                    var steel = new MaterialPropertyBlock();
                    r.GetPropertyBlock(steel, i);
                    steel.SetVector("_BaseColor", new Vector4(1f, 1.46f, 2.36f, 1f));
                    steel.SetFloat("_Metallic", .33f);
                    steel.SetFloat("_Smoothness", .43f);
                    r.SetPropertyBlock(steel, i);
                }
            }
            if (!skin) throw new InvalidOperationException("Missing v3 actor skin");
            body = skin;
            var bones = skin.bones;
            var bind = skin.sharedMesh.bindposes;
            if (bind.Length != bones.Length || bones.Length == 0) throw new InvalidOperationException("Bad v3 skin");
            var toWorld = Rider.localToWorldMatrix * Matrix4x4.Rotate(Quaternion.Euler(-90f, 0f, 0f));
            for (int i = 0; i < bones.Length; ++i)
            {
                if (!bones[i]) continue;
                if (bones[i].name == "Jaw")
                {
                    if (face.HasSideCigar) FitRiderCigar(bones[i], bind[i]);
                    continue;
                }
                var m = toWorld * bind[i].inverse;
                bones[i].SetPositionAndRotation(m.MultiplyPoint3x4(Vector3.zero), m.rotation);
            }
            rig = new OzPoseRig(Rider);
            if (!rig.Ok || !rig.HasLegs || !rig.Spine || !rig.Spine2 || !rig.SocketR)
                throw new InvalidOperationException("Missing v3 rider bones");
            Rider.position += Seat.position + Frame.up * (.148f * Rider.lossyScale.x) - rig.Hips.position;
            BuildProp();
        }

        // The stage prop assumes its length from the tip. Use the actual bite
        // point before OzPoseRig records the bike rider's rest transforms.
        static void FitRiderCigar(Transform jaw, Matrix4x4 meshToJaw)
        {
            var cigar = jaw.Find("SideCigar");
            var sleeve = cigar ? cigar.Find("Body") : null;
            if (!sleeve) return;
            // Zod_v3_BodySkin vertex 3837, fully weighted to Jaw. Keep one
            // radius inside the mouth. The rest of the cylinder stays visible.
            var bite = jaw.TransformPoint(meshToJaw.MultiplyPoint3x4(new Vector3(-.02974f, -.12292f, 2.02906f)));
            var size = sleeve.lossyScale;
            var shift = bite + sleeve.up * (size.y - .5f * size.x) - sleeve.position;
            cigar.position += shift;
            var tipSocket = jaw.Find("CigarTip");
            if (tipSocket) tipSocket.position += shift;
        }

        void BuildProp()
        {
                                                                                     
                                                                                    
            const string folder = "OpenZ/Blue/Characters/";
            var asset = Need<GameObject>(folder + "EvilZod");
            Transform original = null;
            foreach (var t in asset.GetComponentsInChildren<Transform>(true))
                if (t.name == "Shotgun") { original = t; break; }
            if (!original || !rig.SocketR || rig.SocketR.parent != rig.HandR)
                throw new InvalidOperationException("L01 missing camp prop or v3 hand socket");
            var finish = Need<Material>(folder + "M_Shotgun");
            var trim = Need<Material>(folder + "M_Shotgun_Rail");
            Prop = Instantiate(original.gameObject, rig.SocketR, false).transform;
            Prop.name = "Rider stage prop";
            // Bind once in the v3 fist's frame. The imported socket uses a different
            // basis from the skin and is slightly behind the curled fingers.
            var wrist = rig.HandR;
            var palm = new Vector3(-.038f, .17f, -.003f);
            var mount = Quaternion.LookRotation(new Vector3(.20f, -.465f, -.89f), new Vector3(.92f, -.19f, .33f));
            Prop.localScale = Vector3.one * .714f;
            Prop.SetPositionAndRotation(wrist.TransformPoint(palm), wrist.rotation * mount);
            // A robot wrist has its own bearing. Cache its basis, never accumulate spins.
            propBase = Prop.localRotation;
            wristPose = Quaternion.LookRotation(new Vector3(-.123f, -.824f, .553f), new Vector3(-.402f, .55f, .732f));
            foreach (var c in Prop.GetComponentsInChildren<Collider>(true)) c.enabled = false;
            foreach (var r in Prop.GetComponentsInChildren<Renderer>(true))
            {
                r.gameObject.layer = 0;
                r.renderingLayerMask = 1u;
                r.motionVectorGenerationMode = MotionVectorGenerationMode.Camera;
                var mf = r.GetComponent<MeshFilter>();
                var mesh = mf ? mf.sharedMesh : (r as SkinnedMeshRenderer)?.sharedMesh;
                var slots = r.sharedMaterials;
                int small = -1, fewest = int.MaxValue;
                if (mesh && slots.Length > 1)
                    for (int i = 0; i < slots.Length && i < mesh.subMeshCount; ++i)
                    {
                        int n = mesh.GetSubMesh(i).indexCount;
                        if (n < fewest) { small = i; fewest = n; }
                    }
                for (int i = 0; i < slots.Length; ++i) slots[i] = i == small ? trim : finish;
                r.sharedMaterials = slots;
                r.enabled = true;
            }
            // Position of the existing stage effect in this particular art asset.
            tip = PropEnd;
        }

                                                                          
                                                                           
                                                                          
                                                                 
        const float FrameSize = 3.04f / (2.3f * Size * .90f);
        const float TireHalfWidth = .055f;
        float halfWheelbase, stationary = 1f, launch, actionTime = 3f;
        int casesDue;
        public float RiderHeight => Rider ? Rider.lossyScale.x * 2.3f : 0f;
        public Vector3 FrontContact { get; private set; }
        public Vector3 RearContact { get; private set; }
        public float FrontGap { get; private set; }
        public float RearGap { get; private set; }
        public float Launch => launch;
        public int EngineLaunches { get; private set; }
        public int CaseCount { get; private set; }

        // Match the actual mesh used by the tyre imprint, including craters.
        // Sample() also recognizes bridges and other walkable decks.
        float FloorAt(Vector3 p)
        {
            var marks = TrackMarks.I;
            if (marks && marks.Surface != null)
            {
                marks.Surface.Sample(p.x, p.z, out float y, out _);
                return view.EntryDeck.At(p.x, p.z, y);
            }
            return view.EntryDeck.At(p.x, p.z, ZGame.I.GroundY(p.x, p.z));
        }

        // The tread has two shoulders 55 mm either side of the centre.
        // Test a short arc down the tyre as well as both edges on a bank.
        // Carry the actual support point through to the track and dust.
        float Support(Vector3 hub, Quaternion wheel, float k, float radius, out Vector3 contact, out Vector3 offset)
        {
            var axis = wheel * Vector3.right;
            var down = Vector3.ProjectOnPlane(Vector3.down, axis).normalized;
            var tang = Vector3.Cross(down, axis);
            float best = float.NegativeInfinity;
            contact = offset = Vector3.zero;
            for (int i = 0; i < 7; i++)
            {
                float side = i == 1 ? -1f : i == 2 ? 1f : 0f;
                float arc = i == 3 ? -.21f : i == 4 ? .21f : i == 5 ? -.43f : i == 6 ? .43f : 0f;
                var d = axis * (side * k * TireHalfWidth)
                      + radius * (down * Mathf.Sqrt(1f - arc * arc) + tang * arc);
                Vector3 p = hub + d;
                p.y = FloorAt(p);
                float y = p.y - d.y;
                if (y <= best + .0002f) continue;
                best = y; contact = p; offset = d;
            }
            return best;
        }

        void GroundWheels(Vector3 centre, float yaw)
        {
            SteerAndGround(centre, yaw, steer * 31.5f, -steeringBank * MaxLean);
        }

        // One existing simulation cue. All follow-through, brass and exhaust
        // are visual only and use the shared scene FX pools.
        // Keep the firing position when the event removes the target
        // before this frame's LateUpdate. Use the same height as the FX.
        void LookAtPoint(int x, int y, int id)
        {
            var game = ZGame.I;
            if (id >= 0 && game.Views.TryGetValue(id, out var other) && other)
                focus = other.AimPos();
            else
            {
                focus = ZGame.PxToWorld(x, y);
                focus.y = game.GroundY(focus.x, focus.z) + (id < 0 ? .03f : 1f);
            }
            holdFocus = true;
        }

        internal void Cue(ZEvent e)
        {
            if (wreck || !Rider) return;
            LookAtPoint(e.x, e.y, e.otherId);
            if(e.otherId<0 && e.freeAimHeight>0) focus.y+=e.freeAimHeight-.03f;
            Cues++;
            pending = true;
            actionTime = 0f;
            casesDue = 2; startFoley = true;
            active = 1f;
            view.OnFire();
        }

        void LateUpdate()
        {
            if (!view || wreck || view.Dying || view.Obj == null || view.Obj.Destroyed || !Rider)
            {
                ClearTreads();
                return;
            }
            var o = view.Obj;
            float dt = Mathf.Min(.1f, Time.deltaTime);
            var position = transform.position;
            float yaw = o.BikeYaw;
            var delta = position - last;
            delta.y = 0f;
            float dy = Mathf.DeltaAngle(lastYaw, yaw);
            last = position; lastYaw = yaw;
            if (ZodBriefing.EndingHides(view) || OzFogOfWar.Covers(o))
            {
                ClearTreads();
                pending = false; casesDue = 0; launch = speed = 0f;
                actionTime = 3f; HideCases(); startFoley = false;
                filteredHeading = yaw; ResetRide(); holdFocus=false; active=turn=0f;
                return;
            }
            if (dt <= 0f)
            {
                if (!TreadsVisible()) ClearTreads();
                return;
            }
            clock += dt;
            float gs = ZGame.I ? Mathf.Max(.25f, ZGame.I.gameSpeed) : 1f;
            float travel = delta.sqrMagnitude < 9f ? delta.magnitude : 0f;
            float k = Frame.lossyScale.x;
            RollDegrees = Mathf.Repeat(RollDegrees + travel / (spinRadius * k) * Mathf.Rad2Deg, 360f);
            float normal = Mathf.Max(.5f, o.MoveSpeed * gs / 8f);
            float throttle = Mathf.Clamp01(travel / (dt * normal));
            launch *= Mathf.Exp(-3.3f * dt);
            if (throttle < .05f) stationary += dt;
            else
            {
                if (stationary > .30f) { launch = 1f; puff = 0f; EngineLaunches++; }
                stationary = 0f;
            }
            speed = Mathf.Lerp(speed, throttle, 1f - Mathf.Exp(-dt * (throttle > speed ? 11f : 6f)));
            if (delta.sqrMagnitude >= 9f)
            {
                // Spawn, relocation or a restored view. Never interpolate a
                // previous location through the new one.
                filteredHeading = yaw;
                ResetRide();
            }
            else
            {
                Suspension((float)o.BikeDrive, throttle, dt * gs);
                FollowBikeArc(yaw, dy, throttle, dt * gs);
            }
            GroundWheels(position, filteredHeading);

            bool following = o.BikeLooking;
            if (following && actionTime >= .19f)
                {
                LookAtPoint(o.BikeLookX, o.BikeLookY, o.BikeHasPoint ? -1 : o.AttackObject.Id);
                if(o.BikeHasPoint && o.BikePointLift>0) focus.y+=o.BikePointLift-.03f;
            }
            float wanted = following || actionTime < 1.05f ? 1f : 0f;
            active = Mathf.MoveTowards(active, wanted, dt * gs * (wanted > active ? 6f : 3.2f));
            if (active == 0f) holdFocus = false;
            var toward = focus - position;
            float off = holdFocus ? Mathf.DeltaAngle(filteredHeading, Mathf.Atan2(toward.x, toward.z) * Mathf.Rad2Deg) : 0f;
            turn = Mathf.MoveTowards(turn, Mathf.Clamp(off, -55f, 65f) * active, dt * gs * 365f);
            Pose(clock);

            var fx = OpenZFxPlayer.I;
            if (pending)
            {
                pending = false;
                bool onboard = OzFpsView.TryOrigin(view, out var cameraTip);
                if (fx && (body.enabled || onboard))
                {
                    FlashCount++;
                    Vector3 from = onboard ? cameraTip : PropPoint;
                    Vector3 angle = onboard ? OzFpsView.I.GunAxisWorld : Prop.right;
                    // Long stretched particles cross the near plane and read as
                    // a full-width stripe in first person. Keep this tighter.
                    if (onboard)
                    {
                        fx.EmitSight(OzFpsView.FlashRoot,"m12_core", from, Vector3.zero, .065f, .116f, new Color(1f, .79f, .43f), .89f);
                        if (!OzMotion.Reduced)
                            fx.EmitSight(OzFpsView.FlashRoot,"wv2_glow", from+angle*.047f, angle*.33f, .086f, .24f, new Color(1f,.66f,.30f), .48f);
                    }
                    else if (OzEvilZodMuzzle.On) OzEvilZodMuzzle.Blast(fx, from, angle, 1f);
                    else fx.EmitChannel("m12_core", from, Vector3.zero, .07f, 1.65f, new Color(1f, .86f, .60f), 1f);
                    if (fx.pointLights) fx.AddLight(from, new Color(1f,.74f,.4f), onboard ? .85f : 16f, onboard ? 1.5f : 7f, onboard ? .073f : .135f);
                }
            }
            if (startFoley && actionTime >= .223f)
            {
                startFoley = false;
                if ((body.enabled || OzFpsView.Viewed(view)) && AudioDirector.I &&
                    AudioDirector.I.Play(AudioDirector.RiderSpinId, Prop.position, o.Id, 1f, Mathf.Clamp(gs,.93f,1.14f))) SpinSounds++;
            }
            while (casesDue > 0 && actionTime >= (casesDue == 2 ? .257f : .394f))
            {
                bool first = casesDue-- == 2;
                if(fx && OzFpsView.TryOrigin(view,out var ejectTip))
                {
                    OzFpsView.Eject(fx,ejectTip,true);
                    continue;
                }
                if (!body.enabled || !body.isVisible) continue;
                TossCase(first, k, delta / dt / gs);
            }
            StepCases(dt * Mathf.Clamp(gs,.75f,2f));
            actionTime += dt * Mathf.Clamp(gs, .75f, 2f);
            puff -= dt;
            if (puff <= 0f && fx && body.enabled && body.isVisible)
            {
                side = !side;
                float pressure = Mathf.Max(speed, launch);
                puff = Mathf.Lerp(.32f, .097f, pressure);
                Exhaust(fx, side ? ExhaustL : ExhaustR, pressure, side ? -1 : 1);
                if (launch > .40f) Exhaust(fx, side ? ExhaustR : ExhaustL, pressure, side ? 1 : -1);
            }
        }

        void Exhaust(OpenZFxPlayer fx, Transform outlet, float pressure, int sideSign)
        {
            ExhaustPuffs++;
            Vector3 wind = Frame.right * sideSign * .27f + Vector3.up * (.52f + .18f * Mathf.Sin(clock * 5f))
                         - Frame.forward * (1.14f + 1.22f * pressure);
            fx.EmitChannel("m12_smoke", outlet.position - Frame.forward * .076f, wind,
                .77f + .18f * pressure, .43f + .23f * pressure, new Color(.46f, .45f, .43f), .38f + pressure * .12f);
        }

        static float Ease(float a, float b, float t) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(a, b, t));

        void Pose(float t)
        {
            rig.ResetToRest();
            float k = Rider.lossyScale.x;
            float breath = Mathf.Sin(2.46f * t), bump = Mathf.Sin(t * 15f) * speed;
            float idle = (1f - speed) * (1f - active);
            float scan = Mathf.Sin(1.06f * t) * .72f + Mathf.Sin(t * 2.13f + .7f) * .28f;
            float shrug = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(t * 1.86f)), 4f) * idle;
            float hit = Ease(0f,.070f,actionTime) - Ease(.074f,.238f,actionTime);
            float flourish = Ease(.115f,.362f,actionTime) - Ease(.66f,.973f,actionTime);
            float flick = Ease(.175f,.304f,actionTime) - Ease(.311f,.491f,actionTime);
            float recover = Ease(.579f,.738f,actionTime) - Ease(.738f,.971f,actionTime);
            float lean = 28.5f + speed * 6.5f + breath * (.73f + idle * 1.42f) + .75f * bump
                       - 4.5f * active - 4.8f * hit + 3.5f * flourish + launch * 2.8f - transfer * (transfer < 0f ? 3.65f : 1.25f);
            var sf = Frame.forward; var sr = Frame.right; var su = Frame.up;
            rig.Hips.position = Seat.position + su * ((.15f + .005f * bump) * k) - sf * ((.043f-.028f*Mathf.Max(steer,0f))*k);
            // Share the lean between the pelvis, waist and chest. Bias toward
            // the moving grip in tight turns without moving the seat contact.
            float twist = Mathf.Clamp(.34f * turn + scan * 3.5f * idle - 5.2f * hit + 5.5f * steer + 3.5f*flourish, -17f, 23f);
            // The outside hand moves forward with the steering stem. Follow it
            // from the chest instead of straightening the elbow to its end stop.
            float outer = Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(.12f,.96f,steer));
            float follow = Mathf.Max(0f,11.5f-twist)*outer;
            twist += follow;
            lean += 5.2f * outer;
            rig.Hips.rotation = Quaternion.AngleAxis(lean*.24f, sr) * rig.Hips.rotation;
            rig.Spine.rotation = Quaternion.AngleAxis(lean*.57f, sr) * rig.Spine.rotation;
            rig.Spine2.rotation = Quaternion.AngleAxis(twist, su) * Quaternion.AngleAxis(lean*.19f, sr) *
                Quaternion.AngleAxis(3.2f - 3.6f*speed - 3.2f*steeringBank, sf) * rig.Spine2.rotation;
            FootError = 0f;
            Foot(rig.UpLegL, rig.LegL, rig.FootL, FootL, -1f, k);
            Foot(rig.UpLegR, rig.LegR, rig.FootR, FootR, 1f, k);
            var hand = GripL.rotation * LeftWrist;
            var offset = hand * (new Vector3(.0316f, .1405f, .0034f) * k);
            var handAnchor = GripL.position - offset;
            var span = Vector3.Distance(rig.ArmL.position,rig.ForeArmL.position)+Vector3.Distance(rig.ForeArmL.position,rig.HandL.position);
            float need = Vector3.Distance(handAnchor,rig.ArmL.position)-span*.942f;
            // Keep the seat and boots planted. The last centimetres come from
            // upper-spine rotation first, then natural shoulder protraction.
            if(need>.055f*k)
            {
                var joint=rig.Spine;
                var r=rig.ArmL.position-joint.position;
                var aim=handAnchor-joint.position;
                var cross=Vector3.Cross(r,aim);
                if(cross.sqrMagnitude>1e-8f)
                {
                    float reach=Mathf.Min(10f,(need-.055f*k)*Mathf.Rad2Deg/Mathf.Max(.25f*k,r.magnitude));
                    joint.rotation=Quaternion.AngleAxis(reach,cross.normalized)*joint.rotation;
                    need=Vector3.Distance(handAnchor,rig.ArmL.position)-span*.951f;
                }
            }
            if(need>0f && rig.ShoulderL)
            {
                // Reach from the shoulder first, preserving the elbow bend.
                rig.ShoulderL.position += (handAnchor-rig.ArmL.position).normalized * Mathf.Min(.079f*k,need);
            }
            rig.IkArm(false, handAnchor, -sr * .63f - su * .83f - sf * .28f);
            rig.HandL.rotation = hand;
            GrabError = (rig.HandL.position - handAnchor).magnitude;

            // Loose, asymmetrical resting pose. The arm moves out on a rounded arc
            // and returns, while the separate hand axle completes one continuous turn.
            var lift = Vector3.Lerp(new Vector3(.523f, .304f, .42f), new Vector3(.52f, .515f, .626f), active);
            lift.x += .193f * flourish + .024f * idle * scan;
            lift.y += .012f * breath + .008f * bump + .077f * hit + .091f * flourish + .064f*flick - .074f*recover + .042f * shrug;
            lift.z -= .145f * hit + .206f * flourish + .065f*flick - .038f*recover + .026f * shrug;
            lift = Quaternion.AngleAxis(twist * (1f-.76f*flourish), Vector3.up) * lift;
            var handTarget = rig.Hips.position + Frame.TransformDirection(lift * k);
            rig.IkArm(true, handTarget, sr * (.77f + .28f * flourish) - su * .85f - sf * .63f);
            var armPose = Frame.rotation * Quaternion.Euler(0, turn * (1f - .86f*flourish) - 4.5f * active + 4f * scan * idle, 0);
            rig.HandR.rotation = armPose * Quaternion.Euler(
                Mathf.Lerp(4f, 66.7f, active) - 18f * hit - 15f*flick + 6.4f*recover + 4.7f * shrug,
                0, -6.5f*flourish) * wristPose;
            ShowAngle = actionTime < .975f ? -360f * Ease(.192f,.856f,actionTime) - 8f*recover : 0f;
            Prop.localRotation = propBase;
            // Keep the palm closed on the grip. Solve for the direction
            // from the moving wrist through the offset tip to the target.
            // Releasing this constraint lets the hand kick and spin freely.
            float hold = 1f - Ease(0f, .058f, actionTime) + Ease(.79f, 1.02f, actionTime);
            if (holdFocus && hold > 0f)
            {
                var joint = rig.HandR.position;
                var to = focus - joint;
                var side = Vector3.ProjectOnPlane(PropPoint - joint, Prop.right);
                float forward = to.sqrMagnitude - side.sqrMagnitude;
                if (forward > .0001f)
                {
                    var sightLine = side + Prop.right * Mathf.Sqrt(forward);
                    var align = Quaternion.FromToRotation(sightLine, to);
                    // The bike and shoulders do the large turns. Prevent a
                    // wrist reversal if a new order comes from behind.
                    var reach = Quaternion.RotateTowards(Quaternion.identity, align, 73f);
                    rig.HandR.rotation = Quaternion.Slerp(Quaternion.identity, reach, hold * Ease(.16f, .96f, active)) * rig.HandR.rotation;
                }
            }
            if (ShowAngle<0f && actionTime<.975f)
                Prop.rotation = Quaternion.AngleAxis(ShowAngle,armPose*Vector3.right) * Prop.rotation;
            face.gazePitch = 2.5f - lean + breath * (.72f + idle * 2.3f) + 3.5f * shrug + 2.2f * hit;
            face.gazeYaw = turn - twist + 19f * scan * idle + 2f * steer;
        }

        void Foot(Transform thigh, Transform knee, Transform ankle, Transform peg, float sideSign, float k)
        {
            var level = Quaternion.AngleAxis(sideSign*6f,Frame.up)*Quaternion.AngleAxis(-3f,Frame.right)*ankle.rotation;
            var at = peg.position + Frame.TransformDirection(sideSign * .012f, .171f, -.092f) * k;
            rig.IkChain(thigh, knee, ankle, at, Frame.forward + Frame.right * (sideSign * .91f));
            ankle.rotation = level;
            FootError = Mathf.Max(FootError,Vector3.Distance(ankle.position,at));
        }

        // Keep the wreck's LOD group intact. Give the existing wheel effect one
        // closed tyre mesh at the actual steered hub pose, never three LODs.
        void ReleaseWheel()
        {
            if (!WheeledBreakup.Enabled || !WheelFront || !view || view.Obj == null ||
                OzFogOfWar.Covers(view.Obj)) return;
            var tire = WheelFront.Find("TireF_LOD0");
            if (!tire || !tire.TryGetComponent<MeshFilter>(out var mf) || !mf.sharedMesh ||
                !tire.TryGetComponent<MeshRenderer>(out var original)) return;
            var go = new GameObject("Bike front tyre") { layer = tire.gameObject.layer };
            go.transform.SetPositionAndRotation(tire.position, tire.rotation);
            go.transform.localScale = tire.lossyScale;
            go.AddComponent<MeshFilter>().sharedMesh = mf.sharedMesh;
            go.AddComponent<MeshRenderer>().sharedMaterials = original.sharedMaterials;
            var forward = Vector3.ProjectOnPlane(Frame.forward, Vector3.up).normalized;
            int id = view.Obj.Id;
            float power = .78f + .22f * speed;
            bool rolled = RollingWheel.CanSpawn() && RollingWheel.Throw(go.transform, Frame.position,
                forward, power, id * 7, RobotDeathRule.Hash(id, 40, 33u)) != null;
            if (!rolled && !WreckPieces.Single(go.transform, Frame.position + Vector3.up * .48f, power, id + 4441))
            {
                Destroy(go);
                return;
            }
            WheelFront.gameObject.SetActive(false);
        }

        System.Collections.IEnumerator TipOver(bool keepRider)
        {
            Quaternion start=Frame.localRotation;
            Quaternion fallen=Base*Quaternion.Euler(0,0,-66f);
            float at=Time.time;
            while (Time.time-at<.24f)
            {
                float a=(Time.time-at)/.24f;
                Frame.localRotation=Quaternion.Slerp(start,fallen,a*(.44f+.56f*a));
                // If this rig has no physics skeleton, hide it inside the burst.
                if (!keepRider && a>.39f && Rider) Rider.gameObject.SetActive(false);
                yield return null;
            }
            if (!keepRider && Rider) Rider.gameObject.SetActive(false);
            Frame.localRotation=fallen;
        }

        internal void Defeat()
        {
            if (wreck) return;
            wreck = true; ClearTreads(); HideCases();
            ReleaseWheel();
            headlight.gameObject.SetActive(false);
            rearLamp.gameObject.SetActive(false);
            if (view && OzFpsFeel.Features(view.Obj))
            {
                var bodyOut=RobotRagdoll.CanStart() ? RobotRagdoll.Launch(Rider.gameObject,
                    Frame.right+Frame.forward*.44f,1.63f,1.28f,RobotDeathRule.Hash(view.Obj.Id,72,37u)):null;
                if (bodyOut)
                {
                    if (face) face.enabled=false;
                    Rider.SetParent(transform,true);
                    // The seated pose is balanced on both boots. Break that
                    // symmetry as the front wheel comes free. Spin about the
                    // bike's direction, letting the loose hand lead the roll.
                    Vector3 away=Frame.right*.77f+Frame.forward*.63f;
                    Vector3 spin=Frame.forward*-5.25f+Frame.up*1.35f;
                    Vector3 centre=rig.Hips.position;
                    foreach(var part in Rider.GetComponentsInChildren<Rigidbody>())
                    {
                        if(part.isKinematic) continue;
                        Vector3 lever=Vector3.ClampMagnitude(part.worldCenterOfMass-centre,1.1f);
                        part.linearVelocity+=away*1.57f+Vector3.up*1.48f+Vector3.Cross(spin,lever);
                        part.angularVelocity+=spin;
                    }
                }
                StartCoroutine(TipOver(bodyOut));
            }
            else
            {
                Rider.gameObject.SetActive(false);
                Frame.localRotation = Base * Quaternion.Euler(0, 0, -66f);
            }
            // These are static art renderers. The stock vehicle wreck owns
            // smoke, blast, lifetime and sinking from here on.
            foreach (var r in Frame.GetComponentsInChildren<MeshRenderer>())
            {
                var block = new MaterialPropertyBlock();
                r.GetPropertyBlock(block);
                block.SetColor("_BaseColor", new Color(.16f, .15f, .14f, 1f));
                block.SetColor("_EmissionColor", Color.black);
                r.SetPropertyBlock(block);
            }
        }
    }
}

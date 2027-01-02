using System.Collections.Generic;
using OpenZ.Sim;
using UnityEngine;

namespace OpenZ
{

    /// <summary>
    /// Renders one sim unit: continuous sim position on the terrain, heading from the velocity, robot animation
    /// (idle / walking / run_forward / shooting / grenade_throw) at Zod's speed ratio (SpeedOffsetPercent), owner colour,
    /// turret / cannon aim at the attack target, and Zod's client deaths (zrobot.cpp:369-378): blown through the air after a
    /// missile hit, melted after a flame hit, else a death animation; vehicles and cannons leave a burnt wreck that sinks.
    /// slew to their target, jeeps lean into turns, weave and bounce, moving vehicles kick up dust. A tank's turret flies
    /// off on death and lands exactly where Zod's turret debris missile explodes. Units keep a little space: a view-side
    /// separation pushes overlapping units apart (Zod's sim lets them overlap; the sim positions stay untouched).
    /// </summary>
    [DefaultExecutionOrder(60)]   // after CombatView, so a death seen this frame animates instead of vanishing
    public partial class UnitView : MonoBehaviour                                                  // deaths_mech_v1: + UnitView.Deaths.cs
    {
        public ZObject Obj { get; private set; }
        ZGame game;
        Animator anim;
        TeamPaint paint;
        Transform turret, muzzle; Quaternion turretRest;
        string state;
        float yaw, yOffset, formation, throwUntil, upWeight; string upState;
        SkinnedMeshRenderer skin; MaterialPropertyBlock bandBlock; WeaponHold hold;
        static readonly int AccentLoId = Shader.PropertyToID("_AccentLo"), AccentHiId = Shader.PropertyToID("_AccentHi");
        Vector3 disp, dispVel; bool dispInit;                                                   // smoothed robot display position
        // minimum dwell, not every flicker of the sim's IsMoving (Zod's 1 s ScuffleUnits nudges, squad stops, spacing pushes)
        // minimum dwell, not every flicker of the sim's IsMoving (Zod's 1 s ScuffleUnits nudges, squad stops, spacing pushes)
        bool walkShown, sepTouch; float gaitT = 10f, plantedTime;
        const float WalkOn = 0.3f, WalkOff = 0.15f, MinStand = 0.25f, MinWalk = 0.45f;          // drawn root speed (m/s); dwell (s)

        // (Sim/ZSeparation.cs Gate: queue / hold / sidestep, PushApart, Unstack, regroup) a walking robot's drawn body often
        // creeps or stops while Zod's Dx/Dy stays set, and the legs read that sim velocity: full strides on a creeping body,
        // walk <-> run flicker, a body turning to one-tick sidestep headings. The legs now read the DRAWN body only: stride = its
        // real step speed (slew-limited), gait = its speed with hysteresis, facing = its low-passed direction; a standing robot
        // ignores sim jostle below StandHold (m). Vehicles: HullSteer (path-following hull, dead zone, hold, commit).
        public static float StandHold = 0.12f, BodyTau = 0.2f, FaceMin = 0.25f, FaceDead = 6f, StrideSlew = 6f;
        /// <summary>The BS-01 walking clip's own ground speed at 1x and model scale 1 (m/s), measured in Play by RobotLegIK's stride probe.</summary>
        public static float WalkStrideMps = 0.922f;
        /// <summary>The walking clip's steady-stance foot speed in humanoid units per second at 1x (walking_legfix.anim: 0.885 hu/s both feet;
        /// run_forward 1.573 = 1.78x, the existing /1.8): x Animator.humanScale x the animator's scale = its real ground speed (grunt 1.23 m/s).
        /// The first probe value (0.922 m/s) was biased low by end-of-swing glide frames.</summary>
        public static float WalkStrideHu = 0.885f;
        Vector3 lastDisp, bodyVel; float strideSpeed; bool runShown;
        HullSteer hullSteer;
        static readonly Vector2[] Slots = { Vector2.zero, new Vector2(-1.15f, -1.3f), new Vector2(1.15f, -1.3f), new Vector2(0f, -2.6f) };
        const float TurnRate = 400f;
        float modelYaw;
        VehicleMotion motion; float animMul = 1f, animOffset;
        // recoil (shooter-project live-motion.mjs recoilEnvelope): weapon kicks back, barrels slide, the body jolts
        float shotAge = 10f, fireAnimUntil;
        Transform weapon; Vector3 weaponRest; Vector3 turretRestPos;
        readonly List<(Transform t, Vector3 rest)> barrels = new List<(Transform, Vector3)>();
        bool IsTough => Obj.Type == "tough";
        static float Recoil(float age) => age < 0 || age > 1 ? 0 : (1 - Mathf.Exp(-age / 0.018f)) * Mathf.Exp(-age / 0.23f) * 1.5f;
        float turretAim; bool turretInit; float lean, prevYaw, swerve, bounceT, dustT;
        Quaternion tilt = Quaternion.identity;
        Vector3 basePos, sepOffset, sepCorr; float radius, weight, maxSep; float bandH = -1f;
        static readonly List<UnitView> Live = new List<UnitView>(); static int lastSolve = -1;
        static bool[] sepOn = new bool[256];
        static int[] separationNext = new int[256];
        static Vector2Int[] separationCells = new Vector2Int[256];
        static readonly Dictionary<Vector2Int, int> separationGrid = new Dictionary<Vector2Int, int>();
        static readonly List<int> separationNeighbors = new List<int>();
        /// <summary>Static view obstacles (x, z, radius; radius 0 = gone): L17 lamp posts stand on walkable Zod tiles, so robots
        /// </summary>
                // Obstacles are registered in a stable order. Lamps, fuel banners and
        // destructible scenery invalidate that order on every insert or removal.
        // Query a single bucket in both separation solvers. Never use visibility
        // to decide whether a soldier can pass an obstacle.
        public sealed class FixtureDiscs : System.Collections.ObjectModel.Collection<Vector3>
        {
            readonly List<Vector3> all;
            readonly Dictionary<long, List<Vector3>> cells = new Dictionary<long, List<Vector3>>();
            readonly List<List<Vector3>> pool = new List<List<Vector3>>();
            long built = -1;
            bool indexed;
            public long Revision { get; private set; }

            internal FixtureDiscs() : base(new List<Vector3>()) => all = (List<Vector3>)Items;
            protected override void InsertItem(int i, Vector3 v) { base.InsertItem(i,v); Revision++; }
            protected override void SetItem(int i, Vector3 v) { base.SetItem(i,v); Revision++; }
            protected override void RemoveItem(int i) { base.RemoveItem(i); Revision++; }
            protected override void ClearItems() { base.ClearItems(); Revision++; }

            static long FixtureKey(int x,int z) => ((long)x << 32) ^ (uint)z;
            const float BodyPad = 2f;
            static int Cell(float p) => Mathf.FloorToInt(p * .125f);
            void Index()
            {
                built = Revision;
                indexed = false;
                cells.Clear();
                int used = 0;
                for (int k = 0; k < all.Count; k++)
                {
                    var p = all[k];
                    if (p.z <= 0f) continue;
                    if (!(p.z < 24f && Mathf.Abs(p.x) < 1e5f && Mathf.Abs(p.y) < 1e5f)) return;
                    float r = p.z + BodyPad + .125f;
                    int x1 = Cell(p.x + r), y1 = Cell(p.y + r);
                    for (int x = Cell(p.x - r); x <= x1; x++)
                    for (int y = Cell(p.y - r); y <= y1; y++)
                    {
                        long key = FixtureKey(x,y);
                        if (!cells.TryGetValue(key, out var list))
                        {
                            if (used == pool.Count) pool.Add(new List<Vector3>(4));
                            list = pool[used++];
                            list.Clear();
                            cells.Add(key,list);
                        }
                        list.Add(p);
                    }
                }
                indexed = true;
            }

            internal void Push(UnitView a, Vector3 pa)
            {
                var candidates = all;
                if (all.Count > 10 && a.radius >= 0f && a.radius * .7f <= BodyPad &&
                    Mathf.Abs(pa.x) < 1e5f && Mathf.Abs(pa.z) < 1e5f)
                {
                    if (built != Revision) Index();
                    if (indexed && !cells.TryGetValue(FixtureKey(Cell(pa.x),Cell(pa.z)),out candidates)) return;
                }
                for (int k = 0; k < candidates.Count; k++)
                {
                    var o = candidates[k]; if (o.z <= 0f) continue;
                    float dx = pa.x - o.x, dz = pa.z - o.y, rr = o.z + a.radius * 0.7f;
                    float sq = dx * dx + dz * dz; if (sq >= rr * rr) continue;
                    float dist = Mathf.Sqrt(sq); var dir = dist > 1e-4f ? new Vector3(dx / dist, 0, dz / dist) : Vector3.right;
                    a.sepCorr += dir * (rr - dist); a.sepTouch = true;
                }
            }
        }
        public static readonly FixtureDiscs Obstacles = new FixtureDiscs();
        internal Animator OzAnim => anim;
        internal bool ozUnseen, ozBodyOff;
        internal float ozUnseenAt = -1;
        internal int ozAwakeUntil;
        internal Renderer[] ozShRs;
        internal UnityEngine.Rendering.ShadowCastingMode[] ozShModes;
        internal AnimatorCullingMode ozCullBefore;
        Transform tossed; Vector3 tossFrom, tossTo, tossAxis; float tossT, tossDur = -1, tossSpin, tossApex; bool tossLanded;
        const float TossEaseSeconds = 0.6f, TossEaseShare = 0.3f;                                       // the last 0.6 s of the flight, or 30 % of a shorter one: the wild spin eases into the pose it lands in
        bool tossEasing; float tossEaseAt; Quaternion tossEaseFrom, tossEaseFix, tossEaseRest;
        OzHovercraftView hover;
        UnitAim gunAim; bool popping; float heading;                                             // combatview: gun aim, removal pop, path heading
        public BS01Stance Stance => stance;                                                        // robot_models_v2 review: RobotLegIK lets a kneeling / prone sniper's legs go
        double clearPx;                                                                            // robot_models_v2 review: v3 body building clearance (px)
        BS01Stance stance;                                                                        // robot_models_v2: sniper kneel / prone, tough prepare / aim / fire, psycho burst shake
        /// <summary>robot_models_v2: UnitAim holds a rocket while the Tough's tough_prepare still lowers the tube onto the target.</summary>
        public bool StanceHoldsFire => (stance && stance.HoldsFire) || ToughAimEase.HoldsFire(this);   // K324: also while a Tough's drawn tube still turns onto its aim (View/ToughAimEase.cs)
        // crews_v1: a cannon on one of Zod's 4 fort turret spots (bfort.cpp:534-548) is drawn exactly on its tower pad, on the ring
        // mount (TowerMounts), never on the terrain under its sim centre (that was 3.7 m off the pad and inside the fort)
        int towerState, towerPad = -1, towerTries; Transform towerFort; Vector3 towerAxis;
        int towerLocX, towerLocY;
        /// <summary>crews_v1: this cannon stands on a fort tower pad (BoardingView, SelectionOverlay, CombatView read it).</summary>
        public bool OnTower => towerState > 0 && towerFort;
        public Transform TowerFort => towerFort;
        /// <summary>crews_v2: the tower pad index (TowerMounts.PadLocal) of a tower gun.</summary>
        public int TowerPad => towerPad;

        bool IsTank => Obj.Type == "light" || Obj.Type == "medium" || Obj.Type == ZMTank.Type || Obj.Type == "heavy" || OzBigTanks.Is(Obj.Type);   // 1.5 DV180 / DV181   // DV145 the medium tank (Sim/ZMTank.cs)
        float HullRate => Obj.Kind == ZKind.Robot ? TurnRate : VehicleSlip.Enabled ? VehicleSlip.RateOf(Obj.Type) : (Obj.IsGeneralBike || Obj.Type == "jeep") ? 380f : 150f;   // vehicles_nb_v1 NB21: per chassis
        float TurretRate => Obj.Type == "jeep" ? 420f : Obj.Kind == ZKind.Cannon ? 140f : 110f;

        enum Death { None, Anim, Airborne, Melt, Wreck, Gone, Ragdoll, LavaMelt, Evil }   // DV152: LavaMelt (UnitView.LavaMelt.cs)
        RobotRagdoll ragdoll;
        Death death; float deathT; Vector3 deathFrom, deathTo, spinAxis; float smokeT;

        public bool Dying => death != Death.None;
        internal float DebugModelYaw => modelYaw;
        /// <summary>Seconds since this unit died (0 while it lives).</summary>
        public float DeadFor => death != Death.None ? deathT : 0f;
        /// <summary>ui_combat_v1: Time.time of the last shot this view showed (OnFire). BoardingView's hatch commander fires with it.</summary>
        public float LastFireAt { get; private set; } = -100f;

        public void Bind(ZGame g, ZObject o)
        {
            game = g; Obj = o;
            OzHeavy1996Model.Fit(this, o);
            OzClassicMlrsModel.Fit(this, o);
            OzFlameTankView.Fit(this, o);
            if(o.Type=="grunt") OzFpsView.WarmGrunt();
            hover = o.IsHovercraft ? GetComponent<OzHovercraftView>() : null;
            anim = GetComponentInChildren<Animator>();
            paint = GetComponent<TeamPaint>();
            if (g.World?.Map.skirmish == true || OpenZ.Multiplayer.DuelRuntime.Active)
            {
                if (!paint) paint = gameObject.AddComponent<TeamPaint>();
                if (paint.Team != o.Owner) paint.Team = o.Owner;
                else paint.Apply();
            }
            // unit models have their front (head, rifle, gun, barrel, muzzle) at -z: the view's yaw means "front direction", so
            // those models are drawn 180 deg around; keep the placed look at bind (U3/U4 bug: they drove and aimed backwards)
            modelYaw = hover ? 180f : UnitAim.ModelYaw(gameObject, o, 180f);                                            // every unit model (robot rifle/head, mech gun, vehicle muzzles) faces -z; unsplit imported cannons +x (combatview)
            yaw = transform.eulerAngles.y - modelYaw;
            heading = yaw;
            yOffset = o.Kind == ZKind.Robot ? (o.Type == "laser" && !GetComponent<RobotV3>() ? -0.08f : -0.03f) : -0.01f;
            foreach (var t in GetComponentsInChildren<Transform>(true))
            {
                if (!turret && (t.name.Contains("TurretYaw") || t.name == "MechWaistYaw")) turret = t;
                if (t.name == "Muzzle" || t.name == "BazookaMuzzle" || t.name == "RifleMuzzle") muzzle = t;          // sockets, not mesh parts
                else if (!muzzle && t.name.Contains("Muzzle") && !t.name.Contains("_")) muzzle = t;
            }
            if (turret && o.Kind == ZKind.Cannon) GunChairDebris.BraceSeat(turret, o.Type);
            if (turret) { turretRest = Quaternion.Inverse(transform.rotation) * turret.rotation; turretRestPos = turret.localPosition; }
            foreach (var t in GetComponentsInChildren<Transform>(true))
            {
                if (!weapon && (t.name == "Rifle_Heavy" || t.name == "Bazooka")) { weapon = t; weaponRest = t.localPosition; }
                if (t != turret && (t.name.Contains("Recoil") || t.name.Contains("Barrel"))) barrels.Add((t, t.localPosition));
            }
            if (anim) { anim.cullingMode = AnimatorCullingMode.CullUpdateTransforms; SetState("idle", 0f); }
            if (anim && o.Kind == ZKind.Robot) RobotLegIK.Attach(anim);                            // legs_rootcause: feet on the clips' own foot goals, knees forward (BS-01 humanoid only)
            radius = o.Kind == ZKind.Robot ? (o.Type == "tough" ? 0.95f : 0.8f) : o.Kind == ZKind.Cannon ? 1.5f : 1.95f;
            if (o.Kind == ZKind.Robot) { radius = RobotV3.ViewRadius(this, radius); clearPx = RobotV3.ClearancePx(this, radius); }   // robot_models_v2 review: v3 body width
            skin = o.Kind == ZKind.Robot ? GetComponentInChildren<SkinnedMeshRenderer>() : null;
            if (o.Kind == ZKind.Robot) hold = WeaponHold.Attach(gameObject);
            stance = o.Kind == ZKind.Robot ? GetComponent<BS01Stance>() : null;                        // robot_models_v2
            if (stance) stance.Bind(this, o, anim);
            if (!hover && o.Kind == ZKind.Vehicle) WheelSplit.Apply(gameObject, o.Type);                                // vehicles_nb_v1 NB23: APC / crane wheels cut out to spin (before VehicleMotion scans)
            if (!hover && o.Kind == ZKind.Vehicle) { motion = GetComponent<VehicleMotion>(); if (!motion) motion = gameObject.AddComponent<VehicleMotion>(); }
            // no lockstep squads: each robot gets its own animation phase and a few percent of speed (seeded by id)
            animMul = 1f + ((o.Id * 0.6180339f) % 1f - 0.5f) * 0.08f;
            animOffset = (o.Id * 0.3819660f) % 1f * 0.6f;
            weight = o.Kind == ZKind.Cannon ? 0f : o.Kind == ZKind.Robot ? 1f : 0.35f;
            if (o.Kind != ZKind.Robot)
            {
                // ~1.7 m from its centre), not a fixed guess
                var rs = GetComponentsInChildren<Renderer>(); if (rs.Length > 0)
                {
                    var bb = rs[0].bounds; foreach (var r in rs) if (!(r is ParticleSystemRenderer) && !(r is TrailRenderer) && !(r is LineRenderer)) bb.Encapsulate(r.bounds);
                    float half = Mathf.Max(bb.extents.x, bb.extents.z);
                    radius = Mathf.Clamp(half * (o.Kind == ZKind.Cannon ? 0.95f : 0.8f), radius, 3f);
                    radius = OzGun.ViewRadius(this, o, OzMlrs.ViewRadius(this, o, OzHeavyTank.ViewRadius(this, o, radius)));      // 1.2 item 110: heavy tank v2 keeps v1's footprint (its longer barrels left out); 1.2 v2 units: the MLRS v2 too (its rear plate left out); the gun v2 keeps robots clear of its chair's sweep (View/OzGun.cs)
                }
            }
            maxSep = o.Kind == ZKind.Robot ? 3.2f : 3.0f;                                                    // enough to walk clear of a cannon; long trucks need 3 m
            // (zserver.cpp:623-657) and only spreads it by walking; a minion born on its leader starts at its formation slot
            // (zserver.cpp:623-657) and only spreads it by walking; a minion born on its leader starts at its formation slot
            // (view only, eases back as the sim's own 14 px spacing takes over), so the squad never reads as one blob
            if (o.IsMinion && o.Leader != null && Mathf.Abs(o.LocX - o.Leader.LocX) + Mathf.Abs(o.LocY - o.Leader.LocY) <= 4)
            {
                var sl = Slots[Mathf.Min(o.MemberIndex, Slots.Length - 1)];
                sepOffset = new Vector3(sl.x, 0f, sl.y) * 0.85f;
            }
            swerve = (o.Id * 0.618f) % 1f * 6.28f;
            if (!Live.Contains(this)) Live.Add(this);
            UnitLookMotionGate.KeepSkinnedCrisp(gameObject);                                             // a skinned body never smears under the motion blur option
            if (o.Kind == ZKind.Cannon) ToyBarrels.Apply(gameObject, o.Type);                            // crews_v2: fat toy howitzer barrel (before UnitAim)
            if (o.Kind == ZKind.Cannon) GunNose.Apply(gameObject, o.Type);                               // bundle_main_H2: chunky rounded muzzle collar on the gun (before UnitAim)
            if (o.Kind == ZKind.Vehicle && o.Type == "apc") { ApcDome.Ensure(this); ApcRearDoor.Ensure(this); ApcSideHatches.Ensure(this); }   // bundle_exe2_gameplay (10): side firing hatches                         // bundle_main_H2 ZF21: the APC roof dome
            if (o.Kind == ZKind.Cannon) ResolveTower();                                                 // crews_v1: tower size before UnitAim measures the gun
            gunAim = hover ? null : UnitAim.Attach(this, o);
            if (o.Kind == ZKind.Robot && !o.IsHero) OzRobotStyle.Attach(gameObject, o.Type);                                                            // combatview: guns point where they shoot
            BindFortDefender();                                                                          // fort_defender_v1 DV41: on the fort roof (UnitView.FortDefender.cs)
            Sync(1f);
            UnitLookMotionGate.KeepUnitCrisp(gameObject);                                               // a living unit never blurs: hull, turret, wheels, guns, kit (parts thrown at its death are switched back by the thrower)
            if (paint && o != null && o.IsRobot) paint.Apply();                                          // the robots' team paint gain needs the bound unit: a robot built by a factory is painted before it is bound
            ExitGrowBind();                                                                              // bundle_bugs_visual (16): born inside a factory = 87 %, grows out of the door
        }

        // ------------------------------------------------------------------ points for FX
        // Read the displayed pose before entering first person. Mesh forward
        // differs across kits. Infantry can aim across their walking direction
        // and a tank's turret can face away from its chassis.
        internal float FacingForSight(Vector3 barrel)
        {
            if (Obj.IsGeneralBike) return Obj.BikeYaw;
            if (Obj.Kind == ZKind.Robot)
            {
                if (!gunAim || !gunAim.TryAimDirection(out barrel)) return yaw;
            }
            else if (gunAim && !Obj.IsHovercraft)
                barrel = gunAim.RecoilDirection(barrel);
            barrel.y = 0f;
            return barrel.sqrMagnitude < 1e-5f ? yaw : Mathf.Atan2(barrel.x, barrel.z) * Mathf.Rad2Deg;
        }

        internal Transform ActiveBarrel => gunAim ? gunAim.ActiveBarrel : null;
        public Vector3 MuzzlePos()
        {
            if (OzFpsView.TryOrigin(this,out var atEye)) return atEye;
            return WorldMuzzlePos();
        }
        internal Vector3 WorldMuzzlePos()
        {
            if (Obj!=null && Obj.Type=="pyro" && TryGetComponent<OzRobotStyle>(out var burner) && burner.PyroMouth(out var flame))return flame;
            if (Obj!=null && Obj.IsGeneralBike && TryGetComponent<OzGeneralBikeView>(out var bike) && bike.Prop) return bike.PropPoint;
            if (Obj!=null && Obj.Type=="psycho" && TryGetComponent<OzPsychoGun>(out var rotary) && rotary.Active) return rotary.Mouth();
            if (CraneMuzzle(out var cm)) return cm;                                                    // vehicles_nb_v1 NB24: the crane's hatch driver's rifle
            if (gunAim && gunAim.TryMuzzle(out var gm)) return gm;                                     // combatview: the aimed (next) barrel
            if (muzzle) return muzzle.position;
            float k = OzVehicleScaleTest.Of(this), h = Obj.Kind == ZKind.Robot ? 1.25f * OzRobotScale.Of(this) : Obj.Kind == ZKind.Cannon ? 1.3f : 1.45f * k, f = Obj.Kind == ZKind.Robot ? 0.55f * OzRobotScale.Of(this) : 1.2f * k;   // 1.3 item 36: x the owner's vehicle scale test (1 for players)
            Vector3 fwd = Quaternion.Euler(0, AimYaw(), 0) * Vector3.forward;
            return transform.position + Vector3.up * h + fwd * f;
        }
        public Vector3 AimPos() => transform.position + Vector3.up * (Obj.Kind == ZKind.Robot ? 0.95f * OzRobotScale.Of(this) : 1.0f * OzVehicleScaleTest.Of(this));   // 1.3 item 36: the aim point stays on the drawn hull (1 for players)

        float AimYaw()
        {
            var t = Obj.AttackObject;
            if (t == null || t.Destroyed) return yaw;
            return YawToward(t);
        }

        float YawToward(ZObject t)
        {
            var tp = game.CenterWorld(t, false); var d = tp - transform.position;
            return Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
        }

        /// <summary>motion_v1: vehicle hull yaw (HullSteer): follows the smoothed sim path with a dead zone, a minimum hold and a
        /// manoeuvre commit; stays still while the turret tracks (UnitAim keeps the turret's world bearing while the hull turns).</summary>
        float SteerHull(bool moving, bool engaged, float dt)
        {
            if (hullSteer == null) hullSteer = new HullSteer(yaw);
            return hullSteer.Step(Obj, moving, engaged ? AimYaw() : float.NaN, HullRate, Obj.IsGeneralBike || Obj.Type == "jeep", dt);
        }

        public void OnGrenadeThrow() { throwUntil = Time.time + 1.1f; }                               // combatview: the whole 1.2 s throw (release .56 s)

        /// <summary>A shot left this unit (hitscan or missile): recoil, and the Tough's bazooka_fire.</summary>
        public void OnFire()
        {
            if (Obj != null && Obj.Kind == ZKind.Vehicle && (Obj.Type == "crane" || Obj.ApcDriverUp)) { LastFireAt = Time.time; return; }   // vehicles_nb_v1 NB24: the hatch driver's rifle (DV31): no hull jolt; DV87: the APC's lone driver in the roof hatch too
            if (QuietStopFire()) return;                                                                 // vehicle_exit_jump2 A: a held shot of an emptied vehicle: its barrel slides, its hull does not jolt (View/UnitView.QuietStop.cs)
            shotAge = 0f; LastFireAt = Time.time;
            if (gunAim) { gunAim.OnFire(); HeavyBarrelKick(); }                                        // combatview: barrel recoil, spin-up, next barrel; vehicles_nb_v1 NB6: hull rocks to the barrel's side
            if (stance && stance.OnFire()) return;                                                     // robot_models_v2: the stance plays the kneel / prone / tough fire clip
            if (IsTough && anim)
            {
                fireAnimUntil = Time.time + 0.9f;
                if ((Obj.IsMoving || walkShown) && anim.layerCount > 1) { anim.CrossFadeInFixedTime("up_bazooka_fire", 0.05f, 1, 0f); upState = "up_bazooka_fire"; }   // fires on the move (take2 legs verify: the SHOWN gait, as Sync plays it)
                else { anim.speed = animMul; anim.CrossFadeInFixedTime("bazooka_fire", 0.05f, 0, 0f); state = "bazooka_fire"; }
            }
        }

        void ApplyRecoil(float dt)
        {
            shotAge += dt;
            if (hover) return;
            float r = Recoil(shotAge);
            var front = Quaternion.Euler(0, yaw, 0) * Vector3.forward;
            if (weapon) weapon.localPosition = weaponRest;
            bool gunRig = gunAim && gunAim.HasRig;                                                       // combatview: UnitAim slides the barrels along their axis
            if (turret && (!gunRig || Obj.Type == "heavy" || HeavyRecoil.Types.Contains(Obj.Type))) turret.localPosition = turretRestPos;    // mlrs_heavy_v1: the heavy's turret shoves too; 1.2 v2 units: the light tank's head kicks too (HeavyRecoil)
            if (!gunRig) foreach (var (t, rest) in barrels) if (t) t.localPosition = rest;
            if (HeavyHullRecoil(dt)) return;                                                             // 1.2 items 132 / 132b: the heavy's eased head kick + body rock (View/HeavyRecoil.cs); below = the switch-off path
            if (r <= 0.001f) return;
            if (Obj.Kind == ZKind.Robot)
            {
                if (weapon) weapon.position -= (Quaternion.Euler(0, AimYaw(), 0) * Vector3.forward) * r * (IsTough ? 0.12f : 0.07f) * RecoilFeel.Weapon(Obj.Type);
                transform.position -= front * r * (IsTough ? ToughKick.BodyJolt(this, 0.06f) : Obj.Type == "pyro" ? 0.01f : 0.03f) * RecoilFeel.Body(Obj.Type);   // K307: a Tough's boots stay planted, his kick is drawn by View/ToughKick.cs   // shoulder jolt (pyro_fire_v2: a flamer barely kicks; ~4.6 drawn shots/s made it shake)
                RecoilRock(r);
                return;
            }
            var aim = Quaternion.Euler(0, turret ? turretAim : yaw, 0) * Vector3.forward;
            if (gunRig) aim = gunAim.RecoilDirection(aim);                                               // the hull jolts against the real barrel
            if (turret && !gunRig) turret.position -= aim * r * (Obj.Kind == ZKind.Cannon ? 0.2f : 0.3f);      // tank turret slides back (the shooter project: recoil x .52 on the yaw joint)
            if (!gunRig) foreach (var (t, _) in barrels) if (t) t.position -= aim * r * 0.35f;                    // barrels recoil
            // .09 rad + .13 m back, MLRS .14 rad); the heavy dips on a damped spring and rocks back once (~5 deg at .15 s, -1.2 at .5 s)
            // .09 rad + .13 m back, MLRS .14 rad); the heavy dips on a damped spring and rocks back once (~5 deg at .15 s, -1.2 at .5 s)
            bool heavyHull = Obj.Type == "heavy" || Obj.Type == OzBigTanks.Mammoth;   // 1.5 DV180 / DV181: the Mammoth's hull rocks on the heavy's spring
            if (heavyHull && turret && gunRig) turret.position -= aim * r * 0.12f;                   // the turret shoves on its ring
            float hullTilt = heavyHull ? 5.2f * 1.5f * Mathf.Exp(-shotAge / 0.35f) * Mathf.Sin(shotAge * 9f) : r * (Obj.Type == "missile_launcher" ? 4f : 2.5f);
            float hullK = OnTower ? 1f : RecoilFeel.Hull(Obj.Type, Obj.Kind), tiltK = OnTower ? 1f : RecoilFeel.HullTilt(Obj.Type, Obj.Kind);   // leftovers_batchc VX53
            transform.position -= aim * r * (heavyHull ? 0.13f : 0.08f) * hullK;                     // the hull jolts
            transform.rotation = Quaternion.AngleAxis(hullTilt * tiltK, Vector3.Cross(Vector3.up, aim)) * transform.rotation;
        }
        public void SetOwner(Team t) { if (paint && paint.Team != t) { if (!OzVehicleColourFill.Begin(this, paint, t)) paint.Team = t; } else if (paint) paint.StepFill(); }   // 1.5 vehicle_colour_fill: a vehicle's or gun's colour fills over 0.4 s (View/OzVehicleColourFill.cs)

        // ------------------------------------------------------------------ death
        internal void KeepFirstPersonGrip()
        {
            if(hold && !Dying && !reactFrozen)
            {
                hold.KeepGrip();
            }
        }

        internal void SaveFirstPersonGrip()
        {
            if(hold && !Dying) hold.SaveGrip();
        }
        // ------------------------------------------------------------------ death
        public void Die(bool fire, bool missile, Vector3 blast) => Die(fire, missile, blast, -1, 1f);

        /// <summary>deaths_mech_v1: killerId seeds the pop variant (Zod rand() % 4) and the Shares mix; proximity = how close to the
        /// blast centre (CombatView.BlastNear, 1 .. 1.6).</summary>
        public void Die(bool fire, bool missile, Vector3 blast, int killerId, float proximity = 1f)
        {
            if (death != Death.None) return;
            if (FortDefenderDropsIn()) return;                                                         // fort_defender_v1 DV41: shot while half down the well
            bool hatchBody = BoardingView.HatchExitDies(this, ref fire);                               // 1.4 DV171 fix round 5: a driver killed while he climbs out of a tank: his own model drawn in his figure's place first; on its hull a deck under him (View/BoardingView.VehicleExit.cs)
            OpenZPyroFire.HeatDeath(this); OzBizonWade.Death(this);   /* 1.5 DV192 amended N12b (kit sim_notes11): the Bizon's lava glow off before any copy of its blocks */
            AnticCancel("death", true);                                                                 // robot antics: props off, the weapon back before the death pose / pop
            if (TryGetComponent(out RobotWeaponPose wpose)) wpose.BeforeDeath();                       // weapons_v2: ragdoll from the kneeling / lying pose
            if (hold) hold.Suspended = true;
            if (reactKind != 0) { DeathWinsEnd(); EndReaction(); DeathWinsGripOff(); }                                       // vehicle_exit_gun 2b: a reaction frozen at his death event ends here, before the death's own push (nothing added to it; View/UnitView.DeathWins.cs); u2_followups: the gun grip stays off on the dying body (View/UnitView.DeathOwns.cs)
            deathT = 0; deathFrom = transform.position;
            if (Obj != null) OzGlowFade.Begin(gameObject, Obj.Kind != ZKind.Robot);                      // its glows fade out and stay off on the body (a wreck: the team glow of its paint)
            OzDeathTrace.Died(this, fire, missile, blast);
            if (Obj.Kind == ZKind.Robot)
            {
                // deaths_mech_v1: Zod's client rule (zrobot.cpp:369-378): a splash hit in the last 1.5 s -> the body flies (ragdoll +
                // Zod's 3.5-4.4 s flight, RagdollFlight), a flame -> melt, every other kill -> one of four pop deaths (RobotPopDeath);
                // picked deterministically from the robot and killer ids (RobotDeathRule), on the blast / kill frame
                var killer = killerId >= 0 ? game.World.GetAny(killerId) : null;
                var kind = RobotDeathRule.Pick(Obj.Id, killerId, killer != null ? killer.Type : null, fire, missile, out int variant);
                bool lavaBody = Obj.LavaKilled || Obj.InLava;                                               // 1.3 level 7: shot dead in lava it melts as well; the sim's flags are only read
                if (fdMan && kind == RobotDeathKind.Pop) kind = RobotDeathKind.Ragdoll;                     // fort_defender_v1 DV41: thrown off the roof deck (its pop bits would fall through it)
                if (OzFpsFeel.Features(Obj) && kind==RobotDeathKind.Pop) kind=RobotDeathKind.Ragdoll;
                if (hatchBody && kind == RobotDeathKind.Pop) kind = RobotDeathKind.Ragdoll;                // 1.4 DV171 fix round 5: on a tank's deck or in its hatch: thrown, as the fort defender (the pop bits would fall through the hull)
                if (!lavaBody && EvilZodShock(blast)) { Live.Remove(this); return; }                   // DV161: no ragdoll: arcs through his body, then it bursts (UnitView.EvilZod.cs)
                if (lavaBody) kind = RobotDeathKind.Melt;                                              // DV152: lava always melts (no pop, no ragdoll): the lava melt below
                if (!lavaBody && HeadshotDeath(blast, killerId)) { Live.Remove(this); return; }                       // DV116: a sniper's headshot: the head falls off, the body collapses (UnitView.Headshot.cs)
                uint fh = RobotDeathRule.Hash(Obj.Id, killerId, 4u);
                if (kind == RobotDeathKind.Pop && RobotPopDeath.Play(this, variant, blast, RobotDeathRule.Hash(Obj.Id, killerId, 3u)))
                {
                    Popped = true; OzDeathTrace.Mode(this, "pop " + variant);
                    Hide(); return;                                                                     // the model is gone at once
                }
                if (kind==RobotDeathKind.Ragdoll && OzFpsFeel.Features(Obj)) KeepFirstPersonGrip();
                if (kind==RobotDeathKind.Ragdoll && OzFpsFeel.Features(Obj) && OpenZFxPlayer.I)
                {
                    OpenZFxPlayer.I.Impact(transform.position+Vector3.up*1.04f,FxSurface.Metal,true);
                    OpenZFxPlayer.I.OrbitFlash(transform.position,RobotHeight(),transform.forward);
                }
                if (kind != RobotDeathKind.Melt && RobotRagdoll.CanStart() && (ragdoll = RobotRagdoll.Launch(gameObject, transform.position - blast, missile && RagdollFlight.ZodFlight ? 0.02f : RagdollStrength(missile, proximity),
                        missile ? Mathf.Clamp(proximity * 0.85f, 0.25f, 1.3f) : 1f, RobotDeathRule.Hash(Obj.Id, killerId, 9u))))
                {
                    death = Death.Ragdoll;
                    if (OzFpsFeel.Features(Obj)) ragdoll.OrbitTurn(transform.forward, transform.right, missile);
                    if (missile) RagdollFlight.Begin(gameObject, blast, fh, RobotHeight());
                    RagdollFlail.Begin(gameObject, missile ? 1f : 0.55f, fh);                                      // limbs flail in the air
                }
                else if (lavaBody) { death = Death.LavaMelt; BeginLavaMelt(fh); }                    // DV152: sags, glows white-hot and runs down into the lava (UnitView.LavaMelt.cs)
                else if (missile)
                {
                    death = Death.Airborne;
                    if (RagdollFlight.ZodFlight) { airT = 3.5f + 0.1f * (fh % 10u); airH = (1.3f + 0.01f * ((fh >> 4) % 200u)) * RagdollFlight.ApexPerRise * RobotHeight() / 3.5f; }   // Zod ERobotTurrent
                    else { airT = 1.0f + 0.04f * (fh % 10u); airH = 1.6f + 0.1f * ((fh >> 4) % 10u); }
                    var away = transform.position - blast; away.y = 0; if (away.sqrMagnitude < 0.01f) away = Random.insideUnitSphere; away.y = 0;
                    deathTo = transform.position + away.normalized * RagdollFlight.MaxLandM * (0.35f + 0.65f * ((fh >> 16) & 1023u) / 1023f);
                    deathTo = OzRockSolid.BodyLanding(transform.position, deathTo, airH, RobotHeight(), ref away);   // items 331 + 332: it lies on free ground (no rock)
                    deathTo = OzRestSurface.InsideMap(transform.position, deathTo);
                    deathTo.y = FortDefenderView.SurfaceY(new Vector3(deathTo.x, transform.position.y, deathTo.z), game.GroundY(deathTo.x, deathTo.z)) - 0.05f;   // fort_defender_v1: a roof under it
                    spinAxis = Vector3.Cross(Vector3.up, away.normalized);
                    if (anim) { anim.speed = 1; anim.CrossFadeInFixedTime("blast_airborne", 0.05f); }
                    OzBodySounds.FlightThrown(transform.position, deathTo, airT, airH, GetInstanceID());          // J15: the soft whoosh of the thrown body
                }
                else if (fire) { death = Death.Melt; if (anim) { anim.speed = 0.7f; anim.CrossFadeInFixedTime("death_side", 0.1f); } }
                else { death = Death.Anim; if (anim) { anim.speed = 1; anim.CrossFadeInFixedTime(Random.value < 0.5f ? "death_back" : "death_side", 0.1f); } }
                OzDeathTrace.Mode(this, death == Death.Ragdoll && missile && RagdollFlight.ZodFlight ? "ragdoll + Zod flight" : death.ToString());
            }
            else
            {
                BeginWreck();                                                                       // deaths_mech_v1: burn, sparks, flip / break, smoulder, fade (UnitView.Deaths.cs)
            }
            if (Obj.Kind == ZKind.Robot) Live.Remove(this);
        }

        /// <summary>Classic Z: the turret is blown up into the air, spinning, and crashes down. It lands where and when the
        /// sim's turret debris missile explodes (vlight.cpp:261-278: 40 HP r40, 3-4 s later, random spot nearby).</summary>
        void TossTurret()
        {
            ZMissile m = null;
            foreach (var x in game.World.PendingMissiles) if (x.debris && x.attackerId == Obj.Id) { m = x; break; }
            if (m == null) foreach (var x in game.World.QueuedMissiles) if (x.debris && x.attackerId == Obj.Id) { m = x; break; }   // deaths_mech_v1: died after ProcessMissiles this tick
            tossFrom = turret.position;
            if (m != null) { tossTo = ZGame.PxToWorld(m.x, m.y); tossDur = Mathf.Max(0.6f, OpenZFxPlayer.RealFlight((float)(m.explodeTime - game.World.Time), game.gameSpeed)); }   // deaths_mech_v1: sim s -> real s (lands on the sim's blast at any game speed)
            else { tossTo = transform.position + new Vector3(Random.Range(-4f, 4f), 0, Random.Range(-4f, 4f)); tossDur = 3.5f; }
            tossDur = GunSpinFlight(tossDur);                                                        // 1.3 item 17: the owner's alternative only (GunSpin.EndsSooner): the same start, a shorter flight (View/UnitView.GunSpin.cs)
            tossTo.y = game.GroundY(tossTo.x, tossTo.z) + 0.35f;
            if (OzWaterLanding.OpenWaterAt(tossTo, out float tossWater)) tossTo.y = tossWater + 0.1f;   // b27: over open water it comes down on the surface (the water landing rule takes it from there)
            tossApex = Mathf.Min(7f, 9.81f * tossDur * tossDur / 8f);                                // a real 3.5 s arc peaks at 15 m, out of the RTS view
            OzRockSolid.TurretLanding(Obj.Id, turret, tossFrom, ref tossTo, ref tossApex);                      // items 331 + 332: it lands on free ground (no rock), its arc clear of rocks
            tossed = turret; turret = null; tossed.SetParent(null, true);
            foreach (var r in tossed.GetComponentsInChildren<Renderer>()) r.motionVectorGenerationMode = MotionVectorGenerationMode.Object;
            tossAxis = Random.onUnitSphere; tossSpin = Random.Range(300f, 620f); tossT = 0; SetTossLanded(false); tossEasing = false;
            TossAimRest();                                                                           // open_fixes_2nov wreck_toss_landing: the pose it lands in now, the arc's end at its ground (UnitView.TossAim.cs)
            TossWholePlan();                                                                         // open_fixes_2nov update 1: the whole flight turns into that pose, the spin still slows into it (UnitView.TossWhole.cs)
            GunSpinNote(m, tossDur);                                                                 // 1.3 item 17: the check's record (View/UnitView.GunSpin.cs)
            FxManager.I?.Explosion(tossFrom, 1.2f);
        }

        void UpdateToss(float dt)
        {
            if (!tossed) return;
            tossT += dt;                                                                                // bundle_bugs_visual (8): keeps counting after the landing, else
            if (tossLanded) return;                                                                     // UpdateWreck's "landed + 3 s" never came and tank wrecks stayed forever
            float k = Mathf.Clamp01(tossT / tossDur);
            var p = Vector3.Lerp(tossFrom, tossTo, k); p.y += 4f * tossApex * k * (1 - k);
            tossed.position = p;
            if (k >= HeadOfferAt && tossHeadOffered != tossed) { tossHeadOffered = tossed; if (OzExpInGame.HeadApex(Obj, tossed, p)) { SetTossLanded(true); return; } }
            float easeLeft = tossDur - tossT;
            if (TossWholeStep(k)) { }                                                                    // open_fixes_2nov update 1: planned at the throw (UnitView.TossWhole.cs); else row 25's ease as before
            else if (!tossEasing && easeLeft > Mathf.Min(TossEaseSeconds, tossDur * TossEaseShare))
                tossed.rotation = Quaternion.AngleAxis(tossSpin * dt, tossAxis) * tossed.rotation;
            else
            {
                if (!tossEasing)
                {   // the pose it will lie in, picked once for the point it lands on; one fixed correction, so the turn can never flip side while it spins
                    tossEasing = true; tossEaseAt = tossT; tossEaseFrom = tossed.rotation;
                    if (!tossRestPicked)                                                                     // open_fixes_2nov: picked at the throw when its arc was aimed (TossAimRest)
                    {
                    var rest = Quaternion.Euler(Random.Range(-35f, 35f), Random.Range(0f, 360f), Random.Range(100f, 160f));   // lands on its side
                    tossEaseRest = OzTreeCrush.TurretPick(tossed, tossTo, rest, Obj);                       // item 360: it lies on the trees it fells, never through a standing one (OzTreeCrush.cs)
                    }
                    float spun = tossSpin * Mathf.Max(0f, easeLeft) / 3f;
                    tossEaseFix = tossEaseRest * Quaternion.Inverse(Quaternion.AngleAxis(spun, tossAxis) * tossEaseFrom);
                }
                float span = Mathf.Max(0.001f, tossDur - tossEaseAt), u = Mathf.Clamp01((tossT - tossEaseAt) / span), un = 1f - u;
                float deg = tossSpin * span * (1f - un * un * un) / 3f;                                     // the spin slows to nothing on the landing frame
                tossed.rotation = Quaternion.Slerp(Quaternion.identity, tossEaseFix, Mathf.SmoothStep(0f, 1f, u)) * Quaternion.AngleAxis(deg, tossAxis) * tossEaseFrom;
            }
            if (k >= 1)
            {
                SetTossLanded(true);
                OzTreeCrush.TurretFell(tossed, p, tossEaseRest, Obj);                                       // the trees it comes down on fall as it lands
                tossed.rotation = tossEaseRest;
                float duration = Mathf.Max(0.1f, tossDur);
                var velocity = (tossTo - tossFrom) / duration;
                velocity.y -= 4f * tossApex / duration;
                if (!HeadSolidLanding(p))
                    tossed.rotation = OzHeavyLanding.TurretRest(tossed, p, tossEaseRest, velocity);
                velocity.y = -4f * tossApex / duration;
                if (!HeadSolidWet() && (HeadSolidDry() || !OzWaterLanding.Enter(tossed, "turret", velocity, false, false)))
                    TossLanded(TossDustAt(p));
            }
        }

        internal bool CanRetire => death == Death.Gone && !gameObject.activeSelf &&
            Obj != null && Obj.Destroyed && !tossed && !fireLoopOn;

        public void Hide()
        {
            AnticCancel("removed", true);
            if (death != Death.Gone && game && Obj != null && Obj.Destroyed)
                game.QueueGoneView(this);
            death = Death.Gone;
            Live.Remove(this);
            if (tossed && !OzLavaMelt.PopWaits(tossed, null, true))
            {
                HeadRemoved(fading ? "wreck sank" : "view hidden");
                Destroy(tossed.gameObject);
            }
            gameObject.SetActive(false);
        }
        void SetTossLanded(bool landed)
        {
            tossLanded = landed;
            OzWreckTurretRest.Track(this, landed);
        }

        void OnDestroy()
        {
            ClearGhillie();
            AnticCancel("destroyed", true);
            Live.Remove(this);
            if (tossLanded) OzWreckTurretRest.Track(this, false);
            if (tossed)
            {
                HeadRemoved("view destroyed");
                Destroy(tossed.gameObject);
            }
            StopWreckFire(0.5f);
        }
        /// <summary>v1.3: bumped whenever a unit view is shown, hidden or destroyed (OnEnable / OnDisable): ZGame.LiveViews rebuilds
        /// its list of shown views on the next read after a change, and never otherwise.</summary>
        public static int LiveVersion;
        void OnEnable() { LiveVersion++; }
        void OnDisable() { LiveVersion++; }

        void UpdateDeath(float dt)
        {
            deathT += dt;
            switch (death)
            {
                case Death.Airborne:
                {
                    float T = airT; float k = Mathf.Clamp01(deathT / T);                            // deaths_mech_v1: Zod's 3.5-4.4 s (was 1.3 s)
                    var p = Vector3.Lerp(deathFrom, deathTo, k); p.y += Mathf.Sin(k * Mathf.PI) * airH;
                    transform.position = p;
                    if (k > 0.5f && LavaLanding(p)) break;                                  // 1.3 level 7: it came down in lava
                    if (k >= 1f) BodyGround(dt, true);
                    if (k >= 1f && deathT - dt < T) OzBodySounds.FlightLanded(p, deathFrom, deathTo, T, airH, GetInstanceID());   // J15: the metal body thud on its landing frame
                    if (k < 1) transform.rotation = Quaternion.AngleAxis(Mathf.SmoothStep(0, 1, k) * 100f, spinAxis) * Quaternion.Euler(0, yaw + modelYaw, 0);   // falls back, no spin
                    else if (deathT < T + 0.05f && anim && !bgAir) anim.CrossFadeInFixedTime("death_back", 0.05f);
                    if (deathT > T + 4.5f) PopAway();                                        // combatview: shooter-project pop, not a sink
                    break;
                }
                case Death.Melt:
                {
                    float k = Mathf.Clamp01(deathT / 2.7f);                          // 17 frames x 0.16 s
                    transform.localScale = OzRobotScale.Dying(this, new Vector3(1, Mathf.Lerp(1f, 0.12f, k), 1));   // 1.5 R3.25 (View/OzRobotScale.cs): it melts from its drawn size (the same vector at 100 %)
                    if (paint && k >= paint.Charred) paint.Charred = k;                      // pyro_fire_v2: the melt never un-chars a robot the fire already charred
                    BodyGround(dt, false);
                    if (k >= 1) Hide();
                    break;
                }
                case Death.LavaMelt: UpdateLavaMelt(dt); break;                                      // DV152 (UnitView.LavaMelt.cs)
                case Death.Evil: if (deathT > 6f) Hide(); break;                                     // DV161: OzEvilZodFx ends it long before
                case Death.Anim: BodyGround(dt, false); if (deathT > 5f) PopAway(); break;
                case Death.Ragdoll:                                                                     // corpse stays like Z's, then pops away (the shooter project)
                    if (RagdollInLava()) break;                                              // 1.3 level 7: thrown into lava, it melts there
                    if (deathT > 13f) PopAway();
                    break;
                case Death.Wreck: UpdateWreck(dt); break;                                           // deaths_mech_v1: burn, sparks, flip / break, fade (UnitView.Deaths.cs)
            }
        }

        /// <summary>
        /// the view hides.</summary>

        void PopAway()
        {
            if (popping) return;
            popping = true;
            if (ragdoll && !ragdoll.Frozen) ragdoll.Freeze();
            Vector3? ground = null;
            if (Obj.Kind == ZKind.Robot)
                foreach (var t in GetComponentsInChildren<Transform>())
                    if (t.name == "mixamorigHips") { var h = t.position; ground = new Vector3(h.x, FortDefenderView.SurfaceY(h, OzRockBody.CorpseFloor(gameObject, h, game.GroundY(h.x, h.z))), h.z); break; }   // fort_defender_v1: on a fort roof
            if (Obj.Kind != ZKind.Robot && FxManager.I) FxManager.I.Dust(transform.position + Vector3.up * 0.5f, 0.8f);
            if (tossed) PopOut.Begin(tossed, PopOut.Style.Debris, null, false, false);
            PopOut.Begin(transform, Obj.Kind == ZKind.Robot ? PopOut.Style.Corpse : PopOut.Style.Debris, Hide, false, true, ground);
        }

        void Sink(float t, float depth)
        {
            transform.position += Vector3.down * depth * Time.deltaTime / 3f;
            if (t > 3f) Hide();
        }

        // ------------------------------------------------------------------ per frame
        /// <summary>
        /// is built at the root where it is drawn this frame (placed in LateUpdate, every boot was drawn a frame's root step off its pin).
        /// Deaths / removals keep their LateUpdate handling after CombatView (a unit removed this frame is skipped here).</summary>
        public static bool SyncInUpdate = true;
        int syncedFrame = -1;
        int poseAttemptFrame = -1;
        float deferredPoseTime;
        float outsideSince = -1f;
        // 1.6 kit perf16_far_units (View/OzFarUnits.cs): written by OzFarUnits at LateUpdate order 55; Sync's skipped time
        [System.NonSerialized] public bool ozFar; [System.NonSerialized] public float ozOutAt = -1f, ozHitAt = -100f; [System.NonSerialized] public int ozHp = int.MinValue;
        OzFarUnits.Slot ozFarSync;
        /// <summary>1.6 kit perf16_far_units: never far while it leaves a factory (growing, on its exit lane), is held for its death, is a tower gun not yet on its pad, or is removed.</summary>
        internal bool ozCheerPose;
        internal float ozCheerHeight,ozCheerTurn;
        internal void EndCheerPose()
        {
            ozCheerHeight=ozCheerTurn=0;
            if(ozCheerPose && !Dying) { state=null; upState=null; }
            ozCheerPose=false;
        }
        public bool OzFarBusy => ozCheerPose || exitGrowing || exitLane || deathHoldUntil > Time.time || Obj == null || Obj.KillAt >= 0 || (towerState == 0 && Obj.Kind == ZKind.Cannon);
        void Update()
        {

            if (!SyncInUpdate || Obj == null || death != Death.None || Obj.Destroyed) return;
            if (OpenZEnding.Holds(Obj.Id) || game == null || game.World == null || game.World.Get(Obj.Id) != Obj) return;
            if (OzMammothRamView.Holds(Obj)) return;                                                     // 1.5 DV182: rammed: its flip places the hull until its death is drawn (View/OzMammothRamView.cs)
            Sync(Time.deltaTime); syncedFrame = Time.frameCount;
        }

        void LateUpdate()
        {

            if (ghillieCoat != null && (Obj == null || Obj.Destroyed || death != Death.None ||
                (!Obj.GhillieHidden && !Obj.GhillieFlashing(game.player)))) ClearGhillie();
            if (Obj == null || death == Death.Gone) return;
            if (death != Death.None) { UpdateDeath(Time.deltaTime); return; }
            if (OpenZEnding.Holds(Obj.Id)) return;                                  // endings_v1: dead in the sim, dies in the nuke's wave (OpenZEnding moves it)
            if (OzMammothRamView.Holds(Obj)) return;                                  // 1.5 DV182: rammed: its flip places the hull until its death is drawn (View/OzMammothRamView.cs)
            if (deathHoldUntil > Time.time) { DeathHoldLand(Time.deltaTime); return; }                                 // combat_nb_v1 NB3: dead in the sim, thrown when the blast front reaches it (BlastWave); u2_followups: a knockdown frozen in its blast arc at his death event finishes the arc to the ground during the hold (View/UnitView.DeathOwns.cs)
            if (game.World.Get(Obj.Id) != Obj) { if (OzShuttleBreakup.KeepsDrawn(this)) return; Hide(); return; }   // entered a vehicle, removed (K256h: a shot-down shuttle stays drawn until its break-up takes it)
            if (((Time.frameCount + Obj.Id) & 31) == 0) UnitLookMotionGate.KeepUnitCrisp(gameObject);     // parts added after the bind (hatch, lid, kit) stay out of the motion blur too; about twice a second per unit, spread over the frames
            if (syncedFrame != Time.frameCount) Sync(Time.deltaTime);
            if (!Obj.Destroyed && (Obj.GhillieHidden || Obj.GhillieFlashing(game.player)))
            {
                bool show = Obj.ShowGhillieCoat(game.player);
                if (show && !ghillieCoat) WearGhillie();
                ShowCoat(show);
            }
            if (exitGrowing) ExitGrowStep(Time.deltaTime);
        }

        void Sync(float dt)
        {
            int frame = Time.frameCount;
            if (poseAttemptFrame == frame) return;
            poseAttemptFrame = frame;
            if (!OzBattleViewCulling.Baseline && CanDeferPose())
            {
                if (outsideSince < 0f) outsideSince = Time.time;
                if (Time.time - outsideSince >= 0.5f && ((frame + Obj.Id) & 1) != 0)
                {
                    deferredPoseTime += dt;
                    if (OzPerfNumbers.DetailedCapture) OzBattleViewCulling.DeferredPoses++;
                    return;
                }
            }
            else outsideSince = -1f;
            long started = OzPerfNumbers.Now();
            SyncPose(dt + deferredPoseTime);
            deferredPoseTime = 0f;
            OzPerfNumbers.UnitViewDone(started);
        }

        bool CanDeferPose()
        {
            if (Obj.Kind != ZKind.Robot && Obj.Kind != ZKind.Vehicle || Obj.IsShuttle || Obj.Type == "crane" ||
                Obj.Destroyed || Obj.KillAt >= 0 || Obj.AttackObject != null || Obj.DragonAiming ||
                Time.time - LastFireAt < 2f || ReactingAny || Antic != null || exitGrowing || deathHoldUntil > Time.time ||
                bayStation >= 0 || (Obj.Waypoints.Count > 0 && Obj.Waypoints[0].mode == WpMode.UnitRepair) ||
                game.World.UnitTesting != null || Multiplayer.DuelRuntime.Active ||
                !OzBattleViewCulling.CanCullPose(game, gameObject.layer)) return false;
            var drawn = transform.position;
            var simulation = game.CenterWorld(Obj, false);
            simulation.y = drawn.y;
            return OzBattleViewCulling.UnitOutside(drawn, simulation);
        }

        void SyncPose(float dt)
        {
            if (Obj.Destroyed) return;
            if (towerState == 0 && Obj.Kind == ZKind.Cannon ||
                towerState > 0 && (towerLocX != Obj.LocX || towerLocY != Obj.LocY)) ResolveTower();
            SetOwner(CaptureHold.Shown(Obj));                                                          // boarding_nb_v1 NB17: grey until the robot sits inside
            bool networkInterpolated = Multiplayer.DuelRuntime.TryVisualPosition(game, Obj, out var p);
            // Hovercraft use measured motion, including acceleration and braking.
            // A commanded velocity flips instantly on a new order, the hull does not.
            if (!networkInterpolated) p = hover ? game.CenterWorld(Obj, false) + new Vector3(Obj.HoverVelocityX, 0, -Obj.HoverVelocityY) *
                ((game.TickAlpha - 1f) * (float)ZConst.TICK / 8f) : game.CenterWorldSmooth(Obj);
            // OpenZ pathing (Sim/ZPathing.cs): a unit held in a queue / at a lane keeps Zod's heading (Dx/Dy) but stands: no walk
            // cycle, dust, bounce or turning in place. With the layer on the squad keeps 14 px (1.75 m) in the sim: no view slots.
            bool physicalMotion = Obj.BehaviorUsesActualMotion;
            float motionDx = physicalMotion ? Obj.BehaviorStepDx : Obj.Dx, motionDy = physicalMotion ? Obj.BehaviorStepDy : Obj.Dy;
            bool moving = (physicalMotion ? motionDx * motionDx + motionDy * motionDy > .0001f : Obj.IsMoving) && !Obj.PathHeld;
            if (OzCraneDeck.Hold(this, Obj, ref p)) moving = false;   // 1.5 kit factory_restore_crane_r3 R3.6: a crane repairing a destroyed bridge stands on its deck, at the broken edge (View/OzCraneDeck.cs)
            BayHold(ref p, dt);
            bool simSpacing = game.World.Pathing != null && game.World.Pathing.Enabled;
            // view-only squad formation: in Zod every member walks the leader's exact path on top of the others (no
            // formation offsets, spread only by ScuffleUnits when idle), so a moving squad would read as one robot.
            bool squadMoving = !simSpacing && Obj.IsMinion && Obj.IsMoving && Obj.Leader.IsMoving;
            formation = Mathf.MoveTowards(formation, squadMoving ? 1f : 0f, dt * 1.5f);
            if (formation > 0f && Obj.MemberIndex > 0)
            {
                var s = Slots[Mathf.Min(Obj.MemberIndex, Slots.Length - 1)];
                // slots turn with the leader's smoothed heading, not with each member's own (snapping) yaw
                float slotYaw = Obj.Leader != null && game.Views.TryGetValue(Obj.Leader.Id, out var lv) && lv ? lv.heading : heading;   // leader may be dead while the formation eases out; combatview: the path heading (a shooting leader may face backwards)
                p += Quaternion.Euler(0, slotYaw, 0) * new Vector3(s.x, 0, s.y) * Mathf.SmoothStep(0, 1, formation);
            }
            if (game.World.UnitTesting != null && game.World.UnitTesting.Held(Obj)) p = game.CenterWorld(Obj) + Vector3.up * 1.5f;
            basePos = p;
            SolveSeparation();
            sepOffset += Vector3.ClampMagnitude(sepCorr * Mathf.Min(1f, 12f * dt), 2f * dt);          // relax the overlap, at most 2 m/s (parity P4: no fast view-only slides)
            // drift back when free (take2 legs): a robot only while it walks (a standing robot never skates); a vehicle only while
            // clear of every unit (spacing + 0.12 m), so a parked tank neither shoves standing robots nor stays ~2 m off its sim spot
            if (sepCorr.sqrMagnitude < 1e-6f && !AnticHoldsPlace && (Obj.Kind == ZKind.Robot ? Obj.IsMoving || walkShown || SettleNow() : !sepTouch))   // K420: a saved robot steps back onto its rules place (View/UnitView.Settle.cs); not while a flyover antic holds its place (UnitView.Antics.cs)
                // RC3 12:55: 0.2 -> 0.8 m/s for walking robots: the offsets left from a squad's spawn stack (up to 0.8 m, pushing the
                // members apart while stacked) pulled the drawn V together for ~4 s once the sim had spread it (sniper pair 0.9 m drawn vs 2.7 m sim)
                sepOffset = Vector3.MoveTowards(sepOffset, Vector3.zero, (Obj.Kind == ZKind.Robot ? 0.8f : 0.2f) * dt);
            if (sepOffset.magnitude > maxSep) sepOffset = sepOffset.normalized * maxSep;
            if (hover) LimitHoverOffset(p);
            if (!Obj.IsGeneralBike) p += sepOffset;
            if (Obj.Kind == ZKind.Robot)
            {
                // damped, never faster than the sim); only a real teleport (> 6 m: exits, spawns) snaps
                float simSpeed = Mathf.Sqrt(Obj.Dx * Obj.Dx + Obj.Dy * Obj.Dy) / 8f;
                if (EvilZodDrawn(p)) { }                                                                 // DV161: the power dash's burst is drawn where the rules have him (UnitView.EvilZod.cs)
                else if (!dispInit || (disp - p).sqrMagnitude > 36f) { disp = p; dispVel = Vector3.zero; dispInit = true; lastDisp = p; bodyVel = Vector3.zero; strideSpeed = 0f; walkShown = runShown = false; gaitT = 10f; plantedTime = 0f; }
                else if (!walkShown && (p - disp).sqrMagnitude < StandHold * StandHold) dispVel = Vector3.zero;   // motion_v1: a standing robot does not creep with sim jostle
                else
                {   // parity P4 ("cap view smoothing at sim speed"): the spring keeps a 1.15x margin (a plain 1.0x maxSpeed settles a few %
                    // BELOW the sim speed, so the view would fall further behind the longer a unit walks) and each frame's step is
                    // clamped to ViewSpeedCap x max(own Zod speed, current sim speed) x gameSpeed (dt is real time; at 2x / 4x the sim
                    // covers 2x / 4x per real second): the drawn robot never outruns the sim and never falls behind into a 6 m snap
                    float cap = Mathf.Max(Obj.MoveSpeed / 8f, simSpeed) * Mathf.Max(0.25f, game.gameSpeed); var prev = disp;
                    disp = Vector3.SmoothDamp(disp, p, ref dispVel, networkInterpolated ? 0.05f : 0.16f, cap * 1.15f, dt);
                    disp = prev + Vector3.ClampMagnitude(disp - prev, cap * ViewSpeedCap * dt);
                }
                p = disp;
                // motion_v1: what the drawn body really did this frame (after the P4 cap): low-passed for the facing, slew-limited for the stride
                var step = disp - lastDisp; step.y = 0f; lastDisp = disp;
                float stepSpeed = dt > 0f ? step.magnitude / dt : 0f;
                if (dt > 0f) bodyVel = Vector3.Lerp(bodyVel, step / dt, 1f - Mathf.Exp(-dt / BodyTau));
                // take2 legs: walk while the drawn robot visibly moves (sim step, squad slot, spacing push), stand while it stands;
                // hysteresis (0.3 / 0.15 m/s) + dwell (stand >= 0.25 s, walk >= 0.45 s = one step); a robot that stops to shoot stands at once
                // motion_v1: the drawn speed alone decides (the old sim term `simWalk && shown > 0.05` kept the legs cycling on a held body)
                plantedTime = stepSpeed < WalkOff ? plantedTime + dt : 0f;
                bool planted = plantedTime >= .075f;
                if (planted) strideSpeed = 0f;
                else if (stepSpeed < strideSpeed)
                    strideSpeed = Mathf.Lerp(strideSpeed, stepSpeed, 1f - Mathf.Exp(-dt * 22f));
                else strideSpeed = Mathf.MoveTowards(strideSpeed, stepSpeed,
                    Mathf.Max(StrideSlew, stepSpeed * 9f) * dt);

                bool aiming = !moving && ((Obj.AttackObject != null && !Obj.AttackObject.Destroyed) || Obj.DragonAiming);
                bool wantWalk = !planted && strideSpeed > (walkShown ? WalkOff : WalkOn);
                gaitT += dt;
                // Keep hysteresis for nudges, but never play out a minimum
                // step at a standstill or delay a sustained chase after a stop.
                bool resume = wantWalk && moving && strideSpeed > .72f && gaitT >= .08f;
                if (wantWalk != walkShown && (planted || resume ||
                    gaitT >= (walkShown ? MinWalk : MinStand) || (!wantWalk && aiming)))
                {
                    walkShown = wantWalk;
                    gaitT = 0f;
                }
                if (!walkShown) runShown = false;
            }

            bool engaged = (Obj.AttackObject != null && !Obj.AttackObject.Destroyed) || Obj.DragonAiming;   // DV163: the upper body up at a dragon
            bool vehicle = Obj.Kind == ZKind.Vehicle;
            float speed01 = moving && Obj.MoveSpeed > 0 ? Mathf.Clamp01(Mathf.Sqrt(motionDx * motionDx + motionDy * motionDy) / (Obj.MoveSpeed * 1.689f)) : 0f;
            var moveDir = moving ? new Vector3(motionDx, 0, -motionDy).normalized : Vector3.zero;
            var bodyDir = new Vector3(bodyVel.x, 0f, bodyVel.z);
            bool bodyGoes = Obj.Kind == ZKind.Robot && walkShown && bodyDir.sqrMagnitude > FaceMin * FaceMin;   // motion_v1: the drawn robot visibly walks
            var legDir = bodyGoes ? bodyDir.normalized : moving || !walkShown ? moveDir : new Vector3(dispVel.x, 0f, dispVel.z).normalized;   // take2 legs; motion_v1: where the drawn body goes
            prevYaw = yaw;
            bool anticFaces = antic != null && antic.OwnsFacing;                                     // fishing / the lounger: the antic alone turns the robot (AnticFace)
            if (anticFaces) { }
            else if (hover) yaw = Obj.HoverYaw + Obj.HoverYawStep * (game.TickAlpha - 1f);
            else if (Obj.IsGeneralBike) yaw = Obj.BikeYaw;
            else if (vehicle)
            {
                yaw = ExitHull(SteerHull(moving, engaged, dt), dt);
                p = NoCrab(p, moving, speed01, moveDir, dt);
                ExitHoldSlip();
                BayHull(dt);
                p = ExitLaneHold(p);
            }
            else if (bodyGoes)
            {   // motion_v1: a walking robot faces where its drawn body goes (low-passed), not the sim's one-tick sidestep / re-aim headings
                float to = Mathf.Atan2(legDir.x, legDir.z) * Mathf.Rad2Deg;
                if (Mathf.Abs(Mathf.DeltaAngle(yaw, to)) > FaceDead) yaw = Mathf.MoveTowardsAngle(yaw, to, HullRate * dt);
            }
            else if (moving) yaw = Mathf.MoveTowardsAngle(yaw, Mathf.Atan2(moveDir.x, moveDir.z) * Mathf.Rad2Deg, HullRate * dt);
            else if (walkShown && !engaged && dispVel.sqrMagnitude > 0.09f)                         // take2 legs: eased into place = steps there
                yaw = Mathf.MoveTowardsAngle(yaw, Mathf.Atan2(legDir.x, legDir.z) * Mathf.Rad2Deg, HullRate * dt);
            else if (!gunAim && engaged && (Obj.Kind == ZKind.Robot || (Obj.Kind == ZKind.Cannon && !turret)))
                yaw = Mathf.MoveTowardsAngle(yaw, AimYaw(), TurnRate * 0.6f * dt);        // robots and turret-less cannons turn to shoot
            if (!anticFaces && gunAim && (Obj.Kind == ZKind.Robot || (Obj.Kind == ZKind.Cannon && !turret)))     // combatview: face the shot fast and eased
                yaw = gunAim.AdjustBodyYaw(yaw, Mathf.Atan2(legDir.x, legDir.z) * Mathf.Rad2Deg, Obj.IsMoving || walkShown, dt);   // take2 legs: legDir / walkShown
            EvilZodYaw(dt);
            if (Obj.GhillieFacingTarget is ZObject marked)
                yaw = Mathf.MoveTowardsAngle(prevYaw, YawToward(marked), TurnRate * 0.6f * dt);
            heading = Obj.IsMoving ? Mathf.MoveTowardsAngle(heading, Mathf.Atan2(moveDir.x, moveDir.z) * Mathf.Rad2Deg, HullRate * dt) : yaw;   // combatview: formation follows the path
            float yawRate = dt > 0 ? Mathf.DeltaAngle(prevYaw, yaw) / dt : 0f;

            EntryDeck = EntryDeck.Next(Obj, p);
            if (hover) hover.Place(ref p, yaw, modelYaw, dt);
            else if (Obj.IsGeneralBike)
            {
                // The simulation already turns the bike before travel. Its
                // two tyres fit the visible tread surface after this pose.
                p.y = EntryDeck.At(p.x, p.z, game.GroundY(p.x, p.z));
                transform.SetPositionAndRotation(p, Quaternion.Euler(0, yaw + modelYaw, 0));
            }
            else if (vehicle)
            {
                if (Obj.Type == "jeep" && moving && !(VehicleSlip.Enabled && slip != null))                     // vehicles_nb_v1 NB22: NoCrab steers the weave
                {   // jeeps race: a light weave across the path and a bouncy suspension
                    swerve += dt * 2.3f;
                    p += Vector3.Cross(Vector3.up, moveDir) * Mathf.Sin(swerve) * 0.22f * speed01;
                }
                // sit on the slope: ground normal from four samples around the hull
                var fwd = Quaternion.Euler(0, yaw, 0) * Vector3.forward; var right = Vector3.Cross(Vector3.up, fwd);
                float hf = game.UnitGroundY(p.x + fwd.x * 1.5f, p.z + fwd.z * 1.5f), hb = game.UnitGroundY(p.x - fwd.x * 1.5f, p.z - fwd.z * 1.5f);
                float hr = game.UnitGroundY(p.x + right.x * 1.1f, p.z + right.z * 1.1f), hl = game.UnitGroundY(p.x - right.x * 1.1f, p.z - right.z * 1.1f);
                float hc = game.UnitGroundY(p.x, p.z);                                                  // off a deck edge / bank step: ignore that sample
                if (!OzBizonWade.Samples(this, p, fwd, right, ref hc, ref hf, ref hb, ref hr, ref hl, dt)) OzVehicleWaterDip.Sides(this, p, fwd, right, hc, ref hf, ref hb, ref hr, ref hl);
                OzCraneDeck.Samples(this, p, fwd, right, ref hc, ref hf, ref hb, ref hr, ref hl);   // 1.5 kit factory_restore_crane_r3 R3.6: over a destroyed bridge's standing deck a crane reads the deck
                bool tracked = TrackGround.Types.Contains(Obj.Type);
                if (Mathf.Abs(hf - hc) > 0.7f && !(tracked && GearBridgeApproach(p, p + fwd * 1.5f))) hf = hc;
                if (Mathf.Abs(hb - hc) > 0.7f && !(tracked && GearBridgeApproach(p, p - fwd * 1.5f))) hb = hc;
                if (Mathf.Abs(hr - hc) > 0.7f) hr = hc;
                if (Mathf.Abs(hl - hc) > 0.7f) hl = hc;
                BaySamples(p, fwd, right, ref hc, ref hf, ref hb, ref hr, ref hl);
                var n = Vector3.Cross(fwd * 3f + Vector3.up * (hf - hb), -(right * 2.2f + Vector3.up * (hr - hl))).normalized;
                if (n.y < 0) n = -n;
                tilt = Quaternion.Slerp(tilt, Quaternion.FromToRotation(Vector3.up, n), EntryDeck.Active ? 1f : 1f - Mathf.Exp(-8f * dt));
                p.y = Mathf.Max((hf + hb + hr + hl) * 0.25f, hc) + yOffset;   // wheels on top, never inside a bump
                float speedMs = moving ? Mathf.Sqrt(motionDx * motionDx + motionDy * motionDy) / 8f : 0f;      // px/s -> m/s, actual accepted motion in custom movement modes
                if (slip != null && VehicleSlip.Enabled) speedMs = slip.AlongSpeed; else                    // vehicles_nb_v1 NB21: wheels / tracks roll with the drawn motion
                if (hullSteer != null && hullSteer.Reversing) speedMs = -speedMs;                         // motion_v1: backing up: wheels / tracks roll back
                var feel = motion ? motion.Step(speedMs, yawRate, dt) : Quaternion.identity;
                feel *= CripplingVisual(moving);
                if (motion) p.y += motion.Bounce * speed01;
                if (moving && FxManager.I && !DustTrails.Active && !Obj.IsShuttle && (dustT -= dt) <= 0)   // tracks package: DustTrails owns surface-aware dust
                {
                    dustT = Obj.Type == "jeep" ? 0.12f : 0.3f;
                    FxManager.I.Dust(p - moveDir * 1.8f + Vector3.up * 0.2f, Obj.Type == "jeep" ? 0.35f : 0.28f);
                }
                transform.SetPositionAndRotation(p, tilt * Quaternion.Euler(0, yaw + modelYaw, 0) * feel);
            }
            else
            {
                if (towerState > 0 && towerFort)                                                       // crews_v1: the gun's turn axis on the pad centre, on the ring mount
                    p = TowerMounts.SeatRoot(towerFort, towerPad, Quaternion.Euler(0, yaw + modelYaw, 0), towerAxis, Mathf.Abs(transform.lossyScale.x));   // tower_gun_fix: the shared rule, same maths
                else if (!PlaceFortDefender(ref p)) { p = GrabKeepOut(p, dt); p.y = game.GroundY(p.x, p.z) + yOffset; }
                transform.SetPositionAndRotation(p, Quaternion.Euler(0, yaw + modelYaw, 0));
                if (reactKind != 0) ApplyReaction(ReactStep(dt));                                    // deaths_mech_v1: knockdown / stagger / flinch (view only); vehicle_exit_gun 2b: frozen (step 0) from his death event until his death is drawn (View/UnitView.DeathWins.cs)
            }
            if (game.World.UnitTesting != null && game.World.UnitTesting.Held(Obj))
                transform.position = game.CenterWorld(Obj) + Vector3.up * (yOffset + 1.5f);
            if (turret && !(gunAim && gunAim.HasRig))                                                 // combatview: UnitAim solves yaw + pitch on the muzzle
            {
                float want = engaged ? AimYaw() : yaw;
                if (!turretInit) { turretAim = want; turretInit = true; }
                if (!Obj.UnmannedHeld) turretAim = Mathf.MoveTowardsAngle(turretAim, want, TurretRate * dt);   /* DV79 unmanned stop: nobody inside, the turret stays where it points */                     // turrets slew instead of snapping
                turret.rotation = Quaternion.AngleAxis(turretAim - yaw, transform.up) * (transform.rotation * turretRest);
            }
            GroundGearBefore(dt);                                                                       // 1.2 items 137 / 146: the tracks stay on the ground, only the hull and turret rock (View/UnitView.GroundGear.cs)
            QuietStop();                                                                                // vehicle_exit_jump2 A: a vehicle emptied this frame (EXIT, sniped): its recoil and suspension springs at rest now (View/UnitView.QuietStop.cs)
            ApplyRecoil(dt);
            HeavyInertiaStep(dt); RamRevWatch();                                                       // 1.5 kit r18_r21: R21 the heavy hull's start / stop inertia rock, the tracks planted after it (View/OzHeavyInertia.cs); R18 the ram / crush rev-up on screen (View/OzRamRevSound.cs)
            GroundGearAfter();
            // The MG's hull recoil moves the hubs too. Settle the wheels at the
            // final drawn contact points without changing heading, aim or shots.
            if (vehicle && Obj.Type=="jeep") BankSuspension91(dt);
            if (EntryDeck.Active && Obj.Type == "jeep") EntryTyres();
            if (Obj.Kind == ZKind.Robot && skin)
            {
                // carries the armature's 1/60 scale, so the band can't be measured in object space)
                bandBlock ??= new MaterialPropertyBlock();
                skin.GetPropertyBlock(bandBlock, 0);
                float baseY = transform.position.y;
                if (bandH <= 0f)
                {
                    // The shooter project's laser robot is shorter, so only its helmet crown was in it. Now a fraction of the robot's own height.
                    float top = float.NegativeInfinity;
                    foreach (var r in GetComponentsInChildren<Renderer>()) if (r.enabled && !(r is ParticleSystemRenderer) && !(r is TrailRenderer) && !(r is LineRenderer)) top = Mathf.Max(top, r.bounds.max.y);
                    bandH = float.IsInfinity(top) ? 3.5f : Mathf.Clamp(top - baseY, 1.2f, 4.5f);
                }
                float low = baseY + 0.55f * bandH, high = baseY + 0.98f * bandH;
                // Zero can also mean the property is missing on this block.
                if (low == 0f || high == 0f || bandBlock.GetFloat(AccentLoId) != low || bandBlock.GetFloat(AccentHiId) != high)
                {
                    bandBlock.SetFloat(AccentLoId, low);
                    bandBlock.SetFloat(AccentHiId, high);
                    skin.SetPropertyBlock(bandBlock, 0);
                }
            }

            if (!anim) return;
            EnsurePhase();
            if (ozCheerPose)
            {
                anim.speed=1f;
                if (anim.layerCount>1 && upWeight>0f) { upWeight=0f; anim.SetLayerWeight(1,0f); }
                return;
            }
            if (AnticAnim(dt)) return;                                                                // robot antics: idle fun moves (UnitView.Antics.cs); cancels on the same frame
            if (FortDefenderAnim(dt)) return;                                                         // fort_defender_v1 DV41: climbing out of / into the hatch
            if (GrabAnim(dt)) return;                                                                 // audit_C ZF12: grenade crate grab
            string wantUp = null;
            if (hold) hold.Suspended = Time.time < throwUntil;
            if (stance && stance.Drive(engaged, walkShown && (Obj.MoveSpeed > 0 || fdMan), Time.time < throwUntil, ref state, animMul, dt))
            {   // robot_models_v2: a kneeling / prone sniper, a preparing / aiming / firing Tough or a firing psycho owns the base layer; the upper-body layer eases out
                if (anim.layerCount > 1) { upWeight = Mathf.MoveTowards(upWeight, 0f, dt * 5f); anim.SetLayerWeight(1, upWeight); }
                return;
            }
            if (ReactAnim(dt)) return;                                                              // deaths_mech_v1: knocked down: the reaction owns the pose
            // State changes still read the previous speed. Apply only the
            // final eased value, with no transient assignment of the target.
            float speedWas = anim.speed, targetSpeed = speedWas;
            string stateWas = state;
            if (Time.time < throwUntil) { SetState("grenade_throw", 0.08f); targetSpeed = 1; }
            else if (walkShown && (Obj.MoveSpeed > 0 || fdMan))                                    // take2 legs: shown gait (was Obj.IsMoving: flickered); task_fort_defender_los: the roof defender walks (the sim moves him, MoveSpeed 0)
            {
                // motion_v1: run while the sim runs; a held / creeping moment keeps the last gait (no walk <-> run flicker)
                if (Obj.IsMoving) runShown = (Obj.Leader ?? Obj).IsRunning ||
                        (Obj.IsRunning && Obj.PathMode == WpMode.Attack && Obj.HumanDirectOrder) ||
                        Obj.FortRushOn || Obj.YieldRunOn;                  // boarding_nb_v1 DV34: rushing a fort door
                bool running = runShown;
                // motion_v1: stride = the drawn body's real speed (= Zod's SpeedOffsetPercent while it keeps up with the sim: ground,
                // road, running); the sim velocity stays set while the pathing layer queues / holds the unit, so it slid the feet
                // road, running); the sim velocity stays set while the pathing layer queues / holds the unit, so it slid the feet
                // speed (MoveSpeed / 8 = 1.75 m/s for a grunt), so a robot walking 2.6 m/s played the clip at 1.3x and every planted
                // boot skated forward ~1.5 m/s: the clip rate now follows the drawn speed over the clip's own stride (x model scale)
                float native = anim.isHuman ? WalkStrideHu * anim.humanScale * Mathf.Max(0.1f, anim.transform.lossyScale.y) : WalkStrideMps * Mathf.Max(0.1f, transform.lossyScale.y);
                float speedPct = Mathf.Clamp(strideSpeed / native, 0.35f, 3.2f);
                SetState(gunAim ? gunAim.Locomotion(running, yaw, Mathf.Atan2(legDir.x, legDir.z) * Mathf.Rad2Deg) : running ? "run_forward" : "walking", 0.15f);   // combatview: strafe / back-pedal while shooting
                targetSpeed = (running ? speedPct / 1.8f : speedPct) * animMul;

                wantUp = IsTough ? (Time.time < fireAnimUntil ? "up_bazooka_fire" : "up_bazooka_idle") : engaged ? "up_shooting" : "aim_hold";
            }
            else if (IsTough && Time.time < fireAnimUntil && state == "bazooka_fire") { }         // let bazooka_fire play out (take2 legs verify: only while the base layer plays it, never walking legs on a standing Tough)
            else if (engaged) { SetState(IsTough ? "bazooka_idle" : "shooting", 0.12f); targetSpeed = animMul * (IsTough ? 1f : ShootRate()); }   // parity P6: one loop per Zod fire cycle
            else { SetState(IsTough ? "bazooka_idle" : "idle", 0.2f); targetSpeed = animMul; }
            // state, so the moment a robot stopped, the walk clip still fading out jumped from its 0.35x stride speed to the idle's 1x
            // state, so the moment a robot stopped, the walk clip still fading out jumped from its 0.35x stride speed to the idle's 1x
            // and the fading legs snapped forward. Speed changes now ease at 4 / s (a 0.35 -> 1 change takes 0.16 s); throws keep 1x.
            if (Time.time >= throwUntil && Mathf.Abs(targetSpeed - speedWas) > 1e-4f) targetSpeed = Mathf.MoveTowards(speedWas, targetSpeed, 4f * dt);
            if (targetSpeed != speedWas || state != stateWas) anim.speed = targetSpeed;
            if (anim.layerCount > 1)
            {
                upWeight = Mathf.MoveTowards(upWeight, wantUp != null ? 1f : 0f, dt * 5f);             // eased in/out, no pop
                anim.SetLayerWeight(1, upWeight);
                if (wantUp != null && wantUp != upState && !(upState == "up_bazooka_fire" && Time.time < fireAnimUntil))
                { anim.CrossFadeInFixedTime(wantUp, 0.15f, 1, animOffset); upState = wantUp; }
            }
        }

        /// <summary>crews_v1: is this cannon on a fort turret spot? Then it keeps its pad for good: no view spacing (it stands on
        /// the fort, 9 m above everything), the tower size (0.72, OpenZSetup) for one placed from the fort's store at run time,
        /// and the gun's rest front turned outward from the fort. Retries while the fort's static view is not bound yet.</summary>
        void ResolveTower()
        {
            int s = TowerMounts.Resolve(game, Obj, out towerFort, out towerPad);
            if (s == 0 && ++towerTries < 120) return;
            towerState = s > 0 && towerFort ? 1 : -1;
            if (towerState < 0) { towerFort = null; return; }
            towerLocX = Obj.LocX;
            towerLocY = Obj.LocY;
            radius = 0f; weight = 0f; sepOffset = Vector3.zero;
            if (TryGetComponent<TeamPaint>(out var tp)) tp.FortPalette = true;                        // TG2: the fort's palette, not the field khaki
            if (transform.localScale.x > 0.9f) transform.localScale *= TowerMounts.CannonScaleFor(Obj.Type);   // a missile cannon smaller: its launcher inside the rim
            yaw = TowerMounts.OutwardHeading(towerFort, towerPad) + TowerMounts.RestYawOffset(Obj.Type) - modelYaw;
            heading = yaw; turretInit = false;
            transform.rotation = Quaternion.Euler(0, yaw + modelYaw, 0);
            // the gun's turn axis goes on the pad centre (TurretYaw / CannonTurretYaw: the shooter project's gun's pedestal sits 0.41 m in front of
            // its root, the imported turrets 0-0.42 m beside it), in root units, y ignored
            towerAxis = TowerMounts.FootprintCentreLocal(transform);                                   // crews_v2: the base plate's centre on the pad centre
        }

        /// <summary>The view spacing follows the sim's run-over rule (A/B switch for checks; true = the rule below).</summary>
        public static bool SpacingFollowsRunOver = true;
        static bool DeadRobot(ZObject o) => o.Kind == ZKind.Robot && (o.Destroyed || o.KillAt >= 0);
        /// <summary>Pairs the view spacing leaves alone because the sim does: a moving crewed vehicle and the enemy robot it drives
        /// into / over (ZWorld.RunOverPair, exempt from the sim's spacing gate in ZPathing.PairExempt), and a robot that is already
        /// dead in the sim (its body is no obstacle). Without this the drawn vehicle was shoved back and sideways by every robot it
        /// ran over (up to 0.7 m at 2 m/s, drifting back at 0.2 m/s) while the sim drove straight on, and the knocked-down robot
        /// slid out from under the hull. View only: sim positions are never touched.</summary>
        /// <summary>1.5 pass 6b (gate B12, the Bizon "nose-up 2.5-4 s, almost still, before it rolls over"): the rules let a crushing Bizon and its
        /// target overlap (ZPathing.PairExempt through ZWorld.RamPair) and a crushed target that is dead in the rules is no obstacle, but the view
        /// spacing pushed the drawn Bizon back off the target's hull at up to 2 m/s, then held it there until its 3 m offset ran out (measured:
        /// the drawn Bizon stood 1.8 s at the near edge while the rules' Bizon drove on 3 m), so the climb froze nose-up. This pair is now left
        /// alone like a run-over pair. false = as before (proof only).</summary>
        public static bool SpacingFollowsCrush = true;
        static bool CrushPair(ZObject a, ZObject b) => SpacingFollowsCrush && a != null && b != null
            && ((b.RamCrushed && (b.Destroyed || ZWorld.RamPair(a, b))) || (a.RamCrushed && (a.Destroyed || ZWorld.RamPair(b, a)))
                || RamLeverPair(a, b) || RamLeverPair(b, a));   // 1.5 rework 14i: nor a Mammoth driving under the vehicle it rams (the drawn Mammoth was held back 2-3 m/s)
        /// <summary>1.5 rework 14i: m rams t, or t is doomed by m's ram (the lift, the stop after it): the rules let the two overlap.</summary>
        static bool RamLeverPair(ZObject m, ZObject t) => ZWorld.RamPair(m, t) || (t.RamDoomBy == m.Id && !t.RamCrushed);

        static bool SimLetsThrough(ZObject a, ZObject b) =>
            SpacingFollowsRunOver && (DeadRobot(a) || DeadRobot(b) || ZWorld.RunOverPair(a, b) || ZWorld.RunOverPair(b, a));

        /// <summary>View-side spacing: overlapping units (robots 0.42 m, vehicles 1.75 m, cannons 1.5 m radius) push apart,
        /// cannons and wrecks never move, vehicles move less than robots. Runs once per frame for all views.</summary>
        static void SolveSeparation()
        {
            if (lastSolve == Time.frameCount) return;
            lastSolve = Time.frameCount;
            Live.RemoveAll(v => !v);
            if (sepOn.Length < Live.Count)
            {
                int capacity = Mathf.NextPowerOfTwo(Live.Count);
                sepOn = new bool[capacity];
                separationNext = new int[capacity];
                separationCells = new Vector2Int[capacity];
            }
            float maxRadius = 0f;
            bool useGrid = Live.Count > 32;
            for (int q = 0; q < Live.Count; q++)
            {
                var v = Live[q]; v.sepCorr = Vector3.zero; v.sepTouch = false; sepOn[q] = v.isActiveAndEnabled && v.Obj != null;
                if (sepOn[q]) maxRadius = Mathf.Max(maxRadius, v.radius);
            }
            if (useGrid)
            {
                separationGrid.Clear();
                // One cell is wider than the greatest possible pair distance, including the touch margin.
                float cellSize = 2f * maxRadius + 0.25f;
                for (int i = 0; i < Live.Count; i++)
                {
                    if (!sepOn[i]) continue;
                    var p = Live[i].basePos + Live[i].sepOffset;
                    if (!(Mathf.Abs(p.x) < 100000f && Mathf.Abs(p.z) < 100000f && cellSize < 100000f))
                    {
                        useGrid = false;
                        break;
                    }
                    var cell = new Vector2Int(Mathf.FloorToInt(p.x / cellSize), Mathf.FloorToInt(p.z / cellSize));
                    separationCells[i] = cell;
                    separationNext[i] = separationGrid.TryGetValue(cell, out int first) ? first : -1;
                    separationGrid[cell] = i;
                }
            }
            for (int i = 0; i < Live.Count; i++)
            {
                var a = Live[i]; if (!sepOn[i]) continue;
                var pa = a.basePos + a.sepOffset;
                if (useGrid)
                {
                    separationNeighbors.Clear();
                    var cell = separationCells[i];
                    for (int x = cell.x - 1; x <= cell.x + 1; x++)
                        for (int z = cell.y - 1; z <= cell.y + 1; z++)
                        {
                            if (!separationGrid.TryGetValue(new Vector2Int(x, z), out int neighbor)) continue;
                            for (; neighbor > i; neighbor = separationNext[neighbor]) separationNeighbors.Add(neighbor);
                        }
                    // Keep the original accumulation order for the floating-point corrections.
                    separationNeighbors.Sort();
                }
                int count = useGrid ? separationNeighbors.Count : Live.Count - i - 1;
                for (int candidate = 0; candidate < count; candidate++)
                {
                    int j = useGrid ? separationNeighbors[candidate] : i + 1 + candidate;
                    var b = Live[j]; if (!sepOn[j]) continue;
                    float r = a.radius + b.radius;
                    var d = pa - (b.basePos + b.sepOffset); d.y = 0;
                    float sq = d.sqrMagnitude, rt = r + 0.12f; if (sq >= rt * rt) continue;
                    if (SimLetsThrough(a.Obj, b.Obj) || AirPair(a.Obj, b.Obj) || CrushPair(a.Obj, b.Obj)) continue;   // run-over pairs and dead robots: no view push either; K256j (S6): nor a shuttle up in the air (UnitView.AirPair.cs); 1.5 pass 6b: nor a Bizon over its crushed target
                    a.sepTouch = b.sepTouch = true;                                                        // take2 legs verify: close enough that drifting back would push
                    if (sq >= r * r) continue;
                    float wa = PairWeight(a, b), wb = PairWeight(b, a); if (wa + wb <= 0f) continue;   // vehicles_nb_v1 NB21/22: robots never shove a standing vehicle
                    float dist = Mathf.Sqrt(sq);
                    var dir = dist > 1e-4f ? d / dist : Quaternion.Euler(0, (a.Obj.Id * 137 + b.Obj.Id * 71) % 360, 0) * Vector3.forward;
                    float need = r - dist;
                    a.sepCorr += dir * need * wa / (wa + wb);
                    b.sepCorr -= dir * need * wb / (wa + wb);
                }
                if (a.Obj.Kind == ZKind.Robot && a.weight > 0f)
                    Obstacles.Push(a, pa);
                if (a.weight > 0f && a.Obj.Kind != ZKind.Cannon && !a.Obj.PathInBuildingStage && !a.ExitInside() && a.game != null && a.game.World != null)
                {   // los_clearance_v1 (DV22): view-side spacing never slides a model into a building's mesh tiles or a prop (view only)
                    var cl = a.game.World.Clearance;
                    if (cl != null && cl.Enabled && cl.PushOut(pa.x * 8.0, -pa.z * 8.0, a.Obj.Kind == ZKind.Robot ? System.Math.Max(a.IsTough ? 6.0 : 5.0, a.clearPx)                                       : 14.0, a.Obj.PathSoftPass, out double cox, out double coy))   /* pathing v3 DV47: only the debris tiles skipped */
                    { a.sepCorr += new Vector3((float)(cox / 8.0), 0f, (float)(-coy / 8.0)); a.sepTouch = true; }
                }
            }
        }

        /// <summary>
        /// most this x max(its own Zod move speed, its current sim speed incl. road / running) towards its sim position (squad slot
        /// </summary>
        public static float ViewSpeedCap = 1f;

        /// <summary>parity P6: the standing `shooting` loop (Robot/shooting.anim 0.2 s, BS-01 Humanoid clip 5 frames) slowed so one
        /// loop lasts one Zod client fire cycle (grunt 0.998 s, sniper 0.778, laser 0.529; psycho / pyro stay 1x). The walking
        /// branch (take2 legs gait) keeps its stride speed. Off = the old 1x kick loop.</summary>
        public static bool ZodShootCadence = true;
        float shootRate = -1f;
        float ShootRate()
        {
            if (!ZodShootCadence) return 1f;
            if (shootRate < 0f)
            {
                float len = 0.2f;
                var rc = anim ? anim.runtimeAnimatorController : null;
                if (rc) foreach (var c in rc.animationClips) if (c && c.name == "shooting") { len = c.length; break; }
                shootRate = ZodClientFire.ShootClipRate(Obj.Type, len);
            }
            return shootRate;
        }

        void SetState(string s, float fade)
        {
            if (state == s) return;
            string from = state;
            state = s;
            if (fade <= 0) { anim.Play(s, 0, Random.value); phaseSet = anim.isInitialized; }
            else if (s == "idle" || s == "bazooka_idle")                                          // long idle loops: a normalised golden-ratio phase per robot, so a squad never idles in step
                // legs_gate_v2: x anim.speed: the fade runs on the source state's clock, so a 2.35x walk faded out in 85 ms (08:15 gate: 9 cm walk -> idle pop)
                anim.CrossFade(s, Mathf.Clamp(IdleFade * Mathf.Max(1f, Mathf.Abs(anim.speed)) / Mathf.Max(0.05f, anim.GetCurrentAnimatorStateInfo(0).length), 0.02f, 1f), 0,   // legs_rootcause: a real 0.2 s settle (0.08 of the
                    Mathf.Repeat((Obj != null ? Obj.Id : 0) * 0.6180339f, 1f));                             // 0.2 s shooting loop was 16 ms: a one-frame leg snap); normalised target offset
            else if (IsGait(from) && IsGait(s) && anim.isInitialized)
            {   // legs_rootcause: walk <-> run <-> strafe / back-pedal keeps the step phase (walking_legfix and run_forward_legfix put the
                // left foot forward at 0.785 / 0.781 of their cycles); restarting at animOffset threw the feet up to half a step
                var cur = anim.GetCurrentAnimatorStateInfo(0);
                var shown = anim.IsInTransition(0) ? anim.GetNextAnimatorStateInfo(0) : cur;
                anim.CrossFade(s, Mathf.Clamp(fade / Mathf.Max(0.1f, cur.length), 0.02f, 0.5f), 0, Mathf.Repeat(shown.normalizedTime, 1f));
            }
            else anim.CrossFadeInFixedTime(s, fade, 0, animOffset);   // own phase per robot
        }
        static bool IsGait(string s) => s == "walking" || s == "run_forward" || s == "run_backward" || s == "strafe_left" || s == "strafe_right";
        /// <summary>legs_rootcause: seconds of the cross-fade into idle / bazooka_idle (was 0.08 of the source state's length).</summary>
        public static float IdleFade = 0.2f;
        bool phaseSet;
        /// <summary>Bind runs before the Animator is initialised, so its random start phase was lost and whole squads idled in
        /// </summary>
        void EnsurePhase()
        {
            if (phaseSet || !anim || !anim.isInitialized || string.IsNullOrEmpty(state)) return;
            phaseSet = true;
            anim.Play(state, 0, Mathf.Repeat(animOffset * 1.7f + (Obj != null ? Obj.Id * 0.137f : Random.value), 1f));
        }
    }
}

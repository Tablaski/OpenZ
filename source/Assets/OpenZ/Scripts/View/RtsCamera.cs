using UnityEngine;
using UnityEngine.InputSystem;

namespace OpenZ
{

    /// <summary>
    /// mouse wheel zooms smoothly (eased, clamped between a close tactical view and the full-map overview).
    /// Pitch 55, FOV 32, north stays up, focus clamped to the map rectangle. Pan speed scales with the zoom height.
    /// </summary>
    [ExecuteAlways]
    public partial class RtsCamera : MonoBehaviour
    {
        public Vector2 mapSizeMeters = new Vector2(144, 180);
        public float panSpeed = 25f, edgePx = 6f, pitch = 55f;
        [Tooltip("Close tactical view height (m)")] public float minHeight = ZoomClosest;   // 35 (1.2 first 30, 1.1: 25, before that 22; the Unit editor 30): set again at the start of Play, the level scenes hold the old number (RtsCamera.ZoomLimits.cs)
        [Tooltip("Full overview height (m)")] public float maxHeight = ZoomWidest;   // 200 (was 230): set again at the start of Play (RtsCamera.ZoomLimits.cs)
        [Tooltip("Current / starting height (m)")] public float height = 70f;
        [Tooltip("Height change per wheel notch (fraction)")] public float wheelStep = 0.15f;
        [Tooltip("Zoom easing time (s)")] public float zoomSmooth = 0.18f;
        public Vector3 focus = new Vector3(116, 0, -166);
        [Tooltip("Scripted drift for recordings / z-fighting checks (m/s, 0 = off)")] public Vector2 autoDrift;


        // project's (its newest build): after holdRampDelay s the target speed grows by holdRampRate per s up to 1 + holdRampMax
        // (x3 at 0.35 + 2 / 1.25 = 1.95 s); the speed follows the target by holdRampFollow per 60 Hz frame; released = x1 again.
        [Header("Scroll boost: hold to ramp + SHIFT")]
        [Tooltip("Seconds a scroll (WASD / arrows or the screen edge) is held before it starts to speed up (reference: 0.35)")] public float holdRampDelay = 0.35f;
        [Tooltip("Extra speed gained per second of holding after the delay (reference: 1.25 = +125 % per s)")] public float holdRampRate = 1.25f;
        [Tooltip("Most extra speed from holding (reference: 2 = x3 top speed, reached 1.95 s into the hold). 0 = no ramp")] public float holdRampMax = 2f;
        [Tooltip("How fast the speed follows the ramp: the fraction of the gap closed per 60 Hz frame (reference: 0.28). Frame-rate independent here")] [Range(0.01f, 1f)] public float holdRampFollow = 0.28f;
        [Tooltip("A turn bigger than this (deg, against the direction the hold started with) restarts the ramp, the speed eases back down. 180 = only a release restarts it (the reference: rolling W to D or sliding along the edges keeps the speed). 60 = a 90 deg roll restarts, a diagonal (45) keeps it. 0 = any change restarts")] [Range(0f, 180f)] public float holdRampResetAngle = 180f;
        [Tooltip("SHIFT held while scrolling multiplies the scroll speed by this (1 = off)")] public float shiftBoost = 2f;
        [Tooltip("SHIFT boost ease in / out time (s, smoothstep: no jump)")] public float shiftEase = 0.25f;
        [Tooltip("Most combined speed from the hold ramp x SHIFT (x6 uncapped = 159 m/s at the 70 m default height, the L02 map crossed in about 1.6 s: too fast to steer; x4.5 = 119 m/s)")] public float comboMax = 4.5f;
        float holdTime, holdBoost = 1f, holdPeak = 1f, shiftT, shiftMul = 1f, shiftPeak = 1f, comboPeak = 1f; int holdTurns; Vector2 holdDir;
        /// <summary>prebuilt_camera_scroll_boost, for the Play check and probes: the live hold-ramp multiplier, the eased SHIFT
        /// multiplier and how long the current scroll has been held (unscaled s, restarts on release or a turn).</summary>
        public float HoldBoost => holdBoost;
        public float ShiftMul => shiftMul;
        public float HoldTime => holdTime;

        float targetHeight = -1, zoomVel;
        /// <summary>
        /// (deg, 0 = north up, the RTS default). Only a script turns it (OpenZEnding's orbit, yawHeld); released, it eases back to 0.
        /// `unclamped`: the script owns the focus (the orbit keeps the fort centred; it was framed inside the map clamp at heading 0).</summary>
        [System.NonSerialized] public float yaw;
        [System.NonSerialized] public bool yawHeld, unclamped;
        float yawVel;
        // Free look, testing mode only (the P overlay is shown): holding the middle mouse button turns the view round the point it
        // looks at instead of scrolling: mouse X = heading, mouse Y = tilt. The distance to that point stays what the zoom gives (a tilt
        // lower than the fixed view's near the closest zoom backs off a little: RtsCamera.FreeNear.cs), so the wheel, the keys and the
        // screen edge (they follow the heading), fly-tos, the minimap and every click work as before.
        // Released = the view stays. Testing mode off, or the ending takes the camera = back to the fixed view in FreeBackSeconds.
        // Never used = freeTilt 0 and yaw 0: the fixed view, placed by the same lines as before.
        /// <summary>Free look: degrees turned per pixel of mouse travel (0.15: 1200 px = half a turn); the lowest and the steepest tilt
        /// (deg below the horizon). The lowest stays well over half the field of view (16): the top screen row always meets the ground
        /// inside the far plane (not under 22 whatever is set here) and the sky is never in view. The steepest stays short of
        /// straight down (89 at most).</summary>
        public static float FreeLookSpeed = 0.15f, FreeTiltMin = 25f, FreeTiltMax = 89f;
        /// <summary>Free look: seconds back to the fixed view; the lowest camera height (m) inside the map (over every building); the
        /// distance from the map border (m) inside which that height rises to the fixed view's closest height (the scenery outside the
        /// map has no colliders, and that height clears it in the fixed view); metres kept over the terrain under the camera.</summary>
        public const float FreeBackSeconds = 0.6f, FreeFloor = 14f, FreeEdgeBlend = 10f, FreeClear = 3f;
        float freeTilt, freeBack = -1f, freeYaw0, freeTilt0; bool freeHold;
        /// <summary>The free look holds the view (turned or tilted), or the view is on its way back to the fixed one.</summary>
        public bool FreeLook => freeHold || freeBack >= 0f;
        /// <summary>The tilt asked for now (deg below the horizon): pitch outside the free look.</summary>
        public float Tilt => pitch + freeTilt;
        bool Testing => (OzCheatSpawner.Visible || OzFreeCam.On || OzUeHooks.Active) && !InputLocked;   // the testing overlay (P), the FREE CAMERA option (OzFreeCam.cs) or the unit editor's playground (1.2 item 6, View/OzUnitEditor.cs)
        /// <summary>Free look: turn (x) and tilt (y) by a mouse travel in pixels: right = turn right, up = look up. Refused (false) unless
        /// the testing overlay is shown; refused too while the ending or a script holds the view.</summary>
        public bool FreeTurn(Vector2 px)
        {
            if (!Application.isPlaying || !Testing || yawHeld) return false;
            FreeTurnBy(px);
            return true;
        }
        /// <summary>v1.3 item 35: the free look's turn and tilt by a mouse travel, without FreeTurn's guards (FreeTurn calls it; the
        /// frame-rate check drives it). Pixels only, no time: the same turn at any frame rate.</summary>
        public void FreeTurnBy(Vector2 px)
        {
            freeHold = true; freeBack = -1f;
            yaw = Mathf.DeltaAngle(0f, yaw + px.x * FreeLookSpeed);
            freeTilt = Mathf.Clamp(pitch + freeTilt - px.y * FreeLookSpeed, Mathf.Max(22f, FreeTiltMin), Mathf.Min(89f, FreeTiltMax)) - pitch;
        }
        /// <summary>Free look off at once, no easing (another camera takes over, or a check wants the fixed view).</summary>
        public void FreeLookOff()
        {
            if (FreeLook && !yawHeld) { yaw = 0f; yawVel = 0f; }
            freeHold = false; freeBack = -1f; freeTilt = 0f;
        }
        // Alternative to a middle drag for mice without a clickable wheel.
        // Tap for a small eased turn, hold for a continuous pan around focus.
        // Bindings, menus, typing, camera ownership and trackpad panning win.
        float turnLeftDeg, turnHeldSec;
        void StepTurnKeys(Keyboard kb, Mouse mouse)
        {
            bool left = kb != null && (kb.commaKey.isPressed || kb.commaKey.wasPressedThisFrame);
            bool right = kb != null && (kb.periodKey.isPressed || kb.periodKey.wasPressedThisFrame);
            float horizontal = mouse.scroll.ReadValue().x;
            if (left == right && horizontal == 0f && turnLeftDeg == 0f) { turnHeldSec = 0; return; }
            if (!Testing || yawHeld || !OzFreeCam.On || OzUeHooks.Active || OzCheatSpawner.Visible ||
                !MiddleTurns(kb) || mouse.middleButton.isPressed || mouse.rightButton.isPressed ||
                mouse.leftButton.isPressed || !OzTrackpadScroll.KeysAllowed() ||
                (kb!=null && (kb.altKey.isPressed || kb.ctrlKey.isPressed || kb.shiftKey.isPressed ||
                kb.leftMetaKey.isPressed || kb.rightMetaKey.isPressed)))
            { turnLeftDeg=turnHeldSec=0; return; }
            float dt = Mathf.Clamp(Time.unscaledDeltaTime,0f,.0667f);
            if (left != right && !OzTrackpadScroll.Bound(left ? Key.Comma : Key.Period))
            {
                int sign = left ? -1 : 1;
                if ((left ? kb.commaKey : kb.periodKey).wasPressedThisFrame)
                { turnLeftDeg += 15f*sign; turnHeldSec=0; }
                turnHeldSec += dt;
                if (turnHeldSec>.21f) turnLeftDeg += 68f*sign*dt;
            }
            else turnHeldSec=0;
            if (horizontal!=0 && !OzTrackpadScroll.MoveMap && Mathf.Abs(mouse.scroll.ReadValue().y)<.01f &&
                !OzUeHooks.WheelBlocked())
                turnLeftDeg += Mathf.Clamp(horizontal / OzTrackpadScroll.PerNotch(),-3f,3f)*9f;
            turnLeftDeg = Mathf.Clamp(turnLeftDeg,-45f,45f);
            if (turnLeftDeg==0f) return;
            float amount=turnLeftDeg*(1f-Mathf.Exp(-dt*9.5f));
            if (Mathf.Abs(turnLeftDeg)<.03f) amount=turnLeftDeg;
            turnLeftDeg-=amount;
            FreeTurn(new Vector2(amount/Mathf.Max(.001f,FreeLookSpeed),0f));
        }
        bool flying; Vector3 flyTarget;
        float shake;
        /// <summary>The shake's offset inside the camera position of the last Place() (zero while it does not shake). The motion blur
        /// gate takes it off before it asks whether the player moves the camera.</summary>
        public Vector3 ShakeOffset { get; private set; }
        /// <summary>task_camera_shake_check: every RtsCamera shake is scaled by this (subtle: the old 0.55 fort shell = ~8 px at 70 m,
        /// now ~3 px) and passes OzShakeGate (on screen + global cooldown).</summary>
        public const float ShakeGain = 0.5f;
        /// <summary>Explosion camera shake (combat-fx.js impact handler), decays in ~0.4 s. No position: UI only (end-screen stamp).</summary>
        public void Shake(float amount) { Shake(amount, focus, "ui", false); }
        /// <summary>task_flyby_fixes: the cinematic flyby camera takes the pending blast kick (the RTS camera is off meanwhile).</summary>
        public float TakeShake() { float s = shake; shake = 0f; return s; }
        /// <summary>World shake at <paramref name="at"/>: only when on screen and the gate allows it. Returns true when it kicked.
        /// always = the second part of an event whose kick the gate has just let through (not held by the pause between kicks; the
        /// two switches and the on-screen test still apply).</summary>
        public bool Shake(float amount, Vector3 at, string src, bool checkScreen = true, bool always = false)
        {
            float a = amount * ShakeGain;
            float h = Mathf.Max(1f, height), span = 2f * h / Mathf.Sin(pitch * Mathf.Deg2Rad) * Mathf.Tan(16f * Mathf.Deg2Rad);
            float px = 0.5f * a * (0.6f + h * 0.01f) / span * 1080f;
            if (!OzShakeGate.Allow(src, at, px, checkScreen, always)) return false;
            shake = Mathf.Max(shake, a); return true;
        }
        /// <summary>Eased zoom to a height (same smoothing as the wheel).</summary>
        public void ZoomTo(float h) { targetHeight = Mathf.Clamp(h, minHeight, maxHeight); }
        [Tooltip("Optional: keep this transform centred (recordings, tests)")] public Transform follow;
        /// <summary>
        /// The middle-button drag moves the view this many times the ground distance under the mouse delta (1 = the old 1:1 grab).
        /// Linear, no acceleration: the drag stays smooth and predictable.</summary>
        [Tooltip("Middle-button drag speed (x the 1:1 ground grab)")] [Range(1f, 2f)] public float middleDragFactor = 1.3f;

        /// <summary>Zod fly-to (zplayer.cpp:1761-1846): each 100 Hz frame the view moves 10 % of the remaining distance;
        /// scrolling is disabled while flying. Time-based here: t = 1 - 0.9^(dt*100).</summary>
        public void FlyTo(Vector3 worldPoint)
        {
            if (Application.isPlaying && InputLocked) { LockedFlyTos++; return; }                    // task_ending_camera_lock: minimap / toasts / Space / group jumps
            if (Application.isPlaying) AudioDirector.CameraJump(focus, worldPoint); flyTarget = new Vector3(worldPoint.x, 0, worldPoint.z); flying = true; flyStart = Time.unscaledTime;
        }
        /// <summary>
        /// (Replay / next level / menu load a new scene, which releases it), the player cannot move the view: WASD / arrows, screen-edge
        /// scroll, middle-button drag, wheel zoom and every FlyTo (minimap clicks, message / factory toasts, Space, group double taps,
        /// next-unit keys) are ignored. Only the ending's own camera (follow, ZoomTo, yaw) moves it. Counters for the Play check.</summary>
        public static bool InputLocked => OpenZEnding.LocksCamera || OpenZ.Multiplayer.DuelRuntime.MatchPlayPaused;
        public static int LockedFlyTos, LockedInputs;
        // clamped area never arrived (the focus is clamped every frame, the target was not), and keys were ignored while flying. Now the
        // clamped area never arrived (the focus is clamped every frame, the target was not), and keys were ignored while flying. Now the
        // target is clamped with the focus, any pan key cancels a fly-to or a follow, and a fly-to ends after FlyTimeout s at the latest.
        float flyStart; public const float FlyTimeout = 3f;
        Vector2 startMouse = new Vector2(-1, -1); bool mouseMoved;   // edge scroll only after the player moved the mouse

        /// <summary>v1.3 (item 25 g): the pan (keys, screen edge, drift) moves by the mean of this many last frame times (1 = the frame
        /// time itself, as before). An even frame rate gives the same steps; uneven frame times give even steps (View/OzCamFeel.cs).
        /// 1 only for the owner's before / after clip.</summary>
        public static int PanAverageFrames = 4;
        readonly OzCamFeel.PanClock panClock = new OzCamFeel.PanClock();
        /// <summary>Checks: wheel notches turned into zoom since the start (absolute).</summary>
        public static float WheelNotchesSeen;
        /// <summary>v1.3 (item 25 g): true = every wheel notch counts (OzCamFeel.WheelNotches); false = the 1.2 wheel code exactly (any
        /// scroll under 0.05 notch in one frame was one whole step). The one switch for the owner's before / after clip.
        /// v1.3 item 35: ON (true) is the 1.3 default, the fix of the 30 fps zoom; false only for the clip.</summary>
        public static bool WheelEveryNotch = true;
        /// <summary>v1.3 (item 25 g), FREE CAMERA only, a visible change for the owner's yes first (OFF until then): the floor a low tilt
        /// keeps over the ground eases (FreeFloorEaseSeconds) toward the highest ground within FreeFloorDiscM of the camera instead of
        /// following the one point under it, so the camera rises smoothly over hills; never lower than the old floor.</summary>
        public static bool FreeFloorEase = false;
        public static float FreeFloorEaseSeconds = 0.15f, FreeFloorDiscM = 4f;
        float floorEased, floorVel; int floorFrame = -10;

        // Match the Car Park reference framing at the standard 32-degree field of view.
        internal const float RadarLockHeight = 97f;
        const float RadarLockPitch = 55f;
        float startingRadarPitch;
        bool radarZoomWasLocked;
        void Start() { targetHeight = height; startingRadarPitch = pitch; Place(); }
        void OnValidate() { targetHeight = height; Place(); }

        // The pause panel accepts type-to-search even before the first click.
        // Consume held navigation keys until release when returning to the field.
        bool waitPanRelease;
        // Suppress only the key claimed by a shortcut, through its release. A held
        // Alt, a left-over modifier after focus returns or a Ctrl order no longer
        // disables four unrelated pan directions. Leave the editor's chord set alone.
        int ownedPan;
        bool ScrollKey(OzAction action,int bit,bool ctrl,bool alt)
        {
            if(!OzBindings.Held(action)){ ownedPan &= ~bit;return false; }
            if((ownedPan & bit)!=0){ if(!OzBindings.Pressed(action))return false; ownedPan &= ~bit; }
            if(!ctrl && !alt)return true;
            if(OzUeHooks.Active)return false;
            Key k=OzBindings.KeyOf(action);
            bool used=alt&&(k==Key.F||k==Key.P);
            if(ctrl && !alt)
                foreach(var def in OzBindings.Defs)
                    if(def.ctrl && OzBindings.KeyOf(def.action)==k){used=true;break;}
            if(ctrl && alt && (k==Key.W||k==Key.L||k==Key.K||k==Key.N) && GameBoot.DevArg("-ozdev"))used=true;
            if(used)ownedPan|=bit;
            return !used;
        }

        void Update()
        {
            var debug = OpenZ.Replay.DebugSession.For(ZGame.I);
            bool reviewScroll = debug?.CanScrollReviewCamera == true;
            var replay = ZGame.I ? ZGame.I.Replay : null;
            bool debugCamera = OpenZ.Replay.DebugSession.ControlsInput(ZGame.I);
            if (replay)
            {
                var menus = OpenZ.Multiplayer.DuelRuntime.I?.Menus;
                if (menus?.ReplayAllowsCameraInput != true) return;
                if (replay.Following)
                {
                    var pointer = Mouse.current;
                    if (pointer == null || !Application.isFocused ||
                        UnityEngine.EventSystems.EventSystem.current?.IsPointerOverGameObject() == true) return;
                    if (!pointer.middleButton.isPressed && !OzRightDrag.Scrolling(pointer) &&
                        pointer.scroll.ReadValue().sqrMagnitude < .0001f) return;
                    menus.TakeReplayCamera();
                }
            }
            else
            {
                if (!debugCamera && (OpenZ.Multiplayer.DuelRuntime.MatchPlayPaused || OpenZ.Multiplayer.DuelRuntime.CapturesInput)) return;
                var duel = OpenZ.Multiplayer.DuelRuntime.I;
                if (duel && duel.MatchGhost && duel.GhostFollowing)
                {
                    if (InputLocked || !Application.isFocused || OzConfirm.Blocks || OpenZHud.I && OpenZHud.I.Modal) return;
                    var pointer = Mouse.current;
                    bool cameraGesture = pointer != null &&
                        (pointer.middleButton.wasPressedThisFrame || OzRightDrag.Scrolling(pointer) || pointer.scroll.ReadValue().sqrMagnitude > .0001f) &&
                        UnityEngine.EventSystems.EventSystem.current?.IsPointerOverGameObject() != true;
                    if (!cameraGesture && !PanHeld(Keyboard.current)) return;
                    duel.SetGhostCameraMode(false);
                }
            }
            if (!Application.isPlaying) { Place(); return; }
            if (OzFpsView.HoldsCamera) return;                                                   // 1.4 fps_view: the first-person view has the camera (View/OzFpsView.cs); false while it is off
            if (targetHeight < 0) targetHeight = height;
            var kb = Keyboard.current; var mouse = Mouse.current;
            if (debugCamera)
            {
                if (debug.EditingText) kb = null;
                if (mouse != null && debug.OverPanel(mouse.position.ReadValue())) mouse = null;
            }
            if (replay)
            {
                var events = UnityEngine.EventSystems.EventSystem.current;
                if (events)
                {
                    var selected = events.currentSelectedGameObject;
                    if (selected && selected.TryGetComponent<UnityEngine.UI.InputField>(out var field) && field.isFocused) kb = null;
                    if (events.IsPointerOverGameObject()) mouse = null;
                }
            }
            Vector2 dir = Vector2.zero;
            if (!replay && InputLocked && !reviewScroll)
            {
                if ((kb != null && kb.anyKey.isPressed) || (mouse != null && Mathf.Abs(mouse.scroll.ReadValue().y) > 0.01f)) LockedInputs++;
                kb = null; mouse = null; flying = false;
            }
            if (mouse == null || !Application.isFocused) turnLeftDeg=turnHeldSec=0;
            if (freeHold && !Testing) { freeHold = false; freeBack = 0f; freeYaw0 = yaw; freeTilt0 = freeTilt; }   // free look: the testing mode ended (or the ending took the camera): the timed way back to the fixed view starts
            bool panKey = PanHeld(kb);
            if (panKey) { flying = false; if (follow && Application.isPlaying) follow = null; }
            if (flying && Time.unscaledTime - flyStart > FlyTimeout) flying = false;
            if (flying) FlyStep(Time.unscaledDeltaTime);                                                 // v1.3 item 35: the same lines, in FlyStep (the frame-rate check drives them)
            FollowStep();
            bool modifier = kb != null && (kb.ctrlKey.isPressed || kb.altKey.isPressed);   // Ctrl+A etc. are Zod orders, not pans
            if (kb != null && !flying && !OzUeHooks.Typing)                                       // 1.2 item 6 (View/OzUnitEditor.cs): not while a number box of the unit editor has the keyboard
            {
                bool ctrl=kb.ctrlKey.isPressed, alt=kb.altKey.isPressed;
                bool left=ScrollKey(OzAction.ScrollLeft,1,ctrl,alt) || kb.leftArrowKey.isPressed;
                bool right=ScrollKey(OzAction.ScrollRight,2,ctrl,alt) || kb.rightArrowKey.isPressed;
                bool up=ScrollKey(OzAction.ScrollUp,4,ctrl,alt) || kb.upArrowKey.isPressed;
                bool down=ScrollKey(OzAction.ScrollDown,8,ctrl,alt) || kb.downArrowKey.isPressed;
                if(left||right||up||down)
                {
                    flying=false;
                    if (follow && Application.isPlaying) follow=null;
                    dir=new Vector2((right?1:0)-(left?1:0),(up?1:0)-(down?1:0));
                }
            }
            if (flying && Time.unscaledTime - flyStart > FlyTimeout) flying = false;
            if (flying) FlyStep(Time.unscaledDeltaTime);
            FollowStep();
            if (mouse != null && Application.isFocused)
            {
                StepTurnKeys(kb,mouse);
                Vector2 p = mouse.position.ReadValue();
                if (mouse.middleButton.isPressed && MiddleTurns(kb) && FreeTurn(mouse.delta.ReadValue())) { }   // free look (testing mode): the middle button turns and tilts the view instead of scrolling; 1.4 MIDDLE MOUSE: with DRAG MAP, ALT TURNS VIEW only while Alt is held (View/RtsCamera.CamControls.cs)
                else if (mouse.middleButton.isPressed)
                {   // Zod middle-button "fly": the view follows the mouse delta (zplayer_events.cpp:88-109)
                    MiddleDrag(mouse.delta.ReadValue());                                                     // v1.3 item 35: the same lines, in MiddleDrag
                }
                bool rightScroll = OzRightDrag.Scrolling(mouse);                                                 // 1.4 RIGHT-DRAG SCROLL: a right press dragged past a few pixels moves the map as the middle drag does (View/OzRightDrag.cs); off (default): never
                if (rightScroll && !mouse.middleButton.isPressed) MiddleDrag(mouse.delta.ReadValue());
                if (startMouse.x < 0) startMouse = p; else if (!mouseMoved && (p - startMouse).sqrMagnitude > 16f) mouseMoved = true;
                if (mouseMoved && !flying && !OpenZHud.ArrangingNow && !mouse.middleButton.isPressed && !rightScroll && p.x >= 0 && p.y >= 0 && p.x <= Screen.width && p.y <= Screen.height)
                {
                    if (p.x < edgePx) dir.x -= 1; else if (p.x > Screen.width - edgePx) dir.x += 1;
                    if (p.y < edgePx) dir.y -= 1; else if (p.y > Screen.height - edgePx) dir.y += 1;
                }
            }
            // Report panels may own clicks and drags. The wheel still belongs to the review camera.
            var wheelMouse = reviewScroll ? Mouse.current : mouse;
            if (wheelMouse != null && Application.isFocused)
                WheelInput(OzTrackpadScroll.Wheel(this, wheelMouse, kb, flying, reviewScroll), Time.unscaledDeltaTime);
            UpdateConfine(kb);
            bool radarZoom = !reviewScroll && OzRadarLoss.I && OzRadarLoss.I.Zoom;
            if (radarZoom || radarZoomWasLocked)
            {
                pitch = Mathf.MoveTowards(pitch, radarZoom ? RadarLockPitch : startingRadarPitch, 150 * Time.unscaledDeltaTime);
                if (radarZoom)
                {
                    targetHeight = Mathf.Clamp(RadarLockHeight, minHeight, maxHeight);
                    freeTilt = Mathf.Clamp(freeTilt, RadarLockPitch - pitch, 89f - pitch);
                }
                radarZoomWasLocked = radarZoom || !Mathf.Approximately(pitch, startingRadarPitch);
            }
            FeelStep(Time.unscaledDeltaTime, dir, kb != null && kb.shiftKey.isPressed);                 // v1.3 item 35: the same lines, in FeelStep (pan, zoom ease, free look back, yaw ease)
            Place();
        }

        // ------------------------------------------------------------------ v1.3 item 35: the frame's camera steps
        // Update calls these with Time.unscaledDeltaTime, in this order: FlyStep, FollowStep, MiddleDrag, WheelInput, FeelStep, Place.
        // They hold exactly the lines Update held (same order, same values); only the frame time arrives as dt. Editor check
        // OzV13CamFpsCheck drives them with simulated 30 / 45 / 60 fps frame times (no Play, no level).

        /// <summary>The camera is on a fly-to (minimap click, message, Space, group key).</summary>
        public bool Flying => flying;
        /// <summary>The height the eased zoom is heading for.</summary>
        public float TargetHeight => targetHeight < 0f ? height : targetHeight;

        /// <summary>Zod fly-to, one frame: 10 % of the way per 100 Hz frame, t = 1 - 0.9^(dt*100) (exact at any frame rate).</summary>
        public void FlyStep(float dt)
        {
            if (!flying) return;
            float t = 1f - Mathf.Pow(0.9f, dt * 100f);
            focus = Vector3.Lerp(focus, flyTarget, t);
            if ((focus - flyTarget).sqrMagnitude < 0.01f) { focus = flyTarget; flying = false; }
        }

        /// <summary>Follow (the ending's camera target, dev tests): the focus is the followed point itself (no time in it).</summary>
        public void FollowStep()
        {
            if (follow) { focus = new Vector3(follow.position.x, 0, follow.position.z); flying = false; }
        }

        /// <summary>Middle-button drag by one frame's mouse travel (pixels; the input sums every move of the frame, so the ground
        /// moves the same at any frame rate).</summary>
        public void MiddleDrag(Vector2 md)
        {
            float mPerPx = 2f * height * Mathf.Tan(16f * Mathf.Deg2Rad) / Mathf.Max(1, Screen.height) / Mathf.Sin(pitch * Mathf.Deg2Rad);
            focus += DragHeading(new Vector3(md.x, 0, md.y)) * (mPerPx * Mathf.Max(0.1f, middleDragFactor) * OzCamControls.ScrollFactor); flying = false;   // 1.4: SCROLL SPEED (x 1 at 100 %), a turned view's drag along its heading (View/RtsCamera.CamControls.cs)
        }

        /// <summary>One frame of wheel (the scroll the input summed over the frame). v1.3 (item 25 g): every notch counts, one notch of a
        /// normal wheel = one wheelStep (15 %) as before; a touchpad zooms by as much as it scrolled (View/OzCamFeel.cs); the eased
        /// zoom is in FeelStep. v1.3 item 35: the most notches one frame takes is OzTrackpadMath.MaxNotchesFor(dt): 3 at 50 fps and
        /// faster (as before), below 50 fps 180 a second (the 60 fps limit), so a slow frame no longer drops notches a fast one keeps.</summary>
        public void WheelInput(float wheel, float dt)
        {
            if (!(Mathf.Abs(wheel) > 0.01f)) return;
            if (targetHeight < 0) targetHeight = height;
            float notches;
            if (WheelEveryNotch) notches = OzCamFeel.WheelNotches(wheel, OzTrackpadScroll.PerNotch(), OzTrackpadMath.MaxNotchesFor(dt));
            else { notches = Mathf.Clamp(wheel / 120f, -3f, 3f); if (Mathf.Abs(notches) < 0.05f) notches = Mathf.Sign(wheel); }   // 1.2 exactly (review: the before / after clip, one switch)
            if (notches != 0f) targetHeight = Mathf.Clamp(targetHeight * Mathf.Pow(1f - wheelStep, notches), minHeight, maxHeight);
            WheelNotchesSeen += Mathf.Abs(notches);
        }

        /// <summary>The rest of the frame: the pan by the scroll direction (keys, screen edge; drift), the hold ramp and SHIFT, the eased
        /// zoom, the free look's way back and the yaw ease. dt = the frame time (Update: Time.unscaledDeltaTime). Every rate here is
        /// per second or an exact exponential in dt.</summary>
        public void FeelStep(float dt, Vector2 dir, bool shift)
        {
            if (targetHeight < 0) targetHeight = height;
            float panDt = panClock.Step(dt, PanAverageFrames);
            height = Mathf.SmoothDamp(height, targetHeight, ref zoomVel, zoomSmooth, Mathf.Infinity, dt);
            float speed = PanSpeedAt(height);                                                          // the old zoom span 22..230 m: the same speed at every height as before the new zoom limits (RtsCamera.ZoomLimits.cs)
            Vector2 move = dir.normalized * speed * ScrollBoost(dir, shift, dt) * OzCamControls.ScrollFactor + autoDrift;   // prebuilt_camera_scroll_boost; 1.4 SCROLL SPEED (UI/OzCamControls.cs): x 1 at the default 100 %
            var mv = new Vector3(move.x, 0, move.y);
            if (Mathf.Abs(yaw) > 0.01f) mv = Quaternion.Euler(0f, yaw, 0f) * mv;                       // bundle_fort_cannon_feel (1): pans follow a turned view
            focus += mv * panDt;                                                                       // v1.3 (item 25 g): a smoothed frame time (the same distance, even steps)
            if (freeBack >= 0f)
            {   // free look, testing mode off: back to the fixed view in FreeBackSeconds (smoothstep, unscaled time); a script that holds the yaw keeps it
                freeBack = Mathf.Min(1f, freeBack + dt / FreeBackSeconds);
                float left = 1f - freeBack * freeBack * (3f - 2f * freeBack);
                if (!yawHeld) { yaw = freeYaw0 * left; yawVel = 0f; }
                freeTilt = freeTilt0 * left;
                if (freeBack >= 1f) freeBack = -1f;
            }
            else if (!yawHeld && !freeHold && Mathf.Abs(yaw) > 0.001f)
            {   // released by its script: back to north-up, eased (the end screen covers it)
                yaw = Mathf.SmoothDampAngle(yaw, 0f, ref yawVel, 0.9f, Mathf.Infinity, dt);
                if (Mathf.Abs(yaw) < 0.02f) { yaw = 0f; yawVel = 0f; unclamped = false; }
            }
        }

        /// <summary>prebuilt_camera_scroll_boost: the scroll speed multiplier = hold ramp x eased SHIFT. WASD / arrows and the screen
        /// edge (corners too) share one hold. Unscaled time, so pause and slow motion do not change it, and frame-rate independent.
        /// No scroll direction (keys up, the mouse off the edge, a fly-to, the ending lock: kb and mouse are null there)
        /// = released: the ramp restarts at x1 (the earlier project). A turn over holdRampResetAngle (default 180 = never) restarts the hold timer, the speed eases down.
        /// SHIFT eases in and out over shiftEase s (smoothstep). Map clamping stays in Place().</summary>
        float ScrollBoost(Vector2 dir, bool shift, float dt)
        {
            shiftT = Mathf.MoveTowards(shiftT, shift ? 1f : 0f, dt / Mathf.Max(0.001f, shiftEase));
            shiftMul = Mathf.Lerp(1f, Mathf.Max(0.1f, shiftBoost), shiftT * shiftT * (3f - 2f * shiftT));
            if (dir == Vector2.zero)
            {
                if (holdTime >= 1f)
                    Debug.Log($"[OpenZ Camera] scroll hold {holdTime:0.00} s: ramp peak x{holdPeak:0.00}, SHIFT peak x{shiftPeak:0.00}, combined peak x{comboPeak:0.00} (cap x{comboMax:0.##}), {holdTurns} turn restart(s); released, ramp reset to x1");
                holdTime = 0f; holdBoost = 1f; holdPeak = 1f; shiftPeak = 1f; comboPeak = 1f; holdTurns = 0; holdDir = Vector2.zero;
                return shiftMul;
            }
            Vector2 d = dir.normalized;
            if (holdDir == Vector2.zero) holdDir = d;
            else if (Vector2.Angle(d, holdDir) > holdRampResetAngle) { holdTime = 0f; holdDir = d; holdTurns++; }
            holdTime += dt;
            float target = holdTime > holdRampDelay ? 1f + Mathf.Min(Mathf.Max(0f, holdRampMax), (holdTime - holdRampDelay) * Mathf.Max(0f, holdRampRate)) : 1f;
            holdBoost += (target - holdBoost) * (1f - Mathf.Pow(1f - Mathf.Clamp(holdRampFollow, 0.01f, 1f), dt * 60f));
            holdPeak = Mathf.Max(holdPeak, holdBoost); shiftPeak = Mathf.Max(shiftPeak, shiftMul);
            float combo = Mathf.Min(holdBoost * shiftMul, Mathf.Max(1f, comboMax));                   // task_camera_scroll_boost: ramp x SHIFT capped (x4.5)
            comboPeak = Mathf.Max(comboPeak, combo);
            return combo;
        }


        // window edge is not a screen edge); holding Alt releases it (Alt is a modifier only: Alt+right = plain move keeps working),
        // the pause menu and a window without focus release it too, edge scroll OFF never confines. Fullscreen is never touched (the
        // OS already keeps the cursor on the game). Not applied inside the editor (the Game view would trap the mouse; the decision
        // is still logged) unless ConfineInEditor.
        public static bool ConfineInEditor = false;
        public static string ConfineState = "";
        bool confineWant, confineSet; string confineWhy = "";
        void UpdateConfine(Keyboard kb)
        {
            bool windowed = Screen.fullScreenMode == FullScreenMode.Windowed;
            bool alt = kb != null && (kb.leftAltKey.isPressed || kb.rightAltKey.isPressed);
            var g = ZGame.I; bool paused = g != null && g.paused && !OzTacticalPause.Frozen;   // 1.5 tactical_pause_megashake: frozen time keeps the edge scroll
            bool want = windowed && edgePx > 0f && Application.isFocused && !alt && !paused;
            string why = !windowed ? "fullscreen: untouched" : edgePx <= 0f ? "edge scroll off" : !Application.isFocused ? "window not focused" : alt ? "Alt held: released" : paused ? "paused: released" : "windowed: confined for edge scroll (hold Alt to release)";
            bool apply = !Application.isEditor || ConfineInEditor;
            if (windowed || confineSet)
            {
                var mode = want && apply ? CursorLockMode.Confined : CursorLockMode.None;
                if (Cursor.lockState != mode) Cursor.lockState = mode;
                confineSet = mode == CursorLockMode.Confined;
            }
            if (want != confineWant || why != confineWhy)
            {
                confineWant = want; confineWhy = why;
                ConfineState = (want ? "CONFINED" : "FREE") + " · " + why + (apply ? "" : " (editor: not applied)");
                Debug.Log($"[OpenZ Camera] mouse {ConfineState}");
            }
        }

        void OnDisable() { ownedPan=0; EndTactical(); FreeLookOff(); if (Application.isPlaying && confineSet) { Cursor.lockState = CursorLockMode.None; confineSet = false; } }   // another camera takes over (briefing flight, cinematic modes): the free look ends with it

        public void SetHeightImmediate(float h) { if (OpenZ.Multiplayer.DuelRuntime.MatchPlayPaused) return; height = targetHeight = Mathf.Clamp(h, minHeight, maxHeight); zoomVel = 0; Place(); }

        /// <summary>Touch and gamepad (OzTouch.cs): move the view as if the ground were dragged by px screen pixels (two fingers: their
        /// travel; a stick: against its push). Metres per pixel as the middle-button drag measures them at the screen centre, the
        /// up / down travel divided by the sine of the pitch (the ground is seen at a slant), so the point under the fingers stays
        /// under them. A fly-to or a follow ends, as for a pan key; the map limits apply as always (Place). Ignored while the
        /// ending holds the view.</summary>
        public void DragPixels(Vector2 px, bool reviewScroll = false)
        {
            if (!Application.isPlaying || InputLocked && !reviewScroll) return;
            float sin = Mathf.Max(0.3f, Mathf.Sin(pitch * Mathf.Deg2Rad));
            float mPerPx = 2f * height * Mathf.Tan(16f * Mathf.Deg2Rad) / Mathf.Max(1, Screen.height) / sin;
            var mv = new Vector3(-px.x, 0f, -px.y / sin) * mPerPx;
            if (Mathf.Abs(yaw) > 0.01f) mv = Quaternion.Euler(0f, yaw, 0f) * mv;
            focus += mv; flying = false; if (follow) follow = null;
        }

        /// <summary>Touch and gamepad: zoom by a factor of the height (under 1 = closer), eased and limited like the wheel.</summary>
        public void ZoomBy(float factor, bool reviewScroll = false)
        {
            if (!Application.isPlaying || InputLocked && !reviewScroll || factor <= 0f) return;
            if (targetHeight < 0) targetHeight = height;
            targetHeight = Mathf.Clamp(targetHeight * factor, minHeight, maxHeight);
        }

        /// <summary>
        /// metres the focus stops short of the north edge, and may go farther south, at the widest zoom (eased in from 70 m). Set by the
        /// level (OzL16Outskirts); 0 elsewhere.</summary>
        [System.NonSerialized] public float northCut, southGive, sideCut;

        static bool PanHeld(Keyboard kb) => kb != null &&
            (kb.leftArrowKey.isPressed || kb.rightArrowKey.isPressed || kb.upArrowKey.isPressed || kb.downArrowKey.isPressed ||
             !(kb.ctrlKey.isPressed || kb.altKey.isPressed) && (OzBindings.Held(OzAction.ScrollLeft) || OzBindings.Held(OzAction.ScrollRight) ||
             OzBindings.Held(OzAction.ScrollUp) || OzBindings.Held(OzAction.ScrollDown)));

        internal void FocusGhostView(Vector3 observedFocus, float observedHeight)
        {
            follow = null;
            focus = observedFocus;
            height = targetHeight = observedHeight;
            zoomVel = 0;
            flying = false;
        }

        public void Place()
        {
            float h = Mathf.Clamp(height, minHeight, maxHeight);
            // keep the frame inside the map: the lower screen edge hits the ground ~0.42 h behind the focus at pitch 55 / FOV 32
            float south = Mathf.Min(h * 0.42f, mapSizeMeters.y * 0.45f), side = Mathf.Min(h * 0.3f, mapSizeMeters.x * 0.45f);
            south = OzCamEdge.South(this, h, south);                                                       // the lower limit gives way just far enough to lift a building, flag or gun out from under the HUD panels (OzCamEdge.cs)
            if (!unclamped || !Application.isPlaying)
            {
                { float sideK = sideCut * Mathf.InverseLerp(70f, maxHeight, h), sLo = side + sideK, sHi = mapSizeMeters.x - side - sideK; if (sLo > sHi) { sLo = sHi = mapSizeMeters.x * 0.5f; } focus.x = Mathf.Clamp(focus.x, sLo, sHi); }   // 1.2 item 29: a level's side cut at the widest zoom
                float wideK = Mathf.InverseLerp(70f, maxHeight, h);                                              // 1.2: a level's own limits at the widest zoom (none at the normal 70 m)
                focus.z = Mathf.Clamp(focus.z, -mapSizeMeters.y + south - southGive * wideK, -Mathf.Min(10f, mapSizeMeters.y * 0.1f) - northCut * wideK);
            }
            flyTarget.x = Mathf.Clamp(flyTarget.x, side, mapSizeMeters.x - side);                            // NB36: a reachable target
            flyTarget.z = Mathf.Clamp(flyTarget.z, -mapSizeMeters.y + south, -Mathf.Min(10f, mapSizeMeters.y * 0.1f));
            float back = h / Mathf.Tan(pitch * Mathf.Deg2Rad);
            Vector3 jitter = Vector3.zero;
            if (Application.isPlaying && shake > 0.001f && !OzShakeGate.SettingOn) shake = 0f;          // bundle_exe2_fx: SCREEN SHAKE off / CALM SCREEN
            if (Application.isPlaying && shake > 0.001f)
            {
                jitter = new Vector3(Mathf.PerlinNoise(Time.time * 31f, 0.3f) - 0.5f, Mathf.PerlinNoise(0.7f, Time.time * 29f) - 0.5f, Mathf.PerlinNoise(Time.time * 23f, 5.1f) - 0.5f) * shake * (0.6f + h * 0.01f);
                shake *= Mathf.Exp(-OpenZEnding.CameraStep * 7f);
            }
            ShakeOffset = jitter;
            float yw = Application.isPlaying ? yaw : 0f;
            if (Application.isPlaying && freeTilt != 0f) { PlaceFree(h, yw, jitter); return; }               // free look (testing mode): another tilt at the same distance; never taken outside it
            transform.position = focus + Quaternion.Euler(0f, yw, 0f) * new Vector3(0, h, -back) + jitter;   // bundle_fort_cannon_feel (1): yaw 0 = the old north-up view
            transform.rotation = Quaternion.Euler(pitch, yw, 0);
            if (Application.isPlaying && follow) OpenZEnding.FrameBlast(this, jitter);
        }

        /// <summary>Free look: the camera stands as far from the focus as the fixed view does at this zoom (tilted lower than the fixed
        /// view near the closest zoom a little farther, so the nearest ground on screen is never nearer than the fixed view's at the
        /// closest zoom: RtsCamera.FreeNear.cs), at the free tilt, and looks at the focus. Tilted low it keeps a floor under it and
        /// still looks at the focus: FreeFloor m inside the map (over every building), rising within FreeEdgeBlend m of the map border
        /// to the old closest height (FreeEdgeHeight, the outer scenery), and FreeClear m over the terrain; never higher than the fixed
        /// view's own camera.</summary>
        /// <summary>v1.3 FreeFloorEase: the floor from the highest ground within FreeFloorDiscM (8 points round the camera and the one
        /// under it), eased over FreeFloorEaseSeconds, never under `hard` (the old floor of this frame). A first frame, or one after a
        /// pause in the free look, starts on the target.</summary>
        float EasedFloor(ZGame g, Vector3 at, float baseFloor, float h, float hard)
        {
            float ty = g.TerrainY(at.x, at.z), r = FreeFloorDiscM;
            for (int i = 0; i < 8; i++) { float a = i * (Mathf.PI * 0.25f); ty = Mathf.Max(ty, g.TerrainY(at.x + Mathf.Cos(a) * r, at.z + Mathf.Sin(a) * r)); }
            float soft = Mathf.Min(Mathf.Max(baseFloor, ty + FreeClear), h) - focus.y;
            if (floorFrame != Time.frameCount - 1 && floorFrame != Time.frameCount) { floorEased = soft; floorVel = 0f; }
            else if (floorFrame != Time.frameCount) floorEased = Mathf.SmoothDamp(floorEased, soft, ref floorVel, Mathf.Max(0.01f, FreeFloorEaseSeconds), Mathf.Infinity, Time.unscaledDeltaTime);
            floorFrame = Time.frameCount;
            return Mathf.Max(floorEased, hard);
        }

        void PlaceFree(float h, float yw, Vector3 jitter)
        {
            float d = h / Mathf.Sin(pitch * Mathf.Deg2Rad), t = pitch + freeTilt, r = t * Mathf.Deg2Rad;
            d = FreeNearDistance(h, d, t);                                                                     // 1.2 item 54: a low tilt near the closest zoom backs off (RtsCamera.FreeNear.cs)
            var turn = Quaternion.Euler(0f, yw, 0f);
            var arm = new Vector3(0f, d * Mathf.Sin(r), -d * Mathf.Cos(r));
            if (freeTilt < 0f)
            {
                var at = focus + turn * arm; var g = ZGame.I;
                float inside = Mathf.Min(Mathf.Min(at.x, mapSizeMeters.x - at.x), Mathf.Min(-at.z, mapSizeMeters.y + at.z));   // m inside the map rectangle (under 0 = outside)
                float floor = Mathf.Lerp(Mathf.Max(FreeEdgeHeight, FreeFloor), FreeFloor, Mathf.Clamp01(inside / FreeEdgeBlend));   // at the border the old closest height (22 m), as before the new zoom limits (RtsCamera.ZoomLimits.cs)
                float baseFloor = floor;
                if (g != null) floor = Mathf.Max(floor, g.TerrainY(at.x, at.z) + FreeClear);
                floor = Mathf.Min(floor, h) - focus.y;
                if (FreeFloorEase && g != null) floor = EasedFloor(g, at, baseFloor, h, floor);
                if (arm.y < floor) { arm.y = floor; t = Mathf.Atan2(arm.y, -arm.z) * Mathf.Rad2Deg; }
            }
            transform.position = focus + turn * arm + jitter;
            transform.rotation = Quaternion.Euler(t, yw, 0f);
        }
    }
}

// OpenZ (GPL-3.0) - version 1.6 task 1 (deep optimisation), kit perf16_far_units: UNITS NOBODY CAN SEE STOP RUNNING THEIR DRESS EVERY FRAME.
// Units far off the screen ran all their per-frame view scripts anyway (UnitView.Sync places, steers, tilts, samples the ground and drives
// the animator; UnitAim scans for a target and solves the gun; WeaponHold solves the grip). Their PICTURE is already skipped by the
// engine; this cuts the script work only. Renderers, shadows, animators, lamps, particles and materials are never touched, no script is
// disabled, nothing the rules read is written (the same match gives the same result with the switch off and on).
//
// Once a frame (LateUpdate, order 55: after the RTS camera moved in its Update, before UnitView 60, UnitAim 62, WeaponHold 80) each
// living unit view gets ozFar: its RULES point lies outside the player camera's ground box (the four corner rays on a floor 8 m under
// the focus ground) grown by the margin = the largest of MarginM (25 m), the reach of a 6 m thing's shadow at the sun's height (10 to
// 60 m), at night LampM (the longest unit lamp's reach and pool) and 3 x the camera's ground move of the last frame; and it has been
// outside for OutSec (0.5 s). Awake at once when it comes inside.
// NEVER far: a target, a shot of its own or a hit taken in the last BusySec (2 s), dying, reacting, an antic, rammed, leaving a
// factory, a tower gun not yet on its pad. EVERYONE awake: the switch off; not plain play (no game / world, paused or the clock stopped,
// game over, the main camera not the live RTS camera, first-person view, the ending's camera, the unit editor); another enabled game
// camera that draws the units' layer, or one rendered by hand in the last 0.5 s; a view corner over the horizon; the camera moved more
// than JumpM (40 m) in a frame (a minimap click, a focus key: everyone awake for 2 frames).
// A far unit runs UnitView.Sync, UnitAim's turn and the WeaponHold pose only on every Every-th frame (staggered by unit id) with the
// skipped frames' time summed and handed in (Skip), so springs, clocks and gaits keep real speed. A unit that wakes runs everything it
// skipped in that same frame before the camera draws (each hooked LateUpdate runs after order 55). UnitAim's target scan (4 a second)
// waits while far and runs on the first awake frame.
// NOT skipped: death handling, the 'left the world' test and Hide, the separation solver, the track-mark, minimap, fog, sound and
// selection feeds (they read the rules or the transform as before).
// Switch: OzFarUnits.On (false = every hook returns at once on 1.5's path). Test builds only: -ozfar 0|1, -ozperfold = off.
using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace OpenZ
{
    [DefaultExecutionOrder(55)]
    public sealed class OzFarUnits : MonoBehaviour
    {
        public static bool On = true;
        public static int Every = 4;
        public static float MarginM = 25f, JumpM = 40f, OutSec = 0.5f, BusySec = 2f, LampM = 45f, OtherCamSec = 0.5f;

        /// <summary>This frame's decision allows far skips (plain play, nothing else draws the units).</summary>
        public static bool Active { get; private set; }
        /// <summary>Checks: far views at the last decision, views decided, skipped hook calls (all time), decisions made.</summary>
        public static int FarNow, ViewsNow;
        public static long SkippedCalls, Decisions, Wakes;
        public static string LastWhy = "";
        /// <summary>Bench only (OzBench16): one log line every 5 s.</summary>
        public static bool BenchLog;
        static OzFarUnits I;

        /// <summary>One per hook and view: the time of the skipped frames, the frame last counted.</summary>
        public struct Slot { public float acc; public int frame; }

        // ------------------------------------------------------------------ hooks (UnitView, UnitAim, WeaponHold)
        /// <summary>true = skip this call. Otherwise step = the time since this hook last ran (1.5: Time.deltaTime).</summary>
        public static bool Skip(ref Slot s, UnitView v, bool busy, out float step)
        {
            if (!On) { step = Time.deltaTime; return false; }                                         // 1.5's path, exactly
            int f = Time.frameCount;
            if (s.frame != f) { s.acc += Time.deltaTime; s.frame = f; }
            if (!busy && Active && v && v.ozFar && v.Obj != null && ((f + (v.Obj.Id & 0x3fffffff)) % Every) != 0) { SkippedCalls++; step = 0f; return true; }
            step = s.acc; s.acc = 0f; return false;
        }

        /// <summary>A pose writer without a clock (WeaponHold): true = skip this frame.</summary>
        public static bool SkipPose(UnitView v)
        {
            if (!On || !Active || !v || !(v.ozFar || (UnseenPose && v.ozUnseen)) || v.Obj == null) return false;
            if (((Time.frameCount + (v.Obj.Id & 0x3fffffff)) % Every) == 0) return false;
            SkippedCalls++; return true;
        }

        /// <summary>1.6 round 2 (the 280-unit profile): UNSEEN = outside the same grown view box for OutSec, whatever it is doing in the
        /// rules (fighting, shot at): for writers that only dress the unit's own picture and keep no clock (the weapon grip every 4th
        /// frame, the belt and hose mesh not at all). Never unseen: dying, reacting, in an antic, rammed, leaving a factory. Everyone
        /// seen whenever far units are all awake (pause, other cameras, a camera jump ...). false = as before this round.</summary>
        public static bool UnseenPose = true;
        public static int UnseenNow;
        public static bool Unseen(UnitView v) => On && UnseenPose && Active && v && v.ozUnseen;

                                                                                                                                          
                                                                                                                                      
                                                                                                                                    
                                                                                                                                        
                                                                                                                                     
                                                                                                                                            
                                                                                                                                          
                                                                                                                                    
                                           
        public static bool UnseenBody = false;
        public const int AwakeFrames = 3;
        public static long BodyOffs;
        public static int BodyOffNow => bodyOff.Count;
        public static bool UnseenBodyOf(UnitView v) => On && UnseenBody && Active && v && v.ozUnseen;
        static readonly System.Collections.Generic.List<UnitView> bodyOff = new System.Collections.Generic.List<UnitView>(128), awake = new System.Collections.Generic.List<UnitView>(64);
        static readonly System.Collections.Generic.List<Renderer> rsTmp = new System.Collections.Generic.List<Renderer>(64);

        static void BodyOff(UnitView v)
        {
            if (v.ozBodyOff) return;
            v.GetComponentsInChildren(false, rsTmp);
            int n = 0;
            for (int i = 0; i < rsTmp.Count; i++) { var r = rsTmp[i]; if (r && r.shadowCastingMode != ShadowCastingMode.Off) n++; }
            if (n == 0) { rsTmp.Clear(); return; }
            var rs = new Renderer[n]; var ms = new ShadowCastingMode[n]; n = 0;
            for (int i = 0; i < rsTmp.Count; i++) { var r = rsTmp[i]; if (!r || r.shadowCastingMode == ShadowCastingMode.Off) continue; rs[n] = r; ms[n] = r.shadowCastingMode; r.shadowCastingMode = ShadowCastingMode.Off; n++; }
            rsTmp.Clear();
            v.ozShRs = rs; v.ozShModes = ms; v.ozBodyOff = true; bodyOff.Add(v); BodyOffs++;
        }

        static void BodyOn(UnitView v, bool keepInList = false)
        {
            if (!v.ozBodyOff) return;
            v.ozBodyOff = false;
            var rs = v.ozShRs; var ms = v.ozShModes;
            if (rs != null) for (int i = 0; i < rs.Length; i++) { var r = rs[i]; if (r && r.shadowCastingMode == ShadowCastingMode.Off) r.shadowCastingMode = ms[i]; }   // one that something else switched since keeps what it was given
            v.ozShRs = null; v.ozShModes = null;
            if (!keepInList) bodyOff.Remove(v);
            var a = v.OzAnim;
            if (a && v.ozAwakeUntil == 0) { v.ozCullBefore = a.cullingMode; a.cullingMode = AnimatorCullingMode.AlwaysAnimate; v.ozAwakeUntil = Time.frameCount + AwakeFrames; awake.Add(v); }
        }

        static void BodyOnAll()
        {
            for (int i = 0; i < bodyOff.Count; i++) { var v = bodyOff[i]; if (v) BodyOn(v, true); }
            bodyOff.Clear();
        }

        /// <summary>The animators that were woken go back to their own culling mode after AwakeFrames frames.</summary>
        static void AwakeStep()
        {
            for (int i = awake.Count - 1; i >= 0; i--)
            {
                var v = awake[i];
                if (v && Time.frameCount <= v.ozAwakeUntil) continue;
                if (v) { var a = v.OzAnim; if (a && a.cullingMode == AnimatorCullingMode.AlwaysAnimate) a.cullingMode = v.ozCullBefore; v.ozAwakeUntil = 0; }
                awake.RemoveAt(i);
            }
        }

        /// <summary>A camera jump is met here, in Update (after the RTS camera's own Update, before the animators run): everyone awake.</summary>
        void Update()
        {
            if (awake.Count > 0) AwakeStep();
            if (!On || !Active || !rtsCam || !hasCam) return;
            var cp = rtsCam.transform.position; cp.y = 0f;
            if ((cp - lastCam).magnitude > JumpM) { wakeUntil = Time.frameCount + 2; WakeAll("camera jump"); }
        }

        /// <summary>UnitAim's 4-a-second target scan waits while the unit is far.</summary>
        public static bool HoldScan(UnitView v) => On && Active && v && v.ozFar;

        // ------------------------------------------------------------------ boot
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetSession() { On = true; UnseenPose = true; UnseenBody = false; bodyOff.Clear(); awake.Clear(); BodyOffs = 0; Active = false; FarNow = ViewsNow = UnseenNow = 0; SkippedCalls = Decisions = Wakes = 0; I = null; BenchLog = false; }

        /// <summary>Editor only: a one-shot pref read at the next Play (ArmEditor(false) = this Play runs with 1.5's behaviour).</summary>
        public const string EditorPref = "oz_far_arm";
        public static void ArmEditor(bool on) { PlayerPrefs.SetInt(EditorPref, on ? 1 : 0); PlayerPrefs.Save(); }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Boot()
        {
            if (!OzRelease.IsRelease)
            {
                try
                {
                    var a = Environment.GetCommandLineArgs();
                    for (int i = 0; i < a.Length; i++)
                    {
                        if (string.Equals(a[i], "-ozperfold", StringComparison.OrdinalIgnoreCase)) On = false;
                        if (string.Equals(a[i], "-ozfar", StringComparison.OrdinalIgnoreCase) && i + 1 < a.Length) On = a[i + 1].Trim() != "0";
                        if (string.Equals(a[i], "-ozunseen", StringComparison.OrdinalIgnoreCase) && i + 1 < a.Length) UnseenPose = a[i + 1].Trim() != "0";
                        if (string.Equals(a[i], "-ozunseenbody", StringComparison.OrdinalIgnoreCase) && i + 1 < a.Length) UnseenBody = a[i + 1].Trim() != "0";
                    }
                }
                catch { }
            }
            if (Application.isEditor) { try { if (PlayerPrefs.HasKey(EditorPref)) { On = PlayerPrefs.GetInt(EditorPref, 1) != 0; PlayerPrefs.DeleteKey(EditorPref); PlayerPrefs.Save(); } } catch { } }
            if (I) return;
            var go = new GameObject("OzFarUnits"); DontDestroyOnLoad(go); go.hideFlags = HideFlags.HideInHierarchy; I = go.AddComponent<OzFarUnits>();
            Debug.Log("[OpenZ Perf] far units " + (On ? "on" : "OFF (as 1.5)") + " (every " + Every + ", margin " + MarginM + " m, jump " + JumpM + " m; unseen dress " + (On && UnseenPose ? "on" : "off") + "; unseen body (shadows, animation, legs) " + (On && UnseenBody ? "on" : "off") + ")");
        }

        void OnEnable() { RenderPipelineManager.beginCameraRendering += OnCam; UnityEngine.SceneManagement.SceneManager.sceneLoaded += OnScene; }
        void OnDisable() { RenderPipelineManager.beginCameraRendering -= OnCam; UnityEngine.SceneManagement.SceneManager.sceneLoaded -= OnScene; }
        void OnDestroy() { if (I == this) I = null; }
        void OnScene(UnityEngine.SceneManagement.Scene s, UnityEngine.SceneManagement.LoadSceneMode m) { Active = false; hasCam = false; rts = null; rtsCam = null; wakeUntil = Time.frameCount + 2; bodyOff.Clear(); awake.Clear(); }

        // ------------------------------------------------------------------ the decision
        RtsCamera rts; Camera rtsCam; Vector3 lastCam; bool hasCam; int wakeUntil = -1, otherCamFrame = -1000; float lastLog;
        static readonly Camera[] camBuf = new Camera[32];
        int unitMask = ~0;

        void OnCam(ScriptableRenderContext ctx, Camera c)
        {
            if (!c || c == rtsCam || c.cameraType != CameraType.Game || !rtsCam) return;
            if ((c.cullingMask & unitMask) == 0) return;
            otherCamFrame = Time.frameCount;                                                            // a hand-made or extra camera drew the units: awake for 0.5 s
        }

        bool PlainPlay(ZGame g, out Camera cam, out string why)
        {
            cam = null; why = "";
            if (!g || g.World == null) { why = "no game"; return false; }
            if (g.paused || Time.timeScale <= 0f) { why = "paused"; return false; }
            if (g.World.GameOver) { why = "game over"; return false; }
            cam = Camera.main;
            if (!cam || !cam.isActiveAndEnabled) { why = "no main camera"; return false; }
            if (rtsCam != cam) { rtsCam = cam; rts = cam.GetComponent<RtsCamera>(); hasCam = false; }
            if (!rts || !rts.isActiveAndEnabled) { why = "not the RTS camera"; return false; }
            if (OzFpsView.On) { why = "first person"; return false; }
            if (OpenZEnding.Running || OpenZEnding.LocksCamera) { why = "ending camera"; return false; }
            if (OzUeHooks.Active) { why = "unit editor"; return false; }
            if (Time.frameCount - otherCamFrame < Mathf.Max(1, Mathf.RoundToInt(OtherCamSec / Mathf.Max(1e-3f, Time.unscaledDeltaTime)))) { why = "other camera drew"; return false; }
            int n = Camera.allCamerasCount <= camBuf.Length ? Camera.GetAllCameras(camBuf) : -1;
            if (n < 0) { why = "many cameras"; return false; }
            for (int i = 0; i < n; i++)
            {
                var c = camBuf[i]; if (!c || c == cam || c.cameraType != CameraType.Game) continue;
                if ((c.cullingMask & unitMask) != 0) { why = "other camera " + c.name; return false; }
            }
            return true;
        }

        bool Box(Camera cam, float floorY, float grow, out Vector4 box)
        {
            box = default;
            float x0 = float.MaxValue, z0 = float.MaxValue, x1 = float.MinValue, z1 = float.MinValue;
            for (int k = 0; k < 4; k++)
            {
                var r = cam.ViewportPointToRay(new Vector3(k & 1, k >> 1, 0f));
                if (r.direction.y > -0.05f) return false;                                                // a corner at or over the horizon
                var p = r.origin + r.direction * ((r.origin.y - floorY) / -r.direction.y);
                if (p.x < x0) x0 = p.x; if (p.x > x1) x1 = p.x; if (p.z < z0) z0 = p.z; if (p.z > z1) z1 = p.z;
            }
            box = new Vector4(x0 - grow, z0 - grow, x1 + grow, z1 + grow);
            return true;
        }

        static float ShadowReach()
        {
            var sun = RenderSettings.sun;
            float up = sun ? -sun.transform.forward.y : 0.5f;
            return up > 0.02f ? Mathf.Clamp(6f * Mathf.Sqrt(Mathf.Max(0f, 1f - up * up)) / up, 10f, 60f) : 60f;
        }

        void LateUpdate()
        {
            if (!On) { if (Active) WakeAll("off"); BenchLine(); return; }
            var g = ZGame.I;
            if (!PlainPlay(g, out var cam, out var why)) { WakeAll(why); BenchLine(); return; }
            var cp = cam.transform.position; cp.y = 0f;
            float move = hasCam ? (cp - lastCam).magnitude : 0f; lastCam = cp; hasCam = true;
            if (move > JumpM) wakeUntil = Time.frameCount + 2;
            if (Time.frameCount < wakeUntil) { WakeAll("camera jump"); return; }
            float floorY = (rts ? g.GroundY(rts.focus.x, rts.focus.z) : 0f) - 8f;
            float grow = Mathf.Max(MarginM, ShadowReach());
            if (NightGrade.NightK > 0.01f) grow = Mathf.Max(grow, LampM);
            grow += 3f * move;
            if (!Box(cam, floorY, grow, out var box)) { WakeAll("horizon"); return; }

            var views = g.LiveViewValues;
            if (views.Count > 0 && views[0]) unitMask = 1 << views[0].gameObject.layer;
            float now = Time.time; int far = 0, unseen = 0;
            for (int i = 0; i < views.Count; i++)
            {
                var v = views[i]; if (!v) continue;
                var o = v.Obj; if (o == null) { v.ozFar = false; continue; }
                if (o.Health != v.ozHp) { if (v.ozHp != int.MinValue && o.Health < v.ozHp) v.ozHitAt = now; v.ozHp = o.Health; }
                float wx = o.CenterX / 8f, wz = -o.CenterY / 8f;
                bool outside = wx < box.x || wx > box.z || wz < box.y || wz > box.w;
                // Units in the expanded camera box always wake. No reason to query their
                // reaction or ram state. Off screen, read the shared protection flags once.
                bool wake = !outside || v.Dying || v.ReactingAny || v.Antic != null ||
                            v.OzFarBusy || OzMammothRamView.Holds(o);
                if (wake) { v.ozUnseen = false; v.ozUnseenAt = -1f; if (v.ozBodyOff) BodyOn(v); }
                else { if (v.ozUnseenAt < 0f) v.ozUnseenAt = now; v.ozUnseen = now - v.ozUnseenAt >= OutSec; if (v.ozUnseen) { unseen++; if (UnseenBody && !v.ozBodyOff) BodyOff(v); } }
                if (wake || (o.AttackObject != null && !o.AttackObject.Destroyed) ||
                    now - v.LastFireAt < BusySec || now - v.ozHitAt < BusySec) { if (v.ozFar) Wakes++; v.ozFar = false; v.ozOutAt = -1f; continue; }
                if (v.ozOutAt < 0f) v.ozOutAt = now;
                v.ozFar = now - v.ozOutAt >= OutSec;
                if (v.ozFar) far++;
            }
            Active = true; FarNow = far; UnseenNow = unseen; ViewsNow = views.Count; Decisions++; LastWhy = "plain play";
            BenchLine();
        }

        void WakeAll(string why)
        {
            LastWhy = why;
            if (bodyOff.Count > 0) BodyOnAll();
            if (!Active) return;
            Active = false; FarNow = 0; UnseenNow = 0;
            var g = ZGame.I; if (!g) return;
            var views = g.LiveViewValues;
            for (int i = 0; i < views.Count; i++) { var v = views[i]; if (!v) continue; if (v.ozFar) { v.ozFar = false; v.ozOutAt = -1f; Wakes++; } v.ozUnseen = false; v.ozUnseenAt = -1f; }
        }

        long lastSkipped; int lastFrame;
        void BenchLine()
        {
            if (!BenchLog) return;
            float t = Time.unscaledTime; if (t - lastLog < 5f) return;
            int frames = Mathf.Max(1, Time.frameCount - lastFrame);
            Debug.Log("[OpenZ Perf] far " + (On ? "on" : "off") + ": far units " + FarNow + " of " + ViewsNow + ", hook calls skipped a frame " + ((SkippedCalls - lastSkipped) / (double)frames).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + ", wakes " + Wakes + ", " + LastWhy);
            lastLog = t; lastSkipped = SkippedCalls; lastFrame = Time.frameCount;
        }

        public static string Report() => "far " + (On ? "on" : "OFF") + ", active " + Active + " (" + LastWhy + "), far " + FarNow + " and unseen " + UnseenNow + " of " + ViewsNow + ", skipped calls " + SkippedCalls + ", wakes " + Wakes + ", decisions " + Decisions;
    }
}

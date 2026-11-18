#if UNITY_EDITOR && !OPENZ_HARNESS
// OpenZ (GPL-3.0) - version 1.6, kit l10_loadpics: eight loading-picture candidates of level 10 "The Wall" as real game frames.
// Editor only (Scripts/Editor + UNITY_EDITOR): never in a build, nothing of the game changes, nothing is written under Assets.
// TYPE-CHECKED OFF UNITY on 28 Nov (Roslyn against P's Assembly-CSharp(-Editor).dll, 0 errors), NEVER RUN in the engine. Remove this line once it runs.
// Skeptic 28 Nov: the ship gets the game's rear door kit (lift nozzles, throat glow, belly lamps) and the playable shuttle's own leg fold, both
// by the game's private code through reflection (names checked by hand against P, not by the compiler: a rename shows as a WARNING line in
// summary.txt and the csv's legs / door_kit columns); the jets' particles get velocity zero; the downwash runs; ground = max(GroundY, ice top).
// ROUND 2, 29 Nov (the lead's verdict on the first eight pictures; kit README "Round 2, 29 Nov"), all JSON-driven, a missing key = round 1:
//  - penguins: headTurnDeg / headUpDeg (the head bone turned to the ship past the body's own turn), duck (the film's flinch) per group;
//  - hideThingsM per shot: the level's units, guns, crates, flags and poles inside the picture are hidden for the shot (and shown again);
//  - snowPx / snowAlpha per shot: the falling snow's flakes are drawn for the 3840 master (the game clamps a flake to 3..7 SCREEN PIXELS
//    at 22..40 % opacity: in the 3840 master, halved to 1920, that was a 2 pixel 20 % speck: no snowfall showed in shots 4 and 6);
//  - jetHaloK / jetHaloGain / jetOrange / jetFireK: the halo and the fire of the jets for a still (with jetCoreK).
// Round 2's lines are type-checked off Unity only; they have not run in the engine yet.
// ROUND 3, 29 Nov evening (the OWNER on the first eight: "where is glow from thrusters ... poorly staged like shuttle not even flying where
// is dynamic camera angles ... few more options of aurora night"), all JSON-driven, a missing key = round 2:
//  - flyS per shot: the picture is taken OUT OF A REAL FLIGHT: the ship flies through its pose with ship.vel on a fixed 1/30 s clock (the
//    jets' fire and the downwash's snow trail behind it as in a match), the world is not frozen; camRide 1 = the lens rides with the ship
//    and its motion goes into the game's motion blur (motionBlur): the ground streams; the ship and the posed penguins write no motion
//    vectors, so they are sharp in every picture.
//  - glowK per shot and jetLightK / jetLightRangeK / engineGainK / jetPoolDay / thrusterPower / thrusterRange for the set: the thruster
//    lights as a match's ship has them (4.5 at 11 m; the tool's ship had the code's 3.2 at 9 m), the engine mouths at full power.
//  - auroraK per shot: the northern lights' strength x (the level's own number, written after OzL10Weather each frame).
// Round 3's lines are type-checked off Unity only.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace OpenZ.EditorTools
{
    /// <summary>
    /// <para>THE DATA. Every shot (camera, lens, shuttle pose, penguin places and takes, time of day, weather, depth of field) is read at each
    /// a height over the game's ground under the point (ZGame.GroundY). The same file is checked off-line by the kit's tools\l10_shots_check.py.</para>
    /// <para>THE RUN. In Play on the main menu (or already inside level 10): battlefield, level 10, red, no briefing for this run (put back
    /// at its end), waits for the game camera, holds the clock, then per shot: time of day and weather (OzL10Weather.Force), the shuttle
    /// (the playable shuttle's own view prefab, as the briefing stage builds it: no unit, no colliders) posed in the air with the GAME's
    /// lift jets running (OzShuttleJets: cores, halos, fire, heat, thruster lights), the engine glow's flight pulse and the legs folded;
    /// the posed penguins (the level's penguin model, take and size) on their tiles, heads up at the ship, never their backs to the lens;
    /// the level's own penguins near them hidden for the shot; a depth-of-field and motion-blur override on a volume of this run; the
    /// editor still camera (View/OzStillCam: HUD, cursor, selection off, the fly-over sky on) at the pose; the effects run for settleS
    /// seconds; the world is frozen (so nothing, least of all the shuttle, has motion blur); 3840 x 2160 PNG through the game camera and
    /// its post stack, and a 1920 x 1080 copy (exact 2 x 2 average). Files: L10_load_candidate_&lt;n&gt;_&lt;name&gt;.png (+ _3840x2160) in the
    /// JSON's outDir, with capture.csv and summary.txt (what was measured: the hull's real size, the ground heights, the quality level).</para>
    /// </summary>
    public static class OzL10LoadPics
    {
        public const string Tag = "[OpenZ L10 loading pictures]";
        public const string KitRel = "../../../../work/staging/v1_6/kits/l10_loadpics/shots.json";   // from Application.dataPath
        public static string Status = "idle", LastDir = "";
        /// <summary>0 = all shots, else the one shot number. Night = the owner's night look of every shot (the JSON's nightTod, clear sky).</summary>
        public static int Only; public static bool Night;
        public static float LevelCapS = 150f, HandBackCapS = 300f, NoBriefingS = 6f, ShotCapS = 120f;
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        // ------------------------------------------------------------------------------------------------ the JSON (JsonUtility)
        [Serializable] public class V3 { public float x, y, z; public Vector3 V => new Vector3(x, y, z); }
        [Serializable] public class Pt { public float x, z; }
        [Serializable] public class CamD { public V3 pos, look; public float lensMm = 35f, rollDeg; }
        [Serializable] public class ShipD { public V3 pos, vel; public float yawDeg, pitchDeg, bankDeg, jetSeconds = 2f; public string state = "Cruise"; public bool mayCut; }
        [Serializable] public class PenD
        {
            public string take = "look", face = "ship"; public float frameA = 78f, frameB = 110f, yawDeg, spreadDeg, faceMaxDeg = 80f; public Pt[] at;
            /// <summary>Round 2 : the HEAD bone turns to the ship by up to headTurnDeg past the
            /// body's own turn (the body stays within faceMaxDeg of the lens, so beak and eye show while it looks at the ship) and tilts up
            /// by headUpDeg more; duck 0..1 = the film's flinch (squashed, leaning forward). 0 = round 1.</summary>
            public float headTurnDeg, headUpDeg, duck;
        }
        [Serializable] public class ShotD
        {
            public int n; public string name, idea, place, light, different;
            public float tod, sunYawDeg = -999f, stormW, snow; public CamD cam; public ShipD ship; public PenD[] penguins;
            public int dofOn, nightToo = 1; public float dofStart = 120f, dofEnd = 400f, motionBlur, hideLevelPenguinsM = 10f, settleS = 3f;
            /// <summary>Round 2 : every such thing inside the
            /// picture and nearer than this (m from the lens) is hidden for the shot. 0 = nothing is hidden (round 1).</summary>
            public float hideThingsM;
            /// <summary>Round 2 : the falling snow for a still. snowPx = the flakes' size x (on top of the master's
            /// own 3840 / 1920 share), snowAlpha = their opacity x. 1 / 1 = the game's flake as it looks on a 1080 screen.</summary>
            public float snowPx = 1f, snowAlpha = 1f;
            /// <summary>Round 3: flyS over 0 = the picture is taken out of a real flight of this many seconds with ship.vel (m/s, world): the
            /// ship is at its pose in the frame that is read. camRide 0 = the lens stands still, 1 = it rides with the ship (with motionBlur
            /// over 0 the ground streams). glowK = the jets' halo, the thruster lights and the engine mouths x for this shot. auroraK = the
            /// northern lights x for this shot.</summary>
            public float flyS, camRide, glowK = 1f, auroraK = 1f;
        }
        [Serializable] public class Doc
        {
            public int version; public string outDir = "work/staging/v1_6/records/l10_loadpics", shipTeam = "Red";
            public int masterW = 3840, masterH = 2160, copyW = 1920, copyH = 1080; public float legFolded = 0.1f, penguinScale = 1.45f, nightTod = 0.58f; public ShotD[] shots;
            /// <summary>Unity lane 29 Nov: the jets' flame core (OzShuttleJets.CoreScale / CoreScaleLow, the M12 FX_Flame x ExhaustGain 15) for the stills, as a
            /// share of the game's: frozen and without motion blur the full core drew a hard-edged white wedge as long as the hull (first render). 1 = the game's.</summary>
            public float jetCoreK = 1f;
            /// <summary>Round 2 (C3 "jetCoreK 0.4 still gives a hard white triangle: make it read as fire in a still: shorter, orange, soft halo"):
            /// the halo's size and brightness as shares of the game's, jetOrange 1 = a deeper orange halo (1, 0.40, 0.10; the game's is 1, 0.50,
            /// 0.16), jetFireK = the fire puffs and flame streaks x (the turbulent body of the flame). 1 / 1 / 0 / 1 = the game's.</summary>
            public float jetHaloK = 1f, jetHaloGain = 1f, jetFireK = 1f; public int jetOrange;
            /// <summary>Round 3: the two thruster lights: a match's ship has 4.5 at 11 m (OzPlayableShuttle.thrusterPower / thrusterRange),
            /// x jetLightK and x jetLightRangeK; the engine mouths at the ends of the side pods x engineGainK (on top of the flight's x 2.2);
            /// jetPoolDay = the warm pool of light on the ground under low jets by day as a share of its night strength (the game's 0.35; -1 = keep).</summary>
            public float thrusterPower = 4.5f, thrusterRange = 11f, jetLightK = 1f, jetLightRangeK = 1f, engineGainK = 1f, jetPoolDay = -1f;
            /// <summary>Round 2: besides the units, guns, grenade crates, fuel cans and flags (found by their components), an object whose own
            /// name or one of its four parents' names holds one of these words counts as a thing to hide (see hideThingsM).</summary>
            public string[] hideNames = { "L10IceMarkers", "FordLamp", "GrenadeCrate", "OZ_Flags", "FlagPole" };
        }

        public static string JsonPath => Path.GetFullPath(Path.Combine(Application.dataPath, KitRel));
        public static float Vfov(float lensMm) => 2f * Mathf.Atan(10.125f / Mathf.Max(4f, lensMm)) * Mathf.Rad2Deg;   // 36 mm wide 16:9 gate

        static Doc Load(out string err)
        {
            err = null;
            try
            {
                var d = JsonUtility.FromJson<Doc>(File.ReadAllText(JsonPath));
                if (d == null || d.shots == null || d.shots.Length == 0) { err = "no shots in " + JsonPath; return null; }
                return d;
            }
            catch (Exception e) { err = "cannot read " + JsonPath + ": " + e.Message; return null; }
        }

        // ------------------------------------------------------------------------------------------------ the menu
        [MenuItem("OpenZ/1.6/L10 loading pictures/1 Shoot all 8 (Play, main menu or level 10)", false, 7800)] static void MAll() => Go(0, false);
        [MenuItem("OpenZ/1.6/L10 loading pictures/2 Shoot one/shot 1", false, 7811)] static void M1() => Go(1, false);
        [MenuItem("OpenZ/1.6/L10 loading pictures/2 Shoot one/shot 2", false, 7812)] static void M2() => Go(2, false);
        [MenuItem("OpenZ/1.6/L10 loading pictures/2 Shoot one/shot 3", false, 7813)] static void M3() => Go(3, false);
        [MenuItem("OpenZ/1.6/L10 loading pictures/2 Shoot one/shot 4", false, 7814)] static void M4() => Go(4, false);
        [MenuItem("OpenZ/1.6/L10 loading pictures/2 Shoot one/shot 5", false, 7815)] static void M5() => Go(5, false);
        [MenuItem("OpenZ/1.6/L10 loading pictures/2 Shoot one/shot 6", false, 7816)] static void M6() => Go(6, false);
        [MenuItem("OpenZ/1.6/L10 loading pictures/2 Shoot one/shot 7", false, 7817)] static void M7() => Go(7, false);
        [MenuItem("OpenZ/1.6/L10 loading pictures/2 Shoot one/shot 8", false, 7818)] static void M8() => Go(8, false);
        [MenuItem("OpenZ/1.6/L10 loading pictures/3 Night look of every shot (posed ship and penguins at night)", false, 7830)] static void MNight() => Go(0, true);
        [MenuItem("OpenZ/1.6/L10 loading pictures/9 Status", false, 7840)] static void MStatus() => Debug.Log(Tag + " " + Status + (LastDir.Length > 0 ? " -> " + LastDir : ""));

        static string Fail(string why) { Status = "stopped: " + why; Debug.LogError(Tag + " " + Status); return Status; }
        static bool Busy => Status == "going" || Status.StartsWith("waiting", StringComparison.Ordinal) || Status.StartsWith("shot ", StringComparison.Ordinal);

        static readonly string[] HoldKeys = { ZodBriefing.PrefBriefing, "oz_mayhem", "oz_botmatch", "oz_testmode" };
        static readonly int[] HoldWant = { 0, 0, 0, 0 }, HoldDefault = { 1, 0, 0, 0 };
        static readonly int[] holdWas = { int.MinValue, int.MinValue, int.MinValue, int.MinValue };
        static bool boxWas, boxHeld;

        static void RestorePrefs()
        {
            if (boxHeld) { OzPlayBlue.Box = boxWas; boxHeld = false; }
            bool any = false;
            for (int i = 0; i < HoldKeys.Length; i++)
                if (holdWas[i] != int.MinValue) { PlayerPrefs.SetInt(HoldKeys[i], holdWas[i]); holdWas[i] = int.MinValue; any = true; }
            if (any) PlayerPrefs.Save();
        }

        /// <summary>Starts the run (returns the status line). only = 0 for all shots; night = the night look of the posed things.</summary>
        public static string Go(int only, bool night)
        {
            if (!Application.isPlaying) return Fail("not in Play: start Play on the main menu first");
            if (Busy) return Fail("a run is already going (" + Status + ")");
            var doc = Load(out string err); if (doc == null) return Fail(err);
            var urp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if (urp && Mathf.Abs(urp.renderScale - 1f) > 1e-3f) return Fail("render scale " + urp.renderScale.ToString("0.00", Inv) + ": the pictures need render scale 1");
            if (OzQuality.Level != 0) return Fail("graphics quality is " + OzQuality.Name + ": set HIGH first (the pictures are the game on HIGH)");
            if (!OzWeather.Enabled) return Fail("the option NIGHT & RAIN is off: no night (shot 5, the night look), no snowfall (shot 4) and no storm (shot 6) can be shown (OzL10Weather follows it): switch it ON first");   // skeptic 28 Nov
            Only = only; Night = night; LastDir = "";
            var g0 = ZGame.I;
            if (g0 && g0.World != null && OzWinter.Is(g0.level)) { Status = "waiting for the game camera"; Spawn(); return Status; }   // already in level 10: a re-shoot
            var m = UnityEngine.Object.FindAnyObjectByType<OpenZMainMenu>();
            if (!m) return Fail("no main menu and not in level 10: start Play on the main menu scene");
            int card = Array.FindIndex(OzLevelDef.All, d => d.Id == OzLevelL10.Id);
            if (card < 0) return Fail("level 10 is not one of the menu's levels in this tree");
            boxWas = OzPlayBlue.Box; boxHeld = true; OzPlayBlue.Box = false;
            for (int i = 0; i < HoldKeys.Length; i++)
            {
                int v = PlayerPrefs.GetInt(HoldKeys[i], HoldDefault[i]);
                if (v != HoldWant[i]) { holdWas[i] = v; PlayerPrefs.SetInt(HoldKeys[i], HoldWant[i]); }
            }
            Status = "going";
            int step = 0; double next = EditorApplication.timeSinceStartup + 0.8, giveUp = EditorApplication.timeSinceStartup + LevelCapS;
            EditorApplication.CallbackFunction f = null;
            f = () =>
            {
                if (!Application.isPlaying) { EditorApplication.update -= f; RestorePrefs(); if (Status == "going") Status = "stopped: Play ended"; return; }
                double now = EditorApplication.timeSinceStartup;
                if (now > giveUp) { EditorApplication.update -= f; RestorePrefs(); Fail("level 10 did not start within " + LevelCapS.ToString("0", Inv) + " s"); return; }
                if (now < next) return;
                next = now + 0.8;
                if (step == 0) { m.ProofSelect(); step = 1; return; }
                if (step == 1) { m.ProofFocus(card); step = 2; return; }
                if (step == 2) { m.ProofDeploy(); step = 3; next = now + 1.0; return; }
                var g = ZGame.I;
                if (!g || g.World == null) return;
                EditorApplication.update -= f;
                OzPlayBlue.Box = boxWas; boxHeld = false;
                if (!OzWinter.Is(g.level)) { RestorePrefs(); Fail("the level is " + g.level + ", not level 10"); return; }
                Status = "waiting for the game camera"; Spawn();
            };
            EditorApplication.update += f;
            Debug.Log(Tag + " going: battlefield, level 10, red, deploy (" + (only == 0 ? "all shots" : "shot " + only) + (night ? ", night look" : "") + ")");
            return Status;
        }

        static void Spawn() { var go = new GameObject("OzL10LoadPics"); UnityEngine.Object.DontDestroyOnLoad(go); go.AddComponent<Run>(); }

        // ------------------------------------------------------------------------------------------------ the run
        [DefaultExecutionOrder(60)]
        public sealed class Run : MonoBehaviour
        {
            Doc doc; ZGame game; DayNight dn; bool runWas = true, begun, cleaned; Transform root, ship;
            OzShuttleJets jets; Light[] jetLights; ShuttleRearDoor door; OzShuttleDownwash wash; string legsHow = "-"; int bordersWas = int.MinValue; float penShift; float core0 = -1f, coreLow0 = -1f; RtsCamera rtsCam; Vector3 focus0; bool focusHeld; OzShuttleLights shipLights; OzShuttleExhaust shipExhaust; Vector2 engGain0 = new Vector2(1.2f, 2.6f); float engPeriod0 = 3.2f;
            readonly List<Transform> legPivots = new List<Transform>(); readonly List<(Renderer src, Renderer dst)> footLamps = new List<(Renderer, Renderer)>();
            readonly List<(Transform t, Vector3 rest)> legs = new List<(Transform, Vector3)>();
            MaterialPropertyBlock lampMpb; Bounds shipLocal; bool shipMeasured;
            Sim.ZShuttleState jetState = Sim.ZShuttleState.Cruise; Vector3 jetVel; bool jetsOn;
            GameObject penPrefab; AnimationClip penClip; Material penMat; readonly List<(Transform root, PlayableGraph graph)> pens = new List<(Transform, PlayableGraph)>();
            readonly List<(Renderer r, bool was)> hiddenLevel = new List<(Renderer, bool)>();
            // round 2
            readonly List<Renderer> hiddenThings = new List<Renderer>(), snowHeld = new List<Renderer>(); readonly Plane[] planes = new Plane[6]; string thingsSeen = "";
            readonly List<(Transform head, Quaternion rot)> headHeld = new List<(Transform, Quaternion)>(); MaterialPropertyBlock snowMpb;
            bool jetsHeld; float halo0, haloLow0, fire0, flame0; Color haloC0; bool nightSky0, nightSkyHeld;
            // round 3
            float light0, lightRange0, poolDay0, curGlowK = 1f, curAuroraK = 1f, cap0; Color haloSet; bool flyOn, keepHeld, keep0 = true; int flyK;
            Vector3 flyVel, flyShip, flyCam, flyLook; float flyRide, flyFov, flyRoll;
            const float FlyDt = 1f / 30f; const int FlySettle = 16;
            static readonly int AuroraId = Shader.PropertyToID("_OzL10Aurora");
            Volume vol; VolumeProfile prof; DepthOfField dof; MotionBlur mb; float sunYaw = -999f;
            readonly StringBuilder sum = new StringBuilder(), csv = new StringBuilder("n,name,file_1920,file_master,tod,storm,snow,lens_mm,vfov,cam_x,cam_y,cam_z,ship_x,ship_y,ship_z,ship_feet_m,penguins,quality,legs,door_kit\n");

            void Line(string s) { sum.AppendLine(s); Debug.Log(Tag + " " + s); }
            /// <summary>The ground the level draws: ZGame.GroundY (the walk-layer ray: over water that is the LAKE BED under the -0.20 water / ice
            /// sheet), never under the ice top (OzL10IceView.IceTop): penguins on a crossing stand ON the ice, a height over open water is over
            /// the water (skeptic 28 Nov).</summary>
            float G(float x, float z) => game ? Mathf.Max(game.GroundY(x, z), OzL10IceView.I ? OzL10IceView.IceTop : float.NegativeInfinity) : 0f;
            Vector3 Over(V3 p) => new Vector3(p.x, G(p.x, p.z) + p.y, p.z);

            IEnumerator Start()
            {
                doc = Load(out string err); if (doc == null) { Stop(err); yield break; }
                float born = Time.realtimeSinceStartup; bool seen = false;
                while (true)
                {
                    game = ZGame.I; if (!game) { Stop("the level ended while waiting for the game camera"); yield break; }
                    bool brief = ZodBriefing.BriefingActive || (ZodFlyover.Live != null && ZodFlyover.Live.Active);
                    if (brief) seen = true;
                    var rtsNow = FindAnyObjectByType<RtsCamera>(); float t = Time.realtimeSinceStartup - born;
                    if (!brief && rtsNow && rtsNow.enabled && (seen || t > NoBriefingS)) break;
                    if (t > HandBackCapS) { Stop("the game camera was not handed back within " + HandBackCapS.ToString("0", Inv) + " s"); yield break; }
                    yield return null;
                }
                var urp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
                Line("level " + game.level + " as " + game.player + "; quality " + OzQuality.Name + ", pipeline " + (urp ? urp.name + " render scale " + urp.renderScale.ToString("0.00", Inv) + " MSAA " + urp.msaaSampleCount : "-")
                     + "; NIGHT & RAIN day-only now: " + OzNightRain.DayOnlyNow + "; motion blur option " + UnitLookMotionGate.MotionBlurOn);
                dn = FindAnyObjectByType<DayNight>(); if (dn) { runWas = dn.running; dn.running = false; }
                root = new GameObject("L10LoadPicsActors").transform;
                string buildErr = null;
                try { BuildShip(); BuildPenguinKit(); BuildVolume(); }
                catch (Exception e) { Debug.LogException(e); buildErr = e.Message; }
                if (buildErr != null) { Stop("the actors could not be built: " + buildErr); yield break; }
                if (!ship) { Stop("no shuttle (the view prefab Resources/" + OzPlayableShuttle.UnitPrefabPath + " is missing)"); yield break; }
                if (!penPrefab || !penClip) { Stop("no penguin model / take in Resources/" + L07HutAnimals.Res + "Penguin"); yield break; }
                // skeptic 28 Nov: the 1.6 territory borders (an OPTIONS row, saved) would draw on the ground in every picture if the PC has them on:
                // NONE for this run only (session override, never saved), put back at the end
                bordersWas = OzTerritoryBorders.TestMode; OzTerritoryBorders.TestMode = OzTerritoryBorders.None;
                // Unity lane 29 Nov: the flame core for the stills (doc.jetCoreK of the game's), put back at the end
                core0 = OzShuttleJets.CoreScale; coreLow0 = OzShuttleJets.CoreScaleLow;
                float ck = Mathf.Clamp(doc.jetCoreK, 0.05f, 1f); OzShuttleJets.CoreScale = core0 * ck; OzShuttleJets.CoreScaleLow = coreLow0 * ck;
                // round 2 (C3): the halo and the fire for a still, put back at the end
                halo0 = OzShuttleJets.HaloM; haloLow0 = OzShuttleJets.HaloLowM; fire0 = OzShuttleJets.FireRate; flame0 = OzShuttleJets.FlameRate; haloC0 = OzShuttleJets.Halo; jetsHeld = true;
                float hk = Mathf.Clamp(doc.jetHaloK, 0.1f, 2f), hg = Mathf.Clamp(doc.jetHaloGain, 0.1f, 2f), fk = Mathf.Clamp(doc.jetFireK, 0.2f, 4f);
                OzShuttleJets.HaloM = halo0 * hk; OzShuttleJets.HaloLowM = haloLow0 * hk; OzShuttleJets.FireRate = fire0 * fk; OzShuttleJets.FlameRate = flame0 * fk;
                Color hc = doc.jetOrange != 0 ? new Color(1f, 0.40f, 0.10f) : haloC0; OzShuttleJets.Halo = haloSet = new Color(hc.r * hg, hc.g * hg, hc.b * hg, 1f);
                // round 3: the thruster lights as a match's ship has them, the day's ground pool
                light0 = OzShuttleJets.LightIntensity; lightRange0 = OzShuttleJets.LightRange; poolDay0 = OzShuttleJets.PoolDayLow;
                OzShuttleJets.LightIntensity = doc.thrusterPower * Mathf.Clamp(doc.jetLightK, 0.1f, 8f); OzShuttleJets.LightRange = doc.thrusterRange * Mathf.Clamp(doc.jetLightRangeK, 0.2f, 4f);
                if (doc.jetPoolDay >= 0f) OzShuttleJets.PoolDayLow = doc.jetPoolDay;
                if (jetLights != null) foreach (var jl in jetLights) if (jl) jl.range = OzShuttleJets.LightRange;
                Line("jets (round 3): thruster lights " + OzShuttleJets.LightIntensity.ToString("0.0", Inv) + " at " + OzShuttleJets.LightRange.ToString("0.0", Inv) + " m (x glowK per shot), engine mouths x " + doc.engineGainK.ToString("0.0", Inv)
                     + ", day ground pool " + OzShuttleJets.PoolDayLow.ToString("0.00", Inv));
                Line("jets: flame core " + ck.ToString("0.00", Inv) + " of the game's (CoreScale " + OzShuttleJets.CoreScale.ToString("0.00", Inv) + ", low " + OzShuttleJets.CoreScaleLow.ToString("0.00", Inv) + "), halo size x "
                     + hk.ToString("0.00", Inv) + " (" + OzShuttleJets.HaloM.ToString("0.00", Inv) + " m, low " + OzShuttleJets.HaloLowM.ToString("0.00", Inv) + " m), brightness x " + hg.ToString("0.00", Inv)
                     + (doc.jetOrange != 0 ? ", deeper orange" : ", the game's colour") + ", fire puffs and streaks x " + fk.ToString("0.00", Inv) + "; the thruster lights and the throat glow as the game's");
                rtsCam = FindAnyObjectByType<RtsCamera>(); if (rtsCam) { focus0 = rtsCam.focus; focusHeld = true; }
                nightSky0 = FlybySky.NightSkyAnyMode; FlybySky.NightSkyAnyMode = true; nightSkyHeld = true;   // phase 2: the level's own night sky (green northern lights) in the stills; the fly-by dome greyed it
                string sc = OzStillCam.Begin(); Line(sc); begun = true;
                if (!OzStillCam.I || !sc.StartsWith("still cam on", StringComparison.Ordinal)) { Stop("the still camera did not start: " + sc); yield break; }

                string dir = Path.GetFullPath(Path.Combine(Application.dataPath, "../../../../", doc.outDir + (Night ? "/night_check" : ""))).Replace('\\', '/');
                Directory.CreateDirectory(dir + "/masters"); LastDir = dir;
                int done = 0;
                foreach (var s in doc.shots)
                {
                    if (s == null || s.cam == null || s.ship == null || (Only != 0 && s.n != Only) || (Night && s.nightToo == 0)) continue;
                    Status = "shot " + s.n + " " + s.name + ": setting up";
                    OzStillCam.Freeze(false);
                    float tod = Night ? doc.nightTod : s.tod, storm = Night ? 0f : s.stormW, snow = Night ? 0f : s.snow;
                    if (dn) { dn.timeOfDay = tod; dn.Apply(tod); }
                    sunYaw = Night ? -999f : s.sunYawDeg;
                    OzL10Weather.Force(storm, snow, 100000f, true);
                    ShowThings();                                                                              // round 2: the last shot's hidden things are back before this one is set up
                    string snowLine = SnowLook(s, snow);                                                       // round 2: the flakes for the 3840 master
                    curGlowK = Mathf.Clamp(s.glowK, 0.1f, 6f); curAuroraK = Mathf.Clamp(s.auroraK, 0f, 6f);    // round 3
                    OzShuttleJets.Halo = new Color(haloSet.r * curGlowK, haloSet.g * curGlowK, haloSet.b * curGlowK, 1f);
                    OzShuttleJets.LightIntensity = doc.thrusterPower * Mathf.Clamp(doc.jetLightK, 0.1f, 8f) * curGlowK;
                    // the shuttle
                    Vector3 sp = Over(s.ship.pos); float feet = s.ship.pos.y;
                    ship.SetPositionAndRotation(sp, Quaternion.Euler(-s.ship.pitchDeg, s.ship.yawDeg, -s.ship.bankDeg));
                    // skeptic 28 Nov: the jets' puffs and streaks get the ship's velocity added (OzShuttleJets.Draw, no drag on m12_fire / m12_flame):
                    // in the game the ship moves with them, so they fall straight down from the mouths. This ship stands still, so the same look
                    // is velocity ZERO; the JSON's "vel" would have thrown the fire metres AHEAD of the nose. "vel" stays in the JSON as a note only.
                    jetState = ParseState(s.ship.state); jetVel = Vector3.zero; jetsOn = true;
                    if (jets != null) jets.TakeOff();
                    // the camera
                    Vector3 cp = Over(s.cam.pos), cl = Over(s.cam.look); float fov = Vfov(s.cam.lensMm);
                    // skeptic 28 Nov: OzL10Weather centres the falling snow (a 120 x 40 x 120 m box) and the spindrift on RtsCamera.focus, which the
                    // disabled RTS camera leaves where the level started: the shot's look point instead (put back at the end)
                    if (rtsCam) rtsCam.focus = new Vector3(cl.x, rtsCam.focus.y, cl.z);
                    Line("shot " + s.n + " " + s.name + ": " + OzStillCam.Pose(cp, cl, fov, s.cam.rollDeg) + "; ground under the camera " + G(cp.x, cp.z).ToString("0.00", Inv) + " m, under the ship "
                         + G(sp.x, sp.z).ToString("0.00", Inv) + " m (ship " + feet.ToString("0.0", Inv) + " m over it); time of day " + tod.ToString("0.000", Inv) + ", storm " + storm.ToString("0.0", Inv) + ", snow " + snow.ToString("0.0", Inv));
                    // the penguins
                    ClearPenguins(); int pn = PosePenguins(s, sp, cp);
                    HideLevelPenguins(s, cp);
                    int hid = HideThings(s, fov);                                                              // round 2 (C2)
                    // depth of field, motion blur
                    if (dof != null)
                    {
                        dof.mode.Override(s.dofOn != 0 ? DepthOfFieldMode.Gaussian : DepthOfFieldMode.Off);
                        dof.gaussianStart.Override(s.dofStart); dof.gaussianEnd.Override(Mathf.Max(s.dofStart + 1f, s.dofEnd)); dof.gaussianMaxRadius.Override(1f); dof.highQualitySampling.Override(true);
                    }
                    if (mb != null) { mb.intensity.Override(Mathf.Clamp01(s.motionBlur)); mb.clamp.Override(0.03f); mb.quality.Override(MotionBlurQuality.High); }   // round 3: clamp and quality for the flight's ground blur
                    // the effects settle: jets spool up, snow fills the air, the light and the sky follow
                    float until = Time.realtimeSinceStartup + Mathf.Max(1f, Mathf.Max(s.settleS, s.ship.jetSeconds));
                    while (Time.realtimeSinceStartup < until) { if (!ZGame.I) { Stop("the level ended"); yield break; } yield return null; }
                    if (dn) dn.Apply(tod);
                    hid += HideThings(s, fov);                                                                 // round 2: once more (units walk while the effects settle)
                    Line("   " + pn + " penguins posed (" + headHeld.Count + " heads turned), " + hiddenLevel.Count + " level penguin renderers hidden; jets throttle " + (jets != null ? jets.Throttle.ToString("0.00", Inv) : "NO JETS") + "; weather W " + OzL10Weather.W.ToString("0.00", Inv));
                    Line("   things hidden for the shot (hideThingsM " + s.hideThingsM.ToString("0", Inv) + "): " + hid + " renderers" + (thingsSeen.Length > 0 ? " of: " + thingsSeen : "") + "; snowfall: " + snowLine);
                    string baseName = "L10_load_candidate_" + s.n + "_" + s.name + (Night ? "_NIGHTCHECK" : "");
                    string master = dir + "/masters/" + baseName + "_" + doc.masterW + "x" + doc.masterH + ".png", copy = dir + "/" + baseName + ".png";
                    Vector3 fv = s.ship.vel != null ? s.ship.vel.V : Vector3.zero; bool fly = s.flyS > 0.05f && fv.sqrMagnitude > 1f;
                    if (fly)
                    {   // round 3: out of a real flight. The ship flies through its pose on a fixed 1/30 s clock; frame 0 is the frame that is read
                        int lead = Mathf.Max(2, Mathf.CeilToInt(s.flyS / FlyDt) - FlySettle);
                        flyVel = fv; flyShip = sp; flyCam = cp; flyLook = cl; flyRide = Mathf.Clamp01(s.camRide); flyFov = fov; flyRoll = s.cam.rollDeg;
                        flyK = -(lead + FlySettle); jetVel = fv;   // phase 2: the first two pictures were read one frame late with + 1
                        cap0 = Time.captureDeltaTime; Time.captureDeltaTime = FlyDt;
                        if (flyRide > 0f && s.motionBlur > 0f)
                        {   // phase 2: with the lens' motion in the blur the ship writes its own object motion (it stands still against the riding lens: sharp)
                            keep0 = OpenZFxShake.KeepCameraOutOfMotion; OpenZFxShake.KeepCameraOutOfMotion = false; keepHeld = true;
                            foreach (var r in ship.GetComponentsInChildren<Renderer>(true)) r.motionVectorGenerationMode = MotionVectorGenerationMode.Object;
                        }
                        flyOn = true;
                        Line("   flight: " + fv.magnitude.ToString("0.0", Inv) + " m/s for " + ((lead + FlySettle) * FlyDt).ToString("0.00", Inv) + " s (from " + (sp + fv * (flyK * FlyDt)).ToString("F1") + "), the lens "
                             + (flyRide > 0f ? "rides " + flyRide.ToString("0.0", Inv) : "stands still") + ", motion blur " + s.motionBlur.ToString("0.00", Inv) + (keepHeld ? " with the lens' motion in it" : ""));
                        for (int k = 0; k < lead; k++) yield return null;
                    }
                    else
                    {
                        OzStillCam.Freeze(true);
                        for (int k = 0; k < 3; k++) yield return null;
                    }
                    Status = "shot " + s.n + " " + s.name + ": rendering";
                    OzStillCam.Shoot(master, doc.masterW, doc.masterH, FlySettle);
                    float shotFrom = Time.realtimeSinceStartup;
                    while (!OzStillCam.Status.StartsWith("shot OK", StringComparison.Ordinal) && !OzStillCam.Status.StartsWith("shot FAILED", StringComparison.Ordinal))
                    {
                        if (Time.realtimeSinceStartup - shotFrom > ShotCapS) { Stop("shot " + s.n + " did not end within " + ShotCapS.ToString("0", Inv) + " s"); yield break; }
                        yield return null;
                    }
                    if (fly) { Line("   flight: the picture was read at flight frame " + (flyK - 1) + " (0 = the pose; 1 = one frame late, " + (fv.magnitude * FlyDt).ToString("0.00", Inv) + " m)"); EndFly(sp, cp, cl, fov, s.cam.rollDeg); }
                    if (!OzStillCam.Status.StartsWith("shot OK", StringComparison.Ordinal)) { Stop("shot " + s.n + ": " + OzStillCam.Status); yield break; }
                    string cs = Downscale(master, copy, doc.copyW, doc.copyH);
                    Line("   " + Path.GetFileName(copy) + " (" + cs + ") + masters/" + Path.GetFileName(master));
                    csv.AppendLine(string.Join(",", new[] { s.n.ToString(Inv), s.name, Path.GetFileName(copy), "masters/" + Path.GetFileName(master), tod.ToString("0.000", Inv), storm.ToString("0.0", Inv), snow.ToString("0.0", Inv),
                        s.cam.lensMm.ToString("0.#", Inv), fov.ToString("0.00", Inv), cp.x.ToString("0.00", Inv), cp.y.ToString("0.00", Inv), cp.z.ToString("0.00", Inv), sp.x.ToString("0.00", Inv), sp.y.ToString("0.00", Inv), sp.z.ToString("0.00", Inv),
                        feet.ToString("0.00", Inv), pn.ToString(Inv), OzQuality.Name, legsHow, door ? "yes" : "NO" }));
                    done++;
                    OzStillCam.Freeze(false);
                    yield return null;
                }
                File.WriteAllText(dir + "/capture.csv", csv.ToString());
                Line(done + " pictures in " + dir + ". Nothing under Assets was changed. Look at every one (and its night look) before showing; then tools\\make_review_page.py.");
                File.WriteAllText(dir + "/summary.txt", sum.ToString());
                Cleanup();
                Status = "done: " + done + " pictures in " + dir; Debug.Log(Tag + " " + Status);
                Destroy(gameObject);
            }

            static Sim.ZShuttleState ParseState(string s) => s == "Hover" ? Sim.ZShuttleState.Hover : s == "Descend" ? Sim.ZShuttleState.Descend : s == "Climb" ? Sim.ZShuttleState.Climb : Sim.ZShuttleState.Cruise;

            // every frame: the jets, the engine glow's flight pulse, the folded legs' lamps, the optional key-light turn
            void Update() { Tick(); }
            void LateUpdate()
            {
                TurnSun();
                foreach (var h in headHeld) if (h.head) h.head.rotation = h.rot;                                // round 2: nothing turns a posed head back
                if (curAuroraK != 1f) { var au = Shader.GetGlobalVector(AuroraId); au.x *= curAuroraK; Shader.SetGlobalVector(AuroraId, au); }   // round 3: after OzL10Weather wrote it this frame
            }

            void Tick()
            {
                TurnSun();
                if (flyOn && ship)
                {   // round 3: the flight: the ship (and the lens, if it rides) at this frame's place; frame 0 = the pose
                    float ft = flyK * FlyDt; flyK++;
                    ship.position = flyShip + flyVel * ft;
                    Vector3 ride = flyVel * (ft * flyRide);
                    OzStillCam.Pose(flyCam + ride, flyLook + ride, flyFov, flyRoll);
                }
                if (!ship || !jetsOn) return;
                // the feet over the ground as the game's ship measures them (ZGame.GroundY, OzPlayableShuttle.FitY), for the jets and the downwash
                float feetG = Mathf.Max(0.1f, ship.position.y - (game ? game.GroundY(ship.position.x, ship.position.z) : 0f));
                if (jets != null) jets.Step(Time.deltaTime, jetState, 1f, true, feetG, jetVel);
                if (wash != null && jets != null) wash.Step(Time.deltaTime, feetG, jetVel, jets.Throttle);         // skeptic 28 Nov: the game ship's downwash (snow ring / water spray under low jets)
                if (shipLights) { shipLights.Power = 1f; shipLights.enginePeriod = 0.35f; shipLights.engineGain = engGain0 * (2.2f * Mathf.Clamp(doc.engineGainK, 0.1f, 10f) * curGlowK); }   // as the game's ship in the air (OzPlayableShuttle), full power (round 3: this ship has no crew), x the JSON's shares
                if (shipExhaust && shipExhaust.enabled) shipExhaust.enabled = false;                                // the parked wisp is off in the air
                lampMpb ??= new MaterialPropertyBlock();
                foreach (var f in footLamps)
                {   // as OzPlayableShuttle.FootGlow: OzShuttleLights sets the FIRST SUB-MESH's block of the lamp parts (skeptic 28 Nov: the renderer-level block was empty)
                    if (!f.src || !f.dst) continue;
                    f.src.GetPropertyBlock(lampMpb, 0); f.dst.SetPropertyBlock(lampMpb, 0);
                    if (f.dst.enabled != f.src.enabled) f.dst.enabled = f.src.enabled;
                }
            }

            /// <summary>Optional (sunYawDeg above -900 in the JSON): the key light keeps DayNight's elevation, colour and strength, only its
            /// azimuth is set so the sun stands at that yaw (as the L02 sunrise picture's SunTurn). Default: the game's own sun.</summary>
            void TurnSun()
            {
                if (sunYaw < -900f) return;
                Light l = RenderSettings.sun ? RenderSettings.sun : dn ? dn.sun : null; if (!l) return;
                float el = Mathf.Asin(Mathf.Clamp(-l.transform.forward.y, -1f, 1f)) * Mathf.Rad2Deg;
                l.transform.rotation = Quaternion.Euler(el, sunYaw - 180f, 0f);
            }

            // ------------------------------------------------------------------------------------------------ the shuttle (own copy of the briefing stage's build: no briefing file is touched)
            void BuildShip()
            {
                var prefab = Resources.Load<GameObject>(OzPlayableShuttle.UnitPrefabPath); if (!prefab) return;
                var hold = new GameObject("L10Pics_ShipHold"); hold.SetActive(false);                           // nothing of the copy wakes before it is stripped
                var go = Instantiate(prefab, hold.transform);
                var dec = go.GetComponent<L16Shuttle>();
                if (dec)
                {
                    foreach (var pc in dec.pieces) if (pc) foreach (var r in pc.GetComponentsInChildren<Renderer>(true)) r.enabled = false;
                    if (dec.wreck) dec.wreck.gameObject.SetActive(false);
                    DestroyImmediate(dec);
                }
                var dp = go.GetComponent<DetailProp>(); if (dp) DestroyImmediate(dp);
                foreach (var c in go.GetComponentsInChildren<Collider>(true)) c.enabled = false;                // a picture, not a body
                go.name = "L10Pics_Shuttle";
                go.transform.SetParent(root, false); go.transform.localPosition = Vector3.zero; go.transform.localRotation = Quaternion.identity;
                Destroy(hold);
                Team team = doc.shipTeam == "Blue" ? Team.Blue : Team.Red;
                var tp = go.GetComponent<TeamPaint>(); if (tp) tp.Team = team;
                var lt = go.GetComponent<OzShuttleLights>(); if (lt) lt.SetTeam(TeamColors.Shown(team));
                ship = go.transform;
                bool any = false; Bounds b = new Bounds();
                foreach (var r in go.GetComponentsInChildren<Renderer>(true))
                {
                    if (!r.enabled || r is ParticleSystemRenderer) continue;
                    var bb = new Bounds(ship.InverseTransformPoint(r.bounds.center), r.bounds.size);
                    if (!any) { b = bb; any = true; } else b.Encapsulate(bb);
                }
                shipLocal = b; shipMeasured = any;
                NoMotion(go);                                                                                  // round 3: the star of the picture is never blurred
                Line("the shuttle's hull as built: length " + b.size.z.ToString("0.0", Inv) + " m, width " + b.size.x.ToString("0.0", Inv) + " m, height " + b.size.y.ToString("0.0", Inv) + " m, belly at "
                     + b.min.y.ToString("0.00", Inv) + " m over its root (shots.json \"assume\": 12 x 9 x 4.5, belly 0.3: put the real numbers there and re-run tools\\l10_shots_check.py)");
                foreach (var n in new[] { "SH_Leg_FL", "SH_Leg_FR", "SH_Leg_BL", "SH_Leg_BR" }) { var l = L16AnimalKit.Find(ship, n); if (l) legs.Add((l, l.localPosition)); }
                // skeptic 28 Nov: the game's ship carries the rear door kit (ShuttleRearDoor: the lift nozzles under the pods, their throat glow
                // discs, the belly lamps, the hull with its doorway); the unit prefab alone has none of them. Built here by the game's own code.
                var mkFront = L16AnimalKit.Find(ship, "MK_Front");                                             // skeptic: the nose must be +Z (yaw 0 = north in shots.json)
                Line("nose check: MK_Front at local " + (mkFront ? ship.InverseTransformPoint(mkFront.position).ToString("F2") + (ship.InverseTransformPoint(mkFront.position).z > 0.5f ? " = nose +Z, OK" : " = NOT +Z: every yawDeg in shots.json is wrong, STOP and fix") : "(no marker)"));
                door = BuildDoorKit(go);
                Line("door kit (lift nozzles, throat glow, belly lamps): " + (door ? "fitted by the game's ShuttleRearDoor (" + ShuttleRearDoor.KitLog + ")" : "NOT fitted: the jets come out of bare pods, no throat glow (" + ShuttleRearDoor.KitLog + ")"));
                try
                {
                    jetLights = new Light[2];
                    for (int i = 0; i < 2; i++) { var lg = new GameObject("L10Pics_ThrusterGlow" + i); lg.transform.SetParent(ship, false); jetLights[i] = lg.AddComponent<Light>(); jetLights[i].type = LightType.Point; }
                    jets = new OzShuttleJets(ship, door, jetLights);                                               // the GAME's lift jets, out of the kit's nozzle mouths
                    wash = new OzShuttleDownwash(ship, door);                                                      // the GAME's downwash, as OzPlayableShuttle.Bind makes it
                    shipLights = go.GetComponent<OzShuttleLights>(); if (shipLights) { engPeriod0 = shipLights.enginePeriod; engGain0 = shipLights.engineGain; }
                    shipExhaust = go.GetComponent<OzShuttleExhaust>();
                    // skeptic 28 Nov: the legs folded by the PLAYABLE SHUTTLE'S OWN rig (OzPlayableShuttle.LegsFold: strut cut at the pod, the whole
                    // leg swung in under the belly, the pad tucked), the owner's "closed to body like when shuttle fly in game"
                    if (GameLegFold(go)) { Line("legs: folded by the game's own flight fold (OzPlayableShuttle.LegsFold), " + footLamps.Count + " pad lamp parts ride on the feet"); legsHow = "game_fold"; return; }
                    Line("WARNING legs: the game's fold could not be driven here; FALLBACK = the briefing's squash, which the OWNER REJECTED: do not show these pictures, report it");
                    legsHow = "FALLBACK_squash_rejected";
                    // fallback only: the legs on a pivot at its pod's underside, scaled in y (the briefing's fold)
                    var centres = new List<Vector3>();
                    foreach (var l in legs)
                    {
                        var lmf = l.t ? l.t.GetComponent<MeshFilter>() : null; if (!lmf || !lmf.sharedMesh) continue;
                        Vector3 c = ship.InverseTransformPoint(l.t.TransformPoint(lmf.sharedMesh.bounds.center));
                        var pv = new GameObject("L10Pics_LegFold_" + l.t.name).transform;
                        pv.SetParent(l.t.parent, false);
                        pv.SetPositionAndRotation(ship.TransformPoint(new Vector3(c.x, 1.0f, c.z)), ship.rotation);
                        l.t.SetParent(pv, true);
                        legPivots.Add(pv); centres.Add(c);
                    }
                    foreach (var n in new[] { "SH_LampsA", "SH_LampsB", "SH_NeonBlink" }) SplitFeet(L16AnimalKit.Find(ship, n), centres);
                    foreach (var pv in legPivots) if (pv) pv.localScale = new Vector3(1f, Mathf.Clamp(doc.legFolded, 0.02f, 1f), 1f);
                    Line("flight look: jets " + (jets != null ? "yes" : "NO") + ", " + legPivots.Count + " legs folded to " + doc.legFolded.ToString("0.00", Inv) + ", " + footLamps.Count + " pad lamp parts moved with them");
                }
                catch (Exception e) { Debug.LogException(e); Line("WARNING: the flight look (jets, folded legs) failed: " + e.Message); }
            }

            const BindingFlags NP = BindingFlags.Instance | BindingFlags.NonPublic;

            /// <summary>The rear door kit by the game's own ShuttleRearDoor.Build (private: called by reflection with an unbound UnitView, which
            /// is removed again; the door's LateUpdate returns at once without a rules unit). Null when the kit does not fit (logged).</summary>
            ShuttleRearDoor BuildDoorKit(GameObject go)
            {
                UnitView uv = null; ShuttleRearDoor d = null;
                try
                {
                    uv = go.AddComponent<UnitView>();
                    d = go.AddComponent<ShuttleRearDoor>();
                    var build = typeof(ShuttleRearDoor).GetMethod("Build", NP);
                    if (build == null) { Line("WARNING door kit: ShuttleRearDoor.Build not found"); Destroy(d); return null; }
                    if (!(bool)build.Invoke(d, new object[] { uv })) { Destroy(d); return null; }
                    return d;
                }
                catch (Exception e) { Debug.LogException(e); if (d) Destroy(d); return null; }
                finally { if (uv) Destroy(uv); }
            }

            /// <summary>The playable shuttle's own leg fold on this copy: a temporary OzPlayableShuttle (never bound: its Update / LateUpdate return at
            /// once) gets the legs as OzPlayableShuttle.Bind finds them, cuts the pad lamps (SplitFootParts), the suspension rig (SuspReady) and
            /// the fold rig (LegsFit), and poses each leg folded (SuspLeg + LegsFoldLeg at fold 1), all by reflection on the game's own private
            /// code; then it is removed (the parts and their meshes stay: OzShuttleSuspensionMeshes keeps them). False = could not (logged).</summary>
            bool GameLegFold(GameObject go)
            {
                var T = typeof(OzPlayableShuttle); OzPlayableShuttle me = null;
                try
                {
                    var fLegs = T.GetField("legs", NP); var fRest = T.GetField("legRest", NP); var fNames = T.GetField("LegNames", BindingFlags.Static | BindingFlags.NonPublic);
                    var mSplit = T.GetMethod("SplitFootParts", NP); var fFoot = T.GetField("footParts", NP); var mSusp = T.GetMethod("SuspReady", NP); var mFit = T.GetMethod("LegsFit", NP);
                    var fPh = T.GetField("legsPh", NP); var fInit = T.GetField("legsInit", NP); var mLeg = T.GetMethod("SuspLeg", NP); var mFold = T.GetMethod("LegsFoldLeg", NP);
                    if (fLegs == null || fRest == null || fNames == null || mSplit == null || fFoot == null || mSusp == null || mFit == null || fPh == null || fInit == null || mLeg == null || mFold == null)
                    { Line("WARNING legs: a member of OzPlayableShuttle's fold was not found by name (renamed?)"); return false; }
                    me = go.AddComponent<OzPlayableShuttle>();
                    var L = (Transform[])fLegs.GetValue(me); var R = (Vector3[])fRest.GetValue(me); var N = (string[])fNames.GetValue(null);
                    for (int i = 0; i < 4; i++) { L[i] = L16AnimalKit.Find(go.transform, N[i]); if (!L[i]) { Line("WARNING legs: " + N[i] + " not found"); return false; } R[i] = L[i].localPosition; }
                    int parts = (int)mSplit.Invoke(me, null);
                    if (!(bool)mSusp.Invoke(me, null)) { Line("WARNING legs: the suspension rig did not fit (see the log line before)"); return false; }
                    mFit.Invoke(me, null);
                    if (!me.LegsFoldReady) { Line("WARNING legs: the fold rig did not fit (see the log line before)"); return false; }
                    fInit.SetValue(me, true); fPh.SetValue(me, 1f);
                    for (int i = 0; i < 4; i++) { mLeg.Invoke(me, new object[] { i, L[i], 0f }); mFold.Invoke(me, new object[] { i }); }
                    if (fFoot.GetValue(me) is List<(MeshRenderer, MeshRenderer)> fp) foreach (var (src, dst) in fp) footLamps.Add((src, dst));
                    Line("legs: pad lamp parts cut " + parts + "; hinge FL " + me.LegsHingeNow(0).ToString("0.0", Inv) + " deg, pad in FL " + me.LegsPadIn(0).ToString("0.00", Inv) + " m, pad tilt FL " + me.LegsPadTilt(0).ToString("0.0", Inv) + " deg");
                    return true;
                }
                catch (Exception e) { Debug.LogException(e); Line("WARNING legs: " + (e.InnerException ?? e).Message); return false; }
                finally { if (me) Destroy(me); }
            }

            /// <summary>The pad-level triangles of a lamp part (all corners under 0.55 m of the ship's root) go onto the nearest leg's pivot, so a
            /// folded leg takes its lamps along (the game's SplitFootParts, as the briefing stage does it on its copy).</summary>
            void SplitFeet(Transform src, List<Vector3> centres)
            {
                if (!src || centres.Count == 0 || legPivots.Count != centres.Count) return;
                var mf = src.GetComponent<MeshFilter>(); var mr = src.GetComponent<MeshRenderer>();
                if (!mf || !mr || !mf.sharedMesh || !mf.sharedMesh.isReadable) return;
                var m = mf.sharedMesh; var vtx = m.vertices; int subs = m.subMeshCount;
                var toRoot = ship.worldToLocalMatrix * src.localToWorldMatrix;
                var keep = new List<int>[subs]; var feet = new List<int>[centres.Count, subs]; int moved = 0;
                for (int s = 0; s < subs; s++)
                {
                    keep[s] = new List<int>(); var tri = m.GetTriangles(s);
                    for (int i = 0; i + 2 < tri.Length; i += 3)
                    {
                        Vector3 a = toRoot.MultiplyPoint3x4(vtx[tri[i]]), b = toRoot.MultiplyPoint3x4(vtx[tri[i + 1]]), c = toRoot.MultiplyPoint3x4(vtx[tri[i + 2]]);
                        if (a.y < 0.55f && b.y < 0.55f && c.y < 0.55f)
                        {
                            Vector3 mid = (a + b + c) / 3f; int best = 0; float bd = float.MaxValue;
                            for (int k = 0; k < centres.Count; k++) { float d = new Vector2(mid.x - centres[k].x, mid.z - centres[k].z).sqrMagnitude; if (d < bd) { bd = d; best = k; } }
                            (feet[best, s] ??= new List<int>()).AddRange(new[] { tri[i], tri[i + 1], tri[i + 2] }); moved++;
                        }
                        else keep[s].AddRange(new[] { tri[i], tri[i + 1], tri[i + 2] });
                    }
                }
                if (moved == 0) return;
                var km = Instantiate(m); km.name = m.name + "_L10PicsNoFeet";
                for (int s = 0; s < subs; s++) km.SetTriangles(keep[s], s);
                mf.sharedMesh = km;                                                                            // this run's copy only (an instance of the prefab)
                for (int k = 0; k < centres.Count; k++)
                {
                    var fm = Instantiate(m); fm.name = m.name + "_L10PicsFoot" + k; bool any = false;
                    for (int s = 0; s < subs; s++) { var l = feet[k, s] ?? new List<int>(); any |= l.Count > 0; fm.SetTriangles(l, s); }
                    if (!any) { Destroy(fm); continue; }
                    var go = new GameObject(src.name + "_L10PicsFoot" + k) { layer = src.gameObject.layer };
                    go.transform.SetParent(legPivots[k], false); go.transform.SetPositionAndRotation(src.position, src.rotation);
                    go.AddComponent<MeshFilter>().sharedMesh = fm;
                    var r = go.AddComponent<MeshRenderer>(); r.sharedMaterials = mr.sharedMaterials; r.shadowCastingMode = mr.shadowCastingMode;
                    footLamps.Add((mr, r));
                }
            }

            // ------------------------------------------------------------------------------------------------ the penguins (the level's model, take, texture and size)
            void BuildPenguinKit()
            {
                penPrefab = Resources.Load<GameObject>(L07HutAnimals.Res + "Penguin");
                foreach (var c in Resources.LoadAll<AnimationClip>(L07HutAnimals.Res + "Penguin")) if (c && !c.name.StartsWith("__preview__", StringComparison.Ordinal)) { penClip = c; break; }
                penMat = new Material(DetailKit.Lit) { name = "L10Pics_Penguin", hideFlags = HideFlags.DontSave };
                var tex = Resources.Load<Texture2D>(L07HutAnimals.Res + "penguin_tex");
                if (tex) { if (penMat.HasProperty("_BaseMap")) penMat.SetTexture("_BaseMap", tex); else penMat.mainTexture = tex; }
                // exactly L07HutAnimals.MatOf for the penguin (skeptic 28 Nov: _Degreen, _Degrime, _FlatShade, _RimPower, _KeyWarm, _RimColor were missing)
                DetailKit.F(penMat, "_UseVertexColor", 0f); DetailKit.F(penMat, "_TeamMode", 0f); DetailKit.F(penMat, "_Degreen", 0f); DetailKit.F(penMat, "_Stylize", 1f); DetailKit.F(penMat, "_Degrime", 0f); DetailKit.F(penMat, "_FlatShade", 0f);
                DetailKit.F(penMat, "_SoftFill", 0.2f); DetailKit.F(penMat, "_AmbientBoost", 1f); DetailKit.F(penMat, "_Smoothness", 0.2f); DetailKit.F(penMat, "_Metallic", 0f); DetailKit.F(penMat, "_RimPower", 3.4f); DetailKit.F(penMat, "_NightClass", 0f);
                DetailKit.F(penMat, "_SnowOff", 1f);
                DetailKit.C(penMat, "_KeyWarm", new Color(1.06f, 1f, 0.92f, 1f)); DetailKit.C(penMat, "_RimColor", new Color(0.5f, 0.46f, 0.38f, 1f));
                DetailKit.C(penMat, "_BaseColor", Color.white); DetailKit.C(penMat, "_EmissionColor", Color.black);
                // the take's frame offset as L07HutAnimals.Rig.Make (some imports start a frame early). Unity lane 29 Nov: the game's own rule since its
                // 'fixer 29 Nov': the calm penguin's clip ends at frame 340 (slide, dive, dizzy after 200); with 200 the shift was 140 frames and the
                // 'look' frames 78-110 played the belly slide (penguins lying in the air in shot 1's first render)
                int penLast = L07HutAnimals.PenguinCalm ? 340 : 200;
                if (penClip) penShift = Mathf.Max(0f, Mathf.Round((penClip.length - (penLast - 1) / 24f) * 24f));
            }

            static float Hash01(int a, int b) { unchecked { uint h = (uint)(a * 73856093) ^ (uint)(b * 19349663) ^ 0x9E3779B9u; h ^= h >> 15; h *= 0x2C1B3C6Du; h ^= h >> 12; h *= 0x297A2D39u; h ^= h >> 15; return (h & 0xFFFFFF) / 16777216f; } }

            void ClearPenguins()
            {
                foreach (var p in pens) { if (p.graph.IsValid()) p.graph.Destroy(); if (p.root) Destroy(p.root.gameObject); }
                pens.Clear(); headHeld.Clear();
            }

            int PosePenguins(ShotD s, Vector3 shipPos, Vector3 camPos)
            {
                if (s.penguins == null) return 0;
                int idx = 0;
                for (int gi = 0; gi < s.penguins.Length; gi++)
                {
                    var g = s.penguins[gi]; if (g == null || g.at == null) continue;
                    foreach (var pt in g.at)
                    {
                        idx++;
                        var at = new Vector3(pt.x, 0f, pt.z); at.y = G(at.x, at.z);
                        var pr = new GameObject("L10Pics_Penguin" + idx).transform; pr.SetParent(root, false);
                        var orient = new GameObject("Orient").transform; orient.SetParent(pr, false);
                        var go = Instantiate(penPrefab, orient, false); go.name = "Model";
                        foreach (var c in go.GetComponentsInChildren<Collider>(true)) Destroy(c);
                        foreach (var rd in go.GetComponentsInChildren<Renderer>(true))
                        {
                            var arr = new Material[Mathf.Max(1, rd.sharedMaterials.Length)]; for (int k = 0; k < arr.Length; k++) arr[k] = penMat; rd.sharedMaterials = arr;
                            rd.receiveShadows = true; rd.shadowCastingMode = ShadowCastingMode.On;                      // as the level's own penguins
                            if (rd is SkinnedMeshRenderer sk) sk.updateWhenOffscreen = true;
                        }
                        var head = L16AnimalKit.Find(go.transform, "head"); var tail = L16AnimalKit.Find(go.transform, "tail_1");
                        if (head && tail)
                        {   // head ahead of the tail along +Z, to the nearest quarter turn (as the level's own penguins)
                            var d = pr.InverseTransformPoint(head.position) - pr.InverseTransformPoint(tail.position);
                            orient.localRotation = Quaternion.Euler(0f, -Mathf.Round(Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg / 90f) * 90f, 0f);
                        }
                        // where it faces: at the ship / away from it / at the lens / a set yaw, spread a little, and never more than faceMaxDeg off the lens (no backs)
                        Vector3 toShip = shipPos - at; toShip.y = 0f; Vector3 toCam = camPos - at; toCam.y = 0f;
                        float camYaw = Mathf.Atan2(toCam.x, toCam.z) * Mathf.Rad2Deg, want;
                        if (g.face == "yaw") want = g.yawDeg;
                        else if (g.face == "cam") want = camYaw;
                        else { want = toShip.sqrMagnitude > 0.01f ? Mathf.Atan2(toShip.x, toShip.z) * Mathf.Rad2Deg : camYaw; if (g.face == "away") want += 180f; }
                        want += (Hash01(s.n * 31 + gi, idx) * 2f - 1f) * g.spreadDeg;
                        want = camYaw + Mathf.Clamp(Mathf.DeltaAngle(camYaw, want), -g.faceMaxDeg, g.faceMaxDeg);
                        pr.SetPositionAndRotation(at, Quaternion.Euler(0f, want, 0f));
                        pr.localScale = Vector3.one * Mathf.Max(0.2f, doc.penguinScale);                           // the level's penguins are 1.45 (OzL10LifeR3.PenguinScale)
                        var an = go.GetComponent<Animator>(); if (!an) an = go.AddComponent<Animator>();
                        an.applyRootMotion = false; an.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                        var graph = PlayableGraph.Create("OpenZ.L10PicsPenguin" + idx);
                        graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
                        var output = AnimationPlayableOutput.Create(graph, "L10PicsPenguin", an);
                        var play = AnimationClipPlayable.Create(graph, penClip); play.SetApplyFootIK(false); play.SetSpeed(0.0);
                        output.SetSourcePlayable(play); graph.Play();
                        float frame = Mathf.Lerp(g.frameA, g.frameB, Hash01(s.n * 131 + gi, idx * 7 + 3));        // a frame of the take (24 fps): look 51-110, idle 111-170, panic 31-43, walk 1-25
                        play.SetTime(Mathf.Clamp((frame - 1f + penShift) / 24f, 0f, penClip.length)); graph.Evaluate(0f);   // the game's time of a frame (L07HutAnimals.Loop / Once)
                        // round 2 (C1): the flinch (as the film's duck: squashed, leaning forward), then the head turned and tilted to the ship
                        if (g.duck > 0f)
                        {
                            float dk = Mathf.Clamp01(g.duck);
                            pr.rotation = Quaternion.Euler(0f, want, 0f) * Quaternion.Euler(14f * dk, 0f, 0f);
                            pr.localScale = Vector3.Scale(pr.localScale, new Vector3(1f + 0.10f * dk, 1f - 0.26f * dk, 1f + 0.10f * dk));
                        }
                        if (head && (g.headTurnDeg > 0f || g.headUpDeg != 0f))
                        {   // in the world's frame (no bone axis is assumed): a turn about the world's up, a tilt about the body's own right
                            float shipYaw = toShip.sqrMagnitude > 0.01f ? Mathf.Atan2(toShip.x, toShip.z) * Mathf.Rad2Deg : want;
                            float turn = Mathf.Clamp(Mathf.DeltaAngle(want, shipYaw), -Mathf.Abs(g.headTurnDeg), Mathf.Abs(g.headTurnDeg));
                            head.rotation = Quaternion.AngleAxis(turn, Vector3.up) * Quaternion.AngleAxis(-g.headUpDeg, pr.right) * head.rotation;
                            headHeld.Add((head, head.rotation));
                        }
                        pens.Add((pr, graph)); NoMotion(pr.gameObject);
                    }
                }
                return idx;
            }

            void HideLevelPenguins(ShotD s, Vector3 camPos)
            {
                foreach (var h in hiddenLevel) if (h.r) h.r.enabled = h.was;
                hiddenLevel.Clear();
                var ha = L07HutAnimals.I; if (!ha || s.hideLevelPenguinsM <= 0f) return;
                float r2 = s.hideLevelPenguinsM * s.hideLevelPenguinsM;
                foreach (var r in ha.GetComponentsInChildren<Renderer>(true))
                {
                    if (!r || !r.enabled) continue;
                    Vector3 p = r.transform.position; bool near = Flat(p, camPos) < 8f * 8f;
                    if (!near) foreach (var q in pens) if (q.root && Flat(p, q.root.position) < r2) { near = true; break; }
                    if (!near) continue;
                    hiddenLevel.Add((r, r.enabled)); r.enabled = false;
                }
            }
            static float Flat(Vector3 a, Vector3 b) { float dx = a.x - b.x, dz = a.z - b.z; return dx * dx + dz * dz; }

            // ------------------------------------------------------------------------------------------------ round 3: the flight's end, no motion vectors
            static void NoMotion(GameObject g)
            {
                if (!g) return;
                foreach (var r in g.GetComponentsInChildren<Renderer>(true)) r.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
            }

            /// <summary>The flight is over (the picture is read, or the run stops): the clock, the game's camera rule, the ship and the lens back.</summary>
            void EndFly(Vector3 sp, Vector3 cp, Vector3 cl, float fov, float roll)
            {
                if (!flyOn) return;
                flyOn = false; jetVel = Vector3.zero; Time.captureDeltaTime = cap0;
                if (keepHeld) { OpenZFxShake.KeepCameraOutOfMotion = keep0; keepHeld = false; }
                if (ship) { ship.position = sp; NoMotion(ship.gameObject); }
                if (OzStillCam.I) OzStillCam.Pose(cp, cl, fov, roll);
            }

            // ------------------------------------------------------------------------------------------------ round 2: the level's things out of the picture
            /// <summary>A unit, a gun, a grenade crate, a fuel can, a flag, or an object under one of the JSON's hideNames.</summary>
            bool IsThing(Transform t)
            {
                var uv = t.GetComponentInParent<UnitView>();
                if (uv)
                {
                    var o = uv.Obj; if (o == null) return false;
                    return o.Kind == Sim.ZKind.Robot || o.Kind == Sim.ZKind.Vehicle || o.Kind == Sim.ZKind.Cannon || (o.Kind == Sim.ZKind.MapItem && (o.Type == "grenades" || o.Type == "flag"));
                }
                if (t.GetComponentInParent<GrenadeCrateV2>() || t.GetComponentInParent<OzFuelCan>() || t.GetComponentInParent<FlagView>()) return true;
                if (doc.hideNames == null) return false;
                var x = t;
                for (int up = 0; up < 5 && x; up++, x = x.parent)
                    foreach (var w in doc.hideNames) if (!string.IsNullOrEmpty(w) && x.name.IndexOf(w, StringComparison.OrdinalIgnoreCase) >= 0) return true;
                return false;
            }

            /// <summary>C2: hides every thing (IsThing) whose bounds touch the picture (the posed lens, 6 deg wider, a little wider than 16:9) within
            /// hideThingsM of the lens. Returns the renderers hidden by this call; ShowThings puts all of them back.</summary>
            int HideThings(ShotD s, float fov)
            {
                if (s.hideThingsM <= 0f) return 0;
                var cam = rtsCam ? rtsCam.GetComponent<Camera>() : Camera.main; if (!cam) return 0;
                GeometryUtility.CalculateFrustumPlanes(Matrix4x4.Perspective(Mathf.Min(170f, fov + 6f), 1.9f, 0.1f, Mathf.Max(5f, s.hideThingsM)) * cam.worldToCameraMatrix, planes);
                int n = 0; var names = new List<string>();
                foreach (var r in FindObjectsByType<Renderer>(FindObjectsSortMode.None))
                {
                    if (!r || !r.enabled || r.forceRenderingOff || r is ParticleSystemRenderer || (root && r.transform.IsChildOf(root)) || !GeometryUtility.TestPlanesAABB(planes, r.bounds)) continue;
                    if (!IsThing(r.transform)) continue;
                    r.forceRenderingOff = true; hiddenThings.Add(r); n++;   // phase 2: not r.enabled (a gun stood in the first picture: its own view code had switched it on again)
                    var top = r.transform; var uv = top.GetComponentInParent<UnitView>(); if (uv) top = uv.transform;
                    if (names.Count < 14 && !names.Contains(top.name)) names.Add(top.name);
                }
                if (names.Count > 0) thingsSeen = thingsSeen.Length > 0 ? thingsSeen + ", " + string.Join(", ", names) : string.Join(", ", names);
                return n;
            }

            void ShowThings()
            {
                foreach (var r in hiddenThings) if (r) r.forceRenderingOff = false;
                hiddenThings.Clear(); thingsSeen = "";
            }

            // ------------------------------------------------------------------------------------------------ round 2: the falling snow for a still
            /// <summary>C2 "no storm visible": the level's snowfall is one static mesh per layer under OzL10Weather (OzL10SnowFar, OzL10SnowNear),
            /// every flake placed by the vertex shader (Shaders/OzL10Snowfall.shader) from globals that keep their values while the world is
            /// frozen: the layers ARE drawn in the still. But the shader clamps a flake to SCREEN PIXELS (_Size z, w: far 3..7 px, near 2..4 px)
            /// at 22..40 % / 15..25 % opacity (_Alpha): in the 3840 master a flake is half as big against the picture as on a 1080 screen, and
            /// the 2 x 2 average down to 1920 halves its contrast again. Here the two layers get, for this shot only (a property block on
            /// their renderers, the material files are not touched): the pixel clamp x (master height / 1080) x snowPx, the flake's size in
            /// metres x snowPx, the opacity x snowAlpha. White flakes still need something darker than themselves behind them.</summary>
            string SnowLook(ShotD s, float snow)
            {
                foreach (var r in snowHeld) if (r) r.SetPropertyBlock(null);
                snowHeld.Clear();
                var wx = OzL10Weather.I; if (!wx || snow <= 0.003f) return "none in this shot";
                float px = Mathf.Max(0.2f, s.snowPx), up = doc.masterH / 1080f * px, al = Mathf.Max(0.1f, s.snowAlpha); var sb = new StringBuilder();
                foreach (var r in wx.GetComponentsInChildren<MeshRenderer>(true))
                {
                    if (!r.name.StartsWith("OzL10Snow", StringComparison.Ordinal)) continue;                 // the two flake layers (not the spindrift sheets)
                    var m = r.sharedMaterial; if (!m || !m.HasProperty("_Size") || !m.HasProperty("_Alpha")) continue;
                    Vector4 sz = m.GetVector("_Size"), a = m.GetVector("_Alpha");
                    var sz2 = new Vector4(sz.x * Mathf.Max(1f, px), sz.y * Mathf.Max(1f, px), sz.z * up, sz.w * up);
                    var a2 = new Vector4(Mathf.Min(1f, a.x * al), Mathf.Min(1f, a.y * al), a.z, a.w);
                    snowMpb ??= new MaterialPropertyBlock(); snowMpb.Clear(); snowMpb.SetVector("_Size", sz2); snowMpb.SetVector("_Alpha", a2); r.SetPropertyBlock(snowMpb);
                    snowHeld.Add(r);
                    sb.Append(r.name).Append(" flakes ").Append(sz2.z.ToString("0.#", Inv)).Append("..").Append(sz2.w.ToString("0.#", Inv)).Append(" px of the master, opacity ")
                      .Append(a2.x.ToString("0.00", Inv)).Append("..").Append(a2.y.ToString("0.00", Inv)).Append("; ");
                }
                return snowHeld.Count > 0 ? sb.ToString() + "amount " + snow.ToString("0.0", Inv) : "NO FLAKE LAYER FOUND under OzL10Weather (WARNING: the snowfall will not show)";
            }

            // ------------------------------------------------------------------------------------------------ depth of field + motion blur of this run
            void BuildVolume()
            {
                var vgo = new GameObject("L10Pics_Volume"); vgo.transform.SetParent(root, false);
                var rts = FindAnyObjectByType<RtsCamera>(); var cam = rts ? rts.GetComponent<Camera>() : Camera.main;
                var cd = cam ? cam.GetUniversalAdditionalCameraData() : null;
                if (cd != null) { int mask = cd.volumeLayerMask.value; for (int i = 0; i < 32; i++) if ((mask & (1 << i)) != 0) { vgo.layer = i; break; } }
                vol = vgo.AddComponent<Volume>(); vol.isGlobal = true; vol.priority = 5000f;
                prof = ScriptableObject.CreateInstance<VolumeProfile>(); prof.hideFlags = HideFlags.DontSave; vol.profile = prof;
                dof = prof.Add<DepthOfField>(true); mb = prof.Add<MotionBlur>(true);
                dof.mode.Override(DepthOfFieldMode.Off); mb.intensity.Override(0f);
            }

            /// <summary>The 3840 x 2160 master to the 1920 x 1080 copy: a bilinear blit at exactly half size = the mean of each 2 x 2 block (in linear light).</summary>
            static string Downscale(string master, string copy, int w, int h)
            {
                var big = new Texture2D(2, 2, TextureFormat.RGBA32, false, false); RenderTexture rt = null; Texture2D small = null;
                try
                {
                    if (!big.LoadImage(File.ReadAllBytes(master), false)) return "COPY FAILED: not a picture";
                    big.filterMode = FilterMode.Bilinear; big.wrapMode = TextureWrapMode.Clamp;
                    rt = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
                    Graphics.Blit(big, rt);
                    small = new Texture2D(w, h, TextureFormat.RGB24, false, false);
                    var was = RenderTexture.active; RenderTexture.active = rt; small.ReadPixels(new Rect(0, 0, w, h), 0, 0, false); small.Apply(false); RenderTexture.active = was;
                    File.WriteAllBytes(copy, small.EncodeToPNG());
                    return big.width + " x " + big.height + " -> " + w + " x " + h + (big.width == w * 2 && big.height == h * 2 ? "" : " (NOT an exact half: check the sizes in shots.json)");
                }
                catch (Exception e) { return "COPY FAILED: " + e.Message; }
                finally { if (rt) RenderTexture.ReleaseTemporary(rt); if (small) DestroyImmediate(small); DestroyImmediate(big); }
            }

            void Stop(string why)
            {
                Line("STOPPED: " + why);
                if (!string.IsNullOrEmpty(LastDir) && Directory.Exists(LastDir)) { try { File.WriteAllText(LastDir + "/summary.txt", sum.ToString()); File.WriteAllText(LastDir + "/capture.csv", csv.ToString()); } catch (Exception) { } }
                Cleanup(); Fail(why); Destroy(gameObject);
            }

            /// <summary>Everything back: the actors gone, the level's penguins shown, the weather and the clock the game's own, the camera, the switches.</summary>
            void Cleanup()
            {
                if (cleaned) return; cleaned = true;
                jetsOn = false; sunYaw = -999f;
                foreach (var h in hiddenLevel) if (h.r) h.r.enabled = h.was;
                hiddenLevel.Clear();
                ClearPenguins();
                if (jets != null) { try { jets.Out(); jets.Dispose(); } catch (Exception) { } jets = null; }
                if (wash != null) { try { wash.Dispose(); } catch (Exception) { } wash = null; }
                if (focusHeld && rtsCam) { rtsCam.focus = focus0; focusHeld = false; }
                if (begun) OzStillCam.End();
                if (bordersWas != int.MinValue) { OzTerritoryBorders.TestMode = bordersWas; bordersWas = int.MinValue; }
                if (core0 >= 0f) { OzShuttleJets.CoreScale = core0; OzShuttleJets.CoreScaleLow = coreLow0; core0 = -1f; }
                if (flyOn) { flyOn = false; Time.captureDeltaTime = cap0; }                                    // round 3
                if (nightSkyHeld) { FlybySky.NightSkyAnyMode = nightSky0; nightSkyHeld = false; }
                if (keepHeld) { OpenZFxShake.KeepCameraOutOfMotion = keep0; keepHeld = false; }
                if (jetsHeld) { OzShuttleJets.LightIntensity = light0; OzShuttleJets.LightRange = lightRange0; OzShuttleJets.PoolDayLow = poolDay0; }
                curAuroraK = 1f;
                if (jetsHeld) { OzShuttleJets.HaloM = halo0; OzShuttleJets.HaloLowM = haloLow0; OzShuttleJets.FireRate = fire0; OzShuttleJets.FlameRate = flame0; OzShuttleJets.Halo = haloC0; jetsHeld = false; }   // round 2
                ShowThings(); headHeld.Clear();
                foreach (var r in snowHeld) if (r) r.SetPropertyBlock(null);
                snowHeld.Clear();
                if (root) Destroy(root.gameObject);
                if (prof) Destroy(prof);
                if (penMat) Destroy(penMat);
                OzL10Weather.Force(0f, 0f, 0f, false);                                                          // the hold ends now: the level's own weather plan goes on
                if (dn) { dn.running = runWas; dn.Apply(dn.timeOfDay); }
                RestorePrefs();
            }

            void OnDestroy() { if (cleaned) return; Cleanup(); if (Busy) Status = "stopped: Play ended (or the run's object was destroyed) during " + Status; }
        }
    }
}
#endif

// OpenZ (GPL-3.0)
// View only: it reads the level and writes two looks, never
// the rules (nothing under Scripts/Sim reads or is read by it).
//  Why level 10 showed no ripple although the same systems run there as on level 2:
//  - ROBOTS. OpenZWading feeds every wading robot to OzWadeRipples (the soft collar, the small ripples, the footfall ripples and the faint V
//    wake of every level), drawn in render queue 3004 (OzWadeWake.Mat). On level 10 a robot in open water is a cold swimmer: OzColdSwimView
//    draws its ice crust round it (radius 0.45 .. 1.05 m, up to 55 % opaque, pale ice) in queue Transparent+5 = 3005, i.e. OVER the ripples,
//    and the ripples reach at most about 0.65 m from the robot's middle: all of them lay under the crust.
//  - EVERYTHING ELSE (the Bizon's wake stamps, the laps and blast stamps, the ripples the water shader draws round wading robots and dipping
//    hulls) is the water's own SLOPE. On level 2 that slope shows because the clear river bends the bed seen through it (refraction) and its
//    caustics; level 10's open water is drawn opaque from the line outward (OpenZWaterV4.shader, the l10 shore branch: A = 1), so nothing is
//    seen through it and the slope only moves a small sky reflection (~2 %) and a little of the sun's light on the water: the ripples were
//    there and could hardly be seen.
//  What this kit does on level 10 only (every other level: nothing runs, the shader global stays 0):
//  - the robots' ripple mesh gets its own copy of the wake material one queue after the crust (RobotQueue 3006), a little stronger
//    (AlphaGain 1.2), a little brighter at night (NightLight 0.45 instead of 0.32) and its tint a share toward the dark water's own mid
//    colour (TintToWater 0.45; check round): the same collar, ripples, footfall rings and V wake, the same rhythm, sized by the robot as
//    everywhere; over the crust they read as darker wet ripples, over the open water as soft light ones (about level 2's strength);
//  - the water shader shades the slope of the things in the water on level 10's open water (global _OzL10RippleShade): a crest turned away
//    from the eye a little lighter, one turned toward it a little darker, in the water's own colour (no line, no ring outline); the lake's own
//    small waves are not in it; never on the ice or the land.
// Switch: OzL10WadeWake.On (default true; false = exactly as before, also live). Numbers below are public static (look hook 'set').
// WRITTEN BY READING ONLY: not compiled, never run in the engine. Remove this line once it runs.
using UnityEngine;
using UnityEngine.SceneManagement;

namespace OpenZ
{
    public static class OzL10WadeWake
    {
        /// <summary>The kit's one switch (false = level 10 exactly as before; read live).</summary>
        public static bool On = true;

        /// <summary>Robots: the render queue of level 10's copy of the wade-ripple material (the cold crust is Transparent+5 = 3005, the original
        /// material 3004), the opacity gain on every ripple of the mesh (1 = as on level 2), the mesh's light at full night (level 2: 0.32).
        /// RobotQueue is read when the ripple host is made (the level start); the other two live.</summary>
        public static int RobotQueue = 3006;
        public static float AlphaGain = 1.2f, NightLight = 0.45f;

        /// <summary>Robots (check round): level 10's water is a dark navy where level 2's river is a pale aqua, so the ripples' pale tint (the
        /// water's foam / shallow colours) stood out several times stronger on the open water than on level 2, and read pale-on-pale (lost) over
        /// the cold crust. The tint goes this share toward the water's own mid colour (the small ripples and the V wake; the foam collar half
        /// of it): over the crust they read as darker wet ripples, on the open water about as soft as on level 2. 0 = the tint as everywhere. Live.</summary>
        public static float TintToWater = 0.45f;
        /// <summary>The water's mid colour the tint goes toward: read once at the level start from level 10's water material (a WAT_ renderer with
        /// the level 10 ice keyword); else this fallback (M_L10_IceWater's _MidColor on 6 Dec 2026). WaterRead = found on the material.</summary>
        public static Color WaterMid = new Color(0.137f, 0.271f, 0.380f, 1f);
        public static bool WaterRead;

        /// <summary>The water: how strongly the slope of the things in the water (wake, laps, blasts, contacts) shades level 10's open water
        /// (ShadeGain x slope along the view), the most light / dark it may add (share of the water's colour), and a small even lift on any
        /// disturbed water (ShadeLift x the slope's size, inside the same cap). Live.</summary>
        public static float ShadeGain = 1.1f, ShadeMax = 0.45f, ShadeLift = 0.30f;

        /// <summary>Checks (look hook 'get'): the level running is level 10; level 10 copies of the ripple material made; times the shader
        /// global was written; frames the robots' ripple host ran with the level 10 gain (it runs every frame once the first robot waded, also
        /// with no robot in the water: 0 on every other level is the check).</summary>
        public static bool Level10;
        public static int Mats, ShadeSets, GainFrames;
        public static string BootLine = "";

        static Material robotMat, robotSrc;
        static readonly int ShadeId = Shader.PropertyToID("_OzL10RippleShade");
        static Vector4 shadeNow = new Vector4(-1f, -1f, -1f, -1f);

        /// <summary>Level 10 and the switch on.</summary>
        public static bool Active => On && Level10;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Boot()
        {
            Level10 = false; WaterRead = false; Mats = ShadeSets = GainFrames = 0; BootLine = "";
            robotMat = null; robotSrc = null; shadeNow = new Vector4(-1f, -1f, -1f, -1f);
            SceneManager.sceneLoaded -= Loaded; SceneManager.sceneLoaded += Loaded;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void FirstScene()
        {
            if (!Level10) Loaded(SceneManager.GetActiveScene(), LoadSceneMode.Single);
        }

        static void Loaded(Scene scene, LoadSceneMode mode)
        {
            if (mode != LoadSceneMode.Single) return;                                       // an additive part keeps the level's state
            var g = ZGame.I;
            Level10 = OzWinter.View(g) && g.gameObject.scene == scene;
            Apply();
            if (!Level10) return;
            if (!g.GetComponent<OzL10WadeWakeKeeper>()) g.gameObject.AddComponent<OzL10WadeWakeKeeper>();
            ReadWater();
            BootLine = "[OpenZ] level 10 water ripples (kit l10_water_wake): " + (On
                ? "robots' ripples over the cold crust (queue " + RobotQueue + ", opacity x" + AlphaGain.ToString("0.00") + ", night light " + NightLight.ToString("0.00")
                  + ", tint " + TintToWater.ToString("0.00") + " toward the water " + (WaterRead ? "(read)" : "(fallback)")
                  + "), slope ripples shaded on the open water (gain " + ShadeGain.ToString("0.00") + ", at most " + ShadeMax.ToString("0.00") + ")"
                : "switch OzL10WadeWake.On off: as before");
            Debug.Log(BootLine);
        }

        /// <summary>Writes the shader global when it changes (level 10 with the switch on: the numbers; else 0 = the shader as before).</summary>
        internal static void Apply()
        {
            var v = Active ? new Vector4(Mathf.Max(0f, ShadeGain), Mathf.Clamp(ShadeMax, 0f, 0.9f), Mathf.Max(0f, ShadeLift), 0f) : Vector4.zero;
            if (v == shadeNow) return;
            Shader.SetGlobalVector(ShadeId, v); shadeNow = v; ShadeSets++;
        }

        /// <summary>OzWadeRipples.Bind: the material of the robots' ripple mesh. Level 10 with the switch on: a copy one queue after the cold
        /// crust (made once, kept); else the given material unchanged.</summary>
        public static Material For(Material src)
        {
            if (!Active || !src) return src;
            if (!robotMat || robotSrc != src)
            {
                robotMat = new Material(src) { name = src.name + "_L10", hideFlags = HideFlags.DontSave };
                robotSrc = src; Mats++;
            }
            robotMat.renderQueue = RobotQueue;
            return robotMat;
        }

        /// <summary>Level 10's start, once: the water's mid colour from its material (as OzWadeWake.Colours finds the water: a WAT_ renderer).</summary>
        static void ReadWater()
        {
            foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
            {
                if (!r || !r.name.StartsWith("WAT_") || !r.gameObject.activeInHierarchy) continue;
                var m = r.sharedMaterial; if (!m || !m.HasProperty("_MidColor") || !m.IsKeywordEnabled("_WATER_L10_ICE")) continue;
                var c = m.GetColor("_MidColor"); c.a = 1f; WaterMid = c; WaterRead = true;
                return;
            }
        }

        /// <summary>OzWadeRipples.LateUpdate, after it took the water's tints: level 10 with the switch on: the small ripples and the V wake
        /// TintToWater toward the water's mid colour, the foam collar half that; else nothing changes.</summary>
        public static void Tint(ref Color collar, ref Color rip, ref Color line)
        {
            if (!Active) return;
            float k = Mathf.Clamp01(TintToWater); if (k <= 0f) return;
            collar = Color.Lerp(collar, WaterMid, k * 0.5f); rip = Color.Lerp(rip, WaterMid, k); line = Color.Lerp(line, WaterMid, k);
        }

        /// <summary>OzWadeRipples.LateUpdate: the mesh's light at full night (level 10: NightLight; else the caller's own).</summary>
        public static float Night(float own) => Active ? NightLight : own;

        /// <summary>OzWadeRipples.LateUpdate: the opacity gain for this frame (level 10: AlphaGain; else 1).</summary>
        public static float Gain()
        {
            if (!Active) return 1f;
            GainFrames++;
            return Mathf.Clamp(AlphaGain, 0f, 3f);
        }
    }

    /// <summary>On level 10's ZGame object: keeps the shader global in step with the switch and the numbers (a compare per frame, no allocation).
    /// Leaving the level: the next scene's load (any scene, the menu too) sets Level10 again and writes the global (0 off level 10).</summary>
    public sealed class OzL10WadeWakeKeeper : MonoBehaviour
    {
        void Update() => OzL10WadeWake.Apply();
    }
}

                                                                                                                                    
                                                                                                                                           
                                                                                                                                           
                                                                                                                                        
                                                                                                                                            
                                                                                                                                        
                                                                            
                                                                                                                                        
                                                                                                           
                                                                                                                                 
using System.Collections.Generic;
using UnityEngine;

namespace OpenZ
{
    public sealed partial class ZodShotList
    {
        static ZodCineShotDef L10Cut(string name, float seconds, float cutAt, ZodCineSubject subject = ZodCineSubject.Free) => new ZodCineShotDef
        {
            name = name, subject = subject, seconds = seconds, fovA = 60f, fovB = 60f, floor = 1f,
            camA = new Vector3(110f, 30f, -60f), camB = new Vector3(100f, 30f, -120f), lookA = new Vector3(100f, 0f, -110f), lookB = new Vector3(90f, 0f, -170f),
            cutCue = float.IsNaN(cutAt) ? 0 : 1, cutOffset = float.IsNaN(cutAt) ? 0f : cutAt + ZodFlyover.CutLead,   // cue 1 starts at 0.00 s: the cut lands on the voice second cutAt
        };

        /// <summary>Level 10 red (BRIEFING_L10.md 2.3): cuts at the voice seconds of OzL10Briefing.RedShotEnds.</summary>
        public static ZodShotList L10 = new ZodShotList
        {
            level = "L10", open = OzL10Briefing.RedOpen, lastMin = OzL10Briefing.RedHandBack - 20.41f, maxTotal = 24f,
            shots = new[]
            {
                L10Cut("chase_north", 3.77f, float.NaN), L10Cut("chase_cans", 2.86f, 2.87f), L10Cut("pull_up", 3.18f, 5.73f), L10Cut("penguin_cam", 2.59f, 8.91f),
                L10Cut("rock_smash", 0.81f, 11.50f), L10Cut("crash_skid", 1.20f, 12.31f), L10Cut("slow_orbit", 6.90f, 13.51f),
                new ZodCineShotDef { name = "red_home", subject = ZodCineSubject.OwnBaseHome, seconds = 1.3f, yawA = 10f, pitchA = 38f, distA = 80f, fovA = 30f, aimUp = 3f, ease = ZodCineEase.InOut,
                    cutCue = 1, cutOffset = 20.41f + ZodFlyover.CutLead },
            }
        };

                                                                                                                                 
                                                                                                                                         
                                                                                                                                           
                                                                                                           
        public static ZodShotList B10 = new ZodShotList
        {
            level = "L10B", open = OzL10Briefing.BlueOpen, lastMin = 2.0f, maxTotal = 34f,
            shots = new[]
            {
                L10Cut("b10_frozen_dawn", 2.0f, float.NaN), L10Cut("b10_wall_rush", 2.0f, -8.80f), L10Cut("b10_whole_map", 2.02f, -6.80f),
                L10Cut("b10_the_fear", 24.98f, OzL10Briefing.ScreenOn),
                new ZodCineShotDef { name = "b10_blue_home", subject = ZodCineSubject.OwnBaseHome, seconds = 2.1f, yawA = 0f, pitchA = 44f, distA = 72f, fovA = 30f, aimUp = 3f, ease = ZodCineEase.InOut,
                    cutCue = 1, cutOffset = OzL10Briefing.ScreenOff + ZodFlyover.CutLead },
            }
        };

                                                                                                                                              
                                                                                                                                           
                                                                                                                                  
        public static ZodShotList B10W = new ZodShotList
        {
            level = "L10B", open = OzL10Briefing.BlueOpenP28, lastMin = 2.0f, maxTotal = 27f,
            shots = new[]
            {
                L10Cut("b10_frozen_dawn", 4.33f, float.NaN), L10Cut("b10_wall_rush", 2.71f, -0.70f), L10Cut("b10_whole_map", 2.71f, 2.01f), L10Cut("b10_the_fear", 3.54f, 4.72f),
                L10Cut("b10_forts_to_cross", 3.71f, 8.26f), L10Cut("b10_naughty_list", 1.18f, 11.97f),
                new ZodCineShotDef { name = "b10_blue_home", subject = ZodCineSubject.OwnBaseHome, seconds = 5.58f, yawA = 0f, pitchA = 44f, distA = 72f, fovA = 30f, aimUp = 3f, ease = ZodCineEase.InOut,
                    cutCue = 1, cutOffset = 13.15f + ZodFlyover.CutLead },
            }
        };

        /// <summary>For: level 10's red list while its briefing will play (null = the caller's own fall-through).</summary>
        static ZodShotList L10For(string level) => OzWinter.Is(level) && OzL10Briefing.On && ZodLibrary.Shared.Clip(OzL10Briefing.RedId) ? (OzL10Redo.On ? L10R : L10) : null;   // 1.6 kit l10_brief_redo: the redone list (OzL10Redo.cs)
        /// <summary>ForBlue: level 10's blue list while its blue scene will play (null = the caller's own fall-through).</summary>
        static ZodShotList B10For(string level) => OzL10Briefing.BlueReady(level) ? (OzL10BlueNuke.On ? B10N : OzL10Briefing.Polish28Blue ? B10W : B10) : null;   // 1.6 kit l10_brief_blue: B10N (OzL10BlueNuke.cs)
    }

    /// <summary>The blue list's drone paths (map 180 x 220 m: x 0..180 east, z 0..-220 south; our blue fort (113, -15) north, the red fort
    /// (58, -190) south, The Wall across the middle about z -109, the north lake (101, -61), the south lake (101, -171)).</summary>
    public static class OzL10Drone
    {
        public static bool On = true;
        static OzDroneKey K(float u, float px, float py, float pz, float lx, float ly, float lz, float fov = 58f, float roll = 0f) => new OzDroneKey(u, px, py, pz, lx, ly, lz, fov, roll);
        public static readonly Dictionary<string, OzDronePath> Paths = new Dictionary<string, OzDronePath>
        {
            // 1. under the jingle: low over the north lake ice, banking through the floes, up over the shore toward our fort and its lights
            ["b10_frozen_dawn"] = new OzDronePath(K(0f, 66f, 3f, -82f, 100f, 0f, -56f, 60f), K(0.35f, 88f, 2.6f, -66f, 120f, 1f, -42f, 60f), K(0.7f, 102f, 6f, -46f, 114f, 4f, -18f, 58f), K(1f, 107f, 13f, -34f, 113f, 6f, -12f, 56f)) { enterK = 0.6f, enterSeconds = 0.5f },
            // 2. hard cut on the scratch: a fast dive along The Wall east to west, 3 m over the rock blocks, banking
            ["b10_wall_rush"] = new OzDronePath(K(0f, 152f, 12f, -103f, 122f, 5f, -111f, 62f), K(0.45f, 128f, 9.5f, -106f, 96f, 5f, -111f, 62f), K(1f, 96f, 10f, -107f, 62f, 4f, -110f, 62f)),
                                                                                                                                        
            ["b10_whole_map"] = new OzDronePath(K(0f, 172f, 72f, -38f, 92f, 0f, -118f, 58f), K(0.5f, 142f, 62f, -70f, 70f, 0f, -140f, 58f), K(1f, 112f, 55f, -100f, 50f, 0f, -162f, 58f)),
                                                                                                                    
            ["b10_the_fear"] = new OzDronePath(K(0f, 142f, 5f, -150f, 100f, 1f, -180f, 62f), K(0.5f, 113f, 4.5f, -167f, 70f, 1f, -190f, 62f), K(1f, 86f, 6f, -178f, 58f, 3f, -192f, 60f)),
                                                                                                                                                  
            ["b10_forts_to_cross"] = new OzDronePath(K(0f, 100f, 18f, -150f, 58f, 4f, -190f, 52f), K(0.55f, 87f, 13f, -159f, 58f, 4f, -190f, 50f), K(0.63f, 81f, 11f, -163f, 58f, 4f, -190f, 44f), K(1f, 77f, 10f, -167f, 57f, 4f, -191f, 42f)),
            // 6. the sad pull (no words): a fast low pass through our own base yard
            ["b10_naughty_list"] = new OzDronePath(K(0f, 80f, 5f, -30f, 130f, 2f, -20f, 62f), K(0.5f, 100f, 4f, -24f, 150f, 2f, -14f, 62f), K(1f, 122f, 5f, -20f, 170f, 3f, -10f, 62f)),
                                                                                                                                               
                                                                                 
            ["b10_blue_home"] = new OzDronePath(K(0f, 20f, -46f, -40f, 4f, 0f, 14f, 58f), K(0.4f, 10f, -26f, -20f, 2f, 0f, 10f, 52f), K(1f, 0f, 0f, 0f, 0f, 0f, 0f, 32f)) { home = true, homeFrom = 0.45f, easeOut = 1f },
        };
        public static OzDronePath PathOf(string shot) => OzL10BlueNuke.PathOf(shot) ?? (On && shot != null && Paths.TryGetValue(shot, out var p) ? p : null);   // 1.6 kit l10_brief_blue: its six flights first
    }

    /// <summary>The red list's cameras, relative to the ship (a pure function of the voice clock).</summary>
    public static class OzL10Camera
    {
                                                                                                                                                     
        public static float ShipHalf = 6f;
        /// <summary>Tuning (Play): the hand-held amount of the chases (1 = as written), the camera's lag behind the ship (s).</summary>
        public static float Handheld = 1f, Lag = 0.12f;
        /// <summary>Round 4 switches / numbers: the rock smash from the pulled-back side camera (false = the round 3 chase lens); the slow orbit's
        /// start and end bearing round the wreck (deg, 0 = north, 90 = east).</summary>
        public static bool SmashSide = true;
        public static float OrbitFrom = 40f, OrbitTo = 78f;   // round 4 take 1: 85 put a south-rim rock over the left fifth of the last frame
        /// <summary>The red shot the flight flies now (set by ZodFlyover.L10Put only).</summary>
        public static string Now = "";

        static Vector3 Flat(Quaternion q) { var f = q * Vector3.forward; f.y = 0f; return f.sqrMagnitude > 1e-6f ? f.normalized : Vector3.forward; }

        /// <summary>A short jolt of the lens at second `at` (strength k), gone in about 0.5 s: (offset m, extra roll deg).</summary>
        static Vector3 Jolt(float t, float at, float k)
        {
            if (OzL10Briefing.Polish28)
            {                                                                                                                               
                float dd = t - at; if (dd < 0f || dd > 1.3f) return Vector3.zero;
                float env = Mathf.SmoothStep(0f, 1f, dd / 0.08f) * Mathf.Exp(-dd * 4f) * k;
                return new Vector3(Mathf.Sin(dd * 13f) * 0.28f * env, -Mathf.Sin(Mathf.Min(dd * 9f, Mathf.PI)) * 0.4f * env, Mathf.Sin(dd * 11f + 0.4f) * 2.2f * env);
            }
            float d = t - at; if (d < 0f || d > 0.6f) return Vector3.zero;
            float e = Mathf.Exp(-d * 7f) * k;
            return new Vector3(Mathf.Sin(d * 61f) * 0.35f * e, -Mathf.Abs(Mathf.Sin(d * 43f)) * 0.5f * e, Mathf.Sin(d * 37f + 1f) * 3f * e);
        }

        public static void Red(string shot, float t, float u, System.Func<Vector3, float> ground, Vector3 homePos, Quaternion homeRot, float homeFov,
                               out Vector3 P, out Quaternion R, out float F)
        {
            if (OzL10Redo.On && OzL10Redo.Camera(shot, t, ground, out P, out R, out F)) return;   // 1.6 kit l10_brief_redo: a baked shot of the redone film (slow_orbit and red_home fall through to today's code)
            bool p28 = OzL10Briefing.Polish28;
            Vector3 S, Sp; Quaternion Sq, Sqp;
            if (p28)
            {                                                                                                                                 
                // frame and the lens glides after it; the hand is a slow, small drift
                OzL10Briefing.ShuttlePoseSmooth(t, ground, OzL10Briefing.CamStep, out S, out Sq, out _);
                OzL10Briefing.ShuttlePoseSmooth(t - Lag, ground, OzL10Briefing.CamStep, out Sp, out Sqp, out _);
            }
            else
            {
                OzL10Briefing.ShuttlePose(t, ground, out S, out Sq, out _);
                OzL10Briefing.ShuttlePose(t - Lag, ground, out Sp, out Sqp, out _);
            }
            float L = Mathf.Max(2f, ShipHalf), hh = Handheld * (OzMotion.Reduced ? 0.25f : 1f);
            Vector3 fwd = Flat(Sqp), right = Vector3.Cross(Vector3.up, fwd);
            Vector3 hand = p28 ? new Vector3(Mathf.PerlinNoise(t * 0.7f, 0.3f) - 0.5f, Mathf.PerlinNoise(2.1f, t * 0.6f) - 0.5f, 0f) * 0.4f * hh
                               : new Vector3(Mathf.PerlinNoise(t * 1.7f, 0.3f) - 0.5f, Mathf.PerlinNoise(2.1f, t * 1.5f) - 0.5f, 0f) * 0.5f * hh;
            float rollExtra = (Mathf.PerlinNoise(t * (p28 ? 0.5f : 1.2f), 5.5f) - 0.5f) * (p28 ? 1.4f : 2.4f) * hh;
            float rollK = p28 ? 0.35f : 0.6f;
            Vector3 look; float roll = 0f;
            P = S; F = 60f;
            switch (shot)
            {
                case "rock_smash" when SmashSide:
                {                                                                                                                                   
                                                                                                                                                
                                                                           
                    var b = OzL10Briefing.BoulderAt; float g = ground != null ? ground(b) : 0f;
                    // (take 1 of round 4 at 17 m: the ship filled the frame and hid the boulder; now 24 m off, 4.5 m up, lens 42)
                    P = new Vector3(b.x - 23f, g + 4.5f, b.z + 7f) + new Vector3(hand.x, hand.y, 0f) * 0.4f;
                    look = Vector3.Lerp(new Vector3(b.x, g + 2f, b.z + 4f), S, 0.2f);
                    var j = Jolt(t, OzL10Briefing.Smash, 1.0f); P += Vector3.forward * j.x + Vector3.up * j.y; roll = j.z;
                    F = 42f;
                    break;
                }
                case "chase_north":
                case "chase_cans":
                case "rock_smash":
                {
                    bool cans = shot == "chase_cans", smash = shot == "rock_smash";
                    float back = L + (cans ? 7f : smash ? 8f : 9f), up = cans ? 1.8f : smash ? 2f : 2.5f;
                                                                                                                                        
                    if (p28) up = cans ? 3.4f : smash ? 3.8f : 4.6f;
                    P = Sp - fwd * back + Vector3.up * up + right * hand.x + Vector3.up * hand.y;
                    look = p28 ? S + Flat(Sq) * 14f + Vector3.up * 0.8f : S + Flat(Sq) * 10f + Vector3.up * 0.4f;
                    roll = Mathf.Clamp(Mathf.DeltaAngle(0f, Sqp.eulerAngles.z) * rollK, -25f, 25f);
                    F = cans || smash ? 64f : 62f;
                    var j = Jolt(t, OzL10Briefing.Jolt1, 0.5f) + Jolt(t, OzL10Briefing.Jolt2, 1f) + Jolt(t, OzL10Briefing.Smash, 1.2f);
                    P += right * j.x + Vector3.up * j.y; roll += j.z;
                    break;
                }
                case "pull_up":
                {
                    P = Sp - fwd * (L + 6f) + right * 3.5f + Vector3.up * (p28 ? 4.4f : 3.2f) + right * hand.x + Vector3.up * hand.y;
                    look = S + Flat(Sq) * 16f - Vector3.up * 1.2f;
                    roll = Mathf.Clamp(Mathf.DeltaAngle(0f, Sqp.eulerAngles.z) * (p28 ? 0.3f : 0.5f), -20f, 20f);
                    var j = Jolt(t, OzL10Briefing.Crest, 0.7f); P += right * j.x + Vector3.up * j.y; roll += j.z;
                    F = 60f;
                    break;
                }
                case "penguin_cam":
                {
                    var c = OzL10Briefing.PenguinCam; float g = ground != null ? ground(c) : 0f;
                    P = new Vector3(c.x, g + c.y, c.z) + new Vector3(hand.x, hand.y * 0.3f, 0f) * 0.3f;
                    Vector3 d = S - P, fl = new Vector3(d.x, 0f, d.z);
                    if (fl.sqrMagnitude < 1e-4f) fl = Vector3.forward;
                    // round 4: the lens looks NORTH over the colony (south of it) and pans after the ship only between -5 and +18 deg (east), so
                    // the penguins stay in the left half in profile while the ship screams across the top right; the tilt stays 7..20 deg up
                    float yaw = Mathf.Clamp(Mathf.Atan2(fl.x, fl.z) * Mathf.Rad2Deg, -5f, 18f);
                    float el = Mathf.Clamp(Mathf.Atan2(d.y, fl.magnitude) * Mathf.Rad2Deg, 7f, 20f);
                    look = P + Quaternion.Euler(-el, yaw, 0f) * Vector3.forward * 10f;
                    F = 55f;
                    break;
                }
                case "crash_skid":
                {   // round 4: from the NORTH-WEST of the stop, 4 m up (the old lens at z -214 stood in the south rim's rocks: a rock over the left
                    // third): the ship slams down and skids toward the lens, the red fort behind it on the right
                    var st = OzL10Briefing.StopAt; float g = ground != null ? ground(st) : 0f;
                    P = new Vector3(st.x - 7f, g + 4f, st.z + 10f) + new Vector3(hand.x, hand.y, 0f) * 0.5f;
                    look = S + Vector3.up * 1.2f;
                    var j = Jolt(t, OzL10Briefing.Touchdown, 1.3f); P += Vector3.right * j.x + Vector3.up * j.y; roll = j.z;
                    F = 46f;
                    break;
                }
                case "red_home":
                {
                    Red("slow_orbit", 20.41f, 1f, ground, homePos, homeRot, homeFov, out var oP, out var oR, out var oF);
                    float w = Mathf.SmoothStep(0f, 1f, u); w = w * w * (3f - 2f * w);
                    P = Vector3.Lerp(oP, homePos, w); R = Quaternion.Slerp(oR, homeRot, w); F = Mathf.Lerp(oF, homeFov, w);
                    return;
                }
                default:   // slow_orbit: THE ONE SLOW MOVE round the wreck, from close and low out and up a little, eased in and out
                {
                                                                                                                                             
                                                                                                                                             
                                                                                                                             
                    var stop = OzL10Briefing.StopAt; float g = ground != null ? ground(stop) : 0f;
                    var c = new Vector3(stop.x, g + 1.6f, stop.z);
                    float e = Mathf.SmoothStep(0f, 1f, u);
                    float a = Mathf.Lerp(OrbitFrom, OrbitTo, e) * Mathf.Deg2Rad, rad = Mathf.Lerp(Mathf.Max(L + 8f, 14f), 26f, e), hgt = Mathf.Lerp(3f, 7.5f, e);
                    P = c + new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)) * rad + Vector3.up * hgt;
                    look = c + Vector3.up * Mathf.Lerp(0.4f, 1.0f, e);
                    F = Mathf.Lerp(40f, 46f, e);
                    break;
                }
            }
            float floor = (ground != null ? ground(P) : 0f) + (shot == "penguin_cam" ? 0.4f : 1.2f);
            if (P.y < floor) P.y = floor;
            var dir = look - P; if (dir.sqrMagnitude < 1e-4f) dir = Vector3.forward;
            R = Quaternion.LookRotation(dir, Vector3.up) * Quaternion.Euler(0f, 0f, roll + rollExtra);
        }
    }

    public sealed partial class ZodFlyover
    {
        /// <summary>Play checks: frames flown by the level 10 lists.</summary>
        public static int L10Frames;

        /// <summary>CineApply: a shot of a level 10 list at `u` of its `dur` seconds (red: relative to the ship; blue: its drone path). False = not
        /// a level 10 shot: the next rule flies it.</summary>
        bool L10Put(string name, float u, float dur, bool homeShot)
        {
            if (!camT || (cineLevel != "L10" && cineLevel != "L10B")) return false;
            Vector3 P; Quaternion rot; float F; Vector3 focus;
            if (cineLevel == "L10B")
            {
                var p = OzL10Drone.PathOf(name); if (p == null) return false;
                Vector3 fwdH = homeRot * Vector3.forward, homeGround = homePos + fwdH * (fwdH.y < -0.05f ? (homePos.y - GroundAt(homePos)) / -fwdH.y : 80f);
                OzL18Drone.Pose(p, u, dur, homePos, homeRot, homeFov, homeGround, GroundAt, out P, out rot, out F, out var L, out _, out _);
                OzL10BlueNuke.YardHome(name, u, homePos, homeRot, homeFov, ref P, ref rot, ref F);   // 1.6 kit l10_brief_blue: its last flight eases into the start camera
                if ((p.home || OzL10BlueNuke.IsHome(name)) && homeShot && u >= 0.9999f) { P = homePos; rot = homeRot; F = homeFov; }
                focus = L;
            }
            else
            {
                float t = OzL10Briefing.RedClock(name, u * dur, dur); if (float.IsNaN(t)) return false;
                OzL10Camera.Now = name;
                OzL10Camera.Red(name, t, u, GroundAt, homePos, homeRot, homeFov, out P, out rot, out F);
                if (homeShot && u >= 0.9999f) { P = homePos; rot = homeRot; F = homeFov; }
                focus = P + rot * Vector3.forward * 30f;
            }
            camT.SetPositionAndRotation(P, rot);
            if (camC) camC.fieldOfView = F;
            if (rts) { rts.focus = new Vector3(focus.x, 0f, focus.z); rts.height = Mathf.Clamp(P.y, rts.minHeight, rts.maxHeight); }
            L10Frames++;
            return true;
        }
    }
}

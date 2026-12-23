                                                                                                                                      
                                                                                                                                     
                                                                                                                                     
                                                                                                                             
                                                                                                                                       
                                                                                
                                                                                                                                          
                                                                                                             
                                                                                                                                    
                                                                                                                               
                                                                                                                                 
using System.Collections.Generic;
using UnityEngine;

namespace OpenZ
{
    public static class OzL10Briefing
    {
        public const string PrefOn = "oz_l10_brief", PrefTag = "oz_l10_jingle_tag";
        /// <summary>The two level 10 briefings (PlayerPrefs oz_l10_brief, default on).</summary>
        public static bool On => PlayerPrefs.GetInt(PrefOn, 1) == 1;
                                                                                                                                              
        public static bool JingleTag = true;
        public static bool TagOn => JingleTag && PlayerPrefs.GetInt(PrefTag, 1) == 1;

        public const string RedId = "zod_brief_L10", ShuttleHost = "shuttle", BlueScene = "L10_start";
        public const string Cut = "OpenZ/L10Cut/";
        public const string RedClipRes = Cut + "Voice/scene_L10_red", BlueClipRes = Cut + "Voice/scene_L10_blue";
        public const string DeathCamRes = Cut + "Video/l10_deathcam";
        public const string JingleLoopRes = Cut + "Music/l10_jingle_loop", JingleScratchRes = Cut + "Music/l10_jingle_scratch", JingleTagRes = Cut + "Music/l10_jingle_tag";
        /// <summary>Optional clips of the three small sounds not made yet (BRIEFING_L10.md 7.3). Missing = the fallbacks named where they play.</summary>
        public const string HonkRes = Cut + "Sfx/l10_penguin_honk_", OrnamentRes = Cut + "Sfx/l10_ornament_jingle", SqueakRes = Cut + "Sfx/l10_dolly_squeak";

        static bool Level10 => ZGame.I && OzWinter.Is(ZGame.I.level);

        // ================================================================================================ RED: the line
        // <numbers: l10_cues.json (red), seconds on scene_L10_red.wav; change both or neither>
        public const float RedVoiceEnd = 20.41f, RedOpen = 0.90f, RedHandBack = 21.71f;
        public const float Jolt1 = 1.90f, Jolt2 = 4.89f, Intercept = 5.73f, CamEnd = 6.18f, WindowClose = 6.10f;
        public const float PullUp2 = 7.39f, Crest = 8.30f, PenguinShot = 8.91f, OverPenguins = 9.70f, Smash = 11.81f, Touchdown = 12.31f, Stop = 13.51f, LoneClink = 13.76f, RampOpen = 19.69f;
        public static readonly float[] CansPastLens = { 3.30f, 3.65f };
        /// <summary>The voice's lines (start, end pairs): the full-screen sounds duck under them.</summary>
        public static readonly float[] RedLines = { 0.00f, 2.52f, 2.87f, 5.58f, 6.53f, 7.87f, 14.21f, 16.69f, 17.59f, 20.41f };
        /// <summary>Who speaks in each cue (the window plate and the letterbox label).</summary>
        public static readonly string[] RedSpeakers = { "ALAN", "BRAD", "COMPUTER", "COMPUTER", "BRAD" };
        // </numbers>

        static ZodLine redLine; static bool redLineRedo;   // 1.6 kit l10_brief_redo: the line is built again when the redo switch changes
        /// <summary>ZodLibrary.Line: the level 10 red line (null for every other id, or with the switch off).</summary>
        public static ZodLine RedLineFor(string id)
        {
            if (id != RedId || !On) return null;
            bool redo = OzL10Redo.On; if (redLine != null && redLineRedo == redo) return redLine; redLineRedo = redo;   // 1.6 kit l10_brief_redo
            var words = new List<ZodWord>();
            void W(float lineStart, float lineEnd, params (string w, float t)[] ws)
            {
                for (int i = 0; i < ws.Length; i++)
                {
                    float s = lineStart + ws[i].t, e = i + 1 < ws.Length ? lineStart + ws[i + 1].t - 0.02f : lineEnd;
                    words.Add(new ZodWord { word = ws[i].w, start = s, end = Mathf.Max(s + 0.05f, e) });
                }
            }
            W(0.00f, 2.52f, ("slow", 0.00f), ("down", 0.30f), ("slow", 1.46f), ("down", 1.64f));
            W(2.87f, 5.58f, ("relax", 0.00f), ("i", 1.14f), ("got", 1.26f), ("everything", 1.42f), ("under", 1.76f), ("control", 2.02f));
            if (redo) W(OzL10Redo.PullStart, OzL10Redo.PullEnd, OzL10Redo.PullWords);                                                                          
            else W(6.53f, 7.87f, ("pull", 0.00f), ("up", 0.25f), ("pull", 0.86f), ("up", 1.10f));                                                                             
            W(14.21f, 16.69f, ("landing", 0.00f), ("sixty", 0.46f), ("percent", 1.00f), ("successful", 1.40f));
            W(17.59f, 20.41f, ("now", 0.00f), ("let's", 1.10f), ("kick", 1.58f), ("some", 1.80f), ("ice", 2.10f));
            redLine = new ZodLine
            {
                id = RedId, group = "briefing", trigger = "level_start", host = ShuttleHost, duration = RedVoiceEnd,
                text = "Slow down, slow down! Relax, I got everything under control. Pull up. Pull up. Landing sixty percent successful. Now... Let's kick some ice!",
                cues = new[]
                {
                    new ZodCue { text = "Slow down, slow down!", start = 0.00f, end = 2.52f },
                    new ZodCue { text = "Relax, I got everything under control.", start = 2.87f, end = 5.58f },
                    new ZodCue { text = redo ? "Pull up! Pull up!" : "Pull up. Pull up.", start = 6.53f, end = redo ? OzL10Redo.PullEnd : 7.87f },   // 1.6 kit l10_brief_redo
                    new ZodCue { text = "Landing sixty percent successful.", start = 14.21f, end = 16.69f },
                    new ZodCue { text = "Now... Let's kick some ice!", start = 17.59f, end = 20.41f },
                },
                words = words.ToArray()
            };
            return redLine;
        }

        /// <summary>ZodLibrary.Clip: the level 10 red line's clip (null for every other id, or with the switch off).</summary>
        public static AudioClip RedClipFor(string id)
        {
            if (id != RedId || !On) return null;
            AudioClip c = OzL10Redo.On ? Resources.Load<AudioClip>(OzL10Redo.ClipRes) : null;                                                                           
            if (!c) c = Resources.Load<AudioClip>(RedClipRes);
            if (c && c.loadState == AudioDataLoadState.Unloaded) c.LoadAudioData();
            return c;
        }

        /// <summary>The speaker of the red line at clip second t (the cue's, held to the next cue), null before the first word.</summary>
        public static string RedSpeakerAt(float t)
        {
            string who = null;
            for (int i = 0; i < RedSpeakers.Length; i++) if (t >= RedLines[i * 2] - 0.05f) who = RedSpeakers[i];
            return who;
        }

        // ================================================================================================ RED: the shot list's clock
        /// <summary>The red shots and the second on the voice clock where each one ENDS (the cuts are anchored on these: ZodShotList.L10).</summary>
        public static readonly string[] RedShots = { "chase_north", "chase_cans", "pull_up", "penguin_cam", "rock_smash", "crash_skid", "slow_orbit", "red_home" };
        public static readonly float[] RedShotEnds = { 2.87f, 5.73f, 8.91f, 11.50f, 12.31f, 13.51f, 20.41f, RedHandBack };

        /// <summary>The voice clock of a red shot at `into` of its `dur` seconds (the flight's own smoothed clock); NaN = not a red L10 shot.</summary>
        public static float RedClock(string shot, float into, float dur)
        {
            if (OzL10Redo.On) return OzL10Redo.Clock(shot, into, dur);   // 1.6 kit l10_brief_redo: the redone list's cuts
            int i = System.Array.IndexOf(RedShots, shot);
            if (i < 0) return float.NaN;
            return RedShotEnds[i] - Mathf.Max(0f, dur - into);
        }

        // ================================================================================================ RED: the shuttle's flight
        /// <summary>The route: voice second, x, height over the ground (m), z. Map spots of BRIEFING_L10.md 2.3 (entry north of the map, over the
        /// north lake, the dive at The Wall and the skim of its crest, over the middle colony, the south lake, the boulder, the skid west).</summary>
        public static readonly Vector4[] Route =
        {
            new Vector4(-0.90f, 128f, 18f,  52f), new Vector4(0.60f, 124f, 16f,  26f), new Vector4(1.90f, 116f, 15f,   4f), new Vector4(2.87f, 110f, 14f, -14f),
            new Vector4( 3.90f, 104f, 13f, -34f), new Vector4(4.89f, 103f, 12f, -54f), new Vector4(5.73f, 106f, 11f, -68f), new Vector4(6.53f, 109f,  9f, -80f),
            new Vector4( 7.30f, 111f, 7.5f, -92f), new Vector4(7.81f, 112f, 7.0f, -99f), new Vector4(8.30f, 113f, 9.0f, -108f), new Vector4(9.00f, 100f, 12.5f, -117f),
            new Vector4( 9.70f,  74f, 12f, -127f), new Vector4(10.40f, 80f, 10f, -150f), new Vector4(11.10f, 92f, 7f, -178f), new Vector4(11.50f, 98f, 5f, -194f),
            new Vector4(11.81f, 101f, 3.4f, -203.5f), new Vector4(12.05f, 99f, 4.8f, -205.5f), new Vector4(12.31f, 95f, 0f, -205f), new Vector4(12.90f, 88f, 0f, -205f),
            new Vector4(13.51f,  83f, 0f, -205f), new Vector4(30f, 83f, 0f, -205f),
        };
        /// <summary>The stage-only boulder the ship clips (BRIEFING_L10.md: (101, -205), scale 1.2 of the level's boulder) and the stop.</summary>
        public static Vector3 BoulderBase = new Vector3(101f, 0f, -205f), StopBase = new Vector3(83f, 0f, -205f);
        /// <summary>The whole crash (the run-in from the south lake, the boulder, the skid, the stop) moved this many m east along the strip: the
        /// fallback of BRIEFING_L10.md 2.4 when the red start camera sees the stop point (28 = stop at (111, -205), boulder near (129, -205)).</summary>
        public static float CrashShiftX = 28f;                                                                                                                     
        public static Vector3 BoulderAt => BoulderBase + Vector3.right * CrashShiftX;
        public static Vector3 StopAt => StopBase + Vector3.right * CrashShiftX;
        public static float BoulderScale = 1.7f;                                                                                         
                                                                                                
                                                                                                                                                    
                                                                                                                                             
                                                                                                                                           
        public static Vector3 PenguinCam = new Vector3(65.5f, 0.6f, -141f), Colony = new Vector3(65f, 0f, -135f);
        /// <summary>Round 4: the parked level units next to the crash (the red light tank at (116, -202)) are hidden while the stage plays,
        /// as the level's penguins are (m round the stop and the boulder); shown again at the hand-back, out of the start camera.</summary>
        public static float WreckClear = 9f;
                                                                                                                                                 
                                                                                                                                                          
        public static float WobbleDeg = 12f, WobbleHz = 1.3f, LurchDrop = 2f, LurchRoll = 30f, SlewDeg = 25f, LandSink = 0.45f, CrestLift = 0f, MaxBank = 28f;

                                                                                                                                               
                                                                                                                                              
                                                                                                                                              
                                                                                                                           
        public static bool Polish28 = true;
        /// <summary>Polish28: the ship's pose window (s per tap, 3 taps each side) and the cameras' follow window.</summary>
        public static float PoseStep = 0.045f, CamStep = 0.09f;

        static Vector3 RouteAt(float t, System.Func<Vector3, float> ground)
        {
            var p = RouteFlat(t);
            float g = 0f;
            if (ground != null)
            {
                float raw = ground(new Vector3(p.x, 0f, p.z));
                if (!Polish28) g = raw;
                else
                {   // the ground averaged along the route (+-0.36 s, gaussian); never more than 0.6 m under the real ground (a soft max), and on the
                    // real ground from just before the touchdown
                    float sum = 0f, ws = 0f;
                    for (int i = -4; i <= 4; i++) { var q = RouteFlat(t + i * 0.09f); float w = Mathf.Exp(-i * i / 8f); sum += w * ground(new Vector3(q.x, 0f, q.z)); ws += w; }
                    float sm = sum / ws, x = (raw - 0.6f - sm) / 0.5f;
                    float soft = sm + 0.5f * (x > 20f ? x : Mathf.Log(1f + Mathf.Exp(x)));
                    g = Mathf.Lerp(soft, raw, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(Touchdown - 0.45f, Touchdown - 0.05f, t)));
                }
            }
            return new Vector3(p.x, g + p.y, p.z);
        }

        /// <summary>The route without the ground: x, the height over the ground, z.</summary>
        static Vector3 RouteFlat(float t)
        {
            var k = Route; int n = k.Length;
            t = Mathf.Clamp(t, k[0].x, k[n - 1].x);
            int i = 0; while (i < n - 2 && t > k[i + 1].x) i++;
            Vector4 a = k[i], b = k[i + 1], a0 = k[Mathf.Max(0, i - 1)], b1 = k[Mathf.Min(n - 1, i + 2)];
            float du = Mathf.Max(1e-4f, b.x - a.x), s = (t - a.x) / du;
            Vector3 P(Vector4 v) => new Vector3(v.y, v.z, v.w);
            float da = Mathf.Max(1e-4f, b.x - a0.x), db = Mathf.Max(1e-4f, b1.x - a.x);
            Vector3 ma = (P(b) - P(a0)) / da * du, mb = (P(b1) - P(a)) / db * du;
            if (t >= Touchdown) { ma = mb = P(b) - P(a); }                                                // on the ground: no overshoot under the snow
            float s2 = s * s, s3 = s2 * s;
            Vector3 p = (2f * s3 - 3f * s2 + 1f) * P(a) + (s3 - 2f * s2 + s) * ma + (-2f * s3 + 3f * s2) * P(b) + (s3 - s2) * mb;
            if (t >= Stop) p = P(k[n - 2]);
            if (CrashShiftX != 0f) p.x += CrashShiftX * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(OverPenguins, 11.10f, t));
            float lift = p.y;
            if (t > 7.9f && t < 8.7f) lift += CrestLift * Mathf.Sin(Mathf.InverseLerp(7.9f, 8.7f, t) * Mathf.PI);
                                                                                 
            float lu = t - Jolt2; if (lu > 0f && lu < 1f) lift -= LurchDrop * (lu < 0.15f ? lu / 0.15f : Mathf.Exp(-(lu - 0.15f) * 4f));
            if (t >= Touchdown) lift -= LandSink * Mathf.Clamp01((t - Touchdown) / 0.08f);
            return new Vector3(p.x, lift, p.z);
        }

                                                                                                                                      
                                                                                                                              
        public static void ShuttlePose(float t, System.Func<Vector3, float> ground, out Vector3 pos, out Quaternion rot, out Vector3 vel)
        {
            if (OzL10Redo.On) { OzL10Redo.ShuttlePose(t, ground, out pos, out rot, out vel); return; }   // 1.6 kit l10_brief_redo: the baked flight
            if (Polish28) ShuttlePoseSmooth(t, ground, PoseStep, out pos, out rot, out vel);
            else ShuttlePoseRaw(t, ground, out pos, out rot, out vel);
        }

        /// <summary>The pose averaged over 7 taps `step` s apart (gaussian weights): position, velocity, and the rotation summed as quaternions
        /// on the shortest path (each tap flipped to the centre's hemisphere), normalised. A pure function of t (the camera and the stage agree).</summary>
        public static void ShuttlePoseSmooth(float t, System.Func<Vector3, float> ground, float step, out Vector3 pos, out Quaternion rot, out Vector3 vel)
        {
            ShuttlePoseRaw(t, ground, out var p0, out var q0, out var v0);
            Vector3 ps = p0, vs = v0; Vector4 qs = new Vector4(q0.x, q0.y, q0.z, q0.w); float ws = 1f;
            for (int i = 1; i <= 3; i++)
                for (int s = -1; s <= 1; s += 2)
                {
                    float tt = t + s * i * step;
                    if (t >= Stop && tt < Stop) tt = Stop;                                                      // standing: no blend back into the skid
                    ShuttlePoseRaw(tt, ground, out var p, out var q, out var v);
                    float w = Mathf.Exp(-i * i / 4.5f);
                    if (q.x * q0.x + q.y * q0.y + q.z * q0.z + q.w * q0.w < 0f) { q.x = -q.x; q.y = -q.y; q.z = -q.z; q.w = -q.w; }
                    ps += p * w; vs += v * w; qs += new Vector4(q.x, q.y, q.z, q.w) * w; ws += w;
                }
            pos = ps / ws; vel = vs / ws;
            qs.Normalize(); rot = qs.sqrMagnitude > 1e-8f ? new Quaternion(qs.x, qs.y, qs.z, qs.w) : q0;
        }

        static void ShuttlePoseRaw(float t, System.Func<Vector3, float> ground, out Vector3 pos, out Quaternion rot, out Vector3 vel)
        {
            const float h = 0.06f;
            float tf = Mathf.Min(t, Stop - 0.2f);                                                             // the heading of the last moving moment holds at the stop
            Vector3 p0 = RouteAt(tf - h, ground), p1 = RouteAt(tf + h, ground), p2 = RouteAt(tf + 2f * h, ground);
            pos = RouteAt(t, ground);
            vel = t >= Stop ? Vector3.zero : (p1 - p0) / (2f * h);
            Vector3 v1 = p1 - p0, v2 = p2 - p1; v1.y = 0f; v2.y = 0f;
            float yaw = v1.sqrMagnitude > 1e-6f ? Mathf.Atan2(v1.x, v1.z) * Mathf.Rad2Deg : 180f;
            float turn = v1.sqrMagnitude > 1e-6f && v2.sqrMagnitude > 1e-6f ? Vector3.SignedAngle(v1, v2, Vector3.up) / h : 0f;   // deg/s
            float flat = v1.magnitude / (2f * h);
            float bank = Mathf.Clamp(Mathf.Atan(flat * turn * Mathf.Deg2Rad / 9.81f) * Mathf.Rad2Deg * 0.6f, -MaxBank, MaxBank);
            float pitch = Mathf.Clamp(-Mathf.Atan2((p1.y - p0.y) / (2f * h), Mathf.Max(1f, flat)) * Mathf.Rad2Deg, -22f, 22f);
                                                                                                                                     
            float wob = t < Smash ? 1f : Mathf.Exp(-(t - Smash) * 3f);
            float roll = -bank + WobbleDeg * wob * Mathf.Sin(t * WobbleHz * Mathf.PI * 2f)
                       + (Polish28 ? 8f * wob * (Mathf.PerlinNoise(t * 0.55f, 3.7f) - 0.5f) : 3f * wob * Mathf.Sin(t * 7.3f + 1.1f));   // polish28: a slow smooth swerve, not a shiver
            if (Polish28) { yaw += 5f * wob * (Mathf.PerlinNoise(1.9f, t * 0.45f) - 0.5f); pitch += 4f * wob * (Mathf.PerlinNoise(t * 0.5f, 8.1f) - 0.5f); }
            float lu = t - Jolt2; if (lu > 0f && lu < 1.2f) roll += LurchRoll * (lu < 0.15f ? lu / 0.15f : Mathf.Exp(-(lu - 0.15f) * 3.2f));
            float sm = t - Smash; if (sm > 0f) yaw += SlewDeg * (sm < 0.2f ? sm / 0.2f : 1f) * (t < Stop ? 1f : 0.55f + 0.45f * Mathf.Exp(-(t - Stop) * 2f));
            if (sm > 0f && sm < 0.5f) pitch -= 10f * Mathf.Sin(sm / 0.5f * Mathf.PI);
            float td = t - Touchdown; if (td > 0f) { pitch = Mathf.Lerp(pitch, 0f, Mathf.Clamp01(td / 0.1f)); pitch += 6f * Mathf.Exp(-td * 5f) * Mathf.Sin(td * 14f); roll *= Mathf.Exp(-td * 4f); }
            float st = t - Stop; if (st > 0f) pitch += 4f * Mathf.Exp(-st * 3f) * Mathf.Sin(Mathf.Min(st, 1.2f) / 1.2f * Mathf.PI * 1.5f);
            rot = Quaternion.Euler(pitch, yaw, roll);
        }

                                                                                                                           
                                                                                          
                                                                                                                                
                                                                                                                                          
                                                                                                                                         
                                                                                                                                   
                                                                                                                                         
                                                                                                                      
                                                                                                                                
        public const float BlueOpen = 10.80f, BlueVoiceEnd = 19.62f, BlueTail = 2.70f;
        public const float MusicStart = -4.777f, ScreenOn = -4.78f, ScreenOff = 20.20f, DoorSlam = -0.70f, EzSkid = -0.25f, PullStart = 12.70f, PullStop = 15.294f, LikeIt = 17.24f, TagAt = 20.12f;
        public const float BeatSeconds = 0.453f, Gap = 0.80f;
        // </numbers>
        public const string PrefScreen = "oz_l10_blue_screen";
        /// <summary>The blue HQ scene full screen after the opening fly-by (default on; 0 = the corner window over the fly-over).</summary>
        public static bool ScreenMode = true;
        public static bool ScreenOnPref => ScreenMode && PlayerPrefs.GetInt(PrefScreen, 1) == 1;
                                                                                                                        
                                                                                                                                                
        public static bool BlueScreen(string level) => !Polish28Blue && ScreenOnPref && BlueReady(level);

                                                                                                                                                  
                                                                                                                                               
                                                                                                                                         
                                                                                                                                         
                                        
                                                                                                                                               
                                                                                                                  
                                                                                                                                          
                                                                                                                                             
                                                                                                                                          
                                                                                    
                                                                                                                       
        public static bool Polish28Blue = true;
        public const string BlueClipResP28 = Cut + "Voice/scene_L10_blue_p28";
                                                                                                                                
                                                                                               
        public static readonly float[] P28Cuts = { 1.95f, 0.46f, 5.12f, 0.41f, 13.60f, 1.42f };
        public const float BlueOpenP28 = 5.03f, BlueTailP28 = 1.40f;
        /// <summary>A second of the round 4 clip on the polish28 clip (a time inside a cut lands on the cut's start; times before 0 unchanged).</summary>
        public static float T28(float t)
        {
            if (!Polish28Blue) return t;
            float shift = 0f;
            for (int i = 0; i + 1 < P28Cuts.Length; i += 2)
            {
                float a = P28Cuts[i], d = P28Cuts[i + 1];
                if (t <= a) break;
                if (t < a + d) return a - shift;
                shift += d;
            }
            return t - shift;
        }
        public static float BlueOpenNow => Polish28Blue ? BlueOpenP28 : BlueOpen;
        static OzBlueScene blueScene;
        /// <summary>OzBlueScenes.Scene: the level 10 blue scene (null for every other id, or with the switch off).</summary>
        public static OzBlueScene BlueSceneFor(string id)
        {
            if (id != BlueScene || !On) return null;
            if (OzL10BlueNuke.On) return OzL10BlueNuke.Scene();                                                                                                                                           
            if (blueScene != null) return blueScene;
            var words = new List<OzBlueWord>();
            void W(string who, float lineStart, float lineEnd, params (string w, float t)[] ws)
            {
                for (int i = 0; i < ws.Length; i++)
                {
                    float s = T28(lineStart + ws[i].t), e = i + 1 < ws.Length ? T28(lineStart + ws[i + 1].t) - 0.02f : T28(lineEnd);   // polish28 blue: on the cut clip
                    words.Add(new OzBlueWord { w = ws[i].w, who = who, s = s, e = Mathf.Max(s + 0.05f, e) });
                }
            }
            const string EZ = OzBlueScenes.EvilZod, SK = OzBlueScenes.Sidekick;
            W(EZ, 0f, 2.017f, ("what", 0f), ("is", 0.40f), ("going", 0.64f), ("on", 1.02f), ("here", 1.32f));
            W(SK, 2.467f, 5.187f, ("just", 0f), ("spreading", 0.38f), ("a", 0.80f), ("little", 1.00f), ("christmas", 1.16f), ("cheer", 1.52f), ("sir", 2.18f));
            W(EZ, 5.587f, 12.644f, ("we're", 0f), ("spreading", 0.36f), ("fear", 0.66f), ("you", 1.42f), ("idiot", 1.48f), ("not", 2.30f), ("cheer", 2.44f), ("now", 3.54f), ("get", 3.66f), ("back", 3.90f),
                ("to", 4.20f), ("the", 4.36f), ("naughty", 4.50f), ("list", 4.72f), ("we've", 5.42f), ("got", 5.58f), ("forts", 5.68f), ("to", 6.08f), ("cross", 6.26f), ("off", 6.48f));
            W(EZ, 14.644f + Gap, 18.821f + Gap, ("leave", 0f), ("the", 0.44f), ("bomb", 0.68f), ("i", 1.80f), ("like", 1.92f), ("it", 2.28f), ("now", 3.14f), ("go", 3.26f));
            OzBlueBeat B(float t, string who, string beat, float a = 0f, float b = 0f, float hold = 0f, string word = null) => new OzBlueBeat { t = T28(t), who = who, beat = beat, a = a, b = b, hold = hold, word = word };
            var beats = new List<OzBlueBeat>
            {
                // the HQ before the slam: the tree close, the sidekick bobbing on the jingle, the bauble
                B(-5.03f, "set", "lights_chase"), B(-5.03f, "cam", "l10_tree"), B(-5.03f, "sk", "mood", word: "happy"), B(-5.03f, "sk", "look_away", hold: 1.6f),
                B(ScreenOn, "set", "l10_screen_on"), B(ScreenOn, "cam", "l10_tree"),                              // round 4: the cut from the fly-by to the HQ, full screen
                B(MusicStart, "set", "jingle_start"), B(MusicStart, "sk", "bounce", 4f), B(-4.6f, "cam", "push", 0.08f, 0f, 1.6f),
                B(-3.40f, "cam", "l10_two_tree"), B(-3.20f, "sk", "hang_bauble", 0.60f), B(-2.20f, "sk", "bounce", 3f), B(-1.80f, "sk", "look_away", hold: 1.0f),
                // the slam on beat 9: the doors bang open, the music stops dead, the scratch, the whip pan, EvilZod storms in
                B(DoorSlam, "set", "doors_slam"), B(DoorSlam, "cam", "ez_doors", 0.18f), B(DoorSlam, "ez", "storm_in", 1.55f), B(-0.62f, "sk", "startle"), B(-0.55f, "sk", "look_ez"),
                B(0.95f, "cam", "ez_med"), B(1.00f, "ez", "arms_wide"), B(1.32f, "cam", "kick", 0.6f), B(1.32f, "ez", "chest_up", 1f), B(2.15f, "ez", "stance_hips"),
                                                                  
                B(2.38f, "cam", "l10_two_tree"), B(2.40f, "sk", "mood", word: "happy"), B(2.40f, "ez", "look_sk"), B(3.55f, "sk", "present", hold: 1.1f), B(4.60f, "sk", "tilt", 1f, hold: 0.8f),
                                                                                                                                
                B(5.55f, "cam", "ez_close"), B(6.20f, "ez", "fist_up"), B(6.25f, "cam", "kick", 0.5f), B(6.30f, "sk", "mood", word: "scared"), B(6.40f, "sk", "shrink", hold: 1.6f),
                B(7.70f, "ez", "stance_hips"), B(7.85f, "ez", "head_shake"), B(9.05f, "cam", "two"), B(9.13f, "ez", "shoo"), B(9.60f, "sk", "mood", word: "sad"),
                B(11.20f, "ez", "stance_hips"), B(11.27f, "ez", "nod"), B(11.30f, "ez", "chest_up", 0.8f),
                // the sad pull, no words
                B(12.66f, "cam", "l10_two_tree"), B(PullStart, "sk", "pull_dolly", T28(PullStop) - T28(PullStart)), B(12.72f, "sk", "mood", word: "sad"),
                                                                                                               
                B(14.60f + Gap, "cam", "ez_med"), B(14.64f + Gap, "ez", "point_sk"), B(14.70f + Gap, "sk", "freeze"), B(14.75f + Gap, "sk", "mood", word: "scared"), B(15.80f + Gap, "ez", "stance_hips"),
                B(16.35f + Gap, "cam", "l10_ez_tree"), B(LikeIt, "ez", "admire", 1f), B(16.90f + Gap, "sk", "mood", word: "happy"), B(17.00f + Gap, "sk", "bounce", 2f),
                B(17.70f + Gap, "cam", "two"), B(17.78f + Gap, "ez", "shoo"), B(17.80f + Gap, "ez", "look_sk"), B(18.00f + Gap, "sk", "turn_go"), B(18.25f + Gap, "sk", "walk_off", 1.30f, 2.6f),
                B(TagAt, "set", "jingle_tag"), B(ScreenOff, "set", "l10_screen_off"),                              // round 4: back to the game's camera
            };
            beats.Sort((x, y) => x.t.CompareTo(y.t));
            blueScene = new OzBlueScene
            {
                id = BlueScene, voice = Polish28Blue ? BlueClipResP28 : BlueClipRes, length = T28(BlueVoiceEnd), preroll = BlueOpenNow, tail = Polish28Blue ? BlueTailP28 : BlueTail,
                lines = new[]
                {
                    new OzBlueLine { who = EZ, text = "WHAT IS GOING ON HERE?!", start = 0f, end = T28(2.017f) },
                    new OzBlueLine { who = SK, text = "Just spreading a little Christmas cheer, sir!", start = T28(2.467f), end = T28(5.187f) },
                    new OzBlueLine { who = EZ, text = "We're spreading fear, you idiot! Not cheer!", start = T28(5.587f), end = T28(8.30f) },
                    new OzBlueLine { who = EZ, text = "Now get back to the naughty list. We've got forts to cross off!", start = T28(9.127f), end = T28(12.644f) },
                    new OzBlueLine { who = EZ, text = "Leave the bomb. I like it. Now go!", start = T28(14.644f + Gap), end = T28(18.821f + Gap) },
                },
                words = words.ToArray(), beats = beats.ToArray()
            };
            return blueScene;
        }

        /// <summary>The blue scene of level 10 is the one to play (switch on, the scene and its clip there).</summary>
        public static bool BlueReady(string level) => OzWinter.Is(level) && On && OzBlueScenes.Shared.Ready(BlueScene, out _);
    }
}

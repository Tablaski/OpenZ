                                                                                                                                 
                                                                                                                                          
                                                                                                                                        
                                                                                                                                           
                                                                                                                          
                                                                                                                                   
                                                                                                                                       
                                                                                                                                          
                                                                                                                   
                                                                                                                                       
                                                                                                                             
                                                                                                                                           
                                                                                                                                         
                                                                                                                            
                                                                                                                              
                                                                                                                                       
                                                                                   
using System.Collections.Generic;
using UnityEngine;

namespace OpenZ
{
    public static class OzL10BlueNuke
    {
                                                                                                                                             
                                                     
        public static bool Switch = true;
        public static bool On => Switch && OzL10Briefing.Polish28Blue;

        public const string ClipRes = OzL10Briefing.Cut + "Voice/scene_L10_blue_nuke";
                                                                                                                                                  
        /// <summary>Where each line's clip starts, and the clip's end.</summary>
        public const float B1 = 0f, N1 = 1.88f, B2 = 3.39f, B3 = 5.99f, N2 = 13.67f, VoiceEnd = 15.72f;
        /// <summary>First / last audible sound (24 dB under the line's loudest 10 ms): the new lines, the long line's end, the sad pull.</summary>
        public const float N1Sound = 2.02f, N1SoundEnd = 3.21f, B3SoundEnd = 12.73f, PullStart = 12.83f, N2Sound = 13.83f, N2SoundEnd = 15.62f;
        /// <summary>The window opens this long before the first word (as the polish28 film); the window folds Tail s after the clip's end.</summary>
        public const float Open = 5.03f, Tail = 0.30f;
                                                                                                                                                           
        public const float CutWall = -0.70f, CutMap = 3.34f, CutFear = 5.94f, CutForts = 9.48f, CutHome = 12.78f;
        // </numbers>

        static OzBlueScene scene;
        /// <summary>The scene L10_start of the new film (OzL10Briefing.BlueSceneFor hands it out while the switch is on).</summary>
        public static OzBlueScene Scene()
        {
            if (scene != null) return scene;
            var words = new List<OzBlueWord>();
            void W(string who, float lineStart, float lineEnd, params (string w, float t)[] ws)
            {
                for (int i = 0; i < ws.Length; i++)
                {
                    float s = lineStart + ws[i].t, e = i + 1 < ws.Length ? lineStart + ws[i + 1].t - 0.02f : lineEnd;
                    words.Add(new OzBlueWord { w = ws[i].w, who = who, s = s, e = Mathf.Max(s + 0.05f, e) });
                }
            }
            const string EZ = OzBlueScenes.EvilZod, SK = OzBlueScenes.Sidekick;
            W(EZ, B1, 1.80f, ("what", 0f), ("is", 0.40f), ("going", 0.64f), ("on", 1.02f), ("here", 1.32f));
            W(EZ, N1, 3.30f, ("is", 0f), ("that", 0.28f), ("my", 0.56f), ("nuke", 0.82f));
            W(SK, B2, 5.94f, ("just", 0f), ("spreading", 0.38f), ("a", 0.80f), ("little", 1.00f), ("christmas", 1.16f), ("cheer", 1.52f), ("sir", 2.18f));
            W(EZ, B3, 12.83f, ("we're", 0f), ("spreading", 0.36f), ("fear", 0.66f), ("you", 1.42f), ("idiot", 1.48f), ("not", 2.30f), ("cheer", 2.44f), ("now", 3.54f), ("get", 3.66f), ("back", 3.90f),
                ("to", 4.20f), ("the", 4.36f), ("naughty", 4.50f), ("list", 4.72f), ("we've", 5.42f), ("got", 5.58f), ("forts", 5.68f), ("to", 6.08f), ("cross", 6.26f), ("off", 6.48f));
            W(EZ, N2, VoiceEnd, ("leave", 0f), ("the", 0.38f), ("nuke", 0.60f), ("now", 1.34f), ("go", 1.46f));
            OzBlueBeat B(float t, string who, string beat, float a = 0f, float b = 0f, float hold = 0f, string word = null) => new OzBlueBeat { t = t, who = who, beat = beat, a = a, b = b, hold = hold, word = word };
            var beats = new List<OzBlueBeat>
            {
                // the HQ before the slam: as the polish28 film, beat for beat (the tree close, BS-01 bobbing on the jingle, the bauble)
                B(-5.03f, "set", "lights_chase"), B(-5.03f, "cam", "l10_tree"), B(-5.03f, "sk", "mood", word: "happy"), B(-5.03f, "sk", "look_away", hold: 1.6f),
                B(OzL10Briefing.ScreenOn, "set", "l10_screen_on"), B(OzL10Briefing.ScreenOn, "cam", "l10_tree"),
                B(OzL10Briefing.MusicStart, "set", "jingle_start"), B(OzL10Briefing.MusicStart, "sk", "bounce", 4f), B(-4.6f, "cam", "push", 0.08f, 0f, 1.6f),
                B(-3.40f, "cam", "l10_two_tree"), B(-3.20f, "sk", "hang_bauble", 0.60f), B(-2.20f, "sk", "bounce", 3f), B(-1.80f, "sk", "look_away", hold: 1.0f),
                // the slam: the doors bang open, the music stops dead, the scratch, the whip pan, EvilZod storms in (as before)
                B(OzL10Briefing.DoorSlam, "set", "doors_slam"), B(OzL10Briefing.DoorSlam, "cam", "ez_doors", 0.18f), B(OzL10Briefing.DoorSlam, "ez", "storm_in", 1.55f), B(-0.62f, "sk", "startle"), B(-0.55f, "sk", "look_ez"),
                                                                                                                                              
                                                                                                                                            
                B(0.95f, "cam", "l10_ez_tree"), B(1.00f, "ez", "arms_wide"), B(1.32f, "cam", "kick", 0.6f), B(1.32f, "ez", "chest_up", 1f),
                B(1.72f, "ez", "nuke_take", 50f), B(N1 + 0.82f, "cam", "kick", 0.5f),
                                                                  
                B(B2 - 0.09f, "cam", "l10_two_tree"), B(B2 - 0.07f, "sk", "mood", word: "happy"), B(B2 - 0.07f, "ez", "nuke_back"), B(B2 - 0.05f, "ez", "look_sk"), B(B2 - 0.03f, "ez", "stance_hips"),
                B(B2 + 1.083f, "sk", "present", hold: 1.1f), B(B2 + 2.133f, "sk", "tilt", 1f, hold: 0.8f),
                                                                                                                                                             
                B(B3 - 0.037f, "cam", "ez_close"), B(B3 + 0.613f, "ez", "fist_up"), B(B3 + 0.663f, "cam", "kick", 0.5f), B(B3 + 0.713f, "sk", "mood", word: "scared"), B(B3 + 0.813f, "sk", "shrink", hold: 1.6f),
                B(B3 + 2.113f, "ez", "stance_hips"), B(B3 + 2.263f, "ez", "head_shake"), B(B3 + 3.463f, "cam", "l10_two"), B(B3 + 3.543f, "ez", "shoo"), B(B3 + 4.013f, "sk", "mood", word: "sad"),
                B(B3 + 5.613f, "ez", "stance_hips"), B(B3 + 5.683f, "ez", "nod"), B(B3 + 5.713f, "ez", "chest_up", 0.8f),
                                                                                                                                                   
                                                                                                                           
                                                                         
                B(PullStart - 0.04f, "cam", "l10_two_tree"), B(PullStart, "sk", "pull_dolly", N2Sound - PullStart), B(PullStart + 0.02f, "sk", "mood", word: "sad"),
                                                                                                                                            
                                                                                                               
                B(N2Sound - 0.06f, "cam", "l10_two"), B(N2Sound - 0.02f, "ez", "point_sk"), B(N2Sound + 0.10f, "sk", "freeze"), B(N2Sound + 0.15f, "sk", "mood", word: "scared"),
                B(N2 + 1.05f, "sk", "mood", word: "happy"),
                B(N2 + 1.32f, "ez", "shoo"), B(N2 + 1.34f, "ez", "look_sk"), B(N2 + 1.53f, "sk", "turn_go"), B(N2 + 1.75f, "sk", "walk_off", 1.30f, 2.6f),
                B(N2SoundEnd + 0.18f, "set", "jingle_tag"),
            };
            beats.Sort((x, y) => x.t.CompareTo(y.t));
            scene = new OzBlueScene
            {
                id = OzL10Briefing.BlueScene, voice = ClipRes, length = VoiceEnd, preroll = Open, tail = Tail,
                lines = new[]
                {
                    new OzBlueLine { who = EZ, text = "WHAT IS GOING ON HERE?!", start = B1, end = 1.80f },
                    new OzBlueLine { who = EZ, text = "Is that my nuke?!", start = 1.93f, end = 3.30f },
                    new OzBlueLine { who = SK, text = "Just spreading a little Christmas cheer, sir!", start = B2, end = 5.94f },
                    new OzBlueLine { who = EZ, text = "We're spreading fear, you idiot! Not cheer!", start = B3, end = B3 + 2.713f },
                    new OzBlueLine { who = EZ, text = "Now get back to the naughty list. We've got forts to cross off!", start = B3 + 3.54f, end = 12.83f },
                    new OzBlueLine { who = EZ, text = "Leave the nuke! Now go!", start = N2 + 0.05f, end = VoiceEnd },
                },
                words = words.ToArray(), beats = beats.ToArray()
            };
            return scene;
        }

        // ================================================================================================ the fly-by
        static OzDroneKey K(float u, float px, float py, float pz, float lx, float ly, float lz, float fov = 58f, float roll = 0f) => new OzDroneKey(u, px, py, pz, lx, ly, lz, fov, roll);
                                                                                                                                                
                                                                                                                                             
                                                                                                   
        public static readonly Dictionary<string, OzDronePath> Paths = new Dictionary<string, OzDronePath>
        {
            // 1. under the jingle: low over the north lake ice, up over the shore toward our fort; it ends 6 m west of the fort's wall, 14 m up
            ["b10n_frozen_dawn"] = new OzDronePath(K(0f, 66f, 3f, -82f, 100f, 0f, -56f, 60f), K(0.35f, 88f, 2.6f, -66f, 120f, 1f, -42f, 60f), K(0.7f, 102f, 6f, -46f, 114f, 4f, -18f, 58f), K(1f, 106f, 14f, -35f, 113f, 6f, -12f, 56f)) { enterK = 0.6f, enterSeconds = 0.5f },
            // 2. hard cut on the scratch, both of his lines: the dive along The Wall east to west, 74 m at 18 m/s, 4.5 m over the rocks (was 2.4 m)
            ["b10n_wall_rush"] = new OzDronePath(K(0f, 160f, 15f, -100f, 128f, 5f, -110f, 62f), K(0.36f, 133f, 12f, -104.5f, 100f, 5f, -111f, 62f), K(0.7f, 108f, 11.5f, -106f, 74f, 5f, -111f, 62f), K(1f, 86f, 12.5f, -105f, 52f, 4f, -110f, 62f)),
                                                                                                                              
            ["b10n_whole_map"] = new OzDronePath(K(0f, 172f, 72f, -38f, 92f, 0f, -118f, 58f), K(0.5f, 142f, 62f, -70f, 70f, 0f, -140f, 58f), K(1f, 112f, 55f, -100f, 50f, 0f, -162f, 58f)),
                                                                                                                                                                                
                                                                                                                                                             
                                                                                                                                                     
                                                                                                                                                                                       
            ["b10n_the_fear"] = new OzDronePath(K(0f, 146f, 7.5f, -166f, 104f, 1f, -188f, 62f), K(0.5f, 117f, 7f, -177f, 72f, 1f, -193f, 62f), K(1f, 92f, 10f, -184f, 58f, 3.5f, -193f, 60f)),
                                                                                                                                                                  
                                                                                                                                                           
                                                                                                                                                     
                                                                                                                                                                      
                                                                                                        
            ["b10n_forts_to_cross"] = new OzDronePath(K(0f, 103f, 23f, -147f, 58f, 4f, -190f, 52f), K(0.58f, 91f, 19.5f, -155.5f, 58f, 4f, -190f, 50f), K(0.68f, 86.5f, 18f, -158.5f, 58f, 4f, -190f, 43f), K(1f, 83f, 16.5f, -161.5f, 57f, 4f, -191f, 40f)),
                                                                                                                                                      
                                                                                                                   
            ["b10n_yard_home"] = new OzDronePath(K(0f, 102f, 13f, -57f, 121f, 4f, -36f, 58f), K(0.5f, 107f, 13.5f, -54f, 122f, 4f, -34f, 58f), K(1f, 112f, 14f, -52f, 122f, 4f, -30f, 58f)),
        };
        public static OzDronePath PathOf(string shot) => On && shot != null && Paths.TryGetValue(shot, out var p) ? p : null;

        /// <summary>The last flight ends in the game's start camera: from this share of the shot its place, turn and lens ease into that camera
        /// (smoothstep: no step in the speed at either end).</summary>
        public static float YardBlendFrom = 0f;
                                                                                                                                               
                                                                                                                                                 
                                                                                                                                            
                                                                                                                                           
                                                                                                                                                  
                                                                                                                                                                  
        public static bool HomeWhoosh = true;
        public static bool IsHome(string shot) => shot == "b10n_yard_home";
        /// <summary>ZodFlyover.L10Put, after the drone's pose: the last flight blended into the start camera (every other shot: nothing).</summary>
        public static void YardHome(string shot, float u, Vector3 homePos, Quaternion homeRot, float homeFov, ref Vector3 P, ref Quaternion rot, ref float F)
        {
            if (!IsHome(shot)) return;
            float w = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(YardBlendFrom, 1f, u));
            P = Vector3.Lerp(P, homePos, w); rot = Quaternion.Slerp(rot, homeRot, w); F = Mathf.Lerp(F, homeFov, w);
        }
    }

    public sealed partial class ZodShotList
    {
                                                                                                                                                  
                                                                                       
        public static ZodShotList B10N = new ZodShotList
        {
            level = "L10B", open = OzL10BlueNuke.Open, lastMin = 2.0f, maxTotal = 24f,
            shots = new[]
            {
                L10Cut("b10n_frozen_dawn", 4.33f, float.NaN), L10Cut("b10n_wall_rush", 4.04f, OzL10BlueNuke.CutWall), L10Cut("b10n_whole_map", 2.60f, OzL10BlueNuke.CutMap),
                L10Cut("b10n_the_fear", 3.54f, OzL10BlueNuke.CutFear), L10Cut("b10n_forts_to_cross", 3.30f, OzL10BlueNuke.CutForts),
                new ZodCineShotDef { name = "b10n_yard_home", subject = ZodCineSubject.OwnBaseHome, seconds = 3.24f, yawA = 0f, pitchA = 44f, distA = 72f, fovA = 30f, aimUp = 3f, ease = ZodCineEase.InOut,
                    whoosh = OzL10BlueNuke.HomeWhoosh, cutCue = 1, cutOffset = OzL10BlueNuke.CutHome + ZodFlyover.CutLead },    // round 3: the wind swell into the hand-back crane, as level 18's
            }
        };
    }
}

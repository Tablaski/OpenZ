using System.Collections.Generic;
using OpenZ.Sim;
using UnityEngine;

namespace OpenZ
{
                 
                                                                                                                                         
                                                                                                                                                      
                                                                                                                              
                                         
                                                                                                                                             
                                                                                                                                             
                                                                                                                                           
                                                                                                                                            
                                                                                                                                           
                                                                                                                                      
                                                                                                                              
                                                                                                                                            
                                                                                                                                          
                                                                                                                                            
                                                               
                                                                                                                                     
                                                                                                                                              
                                                                                                                                      
                                                                                                                                             
                                                                                                                                         
                                                                                                                                             
                                                                                                          
                                                                                                                                            
                                                                                                                                          
                                                                                             
                                                                                                                                        
                                                                                 
                                                                                           
                  
    public static class OzPlayBlue
    {
        public const string Pref = "oz_play_blue";
        public const string Label = "PLAY AS BLUE", Experimental = "EXPERIMENTAL";
        public const string TipTitle = "PLAY AS BLUE · KEY ";
        /// <summary>The tooltip's words (EXPERIMENTAL in the bar's amber, OzUi.Amber).</summary>
        public const string TipBody = "<color=#F2B84B>EXPERIMENTAL.</color> You command the blue fort,\nthe CPU commands red, on the same map:\nthe camera starts over the blue fort.\nRed's story scenes are off;\nits victories enter the high scores.";
        /// <summary>The SHUTTLE block's lock words of the first PLAY AS BLUE (not used since 1.2 item 111: the box works for blue too).</summary>
        public const string ShuttleLockedRow = "NOT AS BLUE", ShuttleLockedHint = "RED SIDE ONLY";
                                                                                                                                      
                                 
        public const string Unranked = "PLAY AS BLUE · NOT IN THE TABLE";
        public const string MenuScene = "MainMenu";

        /// <summary>The battlefield screen's box (saved at once; OFF when nothing is saved yet).</summary>
        public static bool Box
        {
            get => PlayerPrefs.GetInt(Pref, 0) == 1;
            set { PlayerPrefs.SetInt(Pref, value ? 1 : 0); PlayerPrefs.Save(); }
        }
        /// <summary>The box is offered (not in 'Zod exact': there the human is red, as in Z).</summary>
        public static bool Offered(bool zodExact) => !zodExact;
        public static bool Offered() => Offered(PlayerPrefs.GetInt("oz_zod_exact", 0) == 1);
        /// <summary>The box is on and offered: what the battlefield screen shows and what DEPLOY arms.</summary>
#if UNITY_EDITOR
                                                                                              
        public static bool? PreviewSide;
        public static bool BoxOn => PreviewSide ?? (Box && Offered());
#else
        public static bool BoxOn => Box && Offered();
#endif

        /// <summary>The level now loading or running is played as blue (armed by DEPLOY, cleared by the main menu).</summary>
        public static bool Active { get; private set; }
        /// <summary>The level DEPLOY armed (log and checks).</summary>
        public static string ActiveLevel { get; private set; } = "";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetSession() { Active = false; ActiveLevel = ""; }

                                                                                                                                              
                                                                                                                                        
                                                                                                                                                       
        public static void Arm(string level, bool byPlayer)
        {
            Active = byPlayer && BoxOn; ActiveLevel = Active ? level : "";
            Debug.Log($"[OpenZ Menu] side for {level}: {(Active ? "BLUE (PLAY AS BLUE, experimental): the CPU commands red" : "RED (the CPU commands blue)")} ({Pref} {(Box ? 1 : 0)}{(Offered() ? "" : ", not offered in 'Zod exact'")}{(byPlayer || !BoxOn ? "" : "; not the player's own DEPLOY (a proof or a test): red")})");
        }

                                                                                                                                           
        public static void ProofArm(string level) { Active = true; ActiveLevel = level; }

        /// <summary>The main menu when it loads (and ZGame for a bot match): no level is blue any more.</summary>
        public static void Disarm(string why)
        {
            if (Active) Debug.Log($"[OpenZ] PLAY AS BLUE ends ({why})");
            Active = false; ActiveLevel = "";
        }

        /// <summary>ZodBriefing.Install: no Commander Zod cameo in a blue level (the menu keeps its greeting and quips).</summary>
        public static bool NoStoryIn(string sceneName) => Active && sceneName != MenuScene;

        /// <summary>ZGame.Awake, before the world is built: the sides of this match. Box off (or a bot match): nothing changes (the scene's
        /// red human and blue CPU, Z's sides). Box on: the human blue, the CPU red; the level component places the camera.</summary>
        public static OzSideSetup Sides(ZGame g, bool demo)
        {
            if (!Active || !g) return OzSides.For(false, demo);
            if (demo) { Disarm("a bot match: both sides CPU"); return OzSides.For(false, true); }
            var s = OzSides.For(true, false);
            g.player = s.Human; g.blueBot = s.BlueBot; g.redBot = s.RedBot;
            if (!g.GetComponent<OzPlayBlueLevel>()) g.gameObject.AddComponent<OzPlayBlueLevel>();
            Debug.Log($"[OpenZ] PLAY AS BLUE (experimental) on {g.level}: you command {s.Human} from the blue fort, the CPU commands {s.Cpu}; "
                      + "Commander Zod's briefing, flyover and end scenes off, the SHUTTLE box's ship by the blue fort (DV144), the team colour option not used, its victories enter the high scores tagged EVILZOD");
            return s;
        }

                                                                                                                                    
                                                                                                                                          
        public static string CardWords(string headline) => BoxOn ? OzSides.FlipColourWords(headline) : TeamColors.Words(headline);
        /// <summary>The card's fort glyph: the enemy's fort in its colour (red while the box is on; the colour option does not apply then).</summary>
        public static Color CardEnemyMark => BoxOn ? (Color)OzUi.RedHi : OzUi.Mark(Team.Blue);
        /// <summary>The card's small line while the box is on: EXPERIMENTAL (amber) and the level's flag count.</summary>
        public static string CardSub(int flags) => "<color=" + OzUi.Hex(OzUi.Amber) + ">" + Experimental + "</color>" + (flags > 0 ? " · " + flags + " FLAGS" : " · CAPTURE THE FLAGS");
        /// <summary>The SHUTTLE block is never locked by the side (1.2 item 111, DV144: the box works for blue too; HARD still locks it).</summary>
        public static bool LocksShuttle(string level) => false;

        // ---------------------------------------------------------------- the level start rules (UI/OzShuttleStart.cs hooks)
        /// <summary>ZWorld.ShuttleOn: the box's answer for either side (OzSides.StartShuttle; DV144 puts a blue player's ship by the blue fort).</summary>
        public static bool ShuttleRule(string level, bool rule) => OzSides.StartShuttle(level, Active, rule);
        /// <summary>ZWorld.L17StartShuttle: the box's answer for either side (OzSides.FortShuttle; the red fort's spot stays red's).</summary>
        public static bool FortShuttleRule(bool rule) => OzSides.FortShuttle(Active, rule);

                                                                                                                                      
        public static string CheatColumn(Team t)
        {
            var g = ZGame.I; Team human = g ? g.player : Team.Red;
            return TeamColors.Name(t) + " · " + (g && g.blueBot && g.redBot ? "CPU" : t == human ? "PLAYER" : "CPU");
        }
    }

                 
                                                                                                                                           
                                                                                                                                              
                                                    
                  
    [DefaultExecutionOrder(-55)]
    public sealed class OzPlayBlueLevel : MonoBehaviour
    {
        public static OzPlayBlueLevel I { get; private set; }
        /// <summary>The scene's start focus (made for the red fort), the blue one, and the forts' middles (world metres).</summary>
        public Vector3 SceneFocus, StartFocus, RedFort, HumanFort;
        public bool Placed;

        void Awake() { I = this; }
        void OnDestroy() { if (I == this) I = null; }

        void Start()
        {
            var g = ZGame.I; var rts = FindFirstObjectByType<RtsCamera>();
            if (!g || g.World == null || !rts) { Debug.LogWarning("[OpenZ] PLAY AS BLUE: no game or camera: the camera stays where the scene put it"); return; }
            if (!FortMiddle(g, Team.Red, out RedFort) || !FortMiddle(g, g.player, out HumanFort)) { Debug.LogWarning("[OpenZ] PLAY AS BLUE: a fort is missing: the camera stays where the scene put it"); return; }
            PlaceHome(g,rts);
            Debug.Log($"[OpenZ] PLAY AS BLUE: the camera starts over the {g.player} fort: focus {StartFocus.x:0.0} / {StartFocus.z:0.0} (the scene's {SceneFocus.x:0.0} / {SceneFocus.z:0.0} for the red fort; "
                      + $"forts red {RedFort.x:0.0} / {RedFort.z:0.0}, {g.player} {HumanFort.x:0.0} / {HumanFort.z:0.0}), height {rts.height:0} m");
        }

        /// <summary>The middle of a team's fort (every fort part; world metres, y 0).</summary>
        internal void PlaceHome(ZGame g, RtsCamera rts)
        {
            SceneFocus = rts.focus;
            OzSides.StartFocus(SceneFocus.x, SceneFocus.z, RedFort.x, RedFort.z, HumanFort.x, HumanFort.z, out double x, out double z);
                                                                                
            // usual translation leaves the entire first wave below the screen.
            // Keep north up, with the fort and both rows of troops in one view.
            if (g.player == Team.Blue && (OzVolcanic.IsCaldera(g.level) ||
                (g.level == OzVolcanic.Level && !OzCaldera.UseOriginal)))
                z = HumanFort.z - 12.75;
            rts.focus = new Vector3((float)x, 0f, (float)z);
            rts.Place();
            StartFocus = rts.focus; Placed = true;
        }

        static bool FortMiddle(ZGame g, Team t, out Vector3 at)
        {
            double sx = 0, sy = 0; int n = 0;
            foreach (var o in g.World.Objects) if (o.IsFort && o.Owner == t) { sx += o.CenterX; sy += o.CenterY; n++; }
            at = n > 0 ? ZGame.PxToWorld(sx / n, sy / n) : default;
            return n > 0;
        }

        /// <summary>Play check: one line (the sides, the CPUs, the camera, the cameo, the shuttles).</summary>
        public static string Status()
        {
            var g = ZGame.I; var W = g ? g.World : null;
            if (!g || W == null) return "no level";
            var bots = new List<string>(); foreach (var b in W.Bots) bots.Add(b.Team + " " + b.Difficulty);
            var rts = FindFirstObjectByType<RtsCamera>();
            return $"PLAY AS BLUE {(OzPlayBlue.Active ? "on" : "off")} ({OzPlayBlue.ActiveLevel}): human {g.player}, CPU [{string.Join(", ", bots)}], blueBot {g.blueBot}, redBot {g.redBot}; "
                   + $"camera {(I && I.Placed ? $"placed over the {g.player} fort at {I.StartFocus.x:0.0} / {I.StartFocus.z:0.0}" : "the scene's")}, now {(rts ? rts.focus.x.ToString("0.0") + " / " + rts.focus.z.ToString("0.0") : "none")}; "
                   + $"Zod cameo {(ZodBriefing.I ? "PRESENT" : "none")}; team colours swapped {TeamColors.Swap}; words flip {TeamColors.WordsFlip}; "
                   + $"shuttle rule {ZWorld.ShuttleOn}, the player's start ship {(W.PlayableShuttle != null ? "#" + W.PlayableShuttle.Id + " " + W.PlayableShuttle.Owner : "none")}, by the blue fort {(W.BlueStartShuttle != null ? "PRESENT" : "none")}, "
                   + $"level 17 red fort shuttle {(W.L17FortShuttle != null ? "PRESENT" : "none")}, car-park ships {(W.L17CarParkShuttle != null ? 1 : 0) + (W.L17BlueCarParkShuttle != null ? 1 : 0)}";
        }
    }
}

using System.Text.RegularExpressions;
using OpenZ.Sim;

namespace OpenZ
{
                                                                                                                                        
    public struct OzSideSetup
    {
        /// <summary>The human's team (Neutral in a bot match: nobody plays).</summary>
        public Team Human;
        /// <summary>The CPU's team against the human (Neutral in a bot match: both are CPUs).</summary>
        public Team Cpu;
        /// <summary>ZGame.blueBot / ZGame.redBot: the teams a ZBot drives.</summary>
        public bool BlueBot, RedBot;
        /// <summary>The experimental PLAY AS BLUE mode is in force for this match.</summary>
        public bool PlayBlue;
        /// <summary>Both teams CPU (the bot match).</summary>
        public bool Demo;
        public override string ToString() => Demo ? "bot match (red and blue CPU)" : $"human {Human}, CPU {Cpu}{(PlayBlue ? " (PLAY AS BLUE)" : "")}";
    }

                 
                                                                                                                                                
                                                                                                                                            
                  
                                                                                                                                          
                                                                                                                                         
                                                                                                                                         
                                                                            
                                                                                                                                          
                                                                                                                                                 
                                                                              
                                                                                                                                          
                                                                
                                                                                                                                      
                                                                                                                                              
                           
                  
    public static class OzSides
    {
                                                                                                                                
                                                                                                   
        public static OzSideSetup For(bool playBlue, bool demo)
        {
            if (demo) return new OzSideSetup { Human = Team.Neutral, Cpu = Team.Neutral, BlueBot = true, RedBot = true, PlayBlue = false, Demo = true };
            return playBlue
                ? new OzSideSetup { Human = Team.Blue, Cpu = Team.Red, BlueBot = false, RedBot = true, PlayBlue = true }
                : new OzSideSetup { Human = Team.Red, Cpu = Team.Blue, BlueBot = true, RedBot = false, PlayBlue = false };
        }

        /// <summary>The other team (Neutral stays Neutral).</summary>
        public static Team EnemyOf(Team t) => t == Team.Red ? Team.Blue : t == Team.Blue ? Team.Red : Team.Neutral;

                                                                                                                                                    
        public static ZBotDifficulty BotDifficulty(Team bot, OzSideSetup s, ZBotDifficulty chosen) => s.Demo ? ZBotDifficulty.Normal : bot != s.Human ? chosen : ZBotDifficulty.Normal;

                                                                                                                                                            
        public static Team TechBonusTeam(OzSideSetup s) => s.Demo ? Team.Neutral : s.Human;

                                                                                                                              
        public static string Outcome(Team winner, Team human) => winner == Team.Neutral ? "draw" : winner == human ? "victory" : "defeat";

                                                                                                                                             
                                                                                                                                                
                                                                                                                                      
        public static bool StartShuttle(string level, bool playBlue, bool rule) => rule;

        /// <summary>ZWorld.L17StartShuttle at the start: the SHUTTLE box's answer on level 17, for both sides (1.2 item 111, DV144): the red
        /// fort's spot stays red's (Sim/ZWorld.L17Shuttles.cs), a blue human's ship stands by the blue fort (Sim/ZWorld.SideShuttles.cs).
        /// Level 17's two EMPTY car-park shuttles are not the box's and stand there on every side.</summary>
        public static bool FortShuttle(bool playBlue, bool rule) => rule;

        /// <summary>The camera's start focus over the human's fort: the scene's own start focus is made for the red fort (sceneX, sceneZ, world
        /// metres) and the red fort's middle is (redX, redZ); the same offset from the human's fort middle (fortX, fortZ) gives the same
        /// picture of that fort (the camera is not turned, the map not mirrored).</summary>
        public static void StartFocus(double sceneX, double sceneZ, double redX, double redZ, double fortX, double fortZ, out double x, out double z)
        {
            x = fortX + (sceneX - redX);
            z = fortZ + (sceneZ - redZ);
        }

        static readonly Regex ColourWord = new Regex(@"\b(red|blue)(s?)\b", RegexOptions.IgnoreCase);

                                                                                                                                                                   
        public static string FlipColourWords(string s) => string.IsNullOrEmpty(s) ? s : ColourWord.Replace(s, m =>
        {
            string w = m.Groups[1].Value, o = w.ToLowerInvariant() == "red" ? "blue" : "red";
            o = w == w.ToUpperInvariant() ? o.ToUpperInvariant() : char.IsUpper(w[0]) ? char.ToUpperInvariant(o[0]) + o.Substring(1) : o;
            return o + m.Groups[2].Value;
        });
    }
}

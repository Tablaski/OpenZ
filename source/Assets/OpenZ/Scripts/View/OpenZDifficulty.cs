using OpenZ.Sim;
using UnityEngine;

namespace OpenZ
{
                                                                                                                               
                                                                                                                                       
                                                                                                                            
                                                                                                                                                  
    public enum GameDifficulty { Hard = 0, Easy = 1, Medium = 2, Mayhem = 3, Ai2026 = 4 }                                                                                                                            

                 
                                                                                                                                 
                                                                                       
                                                                                                                       
                                                                                        
                                                                                                              
                                                                                                                                              
                                                                                         
                                                                                        
                                                                                                                                            
                                                                                                                                          
                                                                                                                                                         
                                                                                                                                                           
                                                                                                                                                      
                                                                                                                                                            
                  
                                                                                                                                                     
                                                                                                                                                      
                                                                                                                                                                  
    public static class OzAi2026
    {
        public static readonly bool Offered = false;
    }

    public static class OpenZDifficulty
    {
        public const string Key = "oz_difficulty";

        public static GameDifficulty Level
        {
            get { int v = PlayerPrefs.GetInt(Key, (int)GameDifficulty.Medium); /* menu_exe_v1: MEDIUM is the default */ return v == 1 ? GameDifficulty.Easy : v == 2 ? GameDifficulty.Medium : GameDifficulty.Hard; }
            set { if (value == GameDifficulty.Mayhem || value == GameDifficulty.Ai2026) { Choice = value; return; } PlayerPrefs.SetInt(Key, (int)value); PlayerPrefs.SetInt(MayhemKey, 0); PlayerPrefs.SetInt(Ai2026Key, 0); PlayerPrefs.Save(); ApplyLive(value, value); }                                                                                                                                                                                                           
        }

                                                                                                                                             
                                                                                                                                       
                                                                                                                                                   
        public const string MayhemKey = "oz_mayhem";
        /// <summary>The player chose MAYHEM (Level HARD and oz_mayhem 1).</summary>
        public static bool MayhemChosen => Level == GameDifficulty.Hard && PlayerPrefs.GetInt(MayhemKey, 0) == 1;
                                                                                                                                                      
                                                                                                                                       
        public const string Ai2026Key = "oz_ai2026";
                                                                                       
        public static bool Ai2026Chosen => OzAi2026.Offered && Level == GameDifficulty.Medium && PlayerPrefs.GetInt(Ai2026Key, 0) == 1;                                                                    
                                                                                                                                     
                                                                                                                              
        public static GameDifficulty Choice
        {
            get => MayhemChosen ? GameDifficulty.Mayhem : Ai2026Chosen ? GameDifficulty.Ai2026 : Level;                                                             
            set
            {
                if (value == GameDifficulty.Ai2026 && !OzAi2026.Offered) value = GameDifficulty.Medium;   // 1.6 kit l10_owner28b 5c: hidden = MEDIUM
                var r = Rules(value);
                PlayerPrefs.SetInt(Key, (int)r); PlayerPrefs.SetInt(MayhemKey, value == GameDifficulty.Mayhem ? 1 : 0); PlayerPrefs.SetInt(Ai2026Key, value == GameDifficulty.Ai2026 ? 1 : 0); PlayerPrefs.Save();                                                     
                ApplyLive(r, value);
            }
        }
                                                                                                           
        public static GameDifficulty Rules(GameDifficulty d) => d == GameDifficulty.Mayhem ? GameDifficulty.Hard : d == GameDifficulty.Ai2026 ? GameDifficulty.Medium : d;                                                     

                                                                                           
        public static ZBotDifficulty Bot(GameDifficulty d) => d == GameDifficulty.Easy ? ZBotDifficulty.Easy : d == GameDifficulty.Ai2026 ? ZBotDifficulty.Bot2026 : ZBotDifficulty.Normal;   // 1.6 kit ai16_2026: the new computer player
        /// <summary>Kept for older callers: the CPU handicap of the stored difficulty.</summary>
        public static ZBotDifficulty Current => Bot(Level);

                                                                                               
        public static int TechBonus(GameDifficulty d) => d == GameDifficulty.Easy ? 5 : d == GameDifficulty.Medium || d == GameDifficulty.Ai2026 ? 2 : 0;                                          

                                                                                                                                 
                                                                                                                                     
                                                                                                                                   
        public const string HeadStartPref = "oz_headstart";
        public static bool HeadStartToggle { get => PlayerPrefs.GetInt(HeadStartPref, 0) == 1; set { PlayerPrefs.SetInt(HeadStartPref, value ? 1 : 0); PlayerPrefs.Save(); } }
        public static bool HeadStart(GameDifficulty d, bool toggle) => toggle;
                                                                                                                                                          
                                                                                                                                                       
                                                                       
        public static bool HeadStartFor(GameDifficulty choice) => choice != GameDifficulty.Mayhem && HeadStartToggle;
        public static int HeadStartCount(string level) => level == "L01" ? ZGame.HeadStartL01Types.Length : level == OzCity.Finale || OzDesert.IsNew(level) ? ZGame.HeadStartL16Types.Length : level == "L02" ? ZGame.HeadStartTypes.Length : level == "L17" ? ZGame.EasyL17Types.Length : level == "L16" ? ZGame.HeadStartL16Types.Length : OzVolcanic.Is(level) ? ZGame.HeadStartL07Types.Length : OzCity.IsBridgeGame(level) ? ZGame.HeadStartL18Types.Length : 0;
        // bundle_missed_4 (6): the L17 head start parks EMPTY like the map's other L17 start vehicles (DV32), crewed only with DV32 off
        public static string HeadStartHint(string level) => level == "L01" ? "+2 JEEPS, CREWED, AT YOUR FORT" : level == "L02" ? "+2 LIGHT TANKS · 2 JEEPS · 1 MECH, CREWED, AT YOUR FORT" : level == "L17" ? (ZGame.ParkedStartOn("L17") ? "+1 MLRS · 1 HEAVY TANK PARKED EMPTY AT YOUR FORT" : "+1 MLRS · 1 HEAVY TANK, CREWED, AT YOUR FORT") : level == "L16" || level == OzCity.Finale || OzDesert.IsNew(level) || OzVolcanic.Is(level) ? "+2 JEEPS · 1 LIGHT TANK, CREWED, AT YOUR FORT" : OzCity.IsBridgeGame(level) ? "+2 JEEPS · 1 LIGHT TANK, CREWED, AT YOUR FORT" : "";

        public static string Label(GameDifficulty d) => d == GameDifficulty.Easy ? "EASY" : d == GameDifficulty.Medium ? "MEDIUM" : d == GameDifficulty.Mayhem ? "MAYHEM" : d == GameDifficulty.Ai2026 ? "2026 AI" : "HARD";                                                                                             

        /// <summary>One-line explanation for the level select / options.</summary>
        public static string Hint(GameDifficulty d) => d == GameDifficulty.Easy
            ? "EVERY UNIT UNLOCKED · GENTLE CPU"
            : d == GameDifficulty.Medium ? "FACTORIES 2 TECH LEVELS UP · ZOD CPU" : d == GameDifficulty.Ai2026 ? "FACTORIES 2 TECH LEVELS UP · A CPU THAT PICKS ITS FIGHTS" : d == GameDifficulty.Mayhem ? "HARD + FOG OF WAR · FORT MISSILE CANNONS · ENEMY BUILDS 10 % FASTER" : "Z'S BUILD LISTS · FORT MISSILE CANNONS";                                                                                          

        public static GameDifficulty Next(GameDifficulty d) => d == GameDifficulty.Easy ? GameDifficulty.Medium : d == GameDifficulty.Medium ? (OzAi2026.Offered ? GameDifficulty.Ai2026 : GameDifficulty.Hard) /* 1.6 kit l10_owner28b 5c */ : d == GameDifficulty.Ai2026 ? GameDifficulty.Hard : d == GameDifficulty.Hard ? GameDifficulty.Mayhem : GameDifficulty.Easy;                                                                              

        static void ApplyLive(GameDifficulty d, GameDifficulty choice)
        {
            var g = ZGame.I;
            if (g == null || g.World == null) return;
            if (choice != GameDifficulty.Ai2026) g.ai2026 = false;                                                                                                                                                                         
            d = Rules(d); g.gameDifficulty = d; g.difficulty = g.IsAi2026 ? ZBotDifficulty.Bot2026 : Bot(d);                                                                                                               
            foreach (var b in g.World.Bots) b.Difficulty = g.BotDifficulty(b.Team);
            g.ApplyTechBonus();
        }
    }
}

using UnityEngine;

namespace OpenZ
{
                 
                                                                                                                                   
                                                                                                     
                                                                                                                                             
                                                                                                                                      
                                                                                                                
                                                                                                            
                                                                                            
                                                                                                                                       
                                                                                                                                          
                                                                                                                             
                                                                           
                                                                                                                          
                                                                                                                                           
                                                                                                                                             
                                                                                                                                          
                                                                                                                
                                                                                                                                   
                                                                              
                                                                                                                             
                                                                                                                             
                                                                                           
                  
    public static class OzShuttleStart
    {
        public const string Pref = "oz_start_shuttle";
        /// <summary>The one level with a shuttle of its own.</summary>
        public const string Level = "L16";
        /// <summary>K444: the second level with the box (its shuttle parks by the red fort; Sim/ZWorld.L17Shuttles.cs).</summary>
        public const string Level17 = "L17";
                                                                                                                                                                                 
        public const string Level18 = "L18";
        /// <summary>Campaign levels with a shuttle option.</summary>
        public static bool SidePad(string level) => level == "L01" || level == "L04" ||
            level == "L08" || level == "L12" || level == "L13" || level == "L19";
        public static bool BoxLevel(string level) => SidePad(level) || level == Level || level == Level17 || level == Level18 || level == Level10;   // 1.6 kit l10_start_shuttle: level 10 too   // 1.5 DV200 (kit level18_rules): level 18 too
        public const string Label = "SHUTTLE";
                                                                                                                                                           
        public const string RowText = "+1 SHUTTLE", HintOn = "PARKED BY YOUR FORT", HintOff = "NO SHUTTLE";
                                                                                                                                            
        public const string HintOffL17 = "NONE BY YOUR FORT";
        public static string HintOffFor(string level) => level == Level17 ? HintOffL17 : HintOff;
        public const string LockedRow = "NOT ON HARD"; public static readonly string LockedHint = OzAi2026.Offered ? "EASY · MEDIUM · 2026 AI" : "EASY · MEDIUM ONLY";                                                                                                                         
                                                                                                                                     
        public const string LockedRowMayhem = "NOT ON MAYHEM";
        public static string LockedRowFor(GameDifficulty choice) => choice == GameDifficulty.Mayhem ? LockedRowMayhem : LockedRow;
        public const string TipTitle = "SHUTTLE · KEY ";
        public static readonly string TipBody = "Your shuttle waits by your fort.\nOrder one squad into it, then right-click a place:\nit flies there and lands.\n" + (OzAi2026.Offered ? "Available on Easy, Medium and 2026 AI." : "Available on Easy and Medium.") + "\nHARD, MAYHEM or OFF: none by your fort.";   // 1.6 kit l10_owner28b 5c

        /// <summary>The box (saved at once; ON when nothing is saved yet).</summary>
        public static bool On
        {
            get => PlayerPrefs.GetInt(Pref, 1) == 1;
            set { PlayerPrefs.SetInt(Pref, value ? 1 : 0); PlayerPrefs.Save(); }
        }

        /// <summary>The box is shown for this level and difficulty (zodExact: the 'Zod exact' rules, no playable shuttle).</summary>
        public static bool Offered(string level, GameDifficulty d, bool zodExact) => BoxLevel(level) && OpenZDifficulty.Rules(d) != GameDifficulty.Hard && !zodExact;   // K444: levels 16 and 17
        public static bool Offered(string level, GameDifficulty d) => Offered(level, d, PlayerPrefs.GetInt("oz_zod_exact", 0) == 1);

        /// <summary>The deploy bar has the SHUTTLE slot for this level (levels 16 and 17, not 'Zod exact'): offered on EASY / MEDIUM, locked
        /// on HARD. Without it (level 2) the bar shows DIFFICULTY and HEAD START only.</summary>
        public static bool HasSlot(string level, bool zodExact) => BoxLevel(level) && !zodExact;
        public static bool HasSlot(string level) => HasSlot(level, PlayerPrefs.GetInt("oz_zod_exact", 0) == 1);

        /// <summary>ZWorld.ShuttleOn for a level start, the box given: level 16 = the box on EASY / MEDIUM, off on HARD; any other level: on.</summary>
        public static bool Rule(string level, GameDifficulty d, bool box) => level != Level || (OpenZDifficulty.Rules(d) != GameDifficulty.Hard && box);

                                                                                                                             
        public static bool RuleAtStart(string level, GameDifficulty d)
        {
            bool box = On, on = OzPlayBlue.ShuttleRule(level, Rule(level, d, box));                       // 1.2 item 111 DV144: the box's answer for either side (View/OzPlayBlue.cs, View/OzSides.cs)
            if (level == Level)
                Debug.Log($"[OpenZ] shuttle at the start of {level} ({Name(d)}): " + (d == GameDifficulty.Hard ? "HARD, no shuttle (the box is not offered)" : box ? (OzPlayBlue.Active ? "PLAY AS BLUE, the box is ON: the shuttle stands by the blue fort (the red fort's pocket stays empty)" : "the box is ON: the shuttle stands by your fort") : "the box is OFF: no shuttle")
                          + $" ({Pref} {(box ? 1 : 0)}; the testing panel drops shuttles as before)");
            return on;
        }

        /// <summary>K444 (DV134): ZWorld.L17StartShuttle for a level start, the box given: level 17 on EASY / MEDIUM with the box on (its
        /// shuttle parks by the red fort); else false. Level 17's EMPTY car-park shuttle is not the box's: it stands there on every difficulty.</summary>
        public static bool L17Start(string level, GameDifficulty d, bool box) => level == Level17 && OpenZDifficulty.Rules(d) != GameDifficulty.Hard && box;

                                                                                                                                 
        public static bool L17StartAtStart(string level, GameDifficulty d)
        {
            bool box = On, on = OzPlayBlue.FortShuttleRule(L17Start(level, d, box));                     // 1.2 item 111 DV144: the box's answer for either side (a blue player's ship by the blue fort)
            if (level == Level17)
                Debug.Log($"[OpenZ] shuttle at the start of {level} ({Name(d)}): " + (d == GameDifficulty.Hard ? "HARD, none by the fort (the box is not offered)" : box ? (OzPlayBlue.Active ? "PLAY AS BLUE, the box is ON: the shuttle stands by the blue fort" : "the box is ON: the shuttle stands by your fort") : "the box is OFF: none by your fort")
                          + $"; the two empty shuttles wait in the car park (red side and blue side) on every difficulty ({Pref} {(box ? 1 : 0)})");
            return on;
        }

        /// <summary>1.5 DV200 (kit level18_rules): ZWorld.L18StartShuttle for a level start, the box given: level 18 on EASY / MEDIUM with the box on
        /// (the player's ship parks by his fort, red or blue); else false. The same rule as level 17's fort ship.</summary>
        public static bool L18Start(string level, GameDifficulty d, bool box) => level == Level18 && OpenZDifficulty.Rules(d) != GameDifficulty.Hard && box;

                                                                                                                                            
        public static bool L18StartAtStart(string level, GameDifficulty d)
        {
            bool box = On, on = OzPlayBlue.FortShuttleRule(L18Start(level, d, box));
            if (level == Level18)
                Debug.Log($"[OpenZ] shuttle at the start of {level} ({Name(d)}): " + (OpenZDifficulty.Rules(d) == GameDifficulty.Hard ? Name(d) + ", none by the fort (the box is not offered)" : box ? (OzPlayBlue.Active ? "PLAY AS BLUE, the box is ON: the shuttle stands by the blue fort" : "the box is ON: the shuttle stands by your fort") : "the box is OFF: no shuttle")
                          + $" ({Pref} {(box ? 1 : 0)})");
            return on;
        }

                                                                                                                                               
                                                                                                                                             
        public const string Level10 = "L10";
        public static bool L10Start(string level, GameDifficulty d, bool box) => level == Level10 && OpenZDifficulty.Rules(d) != GameDifficulty.Hard && box;
        public static bool L10StartAtStart(string level, GameDifficulty d)
        {
            bool box = On, on = OzPlayBlue.FortShuttleRule(L10Start(level, d, box));
            if (level == Level10) Debug.Log($"[OpenZ] shuttle at the start of {level} ({Name(d)}): " + (OpenZDifficulty.Rules(d) == GameDifficulty.Hard ? "none by the fort (the box is not offered)" : box ? "the box is ON: the shuttle stands by your fort (after the intro, if it plays)" : "the box is OFF: no shuttle") + $" ({Pref} {(box ? 1 : 0)})");
            return on;
        }

        /// <summary>K347: the OPTIONS row SHUTTLE is not built any more (main menu and pause menu); the switch is this box.</summary>
        public static bool InOptions => false;

        static string Name(GameDifficulty d) => d == GameDifficulty.Easy ? "EASY" : d == GameDifficulty.Medium ? "MEDIUM" : d == GameDifficulty.Ai2026 ? "2026 AI" : d == GameDifficulty.Mayhem ? "MAYHEM" : "HARD";
    }
}

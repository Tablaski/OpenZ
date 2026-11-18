using UnityEngine;

namespace OpenZ
{
    /// <summary>
    /// The SHUTTLE box of the battlefield screen (rule DV118; K347). It took the place of the OPTIONS row SHUTTLE: the level's own
    /// parked shuttle is an extra chosen when a level starts, like the extra vehicles of HEAD START.
    ///  * Offered for levels 16 and 17 (K444), on EASY and MEDIUM (and only while the shuttle rule is on, not in 'Zod exact'). Both have the
    ///    SHUTTLE slot in the deploy bar's row (<see cref="HasSlot"/>); on HARD the slot stays, locked (<see cref="LockedRow"/>), and
    ///    the level starts without the box's shuttle; level 2 has no slot and no shuttle of its own, as before.
    ///  * ON by default, saved at once in <see cref="Pref"/> and remembered like HEAD START (oz_headstart).
    ///  * Read when a level starts (ZGame -> ZWorld.ShuttleOn = <see cref="RuleAtStart"/>):
    ///      level 16, EASY / MEDIUM, the box ON   the player's shuttle stands by his fort (red: Alan and Brad's ship in the red fort's
    ///                                            pocket; blue, 1.2 item 111 DV144: a ship by the blue fort, Sim/ZWorld.SideShuttles.cs);
    ///      level 16, EASY / MEDIUM, the box OFF  no shuttle on the level (not the playable one, not the parked decoration);
    ///      level 16, HARD                        no shuttle on the level;
    ///      every other level                     the rule switch stays on, as before (nothing of the box is read there).
    ///  * K444 (rule DV134): level 17 "Car Park" reads the same box (the same default and saved setting): on EASY / MEDIUM with the box ON
    ///    the player's shuttle parks by his fort (ZWorld.L17StartShuttle = <see cref="L17StartAtStart"/>; red: by the red fort, blue: by the
    ///    blue fort, DV144); the rule switch above stays on there on every difficulty, and level 17's two EMPTY car-park shuttles (one on
    ///    each side) stand there whatever the box says (Sim/ZWorld.L17Shuttles.cs, Sim/ZWorld.SideShuttles.cs).
    ///  * The testing panel (P) drops shuttles (crewed and empty) on every level and every difficulty, the box on or off: it never
    ///    reads the box (ZWorld.SpawnShuttle only asks for the shuttle rule).
    ///  * The old OPTIONS key oz_shuttle is not read any more, so a switch turned off there before never turns this box off.
    /// The battlefield screen draws the box as the third block of its deploy bar (UI/OpenZMainMenu.ShuttleStart.cs, the bar:
    /// UI/OpenZMainMenu.DeployBar.cs); this class holds its state, its words and the rule.
    /// </summary>
    public static class OzShuttleStart
    {
        public const string Pref = "oz_start_shuttle";
        /// <summary>The one level with a shuttle of its own.</summary>
        public const string Level = "L16";
        /// <summary>K444: the second level with the box (its shuttle parks by the red fort; Sim/ZWorld.L17Shuttles.cs).</summary>
        public const string Level17 = "L17";
        /// <summary>1.5 DV200 (kit level18_rules): the third level with the box, level 18 "Bridge Game" (its ship parks by the player's fort: Sim/ZWorld.L18Rules.cs).</summary>
        public const string Level18 = "L18";
        /// <summary>The levels with the box: 16 and 17.</summary>
        public static bool BoxLevel(string level) => level == Level || level == Level17 || level == Level18 || level == Level10;   // 1.6 kit l10_start_shuttle: level 10 too   // 1.5 DV200 (kit level18_rules): level 18 too
        public const string Label = "SHUTTLE";
        /// <summary>The switch row's words, the hint under it (on / off; the switch itself says ON / OFF), the locked slot on HARD, the tooltip.</summary>
        public const string RowText = "+1 SHUTTLE", HintOn = "PARKED BY YOUR FORT", HintOff = "NO SHUTTLE";
        /// <summary>K444: the hint with the box off on level 17, whose EMPTY car-park shuttle stands there whatever the box says.</summary>
        public const string HintOffL17 = "NONE BY YOUR FORT";
        public static string HintOffFor(string level) => level == Level17 ? HintOffL17 : HintOff;
        public const string LockedRow = "NOT ON HARD"; public static readonly string LockedHint = OzAi2026.Offered ? "EASY · MEDIUM · 2026 AI" : "EASY · MEDIUM ONLY";   // 1.6 kit l10_owner28b 5c: hidden = the words of 1.5   // 1.6 kit ai16_2026: 2026 AI has the box too (MEDIUM's rules)
        /// <summary>1.4 MAYHEM: the locked slot's words when MAYHEM is chosen (MAYHEM plays HARD's rules: no shuttle box).</summary>
        public const string LockedRowMayhem = "NOT ON MAYHEM";
        public static string LockedRowFor(GameDifficulty choice) => choice == GameDifficulty.Mayhem ? LockedRowMayhem : LockedRow;
        public const string TipTitle = "SHUTTLE · KEY ";
        public static readonly string TipBody = "Your shuttle waits by your fort.\nOrder one squad into it, then right-click a place:\nit flies there and lands.\n" + (OzAi2026.Offered ? "LEVELS 10, 16, 17, 18: EASY, MEDIUM, 2026 AI." : "LEVELS 10, 16, 17 AND 18 on EASY and MEDIUM.") + "\nHARD, MAYHEM or OFF: none by your fort.";   // 1.6 kit l10_owner28b 5c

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

        /// <summary>ZGame at the level start: <see cref="Rule"/> with the saved box, and one log line on level 16.</summary>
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

        /// <summary>ZGame at the level start: <see cref="L17Start"/> with the saved box, and one log line on level 17.</summary>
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

        /// <summary>1.5 DV200: ZGame at the level start: <see cref="L18Start"/> with the saved box, and one log line on level 18.</summary>
        public static bool L18StartAtStart(string level, GameDifficulty d)
        {
            bool box = On, on = OzPlayBlue.FortShuttleRule(L18Start(level, d, box));
            if (level == Level18)
                Debug.Log($"[OpenZ] shuttle at the start of {level} ({Name(d)}): " + (OpenZDifficulty.Rules(d) == GameDifficulty.Hard ? Name(d) + ", none by the fort (the box is not offered)" : box ? (OzPlayBlue.Active ? "PLAY AS BLUE, the box is ON: the shuttle stands by the blue fort" : "the box is ON: the shuttle stands by your fort") : "the box is OFF: no shuttle")
                          + $" ({Pref} {(box ? 1 : 0)})");
            return on;
        }

        /// <summary>
        /// stands by his fort (red: the intro's rest point, Sim/ZWorld.L10StartShuttle.cs); the red intro keeps its own ship only.</summary>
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

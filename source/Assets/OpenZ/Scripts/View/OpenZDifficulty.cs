using OpenZ.Sim;
using UnityEngine;

namespace OpenZ
{
    /// <summary>
    /// stored in oz_difficulty (it keeps 0 = HARD, oz_mayhem 1 marks MAYHEM) and never reaches a rule or the computer: only
    /// OpenZDifficulty.Choice, ZGame.ShownDifficulty, the menus' texts and the score tables (OzHighScores keys them by Label) carry it.</summary>
    public enum GameDifficulty { Hard = 0, Easy = 1, Medium = 2, Mayhem = 3, Ai2026 = 4 }   // 1.6 kit ai16_2026 (DV214): 2026 AI = 4, never stored in oz_difficulty (it keeps 2 = MEDIUM; oz_ai2026 1 marks 2026 AI)

    /// <summary>
    /// Difficulty choice shared by the menus: PlayerPrefs "oz_difficulty". ZGame reads it when a level starts; setting it during
    /// a game also re-tunes the running CPU (human vs CPU only; bot vs bot stays Zod).
    ///   EASY   = the Easy CPU handicap (ZBotDifficulty.Easy) + every unit unlocked in the player's factories and fort
    ///            (ZWorld.TechBonus +5, L02 too) + the L02 head start vehicles, always.
    ///   MEDIUM = the Zod CPU + the player's factories two tech levels up + the L02 head start (menu toggle).
    ///   HARD   = the Zod CPU, Zod build lists, map start units + one missile cannon on each fort's door tower (ZWorld.FortDoorGunDeviation);
    ///            the deliberate OpenZ rule changes (DV rows) apply on every difficulty.
    /// All three are OpenZ deviations (parity report, Deviations: DV4; Hard also DV73).
    ///   MAYHEM = HARD for the rules and the CPU (Level reads HARD) + the fog of war in that match (View/OzFogOfWar.cs WhyOff); 1.4 MAYHEM,
    ///   2026 AI = MEDIUM for every rule (Level reads MEDIUM: +2 tech levels, HEAD START allowed, the SHUTTLE box, no fort door guns, no fog) with the new
    ///            Order: EASY, MEDIUM, 2026 AI, HARD, MAYHEM.
    /// </summary>
    /// <summary>
    /// switch. false = the player never sees 2026 AI (battlefield bar, C key, OPTIONS row, HIGH SCORES tabs, tips, shuttle hint, end screen: the four
    /// entries of 1.5) and a saved oz_ai2026 1 reads MEDIUM. Every 2026 AI line of code stays (kit ai16_2026, Sim/ZBot26*.cs); true brings it all back.</summary>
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
            set { if (value == GameDifficulty.Mayhem || value == GameDifficulty.Ai2026) { Choice = value; return; } PlayerPrefs.SetInt(Key, (int)value); PlayerPrefs.SetInt(MayhemKey, 0); PlayerPrefs.SetInt(Ai2026Key, 0); PlayerPrefs.Save(); ApplyLive(value, value); }   /* 1.6 kit ai16_2026: a rules difficulty set here clears 2026 AI too; Level = Ai2026 is Choice = Ai2026 */   // 1.4 MAYHEM: a rules difficulty set here clears MAYHEM; Level = Mayhem is Choice = Mayhem
        }

        /// <summary>
        /// oz_difficulty so every place that stores or puts back the rules' difficulty as a number (DEPLOY, the -take snapshot and its
        /// restore, the one-time repair, a 1.3 game on the same computer) keeps working: they see HARD. Ignored while Level is not HARD.</summary>
        public const string MayhemKey = "oz_mayhem";
        /// <summary>The player chose MAYHEM (Level HARD and oz_mayhem 1).</summary>
        public static bool MayhemChosen => Level == GameDifficulty.Hard && PlayerPrefs.GetInt(MayhemKey, 0) == 1;
        /// <summary>1.6 kit ai16_2026 (DV214): PlayerPrefs oz_ai2026 1, together with oz_difficulty 2 (MEDIUM), is 2026 AI (the MAYHEM pattern: every
        /// place that stores or puts back the rules' difficulty as a number sees MEDIUM). Ignored while Level is not MEDIUM.</summary>
        public const string Ai2026Key = "oz_ai2026";
        /// <summary>The player chose 2026 AI (Level MEDIUM and oz_ai2026 1).</summary>
        public static bool Ai2026Chosen => OzAi2026.Offered && Level == GameDifficulty.Medium && PlayerPrefs.GetInt(Ai2026Key, 0) == 1;   // 1.6 kit l10_owner28b 5c: hidden = a saved 2026 AI plays MEDIUM
        /// <summary>The difficulty the player chose, as the menus show it: EASY, MEDIUM, HARD or MAYHEM (Level stays the rules' one:
        /// MAYHEM is HARD there). Set: saved at once (oz_difficulty the rules' value, oz_mayhem 1 only for MAYHEM).</summary>
        public static GameDifficulty Choice
        {
            get => MayhemChosen ? GameDifficulty.Mayhem : Ai2026Chosen ? GameDifficulty.Ai2026 : Level;   // 1.6 kit ai16_2026: 2026 AI = Level MEDIUM + oz_ai2026 1
            set
            {
                if (value == GameDifficulty.Ai2026 && !OzAi2026.Offered) value = GameDifficulty.Medium;   // 1.6 kit l10_owner28b 5c: hidden = MEDIUM
                var r = Rules(value);
                PlayerPrefs.SetInt(Key, (int)r); PlayerPrefs.SetInt(MayhemKey, value == GameDifficulty.Mayhem ? 1 : 0); PlayerPrefs.SetInt(Ai2026Key, value == GameDifficulty.Ai2026 ? 1 : 0); PlayerPrefs.Save();   // 1.6 kit ai16_2026: oz_ai2026 1 only for 2026 AI
                ApplyLive(r, value);
            }
        }
        /// <summary>The difficulty the rules and the computer play: MAYHEM is HARD (1.4 MAYHEM).</summary>
        public static GameDifficulty Rules(GameDifficulty d) => d == GameDifficulty.Mayhem ? GameDifficulty.Hard : d == GameDifficulty.Ai2026 ? GameDifficulty.Medium : d;   // 1.6 kit ai16_2026: 2026 AI plays MEDIUM's rules

        /// <summary>The CPU handicap of a difficulty: only Easy softens the bot.</summary>
        public static ZBotDifficulty Bot(GameDifficulty d) => d == GameDifficulty.Easy ? ZBotDifficulty.Easy : d == GameDifficulty.Ai2026 ? ZBotDifficulty.Bot2026 : ZBotDifficulty.Normal;   // 1.6 kit ai16_2026: the new computer player
        /// <summary>Kept for older callers: the CPU handicap of the stored difficulty.</summary>
        public static ZBotDifficulty Current => Bot(Level);

        /// <summary>Extra build-list levels for the human player (ZWorld.TechBonus).</summary>
        public static int TechBonus(GameDifficulty d) => d == GameDifficulty.Easy ? 5 : d == GameDifficulty.Medium || d == GameDifficulty.Ai2026 ? 2 : 0;   // 1.6 kit ai16_2026: 2026 AI as MEDIUM

        /// <summary>Does the human get the L02 head start? Easy always, Medium when the menu toggle is on, Hard never.</summary>
        /// <summary>
        /// default OFF) on every difficulty and both maps: L02 2 light tanks, 2 jeeps, 1 mech; L17 1 MLRS, 1 heavy tank.</summary>
        public const string HeadStartPref = "oz_headstart";
        public static bool HeadStartToggle { get => PlayerPrefs.GetInt(HeadStartPref, 0) == 1; set { PlayerPrefs.SetInt(HeadStartPref, value ? 1 : 0); PlayerPrefs.Save(); } }
        public static bool HeadStart(GameDifficulty d, bool toggle) => toggle;
        /// <summary>
        /// The head start a match of this chosen difficulty gets: the saved switch, never on MAYHEM. The switch itself
        /// is kept (it comes back on EASY, MEDIUM and HARD).</summary>
        public static bool HeadStartFor(GameDifficulty choice) => choice != GameDifficulty.Mayhem && HeadStartToggle;
        public static int HeadStartCount(string level) => level == "L02" ? ZGame.HeadStartTypes.Length : level == "L17" ? ZGame.EasyL17Types.Length : level == "L16" ? ZGame.HeadStartL16Types.Length : OzVolcanic.Is(level) ? ZGame.HeadStartL07Types.Length : OzCity.IsBridgeGame(level) ? ZGame.HeadStartL18Types.Length : 0;
        public static string HeadStartHint(string level) => level == "L02" ? "+2 LIGHT TANKS · 2 JEEPS · 1 MECH, CREWED, AT YOUR FORT" : level == "L17" ? (ZGame.ParkedStartOn("L17") ? "+1 MLRS · 1 HEAVY TANK PARKED EMPTY AT YOUR FORT" : "+1 MLRS · 1 HEAVY TANK, CREWED, AT YOUR FORT") : level == "L16" || OzVolcanic.Is(level) ? "+2 JEEPS · 1 LIGHT TANK, CREWED, AT YOUR FORT" : OzCity.IsBridgeGame(level) ? "+2 JEEPS · 1 LIGHT TANK, CREWED, AT YOUR FORT" : "";

        public static string Label(GameDifficulty d) => d == GameDifficulty.Easy ? "EASY" : d == GameDifficulty.Medium ? "MEDIUM" : d == GameDifficulty.Mayhem ? "MAYHEM" : d == GameDifficulty.Ai2026 ? "2026 AI" : "HARD";   // 1.4 MAYHEM; 1.6 kit ai16_2026: "2026 AI" is also its score table's key: never rename it

        /// <summary>One-line explanation for the level select / options.</summary>
        public static string Hint(GameDifficulty d) => d == GameDifficulty.Easy
            ? "EVERY UNIT UNLOCKED · GENTLE CPU"
            : d == GameDifficulty.Medium ? "FACTORIES 2 TECH LEVELS UP · ZOD CPU" : d == GameDifficulty.Ai2026 ? "FACTORIES 2 TECH LEVELS UP · A CPU THAT PICKS ITS FIGHTS" : d == GameDifficulty.Mayhem ? "HARD + FOG OF WAR · FORT MISSILE CANNONS · ENEMY BUILDS 10 % FASTER" : "Z'S BUILD LISTS · FORT MISSILE CANNONS";

        public static GameDifficulty Next(GameDifficulty d) => d == GameDifficulty.Easy ? GameDifficulty.Medium : d == GameDifficulty.Medium ? (OzAi2026.Offered ? GameDifficulty.Ai2026 : GameDifficulty.Hard) /* 1.6 kit l10_owner28b 5c */ : d == GameDifficulty.Ai2026 ? GameDifficulty.Hard : d == GameDifficulty.Hard ? GameDifficulty.Mayhem : GameDifficulty.Easy;   // 1.4 MAYHEM; 1.6 kit ai16_2026: EASY, MEDIUM, 2026 AI, HARD, MAYHEM, EASY

        static void ApplyLive(GameDifficulty d, GameDifficulty choice)
        {
            var g = ZGame.I;
            if (g == null || g.World == null) return;
            if (choice != GameDifficulty.Ai2026) g.ai2026 = false;                                       // 1.6 kit ai16_2026 (DV214): a live change can take a match out of 2026 AI, never into it (its brain is fixed at the level start)
            d = Rules(d); g.gameDifficulty = d; g.difficulty = g.IsAi2026 ? ZBotDifficulty.Bot2026 : Bot(d);   // 1.4 MAYHEM: a running match gets the rules' difficulty (HARD); its MAYHEM (the fog) is fixed at its start
            foreach (var b in g.World.Bots) b.Difficulty = g.BotDifficulty(b.Team);
            g.ApplyTechBonus();
        }
    }
}

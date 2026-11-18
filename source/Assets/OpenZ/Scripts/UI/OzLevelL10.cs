// OpenZ (GPL-3.0) - version 1.6, level 10 "The Wall" (winter), kit l10_route (Unity step U1): the level's card. Joins OzLevelDef.All in its
// place by number, right after level 7 (menu order L02, L07, L10, L16, L17, L18).
namespace OpenZ
{
    /// <summary>Level 10's card. The facts and the card's small map are read from the level's own map (Resources/OpenZ/Maps/L10_grid);
    /// the chips below are the fallback, counted from the Zod map (90 x 110 tiles, 11 zones, 9 flags, 2 forts). No card art yet: the card
    /// shows no preview and the loading screen the plain name until the art is made from real game frames (Unity step U10).</summary>
    public static class OzLevelL10
    {
        public const string Id = OzWinter.Level, Scene = OzWinter.Scene, Wordmark = "Wordmarks/mask_thewall";
        public static readonly OzLevelDef Def = new OzLevelDef(Id, Scene, "10", OzWinter.Name, "DAY · SNOW HAZE", Wordmark,
            "CAPTURE THE FLAGS TO TAKE TERRITORY. BREAK INTO THE BLUE FORT TO WIN.", "Capture the flags. Break into the blue fort.",
            new[] { "11 ZONES", "9 FLAGS", "2 FORTS", "90×110 TILES" });

        /// <summary>Level 10 is one of the menu's levels (registered).</summary>
        public static bool Registered => System.Array.FindIndex(OzLevelDef.All, d => d.Id == Id) >= 0;
        /// <summary>The level that level 10 follows in the menu (the menu lists the levels by number).</summary>
        public const string After = "L07";
    }
}

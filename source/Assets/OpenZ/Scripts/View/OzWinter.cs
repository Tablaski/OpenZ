// OpenZ (GPL-3.0) - version 1.6, level 10 "The Wall" (winter), kit l10_route (Unity step U1): everything level 10 picks per level, in one
// place, so no level switch of the game falls through to the desert on it (the way OzVolcanic does it for level 7). Plain values; view only:
// no rule reads this file.
using UnityEngine;

namespace OpenZ
{
    /// <summary>The winter level's id, labels and colours. The small-map colours are measured on the original level picture
    /// (level10_winter/layout/Lv10thewall.png, medians per tile class: ground 194 195 196, rock 129 121 132, water 0 64 120), with the
    /// water lifted to an ice blue (most of the level's water is ice in the winter plan) and the roads shown as packed snow.</summary>
    public static class OzWinter
    {
        public const string Level = "L10", Planet = "arctic", Scene = "L10_TheWall", SceneTail = "TheWall";
        public const string Name = "THE WALL", OperationLabel = "L10 · THE WALL", EndName = "THE WALL";

        public static bool Is(string level) => level == Level;
        internal static bool Wildlife(string level) => Is(level) || OzFrontier.Polar(level);
        /// <summary>The level running now is level 10.</summary>
        // Keep L10 weather, stories and legacy scene paths specific to The Wall.
        public static bool Fords => ZGame.I && ZGame.I.World!=null && ZGame.I.World.IceLive;
        public static bool Here => ZGame.I && ZGame.I.level == Level;
        public static bool View(ZGame game) => game && (Is(game.level) || game.ConvertedArcticIce != null);
        internal static bool HasWeather => ZGame.I && Wildlife(ZGame.I.level);

        /// <summary>Winter rules on (1.6 kit l10_u2): snow powder for the dust of blasts, shells and landings, basalt for flying stone,
        /// snow for the track dust fallback. Level 10 only; off = the desert colours as before.</summary>
        public static bool Rules = true;
        public static readonly Color DustSnow = new Color(0.86f, 0.89f, 0.93f);                  // snow powder (effects kit: powder white-blue)
        public static readonly Color StoneBasalt = new Color(0.37f, 0.36f, 0.41f);               // the wall's basalt (rock kits: sRGB 94 93 104)
        public static readonly Color32 FallbackDust = new Color32(214, 220, 228, 255);
        public static bool RulesHere => Rules && (View(ZGame.I) || OzUeArctic.Snow);

        // ---- the small maps (OpenZMinimap.Palette, OzLevelPreview.Bake)
        public static readonly Color32 MiniGround = new Color32(200, 205, 212, 255), MiniRoad = new Color32(150, 150, 146, 255),
            MiniWater = new Color32(104, 146, 182, 255), MiniDeep = new Color32(66, 102, 146, 255),
            MiniCliff = new Color32(129, 122, 132, 255), MiniCliffDark = new Color32(100, 95, 106, 255);
    }
}

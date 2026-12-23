                                                                                                                                          
                                                                                                                                             
                           
using UnityEngine;

namespace OpenZ
{
                                                                                                                            
                                                                                                                                       
                                                                                                                                       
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
        internal static bool HasWeather => ZGame.I && Wildlife(ZGame.I.level);

        /// <summary>Winter rules on (1.6 kit l10_u2): snow powder for the dust of blasts, shells and landings, basalt for flying stone,
        /// snow for the track dust fallback. Level 10 only; off = the desert colours as before.</summary>
        public static bool Rules = true;
        public static readonly Color DustSnow = new Color(0.86f, 0.89f, 0.93f);                  // snow powder (effects kit: powder white-blue)
        public static readonly Color StoneBasalt = new Color(0.37f, 0.36f, 0.41f);               // the wall's basalt (rock kits: sRGB 94 93 104)
        public static readonly Color32 FallbackDust = new Color32(214, 220, 228, 255);
        public static bool RulesHere => Rules && (Here || OzUeArctic.Snow);   // 1.6 kit ue16_arctic_backdrop: + the Unit editor's Arctic floor (level 10's snow there; never true in a level)

        // ---- the small maps (OpenZMinimap.Palette, OzLevelPreview.Bake)
        public static readonly Color32 MiniGround = new Color32(200, 205, 212, 255), MiniRoad = new Color32(150, 150, 146, 255),
            MiniWater = new Color32(104, 146, 182, 255), MiniDeep = new Color32(66, 102, 146, 255),
            MiniCliff = new Color32(129, 122, 132, 255), MiniCliffDark = new Color32(100, 95, 106, 255);
    }
}

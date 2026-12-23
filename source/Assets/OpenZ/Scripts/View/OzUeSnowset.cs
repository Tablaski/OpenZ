using System;
using OpenZ.Sim;
using UnityEngine;

namespace OpenZ
{
                 
                                                                                                                                           
                                                                                                                                          
                                                                                                                                    
                                                                                                                   
                            
                                                                                                                                     
                                                                                                                                                
                                                                                                                                        
                                                                                                             
               
                                                                                                                                        
                                                                                                                                           
                                                                                                           
                  
    public static class OzUeSnowset
    {
        /// <summary>The switch. Off = the seven tiles as today: no SNOW key, no winter tile, no winter id answers.</summary>
        public static bool On = true;
        public const int Count = 4, First = OzUeBlasts.Count;
        public const int Mushroom = First, Starburst = First + 1, Splash = First + 2, Billow = First + 3;
        public static readonly string[] Ids = { "ueblast_snow_mushroom", "ueblast_snow_starburst", "ueblast_snow_splash", "ueblast_snow_billow" };
        static readonly string[] none = new string[0];
        static readonly string[] shorts = { "MUSHROOM", "STARBURST", "SPLASH", "BILLOW" };
        static readonly string[] fulls = { "SNOW MUSHROOM", "SNOW STARBURST", "FUEL SPLASH", "POWDER BILLOW" };
        static readonly string[] tipTitles = { "Snow mushroom", "Snow starburst", "Fuel splash", "Powder billow" };
        static readonly string[] looks =
        {
            "A white flash, a fuel fireball that rolls up into a black mushroom column; thrown snow round its foot",
            "A white flash, a flat star of white-hot needles, small heads of fire, then a ragged grey-brown dust column",
            "A low crown of thrown burning fuel that cools to a crackling crust, then a black pillar with a flame at its foot",
            "No fire: white heads of powder snow burst in a row and merge into one rolling bank",
        };
        /// <summary>The tile pictures (256 x 256, the EXTRAS family's import), Resources paths.</summary>
        public static readonly string[] TilePaths =
        {
            "OpenZ/UnitEditor/ue_blast_snow_mushroom_tile", "OpenZ/UnitEditor/ue_blast_snow_starburst_tile",
            "OpenZ/UnitEditor/ue_blast_snow_splash_tile", "OpenZ/UnitEditor/ue_blast_snow_billow_tile",
        };
        /// <summary>The ids the dock makes tiles for (none while the switch is off).</summary>
        public static string[] TileIds => On ? Ids : none;

        /// <summary>The type number (7..10) of a winter id, -1 for every other id and while the switch is off.</summary>
        public static int TypeOf(string id)
        {
            if (!On || id == null) return -1;
            int i = Array.IndexOf(Ids, id);
            return i < 0 ? -1 : First + i;
        }
        public static bool Is(string id) => TypeOf(id) >= 0;
        public static bool IsType(int type) => type >= First && type < First + Count;
        public static string IdOf(int type) => IsType(type) ? Ids[type - First] : "";
        public static string Short(int type) => IsType(type) ? shorts[type - First] : "";
        public static string Full(int type) => IsType(type) ? fulls[type - First] : "";
        public static string TipTitle(int type) => IsType(type) ? tipTitles[type - First] + " (winter test explosion)" : "";
        public static string TipLook(int type) => IsType(type) ? looks[type - First] : "";
        /// <summary>The tile picture of any test explosion id (the seven's own table for theirs).</summary>
        public static string TilePathOf(string id)
        {
            int t = TypeOf(id);
            if (t >= 0) return TilePaths[t - First];
            t = OzUeBlasts.TypeOf(id);
            return t >= 0 && t < OzUeBlasts.TilePaths.Length ? OzUeBlasts.TilePaths[t] : "";
        }

        // ------------------------------------------------------------------------------------------------ the dock's second page
        /// <summary>The SPECIAL tab's page: 0 = the heroes and the seven, 1 = the four winter explosions.</summary>
        public static int Page;
        /// <summary>A winter tile's cell, x the tile (their names are longer than a tile is wide).</summary>
        public const float CellK = 1.5f;
        public const string PagerMore = "SNOW >", PagerBack = "< BACK";
        /// <summary>The SPECIAL tab's tile `id` is on the page that is not shown.</summary>
        public static bool OnOtherPage(string id) => On ? Is(id) != (Page == 1) : false;
        public static void FlipPage() { Page = 1 - Page; Debug.Log($"{OzUnitEditor.Tag} dock SPECIAL page {Page + 1} of 2 ({(Page == 1 ? "the four winter explosions exp_v3_snowset_1..4" : "the heroes and the seven test explosions")})"); }

        // ------------------------------------------------------------------------------------------------ the beats of the rules
        // twelve directions, 30 degrees apart, x 1024 (whole numbers, as the seven's)
        static readonly int[] dirX = { 1024, 887, 512, 0, -512, -887, -1024, -887, -512, 0, 512, 887 };
        static readonly int[] dirY = { 0, 512, 887, 1024, 887, 512, 0, -512, -887, -1024, -887, -512 };
        static OzUeBlasts.Stage S(int dx, int dy, int r, int dmg, int tick) => new OzUeBlasts.Stage { dx = dx, dy = dy, radiusPx = r, damage = dmg, tick = tick };

        /// <summary>The beats of one drop (8 px a metre, 100 ticks a second). Beat 0 is the flash; the later beats are timed to the
        /// picture: MUSHROOM's fireball burns on for a second, STARBURST's needles strike a ring, SPLASH's thrown fuel lands in a crown
        /// and its foot burns on, BILLOW heaves twice.</summary>
        public static OzUeBlasts.Stage[] StagesOf(int type, int turn)
        {
            turn = ((turn % 12) + 12) % 12;
            switch (type)
            {
                case Mushroom: return new[] { S(0, 0, 88, 5200, 1), S(0, 0, 56, 450, 50), S(0, 0, 48, 450, 100) };
                case Starburst:
                {
                    var a = new OzUeBlasts.Stage[7];
                    a[0] = S(0, 0, 60, 3800, 1);
                    for (int k = 0; k < 6; k++) { int d = (turn + k * 2) % 12; a[k + 1] = S(dirX[d] * 40 / 1024, dirY[d] * 40 / 1024, 18, 900, 22); }   // the needles strike 5 m out, 0.22 s on
                    return a;
                }
                case Splash:
                {
                    var a = new OzUeBlasts.Stage[11];
                    a[0] = S(0, 0, 72, 3000, 1);
                    for (int k = 0; k < 8; k++) { int d = (turn + (k * 3) / 2) % 12; a[k + 1] = S(dirX[d] * 36 / 1024, dirY[d] * 36 / 1024, 24, 700, 45); }   // the thrown fuel lands 4.5 m out
                    a[9] = S(0, 0, 32, 300, 150); a[10] = S(0, 0, 32, 300, 260);                                                                             // the foot burns on
                    return a;
                }
                case Billow: return new[] { S(0, 0, 96, 2000, 1), S(0, 0, 64, 600, 25) };
            }
            return new OzUeBlasts.Stage[0];
        }

                                                                                               
        public static string Report()
        {
            var sb = new System.Text.StringBuilder("winter test explosions (exp_v3_snowset): switch " + (On ? "on" : "off"));
            for (int t = First; t < First + Count; t++)
                sb.Append($"; {Ids[t - First]} {StagesOf(t, 0).Length} beat(s) reach {OzUeBlasts.ReachM(t):0.#} m drops {OzUeBlasts.DropsByType[t]}");
            sb.Append($"; bodies live {OzSnowsetBody.Live}, books loaded {OzSnowsetBody.BooksLoaded}, texture memory {OzSnowsetBody.LoadedMB:0} MB");
            return sb.ToString();
        }
    }
}

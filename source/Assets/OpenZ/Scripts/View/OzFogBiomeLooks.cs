                                                                                                                                                 
using System;

namespace OpenZ
{
                 
                                                                                                                                                    
                                                                                                                                              
                                                                                                                                               
                                                                                                                                                      
                            
                                                                                                                                              
                                                                                                                                                
                                                                                                                                            
                                                                                                                                                  
                                                                               
                                                                                                                                                 
                                                                                                                                      
                                                                                                                                           
                                                                                                                                               
                                                                                                                                        
               
                                                                                                                         
                  
    public static class OzFogBiomeLooks
    {
        public const int Desert = 0, Jungle = 1, City = 2, Lava = 3, Arctic = 4;

        public struct Look
        {
            /// <summary>The biome's name, its cloud style (a Looks[i].Name), its colour idea (a ColourNames[i]), the cover's two values (0..1).</summary>
            public string Biome, Style, Colour;
            public float CoverMin, CoverMax;
        }

                                                                                              
        public static readonly Look[] Biomes =
        {
            new Look { Biome = "DESERT", Style = "MIST LAYERS", Colour = "LAND", CoverMin = 0.85f, CoverMax = 1f },
            new Look { Biome = "JUNGLE", Style = "CLOUD BANKS", Colour = "LAND", CoverMin = 0.85f, CoverMax = 1f },
            new Look { Biome = "CITY",   Style = "CLOUD BANKS", Colour = "LAND", CoverMin = 0.90f, CoverMax = 1f },
            new Look { Biome = "LAVA",   Style = "CLOUD BANKS", Colour = "LAND", CoverMin = 0.90f, CoverMax = 1f },
            new Look { Biome = "ARCTIC", Style = "MIST LAYERS", Colour = "LAND", CoverMin = 0.90f, CoverMax = 1f },   // the next update's biome (no level yet)
        };

        /// <summary>Each level's biome. A new level: one id and one biome here (an arctic level: Arctic).</summary>
        public static readonly string[] LevelIds = { "L02", "L07", "L16", "L17", "L18" };
        public static readonly int[] LevelBiome = { Desert, Lava, Jungle, City, City };
        /// <summary>A level not in the table.</summary>
        public const int Fallback = Desert;

        /// <summary>One full swing (low, high, low again), seconds of the fog's clock.</summary>
        public const double PeriodS = 56.0;
        /// <summary>The checks' bar for one frame's change of the cover (0.25 percentage points; the fog's clock takes at most 0.25 s a frame:
        /// the largest step is 0.15 * pi / 56 * 0.25 = 0.0021).</summary>
        public const float MaxStepPerFrame = 0.0025f;

        public static int BiomeOf(string level)
        {
            for (int i = 0; i < LevelIds.Length; i++) if (LevelIds[i] == level) return LevelBiome[i];
            return Fallback;
        }

                                                                                                                                                 
                                                              
        public static int ByPlanet(string planet)
        {
            switch (planet == null ? "" : planet.Trim().ToLowerInvariant())
            {
                case "desert": return Desert;
                case "jungle": return Jungle;
                case "city": return City;
                case "volcanic": case "volcano": case "lava": return Lava;
                case "arctic": case "ice": case "snow": case "winter": return Arctic;
                default: return -1;
            }
        }

                                                                                                                                                
                                                                                                                        
        public static int BiomeOf(string level, string planet)
        {
            for (int i = 0; i < LevelIds.Length; i++) if (LevelIds[i] == level) return LevelBiome[i];
            int p = ByPlanet(planet);
            return p >= 0 ? p : Fallback;
        }

        public static int Clamp(int biome) => biome < 0 || biome >= Biomes.Length ? Fallback : biome;

        /// <summary>The level's start point on the swing, 0..1 (FNV-1a of its id; the same every match and on every PC).</summary>
        public static double PhaseOf(string level)
        {
            uint h = 2166136261u;
            if (level != null) foreach (char c in level) { h ^= c; h *= 16777619u; }
            return (h % 1000u) / 1000.0;
        }

        /// <summary>The deep fog's cover at the fog's clock t (s) for a biome and a level's phase: an eased sine between CoverMin and CoverMax.</summary>
        public static float Cover(int biome, double t, double phase)
        {
            var b = Biomes[Clamp(biome)];
            double x = t / PeriodS + phase; x -= Math.Floor(x);
            double k = 0.5 - 0.5 * Math.Cos(2.0 * Math.PI * x);
            float v = (float)(b.CoverMin + (b.CoverMax - b.CoverMin) * k);
            return v < b.CoverMin ? b.CoverMin : v > b.CoverMax ? b.CoverMax : v;
        }

        /// <summary>The fastest change of a biome's cover (per second of the fog's clock).</summary>
        public static double MaxRatePerS(int biome) { var b = Biomes[Clamp(biome)]; return (b.CoverMax - b.CoverMin) * Math.PI / PeriodS; }

                                                                                                                                               
                                                                                                              
        public static float CoverFor(bool mayhem, bool manual, float manualCover, float eased) => mayhem && !manual && manualCover >= 1f ? eased : manualCover;

                                                                                                                                             
                                                                                                    
        public static int ColourFor(bool mayhem, bool manual, int manualColour, int biomeColour, int today) => mayhem && !manual && manualColour == today ? biomeColour : manualColour;
    }
}

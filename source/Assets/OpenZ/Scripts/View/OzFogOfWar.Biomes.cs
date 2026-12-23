                                                                                                                             
using UnityEngine;

namespace OpenZ
{
                 
                                                                                                                                                  
                                                                                                                                                 
                                                                                                                                            
                                                                                                                                                   
                                                                                                                                             
                                                                                                  
                  
    public sealed partial class OzFogOfWar
    {
                                                                                                                                          
        static bool panelColour, panelCover;
                                                                                                                                      
        public static float BiomeClockScale = 1f;
        /// <summary>Checks: the colour idea last put on the material.</summary>
        static int appliedColour = -1;
        double biomeClock, biomePhase;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void BiomeReset() { panelColour = panelCover = false; BiomeClockScale = 1f; appliedColour = -1; }

        /// <summary>This match takes its biome's look: a MAYHEM match with the fog.</summary>
        public static bool BiomeOn => I && I.wanted && I.game && I.game.IsMayhem;
        /// <summary>The biome on screen: the level's (OzFogBiomeLooks.BiomeOf), or the testing panel's PLANET.</summary>
        public static int BiomeIndex => OzFogBiomeLooks.Clamp(PlanetIndex);
        public static OzFogBiomeLooks.Look BiomeLook => OzFogBiomeLooks.Biomes[BiomeIndex];
        /// <summary>The cover on screen eases (MAYHEM, no panel or check cover).</summary>
        public static bool BiomeEases => BiomeOn && !panelCover && cover >= 1f;
        /// <summary>The biome's eased cover now (1 without a match).</summary>
        public static float CoverEased => I ? OzFogBiomeLooks.Cover(BiomeIndex, I.biomeClock, I.biomePhase) : 1f;
                                                                                                                                         
        public static float CoverNow => OzFogBiomeLooks.CoverFor(BiomeOn, panelCover, cover, BiomeOn ? CoverEased : 1f);
                                                                                                                                
        public static int ColourNow => OzFogBiomeLooks.ColourFor(BiomeOn, panelColour, colourIdea, ColourByName(BiomeLook.Colour), ColourToday);
        /// <summary>Checks: the biome clock (s) and this level's phase (0..1).</summary>
        public static double BiomeClock { get => I ? I.biomeClock : 0.0; set { if (I) I.biomeClock = value; } }
        public static double BiomePhase => I ? I.biomePhase : 0.0;
        public static int AppliedColour => appliedColour;

        public static int StyleByName(string n) { for (int i = 0; i < Looks.Length; i++) if (Looks[i].Name == n) return i; return Recommended; }
        public static int ColourByName(string n) { for (int i = 0; i < ColourNames.Length; i++) if (ColourNames[i] == n) return i; return ColourToday; }

                                                                                                                                           
                                                                               
        void BiomeDecide()
        {
            biomeClock = 0.0; biomePhase = OzFogBiomeLooks.PhaseOf(game ? game.level : null);
            planetAuto = OzFogBiomeLooks.BiomeOf(game ? game.level : null, W != null && W.Map != null ? W.Map.planet : null);                                                                                                           
            if (!BiomeOn) return;
            if (sessionLook < 0) { int s = StyleByName(BiomeLook.Style); if (s != look) look = s; }
            lookVersion++;
            Debug.Log($"[OpenZ FogOfWar] MAYHEM biome {BiomeLook.Biome} ({game.level}): {Looks[look].Name}, colour {ColourNames[ColourNow]}, cover {BiomeLook.CoverMin * 100f:0}-{BiomeLook.CoverMax * 100f:0} % easing "
                      + $"(one swing {OzFogBiomeLooks.PeriodS:0} s, phase {biomePhase:0.000}, now {CoverNow * 100f:0.0} %)");
        }

        /// <summary>Every frame (SetMaterial, before the look's version is read): the biome clock on the fog's clock; a changed colour idea
        /// (MAYHEM in or out, the panel) puts the look on the material again.</summary>
        void BiomeStep()
        {
            biomeClock += FowDt * BiomeClockScale;
            if (ColourNow != appliedColour) lookVersion++;
        }

                                                                                                                                              
        static void BiomePlanetChanged()
        {
            if (BiomeOn && sessionLook < 0) LookIndex = StyleByName(BiomeLook.Style);
        }
    }
}

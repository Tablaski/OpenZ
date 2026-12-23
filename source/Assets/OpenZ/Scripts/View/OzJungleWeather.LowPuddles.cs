using UnityEngine;

namespace OpenZ
{
                 
                                                                                                                               
                             
                            
                                                                                                                                    
                                                                                                                                  
                                                                                                                                    
                                                                                                                                  
                                                                                                                                  
                                                                                                 
                                                                                                                             
                                                                                                                                
                                                                                                                            
                                                                                  
                                                                                                                                  
                                                                                                                                     
                                                                                                                                   
               
                                                                                                                      
                  
    public sealed partial class OzJungleWeather
    {
        [Header("Rain puddles on the low grass and the gravel paths")]
        [Tooltip("Seconds of full rain until the puddles on the low grass and the paths are full (they grow all through the spell)")] public float lowFillSeconds = 80f;
        [Tooltip("Seconds from full to dry after the rain (the damp ground dries in dryDownSeconds)")] public float lowDrySeconds = 150f;
        [Tooltip("Below this rain the puddles do not grow (they dry)")] [Range(0, 0.6f)] public float lowRainFrom = 0.2f;
        [Tooltip("Share of a hollow's depth that is water at the full level (more = larger puddles)")] [Range(0.2f, 0.9f)] public float lowReach = 0.6f;
        [Tooltip("The water film on the ground's colour (lower = darker water)")] [Range(0.2f, 1f)] public float lowFilm = 0.35f;
        [Tooltip("Softness of a puddle's edge (in the hollow's depth)")] [Range(0.01f, 0.2f)] public float lowEdge = 0.05f;
        [Tooltip("x the level (1 = as made; lower = smaller puddles)")] [Range(0, 1.5f)] public float lowAmount = 1f;

        const string LowMaskPath = "OpenZ/Ground/L16_low_puddles";
        static readonly int IdLowPuddle = Shader.PropertyToID("_OzLowPuddle"), IdLowMask = Shader.PropertyToID("_OzLowPuddleMask");
        float lowLevel, lowHold = -1f;
        bool lowTried;
        Texture2D lowMask;

        /// <summary>The water level of the puddles on the low grass and the gravel paths (0 dry .. 1 full).</summary>
        public float LowPuddleLevel => lowLevel;
        public bool LowPuddleMaskLoaded => lowMask != null;

                                                                                                                                                                        
        public static void HoldLowPuddles(float level) { if (I) I.lowHold = level; }

        void LowPuddles(float dt)
        {
            if (!lowTried)
            {
                lowTried = true;
                lowMask = Resources.Load<Texture2D>(LowMaskPath);
                if (lowMask)
                {
                    Shader.SetGlobalTexture(IdLowMask, lowMask);
                    Debug.Log($"[OzJungleWeather] puddles on the low grass and the gravel paths: picture {lowMask.width}x{lowMask.height}, full after {lowFillSeconds:0} s of rain, dry {lowDrySeconds:0} s after it");
                }
                else Debug.LogWarning($"[OzJungleWeather] {LowMaskPath} missing: no puddles on the low grass and the paths (the road puddles stay)");
            }
            bool on = OzWeather.Enabled;
            if (lowHold >= 0f) lowLevel = Mathf.Clamp01(lowHold);
            else if (on && rain > lowRainFrom)
                lowLevel = Mathf.Min(1f, lowLevel + dt * Mathf.Clamp01((rain - lowRainFrom) / Mathf.Max(0.05f, 0.8f - lowRainFrom)) / Mathf.Max(1f, lowFillSeconds));
            else lowLevel = Mathf.MoveTowards(lowLevel, 0f, dt / Mathf.Max(0.1f, on ? lowDrySeconds : 3f));
            float lv = lowMask ? Mathf.Clamp01(lowLevel * lowAmount) : 0f;
            Shader.SetGlobalVector(IdLowPuddle, new Vector4(lv, lowReach, lowFilm, lowEdge));
            if (lv > 0f && wet <= 0f && rain <= 0f)
            {   // the wet look stops writing its sky colour once the damp ground is dry: the puddles keep their reflection while they last
                Color sky = RenderSettings.fogColor.linear * 0.55f + RenderSettings.ambientSkyColor.linear * 0.35f;
                Shader.SetGlobalVector(IdWetSky, new Vector4(sky.r, sky.g, sky.b, 0f));
                Shader.SetGlobalVector(IdWetParams, new Vector4(dampDarken, puddleCover, puddleReflect, Mathf.Max(0.001f, rippleStrength)));
            }
        }

        static void ResetLowPuddles() => Shader.SetGlobalVector(IdLowPuddle, Vector4.zero);

                                                                                                                     
        public string LowPuddleStatus() =>
            $"[OzJungleWeather] puddles of the low grass and the paths: level {lowLevel:F2}{(lowHold >= 0f ? " (held)" : "")} x amount {lowAmount:F2}, reach {lowReach:F2}, film {lowFilm:F2}, edge {lowEdge:F2}, " +
            $"fill {lowFillSeconds:0} s, dry {lowDrySeconds:0} s, from rain {lowRainFrom:F2}, picture {(lowMask ? $"{lowMask.width}x{lowMask.height}" : (lowTried ? "MISSING" : "not loaded yet"))} | rain {rain:F2} wet {wet:F2}";
    }
}

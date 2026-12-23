                                                                                                                                      
                                                                                                                           
                                                                                                               
                                                                                                                                      
                                                                                                                                       
                                                                                                                         
                                                                                                                                       
                                                                                                                
                                                                                                                                            
                                                                                                                                           
                                                                                                                         
                                                                                                                             
                                                                                                                                         
                                                                                                                                           
                                                                                                                                    
                                                                                                                                             
using UnityEngine;
using UnityEngine.SceneManagement;

namespace OpenZ
{
                 
                                                                                                         
                                                                                            
                            
                                                                                                                                             
                                                                                                                                                   
                                                                                                                              
                                                                                                                                      
                                                                                                  
               
                  
    public static class OzL10Shores16
    {
        public static bool On = true, WaterBed = true;
                                                                                                                                                 
        public static bool Cut = true;
        /// <summary>Water: the pale rim's width (m) and strength (0..1), and the distance over which the colour runs from shallow to deep (m; the picture reaches 4 m).</summary>
        public static float RimWidth = 0.45f, RimStrength = 0.55f, ShallowReach = 3.2f;
        /// <summary>Water: the rim's albedo (sRGB bytes, as a material shows them).</summary>
        public static Color32 RimColour = new Color32(150, 200, 212, 255);
        /// <summary>Snow: the wet rim on the land side of the line: tint (multiplies the snow) and width (m).</summary>
        public static Color SnowRimTint = new Color(0.80f, 0.90f, 0.95f, 1f); public static float SnowRimWidth = 0.35f;
        /// <summary>The river bed mesh lies this much lower while the water is opaque (its top strip stands 1.2 cm above the water sheet, beyond the line).</summary>
        public static float BedDrop = 0.04f;
        public const string ShoreRes = "OpenZ/Maps/L10_shore_s16", BedName = "TER_RiverBed";
                                                                                                                    
        public static string Status = "not run"; public static bool BedLowered;
        static readonly int ShoreTexId = Shader.PropertyToID("_OzL10ShoreS16"), ShoreOnId = Shader.PropertyToID("_OzL10Shore16"),
            CutId = Shader.PropertyToID("_OzL10ShoreCut"), SnowRimId = Shader.PropertyToID("_OzL10ShoreRim"),
            WaterId = Shader.PropertyToID("_OzL10ShoreWater"), WaterRimId = Shader.PropertyToID("_OzL10ShoreRimCol");
        static Texture2D shore; static bool hooked;                 // the picture is kept here: a global texture alone does not keep an asset loaded
        static Transform bed; static float bedY;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (!hooked) { hooked = true; SceneManager.sceneLoaded += (s, m) => { if (s.name == OzWinter.Scene) Apply(s); else if (m == LoadSceneMode.Single) Off(); }; }
            var a = SceneManager.GetActiveScene(); if (a.name == OzWinter.Scene) Apply(a); else Off();
        }

        /// <summary>Every global of the kit to 0: any other scene draws exactly as without the kit.</summary>
        static void Off()
        {
            Shader.SetGlobalFloat(ShoreOnId, 0f); Shader.SetGlobalFloat(CutId, 0f);
            Shader.SetGlobalVector(SnowRimId, Vector4.zero); Shader.SetGlobalVector(WaterId, Vector4.zero); Shader.SetGlobalVector(WaterRimId, Vector4.zero);
            bed = null; BedLowered = false;
        }

        /// <summary>Sets the cure for the level 10 scene (again after a switch or number change).</summary>
        public static void Apply(Scene s)
        {
            if (!shore) shore = Resources.Load<Texture2D>(ShoreRes);
            bool snow = On && shore, water = WaterBed && shore;
            if (shore) Shader.SetGlobalTexture(ShoreTexId, shore);
            Shader.SetGlobalFloat(ShoreOnId, snow ? 1f : 0f);
            Shader.SetGlobalFloat(CutId, snow && Cut ? 1f : 0f);
            Shader.SetGlobalVector(SnowRimId, new Vector4(SnowRimTint.r, SnowRimTint.g, SnowRimTint.b, Mathf.Max(0f, SnowRimWidth)));
            Color rc = ((Color)RimColour).linear;
            Shader.SetGlobalVector(WaterId, new Vector4(water ? 1f : 0f, Mathf.Max(0.01f, RimWidth), Mathf.Clamp(ShallowReach, 0.1f, 4f), Mathf.Clamp01(RimStrength)));
            Shader.SetGlobalVector(WaterRimId, new Vector4(rc.r, rc.g, rc.b, 1f));
            // the river bed: 4 cm lower while the water is opaque (found once per scene load; put back when the water side is off)
            if (!bed && s.IsValid() && s.isLoaded)
                foreach (var go in s.GetRootGameObjects())
                {
                    foreach (var t in go.GetComponentsInChildren<Transform>(true)) if (t.name == BedName) { bed = t; bedY = t.position.y; break; }
                    if (bed) break;
                }
            if (bed) { var p = bed.position; p.y = bedY - (water ? Mathf.Max(0f, BedDrop) : 0f); bed.position = p; }
            BedLowered = bed && water && BedDrop > 0f;
            Status = $"[OpenZ] L10 shores16 (kit l10_shores16): shore line {(snow ? (Cut ? "on, ground cut at the line" : "on, no cut") : On ? "MISSING Resources/" + ShoreRes : "off")}, open water by the shore picture {(water ? "on" : WaterBed ? "MISSING Resources/" + ShoreRes : "off")}, river bed {(bed ? (BedLowered ? "lowered " + BedDrop.ToString("0.00") + " m" : "as built") : "NOT FOUND")}";
            Debug.Log(Status);
        }

        /// <summary>The drawn line's signed distance (m, + land) at a place from the baked picture (CPU copy, readable import); NaN when off or
        /// unknown. Penguins (kit l10_polish_life) read the same picture by its Resources path, so neither kit needs the other.</summary>
        public static float LandAt(float x, float z)
        {
            if (!shore || !On || !shore.isReadable) return float.NaN;
            float u = (x + 24f) / 228f, v = (z + 244f) / 268f;
            if (u < 0f || v < 0f || u > 1f || v > 1f) return float.NaN;
            return (shore.GetPixelBilinear(u, v).r - 0.5f) * 8f;
        }
    }
}

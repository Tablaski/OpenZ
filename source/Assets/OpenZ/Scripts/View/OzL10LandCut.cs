                                                                                                                                       
                                                                                                                                          
                    
                                                                                                                              
                                                                                                                                         
                                                                                                                                        
                                                                                                                                     
                                                                                                                                      
                                                                                                       
                                                                                                                                      
                                                                                                                                          
                                                                                                                                   
                                                                                                                                        
                                                                                                                                      
                                                                     
using UnityEngine;
using UnityEngine.SceneManagement;

namespace OpenZ
{
    public sealed class OzL10LandCut : MonoBehaviour
    {
                                                                                                                                     
                                                                                                                                        
        public static bool On = false;
        /// <summary>False = the careful picture (0.8 m off the shore line); true = the picture that runs up to the shore line. LIVE.</summary>
        public static bool ToShore = false;
        /// <summary>The dip of the map ground at the cut line (m) and how far inside the line it starts (m). LIVE.</summary>
        public static float Dip = 0.15f, Reach = 1.5f;
        /// <summary>The day snow tone. LIVE.</summary>
        public static bool SnowDayOn = true;
        /// <summary>The share taken off the snow's albedo at full day in clear weather (0.06 = 6 %). LIVE.</summary>
        public static float SnowDayDim = 0.04f;                                                                                                                                                                                 
                                                                                                                                               
                                                                                                                                         
                                                                                                                                          
                                                                                                                                            
                                                                                                                                                
                                                                                                                          
                                                                                                                                               
                                                                                                                                               
                                                                                                                                             
                                                                                                                                              
                                                           
        public static bool StairsFixOn = true;
        public static float RimDip = 0.05f, RimReach = 0.75f;
                                                                                                                                             
                                                                                                                                             
                                                                                                                                          
                                                                                                                                            
                                                                                                                                            
                                         
        public static bool BorderCutOn = true;
        public static float BorderDip = 0.07f, BorderReach = 1.5f;
                                                                                                                                              
                                                                                                                                             
                                                                                                                                           
                                                                                                                                          
                                                                 
        public static bool Round4On = true;
                                                                                                                                               
                                                                                                                                            
                                                                                          
        public static bool Round4ShoreOn = false;
        /// <summary>What the shader got this frame (for the look hook's `get`).</summary>
        public static float DimNow { get; private set; }
                                                                                                                                               
                                                                                                                                           
                                                                                                                                     
                                                                                                                                   
                                                                                                                                           
                                                                                                 
        public static bool ShoreWashOn = true;
        public static float ShoreDayReach = 1.6f;
        /// <summary>The shallow reach the water shader got this frame (m).</summary>
        public static float ShoreReachNow { get; private set; }

        const string Res = "OpenZ/Maps/L10_landcut", ResShore = "OpenZ/Maps/L10_landcut_shore", ResRim = "OpenZ/Maps/L10_landcut_rim", ResRim2 = "OpenZ/Maps/L10_landcut_rim2", ResRim3 = "OpenZ/Maps/L10_landcut_rim3";
        static readonly int TexId = Shader.PropertyToID("_OzL10LandCutTex"), VecId = Shader.PropertyToID("_OzL10LandCut"), DimId = Shader.PropertyToID("_OzL10SnowDayDim"),
            ShoreId = Shader.PropertyToID("_OzL10ShoreWater"), RimTexId = Shader.PropertyToID("_OzL10RimBandTex"), FixId = Shader.PropertyToID("_OzL10StairsFix"), R4Id = Shader.PropertyToID("_OzL10Round4"), R4ShoreId = Shader.PropertyToID("_OzL10Round4Shore");
        static OzL10LandCut I; static bool hooked;
        Texture2D tex, texShore, texRim, texRim2, texRim3; int lastPick = -1; bool bound;
        /// <summary>What the shader got this frame: 1 = the stairs cure is live.</summary>
        public static float StairsFixNow { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (!hooked) { hooked = true; SceneManager.sceneLoaded += (s, m) => { if (s.name == OzWinter.Scene) Ensure(); else if (m == LoadSceneMode.Single) Off(); }; }
            if (SceneManager.GetActiveScene().name == OzWinter.Scene) Ensure(); else Off();
        }

        static void Ensure()
        {
            if (I) return;
            var go = new GameObject("OZ_L10LandCut"); I = go.AddComponent<OzL10LandCut>();
        }

        static void Off()
        {
            Shader.SetGlobalVector(VecId, Vector4.zero); Shader.SetGlobalFloat(DimId, 0f); DimNow = 0f; Shader.SetGlobalFloat(FixId, 0f); StairsFixNow = 0f; Shader.SetGlobalFloat(R4Id, 0f);
            if (I) { Destroy(I.gameObject); I = null; }
        }

        void Update()
        {
            if (SceneManager.GetActiveScene().name != OzWinter.Scene) { Off(); return; }
                                                                                                      
            if (StairsFixOn || On)
            {
                int pick = StairsFixOn ? (BorderCutOn ? (Round4On ? 4 : 3) : 2) : ToShore ? 1 : 0;
                if (!bound || lastPick != pick)
                {
                    var t = pick == 4 ? (texRim3 ? texRim3 : texRim3 = Resources.Load<Texture2D>(ResRim3))
                          : pick == 3 ? (texRim2 ? texRim2 : texRim2 = Resources.Load<Texture2D>(ResRim2))
                          : pick == 2 ? (texRim ? texRim : texRim = Resources.Load<Texture2D>(ResRim))
                          : pick == 1 ? (texShore ? texShore : texShore = Resources.Load<Texture2D>(ResShore)) : (tex ? tex : tex = Resources.Load<Texture2D>(Res));
                    if (t) { Shader.SetGlobalTexture(TexId, t); if (pick >= 2) Shader.SetGlobalTexture(RimTexId, t); bound = true; lastPick = pick; }
                    else bound = false;
                }
                bool rim = bound && pick >= 2;
                Shader.SetGlobalVector(VecId, bound ? (pick >= 3 ? new Vector4(1f, Mathf.Clamp(BorderDip, 0f, 0.2f), Mathf.Max(0.05f, BorderReach), 0f)
                                                    : rim ? new Vector4(1f, Mathf.Clamp(RimDip, 0f, 0.2f), Mathf.Max(0.05f, RimReach), 0f)
                                                           : new Vector4(1f, Mathf.Max(0f, Dip), Mathf.Max(0.05f, Reach), 0f)) : Vector4.zero);
                StairsFixNow = rim ? 1f : 0f;
            }
            else { Shader.SetGlobalVector(VecId, Vector4.zero); StairsFixNow = 0f; }
            Shader.SetGlobalFloat(FixId, StairsFixNow);
            Shader.SetGlobalFloat(R4Id, StairsFixNow > 0.5f && lastPick == 4 ? 1f : 0f);   // STAIRS round 4
            Shader.SetGlobalFloat(R4ShoreId, StairsFixNow > 0.5f && lastPick == 4 && Round4ShoreOn ? 1f : 0f);
            // 2 the day snow tone: full by day, gone from dusk on (the night grade's weight) and in a storm
            float day = Mathf.Clamp01(1f - NightGrade.NightK * 3f);
            float clear = Mathf.Clamp01(1f - OzL10Weather.WCalm * 1.5f);
            DimNow = SnowDayOn ? Mathf.Clamp(SnowDayDim, 0f, 0.5f) * day * clear : 0f;
            Shader.SetGlobalFloat(DimId, DimNow);
                                                                                                                                    
            Vector4 sw = Shader.GetGlobalVector(ShoreId);
            if (sw.x > 0.5f)
            {
                float baseReach = Mathf.Clamp(OzL10Shores16.ShallowReach, 0.1f, 4f);
                ShoreReachNow = ShoreWashOn ? Mathf.Lerp(baseReach, Mathf.Clamp(Mathf.Min(baseReach, ShoreDayReach), 0.1f, 4f), day * clear) : baseReach;
                Shader.SetGlobalVector(ShoreId, new Vector4(sw.x, sw.y, ShoreReachNow, sw.w));
            }
        }

        void OnDestroy()
        {
            Shader.SetGlobalVector(VecId, Vector4.zero); Shader.SetGlobalFloat(DimId, 0f); DimNow = 0f; Shader.SetGlobalFloat(FixId, 0f); StairsFixNow = 0f; Shader.SetGlobalFloat(R4Id, 0f);
            if (I == this) I = null;
        }
    }
}

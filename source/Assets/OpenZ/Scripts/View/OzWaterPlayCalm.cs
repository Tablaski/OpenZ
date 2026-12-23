                                                                                                                                          
                                                                                                                                       
                                                                                                                              
                                                                                                                                        
                                                                                                                                      
                                                                                                                                  
                                                                                                                                   
                                                                                                                                    
                                                                                                                                        
                                                                                                                                      
                                                                                                                                        
                                                                                                                                      
                                                                                                                      
                                                                                                                                        
                                                                                                                                       
                                                                                                                                         
                                                                                                                                       
                                                                                                                                    
                                                                                                                           
                                                                                                                                
                                                                                                                                   
using UnityEngine;

namespace OpenZ
{
    public sealed class OzWaterPlayCalm : MonoBehaviour
    {
        /// <summary>Level 18 in play: how much weaker (x glints, y sun lane, z sky reflection, w fire / lamp reflection).</summary>
        public static Vector4 L18Calm = new Vector4(0.88f, 0.88f, 0.4f, 0.75f);   // kit l18_water_subtle_r6: was (0.6, 0.6, 0.4, 0.3) in test exe 14b
        /// <summary>1.5 kit l18_water_subtle_r6: level 18 in play, the most the broad mirror glow of ONE lamp, headlight, fire, blast or
        /// lightning flash may be before L18Calm.w (the shader's _FireReflect term; 3 = no cap = as test exe 14b). A wreck fire is
        /// 0.2-0.45, a street lamp 1.6, a blast or a flash 3. The shader reads it as _OZWaterCalmB.y = 1 - cap / 3.</summary>
        public static float L18GlowCap = 0.3f;
                                                                                                                                          
        public static bool Exe14b;
        /// <summary>Level 18 in play: how much lower the ripples / waves (0.35 = 35 % lower).</summary>
        public static float L18Ripple = 0.35f;
                                                                                                                       
        public static Vector4 L17Calm = new Vector4(0.6f, 0.2f, 0.6f, 0.2f);
        public static float L17Ripple = 0.4f;
        /// <summary>Objects reflected on every water in play: strength (0 = off) and how much the ripples bend the reflection.</summary>
        public static float ObjReflect = 0.32f, ObjReflectBend = 0.3f;
                                                                                                                                              
                                                                                                 
        public static bool Before;
                                                                                     
        public static float Now { get; private set; }
        static readonly int IdA = Shader.PropertyToID("_OZWaterCalmA"), IdB = Shader.PropertyToID("_OZWaterCalmB"), IdR = Shader.PropertyToID("_OZWaterObjRefl");
        static OzWaterPlayCalm run;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            Put(Vector4.zero, Vector4.zero, Vector4.zero);
            if (run) return;
            var go = new GameObject("OZ_WaterPlayCalm"); DontDestroyOnLoad(go);
            run = go.AddComponent<OzWaterPlayCalm>();
        }

        static void Put(Vector4 a, Vector4 b, Vector4 r)
        {
            Now = a.x;                                                                   // three globals a frame: set every frame (no stale value)
            Shader.SetGlobalVector(IdA, a); Shader.SetGlobalVector(IdB, b); Shader.SetGlobalVector(IdR, r);
        }

        void LateUpdate()
        {
            var g = ZGame.I;
            var fly = ZodFlyover.Live;
            bool cine = (fly != null && fly.Active) || ZodBriefing.BriefingActive || OzBlueCameo.BriefingActive;
            bool play = g && g.World != null && !cine;
            if (!play) { Put(Vector4.zero, Vector4.zero, Vector4.zero); return; }
            Apply(g.level);
        }

                                                                                                                                                                      
        public static void Apply(string lv)
        {
            if (Before)
            {
                Put(lv == OzCity.BridgeGame ? new Vector4(0.35f, 0.35f, 0.35f, 0.175f) : Vector4.zero, Vector4.zero, Vector4.zero);
                return;
            }
            Vector4 a = Vector4.zero; float rip = 0f;
            float glow = 0f;
            // Both river levels use the Bridge Game material. The menu and flyovers still reset these globals.
            if (lv == OzCity.BridgeGame || lv == OzCity.Finale) { a = Exe14b ? new Vector4(0.6f, 0.6f, 0.4f, 0.3f) : L18Calm; rip = L18Ripple; glow = Exe14b ? 0f : 1f - Mathf.Clamp(L18GlowCap, 0.03f, 3f) / 3f; }   // kit l18_water_subtle_r6
            else if (lv == OzCity.CarPark) { a = L17Calm; rip = L17Ripple; }
            Put(a, new Vector4(rip, glow, 0f, 0f), new Vector4(ObjReflect, ObjReflectBend, 0f, 0f));   // kit l18_water_subtle_r6: y = the glow cap (levels 18 and 20, else 0)
        }

        void OnDestroy() { if (run == this) { run = null; Put(Vector4.zero, Vector4.zero, Vector4.zero); } }
    }
}

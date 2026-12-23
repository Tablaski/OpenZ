                                                                                                                                          
                                                                                                                                        
                                                                                                                         
                                                                                                                                           
                                                                                                                                           
                                                                                                                                         
                                                                                                                                            
  
                                                                                                                                     
                                                                                                                                      
                                                                                                                                      
                                                                                           
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace OpenZ
{
    public sealed class OzL10WaterColour : MonoBehaviour
    {
        /// <summary>The one switch. Off = every water property as the material has it (today's colours exactly).</summary>
        public static bool On = true;
        /// <summary>0 = today's colours, 1 = A (glacier blue-teal, the pick), 2 = B (lighter, milkier), 3 = C (deeper steel-teal: the first A).</summary>
        public static int Preset = 1;
        /// <summary>Above 0: today's, A, B, C in turn, this many seconds each (real time), for one-run compare shots from one camera.</summary>
        public static float CycleSeconds = 0f;
        public static bool AutoBoot = true;

        /// <summary>One palette. Colours are sRGB bytes, as the material inspector shows them (the shader gets them linear).</summary>
        public struct Pal
        {
            public string Name;
            public Color32 Shallow, Mid, Deep, DeepPatch, BedTintShallow, BedTint;
            public float Reflection, ReflectionF0, NightDarken, NightDesaturate, DuskDarken;
        }

        // Today's material (M_L10_IceWater), for comparison: shallow 46 85 107, mid 35 69 97, deep 31 58 92, patch 26 49 80, bed tints
        // 158 204 224 / 107 158 199, reflection 0.45, F0 0.05, night darken 0.5, night desaturate 0.7, dusk darken 0.75.
                                                                                                                                       
        // shore cure made the open water opaque (kit l10_shores16: the body colours below are now what is seen; the bed tints only count
        // with that kit's water side off). Shown at noon (deep water / ford ice / snow, sRGB): A 87 136 147 / 175 190 195 / 206 204 204;
        // B 109 153 161; C 77 119 138 (the first A). The old navy: 42 77 109 (this kit's first README, an editor frame). A is the pick: clearly water, a glacier blue-teal, the
        // ford ice still the paler, streaked one. B is the lightest that still tells ford from water at a glance; C the deeper steel blue.
        public static readonly Pal[] Presets =
        {
            new Pal { Name = "A glacier blue-teal",
                      Shallow = new Color32(104, 168, 172, 255), Mid = new Color32(60, 128, 142, 255), Deep = new Color32(44, 106, 124, 255), DeepPatch = new Color32(40, 98, 116, 255),
                      BedTintShallow = new Color32(168, 220, 226, 255), BedTint = new Color32(112, 172, 196, 255),
                      Reflection = 0.60f, ReflectionF0 = 0.07f, NightDarken = 0.50f, NightDesaturate = 0.7f, DuskDarken = 0.50f },
            new Pal { Name = "B lighter, milky",
                      Shallow = new Color32(124, 180, 184, 255), Mid = new Color32(84, 146, 158, 255), Deep = new Color32(64, 124, 140, 255), DeepPatch = new Color32(58, 116, 132, 255),
                      BedTintShallow = new Color32(176, 224, 228, 255), BedTint = new Color32(120, 178, 200, 255),
                      Reflection = 0.65f, ReflectionF0 = 0.08f, NightDarken = 0.55f, NightDesaturate = 0.7f, DuskDarken = 0.50f },
            new Pal { Name = "C deeper steel-teal",
                      Shallow = new Color32(98, 156, 164, 255), Mid = new Color32(52, 110, 134, 255), Deep = new Color32(38, 90, 116, 255), DeepPatch = new Color32(33, 80, 105, 255),
                      BedTintShallow = new Color32(168, 220, 226, 255), BedTint = new Color32(112, 172, 196, 255),
                      Reflection = 0.60f, ReflectionF0 = 0.07f, NightDarken = 0.50f, NightDesaturate = 0.7f, DuskDarken = 0.50f },
        };

                                                                                                                                               
                                                                                                                                            
                                                                                                                                         
                                                                                                                                         
                                                                                                                                          
                                                                                                                                                
                                                                        
        public static bool NightLook = true;
        /// <summary>Linear gain on the night body colours (1 = the colours below as they are).</summary>
        public static float NightLift = 1.2f;                                                                                                                                                               
                                                                                                                                         
                                                                                                                                   
        public static float BodyDark = 0.92f;
        public static float NightDarkenN = 0.12f, NightDesaturateN = 0.25f, NightReflection = 0.85f, NightReflectionF0 = 0.12f, NightSurfaceNoise = -1f;                                                                                                             
        /// <summary>Night body stops (sRGB): deep moonlit blue, a little teal in the shallows.</summary>
        public static Color32 NightShallow = new Color32(64, 136, 168, 255), NightMid = new Color32(44, 112, 156, 255),
                              NightDeep = new Color32(38, 100, 150, 255), NightDeepPatch = new Color32(32, 86, 136, 255);
                                                                                                                                             
                                                                                                                                            
                                                                                                                                              
                                                                                                                                          
                                                                                                                                            
                                                                                                                  
        public static bool MistExact = true;
        public static float MistFloor = 0.25f;
        static readonly int IdMistExact = Shader.PropertyToID("_LowFogExact");
        static readonly int IdNight = Shader.PropertyToID("_OZNight"), IdSurfNoise = Shader.PropertyToID("_SurfaceNoise");
        float nightApplied = -1f;
        readonly Dictionary<Material, float> surfNoise = new Dictionary<Material, float>();

                                                                                                                    
        public static string Current { get; private set; } = "today's colours";

        static readonly string[] ColProps = { "_ShallowColor", "_MidColor", "_DeepColor", "_DeepPatchColor", "_BedTintShallow", "_BedTint" };
        static readonly string[] NumProps = { "_ReflectionStrength", "_ReflectionF0", "_NightDarken", "_NightDesaturate", "_DuskDarken" };
                                                                                                                                         
        static readonly int IdOpenWater = Shader.PropertyToID("_OzL10OpenWaterCol");

        sealed class Saved { public Color[] cols = new Color[ColProps.Length]; public float[] nums = new float[NumProps.Length]; }
        readonly Dictionary<Material, Saved> mats = new Dictionary<Material, Saved>();
        int applied = -1, scansLeft = 12; float nextScan, t0; bool dirty;

        static bool hooked, argsRead;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (!argsRead) { argsRead = true; if (OzProofBuild.On) ReadArgs(); }                                                                                   
            if (!hooked) { hooked = true; SceneManager.sceneLoaded += (s, m) => TryAttach(); }
            TryAttach();
        }

        /// <summary>The winter biome (OzWinter), never a level number here.</summary>
        public static void TryAttach()
        {
            if (!AutoBoot || !ZGame.I || !OzWinter.Is(ZGame.I.level) || FindFirstObjectByType<OzL10WaterColour>()) return;
            new GameObject("OzL10WaterColour").AddComponent<OzL10WaterColour>();
        }

        static void ReadArgs()
        {
            string[] a;
            try { a = System.Environment.GetCommandLineArgs(); } catch { return; }
            for (int i = 0; i + 1 < a.Length; i++)
            {
                if (a[i] == "-ozl10water")
                {
                    string v = a[i + 1].ToUpperInvariant();
                    if (v == "A") Preset = 1; else if (v == "B") Preset = 2; else if (v == "C") Preset = 3; else if (v == "OFF" || v == "0") Preset = 0;
                }
                else if (a[i] == "-ozl10watercycle")
                {
                    if (float.TryParse(a[i + 1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float s) && s > 0.5f) CycleSeconds = s;
                }
            }
        }

        void Start() { t0 = Time.unscaledTime; Scan(); }

        /// <summary>The winter level's water materials: every OpenZ/Water* material in the scene that has the three body stops (WAT_Water and
        /// the filler sheet L10_U2d_WaterFill share M_L10_IceWater). Their own values are kept the first time a material is seen.</summary>
        void Scan()
        {
            scansLeft--; nextScan = Time.unscaledTime + 1f;
            foreach (var r in FindObjectsByType<Renderer>(FindObjectsSortMode.None))
            {
                if (!r) continue;
                foreach (var m in r.sharedMaterials)
                {
                    if (!m || mats.ContainsKey(m) || !m.shader || !m.shader.name.StartsWith("OpenZ/Water")) continue;
                    if (!m.HasProperty("_ShallowColor") || !m.HasProperty("_MidColor") || !m.HasProperty("_DeepColor")) continue;
                    var s = new Saved();
                    for (int i = 0; i < ColProps.Length; i++) if (m.HasProperty(ColProps[i])) s.cols[i] = m.GetColor(ColProps[i]);
                    for (int i = 0; i < NumProps.Length; i++) if (m.HasProperty(NumProps[i])) s.nums[i] = m.GetFloat(NumProps[i]);
                    mats[m] = s; dirty = true;
                }
            }
        }

        void Update()
        {
            Shader.SetGlobalVector(IdMistExact, MistExact ? new Vector4(1f, Mathf.Max(0f, MistFloor), 0f, 0f) : Vector4.zero);                                                                                                     
            if (CycleSeconds > 0f) Preset = (int)((Time.unscaledTime - t0) / CycleSeconds) % 4;
            if (scansLeft > 0 && Time.unscaledTime >= nextScan) Scan();
            int want = On ? Mathf.Clamp(Preset, 0, Presets.Length) : 0;
            // FIX3 night look: the night value in steps of 1/64 (no material write while it stands still)
            float nq = want > 0 && NightLook ? Mathf.Round(Mathf.Clamp01(Shader.GetGlobalFloat(IdNight)) * 64f) / 64f : 0f;
            if (nq != nightApplied) dirty = true;
            if (want != applied || dirty) Apply(want, nq);
        }

        static Color Mix(Color32 day, Color32 night, float k, float lift)
        {   // in linear light: day colour -> night colour x lift; back to the sRGB colour SetColor expects
            Color a = ((Color)day).linear, b = ((Color)night).linear * lift;
            Color c = Color.Lerp(a, b, k) * Mathf.Clamp(BodyDark, 0.5f, 1.2f); c.a = 1f;
            return c.gamma;
        }

        void Apply(int want, float nk = 0f)
        {
            bool changed = want != applied;
            applied = want; dirty = false; nightApplied = nk;
            foreach (var kv in mats)
            {
                var m = kv.Key; if (!m) continue;
                if (!surfNoise.ContainsKey(m)) surfNoise[m] = m.HasProperty(IdSurfNoise) ? m.GetFloat(IdSurfNoise) : 0.06f;
                if (want == 0) { Restore(m, kv.Value); if (m.HasProperty(IdSurfNoise)) m.SetFloat(IdSurfNoise, surfNoise[m]); continue; }
                var p = Presets[want - 1];
                if (nk <= 0f)
                {                                                         
                    SetC(m, 0, Mix(p.Shallow, p.Shallow, 0f, 1f)); SetC(m, 1, Mix(p.Mid, p.Mid, 0f, 1f)); SetC(m, 2, Mix(p.Deep, p.Deep, 0f, 1f)); SetC(m, 3, Mix(p.DeepPatch, p.DeepPatch, 0f, 1f));   // the preset x BodyDark
                    Num(m, 0, p.Reflection); Num(m, 1, p.ReflectionF0); Num(m, 2, p.NightDarken); Num(m, 3, p.NightDesaturate);
                    if (m.HasProperty(IdSurfNoise)) m.SetFloat(IdSurfNoise, surfNoise[m]);
                }
                else
                {   // FIX3 night look, eased in by the night value (dusk in between)
                    SetC(m, 0, Mix(p.Shallow, NightShallow, nk, NightLift)); SetC(m, 1, Mix(p.Mid, NightMid, nk, NightLift));
                    SetC(m, 2, Mix(p.Deep, NightDeep, nk, NightLift)); SetC(m, 3, Mix(p.DeepPatch, NightDeepPatch, nk, NightLift));
                    Num(m, 0, Mathf.Lerp(p.Reflection, NightReflection, nk)); Num(m, 1, Mathf.Lerp(p.ReflectionF0, NightReflectionF0, nk));
                    Num(m, 2, Mathf.Lerp(p.NightDarken, NightDarkenN, nk)); Num(m, 3, Mathf.Lerp(p.NightDesaturate, NightDesaturateN, nk));
                    if (m.HasProperty(IdSurfNoise)) m.SetFloat(IdSurfNoise, NightSurfaceNoise >= 0f ? Mathf.Lerp(surfNoise[m], NightSurfaceNoise, nk) : surfNoise[m]);
                }
                Set(m, 4, p.BedTintShallow); Set(m, 5, p.BedTint); Num(m, 4, p.DuskDarken);
            }
            if (want == 0) { Shader.SetGlobalVector(IdOpenWater, Vector4.zero); Current = "today's colours"; }
            else
            {
                Color d = ((Color)Presets[want - 1].Deep).linear;
                Shader.SetGlobalVector(IdOpenWater, new Vector4(d.r, d.g, d.b, 1f));
                Current = Presets[want - 1].Name;
            }
            if (changed) Debug.Log($"[OpenZ] L10 water colour (kit l10_water_colour): {Current} on {mats.Count} material(s) at game time {Time.timeSinceLevelLoad:0.0} s");
        }

        static void Set(Material m, int i, Color32 c) { if (m.HasProperty(ColProps[i])) m.SetColor(ColProps[i], c); }
        static void SetC(Material m, int i, Color c) { if (m.HasProperty(ColProps[i])) m.SetColor(ColProps[i], c); }
        static void Num(Material m, int i, float v) { if (m.HasProperty(NumProps[i])) m.SetFloat(NumProps[i], v); }
        static void Restore(Material m, Saved s)
        {
            for (int i = 0; i < ColProps.Length; i++) if (m.HasProperty(ColProps[i])) m.SetColor(ColProps[i], s.cols[i]);
            for (int i = 0; i < NumProps.Length; i++) if (m.HasProperty(NumProps[i])) m.SetFloat(NumProps[i], s.nums[i]);
        }

        // the level ends (or Play stops in the editor): the materials get their own values back, so nothing of this stays in an asset
        void OnDestroy()
        {
            foreach (var kv in mats) if (kv.Key) Restore(kv.Key, kv.Value);
            foreach (var kv in surfNoise) if (kv.Key && kv.Key.HasProperty(IdSurfNoise)) kv.Key.SetFloat(IdSurfNoise, kv.Value);   // FIX3
            mats.Clear(); surfNoise.Clear();
            Shader.SetGlobalVector(IdOpenWater, Vector4.zero);
            Shader.SetGlobalVector(IdMistExact, Vector4.zero);   // the next level's fog pass exactly as before
            Current = "today's colours";
        }
    }
}

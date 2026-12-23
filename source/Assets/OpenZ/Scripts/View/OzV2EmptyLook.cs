using System.Collections.Generic;
using UnityEngine;

namespace OpenZ
{
                 
                                                                                                                                             
                                                                                                                                              
                                                                                                                                             
                                                                                                        
                                                                                                                     
                                                                                                                                                    
                                                                                                                                             
                                                                                                                                               
                                                                                                                                      
                                                                                                                   
                                                                                                                                                
                                                                                                                                     
                                                                                                                                    
                                                                                                                                              
                                                                                                                                  
                  
    public static class OzV2EmptyLook
    {
        /// <summary>On = the look above. Off = the v2 models' old empty paint (a test aid only; the game keeps it on).</summary>
        public static bool Enabled = true;
        /// <summary>The vehicles' greys (linear albedo, before the texel's detail): body (the paint), team-colour parts, tracks and dark metal.</summary>
        public static float Body = 0.125f, TeamPart = 0.13f, Metal = 0.085f;   // item 198: TeamPart 0.15 -> 0.13 (the team areas the same grey as the body, as the empty light v1)
        /// <summary>The gun's greys (linear albedo), like the empty v1 gun's.</summary>
        public static float GunBody = 0.165f, GunTeam = 0.18f, GunMetal = 0.10f;
        /// <summary>How much of the texel's own light and dark is kept (1 = all of it, 0 = flat), and the limits of that detail (x the grey).</summary>
        public static float Contrast = 0.4f, Lo = 0.75f, Hi = 1.25f;
        /// <summary>The mask's blur: one mip texel covers 1 / MaskCells of the texture (128 on a 2048 texture = 16 x 16 texels).</summary>
        public static float MaskCells = 128f;
        /// <summary>The detail is read this many mips softer than the screen's own (no grain, no shimmer while the camera moves).</summary>
        public static float DetailBias = 1.5f;
                                                                                                                                  
        public static float MetalRef = 0.3f;
        /// <summary>A paint burned this far or more is a wreck: it keeps the burned look.</summary>
        public const float WreckFrom = 0.5f;
                                                                                                                                          
                                                                                                                                              
                                                                                                                                              
                                                                                                                                                 
                                                                                                                                            
                                                                                                                                               
                                                                                                        
        public static float HeavyLevel = 1.0f, LightLevel = 1.0f, MediumTankLevel = 1f, MlrsLevel = 1f, MechLevel = 1f, GunLevel = 1f;
                                                                                                                                                
                                                                                                                                             
                                                                                
        public static float FamilyRts = 99f, FamilyClose = 102f, FamilySpreadRts = 73f, FamilySpreadClose = 88f;

        internal static readonly int StyleId = Shader.PropertyToID("_OZEmptyV1");
        static readonly int LookId = Shader.PropertyToID("_OZEmptyLook"), Look2Id = Shader.PropertyToID("_OZEmptyLook2"), GunId = Shader.PropertyToID("_OZEmptyGun");
        internal static readonly int LegacyId = Shader.PropertyToID("_LegacyHeavy");
        static Vector4 sentLook, sentLook2, sentGun;
        static bool sent;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Init() { sent = false; tally.Clear(); tags.Clear(); LastRule = ""; }

        /// <summary>The shader's globals (sent again whenever a number above changed).</summary>
        internal static void Globals()
        {
            var look = new Vector4(Body, TeamPart, Metal, Contrast);
            var look2 = new Vector4(Lo, Hi, Mathf.Max(1f, MaskCells), DetailBias);
            var gun = new Vector4(GunBody, GunTeam, GunMetal, MetalRef);
            if (sent && look == sentLook && look2 == sentLook2 && gun == sentGun) return;
            sent = true; sentLook = look; sentLook2 = look2; sentGun = gun;
            Shader.SetGlobalVector(LookId, look);
            Shader.SetGlobalVector(Look2Id, look2);
            Shader.SetGlobalVector(GunId, gun);
        }

        /// <summary>Sends the numbers now (after changing them in Play: every empty v2 on screen changes at once, its level too).</summary>
        public static void Push() { sent = false; Globals(); TeamPaint.RepaintEmptyV2(); }

                                                                                                                                                
                                                                                                                                                  
                                                                                                                                        
        public static bool HatchLidWhite = true;
        public static float LidStep = 2.8f, HeavyLidStep = 4.2f;
        /// <summary>Item 198: the empty heavy v2 copies the empty heavy v1 (dark body 0.06, white parts 0.57, hatch 0.25 linear on screen):
        /// its own body and team greys (linear albedo, before the detail). 0 = the shared Body / TeamPart.</summary>
        public static float HeavyBody = 0.065f, HeavyTeam = 0.43f;                                                                         
                                                                                                                                                  
                                                                                                                                          
        public static Vector3 HeavyHatch2 = new Vector3(-0.62f, 0.115f, 0.27f);
        internal static readonly int DiscId = Shader.PropertyToID("_OZEmptyDisc");
        /// <summary>The renderer's disc for the shader (_OZEmptyDisc): the heavy v2's turret only, else none.</summary>
        internal static Vector4 RendererDisc(Renderer r, int unit)
        {
            if (!r || unit != 1 || HeavyHatch2.z <= 0f || r.name != "HeavyTankTurret") return Vector4.zero;
            return new Vector4(HeavyHatch2.x, HeavyHatch2.y, HeavyHatch2.z, Mathf.Max(1f, HeavyLidStep));
        }
        /// <summary>The renderer's per-renderer values for the shader (_OZEmptyV1.yzw): lid step (0 = not a lid), body, team (0 = shared).</summary>
        internal static Vector3 RendererLook(Renderer r, int unit)
        {
            if (!r) return Vector3.zero;
            string n = r.name.ToLowerInvariant();
            bool lid = HatchLidWhite && n.Contains("hatch") && n.Contains("lid");
            float step = lid ? Mathf.Max(1f, unit == 1 ? HeavyLidStep : LidStep) : 0f;
            return unit == 1 ? new Vector3(step, HeavyBody, HeavyTeam) : new Vector3(step, 0f, 0f);
        }

        /// <summary>Which v2 model (for its level): 1 heavy, 2 light, 3 medium tank, 4 MLRS, 5 mech, 6 gun, 0 none.</summary>
        public static int UnitOf(Transform root)
        {
            if (!root) return 0;
            if (OzGun.Models.IsV2(root)) return 6;
            if (OzHeavyTank.IsV2(root)) return 1;
            if (OzLightTank.Models.IsV2(root)) return 2;
            if (OzMediumTank.Models.IsV2(root)) return 3;
            if (OzBigTanks.MammothModels.IsV2(root) || OzBigTanks.BizonModels.IsV2(root)) return 3;   // 1.5 DV180 / DV181: their materials are the medium tank's (cloned): its empty look
            if (OzMlrs.Models.IsV2(root)) return 4;
            if (OzMech.Models.IsV2(root)) return 5;
            return 0;
        }

                                                                                               
        public static float LevelOf(int unit)
        {
            float l = unit == 1 ? HeavyLevel : unit == 2 ? LightLevel : unit == 3 ? MediumTankLevel : unit == 4 ? MlrsLevel : unit == 5 ? MechLevel : unit == 6 ? GunLevel : 1f;
            return Mathf.Clamp(l, 0.5f, 1.5f);
        }

        /// <summary>1 = a v2 vehicle, 2 = the gun v2, 0 = any other model (the v2 models carry frame nodes only they have).</summary>
        public static int KindOf(Transform root)
        {
            if (!root) return 0;
            if (OzGun.Models.IsV2(root)) return 2;
            if (OzHeavyTank.IsV2(root)) return 1;
            foreach (var u in OzV2Units.All) if (u != OzGun.Models && u.IsV2(root)) return 1;
            return 0;
        }

        // ---------------------------------------------------------------- the empty-look proofs (the v2 units' Play proofs, EMPTY LOOK lines)
        static readonly Dictionary<string, List<float>> tally = new Dictionary<string, List<float>>();
        static readonly List<string> tags = new List<string>();                                                                               
                                                                                                                                         
                                                                                                                       
        public static void Tally(string tag, float l)
        {
            if (!tally.TryGetValue(tag, out var c)) { c = new List<float>(); tally[tag] = c; tags.Add(tag); }
            c.Add(l);
        }
        static List<float> Tagged(string tag, int index)
        {
            if (tally.TryGetValue(tag, out var c)) return c;
            if (index >= tags.Count || tags[index] == "v1" || tags[index] == "v2") return null;   // a missing v1 (or v2) never borrows the other one's pixels
            return tally.TryGetValue(tags[index], out c) ? c : null;
        }
                                                                                                                 
        public static string LastRule = "";

        static float Pct(List<float> s, float p)
        {
            if (s == null || s.Count == 0) return -1f;
            int i = Mathf.Clamp(Mathf.RoundToInt(p * (s.Count - 1)), 0, s.Count - 1);
            return s[i];
        }
        static float Share(List<float> s, System.Func<float, bool> f)
        {
            if (s == null || s.Count == 0) return 0f;
            int n = 0; foreach (var x in s) if (f(x)) n++;
            return 100f * n / s.Count;
        }
        static float Mean(List<float> s)
        {
            if (s == null || s.Count == 0) return -1f;
            float t = 0f; foreach (var x in s) t += x;
            return t / s.Count;
        }

                                                                                                                                          
                                                                                                                                            
                                                                                        
        public static bool Verdict(bool gun)
        {
            var a = Tagged("v1", 0); var b = Tagged("v2", 1);
            a?.Sort(); b?.Sort();
            float am = Mean(a), bm = Mean(b);
            float aS = a != null && a.Count > 0 ? Pct(a, 0.9f) - Pct(a, 0.1f) : -1f, bS = b != null && b.Count > 0 ? Pct(b, 0.9f) - Pct(b, 0.1f) : -1f;
            float white = Share(b, x => x > 200f), black = Share(b, x => x < 45f);
            bool ok = am > 0f && bm > 0f && bm >= am * 0.88f && bm <= am * 1.12f && white < 5f && black < 5f && bS <= aS + 10f;
            LastRule = $"k98b / item {(gun ? "153 + 170b" : "170b")}: v2 mean {bm:0} within 12 % of v1's {am:0}, near white {white:0.0} % and near black {black:0.0} % " +
                       $"(each under 5), spread p10-p90 v2 {bS:0} vs v1 {aS:0} (no more than v1 + 10)";
            tally.Clear(); tags.Clear();
            return ok;
        }

                                                                                                                                            
                                                                                                                                               
                                                                                                                            
        public static bool VerdictFamily(bool rts)
        {
            var a = Tagged("v1", 0); var b = Tagged("v2", 1);
            a?.Sort(); b?.Sort();
            float am = Mean(a), bm = Mean(b), fm = rts ? FamilyRts : FamilyClose, fs = rts ? FamilySpreadRts : FamilySpreadClose;
            float bS = b != null && b.Count > 0 ? Pct(b, 0.9f) - Pct(b, 0.1f) : -1f;
            float white = Share(b, x => x > 200f), black = Share(b, x => x < 45f);
            bool ok = bm > 0f && bm >= fm * 0.88f && bm <= fm * 1.12f && white < 5f && black < 5f && bS <= fs + 10f;
            LastRule = $"item 170b: v2 mean {bm:0} within 12 % of the empty light / MLRS / mech v1 family's {fm:0} ({(bm > 0f ? (bm / fm - 1f) * 100f : -100f):+0;-0} %; " +
                       $"the heavy v1 beside it {am:0}: shown, not judged), near white {white:0.0} % and near black {black:0.0} % (each under 5), spread p10-p90 v2 {bS:0} vs the family's {fs:0} (no more than + 10)";
            tally.Clear(); tags.Clear();
            return ok;
        }
    }

                                                                                                                                                  
                                                                                                                                        
    public partial class TeamPaint
    {
        int emptyKind = -1, emptyUnit;                                                         // -1 = not looked at yet

        /// <summary>TeamPaint.Apply, every material of every renderer: the empty v2 look on (an empty, unburned v2 model's own parts) or off.</summary>
        void EmptyV1(Renderer r, Material m, MaterialPropertyBlock b, bool mine)
        {
            int style = 0;
            if (mine && m && m.HasProperty(OzV2EmptyLook.LegacyId) && m.GetFloat(OzV2EmptyLook.LegacyId) > 0.5f)
            {
                if (emptyKind < 0) { emptyKind = OzV2EmptyLook.KindOf(transform); emptyUnit = OzV2EmptyLook.UnitOf(transform); }
                if (OzV2EmptyLook.Enabled && EmptyShown && charred < OzV2EmptyLook.WreckFrom) style = emptyKind;   // 1.5 vehicle_colour_fill: neutral, or a fill from / to neutral (TeamPaint.Fill.cs)
            }
            if (style > 0)
            {
                OzV2EmptyLook.Globals();
                float lv = OzV2EmptyLook.LevelOf(emptyUnit);
                if (lv != 1f && m.HasProperty(BaseColorId))
                {   // the same colour Apply has just set (the material's, x the burn factor), x this model's level
                    float k = 1f - 0.78f * charred, kg = (glowLevel < 1f && OzGlowFade.IsGlow(m) ? k * glowLevel : k) * lv;
                    b.SetColor(BaseColorId, m.GetColor(BaseColorId) * new Color(kg, kg, kg, 1));
                }
            }
            var rl = style > 0 ? OzV2EmptyLook.RendererLook(r, emptyUnit) : Vector3.zero;   // item 198: yzw = the lid step, this model's own body / team grey
            b.SetVector(OzV2EmptyLook.StyleId, new Vector4(style, rl.x, rl.y, rl.z));
            b.SetVector(OzV2EmptyLook.DiscId, style > 0 ? OzV2EmptyLook.RendererDisc(r, emptyUnit) : Vector4.zero);   // item 198: the heavy v2's second hatch
        }

        /// <summary>OzV2EmptyLook.Push: every empty v2 on screen painted again (a level changed in Play).</summary>
        internal static void RepaintEmptyV2()
        {
            foreach (var p in FindObjectsByType<TeamPaint>(FindObjectsSortMode.None))
                if (p && p.emptyKind > 0) p.Apply();
        }
    }
}

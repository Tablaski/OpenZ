using System.Collections.Generic;
using OpenZ.Sim;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace OpenZ
{
                 
                                                                                                                                 
                                                                                                                                    
                                                                                                                                      
                                                                                                                               
                                                                                                                                    
                                                                                                                                      
                                                                                                                              
                                                                                                                                  
                                                                                                                                   
                                                                                                                                 
                                                                                                                                  
                                                                                                                               
                  
    public static class NightShadows
    {
        public const string Pref = "oz_night_shadows";
        public const string Label = "NIGHT LIGHT SHADOWS";
        public const string Tip = "NIGHT LIGHT SHADOWS|Off: no shadows from night lights. Searchlights: only the fort searchlights cast shadows. Nearby lights (default): the searchlights plus the street lamps and floodlights nearest the middle of the screen. Costs a little frame rate at night.|";
        public static readonly string[] Names = { "OFF", "SEARCHLIGHTS", "NEARBY LIGHTS" };
        public static int NearbySlots = 5, HighTierCount = 2;
        public static float HoldSeconds = 1.5f, SwapLead = 1.5f, FadeSeconds = 0.35f, Strength = 0.88f;
        public static float DepthBias = 0.06f, NormalBias = 0.35f, CasterRadius = 7f;
        static int mode = -1;

        public static int Mode
        {
            get { if (mode < 0) mode = Mathf.Clamp(PlayerPrefs.GetInt(Pref, 2), 0, 2); return mode; }
            set
            {
                mode = Mathf.Clamp(value, 0, 2); PlayerPrefs.SetInt(Pref, mode); PlayerPrefs.Save();
                Debug.Log($"[OpenZ Options] night light shadows: {Names[mode]} ({Pref} {mode}, saved, live)");
            }
        }
        public static string Name => Names[Mode];
        public static void Step(int dir) => Mode = (Mode + (dir < 0 ? 2 : 1)) % 3;

        static readonly System.Reflection.FieldInfo TierField = typeof(UniversalAdditionalLightData).GetField("m_AdditionalLightsShadowResolutionTier",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);

        /// <summary>Per light, while its shadow fades in / is on: soft MEDIUM on the light, tier, bias. Cached per light (no garbage).</summary>
        static readonly Dictionary<Light, int> tierSet = new Dictionary<Light, int>();
        static int tierSceneSeen = int.MinValue;
        public static void Configure(Light l, bool high)
        {
            int tier = high ? UniversalAdditionalLightData.AdditionalLightsShadowResolutionTierHigh : UniversalAdditionalLightData.AdditionalLightsShadowResolutionTierMedium;
            int scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene().handle;
            if (tierSet.Count > 0 && tierSceneSeen != scene) tierSet.Clear();   // task_optimization_soak_round: dead lights of the last level (+43 a 2 cycles)
            tierSceneSeen = scene;
            if (tierSet.TryGetValue(l, out int t) && t == tier) return;
            tierSet[l] = tier;
            var ald = l.GetUniversalAdditionalLightData();
            if (!ald) return;
            try { if (TierField != null) TierField.SetValue(ald, tier); } catch { }
            ald.softShadowQuality = SoftShadowQuality.Medium;                                   // this light only (m_SoftShadowQuality 3 stays for the sun)
            ald.usePipelineSettings = false;
            l.shadowBias = DepthBias; l.shadowNormalBias = NormalBias;
        }

                                                                                                                                              
                                                                                                       
        public static Vector3 PoolCentre(NightFixture f)
        {
            var lp = f.LightPos; if (!f.Light) return lp;
            var fw = f.Light.transform.forward; float gy = ZGame.I ? ZGame.I.GroundY(lp.x, lp.z) : 0f;
            float t = fw.y < -0.05f ? (lp.y - gy) / -fw.y : f.Range * 0.5f;
            var c = lp + fw * Mathf.Min(t, f.Range); c.y = ZGame.I ? ZGame.I.GroundY(c.x, c.z) : c.y;
            return c;
        }

        public static bool HasCasters(NightFixture f) => HasCastersWithCentre(f, out _);
        internal static bool HasCastersWithCentre(NightFixture f, out Vector3 c)
        {
            c = PoolCentre(f);
            float r = Mathf.Min(CasterRadius, Mathf.Max(2f, f.Range * 0.45f));
            var g = ZGame.I;
            if (g != null && g.World != null)
                foreach (var o in g.World.Objects)
                {
                    float x = (float)(o.PosX + o.WidthPix * 0.5) / 8f, z = -(float)(o.PosY + o.HeightPix * 0.5) / 8f;
                    if ((x - c.x) * (x - c.x) + (z - c.z) * (z - c.z) < r * r) return true;
                }
            return Physics.CheckSphere(new Vector3(c.x, c.y + 1f, c.z), r, PropMask, QueryTriggerInteraction.Ignore);
        }
        static int propMask = -1;
        static int PropMask { get { if (propMask < 0) propMask = LayerMask.GetMask("Props", "Buildings", "Units"); return propMask; } }

#if UNITY_EDITOR // Probe701
        public static string Probe701Night()
        {
            var w=ZGame.I.World;
            var units=w.UnitObjects;
            int u=0;
            foreach(var o in w.Objects)
                if (o.IsUnit && (u>=units.Count || !ReferenceEquals(o,units[u++])))
                    throw new System.InvalidOperationException("Unit order changed");
            if(u==0 || u!=units.Count || !OzViewLoops.MinimapUnits)
                throw new System.InvalidOperationException("Unit cache not representative");
            int checkedSpots=0,yes=0,soft=0;
            var rig=NightLights.I;
            foreach(var f in rig.Fixtures)
            {
                if(!f.Light || f.Light.type!=LightType.Spot)continue;
                checkedSpots++;
                var c=PoolCentre(f);
                float r=Mathf.Min(CasterRadius,Mathf.Max(2f,f.Range*.45f));
                bool old=false;
                foreach(var o in w.Objects)
                {
                    float x=(float)(o.PosX+o.WidthPix*.5)/8f,z=-(float)(o.PosY+o.HeightPix*.5)/8f;
                    if((x-c.x)*(x-c.x)+(z-c.z)*(z-c.z)<r*r){old=true;break;}
                }
                if(!old)old=Physics.CheckSphere(new Vector3(c.x,c.y+1,c.z),r,PropMask,QueryTriggerInteraction.Ignore);
                if(HasCastersWithCentre(f,out var fresh)!=old || !fresh.Equals(c) ||
                   (old && !fresh.Equals(PoolCentre(f))))
                    throw new System.InvalidOperationException("Shadow pool or caster mismatch "+f.Id);
                if(old)yes++;
                if(f.Light.isActiveAndEnabled && f.Light.shadows==LightShadows.Soft && f.Light.shadowStrength>0)soft++;
            }
            if(Mode!=2 || soft==0 || yes==0 || rig.Budget.NearbyShadows==0)
                throw new System.InvalidOperationException("No active nearby spot shadows");
            return $"orderedUnits={u} spotMatches={checkedSpots} casters={yes} soft={soft} nearby={rig.Budget.NearbyShadows}";
        }
#endif // Probe701
        public static string Describe() => $"night light shadows {Name}";
    }
}
